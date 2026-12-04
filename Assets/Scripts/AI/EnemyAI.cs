using GameFoundation.Combat;
using UnityEngine;
using UnityEngine.Events;
using GameFoundation.MetaProgression;

public class EnemyAI : MonoBehaviour, IEnemyAI
{
    [Header("Настройки поиска")]
    [SerializeField] private string targetTag = "Player";
    [SerializeField] private bool preferWorkers;
    public bool PrefersWorkers => preferWorkers;
    [SerializeField, Min(0), InspectorName("Дальность обнаружения")] private float detectionRange = 3f;
    [SerializeField] private float attackRange = 0.5f; 

    [Header("Настройки атаки")]
    [SerializeField] private float baseAttackCooldown = 1.5f;
    [SerializeField] private float cooldownVariation = 0.4f; 

    [Header("Настройки защиты (Home)")]
    [SerializeField] private float homeStoppingDistance = 0.3f;
    [SerializeField] private float positionVariation = 3.0f; // Радиус случайного разброса вокруг базы

    [Header("События состояний")]
    public UnityEvent OnMove;   
    public UnityEvent OnStop;   
    public UnityEvent OnAttack; 

    private Combatant combat;
    private EnemyMovement movement;
    private SpearmanTactics spearman;
    public float AttackSpeedMultiplier
    {
        get { if (movement == null) movement = GetComponent<EnemyMovement>(); return movement != null ? movement.AreaSlowMultiplier : 1f; }
    }
    private float nextTargetSearch, nextHomeSearch;
    private Transform _target;
    private readonly CombatInvestigation investigation = new();
    private bool pendingHomeOrder;
    public bool IsInvestigating => investigation.Active;
    private bool IsFriendly => CompareTag("Player");
    private Transform _boundaryTarget;
    private PortalMeleeBoundary _portalBoundary;
    private Transform _homeTransform;

    private bool _isAttacking = false;
    private float _currentCooldown;
    private float _nextAttackTime;
    
    // Персональная точка юнита относительно центра базы
    private Vector2 _personalOffset;
    // Якорь-пустышка для EnemyMovement
    private GameObject _offsetAnchor; 
    private bool _hasAssignedHomePoint;
    private Vector3 _assignedHomePoint;

    public bool HasAssignedHomePoint => _hasAssignedHomePoint;
    public Vector3 AssignedHomePoint => _assignedHomePoint;
    public float BaseAttackRange => combat!=null?combat.RangeBeforeLevel:attackRange;
    public float BaseAttackCooldown => combat!=null?combat.IntervalBeforeLevel:baseAttackCooldown;
    public float CooldownVariation => cooldownVariation;
    public float DetectionRange => detectionRange * EnemyLevel.EliteFactor(this);
    public bool HasVisibleCombatTarget => _target != null && _target.CompareTag("Enemy1") &&
        CombatTargetRegistry.IsAlive(_target) && ((Vector2)(_target.position - transform.position)).sqrMagnitude <= DetectionRange * DetectionRange;

    void Awake()
    {
        combat=GetComponent<Combatant>();
        movement=GetComponent<EnemyMovement>();
        spearman=GetComponent<SpearmanTactics>();
        // Каждый юнит выбирает случайную точку в круге при рождении
        _personalOffset = Random.insideUnitCircle * positionVariation;
        
        // Создаем невидимую цель для перемещения
        _offsetAnchor = new GameObject($"Anchor_{gameObject.name}");
    }

    private void OnEnable()
    {
        GameFoundation.Audio.GameAudioController.Register(this);
        nextTargetSearch = Time.time + CombatTargetRegistry.Stagger;
    }

    public void ResetForSpawn()
    {
        investigation.Clear(); pendingHomeOrder = false;
        _target = null; _homeTransform = null; _isAttacking = false; _nextAttackTime = 0;
        _hasAssignedHomePoint = false; nextHomeSearch = 0;
        nextTargetSearch = Time.time + CombatTargetRegistry.Stagger;
        ResetCooldown();
        _boundaryTarget = null; _portalBoundary = null;
    }

    void Start() => ResetCooldown();

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (movement != null && movement.IsStunned)
        { _nextAttackTime += Time.deltaTime; OnStop?.Invoke(); return; }
        // Advance the existing attack cooldown at the slowed rate, including mid-cooldown entry/exit.
        if (_nextAttackTime > Time.time) _nextAttackTime += Time.deltaTime * (1f - AttackSpeedMultiplier);
        FindClosestTarget();
        if (_target == null && investigation.NeedsTravel(transform.position))
        { _offsetAnchor.transform.position = investigation.Position; OnMove?.Invoke(); return; }
        if (_target == null && IsFriendly && !pendingHomeOrder) { OnStop?.Invoke(); return; }

        if (_target == null)
        {
            ValidateOrFindHome();
        }

