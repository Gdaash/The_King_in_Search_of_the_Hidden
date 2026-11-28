using GameFoundation.Base;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.Quests
{
    internal static class RequiredTutorialProgress
    {
        private const string Prefix = "foundation.tutorial.required.";
        internal static bool Done(string id) => SaveSlotPrefs.GetInt(Prefix + id) != 0;
        internal static void Record(string id)
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled || Done(id)) return;
            SaveSlotPrefs.SetInt(Prefix + id, id == "hired" ? 2 : 1); SaveSlotPrefs.Save(); QuestProgress.NotifyChanged();
        }
        internal static bool Hired => Done("hired") || GlobalResourceManager.Instance?.GetResourceAmount(ResourceCatalog.Find("Spearman")) >= 2;
        private static int Stock(string id) => GlobalResourceManager.Instance?.GetResourceAmount(ResourceCatalog.Find(id)) ?? 0;
        private static int Reinforcements => StoryActive && MilitaryReturned && !CoreFinished && Stock("Human") >= 3
            ? Mathf.Min(2 - Stock("Spearman"), Stock("Human") - 2) : 0;
        internal static bool ScoutConstruction => StartingExpeditionQuests.Active("first_reconnaissance") &&
            Reconnaissance.Level == 0 && SaveSlotPrefs.GetInt(StartingExpeditionQuests.ReturnedKey) >= 2 &&
            Reconnaissance.CanBuildOrUpgrade;
        internal static bool CampConstruction => StoryActive && Reconnaissance.Level > 0 &&
            !BuildingUpgradeService.IsBuilt("refugees");
        internal static bool NeedsRecruitment => StartingExpeditionQuests.Active("recruit_two_archers") && !Hired && Stock("Spear") > 0 || Reinforcements > 0 && Stock("Spear") > 0;
        private static bool NeedsEquipment => Reinforcements > Stock("Spear") && (EntityBalance.Recipe("Spear") != null ? EntityBalance.CanCraft("Spear") : Stock("Wood") >= 3);
        internal static bool NeedsCartRecovery => StoryActive && !CoreFinished && BuildingUpgradeService.IsBuilt("blacksmith") &&
            Stock("Cart") < 2 && (EntityBalance.Recipe("Cart") != null ? EntityBalance.CanCraft("Cart") : Stock("Wood") >= WarehouseCartPurchaseView.DefaultWoodCost);
        internal static bool MilitaryReturned => Done("military_returned") || Claimed("recruit_two_archers");
        internal static bool Claimed(string id) => SaveSlotPrefs.GetInt("foundation.quest." + id + ".claimed") != 0;
        internal static bool MilitarySortie => StartingExpeditionQuests.Active("recruit_two_archers") && Hired && !MilitaryReturned;
        internal static bool RingLesson => StartingExpeditionQuests.Active("first_weapon_enhancement");
        internal static bool RingCreated => SaveSlotPrefs.GetInt(StartingExpeditionQuests.FirstRingKey) != 0;
        internal static bool RingRotate => RingLesson && RingCreated && !Done("ring_rotated");
        internal static bool RingStats => RingLesson && Done("ring_rotated") && !Done("ring_stats");
        internal static bool RingUpgrade => RingLesson && Done("ring_stats") && !Done("ring_upgraded");
        internal static bool RingNeedsOre => RingUpgrade && Stock("MagicOre") < (EntityBalance.Ring?.SectorPrice(WeaponRingDiagram.SectorUpgradeCount(PortalTowerBalance.Weapon.Bolts)) ?? 1);
        internal static bool RingAssign => RingLesson && Done("ring_upgraded") && !Done("ring_assigned");
        internal static bool RingClose => RingLesson && Done("ring_assigned");
        internal static bool TowerSortie => Claimed("first_weapon_enhancement") && !Done("tower_returned");
        internal static bool PreparingForRuins
        {
            get
            {
                if (!CraftPractice || !HasSpearMaterials || FieldExpedition.UnlockedDanger >= 2) return false;
                var progress = FieldExpedition.Settings.UnlockProgress(2);
                return progress.upgrades < progress.requiredUpgrades;
            }
        }
        internal static int SpearsStillNeeded => Mathf.Clamp(2 - Stock("Spear"), 1, 2);
        internal static void RecordFieldSpear()
        {
            if (!CraftPractice || Done("field_spears")) return;
            int count = SaveSlotPrefs.GetInt(Prefix + "spears_made") + 1;
            SaveSlotPrefs.SetInt(Prefix + "spears_made", count);
            if (count >= 2) Record("field_spears");
            else SaveSlotPrefs.Save();
        }
        internal static bool HasSpearMaterials => Stock("Board") >= Mathf.Max(1, 2 - Stock("Spear"));
        internal static bool CraftPractice => StartingExpeditionQuests.Active("build_blacksmith") && (!Done("field_spears") || Stock("Spear") < 2);
        internal static bool LabPractice => Claimed("build_blacksmith") && Claimed("recruit_two_archers") && !Done("laboratory");
        internal static bool CoreFinished => Claimed("recruit_two_archers") && Claimed("first_weapon_enhancement") &&
            Done("tower_returned") && Done("laboratory");
        internal static bool StoryActive => !PlaytestSettings.TutorialsAndQuestsDisabled && SaveSlotPrefs.GetInt("foundation.quest.royal_magic_tribute.accepted") == 0;
        internal static void Migrate()
        {
            int version = SaveSlotPrefs.GetInt(Prefix+"version");
            if (version >= 2) return;
            using var batch = SaveSlotPrefs.Batch();
            if (version == 1 && !Claimed("first_weapon_enhancement")) SaveSlotPrefs.SetInt(Prefix+"tower_returned",0);
            if (Claimed("recruit_two_archers")) { SaveSlotPrefs.SetInt(Prefix+"hired",2); SaveSlotPrefs.SetInt(Prefix+"military_returned",1); }
            if (Claimed("first_weapon_enhancement")) foreach (var id in new[]{"ring_rotated","ring_stats","ring_upgraded","ring_assigned","ring_complete"}) SaveSlotPrefs.SetInt(Prefix+id,1);
            if (SaveSlotPrefs.GetInt("foundation.quest.royal_magic_tribute.accepted") != 0) foreach (var id in new[]{"tower_returned","laboratory","crafted"}) SaveSlotPrefs.SetInt(Prefix+id,1);
            SaveSlotPrefs.SetInt(Prefix+"version",2); SaveSlotPrefs.Save();
        }
        internal static void BeginRun()
        {
            SaveSlotPrefs.SetInt(Prefix+"run_military",0); SaveSlotPrefs.SetInt(Prefix+"run_shot",0);
        }
        internal static void ReturnRun()
        {
            if (Done("run_military")) RequiredTutorialLessons.Queue("soldiers");
            if (Done("run_shot")) RequiredTutorialLessons.Queue("safety");
            if (Done("run_military") && SaveSlotPrefs.GetInt(WorldFlashlightAvailability.MilitaryTutorialKey) != 0) Record("military_returned");
            if (Claimed("first_weapon_enhancement") && Done("run_shot")) Record("tower_returned");
        }
    }
}
