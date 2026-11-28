using UnityEngine;
using UnityEngine.Events;
using GameFoundation.Bestiary;
using TMPro;
using DG.Tweening;
using System.Collections;
using System.Linq;

public class HexBlocker : MonoBehaviour
{
    public static readonly System.Collections.Generic.HashSet<HexBlocker> ActiveInstances = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => ActiveInstances.Clear();
    private void OnEnable() => ActiveInstances.Add(this);
    private void OnDisable() => ActiveInstances.Remove(this);
    [Header("Настройки группы")]
    public int groupID; 

    [Header("Ссылки на объекты")]
    [SerializeField] private GameObject lockedVisual;   
    [SerializeField] private GameObject unlockedVisual; 
    
    [Header("Настройки опасности")]
    [SerializeField] private GameObject skullIcon; 
    [SerializeField] private TextMeshPro dangerText; 
    [SerializeField] private string dangerPrefix = "LVL "; 

    [Header("Настройки сетки")]
    [SerializeField] private float checkRadius = 1.1f; 
    [SerializeField] private LayerMask hexLayer;       

    [Header("Стартовое состояние")]
    [Tooltip("Этот гекс доступен с начала игры независимо от числа соседей.")]
    [SerializeField] private bool unlockedAtStart;

    [Header("События")]
    public UnityEvent OnHexUnlocked; 

    [Header("Тревога")]
    [Tooltip("Сколько тревоги добавить при первом открытии этого гекса.")]
    [SerializeField, Min(0f)] private float alarmOnUnlock = 5f;

    [Header("Настройки анимации исчезновения")]
    [SerializeField] private float destroyScale = 1.1f;
    [SerializeField] private float destroyDuration = 0.5f;

    [HideInInspector] public GameObject prefabToSpawn;
    internal GameFoundation.MetaProgression.FieldSite FieldSite { get; set; }
    internal int FieldDanger { get; set; }
    internal bool IsEmptyFieldHex => FieldDanger > 0 && FieldSite == GameFoundation.MetaProgression.FieldSite.Empty &&
        prefabToSpawn == null && !HasAbandonedCart && !shouldAutoUnlock;
    internal bool HasAbandonedCart { get; set; }
    [HideInInspector] public int assignedDangerLevel;
    [HideInInspector] public bool shouldAutoUnlock;

    private HexManager _hexManager;
    private bool _isRemoved = false;
    private bool _isCurrentlyUnlocked = false; 
    private bool _alarmRaised;
    private AlarmSystem _alarmSystem;
    private WorldHexFog fogState;
    private Vector3 coverScale;
    private SpriteRenderer[] coverRenderers;
    private Color[] coverColors;

    public bool IsExplored => _isRemoved;
    public bool WillAutoUnlock => shouldAutoUnlock;
    private readonly System.Collections.Generic.List<ResourceType> surveyResources = new();
    internal void AddSurveyResource(ResourceType item)
    {
        if (item != null && !surveyResources.Contains(item)) surveyResources.Add(item);
    }
    public bool IsBlocked => !_isRemoved && gameObject.activeInHierarchy && !_isCurrentlyUnlocked;
    public float UnlockAlarmAmount => _alarmRaised ? 0f : (AlarmSystem.Instance?.ExpeditionActionMultiplier ?? 1f) * ScientificUpgrades.ReduceAlarm(alarmOnUnlock,
        _hexManager != null && _hexManager.Stats != null ? _hexManager.Stats.HexAlarmReduction : 0f);
    private bool StartsUnlocked => unlockedAtStart ||
        (GetComponentInParent<HexMapGenerator>() is HexMapGenerator generator && generator.IsFirstRingHex(transform));

    public void SetUnlockedAtStart(bool value) => unlockedAtStart = value;

    private void Awake()
    {
        coverScale = transform.localScale;
        coverRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        coverColors = new Color[coverRenderers.Length];
        for (int i = 0; i < coverRenderers.Length; i++) coverColors[i] = coverRenderers[i].color;
        _hexManager = Object.FindFirstObjectByType<HexManager>();
        _alarmSystem = Object.FindFirstObjectByType<AlarmSystem>();
        
        // УБРАНО: выключение skullIcon и dangerText отсюда
        // Они будут выключены в Start() после проверки опасности
    }

