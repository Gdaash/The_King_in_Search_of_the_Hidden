using System.Collections.Generic;
using GameFoundation.Combat;
using UnityEngine;
using GameFoundation.MetaProgression;
using RunStat = GameFoundation.MetaProgression.CombatUpgradeCatalog.Stat;
using Weapon = GameFoundation.MetaProgression.PortalTowerBalance.Weapon;

public partial class Health
{
    private struct EchoHit { public float at, damage; public Transform attacker; public Color color; public Weapon weapon; }
    private readonly List<EchoHit> echoes = new();
    private EnemyMovement effectMovement;
    private float stunnedUntil, stunImmuneUntil;
    private float burnUntil, nextBurnTick, burnTickDamage;
    private Transform burnAttacker;
    private Weapon burnWeapon;
    private bool shatterChecked;
    private static readonly List<Health> burnNeighbors = new();
    private int remainingBurnHops;
    private float spreadHit, spreadRadius;
    private Transform spreadAttacker;
    private CombatStatusVfx hitVfx;
    private CombatStatusVfx HitVfx => hitVfx != null ? hitVfx : hitVfx = CombatStatusVfx.Attach(this, targetSprite);
    public bool IsStunned => !_dead && Time.time < stunnedUntil;
    public bool IsBurning => !_dead && burnTickDamage > 0 && Time.time <= burnUntil;

    private float DamageWithStatusCards(float damage, PortalTowerProgression portal, Weapon weapon, bool directHit)
    {
        bool frozen = effectMovement != null && effectMovement.IsFrosted;
        if (frozen && directHit && !shatterChecked)
        {
            float chance = portal.RunAdjustment(weapon, RunStat.ShatterChance) / 100f;
            if (chance > 0)
            {
                shatterChecked = true;
                if (CombatHitEffects.Procs(Random.value, Mathf.Clamp01(chance))) return _cur + ShieldHealth;
            }
        }
        float bonus = frozen ? portal.RunAdjustment(weapon, RunStat.FrozenDamage) : 0;
        if (IsBurning) bonus += portal.RunAdjustment(weapon, RunStat.BurningDamage);
        if (bonus == 0) return damage;
        // Conditional cards share the underlying damage with ordinary damage cards.
        return damage + damage / portal.RunMultiplier(weapon, RunStat.Damage) * (bonus / 100f);
    }

    private void ApplyHitEffect(DamageType presentation, float resolvedDamage, Transform attacker, float lightningJumpChance, GameFoundation.MetaProgression.PortalTowerBalance.Weapon? sourceWeapon, CombatWeapon attackWeapon)
    {
        if (effectMovement == null) effectMovement = GetComponent<EnemyMovement>();
        var portal = GameFoundation.MetaProgression.PortalTowerProgression.FromAttack(attacker);
        var weapon = sourceWeapon ?? portal?.ActiveWeapon ?? GameFoundation.MetaProgression.PortalTowerBalance.Weapon.None;
        float Stat(string key, float value) => portal?.RingStat(weapon, key, value) ?? value;
        float controlDuration = portal?.RunMultiplier(GameFoundation.MetaProgression.PortalTowerBalance.Weapon.FrostSeal,
            GameFoundation.MetaProgression.CombatUpgradeCatalog.Stat.Control) ?? 1;
        switch (presentation)
        {
            case DamageType.Physical:
                if (attackWeapon != null && attackWeapon.physicalImpact == CombatWeapon.PhysicalImpact.None) break;
                float chanceToStun = attackWeapon != null && attackWeapon.physicalImpact == CombatWeapon.PhysicalImpact.Stun
                    ? attackWeapon.stunChance : Stat("stunChance", CombatHitEffects.StunChance * 100) / 100;
                if (effectMovement != null && Time.time >= stunImmuneUntil && CombatHitEffects.Procs(Random.value, chanceToStun))
                {
                    stunnedUntil = Time.time + Stat("stunDuration", CombatHitEffects.StunSeconds) * controlDuration;
                    stunImmuneUntil = stunnedUntil + CombatHitEffects.StunRecoverySeconds;
                    if (TryGetComponent<Rigidbody2D>(out var body)) body.linearVelocity = Vector2.zero;
                    HitVfx.ShowStun(stunnedUntil);
                }
                break;
            case DamageType.Fire:
                if (!CombatHitEffects.Procs(Random.value, Stat("burnChance", CombatHitEffects.IgniteChance * 100) / 100)) break;
                if (CombatHitEffects.BurnDamageFraction <= 0) break;
                if (!_dead) Ignite(resolvedDamage, attacker, weapon);
                if (sourceWeapon == GameFoundation.MetaProgression.PortalTowerBalance.Weapon.Beam && portal != null)
                {
                    ArmSpread(resolvedDamage, attacker, portal.Balance.beamBurnSpreadRange, portal.Balance.beamBurnSpreadHops);
                    if (remainingBurnHops > 0) SpreadBeamBurn();
                }
                break;

            case DamageType.Electric:
                HitVfx.ElectricBurst();
                CombatChainLightning.Resolve(this, resolvedDamage, attacker, chance: lightningJumpChance, sourceWeapon: sourceWeapon);
                break;
            case DamageType.Magic:
                float chance = portal != null ? portal.EchoChancePercent(weapon) / 100f : CombatHitEffects.EchoChance;
                float fraction = Stat("echoDamage", CombatHitEffects.EchoDamageFraction * 100) / 100;

                if (CombatHitEffects.Procs(Random.value, chance))
                {
                    HitVfx.ShowEcho();
                    echoes.Add(new EchoHit { at = Time.time + CombatHitEffects.EchoDelaySeconds,
                        damage = resolvedDamage * fraction, attacker = attacker, weapon = weapon,
                        color = DamagePalette.Magic });
                }
                break;
        }
    }

