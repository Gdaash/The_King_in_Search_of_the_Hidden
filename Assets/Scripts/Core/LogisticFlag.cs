using Input = GameFoundation.InputSupport.PlayerInput;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Events;

public class LogisticFlag : MonoBehaviour
{
    public static readonly HashSet<LogisticFlag> ActiveInstances = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLightRegistry() => ActiveInstances.Clear();
    public static bool Illuminates(Vector2 point)
    {
        if (WorldHexFog.BlocksWork(point)) return false;
        foreach (var flag in ActiveInstances)
            if (flag != null && flag.isActiveAndEnabled && !flag.crystalOpening && !flag.MilitaryMode && !GameFoundation.MetaProgression.WorldMilitaryLightRules.BlocksWork(point) &&
                ((Vector2)flag.transform.position - point).sqrMagnitude <= 1.7f * 1.7f) return true;
        return false;
    }
    public static readonly Color MilitaryColor = new Color(.28f, .62f, 1f, 1f);
    public bool MilitaryMode { get; private set; }
    public Transform MilitaryHex { get; private set; }
    public void SetMilitaryMode(bool military, Transform hex = null)
    {
        MilitaryMode = military;
        MilitaryHex = military ? hex : null;
        ApplyCrystalVisibility();
    }
    public bool CrystalControlled { get; private set; }
    public ResourceRequester CrystalTarget { get; private set; }
    public SpriteRenderer FrameRenderer => activeRenderer;
    private bool crystalHoverVisible, crystalOpening, constructionMarkerVisible;
    public void SetConstructionMarkerVisible(bool visible)
    {
        if (constructionMarkerVisible == visible) return;
        constructionMarkerVisible = visible;
        ApplyCrystalVisibility();
    }
    // The hover prefab draws the coloured frame; do not draw a second white frame underneath it.
    public void SetCrystalHoverVisible(bool visible)
    {
        crystalHoverVisible = visible;
        ApplyCrystalVisibility();
    }
    public void SetCrystalOpening(bool opening)
    {
        crystalOpening = opening;
        ApplyCrystalVisibility();
    }
    private void ApplyCrystalVisibility()
    {
        if (idleRenderer != null) idleRenderer.forceRenderingOff = crystalHoverVisible || crystalOpening || MilitaryMode || constructionMarkerVisible;
        if (activeRenderer != null) activeRenderer.forceRenderingOff = crystalHoverVisible;
    }
    public void SetCrystalTarget(ResourceRequester target)
    {
        CrystalControlled = true;
        CrystalTarget = target;
        _buildingsUnderFlag = target != null ? 1 : 0;
        UpdateState();
    }
    [Header("Ссылки на спрайты (ВАЖНО: используйте два разных SpriteRenderer)")]
    [Tooltip("Спрайт-рендерер для состояния покоя")]
    [SerializeField] private SpriteRenderer idleRenderer;   
    
    [Tooltip("Спрайт-рендерер для активного состояния")]
    [SerializeField] private SpriteRenderer activeRenderer; 

    [Header("Настройки прозрачности (Alpha Fader)")]
    [Tooltip("Скорость плавного изменения прозрачности")]
    [SerializeField] private float fadeSpeed = 5f;
    
    [Tooltip("Насколько ярче становится спрайт при наведении мыши (1 = без изменений)")]
    [SerializeField] private float hoverAlphaBoost = 1.2f; 

    [Header("События")]
    [SerializeField] private UnityEvent onActivated;

    private int _buildingsUnderFlag = 0;
    private Collider2D _myCollider;
    private bool _isActive = false;
    private bool _isHovered = false;

    private float _targetIdleAlpha = 1f;
    private float _targetActiveAlpha = 0f;

    void Awake() {
        _myCollider = GetComponent<Collider2D>();
        
        if (activeRenderer != null) {
            Color c = activeRenderer.color;
            c.a = 0f;
            activeRenderer.color = c;
        }
        if (idleRenderer != null) {
            Color c = idleRenderer.color;
            c.a = 1f;
            idleRenderer.color = c;
        }
    }

    void OnEnable() { ActiveInstances.Add(this); StartCoroutine(ValidationRoutine()); }
    void OnDisable() { ActiveInstances.Remove(this); StopAllCoroutines(); crystalOpening = false; constructionMarkerVisible = false; SetCrystalHoverVisible(false); }

    private IEnumerator ValidationRoutine() {
        while (true) {
            yield return new WaitForSeconds(0.5f);
            if (_buildingsUnderFlag > 0 && OrderManager.Instance != null)
                OrderManager.Instance.ForceUpdateOrders();
        }
    }

