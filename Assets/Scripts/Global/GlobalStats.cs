using PlayerPrefs = GameFoundation.Saves.SaveSlotPrefs;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.MetaProgression;
using GameFoundation.Base;

[CreateAssetMenu(fileName = "NewGlobalStats", menuName = "Game/Global Stats")]
public class GlobalStats : ScriptableObject
{
    public string unitTypeKey;
    [HideInInspector] public bool usesPrefabCombatBases;
    [Header("Модификатор брони")] public float bonusArmor; 

    [System.Serializable]
    public class DamageInfo { public DamageType type; public float baseDamage; public float bonusDamage; public float TotalDamage => baseDamage + bonusDamage; }
    [System.Serializable]
    public class ResistanceInfo { public DamageType type; [Range(0, 2)] public float baseMult = 1f; public float bonusResist = 0f; public float CurrentMult => Mathf.Clamp(baseMult - bonusResist, 0, 2); }

    [Header("Здоровье и Регенерация")]
    public float baseMaxHealth = 100f;
    public float bonusHealth = 0f;
    public float ApplyHealthModifiers(float baseHealth) => (baseHealth + bonusHealth) *
        (applyStrongWalls ? ScientificMultiplier(ScientificUpgrades.StrongWalls) : 1f);
    public float TotalMaxHealth => ApplyHealthModifiers(baseMaxHealth);
    public float baseRegenAmount = 5f;
    public float bonusRegenAmount = 0f;
    public float TotalRegenAmount => baseRegenAmount + bonusRegenAmount;
    public float baseRegenDelay = 5f;
    public float bonusRegenDelayReduction = 0f; 
    public float TotalRegenDelay => Mathf.Max(0.5f, baseRegenDelay - bonusRegenDelayReduction);

    [Header("Сопротивления (Резисты)")]
    [HideInInspector] public List<ResistanceInfo> resistances = new List<ResistanceInfo>();

    [Header("Передвижение")]
    public float baseSpeed = 3f;
    public float bonusSpeed = 0f;
    public float TotalSpeed => baseSpeed + bonusSpeed;

    [Header("Атака")]
    public float baseAttackCooldown = 1.5f;
    public float bonusAttackSpeed = 0f; 
    public float TotalCooldown => Mathf.Max(0.1f, baseAttackCooldown - bonusAttackSpeed);
    public float baseAttackRange = 10f;
    public float bonusAttackRange = 0f;
    public float TotalAttackRange => baseAttackRange + bonusAttackRange;

    [Header("Производство (Таймеры)")]
    [Tooltip("На сколько секунд улучшения сокращают базовый цикл из префаба.")]
    public float bonusProductionSpeed = 0f;
    [SerializeField] private ScientificUpgrades.GatheringResource gatheringResource;
    public ScientificUpgrades.GatheringResource GatheringResource => gatheringResource;
    public float ProductionTimeMultiplier => gatheringResource != ScientificUpgrades.GatheringResource.None
        ? ScientificMultiplier(ScientificUpgrades.SpeedUpgrade(gatheringResource))
        : applySharpAxes ? ScientificMultiplier(ScientificUpgrades.SharpAxes) : 1f;
    public float GatheringAlarmReduction => ScientificReduction(ScientificUpgrades.QuietUpgrade(gatheringResource));
    public int ExtraHexCrystals => Mathf.Max(0, Mathf.RoundToInt(ScientificEffect(ScientificUpgrades.CrystalAbundance, 0)));
    public int CrystalEfficiencyRank
    {
        get
        {
            int rank = 0;
            if (UpgradeTable != null) foreach (var entry in UpgradeTable.entries)
                if (entry.GroupId == ScientificUpgrades.CrystalEfficiency && HasUpgrade(entry.id)) rank++;
            return Mathf.Min(5, rank);
        }
    }
    public float ApplyProductionTimeModifiers(float baseDuration) =>
        Mathf.Max(0.2f, (baseDuration - bonusProductionSpeed) * ProductionTimeMultiplier);

