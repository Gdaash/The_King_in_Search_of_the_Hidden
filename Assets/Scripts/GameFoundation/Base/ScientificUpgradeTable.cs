using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using UnityEngine;

[CreateAssetMenu(menuName = "Game Foundation/Scientific Upgrade Table")]
public sealed class ScientificUpgradeTable : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string id;
        public GameFoundation.Quests.ContentUnlockDefinition requiredUnlock;
        public GameFoundation.Quests.ContentUnlockDefinition grantsUnlock;
        public bool IsAvailable => GameFoundation.Quests.ContentUnlocks.IsUnlocked(requiredUnlock);
        // Kept for backwards-compatible Google Sheets imports; no longer used for unlocking.
        [HideInInspector] public string parentId;
        [Tooltip("Общий ID серии. Уровни одной серии занимают одну строку лаборатории.")]
        public string groupId;
        public string groupTitle;
        public Sprite icon;
        [Min(1)] public int level = 1;
        [Tooltip("Сколько любых уровней улучшений нужно купить для открытия этого уровня.")]
        [Min(0)] public int requiredPurchases;
        public string title;
        [TextArea(2, 5)] public string description;
        public ResourceType costResource;
        [Min(0)] public int cost;
        public float effectValue;
        [NonSerialized] public EquipmentKind equipment;
        public string GroupId => string.IsNullOrEmpty(groupId) ? id : groupId;
    }

    public List<Entry> entries = new();
    public IEnumerable<Entry> Levels => entries.Concat(EquipmentLevels());

    private static IEnumerable<Entry> EquipmentLevels()
    {
        foreach (var research in EquipmentUpgrades.LaboratoryResearch)
        {
            var item = ResourceCatalog.Find(research.equipment.ToString());
            if (item == null) continue;
            string group = "equipment." + research.equipment;
            for (int i = 0; i < research.prices.Length; i++)
                yield return new Entry {
                    id = group + "." + (i + 1), groupId = group, level = i + 1,
                    equipment = research.equipment, title = item.DisplayName, icon = item.resourceIcon,
                    costResource = research.resource, cost = research.prices[i], effectValue = research.percentPerLevel
                };
        }
    }

    public Entry Find(string id) => id != null && id.StartsWith("equipment.", StringComparison.Ordinal)
        ? EquipmentLevels().FirstOrDefault(entry => entry.id == id) : entries.Find(entry => entry.id == id);
}
