using GameFoundation.Saves;
using GameFoundation.Localization;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GameFoundation.Quests
{
    /// <summary>The recurring royal levy and cart assistance surcharge belong to the current save slot.</summary>
    public static class RoyalTributeService
    {
        public const string QuestId = "royal_magic_tribute";
        private const string IndependentDeadlineKey = "foundation.royal.independentDeadline";
        public const string CartDebtKey = "foundation.royal.cartDebt";
        public const string ResidentDebtKey = "foundation.royal.residentDebt";
        public static int ResidentDebt => Mathf.Max(0, SaveSlotPrefs.GetInt(ResidentDebtKey, 0));
        public const string ResidentDebtTemplate = "И ещё {0} единиц магической руды за предоставленных вам жителей.";
        public const string ChangesKey = "foundation.royal.noticeChanges";
        [System.Serializable] private sealed class Delta { public string id; public int amount; }
        [System.Serializable] private sealed class Changes { public List<Delta> items = new(); }
        public static List<QuestDefinition.ResourceReward> NoticeChanges()
        {
            string json = SaveSlotPrefs.GetString(ChangesKey, "");
            var result = new List<QuestDefinition.ResourceReward>(); if (string.IsNullOrEmpty(json)) return result;
            var data = JsonUtility.FromJson<Changes>(json);
            var types = Resources.LoadAll<ResourceType>("ResourceTypes");
            foreach(var delta in data.items)
            {
                var resource = types.FirstOrDefault(r=>r.Id==delta.id);
                if(resource!=null&&delta.amount!=0)result.Add(new QuestDefinition.ResourceReward{resource=resource,amount=delta.amount});
            }
            return result;
        }
        public const string NoticeKey = "foundation.royal.notice";
        public static int CartDebt => Mathf.Max(0, SaveSlotPrefs.GetInt(CartDebtKey, 0));
        internal static event System.Action<int, RectTransform> AidDebtAdded;
        internal static void AddAidDebt(int people, int carts, RectTransform source)
        {
            if (people > 0) SaveSlotPrefs.SetInt(ResidentDebtKey, ResidentDebt + people);
            if (carts > 0) SaveSlotPrefs.SetInt(CartDebtKey, CartDebt + carts);
            if (people + carts > 0) AidDebtAdded?.Invoke(people + carts, source);
        }
        public static bool IsRoyal(QuestDefinition quest) => quest != null && quest.id == QuestId;
        // A test run can owe tribute before its story quest exists. Keep its clock out of the quest chain.
        internal static int Deadline(QuestDefinition quest) => QuestProgress.IsAccepted(quest)
            ? QuestProgress.DeadlineDay(quest)
            : PlaytestSettings.TutorialsAndQuestsDisabled ? SaveSlotPrefs.GetInt(IndependentDeadlineKey) : 0;
        public static int Required(QuestDefinition quest, QuestDefinition.Requirement goal) => goal.amount +
            (IsRoyal(quest) && quest.requirements.Count > 0 && quest.requirements[0] == goal ? CartDebt + ResidentDebt : 0);
        public const string DebtLineTemplate = "И ещё {0} единиц магической руды за предоставленные вам телеги. Королевская помощь тоже подлежит учёту.";
        public static string DebtLine => GameText.Format(DebtLineTemplate, CartDebt);
        public static string Description(QuestDefinition quest) => GameText.Get(quest.description) + (IsRoyal(quest) && CartDebt > 0 ? "\n\n" + DebtLine : "") + (IsRoyal(quest) && ResidentDebt > 0 ? "\n\n" + GameText.Format(ResidentDebtTemplate, ResidentDebt) : "");
        public static void Process(QuestCatalog catalog, GlobalResourceManager resources)
        {
            if (catalog == null || resources == null) return;
            bool questsOff = PlaytestSettings.TutorialsAndQuestsDisabled;
            if (questsOff && (GameFoundation.MetaProgression.DayCycleService.Instance == null ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Base")) return;
            foreach (var quest in catalog.quests)
            {
                if (!IsRoyal(quest)) continue;
                bool independent = !QuestProgress.IsAccepted(quest);
                if (independent && !questsOff) continue;
                int today = GameFoundation.MetaProgression.DayCycleService.Instance?.Day ?? 1;
                int period = Mathf.Max(1, quest.deadlineDays);
                int deadline = Deadline(quest);
                // Migrate old terminal quests into the recurring levy without charging them twice.
                if (deadline <= 0 || !independent && (QuestProgress.IsClaimed(quest) || QuestProgress.IsFailed(quest)))
                {
                    int firstDeadline = independent ? today + period - (today - 1) % period : today + period;
                    Restart(quest, firstDeadline, independent);
                    QuestProgress.NotifyChanged();
                    return;
                }
                if (deadline > today) continue;
                var before = questsOff ? null : new Dictionary<ResourceType,int>(resources.GetAllResourcesData());
                bool paid = quest.HasRequiredStock(resources.GetResourceAmount);
                int due = quest.requirements.Count > 0 ? Required(quest, quest.requirements[0]) : 30;
                using (SaveSlotPrefs.Batch())
                using (GameFoundation.UI.GameNotifications.BeginAction())
                {
                    // Renew before emitting resource changes: no callback can settle this period twice.
                    int nextDeadline = independent ? today + period - (today - deadline) % period : today + period;
                    Restart(quest, nextDeadline, independent);
                    SaveSlotPrefs.SetInt(CartDebtKey, 0);
                    SaveSlotPrefs.SetInt(ResidentDebtKey, 0);
                    if (paid)
                    {
                        foreach (var goal in quest.requirements)
                        {
                            if (goal != quest.requirements[0]) { resources.TrySpendResource(goal.resource, goal.amount); continue; }
                            // The story replays the payment after the scribe speaks. In questless play it flies at collection.
                            var counter = questsOff ? DayTributeHud.FindCounter(goal.resource) : null;
                            using (GameFoundation.UI.BaseResourceFeedback.At(counter != null ? counter.rectTransform : null, counter == null))
                                resources.TrySpendResource(goal.resource, due);
                        }
                        foreach (var reward in quest.resourceRewards) resources.AddResource(reward.resource, reward.amount);
                    }
                    else
                    {
                        if (quest.confiscateResourcesOnFailure)
                            foreach (var resource in resources.GetAllResourcesData().Keys)
                                if (quest.CanConfiscate(resource)) resources.SetResourceAmount(resource, 0);
                        if (quest.penaltyResource != null && quest.penaltyAmount > 0) resources.AddResource(quest.penaltyResource, -quest.penaltyAmount);
                    }
                    if (!questsOff)
                    {
                        var changes = new Changes();
                        foreach(var resource in before.Keys.Union(resources.GetAllResourcesData().Keys))
                        {
                            before.TryGetValue(resource,out int previous);
                            int delta = resources.GetResourceAmount(resource)-previous;
                            if(delta!=0)changes.items.Add(new Delta{id=resource.Id,amount=delta});
                        }
                        SaveSlotPrefs.SetString(ChangesKey,JsonUtility.ToJson(changes));
                        SaveSlotPrefs.SetString(NoticeKey, paid ? "paid:" + due : "failed:" + due);
                    }
                    SaveSlotPrefs.Save();
                }
                QuestProgress.NotifyChanged();
            }
        }
        private static void Restart(QuestDefinition quest, int deadline, bool independent)
        {
            if (independent)
            {
                SaveSlotPrefs.SetInt(IndependentDeadlineKey, deadline);
                SaveSlotPrefs.Save();
                return;
            }
            string prefix = "foundation.quest." + quest.id + ".";
            SaveSlotPrefs.SetInt(prefix + "accepted", 1);
            SaveSlotPrefs.SetInt(prefix + "completed", 0);
            SaveSlotPrefs.SetInt(prefix + "claimed", 0);
            SaveSlotPrefs.SetInt(prefix + "failed", 0);
            SaveSlotPrefs.SetInt(prefix + "deadline", deadline);
            SaveSlotPrefs.Save();
        }
    }
}