    [Header("Научная лаборатория")]
    [Tooltip("Таблица с определениями и значениями эффектов улучшений. Назначается на глобальные статы гексов.")]
    [SerializeField] private ScientificUpgradeTable scientificUpgradeTable;
    [Tooltip("Источник купленных научных улучшений для статов конкретного объекта.")]
    [SerializeField] private GlobalStats scientificProgressStats;
    [Tooltip("Стрельба разрешена после покупки \"Магических стрел\".")]
    [SerializeField] private bool requiresPortalArrows;
    [Tooltip("Умножать здоровье на эффект \"Крепких стен\".")]
    [SerializeField] private bool applyStrongWalls;
    [Tooltip("Умножать время производства на эффект \"Заточить топоры\".")]
    [SerializeField] private bool applySharpAxes;
    [Tooltip("Умножать время открытия гекса на эффект ускорения.")]
    [SerializeField] private bool applyFastHex;
    [Tooltip("Уменьшать тревогу при открытии гекса на эффект разведки.")]
    [SerializeField] private bool applyQuietScouting;

    private GlobalStats ScientificSource => scientificProgressStats != null ? scientificProgressStats : this;
    public ScientificUpgradeTable UpgradeTable => ScientificSource.scientificUpgradeTable;
    public int PurchasedUpgradeCount => UpgradeTable == null ? 0 :
        UpgradeTable.entries.Where(e => e != null && HasUpgrade(e.id)).Select(e => e.id).Distinct().Count()
        + EquipmentUpgrades.LaboratoryResearch.Sum(e => EquipmentUpgrades.Level(e.equipment));

    public bool IsUpgradeUnlocked(ScientificUpgradeTable.Entry entry)
    {
        if (entry == null || !entry.IsAvailable || UpgradeTable == null) return false;
        if (entry.equipment != EquipmentKind.None) return entry.level <= EquipmentUpgrades.Level(entry.equipment) + 1;
        if (entry.requiredPurchases > 0 && PurchasedUpgradeCount < entry.requiredPurchases) return false;
        return UpgradeTable.entries.All(e => e.GroupId != entry.GroupId || e.level >= entry.level || HasUpgrade(e.id));
    }

    public bool HasUpgrade(ScientificUpgradeTable.Entry entry) => entry.equipment == EquipmentKind.None
        ? HasUpgrade(entry.id) : EquipmentUpgrades.Level(entry.equipment) >= entry.level;

    public bool CanPurchaseUpgrade(ScientificUpgradeTable.Entry entry) => entry != null && !HasUpgrade(entry) &&
        IsUpgradeUnlocked(entry) && (entry.cost <= 0 || (entry.costResource != null && GlobalResourceManager.Instance != null &&
        GlobalResourceManager.Instance.GetResourceAmount(entry.costResource) >= entry.cost));

