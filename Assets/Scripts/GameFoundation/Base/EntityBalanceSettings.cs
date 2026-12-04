using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Base
{
    [AddComponentMenu("Those UnderHex/Entity Balance Settings")]
    public sealed class EntityBalanceSettings : MonoBehaviour
    {
        [Serializable] public sealed class Recipe
        {
            [Tooltip("Постоянный ID рецепта, не менять при замене получаемого ресурса.")] public string id;
            [InspectorName("Исходный ресурс")] public ResourceType input;
            [InspectorName("Расход за одно производство"), Min(1)] public int inputAmount = 1;
            [InspectorName("Дополнительный ресурс")] public ResourceType secondaryInput;
            [InspectorName("Дополнительный расход"), Min(0)] public int secondaryAmount;
            [InspectorName("Получаемый ресурс")] public ResourceType output;
            [InspectorName("Количество результата"), Min(1)] public int outputAmount = 1;
            [InspectorName("Длительность производства"), Min(.01f)] public float seconds = 1.3f;
            [InspectorName("Есть шанс неудачи")] public bool rollSuccess;
            [InspectorName("Начальный шанс успеха (%)"), Range(0, 100)] public int baseSuccessPercent = 100;
            [InspectorName("Улучшение шанса")] public EquipmentKind successUpgrade;
            [Min(0), InspectorName("Здоровье от доспехов")] public float gearHealth;
            [Min(0), InspectorName("Защита от доспехов")] public float gearArmor;
            [Range(0,90), InspectorName("Замедление от доспехов (%)")] public float speedPenalty;
        }
        [Serializable] public sealed class Improvement
        {
            [InspectorName("Улучшаемый тип")] public EquipmentKind equipment;
            [InspectorName("Ресурс оплаты")] public ResourceType resource;
            [InspectorName("Прибавка за уровень (%)"), Min(0)] public int percentPerLevel = 10;
            [InspectorName("Стоимость каждого уровня"), Min(0)] public int[] prices = Array.Empty<int>();
        }
        [Serializable] public sealed class Recruitment
        {
            public ResourceType warrior, weapon, armor;
            [Min(0)] public int weaponAmount = 1, armorAmount = 1;
        }
        [Serializable] public sealed class RingSettings
        {
            [Min(0)] public int createPrice = 8, shufflePrice = 5;
            [Min(0)] public int[] editPrices = {3, 6, 10};
            [Range(0, 100)] public int[] editRisks = {8, 12, 15};
            [Range(0, 100)] public int riskIncrease = 2;
            [Min(0)] public int[] qualityPrices = {10, 20, 40, 80};
            public float[] qualityRiskMultipliers = {1, .4f, .2f, .08f, .025f};
            [Min(0)] public float baseGrowthPercent = 10, cellGrowthPercent = 100;
            [Min(0)] public float cellStrengthMultiplier = 1.35f, fallbackCellPercent = 15;
            [Range(0, 100)] public float cellVariationPercent = 50;
            [Min(0)] public int[] minimumOpeningPairs = {1, 1, 1, 1}, maximumOpeningPairs = {1, 1, 2, 2};
            [Min(0)] public int[] sectorPrices = {1, 1, 2, 3, 5, 8, 13, 21, 34, 55};
            [Min(0)] public int[] slotPrices = {5, 30, 50, 60, 70};
            [Min(.01f)] public float energyPerDust = 10;
            [Min(0)] public int[] crystalDust = {5, 10, 15};
            [Range(0, 100)] public int upgradeCrystalChancePerDanger = 10, upgradeCrystalChanceDecrease = 5, upgradeCrystalMinimumChance = 5;
            [Range(0, 100), Tooltip("Процент выпадений зелёных, синих и фиолетовых кристаллов, сохраняемых после броска тревоги.")]
            public int upgradeCrystalDropPercent = 50;
            [Tooltip("Веса зелёного, синего и фиолетового кристаллов, соответственно.")] public Vector3Int upgradeCrystalQualityWeights = new(50, 35, 15);
            public int SectorPrice(int level)
            {
                if (sectorPrices == null || sectorPrices.Length == 0) return 0;
                if (level < sectorPrices.Length) return sectorPrices[Mathf.Max(0, level)];
                long a = sectorPrices[Mathf.Max(0, sectorPrices.Length - 2)], b = sectorPrices[^1];
                for (int i = sectorPrices.Length; i <= level && b < int.MaxValue; i++) { long next = System.Math.Min(int.MaxValue, a + b); a = b; b = next; }
                return (int)b;
            }
        }
        [Serializable] public sealed class DailyProduction
        {
            [Min(1)] public int extraHouseCapacity = 5;
            [Min(1)] public int bakeryInputPerLevel = 1, breadPerFlour = 2;
            [UnityEngine.Serialization.FormerlySerializedAs("crownsForFedDay"), Min(0)] public int crownsPerMetCondition = 1;
            [UnityEngine.Serialization.FormerlySerializedAs("crownsLostForStarvation"), Min(0)] public int crownsPerMissedCondition = 1;
            [Range(0, 1)] public float homelessDeathChance = .5f;
        }
        [Serializable] public sealed class ArrivalSettings
        {
            [Min(0)] public int firstArrival = 2, minimumArrival = 1, maximumArrival = 3;
        }
        [Serializable] public sealed class ContractTemplate
        {
            public string kind, resource, location;
            public Vector3Int targets, points;
            [Min(1)] public int firstDay = 1;
            [Min(0)] public int minimumArmy;
        }
        [Serializable] public sealed class ContractBonus
        {
            public ResourceType resource;
            [Min(1)] public int value = 1;
            public string requiredBuilding;
        }
        [Serializable] public sealed class ContractSettings
        {
            public List<ContractTemplate> templates = new();
            public List<ContractBonus> bonuses = new();
            [Min(1)] public int oreValue = 20, dustValue = 2;
            [Min(0)] public int reservedDustValue = 6, minimumBonusRemainder = 22;
            [Range(0, 1)] public float bonusChance = .5f;
            public Vector3Int locationDeliveryTargets = new(2, 4, 6), locationDeliveryPoints = new(35, 60, 90);
            public Vector3Int cartTargets = new(1, 1, 2), cartPoints = new(35, 45, 60);
        }
        [Serializable] public sealed class MilitaryProgression
        {
            internal const float DefaultWarriorHealthAndDamageMultiplier = 1.4f;
            [Min(.01f), InspectorName("Множитель здоровья и урона войск")]
            public float warriorHealthAndDamageMultiplier = DefaultWarriorHealthAndDamageMultiplier;
            [Min(1), InspectorName("Здоровье бойца без доспехов")] public float unarmoredHealth = 68f;
            [Min(1)] public int recruitFirstSeconds = 100, recruitIncrement = 20, veteranFirstSeconds = 600, veteranIncrement = 120;
            [Min(0)] public float statGrowthPerRank = .1f, enemyGrowthPerRank = .1f, enemyArmorGrowthPerRank = .025f;
        }
        [Serializable] public sealed class HitEffects
        {
            [Range(0, 1)] public float stunChance = .1f, igniteChance = .2f, echoChance = .15f, lightningJumpChance = .15f, chillFraction = .35f;
            [Min(0)] public float stunSeconds = .45f, stunRecoverySeconds = 1, burnSeconds = 3, burnTickSeconds = 1, echoDelaySeconds = .4f, chillSeconds = 1.5f;
            [Min(0)] public float burnDamageFraction = .35f, echoDamageFraction = .5f, lightningDamageFraction = .5f;
            [Min(0)] public int maximumLightningJumps = 3;
        }
        [Serializable] public sealed class SpawnRules
        {
            [Range(0, 1)] public float forestSecondRingOreChance = .3f, steppeCartHexChance = .25f, cartCargoChance = .3f;
            [Min(1)] public int forestChanceRing = 2, forestGuaranteedOreRing = 3;
            [Range(1, 4)] public int minimumCarts = 1, maximumCarts = 4;
            [Min(0)] public int cargoBaseQuantity = 2, cargoQuantityStep = 2;
            [Min(1)] public int hexesForLocationUnlock = 36;
        }
        [Serializable] public sealed class CrystalUpgrade
        {
            public GameFoundation.MetaProgression.CombatUpgradeCatalog.Stat bonus, drawback;
            public float benefit;
            public Vector3 penalties;
        }
        [Header("Сущность (постоянный ID, не переименовывать)")]
        public string entityId;
        [Header("Постройка, вместимость и уровни")]
        public BuildingUpgradeCatalog.Building building;
        [Header("Рецепты: расход, результат и шанс")]
        public List<Recipe> recipes = new();
        [Header("Улучшения производства и снаряжения")]
        public List<Improvement> improvements = new();
        [Header("Найм: один житель + снаряжение")]
        public List<Recruitment> recruits = new();
        [Header("Стоимость уровней найма / разведки")]
        public List<BuildingUpgradeCatalog.Level> trainingPrices = new();
        [Header("Кольца (только магическая башня)")]
        public RingSettings ring;
        [Header("Суточное производство (только жилой квартал)")]
        public DailyProduction daily;
        public ArrivalSettings arrivals;
        public ContractSettings contracts;
        [Header("Опыт войск и рост характеристик")]
        public MilitaryProgression progression;
        [Header("Общие эффекты попаданий")]
        public HitEffects hitEffects;
        [Header("Дополнительные правила спауна")]
        public SpawnRules spawn;
        [Header("Улучшения за цветные кристаллы (фактические значения)")]
        public List<CrystalUpgrade> crystalUpgrades = new();
        [Header("Дополнительные настройки – редактируются ниже в этом же инспекторе")]
        public ScriptableObject[] sharedSettings = Array.Empty<ScriptableObject>();
    }
}
