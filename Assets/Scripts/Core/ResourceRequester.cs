using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

[System.Serializable]
public class ResourceRequirement {
    public ResourceType resourceType;
    public int requiredAmount;
    [HideInInspector] public int currentAmount = 0;
    [HideInInspector] public int reservedAmount = 0;

    [Header("События конкретного ресурса")]
    public UnityEvent OnOneUnitDelivered;
    public UnityEvent OnAllUnitsDelivered;
}

[System.Serializable]
public class ResourceOutput {
    public GameObject prefab;
    public int count = 1;
    public ResourceType resourceOverride;
    [Range(0, 1), Tooltip("Ноль – гарантированное выпадение.")] public float dropChance;
}

public class ResourceRequester : MonoBehaviour {
    private readonly List<ResourceType> guaranteedOutputs = new();
    internal void SetRuinDifficulty(int danger)
    {
        float progress = GameFoundation.MetaProgression.FieldExpedition.DifficultyFraction(danger);
        if (progress <= 0) return;
        var settings = GameFoundation.MetaProgression.FieldExpedition.Settings;
        foreach (var output in outputResources)
        {
            if (output.prefab == null || !output.prefab.TryGetComponent<ResourceItem>(out _)) continue;
            float expected = output.count * Mathf.Lerp(1, settings.ruinQuantityAtMax, progress);
            output.count = Mathf.FloorToInt(expected) + (Random.value < expected % 1f ? 1 : 0);
            if (output.dropChance > 0) output.dropChance = Mathf.Min(1, output.dropChance * Mathf.Lerp(1, settings.ruinChanceAtMax, progress));
        }
        float bonusChance = progress * settings.rareRuinBonusAtMax;
        if (bonusChance <= 0 || settings.rareRuinMaterials == null || settings.rareRuinMaterials.Length == 0) return;
        var template = outputResources.Find(o => o.prefab != null && o.prefab.TryGetComponent<ResourceItem>(out _));
        var material = settings.rareRuinMaterials[Random.Range(0, settings.rareRuinMaterials.Length)];
        if (template != null && material != null)
            outputResources.Add(new ResourceOutput { prefab = template.prefab, resourceOverride = material, count = 1, dropChance = bonusChance });
    }
    private GameObject fieldDrop;
    internal void PrepareFieldWorkshop()
    {
        fieldDrop = outputResources[0].prefab;
        _crystalControlled=true;
        enabled = false;
        requirements.RemoveAll(r => r.resourceType == null || !r.resourceType.isHumanResource);
        outputResources.Clear();
    }
    private int fieldCrystals;
    internal void ConfigureFieldRecipe(GameFoundation.Base.EntityBalanceSettings.Recipe recipe, int crystals = 0)
    {
        requirements.RemoveAll(r => !r.resourceType.isHumanResource);
        fieldCrystals = crystals;
        requirements.Add(new ResourceRequirement { resourceType=recipe.input, requiredAmount=recipe.inputAmount });
        if (crystals > 0) requirements.Add(new ResourceRequirement { resourceType=GameFoundation.MetaProgression.PortalTowerProgression.Instance.ExperienceCrystalResource, requiredAmount=crystals * recipe.outputAmount });
        if(recipe.secondaryInput!=null && recipe.secondaryAmount>0)
            requirements.Add(new ResourceRequirement { resourceType=recipe.secondaryInput, requiredAmount=recipe.secondaryAmount });
        outputResources.Clear();
        outputResources.Add(new ResourceOutput {prefab=fieldDrop,resourceOverride=recipe.output,count=recipe.outputAmount});
        fieldRecipe = recipe;
    }
    private GameFoundation.Base.EntityBalanceSettings.Recipe fieldRecipe;
    private int orderCycles = 1;

    internal void SetOrderCycles(int remaining)
    {
        // Continuous orders keep material for the current cycle and one more.
        orderCycles = remaining < 0 ? 2 : remaining;
        UpdateIndicator();
        OrderManager.Instance?.ForceUpdateOrders();
    }

    internal int DeliveryTarget(ResourceRequirement requirement) =>
        fieldRecipe == null || requirement.resourceType.isHumanResource ? requirement.requiredAmount :
        (int)System.Math.Min(int.MaxValue, (long)requirement.requiredAmount * orderCycles);

    internal bool NeedsDelivery(ResourceRequirement requirement) =>
        requirement.currentAmount + requirement.reservedAmount < DeliveryTarget(requirement);

