using GameFoundation.Base;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public static class ExpeditionTasks
    {
        public const string Coop = "chicken_coop";
        public const string Tannery = "tannery";
        private const float BoarHideChance = .20f;
        private static int chickensRemaining;
        private static int chickensBefore;
        private static bool active;

        public static bool CoopBuilt => BuildingUpgradeService.IsBuilt(Coop);
        public static int CoopCapacity => BuildingUpgradeService.Catalog?.Find(Coop) != null
            ? BuildingUpgradeService.Capacity(Coop) : 5;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() => active = false;

        public static void Begin()
        {
            chickensBefore = GlobalResourceManager.Instance != null
                ? GlobalResourceManager.Instance.GetResourceAmount(ResourceCatalog.Find("Chicken")) : 0;
            chickensRemaining = CoopBuilt ? Mathf.Max(0, CoopCapacity - chickensBefore) : 0;
            active = true;
        }

        public static ResourceType RollBonusDrop(ResourceItem item, ExpeditionAnimalSource.Kind source)
        {
            if (!active || item?.type?.Id != "Meat") return null;
            if (source == ExpeditionAnimalSource.Kind.Boar)
                return Random.value < BoarHideChance ? ResourceCatalog.Find("Hide") : null;
            if (chickensRemaining <= 0) return null;
            chickensRemaining--;
            return ResourceCatalog.Find("Chicken");
        }

        public static void SetDropType(ResourceItem item, ResourceType replacement)
        {
            item.type = replacement;
            item.carrySprite = replacement.defaultCarrySprite;
            if (replacement.groundSprite != null && item.TryGetComponent<SpriteRenderer>(out var visual))
                visual.sprite = replacement.groundSprite;
        }

        public static void Settle()
        {
            if (!active) return;
            active = false;
            var stock = GlobalResourceManager.Instance;
            var chicken = ResourceCatalog.Find("Chicken");
            var food = ResourceCatalog.Find("Meat");
            if (stock == null || chicken == null || food == null) return;
            int amount = stock.GetResourceAmount(chicken);
            int overflow = Mathf.Min(Mathf.Max(0, amount - chickensBefore), Mathf.Max(0, amount - CoopCapacity));
            if (overflow == 0) return;
            using var batch = SaveSlotPrefs.Batch();
            if (stock.TrySpendResource(chicken, overflow)) stock.AddResource(food, overflow);
        }
    }
}
