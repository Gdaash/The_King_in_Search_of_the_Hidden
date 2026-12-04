using UnityEngine;
using GameFoundation.Combat;

/// <summary>A vulnerable reach fighter that takes a short backward step after a successful jab.</summary>
[RequireComponent(typeof(EnemyAI),typeof(EnemyMovement))]
public sealed class SpearmanTactics : MonoBehaviour
{
    [SerializeField,Min(.05f)] private float retreatDuration=.55f;
    [SerializeField,Range(.1f,1f)] private float safeRangeFraction=.95f;
    [Header("Отталкивание при попадании")]
    [SerializeField, Min(0f), InspectorName("Дистанция – лёгкая цель")] private float lightPushDistance = 1.8f;
    [SerializeField, Min(0f), InspectorName("Дистанция – средняя цель")] private float mediumPushDistance = 1.35f;
    [SerializeField, Min(0f), InspectorName("Дистанция – тяжёлая цель")] private float heavyPushDistance = .9f;
    [SerializeField, Min(.01f), InspectorName("Длительность толчка, с")] private float pushDuration = .18f;
    [SerializeField, Min(0f), InspectorName("Пауза после толчка, с")] private float recoveryDuration = .2f;
    private EnemyAI ai;
    private Health health;
    private Transform hitTarget;
    private float retreatUntil;
    private void Awake(){ai=GetComponent<EnemyAI>();health=GetComponent<Health>();}
    public void OnHit(Health target)
    {
        if(target==null)return;
        if (target.TryGetComponent<Rigidbody2D>(out var body) && body.bodyType == RigidbodyType2D.Dynamic)
        {
            var weight = target.TryGetComponent<Combatant>(out var combat) ? combat.knockbackWeight : UnitKnockback.Weight.Medium;
            float distance = weight switch
            {
                UnitKnockback.Weight.Light => lightPushDistance,
                UnitKnockback.Weight.Heavy => heavyPushDistance,
                _ => mediumPushDistance
            };
            Vector2 away = body.position - GetComponent<Rigidbody2D>().position;
            if (away.sqrMagnitude <= .000001f) away = transform.localScale.x < 0 ? Vector2.left : Vector2.right;
            UnitKnockback.Push(body, away.normalized, distance * (GetComponent<Combatant>()?.PushMultiplier ?? 1), pushDuration, recoveryDuration);
        }
        hitTarget=target.IsDead?null:target.transform;
    }
    public void AttackFinished()
    {
        if(hitTarget!=null)retreatUntil=Time.time+retreatDuration;
        hitTarget=null;
    }
    public bool RetreatFrom(Transform target)
    {
        return isActiveAndEnabled && target!=null && Time.time<retreatUntil &&
            (health==null||!health.IsDead) &&
            Vector2.Distance(transform.position,target.position)<ai.BaseAttackRange*GameFoundation.MetaProgression.MilitaryExperience.Multiplier(this)*safeRangeFraction;
    }
    private void OnDisable(){hitTarget=null;retreatUntil=0;}
}