    private void Start()
    {
        // Сначала гарантированно выключаем визуал опасности
        if (skullIcon != null) skullIcon.SetActive(false);
        if (dangerText != null) dangerText.gameObject.SetActive(false);
        
        if (shouldAutoUnlock && !StartsUnlocked)
        {
            RemoveHex(); 
            return;      
        }

        // Теперь проверяем опасность и включаем визуал если нужно
        if (assignedDangerLevel > 0)
        {
            UpdateDangerVisuals();  // Включаем череп и текст
            ForceUnlockAndStartTimer();
        }
        
        CheckStatus(true);
    }

    public void AssignContent(GameObject prefab, int dangerLevel, bool autoUnlock)
    {
        prefabToSpawn = prefab;
        HasAbandonedCart = false;
        assignedDangerLevel = dangerLevel;
        shouldAutoUnlock = autoUnlock;
        // УБРАНО: UpdateDangerVisuals() отсюда, так как Awake гекса может выполниться позже
    }

    private void UpdateDangerVisuals()
    {
        bool hasDanger = assignedDangerLevel > 0;

        if (skullIcon != null) 
            skullIcon.SetActive(hasDanger);

        if (dangerText != null)
        {
            dangerText.gameObject.SetActive(hasDanger);
            if (hasDanger)
            {
                dangerText.text = dangerPrefix + assignedDangerLevel.ToString();
            }
        }
    }

    private void ForceUnlockAndStartTimer()
    {
        _isCurrentlyUnlocked = true;
        if (lockedVisual != null) lockedVisual.SetActive(false);
        if (unlockedVisual != null) unlockedVisual.SetActive(true);
        OnHexUnlocked?.Invoke();

        // Ищем таймер во всех дочерних объектах (включая вложенные)
        TimerController timer = GetComponentInChildren<TimerController>(true);
        if (timer != null)
        {
            GlobalStats stats = _hexManager != null ? _hexManager.Stats : null;
            // Базовое время открытия задаётся непосредственно на TimerController.
            // Уровень опасности отвечает за опасность гекса, но не должен скрыто
            // перезаписывать значение Duration из инспектора.
            float calculatedTime = timer.ConfiguredDuration;
            if (stats != null) calculatedTime *= stats.HexOpeningTimeMultiplier;
            timer.SetDurationAndStart(calculatedTime);
        }
        else
        {
            Debug.LogWarning($"[HexBlocker] TimerController не найден в детях {gameObject.name}!");
        }
    }

