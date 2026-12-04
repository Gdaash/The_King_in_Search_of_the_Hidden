using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public sealed partial class PortalWeaponController
    {
        private readonly Dictionary<PortalTowerBalance.Weapon, float> projectileTimes = new();
        private readonly List<EnemyProjectile> portalProjectiles = new();

        private void UpdatePortalProjectiles()
        {
            portalProjectiles.RemoveAll(p => p == null);
            FireProjectiles(PortalTowerBalance.Weapon.FireShot);
            FireProjectiles(PortalTowerBalance.Weapon.ElectricOrb);
        }

        private void FireProjectiles(PortalTowerBalance.Weapon weapon)
        {
            if (!progression.HasWeapon(weapon)) return;
            if (projectileTimes.TryGetValue(weapon, out float next) && Time.time < next) return;
            var definition = Def(weapon);
            if (definition.projectilePrefab == null) return;
            Health target = null;
            float nearest = Range(weapon) * Range(weapon);
            foreach (var enemy in enemies)
            {
                if (!Enemy(enemy)) continue;
                float distance = ((Vector2)enemy.transform.position - (Vector2)tower.transform.position).sqrMagnitude;
                if (distance < nearest) { nearest = distance; target = enemy; }
            }
            if (target == null) return;
            projectileTimes[weapon] = Time.time + Cooldown(weapon);
            Vector3 origin = Source != null ? Source.position : tower.transform.position;
            Vector3 direction = (target.transform.position - origin).normalized;
            int count = 1;
            float speed = definition.projectileSpeedMultiplier * progression.Multiplier(weapon, PortalTowerBalance.Effect.ExpansionSpeed);
            float spread = progression.RingStat(weapon, "spread", definition.spreadAngle * progression.Profile(weapon).Spread);
            for (int i = 0; i < count; i++)
            {
                if (!progression.TrySpendShot(weapon)) break;
                if (i == 0)
                {
                    count = progression.ConsumeAttackCount(weapon);
                    progression.ReportReload(weapon, projectileTimes[weapon]);
                }
                // Extra pellets stay inside the same narrow fan; zero-spread orbs fly in parallel.
                float angle = count <= 1 ? 0 : spread * (i / (float)(count - 1) - .5f);
                Vector3 shotDirection = Quaternion.Euler(0, 0, angle) * direction;
                Vector3 offset = definition.spreadAngle > 0 ? Vector3.zero : new Vector3(-direction.y, direction.x) * ((i - (count - 1) * .5f) * .14f);
                var root = Instantiate(definition.projectilePrefab, origin, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, tower.gameObject.scene);
                root.transform.localScale *= definition.projectileScale * progression.Multiplier(weapon, PortalTowerBalance.Effect.Area);
                if (root.TryGetComponent<EnemyProjectile>(out var projectile))
                {
                    projectile.OpenVolleyLane(offset);
                    float baseSpeed = Mathf.Max(.01f, projectile.BaseSpeed);
                    speed = progression.ScaledRingStat(weapon, "projectileSpeed", baseSpeed * definition.projectileSpeedMultiplier,
                        PortalTowerBalance.Effect.ExpansionSpeed, CombatUpgradeCatalog.Stat.Speed) / baseSpeed;
                    if (weapon == PortalTowerBalance.Weapon.ElectricOrb)
                        projectile.SetBlastRadius(progression.StormOrbBlastSize / 4f);
                    else if (root.GetComponentInChildren<CircleCollider2D>() is CircleCollider2D circle &&
                        definition.combat?.targetMode == GameFoundation.Combat.CombatWeapon.TargetMode.Area)
                    {
                        float scale = Mathf.Max(Mathf.Abs(circle.transform.lossyScale.x), Mathf.Abs(circle.transform.lossyScale.y)) * 1.2f;
                        if (scale > 0)
                            circle.radius = progression.RingStat(weapon, "impactRadius", circle.radius * scale /
                                progression.RunMultiplier(weapon, CombatUpgradeCatalog.Stat.Area)) *
                                progression.RunMultiplier(weapon, CombatUpgradeCatalog.Stat.Area) / scale;
                    }
                    float lifetime = (Range(weapon) + Vector2.Distance(origin, tower.transform.position) + 1) / Mathf.Max(.01f, projectile.BaseSpeed * speed);
                    projectile.SetupHit(shotDirection, "Enemy1", Damage(weapon), definition.damageType, tower.transform, speed, lifetime,
                        definition.combat != null ? definition.combat.targetMode : GameFoundation.Combat.CombatWeapon.TargetMode.SingleTarget, weapon);
                    portalProjectiles.Add(projectile);
                }
                else Destroy(root);
            }
        }

        private void ClearPortalProjectiles()
        {
            foreach (var projectile in portalProjectiles) if (projectile != null) Destroy(projectile.gameObject);
            portalProjectiles.Clear();
            projectileTimes.Clear();
        }
    }
}
