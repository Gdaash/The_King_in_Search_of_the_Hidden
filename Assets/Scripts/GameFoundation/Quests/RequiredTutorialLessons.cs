using System;
using System.Collections.Generic;
using GameFoundation.Localization;
using UnityEngine;

namespace GameFoundation.Quests
{
    internal static class RequiredTutorialLessons
    {
        [Serializable] internal sealed class Entry { public string id; public string[] texts; }
        [Serializable] internal sealed class Catalog { public string[] languages; public Entry[] entries; }
        private static Catalog catalog;
        private static readonly Queue<string> pending = new();
        private static bool explaining;
        private static Catalog Data => catalog ??= JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("UI/RequiredTutorialTexts").text);
        internal static void Queue(string id)
        {
            if (!RequiredTutorialProgress.Done("seen."+id) && !pending.Contains(id)) { pending.Enqueue(id); GameFoundation.Saves.SaveSlotPrefs.SetInt("foundation.tutorial.required.pending."+id,1); GameFoundation.Saves.SaveSlotPrefs.Save(); }
        }
        internal static void Tick()
        {
            if (pending.Count == 0) foreach (var entry in Data.entries) if (GameFoundation.Saves.SaveSlotPrefs.GetInt("foundation.tutorial.required.pending."+entry.id) != 0 && !RequiredTutorialProgress.Done("seen."+entry.id)) pending.Enqueue(entry.id);
            if (pending.Count > 0 && TryExplain(pending.Peek())) pending.Dequeue();
        }
        internal static bool TryExplain(string id)
        {
            if (explaining || PlaytestSettings.TutorialsAndQuestsDisabled) return false;
            if (RequiredTutorialProgress.Done("seen."+id)) return true;
            var entry = Array.Find(Data.entries,e=>e.id==id);
            if (entry == null) return false;
            string text=GameText.Get(entry.texts[0]);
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
        private static void Reset() {catalog=null;pending.Clear();explaining=false;}
        internal static void SceneChanged() {explaining=false;pending.Clear();}
    }
}
