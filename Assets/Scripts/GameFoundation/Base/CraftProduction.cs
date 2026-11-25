using System;
using System.Collections.Generic;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using GameFoundation.UI;
using UnityEngine;

namespace GameFoundation.Base
{
    internal static class CraftProduction
    {
        internal const int Carpentry = 0, Smithy = 1, Tannery = 2, LeatherShop = 3, CharcoalPit = 4, Bakery = 5, CraftQuarterCount = 5, WorkshopCount = 6;
        private static readonly string[] BuildingIds = { "blacksmith", "craft_smithy", CraftQuarterLayout.Tannery, "craft_leather_shop", CraftQuarterLayout.CharcoalPit, "bakery" };
        private const string SaveKey = "foundation.craft.production";
        internal static event Action Changed;
        private static bool mutating;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            Changed = null;
            mutating = false;
        }

        [Serializable] internal sealed class Order
        {
            public string resource;
            public int amount, days, firstWorkDay;
            public string input, fuel;
            public int price, fuelCost;
        }

        [Serializable] internal sealed class Workshop
        {
            public bool worker;
            public int startedDay;
            public List<Order> orders = new();
        }

        [Serializable] private sealed class State
        {
            public Workshop[] shops = { new(), new(), new(), new(), new(), new() };
        }

        internal static bool Morning => DayCycleService.Instance?.EnteredToday != true;
        internal static int FreeResidents(ResourceType human)
        {
            if (human == null || GlobalResourceManager.Instance == null) return 0;
            return GlobalResourceManager.Instance.GetResourceAmount(human);
        }

        internal static Workshop Read(int shop) => Load().shops[shop];
        private static State Load() => Parse(SaveSlotPrefs.GetString(SaveKey));
        private static State Parse(string json)
        {
            var state = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            state.shops ??= new Workshop[WorkshopCount];
            if (state.shops.Length < WorkshopCount)
                Array.Resize(ref state.shops, WorkshopCount);
            for (int i = 0; i < state.shops.Length; i++) { state.shops[i] ??= new Workshop(); state.shops[i].orders ??= new List<Order>(); }
            var forge = state.shops[Smithy];
            state.shops[CharcoalPit].orders.InsertRange(0, forge.orders.FindAll(order => order.resource == "Coal"));
            forge.orders.RemoveAll(order => order.resource == "Coal");
            var tannery = state.shops[Tannery];
            var leather = state.shops[LeatherShop];
            // Keep historical slot indices stable. Old tannery orders now belong to the leather workshop.
            leather.worker |= tannery.worker;
            leather.startedDay = Mathf.Max(leather.startedDay, tannery.startedDay);
            leather.orders.InsertRange(0, tannery.orders);
            tannery.orders.Clear();
            tannery.worker = false;
            foreach (var workshop in state.shops)
                if (workshop.orders.Count == 0) workshop.worker = false;
            return state;
        }

        internal static int MaximumBatches(ResourceType input, int price, ResourceType output, int quantity,
            ResourceType fuel = null, int fuelCost = 0)
        {
            var stock = GlobalResourceManager.Instance;
            if (stock == null || input == null || output == null || price <= 0 || quantity <= 0 || fuelCost < 0) return 0;
            long mainCost = (long)price + (fuel == input ? fuelCost : 0);
            long available = stock.GetResourceAmount(input) / mainCost;
            if (fuelCost > 0 && fuel != input)
            {
                if (fuel == null) return 0;
                available = Math.Min(available, stock.GetResourceAmount(fuel) / fuelCost);
            }
            available = Math.Min(available, (int.MaxValue - (long)stock.GetResourceAmount(output)) / quantity);
            available = Math.Min(available, int.MaxValue / (long)Math.Max(price, Math.Max(quantity, fuelCost)));
            return (int)Math.Max(0, available);
        }

        internal static bool CanQueue(int shop, ResourceType input, int amount, ResourceType fuel = null, int fuelCost = 0)
        {
            var stock = GlobalResourceManager.Instance;
            if (shop < 0 || shop == Tannery || shop >= CraftQuarterCount || input == null || amount <= 0 || fuelCost < 0 || stock == null ||
                !BuildingUpgradeService.IsBuilt(BuildingIds[shop])) return false;
            long mainCost = (long)amount + (fuel == input ? fuelCost : 0);
            return stock.GetResourceAmount(input) >= mainCost &&
                (fuelCost == 0 || fuel != null && (fuel == input || stock.GetResourceAmount(fuel) >= fuelCost));
        }

