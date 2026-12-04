using GameFoundation.Saves;

namespace GameFoundation.Quests
{
    public static class QuestProgress
    {
        public static event System.Action Changed;
        public static void NotifyChanged() => Changed?.Invoke();
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Changed = null;
        private static string Key(QuestDefinition quest) => "foundation.quest." + quest.id + ".completed";
        private static int Today => GameFoundation.MetaProgression.DayCycleService.Instance != null ? GameFoundation.MetaProgression.DayCycleService.Instance.Day : 1;
        public static bool IsFailed(QuestDefinition quest) => quest != null && SaveSlotPrefs.GetInt("foundation.quest." + quest.id + ".failed", 0) == 1;
        public static int DeadlineDay(QuestDefinition quest) => SaveSlotPrefs.GetInt("foundation.quest." + quest.id + ".deadline", 0);
        public static int DaysRemaining(QuestDefinition quest) => UnityEngine.Mathf.Max(0, DeadlineDay(quest) - Today);
        public static bool IsReadyToClaim(QuestDefinition quest, GlobalResourceManager resources) => !PlaytestSettings.TutorialsAndQuestsDisabled && quest != null && resources != null &&
            IsAccepted(quest) && !IsClaimed(quest) && !IsFailed(quest) &&
            (quest.deadlineDays == 0 || DaysRemaining(quest) > 0) &&
            (quest.consumeRequirementsOnClaim ? quest.HasRequiredStock(resources.GetResourceAmount) : IsComplete(quest));
        public static bool IsAccepted(QuestDefinition quest) => quest != null &&
            (IsComplete(quest) || IsClaimed(quest) || SaveSlotPrefs.GetInt("foundation.quest." + quest.id + ".accepted", 0) == 1);
        public static bool Accept(QuestDefinition quest)
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled) return false;
            if (quest == null || string.IsNullOrWhiteSpace(quest.id) || IsAccepted(quest)) return false;
            using var batch = SaveSlotPrefs.Batch();
            SaveSlotPrefs.SetInt("foundation.quest." + quest.id + ".accepted", 1);
            quest.StartHints();
            if (GameFoundation.Base.FirstExpeditionRecovery.IsRecovery(quest) || GameFoundation.Base.ResidentRecovery.IsRecovery(quest)) SaveSlotPrefs.SetInt(Key(quest), 1);
            if (quest.deadlineDays > 0) SaveSlotPrefs.SetInt("foundation.quest." + quest.id + ".deadline", Today + quest.deadlineDays);
            SaveSlotPrefs.Save();
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.QuestAccept, .8f);
            Changed?.Invoke();
            return true;
        }
        public static bool IsComplete(QuestDefinition quest) => quest != null &&
            !string.IsNullOrWhiteSpace(quest.id) && SaveSlotPrefs.GetInt(Key(quest), 0) != 0;

        public static bool IsClaimed(QuestDefinition quest) => quest != null && !string.IsNullOrWhiteSpace(quest.id) &&
            SaveSlotPrefs.GetInt("foundation.quest." + quest.id + ".claimed", 0) == 1;

        public static bool NightAfterClaimPassed(QuestDefinition quest)
        {
            if (!IsClaimed(quest)) return false;
            string dayKey = "foundation.quest." + quest.id + ".claimedDay";
            // Older saves did not record this date: start their one-night wait on first observation.
            if (!SaveSlotPrefs.HasKey(dayKey))
            {
                SaveSlotPrefs.SetInt(dayKey, Today);
                SaveSlotPrefs.Save();
            }
            return Today > SaveSlotPrefs.GetInt(dayKey, Today);
        }
        public static bool TryClaim(QuestDefinition quest, GlobalResourceManager resources)
        {
            if (RoyalTributeService.IsRoyal(quest)) return false;
            if (!IsReadyToClaim(quest, resources)) return false;
            var costs = new System.Collections.Generic.Dictionary<ResourceType, long>();
            if (quest.consumeRequirementsOnClaim)
                foreach (var goal in quest.requirements)
                {
                    if (goal.resource == null || !string.IsNullOrEmpty(goal.buildingId)) return false;
                    costs.TryGetValue(goal.resource, out long total); costs[goal.resource] = total + goal.amount;
                }
            foreach (var cost in costs) if (cost.Value > resources.GetResourceAmount(cost.Key)) return false;
            var rewards = new System.Collections.Generic.Dictionary<ResourceType, long>();
            foreach (var reward in quest.resourceRewards)
            {
                if (reward == null || reward.resource == null || reward.amount <= 0) return false;
                rewards.TryGetValue(reward.resource, out long total);
                rewards[reward.resource] = total + reward.amount;
            }
            foreach (var reward in rewards)
            {
                costs.TryGetValue(reward.Key, out long expense);
                if (reward.Value + resources.GetResourceAmount(reward.Key) - expense > int.MaxValue) return false;
            }
            foreach (var unlock in quest.unlockRewards)
                if (unlock == null || string.IsNullOrWhiteSpace(unlock.id)) return false;
            using (SaveSlotPrefs.Batch())
            using (GameFoundation.UI.GameNotifications.BeginAction())
            {
                // Set before resource events to reject synchronous duplicate claims.
                SaveSlotPrefs.SetInt("foundation.quest." + quest.id + ".claimed", 1);
                SaveSlotPrefs.SetInt("foundation.quest." + quest.id + ".claimedDay", Today);
                if (quest.consumeRequirementsOnClaim)
                {
                    SaveSlotPrefs.SetInt(Key(quest), 1);
                    foreach (var cost in costs) resources.TrySpendResource(cost.Key, (int)cost.Value);
                }
                GameFoundation.Base.ResidentRecovery.RecordClaim(quest);
                foreach (var reward in rewards) resources.AddResource(reward.Key, (int)reward.Value);
                foreach (var unlock in quest.unlockRewards) ContentUnlocks.Grant(unlock);
                SaveSlotPrefs.Save();
                GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Награда получена: ") + quest.title, GameFoundation.UI.NotificationKind.Positive);
            }
            ContentUnlocks.NotifyChanged();
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.QuestReward, .8f);
            Changed?.Invoke();
            return true;
        }

        public static bool TryComplete(QuestDefinition quest, GlobalResourceManager resources)
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled) return false;
            if (quest == null || resources == null || string.IsNullOrWhiteSpace(quest.id) ||
                !IsAccepted(quest) || IsComplete(quest) || !quest.HasRequiredStock(resources.GetResourceAmount)) return false;
            if (IsFailed(quest) || quest.consumeRequirementsOnClaim) return false;
            if ((quest.id is "first_reconnaissance" or "build_blacksmith") &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Base") return false;
            SaveSlotPrefs.SetInt(Key(quest), 1);
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.QuestComplete, .75f);
            if (quest.unlockRewardsOnCompletion)
                foreach (var unlock in quest.unlockRewards)
                    if (unlock != null && !string.IsNullOrWhiteSpace(unlock.id)) ContentUnlocks.Grant(unlock);
            SaveSlotPrefs.Save();
            if (quest.unlockRewardsOnCompletion) ContentUnlocks.NotifyChanged();
            Changed?.Invoke();
            return true;
        }

        public static bool TryFail(QuestDefinition quest, GlobalResourceManager resources)
        {
            if (RoyalTributeService.IsRoyal(quest)) return false;
            if (PlaytestSettings.TutorialsAndQuestsDisabled) return false;
            if (quest == null || resources == null || quest.deadlineDays <= 0 || !IsAccepted(quest) || IsClaimed(quest) || IsFailed(quest) || DaysRemaining(quest) > 0) return false;
            using (SaveSlotPrefs.Batch())
            using (GameFoundation.UI.GameNotifications.BeginAction())
            {
                // Persist the terminal state first: resource callbacks cannot apply the penalty twice.
                SaveSlotPrefs.SetInt("foundation.quest." + quest.id + ".failed", 1);
                if (quest.confiscateResourcesOnFailure)
                    foreach (var resource in resources.GetAllResourcesData().Keys)
                        if (quest.CanConfiscate(resource)) resources.SetResourceAmount(resource, 0);
                if (quest.penaltyResource != null && quest.penaltyAmount > 0) resources.AddResource(quest.penaltyResource, -quest.penaltyAmount);
                SaveSlotPrefs.Save();
                GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Провалено: ") + quest.title + (quest.confiscateResourcesOnFailure ? GameFoundation.Localization.GameText.Get(". Припасы конфискованы.") : ""), GameFoundation.UI.NotificationKind.Negative);
            }
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.UiDenied, .9f);
            Changed?.Invoke(); return true;
        }
        public static QuestDefinition Current(QuestCatalog catalog, bool parallel = false, bool ringTutorial = false)
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled) return null;
            if (catalog == null || catalog.quests == null) return null;
            if (ringTutorial)
            {
                foreach (var quest in catalog.quests)
                    if (quest?.id == "first_weapon_enhancement" && IsAccepted(quest) && !IsClaimed(quest) && !IsFailed(quest)) return quest;
                return null;
            }
            foreach (var quest in catalog.quests)
                if (quest != null && quest.id != "first_weapon_enhancement" && quest.opportunisticTutorial && quest.parallelQuest == parallel && IsAccepted(quest) && !IsClaimed(quest) && !IsFailed(quest)) return quest;
            foreach (var quest in catalog.quests)
            {
                if (quest == null || quest.id == "first_weapon_enhancement" || RoyalTributeService.IsRoyal(quest) || quest.opportunisticTutorial || quest.parallelQuest != parallel || IsFailed(quest)) continue;
                if (IsAccepted(quest) && !IsClaimed(quest)) return quest;
            }
            return null;
        }
    }
}
