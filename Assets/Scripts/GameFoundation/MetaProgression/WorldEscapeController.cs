using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameFoundation.UI;
using GameFoundation.Audio;

namespace GameFoundation.MetaProgression
{
    public sealed class WorldEscapeController : MonoBehaviour
    {
        [Header("Побег")]
        [SerializeField] private Button escapeButton;
        [SerializeField] private TMP_Text buttonLabel;
        [SerializeField] private GameObject progressPanel;
        [SerializeField] private Image progressFill;
        [SerializeField] private TMP_Text progressLabel;
        [SerializeField] private ReturnedPeopleView returnedPeople;
        [SerializeField] private ResourceType humanResource;
        [SerializeField] private FoodSufficiencyHint foodSufficiencyHint;
        [SerializeField] private WorldFlashlightAvailability flashlightAvailability;
        [SerializeField] private WorldMilitaryDeploymentController militaryDeployment;

        [Header("Предупреждение о здоровье портала")]
        [SerializeField] private Health portalTowerHealth;
        [SerializeField, Range(0f, 1f)] private float softWarningThreshold = 0.5f;
        [SerializeField, Range(0f, 1f)] private float criticalWarningThreshold = 0.25f;
        [SerializeField, Min(0f)] private float softPulseAmount = 0.025f;
        [SerializeField, Min(0f)] private float criticalPulseAmount = 0.07f;
        [SerializeField, Min(0.01f)] private float softPulseFrequency = 1.15f;
        [SerializeField, Min(0.01f)] private float criticalPulseFrequency = 2.1f;
        [SerializeField] private Color criticalLabelColor = new(0.95f, 0.16f, 0.13f, 1f);

        [Header("Итоги забега")]
        [SerializeField] private GameObject statisticsPanel;
        [SerializeField] private Transform statisticsContent;
        [SerializeField] private WorldResourceStatRow rowTemplate;
        [SerializeField] private ScrollRect statisticsScroll;
        [SerializeField] private TMP_Text durationLabel;
        [SerializeField] private Button returnButton;
        [SerializeField] private TMP_Text defeatMessage;
        [SerializeField] private WorldCasualtyPopup casualtyPopup;
        [SerializeField, Min(0f)] private float rowRevealDelay = 0.22f;
        [SerializeField] private string baseScene = "Base";