    public void RemoveHex()
    {
        if (_isRemoved) return;
        _isRemoved = true;
        if (fogState != null)
        {
            // This tile's content, rewards and alarm already exist. Only lift its cover again.
            fogState.Reopened();
            if (TryGetComponent(out Collider2D repeatedCollider)) repeatedCollider.enabled = false;
            AnimateAndDestroy();
            return;
        }
        if (!shouldAutoUnlock)
        {
            fogState = WorldHexFog.Remember(this);
            if (gameObject.scene.name == "World")
                GameFoundation.MetaProgression.PortalProgression.RecordOpenedHex();
            GameFoundation.MetaProgression.PortalTowerProgression.Instance?.RegisterOpenedHex(this);
        }
        if (!shouldAutoUnlock && prefabToSpawn == null && !HasAbandonedCart && !IsEmptyFieldHex)
            GameFoundation.MetaProgression.PortalTowerProgression.Instance?.AwardHexExperience(transform.position);
        RaiseAlarmForUnlock();

        if (prefabToSpawn != null)
        {
            GameObject spawned = Instantiate(prefabToSpawn, transform.position, Quaternion.identity);
            var requesters = spawned.GetComponentsInChildren<ResourceRequester>(true);
            if (FieldSite == GameFoundation.MetaProgression.FieldSite.Ruins)
                foreach (var requester in requesters) requester.SetRuinDifficulty(FieldDanger);
            foreach (var resource in surveyResources)
            {
                var supplier = System.Array.Find(requesters, requester => requester.ProducesResource(resource) ||
                    resource.Id == "Hide" && requester.GetComponent<GameFoundation.MetaProgression.ExpeditionAnimalSource>()?.Animal ==
                    GameFoundation.MetaProgression.ExpeditionAnimalSource.Kind.Boar);
                if (supplier != null)
                {
                    supplier.GuaranteeNextOutput(resource);
                    if (FieldSite == GameFoundation.MetaProgression.FieldSite.MagicOre && resource.Id == "MagicOre" &&
                        GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance"))
                        supplier.SetMinimumYield(resource, GameFoundation.MetaProgression.FieldExpedition.Settings.trainingOreYield);
                    continue;
                }
                var item = System.Array.Find(spawned.GetComponentsInChildren<ResourceItem>(true), i => ResourceCatalog.Matches(resource, i.type));
                if (item != null) item.FromScoutedHex = true;
                else ResourceItem.DropScoutedResource(resource, transform.position, gameObject.scene);
            }
            BestiaryService.RegisterSpawn(prefabToSpawn, spawned);
            if (_alarmSystem != null) _alarmSystem.RegisterSpawnedEnemy(prefabToSpawn, spawned);
            
            if (_hexManager != null)
            {
                _hexManager.PlayBumpAnimation(spawned);
            }
        }
        if (HasAbandonedCart && ResourceCatalog.Find("Cart") is ResourceType cart)
            SpawnAbandonedCarts(cart);
        if (prefabToSpawn == null)
            foreach (var resource in surveyResources) ResourceItem.DropScoutedResource(resource, transform.position, gameObject.scene);
        surveyResources.Clear();

        if (TryGetComponent(out Collider2D col)) col.enabled = false;

        if (skullIcon != null) skullIcon.SetActive(false);
        if (dangerText != null) dangerText.gameObject.SetActive(false);

        NotifyNeighbors();

        AnimateAndDestroy();
    }

    private void SpawnAbandonedCarts(ResourceType cart)
    {
        var choices = ResourceCatalog.ExpeditionCargo.ToArray();
        var offsets = AbandonedCartOffsets(Random.Range(GameFoundation.Base.EntityBalance.Spawn?.minimumCarts ?? 1, (GameFoundation.Base.EntityBalance.Spawn?.maximumCarts ?? 4) + 1));
        for (int i = 0; i < offsets.Length; i++)
        {
            float chance = GameFoundation.Base.EntityBalance.Spawn?.cartCargoChance ?? .3f;
            var cargo = FieldDanger > 0 ? GameFoundation.MetaProgression.FieldExpedition.Settings.RollCargo(choices, FieldDanger, chance) :
                Random.value < chance && choices.Length > 0 ? choices[Random.Range(0, choices.Length)] : null;
            ResourceItem.DropCart(cart, transform.position + (Vector3)offsets[i], gameObject.scene, cargo, (GameFoundation.Base.EntityBalance.Spawn?.cargoBaseQuantity ?? 2) + i * (GameFoundation.Base.EntityBalance.Spawn?.cargoQuantityStep ?? 2));
        }
    }

    private static Vector2[] AbandonedCartOffsets(int count)
    {
        var offsets = new Vector2[count];
        int placed = 0;
        for (int layout = 0; layout < 12 && placed < count; layout++)
        {
            placed = 0;
            for (int attempt = 0; attempt < 48 && placed < count; attempt++)
            {
                Vector2 sample = Random.insideUnitCircle;
                if (sample.sqrMagnitude < .12f) continue;
                Vector2 candidate = Vector2.Scale(sample, new Vector2(.94f, .76f));
                candidate = new Vector2(Mathf.Round(candidate.x * 32f), Mathf.Round(candidate.y * 32f)) / 32f;
                bool overlaps = false;
                for (int i = 0; i < placed; i++)
                {
                    Vector2 separation = offsets[i] - candidate;
                    if (Mathf.Abs(separation.x) < .75f && Mathf.Abs(separation.y) < .625f)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (!overlaps) offsets[placed++] = candidate;
            }
        }
        if (placed < count)
        {
            for (int i = 0; i < count; i++)
                offsets[i] = new Vector2(
                    (i % 2 == 0 ? -1 : 1) * Random.Range(13, 21) / 32f,
                    (i < 2 ? 1 : -1) * Random.Range(10, 15) / 32f);
        }
        System.Array.Sort(offsets, (a, b) => b.y.CompareTo(a.y));
        return offsets;
    }

    public void RestoreFogCover()
    {
        DOTween.Kill(transform);
        _isRemoved = false;
        _isCurrentlyUnlocked = true;
        transform.localScale = coverScale;
        gameObject.SetActive(true);
        foreach (var unlocker in GetComponentsInChildren<HexLightUnlocker>(true)) unlocker.ResetForReclose();
        foreach (var timer in GetComponentsInChildren<TimerController>(true)) timer.ResetForFog();
        if (lockedVisual != null) lockedVisual.SetActive(false);
        if (unlockedVisual != null) unlockedVisual.SetActive(true);
        if (skullIcon != null) skullIcon.SetActive(false);
        if (dangerText != null) dangerText.gameObject.SetActive(false);
        if (TryGetComponent(out Collider2D collider)) collider.enabled = true;
        for (int i = 0; i < coverRenderers.Length; i++)
        {
            var renderer = coverRenderers[i];
            if (renderer == null) continue;
            DOTween.Kill(renderer);
            Color color = coverColors[i];
            renderer.color = new Color(color.r, color.g, color.b, 0);
            renderer.DOFade(color.a, .5f).SetEase(Ease.Linear).SetLink(gameObject);
        }
        DOVirtual.DelayedCall(.5f, () => { if (fogState != null) fogState.FinishFade(); }, false).SetLink(gameObject);
    }

    private void AnimateAndDestroy()
    {
        DOTween.Kill(transform);
        
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        foreach (var r in renderers) DOTween.Kill(r);

        transform.DOScale(destroyScale, destroyDuration).SetEase(Ease.OutQuad);

        foreach (var r in renderers)
        {
            r.DOFade(0f, destroyDuration).SetEase(Ease.InQuad);
        }
        
        if (dangerText != null)
        {
            DOTween.Kill(dangerText.rectTransform);
            dangerText.DOFade(0f, destroyDuration);
        }

        DOVirtual.DelayedCall(destroyDuration, () => 
        {
            gameObject.SetActive(false);
        }, false);
    }

    public void CheckStatus() => CheckStatus(false);

    public void CheckStatus(bool silent)
    {
        if (_isRemoved || !gameObject.activeInHierarchy || _isCurrentlyUnlocked) return;

        int neighborCount = 0;
        Collider2D[] neighbors = Physics2D.OverlapCircleAll(transform.position, checkRadius, hexLayer);
        
        foreach (var col in neighbors)
        {
            if (col != null && col.gameObject != this.gameObject)
            {
                neighborCount++;
            }
        }

        bool canUnlock = StartsUnlocked || neighborCount <= 4;

        if (canUnlock && !_isCurrentlyUnlocked)
        {
            _isCurrentlyUnlocked = true;
            OnHexUnlocked?.Invoke(); 

            if (!silent && lockedVisual != null && lockedVisual.activeSelf)
                StartCoroutine(AnimateUnlock());
            else if (lockedVisual != null)
                lockedVisual.SetActive(false);
            
            if (unlockedVisual != null) unlockedVisual.SetActive(true);
        }
        else if (!canUnlock)
        {
            _isCurrentlyUnlocked = false;
            if (lockedVisual != null) lockedVisual.SetActive(true);
            if (unlockedVisual != null) unlockedVisual.SetActive(false);
        }
    }

    private IEnumerator AnimateUnlock()
    {
        if (lockedVisual == null) yield break;
        Transform lockedTr = lockedVisual.transform;
        Vector3 initialScale = lockedTr.localScale;
        Vector3 targetScale = initialScale * 1.2f;
        float elapsed = 0;
        
        while (elapsed < 0.4f)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / 0.4f;
            lockedTr.localScale = Vector3.Lerp(initialScale, targetScale, t);
            if (lockedVisual.TryGetComponent(out SpriteRenderer sr))
            {
                Color c = sr.color;
                c.a = Mathf.Lerp(1f, 0f, t);
                sr.color = c;
            }
            yield return null;
        }
        lockedVisual.SetActive(false);
        lockedTr.localScale = initialScale; 
    }

    private void NotifyNeighbors()
    {
        float notifyRadius = checkRadius * 1.2f;
        Collider2D[] neighbors = Physics2D.OverlapCircleAll(transform.position, notifyRadius, hexLayer);
        
        foreach (var col in neighbors)
        {
            if (col == null || col.gameObject == this.gameObject) continue;
            
            HexBlocker hex = col.GetComponent<HexBlocker>();
            if (hex != null) hex.Invoke(nameof(CheckStatus), 0.05f);
        }
    }

    private void RaiseAlarmForUnlock()
    {
        if (_alarmRaised || alarmOnUnlock <= 0f) return;

        _alarmSystem ??= Object.FindFirstObjectByType<AlarmSystem>();
        if (_alarmSystem == null) return;

        float amount = UnlockAlarmAmount;
        _alarmRaised = true;
        _alarmSystem.AddAlarmFromAction(amount, transform.position, this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; 
        Gizmos.DrawWireSphere(transform.position, checkRadius);
    }
}