    internal bool AcceptsCargo(ResourceType type) => isActiveAndEnabled && requirements.Exists(r =>
        ResourceCatalog.Matches(r.resourceType, type) && r.currentAmount < DeliveryTarget(r));

    internal void ReleaseWorkshopInputs()
    {
        // On replacement or cancellation, physically return any prepaid materials to this hex.
        var hex = GetDropHex();
        foreach (var req in requirements)
        {
            if (req.resourceType.isHumanResource) continue;
            while (req.currentAmount > 0)
            {
                Vector3 position = hex == null ? transform.position : GetResourceDropPosition(hex.transform.position, transform.position.z);
                var item = Instantiate(fieldDrop, position, Quaternion.identity).GetComponent<ResourceItem>();
                GameFoundation.MetaProgression.ExpeditionTasks.SetDropType(item, req.resourceType);
                req.currentAmount--;
            }
        }
    }
    internal void SetMinimumYield(ResourceType resource, int count)
    {
        foreach (var output in outputResources)
            if (output.prefab != null && output.prefab.TryGetComponent<ResourceItem>(out var item) &&
                ResourceCatalog.Matches(resource, output.resourceOverride ?? item.type))
                output.count = Mathf.Max(output.count, count);
    }
    internal void GuaranteeNextOutput(ResourceType resource) { if (!guaranteedOutputs.Contains(resource)) guaranteedOutputs.Add(resource); }
    public virtual bool ProducesResource(ResourceType resource) => outputResources.Exists(output => output.prefab != null &&
        output.prefab.TryGetComponent<ResourceItem>(out var item) && ResourceCatalog.Matches(resource, output.resourceOverride ?? item.type));
    public static event System.Action<ResourceRequester, ResourceItem> ResourceProduced;
    public static readonly HashSet<ResourceRequester> ActiveInstances = new();
    [Header("Настройки ограничений")]
    [SerializeField] private int maxProductionPool = 3;  
    [SerializeField] private GameObject storageFullVisual; 
    [Tooltip("Максимальное количество циклов производства (0 = без ограничений)")]
    [SerializeField] private int maxProductionCycles = 0;
    [SerializeField, Tooltip("После исчерпания и исчезновения объекта оставить кристаллы опыта на освобождённом гексе.")]
    private bool releaseHexCrystalsOnDepletion;
    private bool _depletionCrystalsRequested;

    [Header("Настройки флажка")]
    [SerializeField] protected bool ignoreFlag = false; 
    [Header("Рабочие внутри здания")]
    [Tooltip("Сохранять доставленных людей между производственными циклами.")]
    [SerializeField] private bool retainHumansBetweenCycles;
    [SerializeField, Tooltip("Шахты расходуют еду каждый цикл; для мельницы выключено.")]
    private bool consumeFoodPerCycle = true;
    [Tooltip("После завершения строительства передать людей этому рабочему зданию.")]
    [SerializeField] private ResourceRequester humanSuccessor;
    [SerializeField] private ResourceWorkforce.WorkerDisplay workerDisplay = ResourceWorkforce.WorkerDisplay.Wander;
    [SerializeField, Min(1f)] private float shelterHealth = 150f;
    public ResourceWorkforce.WorkerDisplay WorkerDisplay => workerDisplay;
    public float ShelterHealth => shelterHealth;

    [Header("Настройки рецепта")]
    public int priority = 1;
    public List<ResourceRequirement> requirements = new List<ResourceRequirement>();

    [Header("Выходные ресурсы")]
    [SerializeField] protected List<ResourceOutput> outputResources = new List<ResourceOutput>();
    [SerializeField] protected Transform spawnPoint;
    [SerializeField] protected float spawnSpread = 0.5f;
    [Tooltip("Полуразмер области выпадения ресурсов относительно центра гекса.")]
    [SerializeField] private Vector2 resourceDropHalfSize = new Vector2(1.5f, 1.3f);
    private float _resourceDropPosition;
    private bool _resourceDropPositionInitialized;

    [Header("Визуал иконок")]
    [Tooltip("Обычная иконка ресурса")]
    [SerializeField] protected GameObject iconPrefab; 
    [Tooltip("Иконка 'в пути'")]
    [SerializeField] protected GameObject inTransitIconPrefab;
    [SerializeField] protected Transform iconsContainer; 
    [SerializeField] protected float iconSpacing = 0.4f; 

    [Header("Общие события")]
    public UnityEvent OnResourceReceived;
    public UnityEvent OnAllResourcesReceived;
    public UnityEvent OnActionExecuted;
    