    public bool TryPurchaseUpgrade(string id)
    {
        using var notification = GameFoundation.UI.GameNotifications.BeginAction();
        var entry = FindUpgradeDefinition(id);
        if (!CanPurchaseUpgrade(entry)) return false;
        if (entry.equipment != EquipmentKind.None)
        {
            if (!EquipmentUpgrades.TryBuy(entry.equipment, entry.costResource)) return false;
            ScientificSource.OnStatsUpdated?.Invoke();
        }
        else
        {
            if (entry.cost > 0 && !GlobalResourceManager.Instance.TrySpendResource(entry.costResource, entry.cost)) return false;
            UnlockUpgrade(id);
        }
        GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Изучено: ") + GameFoundation.Localization.GameText.Get(entry.title), GameFoundation.UI.NotificationKind.Positive);
        return true;
    }
    public ScientificUpgradeTable.Entry FindUpgradeDefinition(string id) =>
        ScientificSource.scientificUpgradeTable != null ? ScientificSource.scientificUpgradeTable.Find(id) : null;
    public bool IsPortalTower => requiresPortalArrows;
    public bool CanAttack => !requiresPortalArrows || (PortalTowerProgression.Instance != null
        ? PortalTowerProgression.Instance.CanAttack : HasUpgrade(ScientificUpgrades.PortalArrows));
    public float HexOpeningTimeMultiplier => applyFastHex ? ScientificMultiplier(ScientificUpgrades.FastHex) : 1f;
    public float HexAlarmReduction => applyQuietScouting ? ScientificReduction(ScientificUpgrades.QuietScouting) : 0f;
    /// <summary>Health fraction at which warriors retreat to the portal. A negative value means the upgrade is unavailable.</summary>
    public float WarriorRetreatHealthThreshold => ScientificEffect(ScientificUpgrades.WarriorRetreat, -1f);
    /// <summary>Fraction of maximum warrior health restored each second while at the portal base.</summary>
    public float WarriorBaseRegenPerSecond => ScientificEffect(ScientificUpgrades.WarriorBaseRegen, 0f);
    public int AvailableFlashlightCount
    {
        get
        {
            if (PortalTowerProgression.Instance != null) return PortalTowerProgression.Instance.LightCount;
            return StartingFlashlightCount;
        }
    }
    public int StartingFlashlightCount
    {
        get
        {
            int count = 1;
            foreach (string id in ScientificUpgrades.Flashlights)
            {
                if (!HasUpgrade(id)) break;
                count++;
            }
            return Mathf.Clamp(count, 1, WorldFlashlightAvailability.MaximumCount);
        }
    }

    public bool HasUpgrade(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (ScientificSource != this) return ScientificSource.HasUpgrade(id);
        if (id.StartsWith("equipment.", StringComparison.Ordinal))
            return FindUpgradeDefinition(id) is { } equipment && HasUpgrade(equipment);
        if (PlayerPrefs.GetInt(id + "_Purchased", 0) == 1) return true;
        for (int i = 0; i < ScientificUpgrades.Flashlights.Length; i++)
            if (id == ScientificUpgrades.Flashlights[i])
                return PlayerPrefs.GetInt("Flashlight" + (i + 2) + "_Purchased", 0) == 1;
        return false;
    }

    public void UnlockUpgrade(string id)
    {
        if (ScientificSource != this) { ScientificSource.UnlockUpgrade(id); return; }
        if (string.IsNullOrEmpty(id) || HasUpgrade(id)) return;
        var definition = FindUpgradeDefinition(id);
        if (definition != null && definition.equipment != EquipmentKind.None)
        {
            EquipmentUpgrades.SetLevel(definition.equipment, definition.level);
            OnStatsUpdated?.Invoke();
            return;
        }
        PlayerPrefs.SetInt(id + "_Purchased", 1);
        if (definition?.grantsUnlock != null) GameFoundation.Quests.ContentUnlocks.Grant(definition.grantsUnlock);
        PlayerPrefs.Save();
        if (definition?.grantsUnlock != null) GameFoundation.Quests.ContentUnlocks.NotifyChanged();
        OnStatsUpdated?.Invoke();
    }

    internal void ResetLaboratoryResearch()
    {
        if (ScientificSource != this) { ScientificSource.ResetLaboratoryResearch(); return; }
        EquipmentUpgrades.ResetLaboratoryUpgrades();
        foreach (var entry in UpgradeTable.entries)
        {
            if (entry == null || string.IsNullOrEmpty(entry.id)) continue;
            if (entry.grantsUnlock != null && HasUpgrade(entry.id))
                PlayerPrefs.SetInt("foundation.unlock." + entry.grantsUnlock.id, 0);
            PlayerPrefs.SetInt(entry.id + "_Purchased", 0);
        }
        for (int i = 2; i <= WorldFlashlightAvailability.MaximumCount; i++)
            PlayerPrefs.SetInt("Flashlight" + i + "_Purchased", 0);
        PlayerPrefs.SetString("globalHexStats_UnlockedFlashlights", "");
        PlayerPrefs.SetInt("globalHexStats_FlashlightsMigrated", 1);
        LoadStats();
        OnStatsUpdated?.Invoke();
        GameFoundation.Quests.ContentUnlocks.NotifyChanged();
    }

