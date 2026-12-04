using GameFoundation.Combat;
using UnityEngine;
using System.Collections;
using GameFoundation.MetaProgression;

public class EnemyVisuals_Ranged : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform spriteParent; 
    [SerializeField] private EnemyAI_Ranged ai;
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform shootPoint;

    [Header("Прыжки (Движение)")]
    [SerializeField] private float bounceHeight = 0.3f;
    [SerializeField] private float bounceSpeed = 12f;

    [Header("Анимация отдачи")]
    [SerializeField] private float kickbackDist = 0.3f;
    [SerializeField] private float shootSpeed = 10f;
    [SerializeField, Min(0f)] private float windupDuration = 0.22f;
    [SerializeField] private Vector2 windupScale = new(0.9f, 1.08f);

    [Header("Порог разворота")]
    [SerializeField] private float flipThreshold = 0.1f; 

    private Vector3 _startPos;
    private bool _isMoving;
    private Rigidbody2D _rb;
    private bool _isShooting;
    private Vector3 _shootBaseScale;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        movement = GetComponent<EnemyMovement>();
        if (spriteParent != null) _startPos = spriteParent.localPosition;
    }

    void Start() 
    {
        if (spriteParent != null) _startPos = spriteParent.localPosition;
    }

    public void ResetForSpawn() { _isMoving = false; _isShooting = false; }

    void Update()
    {
        HandleFlip();
        HandleBounce();
    }

    private void HandleBounce()
    {
        if (_isShooting) return;
        // Если реальная скорость почти нулевая, выключаем анимацию прыжков
        if (_rb != null)
            _isMoving = _rb.linearVelocity.sqrMagnitude >= .01f && (movement == null || !movement.IsStunned);

        if (_isMoving && spriteParent != null) 
        {
            float wave = Mathf.Abs(Mathf.Sin(Time.time * bounceSpeed));
            spriteParent.localPosition = _startPos + Vector3.up * (wave * bounceHeight);
        } 
        else if (spriteParent != null)
        {
            // Плавное возвращение в исходную точку при остановке
            spriteParent.localPosition = Vector3.Lerp(spriteParent.localPosition, _startPos, Time.deltaTime * 10f);
        }
    }

    private void HandleFlip()
    {
        if (ai == null || !ai.enabled) return;
        Transform target = ai.GetTarget();
        if (target == null) return;

        float diffX = target.position.x - transform.position.x;
        if (Mathf.Abs(diffX) > flipThreshold)
        {
            float targetScaleX = diffX > 0 ? Mathf.Abs(transform.localScale.x) : -Mathf.Abs(transform.localScale.x);
            if (!Mathf.Approximately(transform.localScale.x, targetScaleX))
                transform.localScale = new Vector3(targetScaleX, transform.localScale.y, transform.localScale.z);
        }
    }

    // Этот метод вызывается из событий OnMove/OnStop в EnemyAI_Ranged
    public void BeginTravel()
    {
        StopAllCoroutines();
        if (_isShooting && spriteParent != null) spriteParent.localScale = _shootBaseScale;
        _isShooting = false;
        ai?.FinishAttack();
        if (spriteParent != null) spriteParent.localPosition = _startPos;
        _isMoving = true;
    }
    public void SetMoving(bool state) => _isMoving = state;

    public void StartShoot() 
    {
        if (_isShooting || !isActiveAndEnabled || ai == null) return;
        _isShooting = true;
        _shootBaseScale = spriteParent != null ? spriteParent.localScale : Vector3.one;
        _isMoving = false; // Прекращаем прыжки во время стрельбы
        StartCoroutine(ShootRoutine());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        bool wasShooting = _isShooting;
        if (_isShooting && spriteParent != null)
        {
            spriteParent.localPosition = _startPos;
            spriteParent.localScale = _shootBaseScale;
        }
        _isShooting = false;
        if (wasShooting && ai != null) ai.FinishAttack();
    }

    private void SetRecoilOffset(Vector3 worldOffset)
    {
        // localPosition belongs to the sprite's parent. InverseTransformVector
        // includes mirrored/non-uniform scale; InverseTransformDirection does not.
        var parent = spriteParent.parent;
        spriteParent.localPosition = _startPos +
            (parent != null ? parent.InverseTransformVector(worldOffset) : worldOffset);
    }

    private EnemyMovement movement;
    private float AttackRate => movement != null ? (movement.IsStunned ? 0f : movement.AreaSlowMultiplier) : 1f;

    private IEnumerator ShootRoutine() 
    {
        if (ai == null) yield break;
        if (movement == null) movement = GetComponent<EnemyMovement>();
        Transform target = ai.GetTarget();
        if (target == null) { _isShooting = false; ai.FinishAttack(); yield break; }

        Vector3 baseScale = spriteParent != null ? spriteParent.localScale : Vector3.one;
        if (spriteParent != null)
        {
            float elapsed = 0f;
            Vector3 preparedScale = new(baseScale.x * windupScale.x, baseScale.y * windupScale.y, baseScale.z);
            while (elapsed < windupDuration)
            {
                elapsed += Time.deltaTime * AttackRate;
                float t = windupDuration > 0f ? Mathf.Clamp01(elapsed / windupDuration) : 1f;
                float eased = t * t * (3f - 2f * t);
                spriteParent.localScale = Vector3.LerpUnclamped(baseScale, preparedScale, eased);
                yield return null;
            }
        }

        while (movement != null && movement.IsStunned) yield return null;
        target = ai.GetTarget();
        if (target == null)
        {
            if (spriteParent != null) spriteParent.localScale = baseScale;
            _isShooting = false;
            ai.FinishAttack();
            yield break;
        }

        Vector3 worldDir = (target.position - shootPoint.position).normalized;
        
        // --- СПАВН ПУЛИ С ГЛОБАЛЬНЫМ УРОНОМ ---
        if (projectilePrefab)
        {
            GameObject proj = Instantiate(projectilePrefab, shootPoint.position, Quaternion.identity);
            if (proj.TryGetComponent<EnemyProjectile>(out var p)) 
            {
                // Получаем GlobalStats через AI и передаем список урона в Setup пули
                var stats = ai.GetStats();
                if (stats != null)
                {
                    var combat=GetComponent<Combatant>();
                    if(combat!=null && combat.weapon!=null)p.SetupHit(worldDir,ai.GetTargetTag(),combat.Damage,combat.weapon.damageType,transform, mode:combat.weapon.targetMode, firingWeapon:combat.weapon);
                    else p.Setup(worldDir, ai.GetTargetTag(), stats.damageSettings, transform, MilitaryExperience.DamageMultiplier(this));
                }
                else
                {
                    // Если статы не назначены, передаем пустой список во избежание ошибок
                    p.Setup(worldDir, ai.GetTargetTag(), new System.Collections.Generic.List<GlobalStats.DamageInfo>(), transform, MilitaryExperience.Multiplier(this));
                }
            }
        }

        // --- АНИМАЦИЯ ОТДАЧИ ---
        if (spriteParent)
        {
            Vector3 kickbackOffset = -worldDir * kickbackDist;
            float p = 0;
            while (p < 1f) {
                p += Time.deltaTime * shootSpeed * AttackRate;
                SetRecoilOffset(Vector3.Lerp(Vector3.zero, kickbackOffset, p));
                yield return null;
            }
            p = 0;
            while (p < 1f) {
                p += Time.deltaTime * shootSpeed * 0.5f * AttackRate;
                SetRecoilOffset(Vector3.Lerp(kickbackOffset, Vector3.zero, p));
                yield return null;
            }
            spriteParent.localPosition = _startPos;
            spriteParent.localScale = baseScale;
        }

        _isShooting = false;
        ai.FinishAttack(); 
    }
}