    [Header("События склада")]
    public UnityEvent<bool> OnStorageFullChanged; 

    protected List<GameObject> _activeIcons = new List<GameObject>();
    protected int _carryingToUs = 0; 
    protected bool _isProcessing = false;
    protected Vector3 _containerBasePos;
    
    private Collider2D _myCollider;
    private float _lastValidationTime;
    private bool _lastFlagState;
    
    private List<GameObject> _spawnedResources = new List<GameObject>();
    private bool _wasFull; 
    
    private int _completedCycles = 0;
    private bool _crystalControlled;
    private LogisticFlag _crystalFlag;
    private bool _crystalCyclePaused;
    public bool IsProcessing => _isProcessing;
    public bool IsCyclePaused => _isProcessing && _crystalCyclePaused;
    public bool CanRecallHumans => isActiveAndEnabled && (!_isProcessing || (IsCyclePaused && !HasLogisticFlag())) &&
        requirements.Any(r => r.resourceType != null && r.resourceType.isHumanResource && r.currentAmount > 0);
    public int RecallIdleHumans()
    {
        if (!CanRecallHumans || Warehouse.Instance == null) return 0;
        int sent = 0;
        foreach (var type in requirements.Where(r => r.resourceType != null && r.resourceType.isHumanResource)
                     .Select(r => r.resourceType).Distinct())
            sent += SendHumansHome(type, Warehouse.Instance);
        return sent;
    }
    public bool CrystalResourcesReady => requirements.All(r => r.currentAmount >= r.requiredAmount);
    public bool CanSelectCrystalCycle => !WorldHexFog.BlocksWork(WorkerPosition) && enabled && gameObject.activeInHierarchy && !ignoreFlag &&
        requirements.Count > 0 && (!_isProcessing || IsCyclePaused) && !IsStorageFull() &&
        (maxProductionCycles == 0 || _completedCycles < maxProductionCycles);
    public void SetCrystalFlag(LogisticFlag flag)
    {
        _crystalControlled = true;
        _crystalFlag = flag;
        if (flag == null)
        {
            if (_isProcessing)
            {
                _crystalCyclePaused = true;
                foreach (var timer in GetComponentsInChildren<TimerController>(true))
                    if (timer.CrystalOwner == this) timer.PauseCrystalCycle();
            }
            OrderManager.Instance?.CancelDeliveries(this);
        }
        UpdateIndicator();
    }
    public void TryStartCrystalCycle() => CheckCompletion();

    public void ResetWorkForFog()
    {
        // Keep paid construction materials, delivered residents and remaining resource cycles intact.
        if (_isProcessing) _crystalCyclePaused = true;
        foreach (var timer in GetComponentsInChildren<TimerController>(true)) timer.ResetForFog();
        UpdateIndicator();
    }

    public int ResidentHumanCount => requirements.Where(r => r.resourceType != null && r.resourceType.isHumanResource).Sum(r => Mathf.Max(0, r.currentAmount));
    public bool SheltersWorkers => retainHumansBetweenCycles || humanSuccessor != null;
    public Vector3 WorkerPosition => GetDropHex() != null ? GetDropHex().transform.position : transform.position;
    public ResourceType RemoveResidentHuman()
    {
        foreach (var req in requirements)
        {
            if (req.resourceType == null || !req.resourceType.isHumanResource || req.currentAmount <= 0) continue;
            req.currentAmount--;
            if (_isProcessing)
            {
                _crystalCyclePaused = true;
                foreach (var timer in GetComponentsInChildren<TimerController>(true))
                    if (timer.CrystalOwner == this) timer.PauseCrystalCycle();
            }
            UpdateIndicator();
            OrderManager.Instance?.ForceUpdateOrders();
            return req.resourceType;
        }
        return null;
    }
    private void Start()
    {
        bool production = outputResources.Any(o => o.prefab != null && o.prefab.GetComponent<ResourceItem>() != null);
        if ((production || SheltersWorkers) && requirements.Any(r => r.resourceType != null && r.resourceType.isHumanResource))
        {
            foreach (var timer in GetComponentsInChildren<TimerController>(true))
            {
                // Cleanup/visual timers must finish after the final worker has left.
                // Match the production callback, as WorldFlashlightAvailability does.
                if (timer.CrystalOwner != null || timer.OnTimerEnd == null) continue;
                for (int i = 0; i < timer.OnTimerEnd.GetPersistentEventCount(); i++)
                    if (timer.OnTimerEnd.GetPersistentTarget(i) == this &&
                        timer.OnTimerEnd.GetPersistentMethodName(i) == nameof(FinishProcessing))
                    { timer.BindCrystalOwner(this); break; }
            }
            if (GetComponent<ResourceWorkforce>() == null) gameObject.AddComponent<ResourceWorkforce>();
        }
    }

