using GameFoundation.Localization;
using UnityEngine;
using UnityEngine.EventSystems;

public class ResourceTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private string _resourceName;
    [SerializeField] private ResourceType _resourceType;
    [SerializeField] private RectTransform _target;
    [SerializeField] private bool alwaysBelow;
    private bool _hovering;
    private LocalizationService _localization;
    private float _widthOverride;

    public void Initialize(ResourceType resourceType, RectTransform target)
    {
        _widthOverride = 0;
        _resourceType = resourceType;
        _resourceName = resourceType != null ? resourceType.DisplayName : string.Empty;
        _target = target;
    }

    public void Initialize(string resourceName, RectTransform target, float widthOverride = 0)
    {
        bool changed = _resourceType != null || _resourceName != resourceName || _target != target || _widthOverride != widthOverride;
        if (changed && _hovering) TooltipManager.Instance?.HideFor(_target);
        _widthOverride = widthOverride;
        _resourceType = null;
        _resourceName = resourceName;
        _target = target;
        if (changed) RefreshTooltip();
    }

    private void OnEnable()
    {
        SubscribeToLocalization();
    }

    private void Start()
    {
        SubscribeToLocalization();
    }

    private void SubscribeToLocalization()
    {
        var service = LocalizationService.Instance;
        if (_localization == service) return;
        if (_localization != null) _localization.LanguageChanged -= RefreshTooltip;
        _localization = service;
        if (_localization != null) _localization.LanguageChanged += RefreshTooltip;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovering = true;
        if (_target == null) _target = transform as RectTransform;
        SubscribeToLocalization();
        RefreshTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        HideTooltip();
    }

    public void OnSelect(BaseEventData eventData) => OnPointerEnter(null);
    public void OnDeselect(BaseEventData eventData) => HideTooltip();

    private void OnDisable()
    {
        if (_localization != null) _localization.LanguageChanged -= RefreshTooltip;
        _localization = null;
        HideTooltip();
    }

    private void RefreshTooltip()
    {
        if (_hovering && TooltipManager.Instance != null)
            TooltipManager.Instance.Show(LocalizedName(), _target, alwaysBelow, widthOverride: _widthOverride,
                aboveTargetCanvas: GetComponentInParent<ResourceUI>()?.DisplaysGlobalResources == true);
    }

    private string LocalizedName()
    {
        var id = _resourceType != null ? _resourceType.Id : _resourceName;
        if (id == "Human")
        {
            const string populationKey = "resource.Human.panel_hint";
            var hint = LocalizationService.Instance?.Get(populationKey);
            if (!string.IsNullOrEmpty(hint) && hint != populationKey) return hint;
            return "Люди: всего жителей / мест в жилых домах";
        }
        var key = "resource." + id + ".name";
        var translated = LocalizationService.Instance != null ? LocalizationService.Instance.Get(key) : key;
        return translated != key ? translated : GameText.Get(_resourceName);
    }

    private void HideTooltip()
    {
        if (!_hovering) return;
        _hovering = false;
        if (TooltipManager.Instance != null)
            TooltipManager.Instance.HideFor(_target);
    }
}
