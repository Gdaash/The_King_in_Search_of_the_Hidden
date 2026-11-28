using System.Linq;
using System.Collections.Generic;
using GameFoundation.MetaProgression;
using GameFoundation.Localization;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class PortalPopupView
    {
        private GameObject reconOverlay;
        private static GameObject visibleTargetPicker;
        internal static bool ChoosingTargets => visibleTargetPicker != null && visibleTargetPicker.activeInHierarchy;
        private readonly List<Reconnaissance.Target> confirmedTargets = new();
        private readonly List<Reconnaissance.Target> draftTargets = new();
        private bool editingScoutTarget;
        private int selectionDay = -1;
        private void LoadTargetsForDay()
        {
            int today = DayCycleService.Instance?.Day ?? 1;
            if (selectionDay == today) return;
            selectionDay = today;
            confirmedTargets.Clear();
            if (GameFoundation.Saves.SaveSlotPrefs.GetInt("field.survey.selectionDay") != today || Reconnaissance.Level == 0) return;
            foreach (string id in GameFoundation.Saves.SaveSlotPrefs.GetString("field.survey.selection").Split('|'))
            {
                if (confirmedTargets.Count >= Reconnaissance.TargetLimit) break;
                if (System.Enum.TryParse<FieldSite>(id, out var building) && FieldExpedition.SurveyBuildings.Contains(building))
                    confirmedTargets.Add(new Reconnaissance.Target(null, building));
                else if (FieldExpedition.ResourceIds.Contains(id) && ResourceCatalog.Find(id) is ResourceType resource)
                    confirmedTargets.Add(new Reconnaissance.Target(resource, FieldSite.Empty));
            }
        }
        private void ConfirmTargets()
        {
            confirmedTargets.Clear();
            confirmedTargets.AddRange(draftTargets);
            SaveTargets();
        }
        private void SaveTargets()
        {
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            GameFoundation.Saves.SaveSlotPrefs.SetInt("field.survey.selectionDay", selectionDay);
            GameFoundation.Saves.SaveSlotPrefs.SetString("field.survey.selection", string.Join("|", confirmedTargets.Select(t => t.IsBuilding ? t.Building.ToString() : t.Resource.Id)));
            GameFoundation.Saves.SaveSlotPrefs.Save();
        }
        private static bool CraftLesson => GameFoundation.Quests.RequiredTutorialProgress.CraftPractice;
        private static FieldSite LessonWorkshop => GameFoundation.Quests.RequiredTutorialProgress.HasSpearMaterials
            ? FieldSite.Armory : FieldSite.Sawmill;
        private static string LessonLocation => CraftLesson && LessonWorkshop == FieldSite.Armory ? "ruined_city" : "forest";
        private bool GuidedReconnaissance => Selected?.LocationId == LessonLocation &&
            (GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance") || CraftLesson);
        private static bool LessonTarget(Reconnaissance.Target target) => CraftLesson ?
            target.Building == LessonWorkshop : target.Resource?.Id == "MagicOre";
        private int AvailableTargetLimit => GuidedReconnaissance ? 1 : Reconnaissance.TargetLimit;
        private List<Reconnaissance.Target> AvailableConfirmedTargets =>
            confirmedTargets.FindAll(t => CanSurvey(t) && (!GuidedReconnaissance || LessonTarget(t))).Take(AvailableTargetLimit).ToList();

        private PortalLocationDefinition surveyLocation;
        private int surveySeed;
        private bool surveyTraining;
        private HashSet<ResourceType> surveyResources;
        private HashSet<FieldSite> surveyBuildings;
        private void RefreshSurveyMap()
        {
            int seed = FieldExpedition.Seed;
            bool training = CraftLesson || GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance");
            if (Selected == surveyLocation && seed == surveySeed && training == surveyTraining) return;
            surveyLocation = Selected;
            surveySeed = seed;
            surveyTraining = training;
            var tiles = FieldExpedition.Settings.Generate(seed, Selected.DangerSkulls);
            surveyBuildings = tiles.Select(tile => tile.Site).Where(FieldExpedition.SurveyBuildings.Contains).ToHashSet();
            var deposits = tiles.Where(tile => !FieldExpedition.SurveyBuildings.Contains(tile.Site))
                .Select(tile => tile.Prefab).Where(prefab => prefab != null).Distinct().ToArray();
            bool anyCart = tiles.Any(tile => tile.Site == FieldSite.Carts);
            surveyResources = FieldExpedition.ResourceIds.Select(ResourceCatalog.Find).Where(resource => resource != null &&
                (resource.Id == "Cart" ? anyCart : deposits.Any(prefab => Reconnaissance.Produces(prefab, resource)))).ToHashSet();
        }
        private bool CanSurvey(Reconnaissance.Target target) =>
            target.IsBuilding ? surveyBuildings.Contains(target.Building) : surveyResources.Contains(target.Resource);
        private void PruneSurveyTargets()
        {
            RefreshSurveyMap();
            draftTargets.RemoveAll(t => !CanSurvey(t));
            if (confirmedTargets.RemoveAll(t => !CanSurvey(t)) > 0) SaveTargets();
        }
        private static bool HasLessonTarget(List<Reconnaissance.Target> list) => list.Exists(LessonTarget);

        private bool OpenReconnaissance(bool editTarget = false)
        {
            if (reconOverlay != null) return true;
            LoadTargetsForDay();
            PruneSurveyTargets();
            editingScoutTarget = editTarget;
            draftTargets.Clear();
            draftTargets.AddRange(AvailableConfirmedTargets);
            GameFoundation.Quests.RequiredTutorialLessons.Queue("recon");
            var resources = FieldExpedition.ResourceIds.Select(ResourceCatalog.Find).Where(r=>r?.resourceIcon!=null && surveyResources.Contains(r))
                .Select(r=>(resource:r,building:FieldSite.Empty)).ToList();
            foreach (var site in FieldExpedition.SurveyBuildings.Where(surveyBuildings.Contains)) resources.Add((null, site));
            if (resources.Count == 0) return false;

            var theme = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
            var overlay = ReconRect(transform, "Reconnaissance overlay", Vector2.zero, Vector2.zero);
            visibleTargetPicker = reconOverlay = overlay.gameObject;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.SetAsLastSibling();
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
            const int columns = 7;
            const float step = 96;
            int resourceCount = resources.Count(item => item.building == FieldSite.Empty);
            int resourceRows = Mathf.CeilToInt(resourceCount / (float)columns);
            int buildingCount = resources.Count - resourceCount;
            const float resourceTop = 130;
            float buildingHeader = resourceTop + (resourceRows - 1) * 74 + 72;
            float buildingTop = buildingHeader + 58;
            float height = (buildingCount > 0 ? buildingTop : resourceTop + (resourceRows - 1) * 74) + 134;
            var window = FieldControls.Dialog(overlay, Tr("base.recon.name", "Пост разведки"), 816, height,
                () => CloseReconnaissance(true));
            ReconLabel(window, GameText.Get("Ресурсы"), new Vector2(680, 36), new Vector2(0, height / 2 - 79), 24);
            if (buildingCount > 0)
                ReconLabel(window, GameText.Get("Здания"), new Vector2(680, 36), new Vector2(0, height / 2 - buildingHeader), 24);
            var okay = ReconButton(window, theme, "OK", new Vector2(210, 60), new Vector2(120, -height / 2 + 52));
            bool CanConfirm() => !GuidedReconnaissance || HasLessonTarget(draftTargets);
            okay.interactable = CanConfirm();
            GameFoundation.Quests.QuestTutorialArrow.Attach(okay, () => HasLessonTarget(draftTargets) && GuidedReconnaissance, stepId: "survey.confirm");
            okay.onClick.AddListener(() =>
            {
                if (!CanConfirm()) return;
                ConfirmTargets();
                if (!editingScoutTarget) { Depart(confirmedTargets); return; }
                CloseReconnaissance(true);
                Refresh();
            });
            var cancel = ReconButton(window, theme, Tr("base.recon.cancel", "Отмена"), new Vector2(210, 60),
                new Vector2(-120, -height / 2 + 52));
            cancel.onClick.AddListener(() => CloseReconnaissance(true));
            var styles = new List<(Reconnaissance.Target target, Button button, PopupChoiceRowStyle style)>();
            var heading = window.Find("Title").GetComponent<TMPro.TMP_Text>();
            int limit = AvailableTargetLimit;
            var choices = new List<Button>();
            void RefreshChoices()
            {
                heading.text = Tr("field.scout.targets", "Цели разведки") + "   " + draftTargets.Count + " / " + limit;
                foreach (var entry in styles)
                {
                    bool selected = draftTargets.Contains(entry.target);
                    entry.style.SetSelected(selected);
                    entry.button.interactable = (!GuidedReconnaissance || LessonTarget(entry.target)) &&
                        (selected || limit == 1 || draftTargets.Count < limit);
                }
                okay.interactable = CanConfirm();
                FieldControls.ConfineNavigation(choices);
            }
            for (int i = 0; i < resources.Count; i++)
            {
                var (resource, building) = resources[i];
                bool isBuilding = building != FieldSite.Empty;
                int column = isBuilding ? i - resourceCount : i % columns;
                int row = i / columns;
                int inRow = isBuilding ? buildingCount : Mathf.Min(columns, resourceCount - row * columns);
                float offset = isBuilding ? buildingTop : resourceTop + row * 74;
                var cell = ReconRect(window, isBuilding ? building.ToString() : resource.Id, new Vector2(86, 66),
                    new Vector2((column - (inRow - 1) * .5f) * step, height / 2 - offset));
                var surface = cell.gameObject.AddComponent<Image>();
                var button = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = surface;
                var target = new Reconnaissance.Target(resource, building);
                bool learningOre = GuidedReconnaissance;
                button.interactable = !learningOre || LessonTarget(target);
                if (LessonTarget(target))
                    GameFoundation.Quests.QuestTutorialArrow.Attach(button, () => !HasLessonTarget(draftTargets) &&
                        GuidedReconnaissance, pointFromLeft: column == 0, stepId: CraftLesson ? (LessonWorkshop == FieldSite.Armory ? "survey.armory" : "survey.sawmill") : "survey.ore");
                choices.Add(button);
                BaseDisabledButtonHint.Set(button, BaseDisabledButtonHint.Reason.Resources,
                    actionDetail: isBuilding ? FieldExpedition.Name(building) : resource.DisplayName, aboveTarget: isBuilding);
                var style = new PopupChoiceRowStyle(button, surface);
                styles.Add((target, button, style));
                var icon = ReconRect(cell, "Resource icon", Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
                ResourceIconSizing.Apply(icon, building==FieldSite.Empty?resource.resourceIcon:FieldExpedition.Settings.BuildingSprite(building));

                icon.raycastTarget = false;
                button.onClick.AddListener(() =>
                {
                    if (!draftTargets.Remove(target))
                    {
                        if (limit == 1) draftTargets.Clear();
                        if (draftTargets.Count < limit) draftTargets.Add(target);
                    }
                    RefreshChoices();
                });
            }
            choices.Add(cancel);
            choices.Add(okay);
            choices.Add(window.Find("Close").GetComponent<Button>());
            RefreshChoices();
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
            return true;
        }

        private void CloseReconnaissance(bool restoreFocus)
        {
            if (reconOverlay == null) return;
            reconOverlay.SetActive(false);
            Destroy(reconOverlay);
            reconOverlay = null;
            draftTargets.Clear();
            if (restoreFocus) EventSystem.current?.SetSelectedGameObject(editingScoutTarget ? chooseTarget.gameObject : travelButton.gameObject);
            editingScoutTarget = false;
        }

        private Button ReconButton(RectTransform parent, ButtonVisualTheme theme, string caption, Vector2 size, Vector2 position)
        {
            var rect = ReconRect(parent, caption, size, position);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = theme.textButtonSprite;
            image.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<UnifiedButtonFeedback>();
            ReconLabel(rect, caption, size - new Vector2(16, 8), Vector2.zero, 24);
            return button;
        }

        private Text ReconLabel(RectTransform parent, string value, Vector2 size, Vector2 position, int fontSize)
        {
            var label = ReconRect(parent, "Caption", size, position).gameObject.AddComponent<Text>();
            label.font = title.font;
            label.fontSize = fontSize;
            label.color = description.color;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private static RectTransform ReconRect(Transform parent, string name, Vector2 size, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
