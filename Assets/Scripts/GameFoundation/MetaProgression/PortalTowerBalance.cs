using System;
using System.Collections.Generic;
using UnityEngine;
using GameFoundation.Combat;

namespace GameFoundation.MetaProgression
{
    [CreateAssetMenu(menuName = "Game Foundation/Portal Tower Balance")]
    public sealed class PortalTowerBalance : ScriptableObject
    {
        public enum Weapon { None, Bolts, Beam, Rings, Lightning, FrostSeal, FireShot, ElectricOrb, HealingRay, MagicShield, DefenseField }
        public enum DeliveryMethod { Projectile, Area, InstantHit }
        public enum UpgradeScope { AllWeapons, DeliveryMethod, DamageType, Portal }
        public enum Effect { UnlockAttack, ExtraLight, Damage, AttackSpeed, Projectiles, Range, UnlockWeapon, Area, Duration, ExpansionSpeed, Targets, SlowStrength, TickInterval, AttackInterval }
        public enum Quality { Common, Rare, Legendary }
        public const float MinimumInterval = .1f;
        [Header("Эксперимент: переключаемое оружие")]
        [Tooltip("Выключите для возврата прежнего выбора оружия при повышении уровня. Менять до начала вылазки.")]
        public bool useSelectableArsenal;
        public PortalArsenalCatalog arsenal;
        public GameObject arsenalPopupPrefab;
        [Tooltip("Арсенал на базе, постоянные слоты и расходуемая энергия вместо боевых улучшений.")]
        public bool useEnergyLoadout;
        [Min(MinimumInterval), Tooltip("Минимальный интервал применения оружия и периодического урона луча и печати после прокачки кольца, в секундах. Боевые карты применяются после кольца.")]
        public float minimumRingAttackInterval = .5f;
        [Tooltip("Временный режим проверки баланса: все шесть направлений доступны без покупки портала.")]
        public bool openAllLocationsForBalanceTest;
        public GameObject weaponSlotsPrefab;
        [Min(1)] public int crystalCapacity = 300;
        [Min(1)] public int energyPerCrystal = 10;
        [Tooltip("Запас кристаллов для второго–шестого луча. Пороги считаются от текущего запаса энергии.")]
        public int[] lightCrystalThresholds = { 6, 24, 54, 96, 150 };
        public static Quality RollQuality(float roll) => roll < .6f ? Quality.Common : roll < .9f ? Quality.Rare : Quality.Legendary;
        [Serializable]
        public sealed class WeaponDefinition
        {
            public Weapon weapon;
            [Min(1)] public int energyPerShot = 1;
            [Min(0)] public float energyPerSecond;
            [Min(0)] public float supportAmount;
            [Min(.01f)] public float energyModeDamageScale = 1f;
            [Min(0), Tooltip("Базовый множитель урона этого оружия до усилений.")] public float baseDamageScale = .5f;
            public float BaseDamageScale(bool energyMode) => baseDamageScale * (energyMode ? energyModeDamageScale : 1f);
            public bool IsSupport => weapon == Weapon.HealingRay || weapon == Weapon.MagicShield || weapon == Weapon.DefenseField;
            [Tooltip("Предел урона, лечения, щита или брони от постоянного кольца. 0 отключает предел.")]
            [Min(0)] public float ringPowerLimit;
            [Min(0)] public float ringVolleyLimit, ringAreaLimit, ringEnergyMinimum;
            [Min(0), Tooltip("Минимальная перезарядка тяжёлого оружия в кольце. Используется вместе с общим пределом башни.")]
            public float ringReloadMinimum;
            [Range(0,100)] public float ringChainChanceLimit, ringChainRetentionLimit;
            [Min(0)] public float ringChainJumpLimit;
            public float RingLimit(string key) => key switch
            {
                "damage" or "healing" or "shield" or "armor" => ringPowerLimit,
                "projectiles" or "targets" => ringVolleyLimit,
                "radius" or "blastSize" or "ringWidth" => ringAreaLimit,
                "energyCost" or "supportEnergy" or "energyPerSecond" => ringEnergyMinimum,
                "chainChance" => ringChainChanceLimit,
                "chainDamage" => ringChainRetentionLimit,
                "chainCount" => ringChainJumpLimit,
                "interval" => ringReloadMinimum,
                _ => 0
            };
            public DeliveryMethod deliveryMethod;
            public bool disabled;
            public string title, englishTitle;
            [TextArea] public string description, englishDescription;
            public Sprite icon;
            public CombatWeapon combat;
            [Min(.01f)] public float duration=.16f;
            [Min(0)] public float damageTickInterval;
            public bool continuous;
            public bool HasTicks => damageTickInterval > 0;
            public bool HasDuration => HasTicks && !continuous && deliveryMethod == DeliveryMethod.Area;
            [Range(0, .8f)] public float slowFraction;
            [Min(.1f), Tooltip("Замедление после выхода из замёрзшего гекса, в секундах.")]
            public float frostExitSeconds = .5f;
            public GameObject projectilePrefab;
            [Min(.01f)] public float projectileSpeedMultiplier = 1;
            [Min(.1f)] public float projectileScale = 1;
            [Range(0, 90)] public float spreadAngle;
            public float damage => combat!=null?combat.damage:0;
            public float cooldown => combat!=null?combat.interval:1;
            public float range => combat!=null?combat.range:0;
            public float radius => combat!=null?combat.radius:0;
            public float expansionSpeed => combat!=null?combat.expansionSpeed:3;
            public int count => combat!=null?combat.count:1;
            public DamageType damageType => combat!=null?combat.damageType:DamageType.Magic;
        }
        [Serializable]
        public sealed class Upgrade
        {
            public string id, title, englishTitle;
            [TextArea(2, 5)] public string description, englishDescription;
            public Sprite icon;
            public Effect effect;
            [Tooltip("Weapon используется только при получении нового оружия. Остальные улучшения выбирают общую категорию ниже.")]
            public Weapon weapon;
            public UpgradeScope scope;
            public DeliveryMethod deliveryMethod;
            public DamageType damageType;
            [Min(0)] public float value = 1;
            [Tooltip("0 – можно улучшать без ограничения.")][Min(0)] public int maximumRank = 1;
            public bool requiresAttack;
            public bool hasQuality;
            [Min(0)] public float rareValue, legendaryValue;
            [NonSerialized] public Quality quality;
            public float OfferedValue => !hasQuality || quality == Quality.Common ? value : quality == Quality.Rare ? rareValue : legendaryValue;
            public Upgrade CreateOffer(Quality selectedQuality)
            {
                var offer = (Upgrade)MemberwiseClone();
                offer.quality = selectedQuality;
                return offer;
            }
        }
        [Range(1, 32)] public int minimumCrystalsPerEmptyHex = 1;
        [Range(1, 32)] public int maximumCrystalsPerEmptyHex = 5;
        // Legacy serialized setting. EnemyCrystalDropBudget now controls enemy loot.
        [HideInInspector, Min(0)] public int experiencePerEnemy = 0;
        [Min(1)] public int firstLevelExperience = 6;
        [Min(0)] public int experienceIncreasePerLevel = 3;
        public Sprite levelPointIcon;
        public List<Upgrade> upgrades = new();
        public List<WeaponDefinition> weapons = new();
        [Header("Кольца силы")]
        [Min(0), Tooltip("Минимальная броня средней цели против одной волны колец.")]
        public float forceRingMediumArmor = 12f;
        [Min(0), Tooltip("Минимальная броня тяжёлой цели против одной волны колец.")]
        public float forceRingHeavyArmor = 40f;
        [Header("Переход горения выжигающего луча")]
        [Min(0)] public float beamBurnSpreadRange = 1.25f;
        [Range(0, 10)] public int beamBurnSpreadHops = 3;

        public float ForceRingArmorFloor(UnitKnockback.Weight weight) => weight switch
        {
            UnitKnockback.Weight.Medium => forceRingMediumArmor,
            UnitKnockback.Weight.Heavy => forceRingHeavyArmor,
            _ => 0f
        };
        public WeaponDefinition FindWeapon(Weapon weapon) => weapons.Find(w => w.weapon == weapon);
        public bool IsWeaponEnabled(Weapon weapon) => weapon==Weapon.None || (FindWeapon(weapon)!=null && !FindWeapon(weapon).disabled);
        public int RequiredExperience(int level) => Mathf.Max(1, firstLevelExperience + (Mathf.Max(1, level) - 1) * experienceIncreasePerLevel);
        public Upgrade Find(string id) => upgrades.Find(u => u.id == id);
    }
}
