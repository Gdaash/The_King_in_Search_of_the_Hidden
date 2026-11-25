using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameFoundation.UI;
using System.Collections;

[RequireComponent(typeof(CanvasGroup))]
public class TooltipManager : MonoBehaviour
{
    public static TooltipManager Instance;
    private const float ExtraLineSpacingPercent = 20f;

    [SerializeField] private Text tooltipText; // Ссылка на текст внутри префаба
    [SerializeField] private TMP_FontAsset tooltipFont;
    [SerializeField, Min(0f)] private float wordSpacing = 14f;
    [SerializeField] private float fadeSpeed = 10f; // Скорость появления
    [SerializeField] private float distanceToTarget = 20f; // Отступ от элемента
    [SerializeField] private Vector2 textPadding = new Vector2(16f, 12f);
    [SerializeField] private float maxWidth = 420f;
    [SerializeField] private float screenMargin = 8f;

    private CanvasGroup _canvasGroup;
    internal bool IsShowing => _currentTarget != null || (_canvasGroup != null && _canvasGroup.alpha > .01f);
    private RectTransform _rectTransform;
    private Coroutine _fadeRoutine;
    private RectTransform _currentTarget;
    private RectTransform _textRect;
    private QuestReadingText readingText;
    private Image _priceIcon, _secondPriceIcon;
    private TMP_Text _secondPriceAmount;
    private Canvas _priceCanvas;
    private string _priceSuffix;
    private bool _originalRichText;
    private bool _alwaysBelow;
    private bool _alwaysAbove;
    private bool _followPointer;
    private float _extraBottomPadding;
    private float _widthOverride;

    public void ApplyBackground(Image image)
    {
        if (!TryGetComponent<Image>(out var background)) return;
        image.sprite = background.sprite;
        image.type = background.type;
        image.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
        image.color = background.color;
    }
    private string _sourceText, _displayedLanguage;
    private readonly Vector3[] _targetCorners = new Vector3[4];

    private void Awake()
    {
        // Синглтон для быстрого доступа
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        _canvasGroup = GetComponent<CanvasGroup>();
        _rectTransform = GetComponent<RectTransform>();
        if (tooltipText != null)
        {
            _textRect = tooltipText.rectTransform;
            _originalRichText = tooltipText.supportRichText;
            // The original prefab uses a large font on a scaled-down text object.
            // Normalize it so text measurements match the visible size.
            tooltipText.fontSize = Mathf.Max(1, Mathf.RoundToInt(tooltipText.fontSize * _textRect.localScale.x));
            _textRect.localScale = Vector3.one;
            tooltipText.resizeTextForBestFit = false;
            tooltipText.lineSpacing = 1f + ExtraLineSpacingPercent / 100f;
            tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tooltipText.verticalOverflow = VerticalWrapMode.Overflow;
            tooltipText.raycastTarget = false;
            if (tooltipFont != null)
            {
                QuestReadingText.Ensure(tooltipText, tooltipFont);
                readingText = tooltipText.GetComponent<QuestReadingText>();
                if (readingText != null)
                {
                    readingText.Display.wordSpacing = wordSpacing;
                    readingText.Display.lineSpacing = ExtraLineSpacingPercent;
                }
            }
        }

        // Начальное состояние: невидим и не мешает кликам
        _canvasGroup.alpha = 0;
        _canvasGroup.blocksRaycasts = false;
    }

