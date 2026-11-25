using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Localization;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    internal static class ExpeditionContracts
    {
        internal static event Action Changed;
        private const string Key = "foundation.expedition.contracts";
        [Serializable] internal sealed class Offer
        {
            public string kind, resource, bonus, location;
            public int target, ore, dust, bonusCount;
            public string Description
            {
                get
                {
                    string resourceName = ResourceCatalog.Find(resource)?.DisplayName;
                    return kind switch
                    {
                        "hex" => GameText.Format("Открыть гексы: {0}", target),
                        "safe" => GameText.Format("Открыть гексы без гибели жителей: {0}", target),
                        "kill" => GameText.Format("Победить семиногов: {0}", target),
                        "deliver" => GameText.Format("Доставить в портал: {0} ×{1}", resourceName, target),
                        "scout" => GameText.Format("Доставить с отмеченного гекса: {0} ×{1}", resourceName, target),
                        "wave" => GameText.Format("Завершить волну на тревоге {0} или выше", target),
                        "army" => GameText.Format("Завершить волну на тревоге {0} без оружия башни", target),
                        "dust" => GameText.Format("Распылить цветные кристаллы: {0}", target),
                        "cart" => GameText.Format("Вернуть брошенные телеги: {0}", target),
                        _ => ""
                    };
                }
            }
            public IEnumerable<(Sprite icon, int amount)> Rewards()
            {
                yield return (ResourceCatalog.Find("MagicOre")?.resourceIcon, ore);
                yield return (Resources.Load<Sprite>("UI/Crystal Dust"), dust);
                if (bonusCount > 0) yield return (ResourceCatalog.Find(bonus)?.resourceIcon, bonusCount);
            }
        }

        [Serializable] private sealed class State
        {
            public int day, selected = -1, progress, wave;
            public bool underway, fired, settled, success;
            public List<Offer> offers = new();
            public List<Offer> rewards = new();
        }

        private static State Read() => JsonUtility.FromJson<State>(SaveSlotPrefs.GetString(Key, "{}")) ?? new State();
        private static void Write(State state)
        {
            SaveSlotPrefs.SetString(Key, JsonUtility.ToJson(state));
            SaveSlotPrefs.Save();
            Changed?.Invoke();
        }

        private static State Today()
        {
            var state = Read();
            var calendar = DayCycleService.Instance;
            if (calendar == null || state.day == calendar.Day || Reconnaissance.Level == 0) return state;
            state = new State { day = calendar.Day, rewards = state.rewards, offers = Generate(calendar.Day) };
            Write(state);
            return state;
        }

        public static IReadOnlyList<Offer> Offers => Today().offers;
        public static int SelectedIndex => Today().selected;
        public static bool Locked => DayCycleService.Instance?.EnteredToday == true;
        public static Offer Selected => GetSelected(Today());
        public static Offer PendingReward => Today().rewards.FirstOrDefault();
        private static Offer GetSelected(State state) =>
            state.selected >= 0 && state.selected < state.offers.Count ? state.offers[state.selected] : null;

        public static bool Select(int index)
        {
            var state = Today();
            if (Locked || Reconnaissance.Level == 0 || index < 0 || index >= state.offers.Count) return false;
            state.selected = index;
            Write(state);
            return true;
        }

        public static void Begin(string location)
        {
            var state = Today();
            var offer = GetSelected(state);
            state.underway = Compatible(offer, location);
            if (!state.underway) state.selected = -1;
            Write(state);
        }

        internal static bool Compatible(Offer offer, string location) => offer != null &&
            (string.IsNullOrEmpty(offer.location) || offer.location == location) &&
            !(ExpeditionLocationRules.NoCrystals(location) && (offer.kind is "dust" or "army")) &&
            !(ExpeditionLocationRules.NoTroops(location) && offer.kind == "army");

        public static void Record(string kind, string resource = null, int count = 1)
        {
            var state = Read();
            if (!state.underway) return;
            var offer = GetSelected(state);
            if (offer == null) return;
            if (kind == "shot" && offer.kind == "army" && !state.fired) state.fired = true;
            else if (kind == "wave" && (offer.kind == "wave" || offer.kind == "army"))
                state.wave = Mathf.Max(state.wave, count);
            else if ((offer.kind == kind || (offer.kind == "safe" && kind == "hex")) &&
                     (offer.resource == null || offer.resource == "" || ResourceCatalog.Matches(offer.resource, resource)))
                state.progress = Mathf.Min(offer.target, state.progress + count);
            else return;
            Write(state);
        }

        public static void Settle(bool returned = true)
        {
            var state = Read();
            if (!state.underway) return;
            var offer = GetSelected(state);
            state.success = returned && (offer.kind switch
            {
                "wave" => state.wave >= offer.target,
                "army" => state.wave >= offer.target && !state.fired,
                "safe" => state.progress >= offer.target && !WorldCasualties.Dead.Any(loss => !loss.Key.isMilitaryUnit)
                    && !WorldCasualties.Missing.Any(loss => !loss.Key.isMilitaryUnit),
                _ => state.progress >= offer.target
            });
            state.underway = false;
            state.settled = true;
            if (state.success) state.rewards.Add(offer);
            Write(state);
        }

        public static string ProgressText => DescribeProgress(includeCondition: true);
        public static string ResultText => DescribeProgress(includeCondition: false);
        private static string DescribeProgress(bool includeCondition)
        {
            var state = Read();
            var offer = GetSelected(state);
            if (offer == null || (!state.underway && !state.settled)) return "";
            string progress = state.settled ? GameText.Get(state.success ? "Задание выполнено" : "Задание не выполнено") :
                state.fired ? GameText.Get("Условие нарушено") :
                $"{(offer.kind is "wave" or "army" ? state.wave : state.progress)} / {offer.target}";
            int count = offer.kind is "wave" or "army" ? state.wave : state.progress;
            return includeCondition ? offer.Description + "\n" + progress : $"{progress} · {count} / {offer.target}";
        }

        public static bool Claim()
        {
            var state = Today();
            var resources = GlobalResourceManager.Instance;
            var reward = state.rewards.FirstOrDefault();
            if (resources == null || reward == null || ResourceCatalog.Find("MagicOre") == null || (reward.bonusCount > 0 && ResourceCatalog.Find(reward.bonus) == null)) return false;
            using var batch = SaveSlotPrefs.Batch();
            state.rewards.RemoveAt(0);
            Write(state);
            resources.AddResource(ResourceCatalog.Find("MagicOre"), reward.ore);
            WeaponRingDiagram.AddDust(reward.dust);
            if (reward.bonusCount > 0) resources.AddResource(ResourceCatalog.Find(reward.bonus), reward.bonusCount);
            return true;
        }

        private static List<Offer> Generate(int day)
        {
            var random = new System.Random(unchecked(day * 397 ^ SaveSlotPrefs.SelectedSlot));
            var locations = DayCycleService.GetPortalLocations().Where(PortalProgression.IsUnlocked)
                .Where(location => !PortalProgression.DemoRestrictionsEnabled || location.LocationId == "forest").ToArray();
            var available = new List<(string kind, string resource, string location, int[] targets, int[] points)>();
            void Add(string kind, string resource, string location, int[] targets, int[] points) =>
                available.Add((kind, resource, location, targets, points));

            var settings = GameFoundation.Base.EntityBalance.Contracts;
            int[] Values(Vector3Int v) => new[] {v.x, v.y, v.z};
            if (settings != null)
            {
                int army = ResourceCatalog.All.Where(r => r.isMilitaryUnit).Sum(r => GlobalResourceManager.Instance?.GetResourceAmount(r) ?? 0);
                foreach (var template in settings.templates.Where(t => day >= t.firstDay && army >= t.minimumArmy))
                    Add(template.kind, template.resource, template.location, Values(template.targets), Values(template.points));
            }
            else
            {
            Add("hex", null, null, new[] { 12, 18, 30 }, new[] { 35, 55, 100 });
            Add("safe", null, null, new[] { 12, 18, 24 }, new[] { 50, 75, 105 });
            Add("kill", "Octopus", "forest", new[] { 15, 25, 40 }, new[] { 35, 55, 85 });
            Add("wave", null, null, new[] { 2, 3, 4 }, new[] { 40, 65, 90 });
            if (ResourceCatalog.All.Where(r => r.isMilitaryUnit).Sum(r => GlobalResourceManager.Instance?.GetResourceAmount(r) ?? 0) >= 6)
                Add("army", null, null, new[] { 2, 3, 4 }, new[] { 60, 90, 130 });
            if (day > 2) Add("dust", null, null, new[] { 1, 2, 3 }, new[] { 35, 60, 95 });
            Add("deliver", "Wood", "forest", new[] { 10, 15, 20 }, new[] { 30, 40, 55 });
            Add("deliver", "Berry", "forest", new[] { 6, 10, 16 }, new[] { 30, 45, 70 });
            Add("scout", "MagicOre", "forest", new[] { 1, 1, 1 }, new[] { 30, 30, 30 });
            }
            foreach (var location in locations.Where(l => l.LocationId != "forest"))
            foreach (var hint in location.Resources.Where(h => h?.resource != null && h.abundanceKey != "base.portal.abundance.absent"))
            {
                if (hint.resource.Id == "Cart")
                    Add("cart", null, location.LocationId, Values(settings?.cartTargets ?? new Vector3Int(1,1,2)), Values(settings?.cartPoints ?? new Vector3Int(35,45,60)));
                else if (hint.resource.Id is "Stone" or "SilkWeb" or "Wood")
                    Add("deliver", hint.resource.Id, location.LocationId, Values(settings?.locationDeliveryTargets ?? new Vector3Int(2,4,6)), Values(settings?.locationDeliveryPoints ?? new Vector3Int(35,60,90)));
            }

            var results = new List<Offer>();
            var used = new HashSet<string>();
            for (int i = 0; i < 6; i++)
            {
                int tier = i <= 1 ? 0 : i == 5 ? 2 : 1;
                var options = available.Where(a => !used.Contains(a.kind + a.resource))
                    .Where(a => i != 0 || a.kind is "hex" or "deliver")
                    .Where(a => i != 2 || a.kind is "kill" or "wave" or "army")
                    .Where(a => tier != 2 || a.kind is not ("scout" or "cart")).ToArray();
                // An edited pool must not crash when there are fewer unique eligible tasks.
                if (options.Length == 0) options = available.ToArray();
                if (options.Length == 0) break;
                var candidate = options[random.Next(options.Length)];
                used.Add(candidate.kind + candidate.resource);
                int budget = candidate.points[tier];
                var eligibleExtras = settings != null
                    ? settings.bonuses.Where(e => e.resource != null && (string.IsNullOrEmpty(e.requiredBuilding) || GameFoundation.Base.BuildingUpgradeService.IsBuilt(e.requiredBuilding)))
                        .Select(e => (e.resource.Id, e.value)).ToList()
                    : new List<(string, int)> { ("Wood", 3), ("Coal", 7), ("IronIngot", 16), ("Cart", 30) };
                if (settings == null && GameFoundation.Base.BuildingUpgradeService.IsBuilt("barracks")) eligibleExtras.Add(("Spear", 20));
                var extra = eligibleExtras.Count > 0 ? eligibleExtras[random.Next(eligibleExtras.Count)] : ("", 0);
                bool addExtra = ResourceCatalog.Find(extra.Item1) != null && budget >= extra.Item2 + (settings?.minimumBonusRemainder ?? 22) && random.NextDouble() < (settings?.bonusChance ?? .5f);
                if (addExtra) budget -= extra.Item2;
                int oreValue = Mathf.Max(1, settings?.oreValue ?? 20), dustValue = Mathf.Max(1, settings?.dustValue ?? 2);
                int ore = Mathf.Max(1, (budget - (settings?.reservedDustValue ?? 6)) / oreValue);
                results.Add(new Offer { kind = candidate.kind, target = candidate.targets[tier], resource = candidate.resource,
                    location = candidate.location, ore = ore, dust = Mathf.Max(1, Mathf.RoundToInt((budget - ore * oreValue) / (float)dustValue)),
                    bonus = addExtra ? extra.Item1 : null, bonusCount = addExtra ? 1 : 0 });
            }
            return results;
        }
    }
}
