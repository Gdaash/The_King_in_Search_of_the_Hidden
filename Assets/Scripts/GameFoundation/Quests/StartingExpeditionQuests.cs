using GameFoundation.Saves;
using GameFoundation.MetaProgression;
using UnityEngine;

namespace GameFoundation.Quests
{
    internal static class StartingExpeditionQuests
    {
        internal const string ReturnedKey = "foundation.expeditions.returned";
        internal const string ReconOreKey = "foundation.quest.scouted_ore_delivered";
        internal const string FirstRingKey = "foundation.quest.first_bolts_ring_created";
        private const string TowerKey = "foundation.tutorial.magic_tower_offered";
        internal static int RingCost => GameFoundation.Base.EntityBalance.Ring?.createPrice ?? 8;
        internal static bool TowerAvailable => PlaytestSettings.TutorialsAndQuestsDisabled ||
            SaveSlotPrefs.GetInt(TowerKey) != 0 || RequiredTutorialProgress.MilitaryReturned && SaveSlotPrefs.GetInt(ReturnedKey) >= 2 &&
            SaveSlotPrefs.GetInt("foundation.quest.first_weapon_enhancement.claimed") != 0;

        internal static bool OfferFirstRing()
        {
            if (SaveSlotPrefs.GetInt(TowerKey) != 0) return false;
            using var batch = SaveSlotPrefs.Batch();
            SaveSlotPrefs.SetInt(TowerKey, 1);
            int missing = Mathf.Max(0, RingCost - WeaponRingDiagram.Dust);
            if (missing > 0) WeaponRingDiagram.AddDust(missing);
            SaveSlotPrefs.Save();
            ContentUnlocks.NotifyChanged();
            return missing > 0;
        }

        internal static bool Active(string id) => !PlaytestSettings.TutorialsAndQuestsDisabled &&
            SaveSlotPrefs.GetInt("foundation.quest." + id + ".accepted") != 0 &&
            SaveSlotPrefs.GetInt("foundation.quest." + id + ".completed") == 0;

        internal static bool GuideConstruction(string buildingId) => buildingId switch
        {
            "housing" => !PlaytestSettings.TutorialsAndQuestsDisabled &&
                SaveSlotPrefs.GetInt("foundation.quest.first_expedition_supplies.claimed") != 0,
            "barracks" => Active("build_smithy_two_bows"),
            "blacksmith" => Active("build_blacksmith"),
            "laboratory" => RequiredTutorialProgress.LabPractice,
            _ => false
        };

        internal static void Record(string key)
        {
            if (SaveSlotPrefs.GetInt(key) != 0) return;
            SaveSlotPrefs.SetInt(key, 1);
            SaveSlotPrefs.Save();
            QuestProgress.NotifyChanged();
        }
    }
}