    private string inputScheme;
    private void Update()
    {
        // Если тултип активен, обновляем его положение вслед за целью
        if (_canvasGroup.alpha > 0 && _currentTarget != null)
        {
            string language=GameFoundation.Localization.LocalizationService.Instance?.Language;
            if(language!=_displayedLanguage&&tooltipText!=null){_displayedLanguage=language;tooltipText.text=GameFoundation.Localization.GameText.Get(_sourceText) + _priceSuffix;ResizeToText();}
            string scheme = GameFoundation.InputSupport.ControllerGlyphs.Scheme;
            if (scheme != inputScheme) { inputScheme = scheme; readingText?.Refresh(); ResizeToText(); }
            UpdatePosition();
        }
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void Show(string description, RectTransform target, bool alwaysBelow = false, Sprite priceIcon = null, int price = 0, bool priceAffordable = true,
        Sprite secondPriceIcon = null, int secondPrice = 0, bool secondPriceAffordable = true, bool aboveTargetCanvas = false, TMP_SpriteAsset inlineIcons = null, float extraBottomPadding = 0, bool alwaysAbove = false, float widthOverride = 0, bool followPointer = false)
    {
        if (readingText != null) readingText.Display.spriteAsset = inlineIcons;
        _currentTarget = target;
        _widthOverride = widthOverride;
        _extraBottomPadding = Mathf.Max(0, extraBottomPadding);
        _alwaysBelow = alwaysBelow;
        _alwaysAbove = alwaysAbove;
        _followPointer = followPointer;
        _priceSuffix = priceIcon == null ? string.Empty :
            $"  <color=#{(priceAffordable ? "8CD97A" : "FC7D80")}>{price}</color>";
        if (priceIcon != null || aboveTargetCanvas)
        {
            if (_priceCanvas == null && !TryGetComponent(out _priceCanvas))
                _priceCanvas = gameObject.AddComponent<Canvas>();
            var targetCanvas = target.GetComponentInParent<Canvas>();
            if (targetCanvas != null)
            {
                _priceCanvas.overrideSorting = true;
                _priceCanvas.sortingLayerID = targetCanvas.rootCanvas.sortingLayerID;
                _priceCanvas.sortingOrder = Mathf.Min(short.MaxValue, targetCanvas.rootCanvas.sortingOrder + 1);
            }
        }
        else if (_priceCanvas != null) _priceCanvas.overrideSorting = false;
        SetPriceIcon(ref _priceIcon, priceIcon);
        SetPriceIcon(ref _secondPriceIcon, secondPriceIcon);
        if (secondPriceIcon != null && _secondPriceAmount == null)
        {
            _secondPriceAmount = new GameObject("Tooltip second price", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            _secondPriceAmount.transform.SetParent(transform, false);
            _secondPriceAmount.font = readingText != null ? readingText.Display.font : tooltipFont;
            _secondPriceAmount.fontSize = tooltipText.fontSize;
            _secondPriceAmount.alignment = TextAlignmentOptions.Center;
            _secondPriceAmount.raycastTarget = false;
        }
        if (_secondPriceAmount != null)
        {
            _secondPriceAmount.gameObject.SetActive(secondPriceIcon != null);
            _secondPriceAmount.text = secondPrice.ToString();
            _secondPriceAmount.color = secondPriceAffordable ? new Color32(140, 217, 122, 255) : new Color32(252, 125, 128, 255);
        }
        transform.SetAsLastSibling();
        if (tooltipText != null)
        {
            _sourceText=GameFoundation.Localization.GameText.Source(description);
            tooltipText.supportRichText = _originalRichText || priceIcon != null || inlineIcons != null;
            _displayedLanguage=GameFoundation.Localization.LocalizationService.Instance?.Language;
            tooltipText.text = GameFoundation.Localization.GameText.Get(_sourceText) + _priceSuffix;
            ResizeToText();
        }

        UpdatePosition();
        Fade(1f);
    }

    private void SetPriceIcon(ref Image image, Sprite sprite)
    {
        if (sprite != null && image == null)
        {
            image = new GameObject("Tooltip price icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform, false);
            image.raycastTarget = false;
        }
        if (image == null) return;
        image.gameObject.SetActive(sprite != null);
        if (sprite != null) ResourceIconSizing.Apply(image, sprite);
    }

    private void ResizeToText()
    {
        var canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        scale = Mathf.Max(scale, 0.01f);
        float availableWidth = Screen.width / scale - 2f * screenMargin;
        float iconWidth = _priceIcon != null && _priceIcon.gameObject.activeSelf ? _priceIcon.rectTransform.rect.width + 8f : 0f;
        bool hasSecondPrice = _secondPriceIcon != null && _secondPriceIcon.gameObject.activeSelf;
        float secondAmountWidth = hasSecondPrice ? Mathf.Ceil(_secondPriceAmount.preferredWidth) : 0;
        float secondPriceWidth = hasSecondPrice ? 12 + secondAmountWidth + 8 + _secondPriceIcon.rectTransform.rect.width : 0;
        float priceWidth = iconWidth + secondPriceWidth;
        float contentLimit = Mathf.Max(1f, Mathf.Min((_widthOverride > 0 ? _widthOverride : maxWidth) - 2f * textPadding.x,
            availableWidth - 2f * textPadding.x) - priceWidth);

        tooltipText.horizontalOverflow = HorizontalWrapMode.Overflow;
        readingText?.Refresh();
        var display = readingText != null ? readingText.Display : null;
        float preferredWidth = display != null ? display.preferredWidth : tooltipText.preferredWidth;
        float contentWidth = Mathf.Min(Mathf.Ceil(preferredWidth), contentLimit);
        tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _textRect.anchorMin = _textRect.anchorMax = new Vector2(0.5f, 0.5f);
        _textRect.anchoredPosition = new Vector2(-priceWidth * .5f, 0);
        float priceStart = (contentWidth - priceWidth) * .5f;
        if (iconWidth > 0)
            _priceIcon.rectTransform.anchoredPosition = new Vector2(priceStart + 8f + _priceIcon.rectTransform.rect.width * .5f, 0);
        if (hasSecondPrice)
        {
            float secondStart = priceStart + iconWidth + 12f;
            _secondPriceAmount.rectTransform.sizeDelta = new Vector2(secondAmountWidth, tooltipText.fontSize * 1.5f);
            _secondPriceAmount.rectTransform.anchoredPosition = new Vector2(secondStart + secondAmountWidth * .5f, 0);
            _secondPriceIcon.rectTransform.anchoredPosition = new Vector2(secondStart + secondAmountWidth + 8f + _secondPriceIcon.rectTransform.rect.width * .5f, 0);
        }
        _textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, contentWidth);
        readingText?.Refresh();
        float contentHeight = display != null
            ? display.GetPreferredValues(display.text, contentWidth, float.PositiveInfinity).y
            : tooltipText.preferredHeight;
        _textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
        _rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, contentWidth + priceWidth + 2f * textPadding.x);
        _rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(contentHeight, iconWidth > 0 ? _priceIcon.rectTransform.rect.height : 0,
            hasSecondPrice ? _secondPriceIcon.rectTransform.rect.height : 0) + 2f * textPadding.y + _extraBottomPadding);
    }

