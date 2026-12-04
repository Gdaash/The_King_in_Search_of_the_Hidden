using System;
using System.Collections.Generic;
using UnityEngine;
using PlayerPrefs = GameFoundation.Saves.SaveSlotPrefs;

namespace GameFoundation.Base
{
    public enum EquipmentKind { None, Sword, Bow, Cart, Spear, LeatherArmor, IronArmor, Crossbow, LeatherProduction, Sling }

    /// <summary>Permanent, save-slot scoped equipment improvements shared by every unit.</summary>
    public static class EquipmentUpgrades
    {
        public static event Action Changed;
        internal static IEnumerable<EntityBalanceSettings.Improvement> LaboratoryResearch
        {
            get
            {
                var laboratory = EntityBalance.Find("laboratory");
                if (laboratory == null) yield break;
                foreach (var entry in laboratory.improvements)
                    if (entry?.resource != null && entry.prices?.Length > 0 &&
                        (entry.equipment == EquipmentKind.Cart || EquipmentItem.Supported(entry.equipment.ToString())))
                        yield return entry;
            }
        }

        internal static void ResetLaboratoryUpgrades()
        {
            foreach (var research in LaboratoryResearch)
                PlayerPrefs.SetInt(Key(research.equipment), 0);
            Changed?.Invoke();
        }
        internal static void SetLevel(EquipmentKind kind, int level)
        {
            PlayerPrefs.SetInt(Key(kind), level);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
        public static string Key(EquipmentKind kind) => "blacksmith.upgrade." + kind;
        public static int Maximum(EquipmentKind kind) => EntityBalance.Improvement(kind)?.prices.Length ?? (kind == EquipmentKind.None ? 0 : kind is EquipmentKind.Cart or EquipmentKind.LeatherProduction ? 5 : 10);
        public static int Level(EquipmentKind kind) => Mathf.Clamp(PlayerPrefs.GetInt(Key(kind), 0), 0, Maximum(kind));
        public static int PercentPerLevel(EquipmentKind kind) => EntityBalance.Improvement(kind)?.percentPerLevel ?? (kind == EquipmentKind.LeatherArmor ? 5 : 10);
        public static float Multiplier(EquipmentKind kind) => 1 + PercentPerLevel(kind) * .01f * Level(kind);
        public static int Cost(EquipmentKind kind) => EntityBalance.Improvement(kind) is { } configured
            ? (Level(kind) < configured.prices.Length ? configured.prices[Level(kind)] : 0) : kind switch {
            EquipmentKind.LeatherProduction => 1 + Level(kind),
            EquipmentKind.Sword or EquipmentKind.Spear or EquipmentKind.Crossbow or EquipmentKind.Sling => 5 + 3 * Level(kind),
            EquipmentKind.LeatherArmor or EquipmentKind.IronArmor => 2 + Level(kind), EquipmentKind.Bow => 10 + 5 * Level(kind),
            EquipmentKind.Cart => Level(kind) == 0 ? 5 : 10 + 10 * Level(kind), _ => 0 };
        public static int LeatherSuccessPercent
        {
            get
            {
                var recipe = EntityBalance.Recipe("Leather");
                if (recipe is { rollSuccess: false }) return 100;
                var upgrade = recipe?.successUpgrade ?? EquipmentKind.LeatherProduction;
                return Mathf.Clamp((recipe?.baseSuccessPercent ?? 30) + PercentPerLevel(upgrade) * Level(upgrade), 0, 100);
            }
        }
        public static bool CanBuy(EquipmentKind kind, ResourceType resource) => kind != EquipmentKind.None && Level(kind) < Maximum(kind)
            && (EntityBalance.Improvement(kind)?.resource ?? resource) != null && GlobalResourceManager.Instance != null && GlobalResourceManager.Instance.GetResourceAmount(EntityBalance.Improvement(kind)?.resource ?? resource) >= Cost(kind);
        public static bool TryBuy(EquipmentKind kind, ResourceType resource)
        {
            resource = EntityBalance.Improvement(kind)?.resource ?? resource;
            using var save = GameFoundation.Saves.SaveSlotPrefs.Batch();
            if (!CanBuy(kind, resource)) return false;
            int next = Level(kind) + 1;
            if (!GlobalResourceManager.Instance.TrySpendResource(resource, Cost(kind))) return false;
            SetLevel(kind, next);
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.ContentUnlock);
            return true;
        }
    }
}
