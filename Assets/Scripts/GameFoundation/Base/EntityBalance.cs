using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Base
{
    // References point at the owning prefabs. Values are never copied into a second catalog.
    public static class EntityBalance
    {
        private static ProjectReferences owner;
        private static readonly Dictionary<string, EntityBalanceSettings> entities = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { owner = null; entities.Clear(); }
        public static EntityBalanceSettings Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var references = ProjectReferences.Instance;
            if (owner != references || entities.Count == 0)
            {
                owner = references; entities.Clear();
                if (owner != null && owner.balancePrefabs != null)
                    foreach (var prefab in owner.balancePrefabs)
                        if (prefab != null)
                            foreach (var settings in prefab.GetComponentsInChildren<EntityBalanceSettings>(true))
                                if (!string.IsNullOrEmpty(settings.entityId)) entities[settings.entityId] = settings;
            }
            return entities.TryGetValue(id, out var result) ? result : null;
        }
        public static EntityBalanceSettings.Recipe Recipe(string output)
        {
            Find("blacksmith");
            foreach (var settings in entities.Values)
                foreach (var recipe in settings.recipes)
                    if (recipe.id == output) return recipe;
            return null;
        }
        public static EntityBalanceSettings.Improvement Improvement(EquipmentKind kind)
        {
            Find("blacksmith");
            foreach (var settings in entities.Values)
                foreach (var improvement in settings.improvements)
                    if (improvement.equipment == kind) return improvement;
            return null;
        }
        public static bool CanCraft(string id)
        {
            Find("blacksmith");
            foreach (var settings in entities.Values)
                foreach (var recipe in settings.recipes)
                {
                    if (recipe.id != id) continue;
                    int shop = settings.entityId switch { "blacksmith" => 0, "craft_smithy" => 1, "craft_leather_shop" => 3, "craft_charcoal_pit" => 4, _ => -1 };
                    return CraftProduction.MaximumBatches(recipe.input, recipe.inputAmount, recipe.output, recipe.outputAmount, recipe.secondaryInput, recipe.secondaryAmount) > 0 &&
                        CraftProduction.CanQueue(shop, recipe.input, recipe.inputAmount, recipe.secondaryInput, recipe.secondaryAmount);
                }
            return false;
        }
        public static bool CanCraftAny
        {
            get
            {
                Find("blacksmith");
                foreach (var settings in entities.Values)
                    foreach (var recipe in settings.recipes) if (CanCraft(recipe.id)) return true;
                return false;
            }
        }
        public static EntityBalanceSettings.RingSettings Ring => Find("magic_library")?.ring;
        public static EntityBalanceSettings.Recruitment Recruitment(ResourceType unit)
        {
            if (unit == null) return null;
            Find("barracks");
            foreach (var settings in entities.Values)
                foreach (var recipe in settings.recruits) if (recipe.warrior == unit) return recipe;
            return null;
        }
        public static EntityBalanceSettings.DailyProduction Daily => Find("housing")?.daily;
        public static EntityBalanceSettings.ArrivalSettings Arrivals => Find("refugees")?.arrivals;
        public static EntityBalanceSettings.ContractSettings Contracts => Find("reconnaissance")?.contracts;
        public static EntityBalanceSettings.MilitaryProgression Progression => Find("barracks")?.progression;
        public static EntityBalanceSettings.HitEffects HitEffects => Find("portal")?.hitEffects;
        public static EntityBalanceSettings.SpawnRules Spawn => Find("portal")?.spawn;
        public static string RingGrowthText(string text) => text.Replace("100%", "{cellGrowth}").Replace("10%", (Ring?.baseGrowthPercent ?? 10).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%")
            .Replace("{cellGrowth}", (Ring?.cellGrowthPercent ?? 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%");
    }
}