    private float ScientificEffect(string id, float inactiveValue) =>
        HasUpgrade(id) ? (FindUpgradeDefinition(id)?.effectValue ?? inactiveValue) : inactiveValue;
    private float ScientificMultiplier(string id) => ScientificEffect(id, 1f);
    private float ScientificReduction(string id) => ScientificEffect(id, 0f);

    [Header("Урон (Список)")]
    [HideInInspector] public List<DamageInfo> damageSettings = new List<DamageInfo>();
    public float UnifiedBonusDamage => damageSettings.Sum(d => d.bonusDamage);
    public float UnifiedDamage => damageSettings.Sum(d => d.TotalDamage);

    [Header("Гексы (Контент и Состояния)")]
    public List<string> unlockedHexContentIDs = new List<string>();
    public List<string> upgradedVisualStates = new List<string>(); // НОВОЕ: список ID улучшенных визуалов
    public List<string> unlockedFlashlightIDs = new List<string>();

    public event Action OnStatsUpdated;

    // --- МЕТОДЫ УЛУЧШЕНИЙ ---
    public void AddPhysicalDamage(float amt) => AddDamageUpgrade(DamageType.Physical, amt);
    public void AddFireDamage(float amt) => AddDamageUpgrade(DamageType.Fire, amt);
    public void AddMagicDamage(float amt) => AddDamageUpgrade(DamageType.Magic, amt);
    public void AddPhysicalResist(float amt) => AddResistUpgrade(DamageType.Physical, amt);
    public void AddFireResist(float amt) => AddResistUpgrade(DamageType.Fire, amt);
    public void AddMagicResist(float amt) => AddResistUpgrade(DamageType.Magic, amt);

    // НОВОЕ: Метод для улучшения визуала (например, "Windmill_Fixed")
    public void UnlockVisualState(string stateID)
    {
        if (string.IsNullOrEmpty(stateID)) return;
        if (!upgradedVisualStates.Contains(stateID))
        {
            upgradedVisualStates.Add(stateID);
            PlayerPrefs.SetString(unitTypeKey + "_VisualStates", string.Join(",", upgradedVisualStates));
            PlayerPrefs.Save();
            OnStatsUpdated?.Invoke();
        }
    }

    public void UnlockHexContent(string contentID)
    {
        if (string.IsNullOrEmpty(contentID)) return;
        if (!unlockedHexContentIDs.Contains(contentID))
        {
            unlockedHexContentIDs.Add(contentID);
            PlayerPrefs.SetString(unitTypeKey + "_UnlockedHex", string.Join(",", unlockedHexContentIDs));
            PlayerPrefs.Save();
            OnStatsUpdated?.Invoke();
        }
    }

    public bool HasUnlockedFlashlight(string id) => unlockedFlashlightIDs != null && unlockedFlashlightIDs.Contains(id);

    public void UnlockFlashlight(string id)
    {
        if (unlockedFlashlightIDs == null) unlockedFlashlightIDs = new List<string>();
        if (string.IsNullOrEmpty(id) || unlockedFlashlightIDs.Contains(id)) return;
        unlockedFlashlightIDs.Add(id);
        PlayerPrefs.SetString(unitTypeKey + "_UnlockedFlashlights", string.Join(",", unlockedFlashlightIDs));
        PlayerPrefs.Save();
        OnStatsUpdated?.Invoke();
    }

