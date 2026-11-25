using UnityEngine;
using UnityEngine.Events;

public class TimerController : MonoBehaviour
{
    [Header("Модификаторы времени (Опционально)")]
    [Tooltip("Только модификаторы улучшений. Базовое время всегда задаётся в Duration этого таймера.")]
    [SerializeField] private GlobalStats stats; 

    [Header("Ссылки")]
    [SerializeField] private GameObject progressBarObject; // Вернул эту переменную

    [Header("Базовое время цикла в префабе")]
    [SerializeField, Min(0.2f)] private float duration = 5f; 
    [SerializeField] private bool loopInfinitely = false; 
    [SerializeField] private int repeatCount = 1; 
    [SerializeField] private bool runOnStart = true;

    [Header("Событие")]
    public UnityEvent OnTimerEnd; 

    private float _currentTime;
    private float _cycleDuration;
    private int _remainingRepeats;
    private bool _isActive = false;
    private bool _stoppedForEscape;
    public ResourceRequester CrystalOwner { get; private set; }
    public event System.Action CrystalCycleStarted;
    public bool IsRunning => _isActive && !_stoppedForEscape;
    private bool _crystalPending;
    private bool _crystalPaused;
    public bool IsPaused => _crystalPaused && !_stoppedForEscape;
    public void BindCrystalOwner(ResourceRequester requester) => CrystalOwner = requester;
    private bool CrystalCanStart => !WorldHexFog.BlocksWork(CrystalOwner != null ? CrystalOwner.WorkerPosition : transform.position) &&
        (CrystalOwner == null || (CrystalOwner.HasLogisticFlag() && CrystalOwner.CrystalResourcesReady));
    public void ResumeCrystalCycle()
    {
        if ((_crystalPending || _crystalPaused) && CrystalCanStart) StartTimer();
    }

    public void PauseCrystalCycle()
    {
        if (!_isActive || _stoppedForEscape) return;
        _isActive = false;
        _crystalPaused = true;
        SendProgressToBar();
        if (progressBarObject != null)
            progressBarObject.SendMessage("Show", SendMessageOptions.DontRequireReceiver);
    }

    // Префаб владеет базовым временем, GlobalStats применяет только улучшения.
    private float CurrentDuration => stats != null ? stats.ApplyProductionTimeModifiers(duration) : Mathf.Max(0.2f, duration);

    /// <summary>
    /// Длительность из префаба с модификаторами GlobalStats.
    /// Системы, запускающие таймер, должны брать базовое время отсюда, а не подменять его
    /// собственной формулой.
    /// </summary>
    internal void SetRecipeDuration(float seconds) => duration = Mathf.Max(.2f, seconds);
    public float ConfiguredDuration => CurrentDuration;

    /// <summary>Фактическая длительность текущего цикла с учётом улучшений.</summary>
    public float ActiveCycleDuration => _cycleDuration;

    /// <summary>Оставшееся игровое время текущего цикла.</summary>
    public float TimeRemaining => Mathf.Max(0f, _currentTime);

    private void OnEnable() => GameFoundation.Audio.GameAudioController.Register(this);

    void Start()
    {
        _currentTime = CurrentDuration;
        _cycleDuration = _currentTime;
        _remainingRepeats = repeatCount;
        
        if (runOnStart) StartTimer();
    }

    void Update()
    {
        if (!_isActive || _stoppedForEscape) return;
        if (!CrystalCanStart) { PauseCrystalCycle(); return; }

        if (_currentTime > 0)
        {
            // Считаем от реального времени и применяем выбранную скорость ровно один раз.
            // Это исключает скрытое повторное масштабирование Time.deltaTime при прямом
            // запуске World и сохраняет ожидаемые режимы пауза / x1 / x2 / x4.
            _currentTime -= Time.unscaledDeltaTime * GameSpeedControls.SimulationSpeed;
            SendProgressToBar();
        }
        else
        {
            TimerFinished();
        }
    }

    public void SetDurationAndStart(float newDuration)
    {
        if (_stoppedForEscape) return;
        if (_crystalPaused) { ResumeCrystalCycle(); return; }
        // Не перезаписываем настроенную базовую Duration. newDuration — это
        // фактический цикл с уже применёнными игровыми улучшениями.
        _currentTime = newDuration;
        _cycleDuration = newDuration;
        _remainingRepeats = repeatCount;
        if (!CrystalCanStart) { _crystalPending = true; return; }
        _isActive = true;
        _crystalPending = false;
        _crystalPaused = false;
        CrystalCycleStarted?.Invoke();
        
        if (progressBarObject != null) 
            progressBarObject.SendMessage("Show", SendMessageOptions.DontRequireReceiver);
    }

    private void SendProgressToBar()
    {
        if (progressBarObject == null) return;
        
        float progress = 1f - Mathf.Clamp01(_currentTime / Mathf.Max(0.001f, _cycleDuration));
        progressBarObject.SendMessage("SetProgress", progress, SendMessageOptions.DontRequireReceiver);
        
        if (progress > 0.001f && progress < 0.999f)
            progressBarObject.SendMessage("Show", SendMessageOptions.DontRequireReceiver);
    }

    private void TimerFinished()
    {
        using var notification = GameFoundation.UI.GameNotifications.BeginAction();
        OnTimerEnd?.Invoke();

        // The light owner schedules the next cycle after all completion callbacks, regardless of legacy repeats.
        if (CrystalOwner != null)
        {
            _isActive = false;
            if (progressBarObject != null)
                progressBarObject.SendMessage("Hide", SendMessageOptions.DontRequireReceiver);
            return;
        }

        if (loopInfinitely)
        {
            _currentTime = CurrentDuration;
            _cycleDuration = _currentTime;
        }
        else
        {
            _remainingRepeats--;
            if (_remainingRepeats > 0)
            {
                _currentTime = CurrentDuration;
                _cycleDuration = _currentTime;
            }
            else
            {
                _isActive = false;
                if (progressBarObject != null)
                {
                    progressBarObject.SendMessage("SetProgress", 1f, SendMessageOptions.DontRequireReceiver);
                    progressBarObject.SendMessage("Hide", SendMessageOptions.DontRequireReceiver);
                }
            }
        }
    }

    public void StartTimer() 
    {
        if (_stoppedForEscape) return;
        if (!CrystalCanStart) { _crystalPending = true; return; }
        if (_isActive && CrystalOwner != null) return;
        _isActive = true;
        _crystalPending = false;
        _crystalPaused = false;
        CrystalCycleStarted?.Invoke();
        if (progressBarObject != null) 
            progressBarObject.SendMessage("Show", SendMessageOptions.DontRequireReceiver);
    }

    public void ResetTimer()
    {
        if (_stoppedForEscape) return;
        if (_crystalPaused) { ResumeCrystalCycle(); return; }
        _currentTime = CurrentDuration;
        _cycleDuration = _currentTime;
        _remainingRepeats = repeatCount;
        StartTimer();
    }

    public void StopForEscape()
    {
        _stoppedForEscape = true;
        _isActive = false;
        if (progressBarObject != null)
            progressBarObject.SendMessage("Hide", SendMessageOptions.DontRequireReceiver);
    }

    public void ResetForFog()
    {
        _isActive = false;
        _crystalPaused = _crystalPending = true;
        _cycleDuration = _cycleDuration > 0 ? _cycleDuration : CurrentDuration;
        _currentTime = _cycleDuration;
        _remainingRepeats = repeatCount;
        SendProgressToBar();
        if (progressBarObject != null)
            progressBarObject.SendMessage("ResetProgress", SendMessageOptions.DontRequireReceiver);
    }
}
