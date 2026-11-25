using UnityEngine;

// Both AI types remember only the place of the hit, never track an unseen moving attacker.
internal sealed class CombatInvestigation
{
    internal const float MeleeSight = 3f;
    internal const float RangedSightMargin = .3f;
    internal bool Active { get; private set; }
    internal Vector3 Position { get; private set; }
    internal void Remember(Transform attacker)
    {
        if (attacker == null) return;
        var projectile = attacker.GetComponent<EnemyProjectile>();
        Position = projectile != null ? projectile.LaunchOrigin : attacker.position;
        Active = true;
    }
    internal bool NeedsTravel(Vector3 current)
    {
        if (Active && Vector2.Distance(current, Position) <= .15f) Clear();
        return Active;
    }
    internal void Clear() => Active = false;
    internal static Transform LivingAttacker(Transform attacker)
    {
        var health = attacker != null ? attacker.GetComponentInParent<Health>() : null;
        return health != null && !health.IsDead && health.gameObject.activeInHierarchy ? health.transform : null;
    }
}