        private readonly Dictionary<ResourceType, int> _startingResources = new();
        private readonly Dictionary<ResourceType, int> _lastStoredResources = new();
        private readonly HashSet<ResourceType> _changedResources = new();
        private int _startingHumans;
        private int _startingDust;
        private int _startingCarts;
        private float _runStartedAt;
        private int _runDurationSeconds;
        private bool _escaping;
        private bool _dustInFlight;
        private GameObject returnDustShade;
        private bool _firstExpeditionEmergencyEligible, _emergencyShown, _waitForTutorialRecall;
        private FirstRunLightTutorial _returnTutorial;
        private GameFoundation.Quests.QuestDefinition _woodQuest;
        private const string FoodWarningKey = "foundation.tutorial.food_return.warnings";
        private int _foodWarningCount;
        private bool _showingStatistics;
        public static bool ResultsActive { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetResults() => ResultsActive = false;
        private bool _loading;
        private bool _humanLossesSettled;
        private bool _wasFirstPortalRun;
        private UnifiedButtonFeedback _buttonFeedback;
        private Color _normalButtonLabelColor = Color.white;
        private float _portalHealthNormalized = 1f;
        private WorldCombatFeedback combatFeedback;
        private TMP_Text contractProgress;
        private bool portalDestroyed;

        private void CreateContractProgress()
        {
            if (buttonLabel == null || escapeButton == null || string.IsNullOrEmpty(ExpeditionContracts.ProgressText)) return;
            var canvas = escapeButton.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            contractProgress = Instantiate(buttonLabel, canvas.transform);
            contractProgress.name = "Expedition contract progress";
            contractProgress.fontSize = 22;
            contractProgress.alignment = TextAlignmentOptions.TopLeft;
            contractProgress.raycastTarget = false;
            var rect = contractProgress.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(28, -110);
            rect.sizeDelta = new Vector2(410, 100);
            ExpeditionContracts.Changed += UpdateContractProgress;
            UpdateContractProgress();
        }

        private void UpdateContractProgress()
        {
            if (contractProgress != null) contractProgress.text = ExpeditionContracts.ProgressText;
        }

        private void Awake() { WorldCasualties.Begin();GameFoundation.Saves.SaveSlotPrefs.BeginRunCheckpoint(); }

        private void Start()
        {
            _wasFirstPortalRun = DayCycleService.IsFirstPortalRun;
            _woodQuest = Resources.Load<GameFoundation.Quests.QuestDefinition>("Quests/Smithy Materials");
            _foodWarningCount = Mathf.Clamp(GameFoundation.Saves.SaveSlotPrefs.GetInt(FoodWarningKey, 0), 0, 2);
            _firstExpeditionEmergencyEligible = DayCycleService.IsFirstPortalRun &&
                (DayCycleService.Instance == null || DayCycleService.Instance.Day == 1);
            DayResourceLedger.BeginRun();
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Поход начался"));
            _runStartedAt = Time.realtimeSinceStartup;
            if (humanResource == null && GlobalResourceManager.Instance != null)
                foreach (ResourceType resource in GlobalResourceManager.Instance.AvailableResources)
                    if (resource != null && resource.isHumanResource)
                    {
                        humanResource = resource;
                        break;
                    }

            foreach (var item in CaptureResources())
                _startingResources[item.Key] = item.Value;
            _startingHumans = GetTotalHumans();
            _startingDust = WeaponRingDiagram.Dust;
            _startingCarts = GetTotalCarts();
            if (GlobalResourceManager.Instance != null)
                foreach (var item in GlobalResourceManager.Instance.GetAllResourcesData())
                    _lastStoredResources[item.Key] = item.Value;
            GlobalResourceManager.OnResourceChanged += OnRunResourceChanged;
            if (militaryDeployment == null)
                militaryDeployment = UnityEngine.Object.FindAnyObjectByType<WorldMilitaryDeploymentController>();

            if (progressPanel != null) progressPanel.SetActive(false);
            if (statisticsPanel != null) statisticsPanel.SetActive(false);
            if (defeatMessage != null) defeatMessage.gameObject.SetActive(false);
            if (buttonLabel != null) buttonLabel.text = GameFoundation.Localization.GameText.Get("Вернуться");
            if (buttonLabel != null) _normalButtonLabelColor = buttonLabel.color;
            if (escapeButton != null) _buttonFeedback = escapeButton.GetComponent<UnifiedButtonFeedback>();
            ResolvePortalTowerHealth();
            combatFeedback = gameObject.AddComponent<WorldCombatFeedback>();
            combatFeedback.Configure(portalTowerHealth);
            if (portalTowerHealth != null) portalTowerHealth.Damaged += OnPortalDamaged;
            WorldCasualties.AllyDied += OnAllyDied;
            if (escapeButton != null) escapeButton.onClick.AddListener(OnEscapeClicked);
            if (returnButton != null) { returnButton.onClick.AddListener(ReturnToBase); GameFoundation.Quests.QuestTutorialArrow.Attach(returnButton, () => ResultsActive && GameFoundation.Quests.RequiredTutorialProgress.StoryActive && returnButton.IsInteractable(), pointFromLeft:true, stepId:"world.results"); }
            CreateContractProgress();
        }

        private void OnDestroy()
        {
            ResultsActive = false;
            WorldCasualties.AllyDied -= OnAllyDied;
            if (portalTowerHealth != null) portalTowerHealth.Damaged -= OnPortalDamaged;
            WorldCasualties.End();
            ExpeditionContracts.Changed -= UpdateContractProgress;
            if (contractProgress != null) Destroy(contractProgress.gameObject);
            GlobalResourceManager.OnResourceChanged -= OnRunResourceChanged;
            if (escapeButton != null) escapeButton.onClick.RemoveListener(OnEscapeClicked);
            if (returnButton != null) returnButton.onClick.RemoveListener(ReturnToBase);
            if (portalTowerHealth != null) portalTowerHealth.OnHealthChanged.RemoveListener(OnPortalHealthChanged);
            if (_buttonFeedback != null) _buttonFeedback.ExternalScaleMultiplier = 1f;
            if (buttonLabel != null) buttonLabel.color = _normalButtonLabelColor;
        }

        private void Update()
        {
            TryShowEmergencyReturn();
            UpdateEscapeButtonWarning();
            if (!_escaping || _showingStatistics || _loading) return;
            RefreshProgress();
        }

        private void OnPortalDamaged(Transform attacker)
        {
            if (isActiveAndEnabled && !ResultsActive)
                combatFeedback.PortalHit(attacker, criticalWarningThreshold, softWarningThreshold);
        }

        private void OnAllyDied(ResourceType resource, Vector3 position, float height)
        {
            if (!isActiveAndEnabled || ResultsActive) return;
            combatFeedback.AllyDied(position, height);
            AlarmSystem.Instance?.ShowAllyDeathNotification(resource.resourceIcon);
        }

        private void ResolvePortalTowerHealth()
        {
            if (portalTowerHealth == null) return;
            _portalHealthNormalized = portalTowerHealth.NormalizedHealth;
            portalTowerHealth.OnHealthChanged.RemoveListener(OnPortalHealthChanged);
            portalTowerHealth.OnHealthChanged.AddListener(OnPortalHealthChanged);
        }

        private void OnPortalHealthChanged(float normalizedHealth)
        {
            _portalHealthNormalized = Mathf.Clamp01(normalizedHealth);
        }

        private void TryShowEmergencyReturn()
        {
            if (_emergencyShown || _escaping || _showingStatistics || _loading ||
                _portalHealthNormalized <= 0f || escapeButton == null || FirstRunLightTutorial.BlocksInput ||
                PortalTowerProgression.IsChoosingUpgrade) return;
            bool lostPeople = _startingHumans > 0 && GetTotalHumans() == 0;
            bool lostCarts = _startingCarts > 0 && GetTotalCarts() == 0;
            if (!lostPeople && !lostCarts && (!_firstExpeditionEmergencyEligible || _portalHealthNormalized > .5f)) return;
            _returnTutorial = UnityEngine.Object.FindAnyObjectByType<FirstRunLightTutorial>();
            if (_returnTutorial == null || !_returnTutorial.isActiveAndEnabled) return;
            _emergencyShown = true;
            var presentation = UnityEngine.Object.FindAnyObjectByType<FirstPortalRunPresentation>();
            if (presentation != null) presentation.RevealForEmergencyReturn();
            escapeButton.gameObject.SetActive(true);
            escapeButton.interactable = true;
            _returnTutorial.BeginEmergencyReturn(escapeButton, lostPeople
                ? PortalPopupText("world.tutorial.no_people", "Ты потерял всех людей. Нам больше нечего здесь делать. Скорее возвращайся!")
                : lostCarts ? PortalPopupText("world.tutorial.no_carts", "Ты потерял все телеги. Нам больше нечего здесь делать. Скорее возвращайся!") : null);
        }

        private static string PortalPopupText(string key, string fallback) =>
            GameFoundation.Base.PortalPopupView.Tr(key, fallback);

        private int GetTotalCarts()
        {
            var cart = ResourceCatalog.Find("Cart");
            if (cart == null || GlobalResourceManager.Instance == null) return 0;
            int total = GlobalResourceManager.Instance.GetResourceAmount(cart);
            foreach (var porter in FindObjectsByType<Porter>())
                if (porter.OwnsCart) total++;
            if (GetTotalHumans() > 0)
                foreach (var item in FindObjectsByType<ResourceItem>())
                    if (item.IsRecoverableCart) total++;
            return total;
        }

        private void UpdateEscapeButtonWarning()
        {
            if (_buttonFeedback == null || buttonLabel == null) return;
            if (_escaping || _showingStatistics || _loading)
            {
                _buttonFeedback.ExternalScaleMultiplier = 1f;
                buttonLabel.color = _normalButtonLabelColor;
                return;
            }

            bool critical = _portalHealthNormalized < criticalWarningThreshold;
            bool warning = _portalHealthNormalized < softWarningThreshold;
            if (!warning)
            {
                _buttonFeedback.ExternalScaleMultiplier = 1f;
                buttonLabel.color = _normalButtonLabelColor;
                return;
            }

            float amount = critical ? criticalPulseAmount : softPulseAmount;
            float frequency = critical ? criticalPulseFrequency : softPulseFrequency;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * frequency);
            _buttonFeedback.ExternalScaleMultiplier = 1f + amount * wave;
            buttonLabel.color = critical ? criticalLabelColor : _normalButtonLabelColor;
        }

