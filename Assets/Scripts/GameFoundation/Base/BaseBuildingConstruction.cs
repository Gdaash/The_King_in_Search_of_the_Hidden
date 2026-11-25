using GameFoundation.Localization;
using GameFoundation.Saves;
using GameFoundation.Quests;
using GameFoundation.MetaProgression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameFoundation.Audio;

namespace GameFoundation.Base
{
    public sealed class BaseBuildingConstruction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private string buildingId;
        [SerializeField] private ContentUnlockDefinition requiredUnlock;
        internal BaseBuildingConstruction DistrictUnlock { get; set; }
        [SerializeField] private bool districtInterior;
        internal bool DistrictInterior => districtInterior;
        public bool ConstructionUnlocked => DistrictUnlock != null && DistrictUnlock.ConstructionUnlocked || PlaytestSettings.TutorialsAndQuestsDisabled || ContentUnlocks.IsUnlocked(requiredUnlock);
        public ContentUnlockDefinition RequiredUnlock => requiredUnlock;
        public Button ConstructionButton => buildButton;
        [SerializeField] private string nameKey;
        [SerializeField, TextArea] private string fallbackName;
        [SerializeField] private string descriptionKey;
        [SerializeField, TextArea] private string fallbackDescription;
        [SerializeField] private Button buildingButton;
        [SerializeField] private Button buildButton;
        [SerializeField] private Text buildButtonLabel;
        // Keep the serialized names for existing prefab and balance-sheet references.
        [SerializeField, InspectorName("Ресурс 1")] private ResourceType wood;
        [SerializeField, Min(0), InspectorName("Количество ресурса 1")] private int woodCost = 1;
        [SerializeField, InspectorName("Ресурс 2")] private ResourceType stone;
        [SerializeField, Min(0), InspectorName("Количество ресурса 2")] private int stoneCost = 1;
        [SerializeField] private BuildingConstructionConfirmation confirmation;
        [SerializeField] private BuildingConstructionEffect constructionEffect;

        private bool built;
        private bool hovering;
        private bool languageSubscribed;
        private CanvasGroup availabilityGroup;
        private string SaveKey => "foundation.building." + buildingId + ".built";
        public bool IsBuilt => BuildingUpgradeService.IsBuilt(buildingId);
        public string BuildingId => buildingId;
        public string DisplayName => Tr(nameKey, fallbackName);
        private BuildingUpgradeCatalog.Level AuthoredCost => EntityBalance.Find(buildingId)?.building?.constructionCost;
        public ResourceType Wood => AuthoredCost != null ? AuthoredCost.resourceA : wood;
        public ResourceType Stone => AuthoredCost != null ? AuthoredCost.resourceB : stone;
        public int WoodCost => AuthoredCost?.costA ?? woodCost;
        public int StoneCost => AuthoredCost?.costB ?? stoneCost;
        public bool CanAffordConstruction => !built && ConstructionUnlocked && CanAfford();

        private void Awake()
        {
            availabilityGroup = GetComponent<CanvasGroup>();
            if (availabilityGroup == null) availabilityGroup = gameObject.AddComponent<CanvasGroup>();
            if (buildingButton == null) buildingButton = GetComponent<Button>();
            if (buildingId == "magic_library")
                QuestTutorialArrow.Attach(buildingButton, () => StartingExpeditionQuests.Active("first_weapon_enhancement") &&
                    !RequiredTutorialProgress.RingNeedsOre &&
                    !GameFoundation.UI.PopupMotion.AnyOpen);
            if (buildingId == "barracks")
                QuestTutorialArrow.Attach(buildingButton, () => ((RequiredTutorialProgress.NeedsRecruitment) ||
                    (StartingExpeditionQuests.Active("first_reconnaissance") && Reconnaissance.Level == 0 && Reconnaissance.CanBuildOrUpgrade)) &&
                    !GameFoundation.UI.PopupMotion.AnyOpen);
            built = IsBuilt;
            if (buildButton != null) buildButton.onClick.AddListener(RequestConstruction);
            QuestTutorialArrow.Attach(buildButton, () => StartingExpeditionQuests.GuideConstruction(buildingId) &&
                CanAffordConstruction && !GameFoundation.UI.PopupMotion.AnyOpen);
            Refresh();
        }

        private void OnEnable()
        {
            GlobalResourceManager.OnResourceChanged += OnResourceChanged;
            ContentUnlocks.Changed += Refresh;
            BuildingUpgradeService.Changed += Refresh;
            SubscribeLanguage();
            Refresh();
        }

        private void Start()
        {
            SubscribeLanguage();
            Refresh();
        }

        private void OnDisable()
        {
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
            ContentUnlocks.Changed -= Refresh;
            BuildingUpgradeService.Changed -= Refresh;
            if (languageSubscribed && LocalizationService.Instance != null)
                LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
            languageSubscribed = false;
            if (hovering) BuildingConstructionTooltip.Instance?.Hide();
            hovering = false;
        }

