using Input = GameFoundation.InputSupport.PlayerInput;
using GameFoundation.Base;
using GameFoundation.Localization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-100)]
public sealed class GameSpeedControls : MonoBehaviour
{
    public static float SimulationSpeed { get; private set; } = 1f;

    [SerializeField] private Button pauseButton;
    [SerializeField] private Button normalButton;
    [SerializeField] private Button doubleButton;
    [SerializeField] private Button quadrupleButton;
    [SerializeField] private GameObject pauseSelected;
    [SerializeField] private GameObject normalSelected;
    [SerializeField] private GameObject doubleSelected;
    [SerializeField] private GameObject quadrupleSelected;
    [SerializeField] private GameObject pauseGlyph;
    [SerializeField] private Sprite playSprite;
    [SerializeField] private Sprite pauseSprite;
    [SerializeField] private Color activeLabelColor = new Color(1f,.78f,.35f,1f);
    [SerializeField] private Color inactiveLabelColor = new Color(.47f,.41f,.55f,1f);

    public float CurrentSpeed { get; private set; } = 1f;
    private float speedBeforePause = 1f;
    private string hintLanguage;

    private void Awake()
    {
        if (pauseButton != null)
        {
            pauseButton.onClick.RemoveAllListeners();
            pauseButton.onClick.AddListener(TogglePause);
        }
        Bind(normalButton, 1f);
        Bind(doubleButton, 3f);
        Bind(quadrupleButton, 6f);
        SetSpeed(1f);
        if (gameObject.scene.name == "World") RefreshFastestAvailability();
    }

    public void SetSpeed(float speed)
    {
        if (speed > 1f && GameFoundation.MetaProgression.DayCycleService.IsFirstPortalRun && Object.FindAnyObjectByType<GameFoundation.MetaProgression.FirstPortalRunPresentation>()?.WaveReleased == true) return;
        if (speed >= 6f && CombatTargetRegistry.HasLivingEnemy()) return;
        if (speed <= 0f && SimulationSpeed > 0f) speedBeforePause = SimulationSpeed;
        CurrentSpeed = SetSimulationSpeed(speed);
        if (CurrentSpeed > 0f) speedBeforePause = CurrentSpeed;
        RefreshSelection();
    }

    private void Update()
    {
        if (gameObject.scene.name != "World") return;
        RefreshFastestAvailability();
        bool loadout = GameFoundation.MetaProgression.PortalTowerProgression.Instance?.UsesEnergyLoadout == true;
        bool normal = loadout ? Input.GetKeyDown(KeyCode.F1) : Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        bool fast = loadout ? Input.GetKeyDown(KeyCode.F2) : Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
        bool fastest = loadout ? Input.GetKeyDown(KeyCode.F3) : Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
        bool pause = Input.GetKeyDown(KeyCode.Space);
        if (!normal && !fast && !fastest && !pause) return;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && (selected.GetComponent<InputField>() != null || selected.GetComponent<TMPro.TMP_InputField>() != null)) return;
        if (!CanTogglePause()) return;
        // Space is also a UI Submit key. Clear focus before EventSystem handles it.
        EventSystem.current?.SetSelectedGameObject(null);
        if (normal) SetSpeed(1f);
        else if (fast) SetSpeed(3f);
        else if (fastest) SetSpeed(6f);
        else if (pause) TogglePause();
    }

    private bool CanTogglePause()
    {
#if UNITY_EDITOR
        if (EditorWaveCheatPopup.IsOpen) return false;
#endif
        if (GameFoundation.MetaProgression.PortalCloudTransition.IsLoading || GameFoundation.MetaProgression.WorldEscapeController.ResultsActive) return false;
        if (GameFoundation.MetaProgression.PortalArsenalPopup.IsOpen || GameFoundation.MetaProgression.PortalTowerProgression.IsChoosingUpgrade ||
            GameFoundation.MetaProgression.FirstRunLightTutorial.BlocksInput) return false;
        if (Object.FindFirstObjectByType<GameFoundation.Settings.GameMenuController>() != null) return false;
        // A dialogue or another system owns this pause; Space must not release it.
        return SimulationSpeed > 0f || CurrentSpeed <= 0f;
    }

    public void TogglePause()
    {
        if (!CanTogglePause()) return;
        float resumeSpeed = speedBeforePause >= 6f && CombatTargetRegistry.HasLivingEnemy() ? 1f : speedBeforePause;
        SetSpeed(SimulationSpeed > 0f ? 0f : resumeSpeed);
    }

    private void RefreshFastestAvailability()
    {
        bool fastestBlocked = CombatTargetRegistry.HasLivingEnemy();
        if (fastestBlocked && SimulationSpeed >= 6f) SetSpeed(1f);
        if (quadrupleButton == null) return;
        quadrupleButton.interactable = !fastestBlocked;
        string language = LocalizationService.Instance?.Language ?? "ru";
        if (hintLanguage == language) return;
        hintLanguage = language;
        BaseDisabledButtonHint.Set(quadrupleButton, BaseDisabledButtonHint.Reason.Busy,
            reasonText: language == "ru" ? "Скорость 6× можно включить только когда на карте нет врагов."
                : "6× speed is only available when there are no enemies on the map.");
    }

    public static float SetSimulationSpeed(float speed)
    {
        if (GameFoundation.MetaProgression.PortalArsenalPopup.IsOpen || GameFoundation.MetaProgression.PortalTowerProgression.IsChoosingUpgrade ||
            GameFoundation.MetaProgression.WorldEscapeController.ResultsActive) speed = 0;
        else if (speed >= 6f && CombatTargetRegistry.HasLivingEnemy())
            speed = SimulationSpeed > 0f && SimulationSpeed < 6f ? SimulationSpeed : 1f;
        SimulationSpeed = Mathf.Clamp(speed, 0f, 6f);
        Time.timeScale = SimulationSpeed;
        return SimulationSpeed;
    }

    public static void ResetForWave()
    {
        if (SimulationSpeed <= 0f || Time.timeScale <= 0f) return;
        var controls = Object.FindFirstObjectByType<GameSpeedControls>();
        if (controls != null) controls.SetSpeed(1f);
        else SetSimulationSpeed(1f);
    }

    private void Bind(Button button, float speed)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => SetSpeed(speed));
    }

    private void RefreshSelection()
    {
        if (pauseButton != null && playSprite != null && pauseSprite != null)
            pauseButton.image.sprite = CurrentSpeed > 0f ? pauseSprite : playSprite;
        SetSelected(pauseSelected, Mathf.Approximately(CurrentSpeed, 0f));
        SetSelected(normalSelected, Mathf.Approximately(CurrentSpeed, 1f));
        SetSelected(doubleSelected, Mathf.Approximately(CurrentSpeed, 3f));
        SetSelected(quadrupleSelected, Mathf.Approximately(CurrentSpeed, 6f));
        Tint(normalButton,Mathf.Approximately(CurrentSpeed,1));
        Tint(doubleButton,Mathf.Approximately(CurrentSpeed,3));
        Tint(quadrupleButton,Mathf.Approximately(CurrentSpeed,6));
    }
    private void Tint(Button button,bool selected)
    { if(!button)return;var label=button.transform.Find("Pixel Label");if(label){var image=label.GetComponent<UnityEngine.UI.Image>();if(image)image.color=selected?activeLabelColor:inactiveLabelColor;} }

    private static void SetSelected(GameObject marker, bool selected)
    {
        if (marker != null) marker.SetActive(selected);
    }

    private void OnDestroy()
    {
        if (Time.timeScale == CurrentSpeed) Time.timeScale = 1f;
        SimulationSpeed = 1f;
    }
}