        private void RefreshProgress()
        {
            int total = GetTotalHumans();
            int away = OrderManager.CountHumansAwayFromPortal(humanResource);
            int returned = Mathf.Max(0, total - away);
            if (progressFill != null)
                progressFill.fillAmount = total == 0 ? 1f : Mathf.Clamp01((float)returned / total);
            if (progressLabel != null)
                progressLabel.text = $"{returned}/{total}";
            if(returnedPeople) returnedPeople.Present(returned,total,humanResource);

            bool militaryReturned = militaryDeployment == null || !militaryDeployment.HasReturningUnits;
            if (away == 0 && militaryReturned)
                ShowStatistics();
        }

        private int GetTotalHumans()
        {
            return GlobalResourceManager.Instance != null && humanResource != null
                ? GlobalResourceManager.Instance.GetResourceAmount(humanResource)
                : 0;
        }

        private void OnEscapeClicked()
        {
            if (_loading || _showingStatistics || PortalTowerProgression.IsChoosingUpgrade) return;
            if (FirstRunLightTutorial.BlocksInput && (_returnTutorial == null || !_returnTutorial.EmergencyReturnActive)) return;
            if (_escaping)
            {
                if (!_waitForTutorialRecall) ShowStatistics();
                return;
            }

            if (TryShowFoodWarning()) return;
            foodSufficiencyHint?.HideForEscape();

            if (_returnTutorial != null && _returnTutorial.EmergencyReturnActive)
            {
                _waitForTutorialRecall = true;
                _returnTutorial.CompleteEmergencyReturn();
            }
            if (GameFoundation.Quests.RequiredTutorialProgress.StoryActive) { _waitForTutorialRecall = true; GameFoundation.Quests.TutorialInputGate.Waiting = true; if (_returnTutorial == null) _returnTutorial = UnityEngine.Object.FindAnyObjectByType<FirstRunLightTutorial>(); _returnTutorial?.BeginRequiredRecallWait(); }
            _escaping = true;
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Отступление: возвращаемся в портал"));
            GameAudioController.PlayUI(GameAudioCue.Portal, 0.9f, 0.98f, 1.02f, 0.2f);
            StopWorldForEscape();

            foreach (HumanUnit human in UnityEngine.Object.FindObjectsByType<HumanUnit>())
                human.ResetTask();
            foreach (Porter porter in UnityEngine.Object.FindObjectsByType<Porter>())
                porter.ResetTask();
            foreach (ResourceRequester requester in UnityEngine.Object.FindObjectsByType<ResourceRequester>())
                requester.SendHumansHome(humanResource, Warehouse.Instance);
            if (militaryDeployment == null)
                militaryDeployment = UnityEngine.Object.FindAnyObjectByType<WorldMilitaryDeploymentController>();
            if (militaryDeployment != null)
                militaryDeployment.BeginEscapeRecall();

            if (_waitForTutorialRecall) escapeButton.interactable = false;
            else if (buttonLabel != null) buttonLabel.text = GameFoundation.Localization.GameText.Get("Немедленно");
            if (progressPanel != null) progressPanel.SetActive(true);
            RefreshProgress();
        }