    protected virtual void Awake() { 
        if (retainHumansBetweenCycles && consumeFoodPerCycle)
        {
            var food = Resources.Load<ResourceType>("ResourceTypes/Berry");
            if (food != null)
            {
                var ration = requirements.FirstOrDefault(r => r.resourceType == food);
                if (ration == null) requirements.Add(new ResourceRequirement { resourceType = food, requiredAmount = 1 });
                else ration.requiredAmount = 1;
            }
        }
        if (iconsContainer != null) _containerBasePos = iconsContainer.localPosition;
        _myCollider = GetComponent<Collider2D>();
        if (storageFullVisual != null) storageFullVisual.SetActive(false);
    }

    protected virtual void OnEnable() {
        ActiveInstances.Add(this);
        _lastFlagState = HasLogisticFlag();
        _wasFull = IsStorageFull(); 
        UpdateIndicator(); 
        if (OrderManager.Instance != null) OrderManager.Instance.RegisterRequester(this);
    }

    protected virtual void OnDisable() {
        ActiveInstances.Remove(this);
        if (OrderManager.Instance != null) OrderManager.Instance.UnregisterRequester(this);
    }

    protected virtual void Update() {
        if (iconsContainer != null && iconsContainer.gameObject.activeSelf) {
            iconsContainer.localPosition = _containerBasePos;
        }

        UpdateStorageStatus();

        bool currentFlag = HasLogisticFlag();
        if (currentFlag != _lastFlagState) {
            _lastFlagState = currentFlag;
            UpdateIndicator(); 
            if (OrderManager.Instance != null) OrderManager.Instance.ForceUpdateOrders();
        }

        if (Time.time > _lastValidationTime + 2f) {
            ValidateReservations();
            _lastValidationTime = Time.time;
        }
    }

    public virtual bool IsStorageFull() {
        _spawnedResources.RemoveAll(item => item == null);
        int activeCount = _spawnedResources.Count(obj => obj.activeInHierarchy);
        return activeCount >= maxProductionPool;
    }

    private void UpdateStorageStatus() {
        bool currentlyFull = IsStorageFull();

        if (_wasFull && !currentlyFull) {
            _wasFull = false;
            if (storageFullVisual != null) storageFullVisual.SetActive(false);
            OnStorageFullChanged?.Invoke(false);
            if (fieldRecipe != null && !_isProcessing) CheckCompletion(); 
            UpdateIndicator(); 
            if (OrderManager.Instance != null) OrderManager.Instance.ForceUpdateOrders();
        } 
        else if (!_wasFull && currentlyFull) {
            _wasFull = true;
            if (storageFullVisual != null) storageFullVisual.SetActive(true);
            OnStorageFullChanged?.Invoke(true); 
            UpdateIndicator(); 
        }
    }

    private System.Func<bool> dedicatedDeliveryGate;
    public bool HasDedicatedDelivery => dedicatedDeliveryGate != null;

    public void SetDedicatedDeliveryGate(System.Func<bool> gate) => dedicatedDeliveryGate = gate;

    public virtual bool HasLogisticFlag() {
        if (dedicatedDeliveryGate != null) return dedicatedDeliveryGate();
        if (GameFoundation.MetaProgression.WorldMilitaryLightRules.BlocksWork(transform.position)) return false;
        if (_crystalControlled) return _crystalFlag != null && _crystalFlag.isActiveAndEnabled && _crystalFlag.CrystalTarget == this;
        if (ignoreFlag) return true;
        if (_myCollider == null) return false;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true; 
        List<Collider2D> results = new List<Collider2D>();
        
        int count = _myCollider.Overlap(filter, results);
        for (int i = 0; i < count; i++) {
            if (results[i] != null && results[i].TryGetComponent<LogisticFlag>(out var flag) &&
                (!flag.CrystalControlled || flag.CrystalTarget == this)) return true;
        }
        return false;
    }

    public bool NeedsAnyResource() {
        if (WorldHexFog.BlocksWork(WorkerPosition)) return false;
        if (maxProductionCycles > 0 && _completedCycles >= maxProductionCycles) {
            return false;
        }
        
        if (!isActiveAndEnabled || !HasLogisticFlag()) return false;
        if (fieldRecipe == null && ((_isProcessing && !IsCyclePaused) || IsStorageFull())) return false;
        return requirements.Any(NeedsDelivery);
    }

