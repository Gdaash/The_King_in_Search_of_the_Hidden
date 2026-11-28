using System;
using System.Collections.Generic;
using GameFoundation.Localization;
using UnityEngine;

namespace GameFoundation.Quests
{
    internal static class RequiredTutorialLessons
    {
        private static readonly Queue<string> pending = new();
        private static bool explaining;
        internal static void Queue(string id)
        {
            if (PlaytestSettings.TutorialsAndQuestsDisabled) return;
            if (!RequiredTutorialProgress.Done("seen."+id) && !pending.Contains(id)) { pending.Enqueue(id); GameFoundation.Saves.SaveSlotPrefs.SetInt("foundation.tutorial.required.pending."+id,1); GameFoundation.Saves.SaveSlotPrefs.Save(); }
        }
        internal static void Tick()
        {
            if (pending.Count == 0)
                foreach (var entry in TutorialCatalog.Steps)
                {
                    const string prefix = "lesson.";
                    if (entry?.id == null || !entry.id.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string lesson = entry.id.Substring(prefix.Length);
                    if (GameFoundation.Saves.SaveSlotPrefs.GetInt("foundation.tutorial.required.pending." + lesson) != 0 &&
                        !RequiredTutorialProgress.Done("seen." + lesson)) pending.Enqueue(lesson);
                }
            if (pending.Count > 0 && TryExplain(pending.Peek())) pending.Dequeue();
        }
        internal static bool TryExplain(string id)
        {
            if (explaining || PlaytestSettings.TutorialsAndQuestsDisabled) return false;
            if (RequiredTutorialProgress.Done("seen."+id)) return true;
            var entry = TutorialCatalog.Find("lesson."+id);
            if (entry == null || !entry.Available) return false;
            string text = entry.Text;
            if (id == "ring.upgrade") text = GameFoundation.Base.EntityBalance.RingGrowthText(text);
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Base")
            {
                var dialogue=UnityEngine.Object.FindAnyObjectByType<QuestDialogueView>(FindObjectsInactive.Include);
                if (dialogue == null || dialogue.HasPendingReward) return false;
                explaining=true;
                bool opened=dialogue.TryShowMessage("Стайк Пью",new[]{text},()=> { RequiredTutorialProgress.Record("seen."+id); explaining=false; },allowOverPopups:true);
                if (!opened) explaining=false;
                return opened;
            }
            return false;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() {pending.Clear();explaining=false;}
        internal static void SceneChanged() {explaining=false;pending.Clear();}
    }
}
