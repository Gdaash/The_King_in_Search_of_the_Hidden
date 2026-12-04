using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Audio;
using GameFoundation.MetaProgression;
using GameFoundation.Quests;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.Base
{
    [Serializable]
    public sealed class EquipmentItem
    {
        public string id, type;
        public int quality;
        public float damage = 1, interval = 1, push = 1, speed = 1, health, armor;

        public bool Valid => !string.IsNullOrEmpty(id) && Supported(type);

        public static readonly string[] Types = { "Spear", "Sling", "Bow", "Sword", "Crossbow", "LeatherArmor", "IronArmor" };
        public static readonly Color[] Colors = {
            new(.78f, .76f, .79f), new(.55f, .88f, .49f), new(.48f, .73f, 1f),
            new(.82f, .55f, .97f), new(1f, .69f, .3f)
        };

        // Integer weights in hundredths of one percent. Every column totals 10,000.
        private static readonly int[] InitialWeights = { 9000, 700, 200, 90, 10 };
        private static readonly int[] WeightPerCrystal = { -800, 180, 330, 191, 99 };
        private static readonly float[] QualityBonus = { 0, .04f, .08f, .13f, .2f };

        public static int Chance(int crystals, int grade) =>
            InitialWeights[grade] + WeightPerCrystal[grade] * Mathf.Clamp(crystals, 0, 10);

        public static bool IsArmor(string type) => type is "IronArmor" or "LeatherArmor";
        public static bool Supported(string type) => IsArmor(type) || Unit(type) != null;
        public static string Unit(string type) => type switch
        {
            "Sword" => "Swordsman",
            "Spear" => "Spearman",
            "Bow" => "Archer",
            "Crossbow" => "Crossbowman",
            "Sling" => "Slinger",
            _ => null
        };

        // Convert equipment that predates individual items without rolling a new bonus on load.
        public static EquipmentItem Standard(string type)
        {
            if (!Supported(type)) return null;
            var item = new EquipmentItem { id = Guid.NewGuid().ToString("N"), type = type };
            if (type == "IronArmor") { item.health = 52; item.armor = 6; item.speed = .8f; }
            if (type == "LeatherArmor") { item.health = 22; item.armor = 1; }
            return item;
        }

        public static EquipmentItem Forge(EntityBalanceSettings.Recipe recipe, int crystals)
        {
            var item = Standard(recipe.output.Id);
            int roll = UnityEngine.Random.Range(0, 10000);
            while (item.quality < 4 && roll >= Chance(crystals, item.quality))
            {
                roll -= Chance(crystals, item.quality);
                item.quality++;
            }

            float bonus = 1f + QualityBonus[item.quality];
            float variation = UnityEngine.Random.Range(.04f, .10f);
            bool heavy = UnityEngine.Random.value < .5f;
            if (IsArmor(item.type))
            {
                item.health = Mathf.Round(recipe.gearHealth * bonus * UnityEngine.Random.Range(.96f, 1.04f));
                item.armor = Mathf.Round((recipe.gearArmor + (heavy ? 1 : 0)) * bonus);
                item.speed = 1f - recipe.speedPenalty * .01f + (heavy ? 0 : variation * .5f);
                return item;
            }

            bool knockback = item.type == "Spear" && heavy;
            if (!knockback) item.interval += heavy ? variation : -variation;
            item.damage = bonus * item.interval * UnityEngine.Random.Range(.98f, 1.02f);
            if (knockback) item.push += variation * 3f;
            return item;
        }
    }

    internal static class EquipmentStock
    {
        [Serializable]
        private sealed class Shelf { public List<EquipmentItem> items = new(); }

        private static string Key(ResourceType type) => "military.gear.stock." + type.Id;
        private static Shelf Read(ResourceType type)
        {
            var shelf = JsonUtility.FromJson<Shelf>(SaveSlotPrefs.GetString(Key(type), "{}")) ?? new Shelf();
            shelf.items ??= new List<EquipmentItem>();
            return shelf;
        }

        private static void Write(ResourceType type, Shelf shelf) =>
            SaveSlotPrefs.SetString(Key(type), JsonUtility.ToJson(shelf));

        private static void Resize(List<EquipmentItem> items, ResourceType type, int count)
        {
            count = Mathf.Max(0, count);
            if (items.Count > count) items.RemoveRange(0, items.Count - count);
            while (items.Count < count) items.Add(EquipmentItem.Standard(type.Id));
        }

        internal static List<EquipmentItem> Items(ResourceType type)
        {
            var shelf = Read(type);
            int count = GlobalResourceManager.Instance.GetResourceAmount(type);
            if (shelf.items.Count != count)
            {
                Resize(shelf.items, type, count);
                Write(type, shelf);
                SaveSlotPrefs.Save();
            }
            return shelf.items;
        }

        internal static void Change(ResourceType type, int before, int after, EquipmentItem exact = null)
        {
            if (before == after || !EquipmentItem.Supported(type?.Id)) return;
            var shelf = Read(type);
            Resize(shelf.items, type, before);
            if (exact?.Valid == true && exact.type == type.Id)
            {
                if (after > before) shelf.items.Add(exact);
                else shelf.items.RemoveAll(item => item.id == exact.id);
            }
            Resize(shelf.items, type, after);
            Write(type, shelf);
        }

        internal static bool Owns(EquipmentItem item) =>
            item?.Valid == true && Items(ResourceCatalog.Find(item.type)).Any(stored => stored.id == item.id);

        internal static bool Armed(MilitaryProfile person) => person != null && person.type != "Human";

        internal static EquipmentItem Worn(MilitaryProfile person, bool armor)
        {
            if (!Armed(person)) return null;
            if (person.weaponItem?.Valid == true)
                return armor ? (person.armorItem?.Valid == true ? person.armorItem : null) : person.weaponItem;
            string type = armor ? MilitaryTrainingView.ArmorFor(ResourceCatalog.Find(person.type))?.Id :
                EquipmentItem.Types.FirstOrDefault(t => EquipmentItem.Unit(t) == person.type);
            var legacy = EquipmentItem.Standard(type);
            if (legacy != null) legacy.id = person.id + "." + type;
            return legacy;
        }

        internal static bool Available(MilitaryProfile person)
        {
            var stock = GlobalResourceManager.Instance;
            if (stock == null) return false;
            if (!Armed(person))
            {
                var trained = MilitaryExperienceService.TrainedResidents();
                int count = CraftProduction.FreeResidents(ResourceCatalog.Find("Human"));
                return person == null ? count > trained.Count : trained.Take(count).Contains(person);
            }
            var unit = ResourceCatalog.Find(person.type);
            return MilitaryExperienceService.GetStored(unit, stock.GetResourceAmount(unit)).Contains(person);
        }

        internal static bool CanEquip(EquipmentItem weapon, EquipmentItem armor, MilitaryProfile person = null)
        {
            if (EquipmentItem.Unit(weapon?.type) == null || !Available(person)) return false;
            string oldWeapon = Worn(person, false)?.id, oldArmor = Worn(person, true)?.id;
            if (weapon.id != oldWeapon && !Owns(weapon)) return false;
            if (armor != null && (!EquipmentItem.IsArmor(armor.type) || armor.id != oldArmor && !Owns(armor))) return false;
            if (Armed(person)) return weapon.id != oldWeapon || armor?.id != oldArmor;
            return BuildingUpgradeService.GarrisonCount(GlobalResourceManager.Instance) < BuildingUpgradeService.Capacity(BuildingUpgradeService.Garrison);
        }

        internal static bool Equip(EquipmentItem weapon, EquipmentItem armor, MilitaryProfile person = null)
        {
            if (!CanEquip(weapon, armor, person)) return false;
            using var batch = SaveSlotPrefs.Batch();
            var stock = GlobalResourceManager.Instance;
            var unit = ResourceCatalog.Find(EquipmentItem.Unit(weapon.type));
            var source = ResourceCatalog.Find(person?.type ?? "Human");
            int existing = stock.GetResourceAmount(unit);
            MilitaryExperienceService.GetStored(unit, existing);
            var oldWeapon = Worn(person, false);
            var oldArmor = Worn(person, true);
            bool changeWeapon = oldWeapon?.id != weapon.id;
            bool changeArmor = oldArmor?.id != armor?.id;
            var originalWeapon = person?.weaponItem;
            var originalArmor = person?.armorItem;
            var recruit = person ?? MilitaryExperienceService.CreateRecruit(unit, RecruitTraining.Level("barracks"), weapon, armor);
            if (person != null) MilitaryExperienceService.ChangeRole(person, unit.Id, weapon, armor);
            bool armed = false;
            try
            {
                armed = stock.TryExchangeResources(source, 1, ResourceCatalog.Find(weapon.type), changeWeapon ? 1 : 0,
                    unit, 1, armor != null ? ResourceCatalog.Find(armor.type) : null, changeArmor && armor != null ? 1 : 0,
                    weapon, armor, immediateOutput: true);
            }
            finally
            {
                if (!armed && person == null) MilitaryExperienceService.Remove(recruit);
                if (!armed && person != null) MilitaryExperienceService.ChangeRole(person, source.Id, originalWeapon, originalArmor);
            }
            if (!armed) return false;
            if (changeWeapon && oldWeapon != null) stock.AddResource(ResourceCatalog.Find(oldWeapon.type), 1, oldWeapon);
            if (changeArmor && oldArmor != null) stock.AddResource(ResourceCatalog.Find(oldArmor.type), 1, oldArmor);
            if (unit.Id == "Spearman" && stock.GetResourceAmount(unit) >= 2) RequiredTutorialProgress.Record("hired");
            GameAudioController.PlayUI(GameAudioCue.RecruitWarrior, .7f);
            return true;
        }
    }
}
