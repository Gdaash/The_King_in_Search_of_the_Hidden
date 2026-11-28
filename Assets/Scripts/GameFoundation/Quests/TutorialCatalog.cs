using System;
using GameFoundation.Localization;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.Quests
{
    [CreateAssetMenu(menuName = "Game/Tutorials/Tutorial catalog")]
    public sealed class TutorialCatalog : ScriptableObject
    {
        [Serializable]
        public class Step
        {
            public string id;
            [TextArea] public string hint;
            public string localizationKey;
            [Tooltip("Дополнительное условие показа стрелки. Пусто – всегда.")]
            public QuestDefinition duringQuest;
            public string requiredMilestone;
            public string hideAfterMilestone;
            [Tooltip("Ноль сохраняет стандартный приоритет кнопки.")]
            public int priority;

            internal bool Available => (duringQuest == null || StartingExpeditionQuests.Active(duringQuest.id)) &&
                (string.IsNullOrEmpty(requiredMilestone) || SaveSlotPrefs.GetInt(requiredMilestone) != 0) &&
                (string.IsNullOrEmpty(hideAfterMilestone) || SaveSlotPrefs.GetInt(hideAfterMilestone) == 0);
            internal string Text
            {
                get
                {
                    if (!string.IsNullOrEmpty(hint)) return GameText.Get(hint);
                    if (string.IsNullOrEmpty(localizationKey)) return string.Empty;
                    var localized = LocalizationService.Instance?.Get(localizationKey);
                    return localized == localizationKey ? string.Empty : localized;
                }
            }
        }

        public Step[] steps;
        private static TutorialCatalog instance;
        internal static Step[] Steps
        {
            get
            {
                if (instance == null) instance = Resources.Load<TutorialCatalog>("UI/Tutorial Steps");
                return instance?.steps ?? Array.Empty<Step>();
            }
        }
        internal static Step Find(string id) => Array.Find(Steps, entry => entry != null && entry.id == id);
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Tutorials/Edit tutorial steps")]
        private static void Edit()
        {
            var catalog = Resources.Load<TutorialCatalog>("UI/Tutorial Steps");
            UnityEditor.Selection.activeObject = catalog;
            UnityEditor.EditorGUIUtility.PingObject(catalog);
        }
#endif
    }
}
