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
        private ResourceType reconTarget;
        private FieldSite scoutBuilding;
        private bool reconBrowsingContracts;
        private static bool GuidedReconnaissance => GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance") ||
            GameFoundation.Quests.RequiredTutorialProgress.TowerSortie;

        private bool OpenReconnaissance()
        {
            if (reconOverlay != null) return true;
            GameFoundation.Quests.RequiredTutorialLessons.Queue("recon");
            var resources = FieldExpedition.ResourceIds.Select(ResourceCatalog.Find).Where(r=>r?.resourceIcon!=null)
                .Select(r=>(resource:r,building:FieldSite.Empty)).ToList();
            if(Reconnaissance.SurveyBuildings)foreach(var site in FieldExpedition.Workshops)
                resources.Add((ResourceCatalog.Find(FieldExpedition.IconId(site)),site));
            if (resources == null || resources.Count == 0) return false;

            var theme = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
            var overlay = ReconRect(transform, "Reconnaissance overlay", Vector2.zero, Vector2.zero);
            reconOverlay = overlay.gameObject;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.SetAsLastSibling();
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
            int rows = Mathf.CeilToInt(resources.Count/6f);
            int firstRowCount = Mathf.CeilToInt(resources.Count/(float)rows);
            const float resourceRowStride = 88;
            float height = 390 + rows * resourceRowStride;
            var window = ReconRect(overlay, "Window", new Vector2(816, height), Vector2.zero);
            window.gameObject.AddComponent<CanvasWindowFit>();
            var frame = window.gameObject.AddComponent<Image>();
            frame.sprite = theme.popupPanelSprite;
            frame.type = Image.Type.Sliced;
            ReconLabel(window, Tr("base.recon.name", "Пост разведки"), new Vector2(650, 44),
                new Vector2(0, height / 2 - 45), 32).color = title.color;
            ReconLabel(window, GameText.Get("Что ищем?"), new Vector2(650, 48),
                new Vector2(0, height / 2 - 97), 24);

            var okay = ReconButton(window, theme, "OK", new Vector2(210, 60), new Vector2(120, -height / 2 + 52));
            okay.interactable = false;
            GameFoundation.Quests.QuestTutorialArrow.Attach(okay, () => reconTarget?.Id == "MagicOre" &&
                GuidedReconnaissance);
            okay.onClick.AddListener(() => Depart(reconTarget));
            var cancel = ReconButton(window, theme, Tr("base.recon.cancel", "Отмена"), new Vector2(210, 60),
                new Vector2(-120, -height / 2 + 52));
            cancel.onClick.AddListener(() => CloseReconnaissance(true));
            PopupChoiceRowStyle selected = null;
            var choices = new List<Button>();
            for (int i = 0; i < resources.Count; i++)
            {
                var (resource, building) = resources[i];
                int row = i / firstRowCount;
                int inRow = Mathf.Min(firstRowCount,resources.Count-row*firstRowCount);
                int column = i % firstRowCount;
                var cell = ReconRect(window, resource.Id, new Vector2(106, 72),
                    new Vector2((column - (inRow - 1) * .5f) * 120, height / 2 - 171 - row * resourceRowStride));
                var surface = cell.gameObject.AddComponent<Image>();
                var button = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = surface;
                bool learningOre = GuidedReconnaissance;
                button.interactable = !learningOre || resource.Id == "MagicOre";
                if (resource.Id == "MagicOre")
                    GameFoundation.Quests.QuestTutorialArrow.Attach(button, () => reconTarget?.Id != resource.Id &&
                        GuidedReconnaissance, pointFromLeft: column == 0);
                choices.Add(button);
                BaseDisabledButtonHint.Set(button, BaseDisabledButtonHint.Reason.Resources, actionDetail: building==FieldSite.Empty ? resource.DisplayName : FieldExpedition.Name(building));
                var style = new PopupChoiceRowStyle(button, surface);
                style.SetSelected(false);
                var icon = ReconRect(cell, "Resource icon", Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
                ResourceIconSizing.Apply(icon, building==FieldSite.Empty?resource.resourceIcon:FieldExpedition.Settings.BuildingSprite(building));
                if(building!=FieldSite.Empty){icon.preserveAspect=true;icon.rectTransform.sizeDelta=new Vector2(56,56);}
                icon.raycastTarget = false;
                button.onClick.AddListener(() =>
                {
                    selected?.SetSelected(false);
                    selected = style;
                    style.SetSelected(true);
                    scoutBuilding=building;
                    reconTarget = building==FieldSite.Empty?resource:null;
                    okay.interactable = !GuidedReconnaissance || resource.Id == "MagicOre";
                });
            }
            var contractPanel = ReconRect(window, "Expedition contract", new Vector2(660, 164),
                new Vector2(0, -height / 2 + 177));
            contractPanel.gameObject.AddComponent<Image>().color = new Color32(39, 34, 48, 255);
            var condition = ReconLabel(contractPanel, "", new Vector2(632, 64), new Vector2(0, 41), 23);
            var contractButton = ReconButton(contractPanel, theme, "", new Vector2(312, 54), new Vector2(148, -39));
            var contractButtonLabel = contractButton.GetComponentInChildren<Text>();
            var rewards = new ExpeditionRewardStrip(ReconRect(contractPanel, "Rewards", new Vector2(300, 48),
                new Vector2(-140, -39)), condition);
            void RefreshContract()
            {
                var offer = ExpeditionContracts.Selected;
                if (offer != null && !ExpeditionContracts.Compatible(offer, Selected.LocationId))
                {
                    condition.text = Tr("expedition.rule.contract_unavailable", "Задание недоступно здесь. Смените его или отправьтесь без задания.");
                    contractButtonLabel.text = GameText.Get("Сменить задание");
                    rewards.Show(null);
                    return;
                }
                string location = offer == null ? "" : PortalProgression.Name(DayCycleService.GetPortalLocations()
                    .FirstOrDefault(item => item.LocationId == offer.location));
                condition.text = offer == null ? GameText.Get("Можно отправиться без задания") :
                    (string.IsNullOrEmpty(location) ? "" : location + " · ") + offer.Description;
                contractButtonLabel.text = GameText.Get(offer == null ? "Выбрать задание" : "Сменить задание");
                rewards.Show(offer);
            }
            RefreshContract();
            var focusGroup = overlay.gameObject.AddComponent<CanvasGroup>();
            contractButton.onClick.AddListener(() =>
            {
                var district = FindFirstObjectByType<MilitaryBuildingsController>();
                if (district == null || reconBrowsingContracts) return;
                reconBrowsingContracts = district.OpenReconContracts(() =>
                {
                    reconBrowsingContracts = false;
                    if (reconOverlay == null) return;
                    focusGroup.interactable = true;
                    RefreshContract();
                    EventSystem.current?.SetSelectedGameObject(contractButton.gameObject);
                });
                if (reconBrowsingContracts) focusGroup.interactable = false;
            });
            choices.Add(contractButton);
            choices.Add(cancel);
            choices.Add(okay);
            for (int i = 0; i < choices.Count; i++)
            {
                var previous = choices[(i + choices.Count - 1) % choices.Count];
                var next = choices[(i + 1) % choices.Count];
                choices[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = previous, selectOnRight = next,
                    selectOnUp = choices[Mathf.Max(0, i - firstRowCount)],
                    selectOnDown = choices[Mathf.Min(choices.Count - 1, i + firstRowCount)]
                };
            }
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
            return true;
        }

        private void CloseReconnaissance(bool restoreFocus)
        {
            if (reconOverlay == null) return;
            reconOverlay.SetActive(false);
            Destroy(reconOverlay);
            reconOverlay = null;
            reconTarget = null;
            scoutBuilding=FieldSite.Empty;
            reconBrowsingContracts = false;
            if (restoreFocus) EventSystem.current?.SetSelectedGameObject(travelButton.gameObject);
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
