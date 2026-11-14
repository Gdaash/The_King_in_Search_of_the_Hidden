using System;
using System.Collections.Generic;
using GameFoundation.InputSupport;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameFoundation.Settings
{
    public sealed class SettingsControlsView : MonoBehaviour
    {
        public Button generalTab, controlsTab, keyboardTab, gamepadTab, resetButton;
        public GameObject controlsPanel;
        public GameObject[] generalObjects;
        public TMP_Text status, footer;
        public ScrollRect scroll;
        public RectTransform rowTemplate;
        public RectTransform keyboardContent, gamepadContent;
        [Serializable] public sealed class ControlRow { public TMP_Text label, key; public Button button; public string action, fixedKey; }
        public ControlRow[] keyboardRows, gamepadRows;
        private readonly List<ControlRow> rows = new();
        private bool controls, gamepad;
        private string state;
        private void Awake()
        {
            generalTab.onClick.AddListener(() => ShowControls(false));
            controlsTab.onClick.AddListener(() => ShowControls(true));
            keyboardTab.onClick.AddListener(() => ShowDevice(false));
            gamepadTab.onClick.AddListener(() => ShowDevice(true));
            resetButton.onClick.AddListener(ControllerBindings.ResetDefaults);
            foreach (var row in gamepadRows) if (string.IsNullOrEmpty(row.fixedKey)) {
                var action = (ControllerAction)Enum.Parse(typeof(ControllerAction), row.action);
                row.button.onClick.AddListener(() => { ControllerBindings.Begin(action); state = null; Refresh(); });
            }
        }
        private void OnEnable() { ApplyLayout(); gamepad = ControllerInput.Active; ShowControls(false); }
        private void OnDisable() => ControllerBindings.Cancel();
        public void RegisterGeneral(GameObject item) { item.SetActive(!controls); }
        public void ShowControls(bool value)
        {
            ControllerBindings.Cancel(); controls = value;
            foreach (var item in generalObjects) if (item != null) item.SetActive(!value);
            var resolution = transform.Find("Resolution Row"); if (resolution != null) resolution.gameObject.SetActive(!value);
            controlsPanel.SetActive(value); Style(generalTab, !value); Style(controlsTab, value);
            if (value) ShowDevice(gamepad); state = null;
        }
        public void ShowDevice(bool value)
        {
            ControllerBindings.Cancel(); gamepad = value;
            rows.Clear();
            keyboardContent.gameObject.SetActive(!value); gamepadContent.gameObject.SetActive(value);
            scroll.content = value ? gamepadContent : keyboardContent;
            rows.AddRange(value ? gamepadRows : keyboardRows);
            scroll.verticalNormalizedPosition = 1; Style(keyboardTab, !value); Style(gamepadTab, value);
            resetButton.gameObject.SetActive(value); state = null; Refresh();
        }
        private void Update() => Refresh();
        private void Refresh()
        {
            string next = (GameFoundation.Localization.LocalizationService.Instance?.Language ?? "ru") + ControllerGlyphs.Scheme + Gamepad.current?.deviceId + gamepad + controls;
            if (state == next) return; state = next;
            Caption(generalTab, "General"); Caption(controlsTab, "Controls"); Caption(keyboardTab, "Keyboard"); Caption(gamepadTab, "Gamepad"); Caption(resetButton, "Reset");
            status.text = ControlsText.Get("Automatic") + " · " + ControlsText.Get(ControllerInput.Active ? "Gamepad" : "Keyboard");
            if (gamepad && Gamepad.current == null) status.text = ControlsText.Get("Disconnected") + " · " + ControlsText.Get("Automatic");
            footer.text = ControllerBindings.Capturing.HasValue ? ControlsText.Get("Capture") : gamepad ? ControlsText.Get("Swap") : ControlsText.Get("Automatic");
            resetButton.interactable = !ControllerBindings.Capturing.HasValue;
            foreach (var row in rows)
            {
                row.label.text = ControlsText.Get(row.action);
                bool binding = string.IsNullOrEmpty(row.fixedKey);
                if (binding)
                {
                    var action = (ControllerAction)Enum.Parse(typeof(ControllerAction), row.action);
                    row.key.text = ControllerBindings.Capturing == action ? "…" : ControllerBindings.Label(action);
                    row.button.interactable = Gamepad.current != null && !ControllerBindings.Capturing.HasValue;
                    row.button.GetComponent<UnifiedButtonFeedback>().SetGoldSelection(ControllerBindings.Capturing == action);
                }
                else row.key.text = row.fixedKey == "Wheel" ? ControlsText.Get("Wheel") : row.fixedKey;
            }
        }
        private static void Caption(Button button, string key) => button.GetComponentInChildren<TMP_Text>().text = ControlsText.Get(key);
        private static void Style(Button button, bool selected) => button.GetComponent<UnifiedButtonFeedback>().SetGoldSelection(selected);
        public void ApplyLayout()
        {
            var window = (RectTransform)transform;
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f,.5f);
            window.anchoredPosition = Vector2.zero; window.sizeDelta = new Vector2(1080, 880);
            var frame = transform.Find("Artwork Frame") as RectTransform; if (frame != null) frame.sizeDelta = new Vector2(1080,880);
            void Place(string name, float x, float y) {
                var rect = transform.Find(name) as RectTransform; if (rect == null) return;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f); rect.anchoredPosition = new Vector2(x,y);
            }
            Place("Title",0,384); Place("Close",508,408);
            Place("Master Label",-166,224); Place("Master",128,221);
            Place("Music Label",-166,159); Place("Music",128,156);
            Place("Effects Label",-166,94); Place("Effects",128,91);
            Place("Fullscreen",-166,34); Place("VSync",128,34);
            GetComponent<SettingsPopupController>()?.PositionResolutionRow(-26);
            var languages = GetComponent<GameFoundation.Localization.LanguageSelectionList>();
            if (languages != null && languages.container != null) {
                languages.container.anchorMin = languages.container.anchorMax = new Vector2(.5f,.5f);
                languages.container.pivot = new Vector2(.5f,1); languages.container.anchoredPosition = new Vector2(0,-86);
            }
        }
    }
}