        private void OnDestroy()
        {
            if (buildButton != null) buildButton.onClick.RemoveListener(RequestConstruction);
        }

        private void RequestConstruction()
        {
            if (DistrictInterior || !CanAffordConstruction || confirmation == null) return;
            hovering = false;
            BuildingConstructionTooltip.Instance?.Hide();
            EventSystem.current?.SetSelectedGameObject(null);
            confirmation.Open(this);
        }

        public void ConfirmBuild() => Build(null);

        internal void Build(GameObject returnTo)
        {
            using var save = GameFoundation.Saves.SaveSlotPrefs.Batch();
            using var notification = GameFoundation.UI.GameNotifications.BeginAction();
            if (!CanAffordConstruction) return;
            GlobalResourceManager resources = GlobalResourceManager.Instance;
            if (WoodCost > 0 && !resources.TrySpendResource(Wood, WoodCost)) return;
            if (StoneCost > 0 && !resources.TrySpendResource(Stone, StoneCost))
            {
                if (WoodCost > 0) resources.AddResource(Wood, WoodCost);
                return;
            }
            built = true;
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Построено: ") + DisplayName, GameFoundation.UI.NotificationKind.Positive);
            GameAudioController.PlayUI(GameAudioCue.BuildingComplete, 0.9f, 0.98f, 1.02f, 0.1f);
            SaveSlotPrefs.SetInt(SaveKey, 1);
            SaveSlotPrefs.SetInt("foundation.building." + buildingId + ".builtDay", GameFoundation.MetaProgression.DayCycleService.Instance != null ? GameFoundation.MetaProgression.DayCycleService.Instance.Day : 1);
            if (buildingId == "refugees") GameFoundation.MetaProgression.DayCycleService.Instance?.EnsureFirstRefugees();
            SaveSlotPrefs.Save();
            BuildingUpgradeService.NotifyChanged();
            BuildingConstructionTooltip.Instance?.Hide();
            hovering = false;
            Refresh();
            constructionEffect?.Play(returnTo);
        }

        private bool CanAfford()
        {
            GlobalResourceManager resources = GlobalResourceManager.Instance;
            return resources != null && WoodCost >= 0 && StoneCost >= 0 &&
                (WoodCost == 0 || Wood != null) && (StoneCost == 0 || Stone != null) &&
                (Wood != null && Wood == Stone ? resources.GetResourceAmount(Wood) >= (long)WoodCost + StoneCost :
                    (WoodCost == 0 || resources.GetResourceAmount(Wood) >= WoodCost) &&
                    (StoneCost == 0 || resources.GetResourceAmount(Stone) >= StoneCost));
        }

        internal void Refresh()
        {
            built = IsBuilt;
            bool visible = !DistrictInterior && (built || ConstructionUnlocked) &&
                (buildingId != "magic_library" || StartingExpeditionQuests.TowerAvailable);
            if (availabilityGroup != null)
            {
                availabilityGroup.alpha = visible ? 1f : 0f;
                availabilityGroup.blocksRaycasts = visible;
            }
            if (buildingButton != null) buildingButton.interactable = built && visible;
            if (buildButton != null)
            {
                buildButton.gameObject.SetActive(!DistrictInterior && !built && ConstructionUnlocked);
                buildButton.interactable = CanAffordConstruction;
                if (buildButton.TryGetComponent<BaseDisabledButtonHint>(out var hint)) hint.enabled = false;
            }
            if (buildButtonLabel != null)
                buildButtonLabel.text = DisplayName;
            if (hovering) ShowTooltip();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (built || !ConstructionUnlocked) return;
            hovering = true;
            ShowTooltip();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovering = false;
            BuildingConstructionTooltip.Instance?.Hide();
        }

        private void ShowTooltip()
        {
            if (!ConstructionUnlocked) { BuildingConstructionTooltip.Instance?.Hide(); return; }
            string description = Tr(descriptionKey, fallbackDescription);
            if (buildingId == "housing")
                description += "\n" + string.Format(Tr("base.building.housing.extra_places", GameFoundation.Localization.GameText.Get("Увеличивает количество жилых мест для людей на {0}.")),
                    BuildingUpgradeService.Catalog?.Find("housing")?.constructionCapacity ?? 0);
            BuildingConstructionTooltip.Instance?.Show(
                DisplayName, description,
                Tr("base.building.price", GameFoundation.Localization.GameText.Get("Цена постройки")), Wood, WoodCost, Stone, StoneCost);
        }

        private void OnResourceChanged(ResourceType _, int __) => Refresh();
        private void OnLanguageChanged() => Refresh();

        private void SubscribeLanguage()
        {
            if (languageSubscribed || LocalizationService.Instance == null) return;
            LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
            languageSubscribed = true;
        }

        private static string Tr(string key, string fallback)
        {
            string value = LocalizationService.Instance?.Get(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value.TrimEnd(':');
        }
    }
}
