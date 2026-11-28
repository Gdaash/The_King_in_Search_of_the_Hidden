using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Saves;
using GameFoundation.MetaProgression;
using UnityEngine;
namespace GameFoundation.Base
{
    public static class ForestForagingService
    {
        private const string Key = "foundation.forestForaging";
        [Serializable] public sealed class Loss { public string type; public int amount; }
        [Serializable] public sealed class Result
        {
            public int day, sent, survived, dead, food, humanDeaths, swordsmanDeaths, archerDeaths, spearmanDeaths, slingerDeaths;
            public List<Loss> losses;
            public long readyTicks;
            public bool completed;
        }
        private static string cachedJson;
        private static Result cachedResult;
        public static Result Current
        {
            get
            {
                string json = SaveSlotPrefs.GetString(Key, "{}");
                if (cachedResult == null || json != cachedJson)
                {
                    cachedJson = json;
                    cachedResult = JsonUtility.FromJson<Result>(json) ?? new Result();
                }
                return cachedResult;
            }
        }
        public static bool IsPending { get { var r = Current; return r.sent > 0 && !r.completed; } }
        public static float Remaining { get { var r = Current; return Mathf.Max(0, (float)((r.readyTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)); } }
        public static bool UsedToday => Current.sent > 0 && Current.day == DayCycleService.Instance?.Day;
        public static bool CanStart(ForestForagingSettings settings)
        {
            var day = DayCycleService.Instance;
            return settings != null && settings.food != null && day != null && GlobalResourceManager.Instance != null &&
                !UsedToday && !IsPending && day.GetFoodForecast().Starving > 0;
        }
        public static bool TryStart(ForestForagingSettings settings)
        {
            if (!CanStart(settings)) return false;
            GameFoundation.UI.BaseResourceFeedback.RecoverDeliveries();
            var day = DayCycleService.Instance;
            int hungry = day.GetFoodForecast().Starving;
            if (hungry == 0) return false;
            var stock = GlobalResourceManager.Instance;
            var party = ResourceCatalog.All.Where(t => t.isHumanResource || t.isMilitaryUnit)
                .Select(t => (type: t, count: stock.GetResourceAmount(t))).Where(p => p.count > 0).ToList();
            int available = party.Sum(p => p.count);
            var result = new Result { day = day.Day, sent = Mathf.Min(hungry, available), losses = new List<Loss>(),
                readyTicks = DateTime.UtcNow.AddSeconds(Mathf.Max(.1f, settings.duration)).Ticks };
            if (result.sent == 0) return false;
            for (int i = 0; i < result.sent; i++)
            {
                int pick = UnityEngine.Random.Range(0, available--);
                int index = 0;
                while (pick >= party[index].count)
                {
                    pick -= party[index].count;
                    index++;
                }
                var person = party[index];
                party[index] = (person.type, person.count - 1);
                if (UnityEngine.Random.value < settings.survivalChance)
                {
                    result.survived++;
                    int min = Mathf.Max(0, settings.minimumFood);
                    result.food += UnityEngine.Random.Range(min, Mathf.Max(min, settings.maximumFood) + 1);
                }
                else
                {
                    result.dead++;
                    var loss = result.losses.Find(item => item.type == person.type.Id);
                    if (loss == null) result.losses.Add(new Loss { type = person.type.Id, amount = 1 });
                    else loss.amount++;
                }
            }
            using var batch = SaveSlotPrefs.Batch();
            // Reserve the daily attempt before resource callbacks can re-enter.
            SaveSlotPrefs.SetString(Key, JsonUtility.ToJson(result));

            SaveSlotPrefs.Save();
            ForagingInputLock.SetLocked(true);
            return true;
        }
        public static bool CompleteIfReady(ForestForagingSettings settings)
        {
            var result = Current;
            if (settings == null || result.sent == 0 || result.completed || Remaining > 0 || GlobalResourceManager.Instance == null) return false;
            using var batch = SaveSlotPrefs.Batch();
            using var notification = GameFoundation.UI.GameNotifications.BeginAction();
            // All mutations, the ledger and the result are committed in one save envelope.
            result.completed = true;
            SaveSlotPrefs.SetString(Key, JsonUtility.ToJson(result));
            var resources = GlobalResourceManager.Instance;
            using var quiet = GameFoundation.UI.BaseResourceFeedback.At(null, true);
            void Remove(string id, int count)
            {
                if (count <= 0 || ResourceCatalog.Find(id) is not ResourceType type) return;
                if (!resources.TrySpendResource(type, count)) return;
                if (type.isMilitaryUnit)
                    for (int i = 0; i < count; i++) MilitaryExperienceService.RemoveStored(type);
            }
            foreach (var loss in result.losses ?? new List<Loss>()) Remove(loss.type, loss.amount);
            // Pending trips saved before losses were stored by resource ID.
            Remove("Human", result.humanDeaths);
            Remove("Swordsman", result.swordsmanDeaths);
            Remove("Archer", result.archerDeaths);
            Remove("Spearman", result.spearmanDeaths);
            Remove("Slinger", result.slingerDeaths);
            if (result.food > 0) resources.AddResource(settings.food, result.food);
            SaveSlotPrefs.Save();
            ForagingInputLock.SetLocked(false);
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Format("Поиски еды: выжило {0}, погибло {1}", result.survived, result.dead));
            return true;
        }
    }
}
