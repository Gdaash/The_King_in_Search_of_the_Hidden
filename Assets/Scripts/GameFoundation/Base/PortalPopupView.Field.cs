using System.Linq;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class PortalPopupView
    {
        private TMP_Text fieldDanger, locationName, mapCaption, resourcesCaption, scoutCaption, scoutMessage;
        private Image[] fieldDangerSkulls;
        private Button improveScout, extraTargets, contracts, chooseTarget;
        private readonly Image[] targetIcons = new Image[Reconnaissance.Maximum];
        private TMP_Text targetCaption, targetPrompt;
        private int displayedDanger = -1, displayedSeed;
        private string displayedLanguage;
        private (PortalLocationDefinition location, Button button, PopupChoiceRowStyle style, Image icon, GameObject padlock)[] destinationButtons;
        private bool DangerPreviewLocked => expeditionLayout && !PortalProgression.IsUnlocked(Selected);
        private string DangerLockTitle => Tr("base.portal.exploration_locked", "Заблокировано");
        private GameObject dangerLock;
        private TMP_Text lockTitle, upgradeProgress;
        private CanvasGroup resourceList;
        internal void InstallFieldPortal(RectTransform map,RectTransform post,RectTransform list,Text oldCaption)
        {
            if(list!=null)list.gameObject.SetActive(false);
            if(oldCaption!=null)oldCaption.gameObject.SetActive(false);
            foreach(Transform child in post)child.gameObject.SetActive(false);
            portalLevel.gameObject.SetActive(false);
            var mapControls=FieldControls.Panel(map,"Field Map Settings");
            mapCaption=mapControls.Find("Title").GetComponent<TMP_Text>();
            locationName = mapControls.Find("Location name").GetComponent<TMP_Text>();
            destinationButtons = DayCycleService.GetPortalLocations().Select(location =>
            {
                var button = FieldControls.Bind(mapControls.Find("Destinations") as RectTransform, location.LocationId, () => Select(location));
                GameFoundation.Quests.QuestTutorialArrow.Attach(button, () => CraftLesson && Selected?.LocationId != LessonLocation &&
                    location.LocationId == LessonLocation && !GameFoundation.Quests.RequiredTutorialProgress.PreparingForRuins, pointFromLeft: true);
                var icon = button.transform.Find("Icon").GetComponent<Image>();
                ResourceIconSizing.Apply(icon, location.MapIcon);
                return (location, button, new PopupChoiceRowStyle(button, button.GetComponent<Image>()), icon,
                    button.transform.Find("Lock").gameObject);
            }).ToArray();
            fieldDanger=mapControls.Find("Danger").GetComponent<TMP_Text>();
            fieldDangerSkulls = mapControls.Find("Danger skulls").GetComponentsInChildren<Image>();
            resourcesCaption=mapControls.Find("Resources").GetComponent<TMP_Text>();
            resourceList = mapControls.Find("Resource rows").GetComponent<CanvasGroup>();
            dangerLock = mapControls.Find("Danger lock").gameObject;
            lockTitle = dangerLock.transform.Find("Title").GetComponent<TMP_Text>();
            upgradeProgress = dangerLock.transform.Find("Upgrades").GetComponent<TMP_Text>();
            InstallResourceGroups();
            var scout=FieldControls.Panel(post,"Field Scout Post");
            scoutCaption=scout.Find("Title").GetComponent<TMP_Text>();
            scoutMessage=scout.Find("Description").GetComponent<TMP_Text>();
            improveScout=FieldControls.Bind(scout,"Upgrade",()=>{Reconnaissance.BuildOrUpgrade();Refresh();});
            GameFoundation.Quests.QuestTutorialArrow.Attach(improveScout,()=>GameFoundation.Quests.RequiredTutorialProgress.ScoutConstruction, stepId: "survey.build");
            extraTargets = FieldControls.Bind(scout, "Extra targets", () => { Reconnaissance.BuyTargetSlot(); Refresh(); });
            chooseTarget = FieldControls.Bind(scout, "Target", () => OpenReconnaissance(true));
            GameFoundation.Quests.QuestTutorialArrow.Attach(chooseTarget, () => reconOverlay == null && !GameFoundation.Quests.RequiredTutorialProgress.CampConstruction && GuidedReconnaissance && Reconnaissance.Level > 0 && !HasLessonTarget(confirmedTargets), stepId: "survey.target");
            GameFoundation.Quests.QuestTutorialArrow.Attach(closeButton, () => reconOverlay == null &&
                GameFoundation.Quests.RequiredTutorialProgress.CampConstruction, true, "survey.camp");
            targetCaption = chooseTarget.transform.Find("Caption").GetComponent<TMP_Text>();
            targetPrompt = chooseTarget.transform.Find("Empty").GetComponent<TMP_Text>();
            for (int i = 0; i < targetIcons.Length; i++)
                targetIcons[i] = chooseTarget.transform.Find("Icon " + i).GetComponent<Image>();
            new GameFoundation.UI.PopupChoiceRowStyle(chooseTarget, chooseTarget.GetComponent<Image>());
            contracts=FieldControls.Bind(scout,"Contracts",()=>{
                if (!Reconnaissance.ContractsUnlocked) { Reconnaissance.BuyContracts(); Refresh(); return; }
                var district=FindFirstObjectByType<MilitaryBuildingsController>();
                district?.OpenReconContracts(()=>{UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(contracts.gameObject);Refresh();});});
        }
        private void RefreshDangerLock()
        {
            bool locked = DangerPreviewLocked;
            dangerLock.SetActive(locked);
            resourceList.interactable = resourceList.blocksRaycasts = !locked;
            if (!locked) return;
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(resourceList.transform))
                destinationButtons.First(item => item.location == Selected).button.Select();
            var p = FieldExpedition.Settings.UnlockProgress(Selected.DangerSkulls);
            lockTitle.text = DangerLockTitle;
            upgradeProgress.text = string.Format(Tr("field.danger.upgrades", "Улучшения оружия башни: {0} / {1}"), p.upgrades, p.requiredUpgrades);
            var theme = FieldControls.Theme;
            upgradeProgress.color = p.upgrades >= p.requiredUpgrades ? theme.positiveLabelColor : theme.negativeLabelColor;
        }
        private void RefreshFieldPortal()
        {
            if(fieldDanger==null)return;
            int danger=Selected.DangerSkulls,seed=FieldExpedition.Seed;
            RefreshDangerLock();
            mapCaption.text = GameText.Get("Карта");
            mapCaption.color = scoutCaption.color = FieldControls.Theme.popupTitleColor;
            locationName.text = PortalProgression.Name(Selected);
            foreach (var item in destinationButtons)
            {
                bool open = PortalProgression.IsUnlocked(item.location);
                item.style.SetSelected(item.location == Selected);
                item.padlock.SetActive(!open);
                item.icon.color = open ? Color.white : new Color(.65f, .65f, .65f);
                BaseDisabledButtonHint.Set(item.button, BaseDisabledButtonHint.Reason.PortalLevel,
                    actionDetail: PortalProgression.Name(item.location));
            }
            fieldDanger.text=GameText.Get("Опасность")+" "+danger;
            resourcesCaption.text=GameText.Get("Источники ресурсов на карте");
            string language=LocalizationService.Instance?.Language;
            if(danger!=displayedDanger || seed!=displayedSeed || language!=displayedLanguage)
            {
                // The first skull is always lit. The other slots use their authored dim sprite by default.
                var lit = fieldDangerSkulls[0].sprite;
                for (int i = 1; i < fieldDangerSkulls.Length; i++)
                    fieldDangerSkulls[i].overrideSprite = i < danger ? lit : null;
                displayedDanger=danger;displayedSeed=seed;displayedLanguage=language;
                var config=FieldExpedition.Settings;
                RefreshResourceGroups(Selected, config.EmptyPercentage(seed, danger));
            }
            int level=Reconnaissance.Level;
            scoutCaption.text=GameText.Get("Пост разведки");
            LoadTargetsForDay();
            if (level > 0) PruneSurveyTargets();
            bool built = level > 0;
            scoutMessage.text = built ? string.Format(Tr("field.scout.capacity", "Целей: {0} / 3   Источников: {1} / 3"),
                Reconnaissance.TargetLimit, Reconnaissance.MarkerCount) : GameText.Get("Не построено");
            extraTargets.gameObject.SetActive(built);
            contracts.gameObject.SetActive(built);
            chooseTarget.gameObject.SetActive(built);
            if (!built)
            {
                SetPrice(improveScout,GameText.Get("Построить"),Reconnaissance.NextCost,Reconnaissance.CanBuildOrUpgrade);
                return;
            }
            ScoutUpgrade(improveScout, Tr("field.scout.addmark", "+1 источник"), Reconnaissance.MarkerCount, Reconnaissance.NextCost,
                Tr("field.scout.source_hint", "Разведчики отметят ещё один ближайший источник каждой выбранной цели."));
            ScoutUpgrade(extraTargets, Tr("field.scout.addtarget", "+1 цель"), Reconnaissance.TargetLimit, Reconnaissance.TargetPrice,
                Tr("field.scout.target_hint", "Можно выбрать ещё один вид ресурса или здания для той же вылазки."));
            bool unlocked = Reconnaissance.ContractsUnlocked;
            var price = unlocked ? null : FieldExpedition.Settings.contractsPrice;
            SetPrice(contracts, unlocked ? GameText.Get("Задания на вылазку") : Tr("field.scout.buy_contracts", "Открыть задания"), price, unlocked || BuildingUpgradeService.CanPurchaseDistrictCost(price));
            BaseDisabledButtonHint.Set(contracts, BaseDisabledButtonHint.Reason.Resources, actionDetail: unlocked ?
                GameText.Get("Выбрать задание") : Tr("field.scout.unlock_contracts", "Открывает выбор задания на вылазку."));
            var selected = AvailableConfirmedTargets;
            targetCaption.text = string.Format(Tr("field.scout.selected_targets", "Выбрано целей: {0} / {1}"),
                selected.Count, AvailableTargetLimit);
            targetPrompt.text = GameText.Get("Выбрать цель разведки");
            targetPrompt.gameObject.SetActive(selected.Count == 0);
            for (int i = 0; i < targetIcons.Length; i++)
            {
                var image = targetIcons[i];
                image.gameObject.SetActive(i < selected.Count);
                if (i >= selected.Count) continue;
                ResourceIconSizing.Apply(image, selected[i].Icon);
                image.rectTransform.anchoredPosition = new Vector2((i - (selected.Count - 1) * .5f) * 78, -22);
            }
            string names = string.Join(", ", selected.Select(t => t.IsBuilding ? FieldExpedition.Name(t.Building) : t.Resource.DisplayName));
            BaseDisabledButtonHint.Set(chooseTarget, BaseDisabledButtonHint.Reason.Resources, actionDetail:
                selected.Count == 0 ? targetPrompt.text : names);
        }

        private static void ScoutUpgrade(Button button, string caption, int current, BuildingUpgradeCatalog.Level price, string hint)
        {
            bool full = current >= Reconnaissance.Maximum;
            SetPrice(button, full ? caption + "   3 / 3" : caption, price, !full && BuildingUpgradeService.CanPurchaseDistrictCost(price));
            BaseDisabledButtonHint.Set(button, full ? BaseDisabledButtonHint.Reason.Maximum : BaseDisabledButtonHint.Reason.Resources, actionDetail: hint);
        }

        private static void SetPrice(Button button,string caption,BuildingUpgradeCatalog.Level cost,bool enabled)
        {
            var label=button.transform.Find("Caption").GetComponent<TMP_Text>();
            label.text=caption;
            bool combine = cost?.resourceA != null && cost.resourceA == cost.resourceB;
            int secondCost = combine ? 0 : cost?.costB ?? 0;
            int firstCost = (cost?.costA ?? 0) + (combine ? cost.costB : 0);
            float width = cost == null ? 420 : secondCost > 0 ? 220 : 304;
            label.rectTransform.sizeDelta = new Vector2(width, 54);
            label.rectTransform.anchoredPosition = new Vector2(cost == null ? 0 : -208 + width * .5f, 0);
            void ShowAmount(int index,ResourceType resource,int count,float x)
            {
                var slot=(RectTransform)button.transform.Find("Price "+index);
                slot.gameObject.SetActive(resource!=null && count>0);
                if(!slot.gameObject.activeSelf)return;
                slot.anchoredPosition=new Vector2(x,0);
                ResourceIconSizing.Apply(slot.Find("Icon").GetComponent<Image>(),resource.resourceIcon);
                var amount = slot.Find("Amount").GetComponent<TMP_Text>();
                amount.text = count.ToString();
                amount.color = ButtonVisualTheme.PriceColor(resource, count);
            }
            ShowAmount(0, cost?.resourceA, firstCost, secondCost > 0 ? 49 : 129);
            ShowAmount(1, cost?.resourceB, secondCost, 136);
            button.interactable=enabled;
        }
    }
}
