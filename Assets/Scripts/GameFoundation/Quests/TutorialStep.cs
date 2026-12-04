using GameFoundation.Localization;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.Tutorials
{
    [CreateAssetMenu(menuName = "Game/Tutorials/Independent hint")]
    public sealed class TutorialStep : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string sceneName;
        [SerializeField] private string hintKey;
        [SerializeField] private bool pointFromRight;
        internal bool PointFromRight => pointFromRight;
        [Tooltip("Название кнопки для подстановки в {0}, если оно есть в тексте.")]
        [SerializeField] private string buttonLabelKey;

        private string SaveKey => "foundation.tutorial.hint." + id;
        internal bool Pending => !PlaytestSettings.TutorialsAndQuestsDisabled && SaveSlotPrefs.GetInt(SaveKey) == 1;

        // A quest, scene trigger or UnityEvent can start the same one-shot hint.
        public void Begin()
        {
            if (!Application.isPlaying || PlaytestSettings.TutorialsAndQuestsDisabled ||
                string.IsNullOrEmpty(id) || SaveSlotPrefs.GetInt(SaveKey) != 0) return;
            SaveSlotPrefs.SetInt(SaveKey, 1);
            SaveSlotPrefs.Save();
        }

        public void Complete()
        {
            if (!Application.isPlaying || !Pending) return;
            SaveSlotPrefs.SetInt(SaveKey, 2);
            SaveSlotPrefs.Save();
        }

        private string language, text;
        internal string Hint
        {
            get
            {
                var localization = LocalizationService.Instance;
                if (localization?.Table == null) return string.Empty;
                if (text == null || language != localization.Language)
                {
                    language = localization.Language;
                    text = localization.Get(hintKey);
                    if (!string.IsNullOrEmpty(buttonLabelKey))
                        text = text.Replace("{0}", localization.Get(buttonLabelKey));
                }
                return text;
            }
        }

        private static TutorialStep[] steps;
        internal static bool AnyPendingIn(string scene)
        {
            steps ??= Resources.LoadAll<TutorialStep>("Tutorials");
            foreach (var step in steps)
                if (step.sceneName == scene && step.Pending) return true;
            return false;
        }
    }
}