        [Serializable] internal sealed class PendingCraft
        {
            public string id, output; public int amount, spoiled, slot; public bool feedbackPlayed;
        }
        [Serializable] private sealed class PendingCrafts { public List<PendingCraft> jobs = new(); }
        private const string PendingKey = "foundation.craft.inflight";
        private static PendingCrafts Pending() => JsonUtility.FromJson<PendingCrafts>(SaveSlotPrefs.GetString(PendingKey, "{}")) ?? new PendingCrafts();
        internal static PendingCraft Begin(int shop, ResourceType input, int price, ResourceType output, int quantity, ResourceType fuel = null, int fuelCost = 0, string recipeId = null)
        {
            if (GameSaveService.WritesSuspended || mutating || output == null || quantity <= 0 || !CanQueue(shop, input, price, fuel, fuelCost)) return null;
            var recipe = EntityBalance.Recipe(recipeId ?? output.Id);
            bool leather = recipe?.rollSuccess ?? (shop == LeatherShop && input.Id == "Hide" && output.Id == "Leather");
            if ((long)GlobalResourceManager.Instance.GetResourceAmount(output) + quantity > int.MaxValue) return null;
            using var batch = SaveSlotPrefs.Batch();
            using var feedback = GameNotifications.BeginAction();
            mutating = true;
            try
            {
                if (!GlobalResourceManager.Instance.TrySpendResource(input, price)) return null;
                if (fuelCost > 0 && !GlobalResourceManager.Instance.TrySpendResource(fuel, fuelCost))
                { GlobalResourceManager.Instance.AddResource(input, price); return null; }
                int produced = quantity;
                if (leather)
                {
                    produced = 0;
                    int chance = recipe != null ? Mathf.Clamp(recipe.baseSuccessPercent +
                        EquipmentUpgrades.PercentPerLevel(recipe.successUpgrade) * EquipmentUpgrades.Level(recipe.successUpgrade), 0, 100) : EquipmentUpgrades.LeatherSuccessPercent;
                    if (chance >= 100 || chance > 0 && UnityEngine.Random.value < chance / 100f) produced = quantity;
                }
                var job = new PendingCraft { id = Guid.NewGuid().ToString("N"), output = output.Id, amount = produced,
                    spoiled = leather && produced == 0 ? price : 0, slot = SaveSlotPrefs.SelectedSlot };
                var pending = Pending(); pending.jobs ??= new List<PendingCraft>(); pending.jobs.Add(job);
                SaveSlotPrefs.SetString(PendingKey, JsonUtility.ToJson(pending));
                return job;
            }
            finally { mutating = false; Changed?.Invoke(); }
        }
        internal static int Ready(PendingCraft job)
        {
            if (job == null || job.slot != SaveSlotPrefs.SelectedSlot || GameSaveService.WritesSuspended) return -1;
            var state = Pending(); var paid = state.jobs?.Find(item => item.id == job.id);
            if (paid == null) return -1;
            if (!paid.feedbackPlayed)
            {
                paid.feedbackPlayed = job.feedbackPlayed = true;
                SaveSlotPrefs.SetString(PendingKey, JsonUtility.ToJson(state)); SaveSlotPrefs.Save();
                GameFoundation.Audio.GameAudioController.PlayUI(paid.amount > 0 ? GameFoundation.Audio.GameAudioCue.ProductionComplete : GameFoundation.Audio.GameAudioCue.UiDenied);
            }
            return paid.amount;
        }
        internal static int Finish(PendingCraft job)
        {
            if (GameSaveService.WritesSuspended || job == null || job.slot != SaveSlotPrefs.SelectedSlot || mutating) return -1;
            var pending = Pending();
            var paid = pending.jobs?.Find(item => item.id == job.id);
            if (paid == null) return -1;
            using var batch = SaveSlotPrefs.Batch();
            using var feedback = GameNotifications.BeginAction();
            mutating = true;
            try
            {
                pending.jobs.Remove(paid); SaveSlotPrefs.SetString(PendingKey, JsonUtility.ToJson(pending));
                if (paid.amount > 0)
                {
                    var resource = ResourceCatalog.Find(paid.output);
                    if (paid.output is "Leather" or "Sling" or "Bow" or "Crossbow") GameFoundation.Quests.RequiredTutorialLessons.Queue("leather");
                    if (paid.output is "Bread" or "Flour") GameFoundation.Quests.RequiredTutorialLessons.Queue("food");
                    GlobalResourceManager.Instance.AddResource(resource, paid.amount);
                    GameFoundation.Quests.RequiredTutorialProgress.Record("crafted");
                    GameNotifications.Post("+" + paid.amount, NotificationKind.Positive, resource.resourceIcon);
                    if (!paid.feedbackPlayed) GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.ProductionComplete);
                }
                if (paid.spoiled > 0) GameNotifications.Post(GameFoundation.Localization.GameText.Format("Шкур испорчено: {0}", paid.spoiled),
                    NotificationKind.Negative, ResourceCatalog.Find("Hide").resourceIcon);
                return paid.amount;
            }
            finally { mutating = false; Changed?.Invoke(); }
        }
        internal static void RecoverPendingCrafts()
        {
            var jobs = Pending().jobs;
            if (jobs != null) foreach (var job in jobs.ToArray()) Finish(job);
        }
        internal static bool Queue(int shop, ResourceType input, int price, ResourceType output, int quantity, int days, ResourceType fuel = null, int fuelCost = 0)
        { var job = Begin(shop, input, price, output, quantity, fuel, fuelCost); return job != null && Finish(job) >= 0; }

        internal static void CompleteLegacyCraftOrders()
        {
            var stock = GlobalResourceManager.Instance;
            if (mutating || stock == null) return;
            var state = Load();
            var rewards = new Dictionary<ResourceType, long>();
            bool changed = false;
            for (int i = 0; i < WorkshopCount; i++)
            {
                var workshop = state.shops[i];
                changed |= workshop.worker || workshop.orders.Count > 0;
                workshop.worker = false;
                foreach (var order in workshop.orders)
                {
                    void Add(ResourceType resource, int amount)
                    {
                        if (resource == null || amount <= 0) return;
                        rewards.TryGetValue(resource, out long previous);
                        rewards[resource] = previous + amount;
                    }
                    var output = ResourceCatalog.Find(order.resource);
                    if (i != Bakery && output != null) Add(output, order.amount);
                    else
                    {
                        // Automatic bakery and archived recipes return prepaid inputs. No resident is created: workers were only reserved.
                        Add(ResourceCatalog.Find(order.input), order.price);
                        Add(ResourceCatalog.Find(order.fuel), order.fuelCost);
                    }
                }
                workshop.orders.Clear();
            }
            if (!changed) return;
            using var batch = SaveSlotPrefs.Batch();
            using var feedback = GameNotifications.BeginAction();
            mutating = true;
            try
            {
                // Clear paid orders before resource events can reenter the migration.
                Save(state);
                foreach (var reward in rewards)
                {
                    long total = stock.GetResourceAmount(reward.Key) + reward.Value;
                    stock.SetResourceAmount(reward.Key, (int)Math.Min(int.MaxValue, total));
                }
            }
            finally { mutating = false; Changed?.Invoke(); }
        }

        private static int CurrentDay => DayCycleService.Instance?.Day ?? 1;
        private static bool AvailableToday(Workshop workshop) =>
            workshop.orders.Count == 0;

        internal static bool Cancel(int shop)
        {
            if (mutating) return false;
            var state = Load();
            var workshop = state.shops[shop];
            if (workshop.orders.Count == 0) return false;
            var stock = GlobalResourceManager.Instance;
            if (stock == null) return false;
            var order = workshop.orders[0];
            using var batch = SaveSlotPrefs.Batch();
            using var feedback = GameNotifications.BeginAction();
            mutating = true;
            try
            {
                workshop.orders.RemoveAt(0);
                workshop.worker = false;
                Save(state);
                if (order.price > 0 && ResourceCatalog.Find(order.input) is ResourceType material)
                    stock.AddResource(material, order.price);
                if (order.fuelCost > 0 && ResourceCatalog.Find(order.fuel) is ResourceType fuel)
                    stock.AddResource(fuel, order.fuelCost);
                return true;
            }
            finally { mutating = false; }
        }

        internal static string StartBlockReason(int shop)
        {
            if (shop < CraftQuarterCount) return null;
            var workshop = Read(shop);
            if (workshop.orders.Count > 0) return GameFoundation.Localization.GameText.Get("Мастерская занята");
            if (!AvailableToday(workshop)) return GameFoundation.Localization.GameText.Get("Сегодня заказ уже запускали");
            return FreeResidents(ResourceCatalog.Find("Human")) == 0
                ? GameFoundation.Localization.GameText.Get("Нет свободных людей для этой работы") : null;
        }

        // HousingDistrict.Produce owns daily food production, once at the next-day transition.
        internal static void AdvanceDay() => CompleteLegacyCraftOrders();
        internal static void ReconcileWorkers() => CompleteLegacyCraftOrders();

        internal static void Reset()
        {
            SaveSlotPrefs.DeleteKey(SaveKey);
            Changed?.Invoke();
        }

        private static void Save(State state)
        {
            SaveSlotPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
            SaveSlotPrefs.Save();
            Changed?.Invoke();
        }
    }
}
