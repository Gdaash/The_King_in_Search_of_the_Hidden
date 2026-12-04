using System;
using System.Collections.Generic;
using GameFoundation.MetaProgression;
using Stat = GameFoundation.MetaProgression.CombatUpgradeCatalog.Stat;
using UnityEngine;

namespace GameFoundation.Combat
{
    public static class CombatChainLightning
    {
        /// <summary>Each hop rolls independently. Secondary hits cannot start another chain.</summary>
        public static int Resolve(Health initial, float damage, Transform attacker, Func<float> roll = null,
            float chance = -1, PortalTowerBalance.Weapon? sourceWeapon = null)
        {
            if (chance < 0) chance = CombatHitEffects.LightningJumpChance;
            if (initial == null || damage <= 0 || sourceWeapon == PortalTowerBalance.Weapon.ElectricOrb) return 0;
            // Any nearest living target on the struck side is eligible, including ground and flying units.
            string tag = initial.CompareTag("Enemy1") ? "Enemy1" : initial.tag;
            var candidates = new List<Health>();
            CombatTargetRegistry.CollectHealth(tag, candidates);
            var visited = new HashSet<Health> { initial };
            Health previous = initial;
            int jumps = 0;
            var portal = PortalTowerProgression.FromAttack(attacker);
            var electric = (sourceWeapon ?? portal?.ActiveWeapon) == PortalTowerBalance.Weapon.ElectricOrb
                ? PortalTowerBalance.Weapon.ElectricOrb : PortalTowerBalance.Weapon.Lightning;
            float guaranteedFirstJump = Mathf.Clamp01(portal?.RunAdjustment(electric, Stat.Chain) ?? 0);
            chance = Mathf.Clamp01((portal?.RingStat(electric, "chainChance", chance * 100) ?? chance * 100) / 100 + (portal?.RunAdjustment(electric, Stat.ChainChance) ?? 0) / 100f);
            float firstChance = Mathf.Lerp(chance, 1f, guaranteedFirstJump);
            float retention = Mathf.Clamp01((portal?.RingStat(electric, "chainDamage", CombatHitEffects.LightningDamageFraction * 100) ?? CombatHitEffects.LightningDamageFraction * 100) / 100 +
                (portal?.RunAdjustment(electric, Stat.ChainRetention) ?? 0) / 100f);
            int limit = portal != null ? portal.ConsumeChainCount(electric) : CombatHitEffects.MaximumLightningJumps;
            float firstJumpBonus = (portal?.RunAdjustment(electric, Stat.FirstJumpDamage) ?? 0) / 100f;
            float firstJumpExtra = firstJumpBonus == 0 ? 0 :
                damage / portal.RunMultiplier(electric, Stat.Damage) * CombatHitEffects.LightningDamageFraction * firstJumpBonus;
            for (int i = 0; i < limit; i++)
            {
                if (!(i == 0 && guaranteedFirstJump >= 1f) && !CombatHitEffects.Procs(roll != null ? roll() : UnityEngine.Random.value, i == 0 ? firstChance : chance)) break;
                Health nearest = null;
                float distance = float.PositiveInfinity;
                foreach (var target in candidates)
                {
                    if (target == null || target.IsDead || !target.isActiveAndEnabled || visited.Contains(target) ||
                        target.gameObject.scene != initial.gameObject.scene) continue;
                    float d = (target.transform.position - previous.transform.position).sqrMagnitude;
                    if (d < distance) { distance = d; nearest = target; }
                }
                if (nearest == null) break;
                damage = CombatHitEffects.NextLightningDamage(damage, retention);
                CombatStatusVfx.LightningArc(previous, nearest, initial.gameObject.scene, i * .065f);
                nearest.TakeChainLightningDamage(i == 0 ? damage + firstJumpExtra : damage, attacker);
                CombatStatusVfx.Attach(nearest).ElectricBurst();
                visited.Add(nearest);
                previous = nearest;
                jumps++;
            }
            return jumps;
        }
    }
}