    public void ReserveResource(ResourceType type) {
        if (fieldRecipe == null && IsStorageFull()) return;
        var req = requirements.FirstOrDefault(r => ResourceCatalog.Matches(r.resourceType, type));
        if (req != null) {
            req.reservedAmount++;
            UpdateIndicator();
        }
    }

    public void ForceCancelReservation(ResourceType type) {
        var req = requirements.FirstOrDefault(r => ResourceCatalog.Matches(r.resourceType, type));
        if (req != null) {
            req.reservedAmount = Mathf.Max(0, req.reservedAmount - 1);
            _carryingToUs = Mathf.Max(0, _carryingToUs - 1);
            UpdateIndicator();
        }
    }

    public void StartPhysicalDelivery() { 
        if (fieldRecipe == null && IsStorageFull()) return;
        _carryingToUs++; 
        UpdateIndicator(); 
    }

    public void DeliverResource(ResourceType type) {
        var req = requirements.FirstOrDefault(r => ResourceCatalog.Matches(r.resourceType, type));
        if (req != null && req.currentAmount < DeliveryTarget(req)) {
            req.currentAmount++;
            req.reservedAmount = Mathf.Max(0, req.reservedAmount - 1);
            _carryingToUs = Mathf.Max(0, _carryingToUs - 1);
            
            // A replacement worker continues a paid cycle; delivery hooks must not restart it.
            if (!_isProcessing)
            {
                OnResourceReceived?.Invoke();
                req.OnOneUnitDelivered?.Invoke();
                if (req.currentAmount >= req.requiredAmount) req.OnAllUnitsDelivered?.Invoke();
            }

            CheckCompletion();
            UpdateIndicator();
        }
    }

    public int SendHumansHome(ResourceType humanType, Warehouse warehouse)
    {
        if (humanType == null || warehouse == null) return 0;

        int sent = 0;
        foreach (var requirement in requirements)
        {
            if (requirement.resourceType != humanType) continue;
            while (requirement.currentAmount > 0 && warehouse.SendHumanHomeFrom(transform.position))
            {
                requirement.currentAmount--;
                sent++;
            }
            requirement.reservedAmount = 0;
        }

        if (sent > 0) UpdateIndicator();
        return sent;
    }

    protected virtual void CheckCompletion() {
        if (WorldHexFog.BlocksWork(WorkerPosition)) return;
        if (IsCyclePaused)
        {
            if (!HasLogisticFlag() || !CrystalResourcesReady) return;
            _crystalCyclePaused = false;
            foreach (var timer in GetComponentsInChildren<TimerController>(true))
                if (timer.CrystalOwner == this) timer.ResumeCrystalCycle();
            UpdateIndicator();
            return;
        }
        if (_crystalControlled && (_isProcessing || !HasLogisticFlag() || !CanSelectCrystalCycle)) return;
        if (requirements.All(r => r.currentAmount >= r.requiredAmount)) {
            _isProcessing = true;
            OnAllResourcesReceived?.Invoke();
            if (_crystalControlled)
                foreach (var timer in GetComponentsInChildren<TimerController>(true))
                    if (timer.CrystalOwner == this && !timer.IsRunning)
                    {
                        if (retainHumansBetweenCycles) timer.ResetTimer();
                        else timer.ResumeCrystalCycle();
                    }
        }
    }

