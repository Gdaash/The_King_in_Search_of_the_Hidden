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
        public Text portalLevel, title, description, status, travelLabel;
        public Image[] dangerSkulls;
        public ResourceRow[] resourceRows;
        public Color readyColor = new(.58f, .77f, .52f);
        public Color lockedColor = new(.84f, .68f, .45f);
        public PortalLocationDefinition Selected { get; private set; }
        public bool expeditionLayout;
        private PortalExpeditionPanel expedition;
        private Sprite activeExpeditionSkull, inactiveExpeditionSkull;
        internal void SetExpeditionSkulls(Sprite active, Sprite inactive)
        {
            activeExpeditionSkull = active;
            inactiveExpeditionSkull = inactive;
        }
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
                travelButton.IsInteractable() &&
                (GameFoundation.Quests.RequiredTutorialProgress.MilitarySortie || GameFoundation.Quests.RequiredTutorialProgress.TowerSortie ||
                 GameFoundation.Quests.StartingExpeditionQuests.Active("first_expedition_supplies") ||
                 GameFoundation.Quests.StartingExpeditionQuests.Active("smithy_materials") ||
                 GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance") ||
                 GameFoundation.Quests.RequiredTutorialProgress.CraftPractice), pointFromLeft: true);
            foreach (var row in locations) if (row != null) row.Bind(this);
            BuildingUpgradeService.Changed += Refresh;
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
            CloseReconnaissance(false);
            confirmedResource = null;
            confirmedBuilding = FieldSite.Empty;
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
            closeButton.onClick.RemoveListener(Close);
            travelButton.onClick.RemoveListener(Travel);
            BuildingUpgradeService.Changed -= Refresh;
            CraftProduction.Changed -= Refresh;
            if (day != null) day.Changed -= Refresh;
            if (localization != null) localization.LanguageChanged -= Refresh;
            day = null; localization = null;
        }
        private void OnResourceChanged(ResourceType _, int __) => Refresh();
        public void Close()
        {
            if (reconOverlay != null) CloseReconnaissance(true);
            else PopupMotion.Hide(gameObject);
        }
        public void Select(PortalLocationDefinition location)
        {
            if (location == null || !locations.Any(row => row != null && row.location == location)) return;
            Selected = location;
            Refresh();
        }
        public void Refresh()
        {
            if (locations == null || locations.Length == 0) return;
            if(expeditionLayout) Selected=locations.FirstOrDefault(row=>row?.location?.LocationId=="forest")?.location;
            if (Selected == null)
                Selected = locations.FirstOrDefault(row => row != null && row.location != null && row.location.LocationId == DayCycleService.CurrentPortalLocationId)?.location
                    ?? locations.FirstOrDefault(row => row != null && row.location != null)?.location;
            if (Selected == null) return;
            if(!expeditionLayout)
            {
            foreach (var row in locations) if (row != null && row.location != null) row.Refresh(Selected);
            var destinations = DayCycleService.GetPortalLocations();
            portalLevel.text = string.Format(Tr("base.portal.destinations_open", "Открыто локаций: {0} / {1}"),
                destinations.Count(PortalProgression.IsUnlocked), destinations.Count);
            title.text = expeditionLayout ? PortalProgression.Name(Selected).ToUpperInvariant() : PortalProgression.Name(Selected);
            description.text = Tr(Selected.DescriptionKey, Selected.FallbackDescription);
            description.text = ExpeditionLocationRules.Description(Selected.LocationId) ?? description.text;
            for (int i = 0; i < dangerSkulls.Length; i++)
            {
                var skull = dangerSkulls[i];
                if (skull == null) continue;
                bool active = i < Selected.DangerSkulls;
                if (activeExpeditionSkull == null) skull.gameObject.SetActive(active);
                else
                {
                    skull.sprite = active ? activeExpeditionSkull : inactiveExpeditionSkull ?? activeExpeditionSkull;
                    skull.color = active || inactiveExpeditionSkull != null ? Color.white : new Color(.18f, .16f, .19f);
                }
            }
            var visibleResources = Selected.Resources.Where(hint => hint?.resource != null &&
                hint.abundanceKey != "base.portal.abundance.absent").ToArray();
            var mainResources = visibleResources.Where(hint => IsMainResource(hint.resource.Id)).ToArray();
            var craftResources = visibleResources.Where(hint => !IsMainResource(hint.resource.Id)).ToArray();
            for (int i = 0; i < resourceRows.Length; i++)
            {
                var row = resourceRows[i];
                var resource = expeditionLayout
                    ? (i < 5 ? mainResources.ElementAtOrDefault(i) : craftResources.ElementAtOrDefault(i - 5))
                    : visibleResources.ElementAtOrDefault(i);
                row.root.SetActive(resource != null);
                if (resource == null) continue;
                ResourceIconSizing.Apply(row.icon, resource.resource.resourceIcon);
                row.abundance.text = Tr(resource.abundanceKey, resource.fallbackAbundance);
                row.abundance.color = PortalResourceAbundance.ColorFor(resource.abundanceKey);
            }
            }
            bool unlocked = expeditionLayout || PortalProgression.IsUnlocked(Selected);
            if (!unlocked) description.text = AccessRequirement(Selected);
            var service = DayCycleService.Instance;
            bool entered = service?.EnteredToday == true;
            bool hasResidents = service?.HasExpeditionResidents == true;
            int freeResidents = CraftProduction.FreeResidents(ResourceCatalog.Find("Human"));
            string residentsHint = ExpeditionResidentsRequiredText + "\n" +
                string.Format(Tr("base.portal.free_residents", "Свободно сейчас: {0}"), freeResidents);
            bool lacksResidents = unlocked && !entered && !hasResidents;
            travelButton.interactable = unlocked && !entered && hasResidents;
            BaseDisabledButtonHint.Set(travelButton, entered ? BaseDisabledButtonHint.Reason.TravelUsed :
                BaseDisabledButtonHint.Reason.PortalLevel,
                reasonText: lacksResidents ? residentsHint : !unlocked && !entered ? AccessRequirement(Selected) : null);
            travelLabel.text = Tr("base.portal.depart", GameFoundation.Localization.GameText.Get("Отправиться"));
            status.text = entered ? Tr("base.portal.travel_used", "Сегодня вы уже пользовались порталом.") : !unlocked ? Tr("base.portal.exploration_locked", "Заблокировано") :
                lacksResidents ? ExpeditionResidentsRequiredText : Tr("base.portal.travel_once", "Путешествовать через портал можно только один раз в день.");
            status.color = travelButton.interactable ? readyColor : lockedColor;
            expedition?.Refresh();
            RefreshFieldPortal();
        }

        private static bool IsMainResource(string id) => id is "Wood" or "Berry" or "Stone" or "IronOre" or "MagicOre" or "Cart";

        internal static string AccessRequirement(PortalLocationDefinition location)
        {
            var previous = PortalProgression.PreviousDestination(location);
            return string.Format(Tr("base.portal.requires_hexes", "Откройте гексы в локации {0}: {1} / {2}"),
                PortalProgression.Name(previous), PortalProgression.OpenedHexes(previous), PortalProgression.HexesRequired);
        }

        public void Travel()
        {
            if (PortalCloudTransition.IsLoading || (travelButton != null && !travelButton.IsInteractable())) return;
            var destination = Selected;
            if (destination != null && ExpeditionLocationRules.TryIntroduce(destination.LocationId, () =>
                { if (this != null && isActiveAndEnabled && Selected == destination) ContinueTravel(); })) return;
            ContinueTravel();
        }

        private void ContinueTravel()
        {
            if (Reconnaissance.Level > 0)
            {
                bool hasTarget = confirmedResource != null || confirmedBuilding != FieldSite.Empty;
                if (hasTarget && (!GuidedReconnaissance || confirmedResource?.Id == "MagicOre"))
                {
                    scoutBuilding = confirmedBuilding;
                    Depart(confirmedResource);
                    return;
                }
                if (OpenReconnaissance()) return;
            }
            Depart(null);
        }

        private void Depart(ResourceType resource)
        {
            if (Reconnaissance.Level > 0 && GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance") && resource?.Id != "MagicOre") return;
            var service = DayCycleService.Instance;
            var router = FindFirstObjectByType<RunSceneRouter>();
            if (service == null || router == null || Selected == null || !router.CanEnterRun) return;
            var site = service.Portals.FirstOrDefault(s => s.locationId == Selected.LocationId);
            if (service.Enter(site))
            {
                Reconnaissance.Prepare(resource,scoutBuilding);
                CloseReconnaissance(false);
                router.EnterRun();
            }
            else Refresh();
        }
        internal static string ExpeditionResidentsRequiredText =>
            Tr("base.portal.minimum_residents", "Для вылазки необходимо два свободных человека.");

        public static string Tr(string key, string fallback)
        {
            var value = LocalizationService.Instance?.Get(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value;
        }
    }
}
