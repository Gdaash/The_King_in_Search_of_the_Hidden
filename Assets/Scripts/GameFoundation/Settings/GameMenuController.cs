using Input = GameFoundation.InputSupport.PlayerInput;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace GameFoundation.Settings
{
    public sealed class GameMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject window;
        [SerializeField] private Text title, description, settingsLabel, exitLabel, cancelLabel;
        [SerializeField] private Button settingsButton, exitButton, cancelButton;
        private SettingsPopupController settings;
        private Transform settingsParent;
        private int settingsSibling;
        private bool confirming, showingSettings, opened, leaving;
        private float previousSpeed;
        private int openedFrame;
        internal static GameMenuController ActiveMenu { get; private set; }
        internal static bool IsOpen => ActiveMenu != null && ActiveMenu.isActiveAndEnabled;
        public bool IsConfirming => confirming;
        public int ClosedFrame { get; private set; } = -1;
        private void Awake()
        {
            settingsButton.onClick.AddListener(OpenSettings);
            exitButton.onClick.AddListener(RequestExit);
            cancelButton.onClick.AddListener(Cancel);
        }
        public void Open(SettingsPopupController popup)
        {
            if (opened) return;
            ActiveMenu = this;
            var inputGroup = GetComponent<CanvasGroup>();
            if (inputGroup == null) inputGroup = gameObject.AddComponent<CanvasGroup>();
            inputGroup.ignoreParentGroups = true; inputGroup.blocksRaycasts = inputGroup.interactable = true;
            settings = popup; previousSpeed = GameSpeedControls.SimulationSpeed;
            openedFrame = Time.frameCount;
            opened = true; confirming = showingSettings = leaving = false;
            gameObject.SetActive(true); window.SetActive(true); transform.SetAsLastSibling();
            GameSpeedControls.SetSimulationSpeed(0);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (LocalizationService.Instance) LocalizationService.Instance.LanguageChanged += Refresh;
            Refresh();
            GameFoundation.UI.PopupMotion.Show(gameObject, (RectTransform)window.transform, GetComponent<Image>());
        }
        private void Update()
        {
            if (PortalCloudTransition.IsLoading) return;
            if (showingSettings && (!settings || !settings.gameObject.activeSelf))
            { showingSettings = false; RestoreSettingsParent(); window.SetActive(true); Refresh(); }
            if (Time.frameCount > openedFrame && Input.GetKeyDown(KeyCode.Escape)) { if (showingSettings) settings.Close(); else Cancel(); }
        }
        public void OpenSettings()
        {
            if (!settings) return;
            showingSettings = true; window.SetActive(false);
            settingsParent = settings.transform.parent; settingsSibling = settings.transform.GetSiblingIndex();
            settings.transform.SetParent(transform, false);
            settings.transform.SetAsLastSibling(); settings.Open();
        }
        private void RestoreSettingsParent()
        {
            if (settings && settingsParent) { settings.transform.SetParent(settingsParent, false); settings.transform.SetSiblingIndex(settingsSibling); }
            settingsParent = null;
        }
        public void RequestExit()
        {
            if (leaving) return;
            var battle = FindAnyObjectByType<WorldEscapeController>();
            if (battle && !WorldEscapeController.ResultsActive && !confirming) { confirming = true; Refresh(); return; }
            leaving = true;
            if (battle) battle.ExitToMainMenu();
            else { SaveSlotPrefs.Save(); SceneManager.LoadScene("MainMenu"); GameSpeedControls.SetSimulationSpeed(1); }
        }
        public void Cancel()
        {
            if (confirming) { confirming = false; Refresh(); return; }
            GameFoundation.UI.PopupMotion.Hide(gameObject, () => ClosedFrame = Time.frameCount);
        }
        private void Refresh()
        {
            ((RectTransform)exitButton.transform).anchoredPosition = new Vector2(0, confirming ? -48 : -12);
            ((RectTransform)cancelButton.transform).anchoredPosition = new Vector2(0, confirming ? -128 : -104);
            title.text = GameText.Get(confirming ? "Выйти в главное меню?" : "Меню");
            description.gameObject.SetActive(confirming);
            description.text = GameText.Get("Прогресс вылазки не сохранится. Продолжить?");
            settingsButton.gameObject.SetActive(!confirming);
            settingsLabel.text = GameText.Get("Настройки");
            exitLabel.text = GameText.Get(confirming ? "Выйти" : "В главное меню");
            cancelLabel.text = GameText.Get(confirming ? "Отмена" : "Продолжить игру");
            foreach(var color in exitButton.GetComponents<GameFoundation.UI.ActionButtonLabelColor>()){color.Neutral=false;color.Negative=true;}
            foreach(var color in cancelButton.GetComponents<GameFoundation.UI.ActionButtonLabelColor>())color.Neutral=confirming;
        }
        private void OnDisable()
        {
            if (LocalizationService.Instance) LocalizationService.Instance.LanguageChanged -= Refresh;
            RestoreSettingsParent();
            if (opened && !leaving) GameSpeedControls.SetSimulationSpeed(previousSpeed);
            opened = false;
        }
    }
}