    public virtual void FinishProcessing() {
        if (WorldHexFog.BlocksWork(WorkerPosition) || fieldRecipe!=null && (!isActiveAndEnabled || !HasLogisticFlag())) return;
        if (humanSuccessor != null)
        {
            foreach (var req in requirements)
            {
                if (req.resourceType == null || !req.resourceType.isHumanResource) continue;
                var next = humanSuccessor.requirements.FirstOrDefault(r => r.resourceType == req.resourceType);
                if (next == null) continue;
                int count = Mathf.Min(req.currentAmount, Mathf.Max(0, next.requiredAmount - next.currentAmount));
                next.currentAmount += count;
                req.currentAmount -= count;
            }
            humanSuccessor.UpdateIndicator();
        }
        bool success = fieldRecipe?.rollSuccess != true || Random.Range(0,100) < Mathf.Clamp(fieldRecipe.baseSuccessPercent +
            GameFoundation.Base.EquipmentUpgrades.PercentPerLevel(fieldRecipe.successUpgrade) * GameFoundation.Base.EquipmentUpgrades.Level(fieldRecipe.successUpgrade),0,100);
        if(success)
        {
            SpawnAllResults();
            if(fieldRecipe!=null)GameFoundation.Quests.RequiredTutorialProgress.Record("crafted");
        }
        else GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Неудача"),GameFoundation.UI.NotificationKind.Negative);
        _isProcessing = false;
        _crystalCyclePaused = false;
        if (fieldRecipe == null) _carryingToUs = 0;
        foreach (var req in requirements) {
            if (fieldRecipe != null && !req.resourceType.isHumanResource)
            {
                req.currentAmount = Mathf.Max(0, req.currentAmount - req.requiredAmount);
                continue;
            }
            if (!retainHumansBetweenCycles || req.resourceType == null || !req.resourceType.isHumanResource)
                req.currentAmount = 0;
            req.reservedAmount = 0;
        }
        
        _completedCycles++;
        
        if (maxProductionCycles > 0 && _completedCycles >= maxProductionCycles) {
            Debug.Log($"[ResourceRequester] Достигнут лимит циклов: {_completedCycles}/{maxProductionCycles}");
            if (releaseHexCrystalsOnDepletion && !_depletionCrystalsRequested)
            {
                _depletionCrystalsRequested = true;
                var hex = GetDropHex();
                GameFoundation.MetaProgression.PortalTowerProgression.Instance?.AwardDepletedHexExperience(
                    gameObject, hex != null ? hex.transform.position : transform.position);
            }
        }
        
        OnActionExecuted?.Invoke();
        UpdateIndicator();
    }

    public virtual void UpdateIndicator() {
        if (iconsContainer == null) return;
        
        foreach (var icon in _activeIcons) if(icon) Destroy(icon);
        _activeIcons.Clear();

        var fog = WorldHexFog.At(WorkerPosition);
        if (fog != null && fog.IsClosed)
        {
            iconsContainer.gameObject.SetActive(false);
            return;
        }

        if (!isActiveAndEnabled || fieldRecipe == null && ((_isProcessing && !IsCyclePaused) || IsStorageFull())) {
            iconsContainer.gameObject.SetActive(false);
            return;
        }

        if (maxProductionCycles > 0 && _completedCycles >= maxProductionCycles) {
            iconsContainer.gameObject.SetActive(false);
            return;
        }

        List<ResourceType> resourcesInTransit = new List<ResourceType>();
        
        var porters = Object.FindObjectsByType<Porter>(FindObjectsSortMode.None);
        foreach (var p in porters) {
            if (p.GetCurrentJob() == this && p.IsCarryingResource()) {
                resourcesInTransit.Add(p.GetCarriedResourceType());
            }
        }
        
        if (OrderManager.Instance != null) {
            var humans = OrderManager.Instance.GetHumanUnitsForRequester(this);
            foreach (var h in humans) {
                resourcesInTransit.Add(h.GetCarriedResourceType());
            }
        }

        var displayIcons = new List<(ResourceType type, bool isInTransit, int count)>();
        
        foreach (var req in requirements) {
            int needed = DeliveryTarget(req) - req.currentAmount;
            if (needed > 6)
            {
                displayIcons.Add((req.resourceType, false, needed));
                continue;
            }
            for (int i = 0; i < needed; i++) {
                if (resourcesInTransit.Contains(req.resourceType)) {
                    displayIcons.Add((req.resourceType, true, 1));
                    resourcesInTransit.Remove(req.resourceType);
                } else {
                    displayIcons.Add((req.resourceType, false, 1));
                }
            }
        }

        if (displayIcons.Count == 0) {
            iconsContainer.gameObject.SetActive(false);
            return;
        }

        iconsContainer.gameObject.SetActive(true);
        iconsContainer.localPosition = _containerBasePos;
        float totalWidth = (displayIcons.Count - 1) * iconSpacing;
        float startX = -totalWidth / 2f;

        for (int i = 0; i < displayIcons.Count; i++) {
            var (type, isInTransit, count) = displayIcons[i];
            
            GameObject prefabToUse = isInTransit ? inTransitIconPrefab : iconPrefab;
            if (prefabToUse == null) prefabToUse = iconPrefab;
            if (prefabToUse == null) continue;
            
            GameObject newIcon = Instantiate(prefabToUse, iconsContainer);
            newIcon.transform.localPosition = new Vector3(startX + (i * iconSpacing), 0, 0);
            
            if (newIcon.TryGetComponent(out SpriteRenderer sr)) {
                sr.sprite = type.resourceIcon;
                if (count > 1)
                {
                    var amount = new GameObject("Quantity").AddComponent<TMPro.TextMeshPro>();
                    amount.transform.SetParent(newIcon.transform, false);
                    amount.transform.localPosition = new Vector3(0, -.23f, 0);
                    amount.font = Resources.Load<TMPro.TMP_FontAsset>("Fonts/Pixellari Reading UI");
                    amount.fontSize = 2.4f;
                    amount.alignment = TMPro.TextAlignmentOptions.Center;
                    amount.renderer.sortingLayerID = sr.sortingLayerID;
                    amount.renderer.sortingOrder = sr.sortingOrder + 1;
                    amount.text = count.ToString();
                }
            }
            
            _activeIcons.Add(newIcon);
        }
    }