        private bool TryShowFoodWarning()
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled || _foodWarningCount >= 2 ||
                !GameFoundation.Quests.QuestProgress.IsAccepted(_woodQuest) ||
                GameFoundation.Quests.QuestProgress.IsClaimed(_woodQuest) ||
                (_returnTutorial != null && _returnTutorial.EmergencyReturnActive)) return false;
            bool enough = foodSufficiencyHint != null ? foodSufficiencyHint.HasEnoughFood() :
                DayCycleService.Instance == null || DayCycleService.Instance.GetFoodForecast().Starving == 0;
            if (enough) return false;
            if (_returnTutorial == null) _returnTutorial = UnityEngine.Object.FindAnyObjectByType<FirstRunLightTutorial>();
            if (_returnTutorial == null || !_returnTutorial.TryWarnAboutFood(_foodWarningCount == 1)) return false;
            _foodWarningCount++;
            GameFoundation.Saves.SaveSlotPrefs.SetInt(FoodWarningKey, _foodWarningCount);
            GameFoundation.Saves.SaveSlotPrefs.Save();
            foodSufficiencyHint?.HideForDialogue();
            return true;
        }

        public void ShowPortalDestroyedStatistics()
        {
            if (_loading || _showingStatistics) return;
            foodSufficiencyHint?.HideForEscape();
            DayCycleService.Instance?.DeactivateSelectedPortal();
            portalDestroyed = true;
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Портал уничтожен"), GameFoundation.UI.NotificationKind.Negative);
            if (GameFoundation.Quests.RequiredTutorialProgress.StoryActive) { _waitForTutorialRecall = true; GameFoundation.Quests.TutorialInputGate.Waiting = true; if (_returnTutorial == null) _returnTutorial = UnityEngine.Object.FindAnyObjectByType<FirstRunLightTutorial>(); _returnTutorial?.BeginRequiredRecallWait(); }
            _escaping = true;
            StopWorldForEscape();
            if (defeatMessage != null)
            {
                defeatMessage.text = GameFoundation.Localization.GameText.Get("Вы не успели сбежать, портал был уничтожен.");
                defeatMessage.color = new Color(0.9f, 0.16f, 0.16f, 1f);
                defeatMessage.gameObject.SetActive(true);
            }
            ShowStatistics();
        }

        private void StopWorldForEscape()
        {
            foreach (TimerController timer in UnityEngine.Object.FindObjectsByType<TimerController>(FindObjectsInactive.Include))
                timer.StopForEscape();
            if (flashlightAvailability != null) flashlightAvailability.DisableAllForEscape();
            if (OrderManager.Instance != null) OrderManager.Instance.enabled = false;
        }

        private Dictionary<ResourceType, int> CaptureResources()
        {
            return DayResourceLedger.CaptureOwnedResources();
        }

        private void OnRunResourceChanged(ResourceType resource, int amount)
        {
            if (_showingStatistics || resource == null) return;
            _lastStoredResources.TryGetValue(resource, out int previous);
            // A spent resource returned later still participated in this run.
            // Repeated notifications with an unchanged amount do not count.
            if (amount != previous) _changedResources.Add(resource);
            _lastStoredResources[resource] = amount;
        }

        private bool ShouldRevealResource(ResourceType resource, int before, int after)
        {
            if (resource == humanResource || resource.isHumanResource) return true;
            if (before != after || _changedResources.Contains(resource)) return true;
            return militaryDeployment != null && militaryDeployment.IsMilitaryResource(resource) &&
                (before > 0 || after > 0);
        }

        private bool returnDustSettled;
        private IEnumerator CollectReturnDust(PortalTowerProgression tower, int amount)
        {
            _dustInFlight = true;
            GameSpeedControls.SetSimulationSpeed(0);
            returnDustShade = new GameObject("Return dust dimmer", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            var shadeCanvas = returnDustShade.GetComponent<Canvas>();
            shadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            shadeCanvas.sortingOrder = ResourceUI.OverlayOrder - 2;
            returnDustShade.GetComponent<Image>().color = new Color(0, 0, 0, .72f);

            var bar = FindAnyObjectByType<PortalTowerExperienceBar>();
            var barCanvas = bar != null ? bar.GetComponent<Canvas>() : null;
            bool addedCanvas = bar != null && barCanvas == null;
            if (addedCanvas) barCanvas = bar.gameObject.AddComponent<Canvas>();
            int previousOrder = barCanvas != null ? barCanvas.sortingOrder : 0;
            bool previousOverride = barCanvas != null && barCanvas.overrideSorting;
            if (barCanvas != null)
            {
                barCanvas.overrideSorting = true;
                barCanvas.sortingOrder = ResourceUI.OverlayOrder - 1;
            }
            yield return new WaitForSecondsRealtime(.12f);
            tower?.CashOutEnergy();
            var hud = System.Array.Find(FindObjectsByType<ResourceUI>(FindObjectsSortMode.None), view => view.HasDustCell);
            if (hud != null && bar != null) yield return hud.FlyCrystalDust((RectTransform)bar.transform, amount);
            else WeaponRingDiagram.AddDust(amount);
            if (barCanvas != null)
            {
                barCanvas.overrideSorting = previousOverride;
                barCanvas.sortingOrder = previousOrder;
                if (addedCanvas) Destroy(barCanvas);
            }
            _dustInFlight = false;
            ShowStatistics();
        }

        private void ShowStatistics()
        {
            GameFoundation.Quests.TutorialInputGate.Waiting = false;
            _returnTutorial?.EndRequiredRecallWait();
            if (_showingStatistics) return;
            if (_dustInFlight) return;
            if (!portalDestroyed && !returnDustSettled)
            {
                returnDustSettled = true;
                var tower = PortalTowerProgression.Instance;
                int energyDust = Mathf.FloorToInt((tower?.Energy ?? 0) / Mathf.Max(.01f, GameFoundation.Base.EntityBalance.Ring?.energyPerDust ?? 10));
                int bonus = FieldExpedition.Settings.SafeReturnDust(DayCycleService.CurrentPortalDifficulty);
                if (energyDust + bonus > 0)
                {
                    StartCoroutine(CollectReturnDust(tower, energyDust + bonus));
                    return;
                }
            }
            SettleUnreturnedHumans();
            Warehouse.SettlePorterCarts();
            if (militaryDeployment != null) militaryDeployment.SettleEscapeLosses();
            foodSufficiencyHint?.HideForEscape();
            _showingStatistics = true;
            ResultsActive = true;
            GameSpeedControls speedControls = UnityEngine.Object.FindAnyObjectByType<GameSpeedControls>();
            if (speedControls != null) speedControls.SetSpeed(0f);
            else GameSpeedControls.SetSimulationSpeed(0f);
            if (escapeButton != null) escapeButton.gameObject.SetActive(false);
            if (progressPanel != null) progressPanel.SetActive(false);
            if (statisticsPanel != null) statisticsPanel.SetActive(false);
            if (returnButton != null) returnButton.gameObject.SetActive(false);

            int seconds = Mathf.Max(0, Mathf.FloorToInt(Time.realtimeSinceStartup - _runStartedAt));
            _runDurationSeconds = seconds;
            GameFoundation.Quests.RequiredTutorialProgress.ReturnRun();
            ExpeditionTasks.Settle();
            ExpeditionContracts.Settle(!portalDestroyed);
            if (contractProgress != null) contractProgress.gameObject.SetActive(false);
            DayResourceLedger.EndRun(seconds, WorldCasualties.PeopleKilled);
            RecordFirstExpeditionRecovery();
            DayCycleService.Instance?.CompleteProductionDay(); GameFoundation.Saves.SaveSlotPrefs.CompleteRunCheckpoint();
            if (durationLabel != null)
                durationLabel.text = GameFoundation.Localization.GameText.Format("Длительность забега: {0}", $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}");

            if (durationLabel != null && !string.IsNullOrEmpty(ExpeditionContracts.ResultText))
                durationLabel.text += "\n" + ExpeditionContracts.ResultText;
            var endingResources=CaptureResources();
            void ContinueToStatistics(){if(statisticsPanel!=null){statisticsPanel.SetActive(true);GameFoundation.UI.PopupMotion.ShowDimmed(statisticsPanel);}StartCoroutine(RevealStatistics(endingResources));}
            if(casualtyPopup!=null&&(WorldCasualties.HasLosses||WorldCasualties.HasPromotions))casualtyPopup.Show(WorldCasualties.Dead,WorldCasualties.Missing,ContinueToStatistics);
            else ContinueToStatistics();
            if (returnDustShade != null) Destroy(returnDustShade);
        }

        private void RecordFirstExpeditionRecovery()
        {
            if (humanResource == null) return;
            WorldCasualties.Dead.TryGetValue(humanResource, out int dead);
            var carts = Resources.Load<ResourceType>("ResourceTypes/Cart");
            if (carts == null) return;
            _startingResources.TryGetValue(carts, out int started);
            CaptureResources().TryGetValue(carts, out int remaining);
            GameFoundation.Base.FirstExpeditionRecovery.Record(_wasFirstPortalRun, dead, Mathf.Max(0, started - remaining));
        }
        private void SettleUnreturnedHumans()
        {
            if (_humanLossesSettled) return;
            var manager = GlobalResourceManager.Instance;
            if (manager == null || humanResource == null) return;
            _humanLossesSettled = true;
            // Workers remain in the population while deployed. Only those who
            // have not reached the portal when the run ends are permanently lost.
            int lost = Mathf.Min(manager.GetResourceAmount(humanResource),
                OrderManager.CountHumansAwayFromPortal(humanResource));
            if (lost > 0) { WorldCasualties.DidNotReturn(humanResource,lost);manager.TrySpendResource(humanResource, lost); }
        }

        private IEnumerator RevealStatistics(Dictionary<ResourceType, int> endingResources)
        {
            var resourceSet = new HashSet<ResourceType>(_startingResources.Keys);
            foreach (ResourceType resource in endingResources.Keys) resourceSet.Add(resource);
            resourceSet.UnionWith(_changedResources);
            if (humanResource != null) resourceSet.Add(humanResource);
            var resources = new List<ResourceType>(resourceSet);
            resources.RemoveAll(resource => resource == null);
            resources.Sort((a, b) => string.Compare(a.resourceName, b.resourceName, StringComparison.CurrentCultureIgnoreCase));

            foreach (ResourceType resource in resources)
            {
                _startingResources.TryGetValue(resource, out int before);
                endingResources.TryGetValue(resource, out int after);
                if (!ShouldRevealResource(resource, before, after)) continue;
                RevealRow(statisticsContent, statisticsScroll, resource, before, after);
                yield return new WaitForSecondsRealtime(rowRevealDelay);
            }

            var dustRow = CreateStatisticsRow(statisticsContent, statisticsScroll);
            if (dustRow != null)
            {
                dustRow.SetData(PortalArsenalPopup.T("ring.dust", "Кристальная пыль"),
                    Resources.Load<Sprite>("UI/Crystal Dust"), _startingDust, WeaponRingDiagram.Dust);
                yield return new WaitForSecondsRealtime(rowRevealDelay);
            }
            if (returnButton != null) returnButton.gameObject.SetActive(true);
        }

        private void RevealRow(Transform content, ScrollRect scroll, ResourceType resource, int before, int after)
        {
            var row = CreateStatisticsRow(content, scroll);
            if (row != null) row.SetData(resource, before, after);
        }

        private WorldResourceStatRow CreateStatisticsRow(Transform content, ScrollRect scroll)
        {
            if (content == null || rowTemplate == null) return null;
            WorldResourceStatRow row = Instantiate(rowTemplate, content);
            row.gameObject.SetActive(true);

            var group = row.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = 0f;
                group.DOFade(1f, 0.28f).SetUpdate(true).SetLink(row.gameObject);
            }
            row.transform.localScale = Vector3.one * 0.94f;
            row.transform.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(row.gameObject);
            Canvas.ForceUpdateCanvases();
            if (scroll != null) scroll.verticalNormalizedPosition = 0f;
            return row;
        }

        private void ReturnToBase()
        {
            if (_loading || !PortalCloudTransition.CanLoad(baseScene)) return;
            _loading = true;
            GameSpeedControls.SetSimulationSpeed(0f);
            DayResourceLedger.EndRun(_runDurationSeconds, WorldCasualties.PeopleKilled);
            if (statisticsPanel != null && statisticsPanel.activeInHierarchy)
                GameFoundation.UI.PopupMotion.Hide(statisticsPanel, () => PortalCloudTransition.Load(baseScene));
            else PortalCloudTransition.Load(baseScene);
        }

        public void ExitToMainMenu()
        {
            if (_loading) return;
            _loading = true;
            StopWorldForEscape();
            bool abandonRun = !_showingStatistics;
            int slot = GameFoundation.Saves.SaveSlotPrefs.SelectedSlot;
            SceneManager.LoadSceneAsync("MainMenu").completed += _ =>
            {
                // Roll back after the battle scene unloads, including any writes made during teardown.
                if (abandonRun)
                {
                    ExpeditionTasks.Reset();
                    DayResourceLedger.ResetForSlot();
                    GameFoundation.Saves.SaveSlotPrefs.CancelRunCheckpoint(slot);
                }
                GameSpeedControls.SetSimulationSpeed(1f);
            };
        }
    }
}