    public void LoadStats()
    {
        if (string.IsNullOrEmpty(unitTypeKey)) return;

        bonusArmor = PlayerPrefs.GetFloat(unitTypeKey + "_BonusArmor", 0f);
        bonusHealth = PlayerPrefs.GetFloat(unitTypeKey + "_BonusHP", 0f);
        bonusRegenAmount = PlayerPrefs.GetFloat(unitTypeKey + "_BonusRegenAmt", 0f);
        bonusRegenDelayReduction = PlayerPrefs.GetFloat(unitTypeKey + "_BonusRegenDelay", 0f);
        bonusSpeed = PlayerPrefs.GetFloat(unitTypeKey + "_BonusSpeed", 0f);
        bonusAttackSpeed = PlayerPrefs.GetFloat(unitTypeKey + "_BonusAtkSpeed", 0f);
        bonusAttackRange = PlayerPrefs.GetFloat(unitTypeKey + "_BonusRange", 0f);
        bonusProductionSpeed = PlayerPrefs.GetFloat(unitTypeKey + "_BonusProdSpeed", 0f);

        foreach (var d in damageSettings) d.bonusDamage = PlayerPrefs.GetFloat(unitTypeKey + "_BonusDmg_" + d.type.ToString(), 0f);
        foreach (var r in resistances) r.bonusResist = PlayerPrefs.GetFloat(unitTypeKey + "_BonusRes_" + r.type.ToString(), 0f);

        string savedHex = PlayerPrefs.GetString(unitTypeKey + "_UnlockedHex", "");
        unlockedHexContentIDs = !string.IsNullOrEmpty(savedHex) ? savedHex.Split(',').ToList() : new List<string>();

        string flashlightKey = unitTypeKey + "_UnlockedFlashlights";
        string savedFlashlights = PlayerPrefs.GetString(flashlightKey, "");
        unlockedFlashlightIDs = !string.IsNullOrEmpty(savedFlashlights)
            ? savedFlashlights.Split(',').ToList() : new List<string>();
        if (unitTypeKey == "globalHexStats" && !PlayerPrefs.HasKey(unitTypeKey + "_FlashlightsMigrated"))
        {
            int oldLevel = Mathf.Clamp(MetaProgressionService.GetSavedLevel(WorldFlashlightAvailability.LegacyUpgradeId), 0, 5);
            for (int i = 2; i <= oldLevel + 1; i++)
            {
                string id = "Flashlight" + i;
                if (!unlockedFlashlightIDs.Contains(id)) unlockedFlashlightIDs.Add(id);
                PlayerPrefs.SetInt(id + "_Purchased", 1);
            }
            if (oldLevel > 0)
                PlayerPrefs.SetString(flashlightKey, string.Join(",", unlockedFlashlightIDs));
            PlayerPrefs.SetInt(unitTypeKey + "_FlashlightsMigrated", 1);
            PlayerPrefs.Save();
        }
        if (unitTypeKey == "globalHexStats")
        {
            bool restoredPurchase = false;
            for (int i = 2; i <= WorldFlashlightAvailability.MaximumCount; i++)
            {
                string id = "Flashlight" + i;
                if (PlayerPrefs.GetInt(id + "_Purchased", 0) != 1 || unlockedFlashlightIDs.Contains(id)) continue;
                unlockedFlashlightIDs.Add(id);
                restoredPurchase = true;
            }
            if (restoredPurchase)
            {
                PlayerPrefs.SetString(flashlightKey, string.Join(",", unlockedFlashlightIDs));
                PlayerPrefs.Save();
            }
        }

        // ЗАГРУЗКА СОСТОЯНИЙ ВИЗУАЛА
        string savedVisuals = PlayerPrefs.GetString(unitTypeKey + "_VisualStates", "");
        upgradedVisualStates = !string.IsNullOrEmpty(savedVisuals) ? savedVisuals.Split(',').ToList() : new List<string>();
        
        OnStatsUpdated?.Invoke();
    }

    public void AddArmorUpgrade(float amount) => SaveValue(ref bonusArmor, "_BonusArmor", amount);
    public void AddHealthUpgrade(float amount) => SaveValue(ref bonusHealth, "_BonusHP", amount);
    public void AddSpeedUpgrade(float amount) => SaveValue(ref bonusSpeed, "_BonusSpeed", amount);
    public void AddAttackSpeedUpgrade(float amount) => SaveValue(ref bonusAttackSpeed, "_BonusAtkSpeed", amount);
    public void AddRangeUpgrade(float amount) => SaveValue(ref bonusAttackRange, "_BonusRange", amount);
    public void AddProductionSpeedUpgrade(float amount) => SaveValue(ref bonusProductionSpeed, "_BonusProdSpeed", amount);
    public void AddRegenAmountUpgrade(float amount) => SaveValue(ref bonusRegenAmount, "_BonusRegenAmt", amount);
    public void AddRegenDelayUpgrade(float amount) => SaveValue(ref bonusRegenDelayReduction, "_BonusRegenDelay", amount);