    private void Ignite(float hit, Transform attacker, Weapon weapon)
    {
        float damage = hit * CombatHitEffects.BurnDamageFraction;
        bool fresh = !IsBurning;
        if (fresh || damage >= burnTickDamage) { burnTickDamage = damage; burnAttacker = attacker; burnWeapon = weapon; }
        if (fresh) { nextBurnTick = Time.time + CombatHitEffects.BurnTickSeconds; remainingBurnHops = 0; }
        burnUntil = Time.time + CombatHitEffects.BurnSeconds;
        HitVfx.ShowBurn(burnUntil);
    }

    private void ArmSpread(float hit, Transform attacker, float radius, int hops)
    {
        spreadHit = hit;
        spreadRadius = radius;
        spreadAttacker = attacker;
        remainingBurnHops = hops;
    }

    private void SpreadBeamBurn()
    {
        CombatTargetRegistry.CollectHealth("Enemy1", burnNeighbors);
        Health nearest = null;
        float limit = spreadRadius * spreadRadius;
        foreach (var enemy in burnNeighbors)
        {
            if (enemy == this || enemy.IsBurning || enemy.Armor >= spreadHit) continue;
            float distance = ((Vector2)(enemy.transform.position - transform.position)).sqrMagnitude;
            if (distance > limit) continue;
            nearest = enemy;
            limit = distance;
        }
        if (!nearest) return;
        float transmitted = CombatDamage.Calculate(spreadHit, nearest.Armor);
        nearest.Ignite(transmitted, spreadAttacker, Weapon.Beam);
        nearest.ArmSpread(transmitted, spreadAttacker, spreadRadius, remainingBurnHops - 1);
        remainingBurnHops = 0;
    }

    private void Update()
    {
        if (_dead || Time.deltaTime <= 0) return;

        // A scheduled final burn tick still runs when a long frame crosses the end time.
        while (burnTickDamage > 0 && nextBurnTick <= burnUntil && Time.time >= nextBurnTick)
        {
            nextBurnTick += CombatHitEffects.BurnTickSeconds;
            if (remainingBurnHops > 0 && !TowerDarkness.Blocks(spreadAttacker)) SpreadBeamBurn();
            ApplyResolvedDamage(burnTickDamage, burnAttacker, DamagePalette.Fire, PortalTowerProgression.FromAttack(burnAttacker), burnWeapon);
            if (_dead) return;
            HitVfx.BurnTick();
        }
        if (burnTickDamage > 0 && Time.time > burnUntil) { burnTickDamage = 0; burnAttacker = null; remainingBurnHops = 0; spreadAttacker = null; }
        for (int i = echoes.Count - 1; i >= 0; i--)
        {
            if (Time.time < echoes[i].at) continue;
            var hit = echoes[i];
            echoes.RemoveAt(i);
            ApplyResolvedDamage(hit.damage, hit.attacker, hit.color, PortalTowerProgression.FromAttack(hit.attacker), hit.weapon);
            if (_dead) return;
            HitVfx.EchoBurst();
        }
    }

    private void ResetHitEffects()
    {
        stunnedUntil = stunImmuneUntil = burnUntil = nextBurnTick = burnTickDamage = 0;
        burnAttacker = null;
        remainingBurnHops = 0;
        spreadAttacker = null;
        shatterChecked = false;
        echoes.Clear();
        if (hitVfx != null) hitVfx.Clear();

    }
}
