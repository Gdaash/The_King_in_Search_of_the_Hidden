using GameFoundation.Combat;
using UnityEngine;
using GameFoundation.MetaProgression;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyMovement : MonoBehaviour
{
    [Header("Глобальные настройки")]
    [SerializeField] private GlobalStats stats; // Ссылка на ScriptableObject

    [Header("Настройки движения")]
    [SerializeField] private float speedVariation = 0.7f;

    [Header("Настройки разворота")]
    [SerializeField] private float flipThreshold = 0.1f; 

    private Health health;
    public bool IsStunned => health != null && health.IsStunned;
    private Combatant combat;
    private Rigidbody2D _rb;
    private IEnemyAI _ai; 
    private bool _canMove = false;
    private float _initialScaleX;
    private float _finalSpeed;
    private float _individualVariation; // Персональное отклонение скорости
    private readonly Dictionary<object, float> areaSlows = new();
    private float frostExitSlow, frostExitUntil;
    public bool IsFrosted => areaSlows.Count > 0 || (frostExitSlow > 0 && Time.time < frostExitUntil);
    public void ApplyFrostExitSlow(float fraction, float seconds)
    {
        frostExitSlow = Mathf.Clamp(fraction, 0, .8f);
        frostExitUntil = Time.time + Mathf.Max(0, seconds);
    }

    public float AreaSlowMultiplier
    {
        get { float strongest = Time.time < frostExitUntil ? frostExitSlow : 0; foreach (var slow in areaSlows.Values) strongest = Mathf.Max(strongest, slow); return 1 - strongest; }
    }
    public void SetAreaSlow(object source, float fraction)
    {
        if (source == null) return;
        if (fraction <= 0) areaSlows.Remove(source);
        else areaSlows[source] = Mathf.Clamp(fraction, 0, .8f);
    }
    public GlobalStats Stats => stats;
    public float SpeedVariation => speedVariation;
    // FixedUpdate currently uses this speed; the UI must describe actual movement.
    public float CombatSpeed => (_finalSpeed > 0f ? _finalSpeed : (combat!=null?combat.SpeedBeforeLevel:(stats != null ? stats.TotalSpeed : 3f)) + _individualVariation) * EnemyLevel.EliteFactor(this);

    public float CurrentSpeed
    {
        get
        {
            if (_finalSpeed <= 0f) UpdateSpeed();
            return Mathf.Max(0.1f, _finalSpeed * MilitaryExperience.Multiplier(this)) * AreaSlowMultiplier;
        }
    }

    void Awake()
    {
        combat=GetComponent<Combatant>();
        health=GetComponent<Health>();
        _rb = GetComponent<Rigidbody2D>();
        _ai = GetComponent<IEnemyAI>(); 
        _initialScaleX = Mathf.Abs(transform.localScale.x);
        if (combat != null && (CompareTag("Player") || CompareTag("Enemy1")) && GetComponent<UnitPassThrough>() == null)
            gameObject.AddComponent<UnitPassThrough>();

        _rb.gravityScale = 0;
        _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        _rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Генерируем вариативность один раз при рождении
        _individualVariation = Random.Range(-speedVariation, speedVariation);
    }

    void Start() 
    {
        UpdateSpeed();
    }

    private void OnEnable() 
    {
        GameFoundation.Audio.GameAudioController.Register(this);
        // Подписываемся на обновление, чтобы скорость менялась мгновенно при покупке улучшения
        if (stats != null) stats.OnStatsUpdated += UpdateSpeed;
        GameFoundation.Base.EquipmentUpgrades.Changed += UpdateSpeed;
    }

    private void OnDisable() 
    {
        areaSlows.Clear(); frostExitUntil = 0;
        if (stats != null) stats.OnStatsUpdated -= UpdateSpeed;
        GameFoundation.Base.EquipmentUpgrades.Changed -= UpdateSpeed;
    }

    public void ResetForSpawn()
    {
        areaSlows.Clear(); frostExitUntil = 0; _canMove = false;
        _individualVariation = Random.Range(-speedVariation, speedVariation);
        UpdateSpeed();
    }

    internal void UpdateSpeed()
    {
        if(combat!=null) _finalSpeed=combat.SpeedBeforeLevel+_individualVariation;
        else if (stats != null)
        {
            // Итоговая скорость = Глобальная (База + Бонус) + личная вариативность
            _finalSpeed = stats.TotalSpeed + _individualVariation;
        }
        else
        {
            _finalSpeed = 3f + _individualVariation; // Дефолт, если забыли подкинуть SO
        }
    }

    public void SetMove(bool state) 
    {
        _canMove = state;
        if (!state) 
        {
            _rb.linearVelocity = Vector2.zero;
        }
    }

    void FixedUpdate()
    {
        if (!_rb.simulated) return;
        if (IsStunned || !_canMove || _ai == null || _ai.GetTarget() == null)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 targetPos = _ai.GetTarget().position;
        Vector2 currentPos = _rb.position;

        Vector2 direction = (targetPos - currentPos);
        float distance = direction.magnitude;

        if (distance < 0.05f)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 moveDirection = direction.normalized;
        if (TryGetComponent<SpearmanTactics>(out var spear) && spear.RetreatFrom(_ai.GetTarget())) moveDirection = -moveDirection;
        if (CompareTag("Player"))
            moveDirection = PlayerHexNavigation.ResolveDirection(currentPos, moveDirection);
        float travelSpeed = CombatSpeed * AreaSlowMultiplier;
        if (_ai is HumanUnit || _ai is Porter ||
            (_ai is EnemyAI_Ranged ranged && (ranged.IsTacticalRetreat || ranged.HasAssignedHomePoint)) ||
            (_ai is EnemyAI melee && melee.HasAssignedHomePoint))
            travelSpeed = Mathf.Min(travelSpeed, distance / Time.fixedDeltaTime);
        _rb.linearVelocity = moveDirection * travelSpeed;
        HandleFlip();
    }

    private void HandleFlip()
    {
        float threshold = GetComponent<Porter>() != null ? .001f : flipThreshold;
        if (Mathf.Abs(_rb.linearVelocity.x) > threshold)
        {
            float newScaleX = _rb.linearVelocity.x > 0 ? _initialScaleX : -_initialScaleX;
            transform.localScale = new Vector3(newScaleX, transform.localScale.y, transform.localScale.z);
        }
    }
}