    public void AddDamageUpgrade(DamageType type, float amount) {
        var d = damageSettings.FirstOrDefault(x => x.type == type);
        if (d != null) { d.bonusDamage += amount; PlayerPrefs.SetFloat(unitTypeKey + "_BonusDmg_" + type.ToString(), d.bonusDamage); PlayerPrefs.Save(); OnStatsUpdated?.Invoke(); }
    }

    public void AddResistUpgrade(DamageType type, float amount) {
        var r = resistances.FirstOrDefault(x => x.type == type);
        if (r != null) { r.bonusResist += amount; PlayerPrefs.SetFloat(unitTypeKey + "_BonusRes_" + r.type.ToString(), r.bonusResist); PlayerPrefs.Save(); OnStatsUpdated?.Invoke(); }
    }

    private void SaveValue(ref float field, string subKey, float amount) {
        field += amount;
        if (!string.IsNullOrEmpty(unitTypeKey)) { PlayerPrefs.SetFloat(unitTypeKey + subKey, field); PlayerPrefs.Save(); OnStatsUpdated?.Invoke(); }
    }

    [ContextMenu("Reset Progress")]
    public void ResetProgress() {
        bonusArmor=0; bonusHealth = 0; bonusRegenAmount = 0; bonusRegenDelayReduction = 0; bonusSpeed = 0; bonusAttackSpeed = 0; bonusAttackRange = 0; bonusProductionSpeed = 0;
        unlockedHexContentIDs.Clear(); upgradedVisualStates.Clear(); unlockedFlashlightIDs?.Clear();
        if (!string.IsNullOrEmpty(unitTypeKey)) {
            PlayerPrefs.DeleteKey(unitTypeKey + "_BonusArmor");
            PlayerPrefs.DeleteKey(unitTypeKey + "_BonusHP"); PlayerPrefs.DeleteKey(unitTypeKey + "_BonusRegenAmt"); PlayerPrefs.DeleteKey(unitTypeKey + "_BonusRegenDelay");
            PlayerPrefs.DeleteKey(unitTypeKey + "_BonusSpeed"); PlayerPrefs.DeleteKey(unitTypeKey + "_BonusAtkSpeed"); PlayerPrefs.DeleteKey(unitTypeKey + "_BonusRange");
            PlayerPrefs.DeleteKey(unitTypeKey + "_BonusProdSpeed"); PlayerPrefs.DeleteKey(unitTypeKey + "_DifficultyBonus"); PlayerPrefs.DeleteKey(unitTypeKey + "_UnlockedHex");
            PlayerPrefs.DeleteKey(unitTypeKey + "_VisualStates");
            PlayerPrefs.DeleteKey(unitTypeKey + "_UnlockedFlashlights");
            if (unitTypeKey == "globalHexStats")
            {
                if (scientificUpgradeTable != null)
                    foreach (var entry in scientificUpgradeTable.entries)
                        if (entry != null && !string.IsNullOrEmpty(entry.id)) PlayerPrefs.DeleteKey(entry.id + "_Purchased");
                for (int i = 2; i <= 6; i++) PlayerPrefs.DeleteKey("Flashlight" + i + "_Purchased");
            }
            foreach (var d in damageSettings) PlayerPrefs.DeleteKey(unitTypeKey + "_BonusDmg_" + d.type.ToString());
            foreach (var r in resistances) PlayerPrefs.DeleteKey(unitTypeKey + "_BonusRes_" + r.type.ToString());
        }
        PlayerPrefs.Save(); OnStatsUpdated?.Invoke();
    }
}