    public void Hide()
    {
        _currentTarget = null;
        Fade(0f);
    }

    public void HideFor(RectTransform target)
    {
        if (_currentTarget == target) Hide();
    }

    private void UpdatePosition()
    {
        if (_currentTarget == null) return;
        if (_followPointer)
        {
            var parent = _rectTransform.parent as RectTransform;
            var pointerCanvas = GetComponentInParent<Canvas>();
            float pointerScale = pointerCanvas != null ? pointerCanvas.rootCanvas.scaleFactor : 1f;
            Vector2 pointer = GameFoundation.InputSupport.PlayerInput.mousePosition;
            float pointerWidth = _rectTransform.rect.width * pointerScale;
            float pointerHeight = _rectTransform.rect.height * pointerScale;
            Vector2 point = pointer + new Vector2(20 * pointerScale, 0);
            point.x = Mathf.Clamp(point.x, screenMargin, Mathf.Max(screenMargin, Screen.width - screenMargin - pointerWidth));
            point.y = Mathf.Clamp(point.y, pointerHeight * .5f + screenMargin, Mathf.Max(pointerHeight * .5f + screenMargin, Screen.height - pointerHeight * .5f - screenMargin));
            _rectTransform.pivot = new Vector2(0, .5f);
            if (parent != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, point,
                pointerCanvas != null && pointerCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? pointerCanvas.worldCamera : null, out var position))
                _rectTransform.position = position;
            return;
        }
        if (_alwaysBelow || _alwaysAbove) { PositionVertically(); return; }

        // Получаем мировые углы целевого объекта (0 - bottom-left, 1 - top-left, 2 - top-right, 3 - bottom-right)
        Vector3[] corners = new Vector3[4];
        _currentTarget.GetWorldCorners(corners);

        // Центр целевого объекта в экранных координатах
        Vector2 targetCenter = RectTransformUtility.WorldToScreenPoint(null, _currentTarget.position);

        float screenW = Screen.width;
        float screenH = Screen.height;

        float pivotX, pivotY;
        Vector2 spawnPosition;

        // 1. ГОРИЗОНТАЛЬНАЯ ЛОГИКА (Определяем, сбоку ли мы)
        bool isSide = false;