    private void ValidateReservations() {
        if ((_isProcessing && !IsCyclePaused) || !gameObject.activeInHierarchy || IsStorageFull()) return;

        if (!HasLogisticFlag()) {
            bool changed = false;
            foreach(var req in requirements) {
                if(req.reservedAmount > 0) { req.reservedAmount = 0; changed = true; }
            }
            if(changed) { _carryingToUs = 0; UpdateIndicator(); }
            return;
        }

        // === СЧИТАЕМ PORTER'ОВ ===
        var validPorters = Object.FindObjectsByType<Porter>(FindObjectsSortMode.None)
            .Where(p => p.GetCurrentJob() == this && p.GetTarget() != null)
            .ToList();

        // === СЧИТАЕМ HUMAN UNIT'ОВ ===
        var validHumans = new List<HumanUnit>();
        if (OrderManager.Instance != null)
        {
            validHumans = OrderManager.Instance.GetHumanUnitsForRequester(this);
        }

        bool needsUpdate = false;
        
        foreach (var req in requirements)
        {
            int actualCarriers = 0;
            
            if (req.resourceType.isHumanResource)
            {
                // Для людей считаем HumanUnit'ов
                actualCarriers = validHumans.Count(h => h.GetCarriedResourceType() == req.resourceType);
            }
            else
            {
                // Для обычных ресурсов считаем Porter'ов
                actualCarriers = validPorters.Count(p => ResourceCatalog.Matches(req.resourceType, p.GetCarriedResourceType()));
            }

            if (req.reservedAmount > actualCarriers)
            {
                req.reservedAmount = actualCarriers;
                needsUpdate = true;
            }
        }
        
        if (needsUpdate) { 
            _carryingToUs = validPorters.Count + validHumans.Count;
            UpdateIndicator(); 
            if (OrderManager.Instance != null) OrderManager.Instance.ForceUpdateOrders();
        }
    }