    public void OnMouseUp() {
        if (GameFoundation.MetaProgression.FirstRunLightTutorial.BlocksInput) return;
        if (CrystalControlled) return;
        StopAllCoroutines();
        StartCoroutine(NotifyRoutine());
        StartCoroutine(ValidationRoutine());
    }

    private IEnumerator NotifyRoutine() {
        yield return new WaitForFixedUpdate();
        
        float checkRadius = _myCollider != null ? _myCollider.bounds.size.x * 0.5f : 1f; 
        Collider2D[] results = Physics2D.OverlapCircleAll(transform.position, checkRadius);
        
        _buildingsUnderFlag = 0;
        
        foreach (var col in results) {
            if (col.gameObject != gameObject && col.TryGetComponent<ResourceRequester>(out var req)) {
                _buildingsUnderFlag++;
                req.UpdateIndicator(); 
            }
        }
        
        UpdateState();

        // Проверяем реальное положение мыши в момент отпускания
        if (Camera.main != null && _myCollider != null) {
            Vector2 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            _isHovered = _myCollider.OverlapPoint(mousePos);
        }
        
        UpdateVisualTargets();
        
        if (OrderManager.Instance != null) OrderManager.Instance.ForceUpdateOrders();
    }

    private void OnTriggerEnter2D(Collider2D collision) {
        if (CrystalControlled) return;
        if (collision.gameObject != gameObject && collision.GetComponent<ResourceRequester>() != null) {
            _buildingsUnderFlag++;
            UpdateState();
        }
    }

    private void OnTriggerExit2D(Collider2D collision) {
        if (CrystalControlled) return;
        if (collision.gameObject != gameObject && collision.GetComponent<ResourceRequester>() != null) {
            _buildingsUnderFlag = Mathf.Max(0, _buildingsUnderFlag - 1);
            UpdateState();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision) {
        if (CrystalControlled) return;
        if (collision.gameObject != gameObject && collision.collider.GetComponent<ResourceRequester>() != null) {
            _buildingsUnderFlag++;
            UpdateState();
        }
    }

    private void OnCollisionExit2D(Collision2D collision) {
        if (CrystalControlled) return;
        if (collision.gameObject != gameObject && collision.collider.GetComponent<ResourceRequester>() != null) {
            _buildingsUnderFlag = Mathf.Max(0, _buildingsUnderFlag - 1);
            UpdateState();
        }
    }

    private void OnMouseEnter() {
        _isHovered = true;
        UpdateVisualTargets();
    }

    private void OnMouseExit() {
        _isHovered = false;
        UpdateVisualTargets();
    }

    private void UpdateState() {
        bool shouldBeActive = _buildingsUnderFlag > 0;

        if (shouldBeActive && !_isActive) {
            _isActive = true;
            onActivated?.Invoke();
        } else if (!shouldBeActive) {
            _isActive = false;
        }

        // === ИСПРАВЛЕНИЕ: Принудительно проверяем положение мыши при смене состояния ===
        if (Camera.main != null && _myCollider != null) {
            Vector2 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            _isHovered = _myCollider.OverlapPoint(mousePos);
        }

        UpdateVisualTargets();
    }

    private void UpdateVisualTargets() {
        if (_isActive) {
            if (_isHovered) {
                _targetIdleAlpha = 1f;
                _targetActiveAlpha = Mathf.Clamp01(hoverAlphaBoost);
            } else {
                _targetIdleAlpha = 0f;
                _targetActiveAlpha = 1f;
            }
        } else {
            _targetIdleAlpha = _isHovered ? Mathf.Clamp01(hoverAlphaBoost) : 1f;
            _targetActiveAlpha = 0f;
        }
    }

    void Update() {
        if (MilitaryMode)
        {
            if (activeRenderer != null) activeRenderer.color = MilitaryColor;
            ApplyCrystalVisibility();
            return;
        }
        if (activeRenderer != null) { var c = activeRenderer.color; c.r = c.g = c.b = 1; activeRenderer.color = c; }
        if (idleRenderer != null) {
            Color idleColor = idleRenderer.color;
            idleColor.a = Mathf.MoveTowards(idleColor.a, _targetIdleAlpha, fadeSpeed * Time.deltaTime);
            idleRenderer.color = idleColor;
        }

        if (activeRenderer != null) {
            Color activeColor = activeRenderer.color;
            activeColor.a = Mathf.MoveTowards(activeColor.a, _targetActiveAlpha, fadeSpeed * Time.deltaTime);
            activeRenderer.color = activeColor;
        }
    }
}
