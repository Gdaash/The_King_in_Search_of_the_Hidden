using System.Collections.Generic;
using GameFoundation.Combat;
using UnityEngine;
using Weapon = GameFoundation.MetaProgression.PortalTowerBalance.Weapon;
using Definition = GameFoundation.MetaProgression.PortalTowerBalance.WeaponDefinition;

namespace GameFoundation.MetaProgression
{
    public static class CombatUpgradeCatalog
    {
        public enum Stat
        {
            Damage, Interval, Area, Range, Duration, Speed, Energy, Projectiles,
            Control, Chain, FirstHit, Support, Armor, Drain, Tick,
            ChainChance, ChainRetention, ChainLimit, ProjectileMultiplier,
            FrozenDamage, BurningDamage, ShatterChance, EchoChance, FirstJumpDamage
        }

        public readonly struct Upgrade
        {
            public readonly Stat bonus, drawback;
            public readonly float benefit;
            private readonly Vector3 penalties;

            public Upgrade(Stat bonus, float benefit, Stat drawback, float green, float blue, float purple)
                : this(bonus, benefit, drawback, new Vector3(green, blue, purple)) { }

            public float Penalty(PortalTowerProgression.UpgradeCrystal quality) => penalties[(int)quality];
            public Upgrade(Stat bonus, float benefit, Stat drawback, Vector3 penalties)
            { this.bonus = bonus; this.benefit = benefit; this.drawback = drawback; this.penalties = penalties; }
            public bool Applies(Definition weapon) => Supports(weapon, bonus) && Supports(weapon, drawback);
            public Stat OfferType => bonus is Stat.ChainChance or Stat.ChainRetention or Stat.ChainLimit or Stat.FirstJumpDamage ? Stat.Chain : bonus;
            public bool HasStatusSource(Definition w) => bonus switch
            {
                Stat.FrozenDamage or Stat.ShatterChance => w.weapon == Weapon.FrostSeal,
                Stat.BurningDamage => w.damageType == DamageType.Fire && !w.IsSupport,
                _ => true
            };
        }

        public static IReadOnlyList<Upgrade> All
        {
            get
            {
                var configured = GameFoundation.Base.EntityBalance.Find("magic_library")?.crystalUpgrades;
                if (configured == null || configured.Count == 0) return defaults;
                var result = new Upgrade[configured.Count];
                for (int i = 0; i < result.Length; i++) { var row = configured[i]; result[i] = new Upgrade(row.bonus, row.benefit, row.drawback, row.penalties); }
                return result;
            }
        }
        private static readonly IReadOnlyList<Upgrade> defaults = new Upgrade[]
        {
            new(Stat.Projectiles, 0.6f, Stat.Energy, 26, 17.5f, 12),
            new(Stat.Damage, 48, Stat.Interval, 28, 21, 14),
            new(Stat.Interval, -18, Stat.Energy, 21, 14, 9),
            new(Stat.Area, 21, Stat.Damage, -12, -9, -5),
            new(Stat.Area, 30, Stat.Interval, 21, 16, 10.5f),
            new(Stat.Range, 36, Stat.Damage, -12, -9, -5),
            new(Stat.Duration, 42, Stat.Interval, 21, 16, 10.5f),
            new(Stat.Control, 45, Stat.Damage, -12, -9, -5),
            new(Stat.Chain, 0.5f, Stat.FirstHit, -17.5f, -12, -9),
            new(Stat.Support, 48, Stat.Interval, 28, 19, 12),
            new(Stat.Armor, 1.2f, Stat.Drain, 35, 24.5f, 17.5f),
            new(Stat.Projectiles, 0.6f, Stat.Range, -14, -10.5f, -7),
            new(Stat.Projectiles, 1.2f, Stat.Damage, -21, -17.5f, -14),
            new(Stat.Projectiles, 1.2f, Stat.Interval, 35, 26, 17.5f),
            new(Stat.Damage, 36, Stat.Range, -16, -12, -9),
            new(Stat.Damage, 42, Stat.Energy, 35, 26, 17.5f),
            new(Stat.Damage, 42, Stat.Area, -16, -12, -9),
            new(Stat.Damage, 36, Stat.Speed, -16, -12, -9),
            new(Stat.Interval, -15, Stat.Damage, -9, -6.5f, -3.5f),
            new(Stat.Interval, -21, Stat.Range, -16, -12, -9),
            new(Stat.Area, 30, Stat.Range, -14, -10.5f, -7),
            new(Stat.Area, 36, Stat.Energy, 28, 19, 12),
            new(Stat.Range, 42, Stat.Interval, 21, 16, 10.5f),
            new(Stat.Speed, 48, Stat.Range, -14, -10.5f, -7),
            new(Stat.Speed, 60, Stat.Energy, 14, 9, 5),
            new(Stat.Duration, 48, Stat.Area, -14, -10.5f, -7),
            new(Stat.Tick, -18, Stat.Area, -14, -10.5f, -7),
            new(Stat.Control, 45, Stat.Energy, 21, 14, 9),
            new(Stat.Support, 42, Stat.Range, -14, -10.5f, -7),
            new(Stat.Armor, 1.2f, Stat.Area, -14, -10.5f, -7),
            new(Stat.ChainChance, 21, Stat.Energy, 16, 10.5f, 7),
            new(Stat.ChainRetention, 18, Stat.FirstHit, -9, -6.5f, -3.5f),
            new(Stat.ChainLimit, 1.2f, Stat.Interval, 9, 5, 3.5f),
            new(Stat.ChainChance, 12, Stat.ChainRetention, -5, -3.5f, -2),
            new(Stat.ChainLimit, 0.6f, Stat.ChainChance, -3, -2, -1),
            new(Stat.FrozenDamage, 30, Stat.Range, -12, -9, -5),
            new(Stat.BurningDamage, 30, Stat.Range, -12, -9, -5),
            new(Stat.ShatterChance, 2, Stat.Range, -7, -5, -3),
            new(Stat.EchoChance, 12, Stat.Range, -7, -5, -3),
            new(Stat.FirstJumpDamage, 36, Stat.Range, -7, -5, -3)
        };