        if (_target != null)
        {
            HandleCombat();
        }
        else if (_homeTransform != null || _hasAssignedHomePoint)
        {
            ReturnToHome();
        }
        else
        {
            OnStop?.Invoke();
        }
    }

    private void ValidateOrFindHome()
    {
        if (_hasAssignedHomePoint)
        {
            _offsetAnchor.transform.position = _assignedHomePoint;
            return;
        }
        if (_homeTransform == null || !_homeTransform.gameObject.activeInHierarchy)
        {
            if (Time.time < nextHomeSearch) return;
            nextHomeSearch = Time.time + .5f;
            _homeTransform = CombatTargetRegistry.ClosestHome(transform.position);
        }
    }

    private void HandleCombat()
    {
        if (spearman != null && spearman.RetreatFrom(_target)) { OnMove?.Invoke(); return; }
        float distanceToTarget = Vector2.Distance(transform.position, _target.position);

        if (_boundaryTarget != _target)
        {
            _boundaryTarget = _target;
            _portalBoundary = CompareTag("Enemy1") ? _target.GetComponentInParent<PortalMeleeBoundary>() : null;
        }
        bool canReach = _portalBoundary != null
            ? _portalBoundary.IsAtBoundary(transform.position)
            : distanceToTarget <= BaseAttackRange * MilitaryExperience.Multiplier(this);

        if (canReach)
        {
            OnStop?.Invoke();
            if (!_isAttacking && Time.time >= _nextAttackTime)
            {
                if (CompareTag("Enemy1") && ResourceWorkforce.EvacuateExposedTarget(_target))
                { _target = null; return; }
                _isAttacking = true;
                OnAttack?.Invoke();
                _nextAttackTime = Time.time + _currentCooldown;
            }
        }
        else if (distanceToTarget <= DetectionRange && !_isAttacking)
        {
            OnMove?.Invoke();
        }
        else 
        { 
            OnStop?.Invoke(); 
        }
    }

    private void ReturnToHome()
    {
        // Целевая точка = Центр базы + Индивидуальный сдвиг
        Vector3 targetPoint = _hasAssignedHomePoint
            ? _assignedHomePoint
            : _homeTransform.position + (CompareTag("Enemy1") ? Vector3.zero : (Vector3)_personalOffset);
        _offsetAnchor.transform.position = targetPoint;

        float distanceToPoint = Vector2.Distance(transform.position, targetPoint);

        if (distanceToPoint > (_hasAssignedHomePoint ? .08f : homeStoppingDistance))
        {
            OnMove?.Invoke();
        }
        else
        {
            if (IsFriendly) pendingHomeOrder = false;
            OnStop?.Invoke();
        }
    }

    private void FindClosestTarget()
    {
        if (_target != null && (!CombatTargetRegistry.IsAlive(_target) || Vector2.Distance(transform.position,_target.position) > DetectionRange)) _target = null;
        if (Time.time < nextTargetSearch) return;
        nextTargetSearch = Time.time + .15f;
        _target = CompareTag("Enemy1") && targetTag == "Player"
            ? CombatTargetRegistry.ClosestHostileTarget(transform.position, DetectionRange, preferWorkers, DetectionRange)
            : CombatTargetRegistry.Closest(targetTag, transform.position, false, null, float.PositiveInfinity, DetectionRange);
        if (_target != null) investigation.Clear();
    }

    public void OnTakeDamage(Transform attacker = null)
    {
        if (attacker == null) return;
        _isAttacking = false;
        var visible = CombatInvestigation.LivingAttacker(attacker);
        if (visible != null && Vector2.Distance(transform.position,visible.position) <= DetectionRange)
        {
            _target = visible; investigation.Clear();

            nextTargetSearch = Time.time + .15f;
            return;
        }
        investigation.Remember(attacker); _target = null; nextTargetSearch = 0;
        GetComponent<EnemyVisuals>()?.BeginTravel();
        _offsetAnchor.transform.position = investigation.Position;
        OnMove?.Invoke();
    }

    private void ResetCooldown() => _currentCooldown = Mathf.Max(.05f, (BaseAttackCooldown + Random.Range(-cooldownVariation, cooldownVariation)) / MilitaryExperience.Multiplier(this));
    
    // EnemyMovement берет эту цель. Если врага нет — берет персональную точку у дома
    public Transform GetTarget() 
    {
        if (_target != null) return _target;
        if (investigation.Active) { _offsetAnchor.transform.position = investigation.Position; return _offsetAnchor.transform; }
        if (_hasAssignedHomePoint || _homeTransform != null) return _offsetAnchor.transform;
        return null;
    }

    public void FinishAttack() { _isAttacking = false; ResetCooldown(); spearman?.AttackFinished(); }

    private void OnDestroy() 
    { 
        if (_offsetAnchor != null) Destroy(_offsetAnchor); 
    }
    public bool GetIsAttacking() => _isAttacking;

    public void CancelArrivalOrder() => pendingHomeOrder = false;

    public void SetHomePoint(Vector3 worldPosition)
    {
        investigation.Clear(); pendingHomeOrder = true;
        _target = null; _isAttacking = false; nextTargetSearch = 0;
        _hasAssignedHomePoint = true;
        _assignedHomePoint = worldPosition;
        if (_offsetAnchor != null) _offsetAnchor.transform.position = worldPosition;
    }
}