    protected void SpawnAllResults() {
        _spawnedResources.RemoveAll(item => item == null);
        HexMagnet dropHex = GetDropHex();
        var animalSource = GetComponent<GameFoundation.MetaProgression.ExpeditionAnimalSource>();
        foreach (var output in outputResources) {
            if (output.prefab == null) continue;
            bool guaranteed = guaranteedOutputs.Count > 0 && output.prefab.TryGetComponent<ResourceItem>(out var scouted) &&
                guaranteedOutputs.RemoveAll(r => ResourceCatalog.Matches(r, output.resourceOverride ?? scouted.type)) > 0;
            if (!guaranteed && output.dropChance > 0f && output.dropChance < 1f && Random.value >= output.dropChance) continue;
            for (int i = 0; i < output.count; i++) {
                Vector3 origin = transform.position;
                Vector3 spawnTarget = (spawnPoint != null ? spawnPoint.position : origin) + new Vector3(Random.Range(-spawnSpread, spawnSpread), Random.Range(-spawnSpread, spawnSpread), 0);
                if (dropHex != null && output.prefab.GetComponent<ResourceItem>() != null)
                    spawnTarget = GetResourceDropPosition(dropHex.transform.position, origin.z);
                GameObject res = Instantiate(output.prefab, origin, Quaternion.identity);
                if (res.CompareTag("Untagged")) res.tag = "Resource";
                _spawnedResources.Add(res);
                StartCoroutine(TossResource(res.transform, origin, spawnTarget));
                if (res.TryGetComponent<ResourceItem>(out var item))
                {
                    if (guaranteed) item.FromScoutedHex = true;
                    if (fieldRecipe != null && GameFoundation.Base.EquipmentItem.Supported(fieldRecipe.output.Id))
                        item.Equipment = GameFoundation.Base.EquipmentItem.Forge(fieldRecipe,fieldCrystals);
                    if (output.resourceOverride != null)
                        GameFoundation.MetaProgression.ExpeditionTasks.SetDropType(item, output.resourceOverride);
                    GameFoundation.Audio.GameAudioController.PlayResourceGain(.3f);
                    ResourceProduced?.Invoke(this, item);
                    var hide = guaranteedOutputs.Find(r => r.Id == "Hide");
                    bool scoutedHide = hide != null && item.type?.Id=="Meat" &&
                        animalSource?.Animal==GameFoundation.MetaProgression.ExpeditionAnimalSource.Kind.Boar;
                    var bonus=scoutedHide?hide:animalSource!=null?
                        GameFoundation.MetaProgression.ExpeditionTasks.RollBonusDrop(item,animalSource.Animal):null;
                    if (bonus!=null)
                    {
                        var extra = Instantiate(output.prefab, origin, Quaternion.identity);
                        if (extra.CompareTag("Untagged")) extra.tag = "Resource";
                        _spawnedResources.Add(extra);
                        var bonusItem = extra.GetComponent<ResourceItem>();
                        if(scoutedHide){bonusItem.FromScoutedHex=true;guaranteedOutputs.Remove(hide);}
                        GameFoundation.MetaProgression.ExpeditionTasks.SetDropType(bonusItem, bonus);
                        var bonusTarget = dropHex != null ? GetResourceDropPosition(dropHex.transform.position, origin.z)
                            : spawnTarget + Vector3.right * .25f;
                        StartCoroutine(TossResource(extra.transform, origin, bonusTarget));
                        GameFoundation.Audio.GameAudioController.PlayResourceGain(.3f);
                        ResourceProduced?.Invoke(this, bonusItem);
                    }
                }
            }
        }
    }

    internal HexMagnet GetDropHex() {
        var parentHex = GetComponentInParent<HexMagnet>();
        if (parentHex != null) return parentHex;
        HexMagnet nearest = null;
        float distance = 2f * 2f;
        foreach (var hex in HexMagnet.ActiveInstances) {
            if (hex == null) continue;
            float candidate = ((Vector2)(hex.transform.position - transform.position)).sqrMagnitude;
            if (candidate < distance) { distance = candidate; nearest = hex; }
        }
        return nearest;
    }

    private Vector3 GetResourceDropPosition(Vector3 center, float z) {
        if (!_resourceDropPositionInitialized) {
            _resourceDropPosition = Random.value;
            _resourceDropPositionInitialized = true;
        }
        // Golden-ratio spacing spreads both a batch and successive cycles around the hex.
        _resourceDropPosition = Mathf.Repeat(_resourceDropPosition + .61803399f, 1f);
        float edgePosition = Mathf.Lerp(.12f, 4.88f, _resourceDropPosition);
        int edge = Mathf.FloorToInt(edgePosition);
        Vector2 half = new Vector2(Mathf.Max(.1f, resourceDropHalfSize.x), Mathf.Max(.1f, resourceDropHalfSize.y));
        // Walk the five edges from bottom-right to bottom-left, leaving the bottom free.
        Vector2 a = ResourceDropCorner(edge, half);
        Vector2 b = ResourceDropCorner(edge + 1, half);
        Vector2 offset = Vector2.Lerp(a, b, edgePosition - edge) * Random.Range(.86f, .96f);
        return new Vector3(center.x + offset.x, center.y + offset.y, z);
    }

    private static Vector2 ResourceDropCorner(int corner, Vector2 half) {
        switch (corner) {
            case 0: return new Vector2(half.x * .5f, -half.y);
            case 1: return new Vector2(half.x, 0f);
            case 2: return new Vector2(half.x * .5f, half.y);
            case 3: return new Vector2(-half.x * .5f, half.y);
            case 4: return new Vector2(-half.x, 0f);
            default: return new Vector2(-half.x * .5f, -half.y);
        }
    }

    protected IEnumerator TossResource(Transform tr, Vector3 start, Vector3 end) {
        float elapsed = 0;
        while (elapsed < 0.6f) {
            elapsed += Time.deltaTime;
            float p = elapsed / 0.6f;
            Vector3 pos = Vector3.Lerp(start, end, p);
            pos.y += Mathf.Sin(p * Mathf.PI) * 1.0f;
            if (tr != null) tr.position = pos;
            yield return null;
        }
        if (tr != null) tr.position = end;
    }
}