        if (targetCenter.x > screenW * 0.75f) // Объект в правой четверти экрана
        {
            pivotX = 1f; // Тултип растет влево
            spawnPosition.x = corners[0].x - distanceToTarget; // Левая граница объекта
            isSide = true;
        }
        else if (targetCenter.x < screenW * 0.25f) // Объект в левой четверти экрана
        {
            pivotX = 0f; // Тултип растет вправо
            spawnPosition.x = corners[2].x + distanceToTarget; // Правая граница объекта
            isSide = true;
        }
        else // Объект в центре экрана
        {
            pivotX = 0.5f; // Тултип центрирован по X
            spawnPosition.x = targetCenter.x;
        }

        // 2. ВЕРТИКАЛЬНАЯ ЛОГИКА И ЦЕНТРОВКА
        if (isSide)
        {
            // Если тултип появился сбоку, выравниваем его строго по центру элемента по вертикали
            pivotY = 0.5f;
            spawnPosition.y = targetCenter.y;
        }
        else
        {
            // Если тултип сверху или снизу от объекта
            if (targetCenter.y > screenH * 0.5f) // Объект в верхней части экрана
            {
                pivotY = 1f; // Тултип растет вниз
                spawnPosition.y = corners[0].y - distanceToTarget; // Нижняя граница объекта
            }
            else // Объект в нижней части экрана
            {
                pivotY = 0f; // Тултип растет вверх
                spawnPosition.y = corners[1].y + distanceToTarget; // Верхняя граница объекта
            }
        }

        // Применяем настройки
        _rectTransform.pivot = new Vector2(pivotX, pivotY);
        var canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        float width = _rectTransform.rect.width * scale;
        float height = _rectTransform.rect.height * scale;
        spawnPosition.x = Mathf.Clamp(spawnPosition.x,
            screenMargin + width * pivotX, screenW - screenMargin - width * (1f - pivotX));
        spawnPosition.y = Mathf.Clamp(spawnPosition.y,
            screenMargin + height * pivotY, screenH - screenMargin - height * (1f - pivotY));
        _rectTransform.position = spawnPosition;
    }

    private void Fade(float targetAlpha)
    {
        if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
        if (!isActiveAndEnabled)
        {
            _fadeRoutine = null;
            if (_canvasGroup != null) _canvasGroup.alpha = targetAlpha;
            return;
        }
        _fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha));
    }

    private void PositionVertically()
    {
        var parent = _rectTransform.parent as RectTransform;
        if (parent == null) return;
        var canvas = GetComponentInParent<Canvas>();
        var targetCanvas = _currentTarget.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Camera targetCamera = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? targetCanvas.worldCamera : null;
        float scale = canvas != null ? Mathf.Max(.01f, canvas.rootCanvas.scaleFactor) : 1f;
        _currentTarget.GetWorldCorners(_targetCorners);
        Vector2 left = RectTransformUtility.WorldToScreenPoint(targetCamera, _targetCorners[0]);
        Vector2 right = RectTransformUtility.WorldToScreenPoint(targetCamera, _targetCorners[3]);
        float halfWidth = _rectTransform.rect.width * scale * .5f;
        float margin = screenMargin * scale;
        float height = _rectTransform.rect.height * scale;
        float gap = distanceToTarget * scale;
        float below = Mathf.Min(left.y, right.y) - gap;
        float topLeft = RectTransformUtility.WorldToScreenPoint(targetCamera, _targetCorners[1]).y;
        float topRight = RectTransformUtility.WorldToScreenPoint(targetCamera, _targetCorners[2]).y;
        bool placeAbove = _alwaysAbove || below - height < margin;
        float bottom = placeAbove ? Mathf.Max(topLeft, topRight) + gap : below - height;
        bottom = Mathf.Clamp(bottom, margin, Mathf.Max(margin, Screen.height - margin - height));
        Vector2 screen = new Vector2(
            Mathf.Clamp((left.x + right.x) * .5f, margin + halfWidth, Screen.width - margin - halfWidth),
            bottom + height);
        screen.x = Mathf.Round(screen.x); screen.y = Mathf.Round(screen.y);
        _rectTransform.pivot = new Vector2(.5f, 1);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, camera, out var local);
        _rectTransform.localPosition = new Vector3(local.x, local.y, 0);
    }

    private IEnumerator FadeRoutine(float target)
    {
        while (!Mathf.Approximately(_canvasGroup.alpha, target))
        {
            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, target, Time.unscaledDeltaTime * fadeSpeed);
            yield return null;
        }
    }
}