        internal static bool IsFlat(Stat stat) => stat is Stat.Projectiles or Stat.Chain or Stat.Armor or Stat.ChainLimit;
        internal static bool IsPercentagePoint(Stat stat) => stat is Stat.ChainChance or Stat.ChainRetention or Stat.EchoChance;

        private static bool Supports(Definition w, Stat stat) => stat switch
        {
            Stat.Damage or Stat.FrozenDamage or Stat.BurningDamage or Stat.ShatterChance => !w.IsSupport,
            Stat.EchoChance => !w.IsSupport && w.damageType == DamageType.Magic,
            Stat.Interval => !w.continuous,
            Stat.Area => w.weapon != Weapon.FrostSeal && (w.deliveryMethod == PortalTowerBalance.DeliveryMethod.Area ||
                w.combat != null && w.combat.targetMode == CombatWeapon.TargetMode.Area),
            Stat.Range => w.range > 0,
            Stat.Duration => w.HasDuration,
            Stat.ProjectileMultiplier => !w.continuous && !w.IsSupport && w.weapon != Weapon.ElectricOrb,
            Stat.Projectiles => w.deliveryMethod == PortalTowerBalance.DeliveryMethod.Projectile && !w.IsSupport && w.weapon != Weapon.ElectricOrb,
            Stat.Speed => w.deliveryMethod == PortalTowerBalance.DeliveryMethod.Projectile && !w.IsSupport,
            Stat.Energy => w.energyPerSecond <= 0,
            Stat.Control => !w.IsSupport && w.damageType is DamageType.Ice or DamageType.Physical,
            Stat.Chain or Stat.FirstHit or Stat.ChainChance or Stat.ChainRetention or Stat.ChainLimit or Stat.FirstJumpDamage
                => !w.IsSupport && w.weapon != Weapon.ElectricOrb && w.damageType == DamageType.Electric,
            Stat.Support => w.weapon is Weapon.HealingRay or Weapon.MagicShield,
            Stat.Armor or Stat.Drain => w.weapon == Weapon.DefenseField,
            Stat.Tick => w.HasTicks && !w.IsSupport,
            _ => false
        };
    }
}
