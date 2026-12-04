using System;
using System.Linq;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>Scene-authored destination list and details share the same location data as the former tooltip.</summary>
    public sealed partial class PortalPopupView : MonoBehaviour
    {
        [Serializable] public sealed class ResourceRow
        {
            public GameObject root;
            public Image icon;
            public Text abundance;
        }
        public PortalLocationRow[] locations;
        public Button closeButton, travelButton;
        [SerializeField] private GameFoundation.Tutorials.TutorialStep departHint;
        internal void CompleteDepartureHint() => departHint?.Complete();
        public Text portalLevel, title, description, status, travelLabel;
        public Image[] dangerSkulls;
        public ResourceRow[] resourceRows;
        public Color readyColor = new(.58f, .77f, .52f);
        public Color lockedColor = new(.84f, .68f, .45f);
        public PortalLocationDefinition Selected { get; private set; }
        public bool expeditionLayout;
        private PortalExpeditionPanel expedition;
        private DayCycleService day;
        private LocalizationService localization;

        internal void EnsureResourceRows(int size)
        {
            int existing = resourceRows.Length;
            if (existing == 0 || existing >= size) return;
            var template = resourceRows[0];
            Array.Resize(ref resourceRows, size);
            for (int i = existing; i < size; i++)
            {
                var root = Instantiate(template.root, template.root.transform.parent);
                root.name = $"Resource {i + 1}";
                root.transform.localScale = template.root.transform.localScale;
                resourceRows[i] = new ResourceRow
                {
                    root = root,
                    icon = root.GetComponentsInChildren<Image>(true).First(image => image.gameObject != root),
                    abundance = root.GetComponentInChildren<Text>(true)
                };
            }
        }

        private void OnEnable()
        {
            foreach (var upgrade in GetComponentsInChildren<BuildingUpgradeButton>(true))
                upgrade.transform.parent.gameObject.SetActive(false);
            if (expeditionLayout && expedition == null) expedition = new PortalExpeditionPanel(this);
            GlobalResourceManager.OnResourceChanged += OnResourceChanged;
            // Runtime UnityEvent listeners are lost when scripts reload in Play Mode.
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
            travelButton.onClick.RemoveListener(Travel);
            travelButton.onClick.AddListener(Travel);
            GameFoundation.Quests.QuestTutorialArrow.Attach(travelButton, () => reconOverlay == null &&
                travelButton.IsInteractable() && !(CraftLesson && Selected?.LocationId != LessonLocation && !GameFoundation.Quests.RequiredTutorialProgress.PreparingForRuins) && !(GuidedReconnaissance && Reconnaissance.Level > 0 && !HasLessonTarget(confirmedTargets)) &&
                (GameFoundation.Quests.RequiredTutorialProgress.MilitarySortie || GameFoundation.Quests.RequiredTutorialProgress.TowerSortie ||
                 GameFoundation.Quests.StartingExpeditionQuests.Active("smithy_materials") ||
                 GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance") ||
                 GameFoundation.Quests.RequiredTutorialProgress.CraftPractice), pointFromLeft: true);
            GameFoundation.Quests.QuestTutorialArrow.AttachHint(travelButton, departHint, () =>
                travelButton.IsInteractable() && reconOverlay == null && aidOverlay == null &&
                !ResidentAdmissionWarning.IsOpen && PopupMotion.IsTopWindow(gameObject), (RectTransform)closeButton.transform.parent);
            foreach (var row in locations) if (row != null) row.Bind(this);
            BuildingUpgradeService.Changed += Refresh;
            WeaponRingDiagram.SectorUpgradesChanged += Refresh;
            CraftProduction.Changed += Refresh;
            Subscribe();
            Refresh();
        }
        private void Start() { Subscribe(); Refresh(); }
        private void Subscribe()
        {
            if (day == null && DayCycleService.Instance != null) { day = DayCycleService.Instance; day.Changed += Refresh; }
            if (localization == null && LocalizationService.Instance != null) { localization = LocalizationService.Instance; localization.LanguageChanged += Refresh; }
        }
        private void OnDisable()
        {
            CloseCrownAid(false);
            CloseReconnaissance(false);
            selectionDay = -1;
            Selected = null;
            confirmedTargets.Clear();
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
            closeButton.onClick.RemoveListener(Close);
            travelButton.onClick.RemoveListener(Travel);
            BuildingUpgradeService.Changed -= Refresh;
            WeaponRingDiagram.SectorUpgradesChanged -= Refresh;
            CraftProduction.Changed -= Refresh;
            if (day != null) day.Changed -= Refresh;
            if (localization != null) localization.LanguageChanged -= Refresh;
            day = null; localization = null;
        }
        private void OnResourceChanged(ResourceType _, int __) => Refresh();
        public void Close()
        {
            if (ResidentAdmissionWarning.IsOpen) ResidentAdmissionWarning.Cancel();
            else if (aidOverlay != null) CloseCrownAid(true);
            else if (reconOverlay != null) CloseReconnaissance(true);
            else PopupMotion.Hide(gameObject);
        }
        public void Select(PortalLocationDefinition location)
        {
            if (location == null || !locations.Any(row => row != null && row.location == location)) return;
            if (expeditionLayout) FieldExpedition.SetDanger(location.DangerSkulls);
            Selected = location;
            Refresh();
        }
        public void Refresh()
        {
            if (locations == null || locations.Length == 0) return;
            if (expeditionLayout && Selected == null)
                Selected = DayCycleService.GetPortalLocations().LastOrDefault(l => l.DangerSkulls <= FieldExpedition.Danger);
            if (Selected == null)
                Selected = locations.FirstOrDefault(row => row != null && row.location != null && row.location.LocationId == DayCycleService.CurrentPortalLocationId)?.location
                    ?? locations.FirstOrDefault(row => row != null && row.location != null)?.location;
            if (Selected == null) return;
            if(!expeditionLayout)
            {
                foreach (var row in locations)
                    if (row != null && row.location != null) row.Refresh(Selected);
                var destinations = DayCycleService.GetPortalLocations();
                portalLevel.text = string.Format(Tr("base.portal.destinations_open", "Открыто локаций: {0} / {1}"),
                    destinations.Count(PortalProgression.IsUnlocked), destinations.Count);
                title.text = PortalProgression.Name(Selected);
                description.text = ExpeditionLocationRules.Description(Selected.LocationId) ?? Tr(Selected.DescriptionKey, Selected.FallbackDescription);
                for (int i = 0; i < dangerSkulls.Length; i++)
                    if (dangerSkulls[i] != null) dangerSkulls[i].gameObject.SetActive(i < Selected.DangerSkulls);
                var hints = Selected.Resources.Where(h => h?.resource != null && h.abundanceKey != "base.portal.abundance.absent").ToArray();
                for (int i = 0; i < resourceRows.Length; i++)
                {
                    var row = resourceRows[i];
                    var hint = hints.ElementAtOrDefault(i);
                    row.root.SetActive(hint != null);
                    if (hint == null) continue;
                    ResourceIconSizing.Apply(row.icon, hint.resource.resourceIcon);
                    row.abundance.text = Tr(hint.abundanceKey, hint.fallbackAbundance);
                    row.abundance.color = PortalResourceAbundance.ColorFor(hint.abundanceKey);
                }
            }
            bool unlocked = expeditionLayout ? !DangerPreviewLocked : PortalProgression.IsUnlocked(Selected);
            if (!unlocked && !expeditionLayout) description.text = AccessRequirement(Selected);
            string lockedReason = unlocked ? null : expeditionLayout ? DangerLockTitle : AccessRequirement(Selected);
            var service = DayCycleService.Instance;
            bool entered = service?.EnteredToday == true;
            bool partyReady = service?.HasExpeditionParty == true;
            bool lacksParty = unlocked && !entered && !partyReady;
            travelButton.interactable = unlocked && !entered && partyReady;
            BaseDisabledButtonHint.Set(travelButton, entered ? BaseDisabledButtonHint.Reason.TravelUsed :
                BaseDisabledButtonHint.Reason.PortalLevel,
                reasonText: lacksParty ? PartyRequirementText : !entered ? lockedReason : null);
            travelLabel.text = Tr("base.portal.depart", GameFoundation.Localization.GameText.Get("Отправиться"));
            status.text = entered ? Tr("base.portal.travel_used", "Сегодня вы уже пользовались порталом.") : !unlocked ? Tr("base.portal.exploration_locked", "Заблокировано") :
                lacksParty ? PartyRequirementText : Tr("base.portal.travel_once", "Путешествовать через портал можно только один раз в день.");
            status.color = travelButton.interactable ? readyColor : lockedColor;
            expedition?.Refresh();
            RefreshCrownAid();
            RefreshFieldPortal();
        }

        internal static string AccessRequirement(PortalLocationDefinition location)
        {
            var p = FieldExpedition.Settings.UnlockProgress(location.DangerSkulls);
            return string.Format(Tr("field.danger.upgrades", "Улучшения оружия башни: {0} / {1}"), p.upgrades, p.requiredUpgrades);
        }

        public void Travel()
        {
            if (DangerPreviewLocked || PortalCloudTransition.IsLoading || (travelButton != null && !travelButton.IsInteractable())) return;
            var destination = Selected;
            if (destination != null && ExpeditionLocationRules.TryIntroduce(destination.LocationId, () =>
                { if (this != null && isActiveAndEnabled && Selected == destination) ContinueTravel(); })) return;
            ContinueTravel();
        }

        private void ContinueTravel()
        {
            if (Reconnaissance.Level > 0)
            {
                LoadTargetsForDay();
                PruneSurveyTargets();
                var targets = AvailableConfirmedTargets;
                if (GuidedReconnaissance && !HasLessonTarget(targets))
                {
                    OpenReconnaissance();
                    return;
                }
                if (targets.Count < AvailableTargetLimit)
                {
                    ResidentAdmissionWarning.Show(transform, travelButton, "field.scout.partial",
                        () => Depart(AvailableConfirmedTargets), "field.scout.targets");
                    return;
                }
                Depart(targets);
                return;
            }
            Depart(new System.Collections.Generic.List<Reconnaissance.Target>());
        }

        private void Depart(System.Collections.Generic.List<Reconnaissance.Target> targets)
        {
            if (DangerPreviewLocked) return;
            if (Reconnaissance.Level > 0 && GuidedReconnaissance && !HasLessonTarget(targets)) return;
            var service = DayCycleService.Instance;
            var router = FindFirstObjectByType<RunSceneRouter>();
            if (service == null || router == null || Selected == null || !router.CanEnterRun) return;
            var site = service.Portals.FirstOrDefault(s => s.locationId == Selected.LocationId);
            if (service.Enter(site))
            {
                CompleteDepartureHint();
                Reconnaissance.Prepare(targets);
                CloseReconnaissance(false);
                router.EnterRun();
            }
            else Refresh();
        }
        internal static string PartyRequirementText =>
            Tr("portal.aid.minimum", "Для вылазки нужны два свободных жителя и одна телега.");


        public static string Tr(string key, string fallback)
        {
            var value = LocalizationService.Instance?.Get(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value;
        }
    }
}
