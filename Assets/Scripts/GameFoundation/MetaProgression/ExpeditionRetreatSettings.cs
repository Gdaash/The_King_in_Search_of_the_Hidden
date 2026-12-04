using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public static class ExpeditionRetreatSettings
    {
        public const int Step = 5;
        private const int DefaultPercent = 15;
        private const string Key = "foundation.portal.retreatHealthPercent";
        private const string FirstWarriorKey = "foundation.portal.firstWarrior";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void WatchRoster()
        {
            GlobalResourceManager.OnResourceChanged -= RecordWarrior;
            GlobalResourceManager.OnResourceChanged += RecordWarrior;
        }

        private static void RecordWarrior(ResourceType type, int amount)
        {
            if (amount <= 0 || !Base.BuildingUpgradeService.IsGarrisonUnit(type) ||
                SaveSlotPrefs.GetInt(FirstWarriorKey, -1) == 1) return;
            SaveSlotPrefs.SetInt(FirstWarriorKey, 1);
            SaveSlotPrefs.Save();
        }

        internal static bool Unlocked
        {
            get
            {
                int recorded = SaveSlotPrefs.GetInt(FirstWarriorKey, -1);
                if (recorded >= 0) return recorded == 1;
                var stock = GlobalResourceManager.Instance;
                if (stock == null) return false;
                // Recover evidence from saves made before the first-warrior milestone existed.
                bool hadWarrior = Base.BuildingUpgradeService.GarrisonCount(stock) > 0 ||
                    MilitaryExperienceService.TrainedResidents().Count > 0 || Quests.RequiredTutorialProgress.Done("hired") ||
                    Quests.RequiredTutorialProgress.Claimed("recruit_two_archers");
                SaveSlotPrefs.SetInt(FirstWarriorKey, hadWarrior ? 1 : 0);
                SaveSlotPrefs.Save();
                return hadWarrior;
            }
        }

        public static int Percent
        {
            get => Mathf.Clamp(SaveSlotPrefs.GetInt(Key, DefaultPercent), 0, 100);
            set
            {
                SaveSlotPrefs.SetInt(Key, Mathf.Clamp(value, 0, 100));
                SaveSlotPrefs.Save();
            }
        }
    }
}
