using GameFoundation.Audio;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.Base
{
    /// <summary>Facility training applies to future recruits; it never rewrites existing profiles.</summary>
    public static class RecruitTraining
    {
        public const int MaximumLevel = 10;
        private static RecruitTrainingCatalog catalog;
        public static string Facility(ResourceType unit) => unit?.Id switch
        {
            "Spearman" or "Slinger" => "barracks",
            "Archer" or "Crossbowman" => "archery_range",
            "Swordsman" => "fort",
            _ => null
        };
        private static bool Supported(string facility) => facility is "barracks" or "archery_range" or "fort";
        public static int MaximumFor(string facility) => EntityBalance.Find(facility)?.trainingPrices is { Count: > 0 } prices ? Mathf.Min(MaximumLevel, prices.Count) : MaximumLevel;
        private static string Key(string facility) => "foundation.building." + facility + ".recruitLevel";
        public static int Level(string facility) => Supported(facility) ? Mathf.Clamp(SaveSlotPrefs.GetInt(Key(facility)), 0, MaximumFor(facility)) : 0;
        public static int StartingLevel(ResourceType unit) => Level(Facility(unit));
        public static BuildingUpgradeCatalog.Level NextCost(string facility)
        {
            if (!Supported(facility) || Level(facility) >= MaximumFor(facility)) return null;
            var authored = EntityBalance.Find(facility)?.trainingPrices;
            if (authored != null && authored.Count > 0) return Level(facility) < authored.Count ? authored[Level(facility)] : null;
            if (catalog == null) catalog = Resources.Load<RecruitTrainingCatalog>("Base/Recruit Training");
            int level = Level(facility);
            return catalog != null && level < catalog.levels.Count ? catalog.levels[level] : null;
        }
        public static bool CanUpgrade(string facility) => Supported(facility) && BuildingUpgradeService.IsBuilt(facility) &&
            BuildingUpgradeService.CanPurchaseDistrictCost(NextCost(facility));
        public static bool TryUpgrade(string facility)
        {
            if (!CanUpgrade(facility)) return false;
            int next = Level(facility) + 1;
            bool purchased = BuildingUpgradeService.TryPurchaseDistrictCost(NextCost(facility), () => SaveSlotPrefs.SetInt(Key(facility), next));
            if (purchased) GameAudioController.PlayUI(GameAudioCue.BuildingComplete, .7f);
            return purchased;
        }
        public static MilitaryProfile PrepareRecruit(ResourceType unit, int existingCount)
        {
            // Resource changes synchronously refresh the roster. Materialize old troops first,
            // then insert the new trained profile before the exchange emits its notification.
            MilitaryExperienceService.GetStored(unit, existingCount);
            return MilitaryExperienceService.CreateRecruit(unit, StartingLevel(unit));
        }
    }
}
