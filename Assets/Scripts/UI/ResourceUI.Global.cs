using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public partial class ResourceUI
{
    [Serializable]
    private sealed class GlobalResourceCell
    {
        public ResourceType resource;
        public TextMeshProUGUI count;
        public UnityEngine.UI.Image icon;
        [NonSerialized] public bool initialized, hasAmount;
        [NonSerialized] public int lastAmount;
        [NonSerialized] public Vector3 originalScale;
        [NonSerialized] public Color originalColor;
        [NonSerialized] public Coroutine animation;
    }

    [SerializeField] private GameObject globalTooltipPrefab;
    [SerializeField] private List<GlobalResourceCell> globalCells = new();
    private Coroutine _waitForResources;
    private RectTransform resourceStrip, leftOuterCap, rightOuterCap;
    private Canvas resourceCanvas;
    private GameFoundation.Quests.QuestDefinition tribute;
    private RectTransform tributeBadge;
    private TMP_Text tributeTitle, tributeAmount, tributeDays;
    private int shownTributeAmount = -1, shownTributeDays = -1;
    private string tributeLanguage;
    private UnityEngine.UI.Button tributeFocus;
    private int tributeHintDays = -1, tributeHintResidents, tributeHintCarts;
    private readonly Vector3[] resourceBounds = new Vector3[4];

    public UnityEngine.UI.Image GetResourceIcon(ResourceType resource)
    {
        foreach (var cell in globalCells)
            if (cell != null && cell.resource == resource) return cell.icon;
        return null;
    }

    private void EnableGlobalResources()
    {
        if (gameObject.scene.name == "Base")
            tribute = Resources.Load<GameFoundation.Quests.QuestDefinition>("Quests/Royal Tribute");
        CenterGlobalResourceStrip();
        foreach (var cell in globalCells)
        {
            if (cell?.count == null) continue;
            if (!cell.initialized)
            {
                cell.originalScale = cell.count.transform.localScale;
                cell.originalColor = cell.count.color;
                cell.initialized = true;
            }
            cell.hasAmount = false;
        }
        GlobalResourceManager.OnResourceChanged += UpdateGlobalResource;
        GameFoundation.Base.BuildingUpgradeService.Changed += RefreshHousingCount;
        GameFoundation.Base.CraftProduction.Changed += RefreshHousingCount;
        if (TooltipManager.Instance == null && globalTooltipPrefab != null)
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                Instantiate(globalTooltipPrefab, canvas.transform).transform.SetAsLastSibling();
        }
        if (_waitForResources != null) StopCoroutine(_waitForResources);
        _waitForResources = StartCoroutine(WaitForGlobalResources());
    }

    private void CenterGlobalResourceStrip()
    {
        var rect = resourceStrip = (RectTransform)transform;
        resourceCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
        if (TryGetComponent<GameFoundation.UI.BesideMilitaryPanel>(out var militaryAlignment))
            militaryAlignment.enabled = false;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
        // The two outer caps frame the whole strip. The inner edge uses a compact connector.
        if (rect.Find("Human") is RectTransform human && rect.Find("Crown") is RectTransform firstResource &&
            rect.Find("Human Left Cap") is RectTransform humanLeft && rect.Find("Human Right Cap") is RectTransform humanRight &&
            rect.Find("Left Cap") is RectTransform innerCap && rect.Find("Right Cap") is RectTransform outerRight)
        {
            var connector = Resources.Load<Sprite>("UI/Resource Strip Connector");
            if (connector != null)
            {
                const float humanWidth = 272f;
                float extraWidth = Mathf.Max(0, humanWidth - human.rect.width);
                if (extraWidth > 0 && human.Find("Count") is RectTransform count)
                {
                    human.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, humanWidth);
                    count.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, count.rect.width + extraWidth);
                    count.anchoredPosition += Vector2.right * (extraWidth * .5f);
                }
                const float connectorGap = 24f;
                float edge = human.anchoredPosition.x + human.rect.width * (1f - human.pivot.x);
                float shift = edge + connectorGap - firstResource.anchoredPosition.x;
                foreach (var cell in globalCells)
                    if (cell?.icon != null && cell.icon.transform.parent is RectTransform cellRect && cellRect != human)
                        cellRect.anchoredPosition += new Vector2(shift, 0);
                humanRight.gameObject.SetActive(false);
                var connectorImage = innerCap.GetComponent<UnityEngine.UI.Image>();
                ResourceIconSizing.Apply(connectorImage, connector);
                innerCap.anchorMin = innerCap.anchorMax = new Vector2(0, 1);
                innerCap.pivot = new Vector2(0, 1);
                innerCap.localScale = Vector3.one;
                innerCap.anchoredPosition = new Vector2(edge, human.anchoredPosition.y);
                SetOuterResourceCaps(rect, humanLeft, outerRight);
                return;
            }
        }
        SetOuterResourceCaps(rect, rect.Find("Left Cap") as RectTransform, rect.Find("Right Cap") as RectTransform);
    }

    private void SetOuterResourceCaps(RectTransform rect, RectTransform left, RectTransform right)
    {
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        var corners = new Vector3[4];
        foreach (var cell in globalCells)
        {
            if (cell?.icon == null || !(cell.icon.transform.parent is RectTransform cellRect) ||
                !cellRect.gameObject.activeSelf) continue;
            cellRect.GetWorldCorners(corners);
            min = Mathf.Min(min, rect.InverseTransformPoint(corners[0]).x);
            max = Mathf.Max(max, rect.InverseTransformPoint(corners[2]).x);
        }
        if (min <= max && left != null && right != null)
        {
            left.anchorMin = left.anchorMax = right.anchorMin = right.anchorMax = new Vector2(0, 1);
            float y = left.anchoredPosition.y;
            left.pivot = right.pivot = new Vector2(1, 1);
            left.anchoredPosition = new Vector2(min - rect.rect.xMin, y);
            right.GetComponent<UnityEngine.UI.Image>().sprite = left.GetComponent<UnityEngine.UI.Image>().sprite;
            right.localScale = new Vector3(-1, 1, 1);
            right.sizeDelta = left.sizeDelta;
            right.anchoredPosition = new Vector2(max - rect.rect.xMin, y);
            right.gameObject.SetActive(true);
        }
        leftOuterCap = left;
        rightOuterCap = right;
        AlignResourceStripToScreen();
    }

    private void LateUpdate()
    {
        RefreshTributeBadge();
        AlignResourceStripToScreen();
    }

    private void RefreshTributeBadge()
    {
        if (tribute == null || leftOuterCap == null || tribute.requirements.Count == 0) return;
        int deadline = GameFoundation.Quests.QuestProgress.DeadlineDay(tribute);
        bool visible = !GameFoundation.PlaytestSettings.TutorialsAndQuestsDisabled &&
            deadline > 0 && GameFoundation.Quests.QuestProgress.IsAccepted(tribute);
        if (visible && tributeBadge == null) CreateTributeBadge();
        if (tributeBadge == null) return;
        if (tributeBadge.gameObject.activeSelf != visible) tributeBadge.gameObject.SetActive(visible);
        if (!visible) return;

        int amount = GameFoundation.Quests.RoyalTributeService.Required(tribute, tribute.requirements[0]);
        int days = Mathf.Max(0, deadline - (GameFoundation.MetaProgression.DayCycleService.Instance?.Day ?? 1));
        if (shownTributeAmount != amount) { shownTributeAmount = amount; tributeAmount.text = amount.ToString(); }
        if (shownTributeDays != days) { shownTributeDays = days; tributeDays.text = days.ToString(); }
        string language = GameFoundation.Localization.LocalizationService.Instance?.Language ?? "ru";
        bool languageChanged = tributeLanguage != language;
        if (languageChanged)
        {
            tributeLanguage = language;
            tributeTitle.text = language switch
            {
                "ru" => "Дань", "de" => "Tribut", "fr" => "Tribut", "it" => "Tributo",
                "es-ES" => "Tributo", "pt-BR" => "Tributo", "zh-Hans" => "贡赋", _ => "Tribute"
            };
        }
        int residents = GameFoundation.Quests.RoyalTributeService.ResidentDebt;
        int carts = GameFoundation.Quests.RoyalTributeService.CartDebt;
        if (tributeHintDays != days || tributeHintResidents != residents || tributeHintCarts != carts || languageChanged)
        {
            tributeHintDays = days;
            tributeHintResidents = residents;
            tributeHintCarts = carts;
            bool russian = language == "ru";
            string dayWord = days % 100 is >= 11 and <= 14 ? "дней" :
                days % 10 == 1 ? "день" : days % 10 is >= 2 and <= 4 ? "дня" : "дней";
            string detail = russian
                ? $"Дань королю: через {days} {dayWord}\n\nШтраф при нехватке руды: конфискация всех запасов (у вас останутся телеги и люди).\nА также вы потеряете {tribute.penaltyAmount} влияния."
                : $"Royal tribute: in {days} {(days == 1 ? "day" : "days")}\n\nIf ore is short, your supplies are seized (you keep your carts and people).\nYou also lose {tribute.penaltyAmount} influence.";
            if (residents > 0) detail += TributeTooltip.Surcharge(residents, "TributeAidPeopleIcon", russian);
            if (carts > 0) detail += TributeTooltip.Surcharge(carts, "TributeAidCartIcon", russian);
            GameFoundation.Base.BaseDisabledButtonHint.Set(tributeFocus,
                GameFoundation.Base.BaseDisabledButtonHint.Reason.Resources, actionDetail: detail,
                inlineIcons: TributeTooltip.Icons(tribute.requirements[0].resource));
        }
        var edge = resourceStrip.InverseTransformPoint(leftOuterCap.TransformPoint(leftOuterCap.rect.min));
        tributeBadge.position = resourceStrip.TransformPoint(new Vector3(edge.x - 12f, resourceStrip.rect.yMax, 0));
    }

    private void CreateTributeBadge()
    {
        var journal = FindAnyObjectByType<JournalHudLayout>(FindObjectsInactive.Include);
        if (journal == null || !journal.TryGetComponent<UnityEngine.UI.Image>(out var source)) return;
        var badge = new GameObject("Royal Tribute HUD", typeof(RectTransform));
        tributeBadge = (RectTransform)badge.transform;
        tributeBadge.SetParent(journal.transform.parent, false);
        tributeBadge.SetAsFirstSibling();
        tributeBadge.pivot = new Vector2(1f, 1f);
        tributeBadge.sizeDelta = new Vector2(152f, 150f);
        var hit = badge.AddComponent<UnityEngine.UI.Image>();
        hit.color = Color.clear;
        tributeFocus = badge.AddComponent<UnityEngine.UI.Button>();
        tributeFocus.targetGraphic = hit;
        tributeFocus.transition = UnityEngine.UI.Selectable.Transition.None;
        var background = new GameObject("Journal frame", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var frame = (RectTransform)background.transform;
        frame.SetParent(tributeBadge, false);
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        frame.offsetMin = frame.offsetMax = Vector2.zero;
        frame.localRotation = Quaternion.Euler(0, 0, 180);
        var image = background.GetComponent<UnityEngine.UI.Image>();
        var sprite = source.sprite;
        // Keep the journal trim intact. Only the centre of the dark panel may stretch.
        float verticalBorder = Mathf.Floor((sprite.rect.height - 2f) * .5f);
        image.sprite = Sprite.Create(sprite.texture, sprite.rect, new Vector2(.5f, .5f),
            sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect,
            new Vector4(sprite.border.x, verticalBorder, sprite.border.z, verticalBorder));
        image.color = source.color;
        image.type = UnityEngine.UI.Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        image.raycastTarget = false;
        var font = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
        TMP_Text Label(string name, float x, float y, float width)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(tributeBadge, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(width, 30f);
            label.font = font;
            label.fontSize = 24;
            label.color = new Color32(241, 222, 171, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
        tributeTitle = Label("Tribute", 0, -37, 140);
        tributeTitle.fontSize = 20;
        tributeAmount = Label("Ore amount", 24, -77, 70);
        tributeDays = Label("Days remaining", 24, -117, 70);
        var resource = tribute.requirements[0].resource;
        var icon = new GameObject("Ore icon", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        icon.transform.SetParent(tributeBadge, false);
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(.5f, 1f);
        icon.rectTransform.anchoredPosition = new Vector2(-28, -77);
        icon.raycastTarget = false;
        ResourceIconSizing.Apply(icon, GetResourceIcon(resource)?.sprite ?? resource.resourceIcon);
        var dayIcon = new GameObject("Day and night", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        dayIcon.transform.SetParent(tributeBadge, false);
        dayIcon.rectTransform.anchorMin = dayIcon.rectTransform.anchorMax = new Vector2(.5f, 1f);
        dayIcon.rectTransform.anchoredPosition = new Vector2(-28, -117);
        dayIcon.raycastTarget = false;
        ResourceIconSizing.Apply(dayIcon, Resources.Load<Sprite>("UI/Tribute Days"));
    }

    private void AlignResourceStripToScreen()
    {
        if (resourceCanvas == null || leftOuterCap == null || rightOuterCap == null ||
            !(resourceStrip.parent is RectTransform parent)) return;

        Camera camera = resourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : resourceCanvas.worldCamera;
        leftOuterCap.GetWorldCorners(resourceBounds);
        float left = ScreenEdge(camera, false);
        if (tributeBadge != null && tributeBadge.gameObject.activeSelf)
        {
            tributeBadge.GetWorldCorners(resourceBounds);
            left = Mathf.Min(left, ScreenEdge(camera, false));
        }
        rightOuterCap.GetWorldCorners(resourceBounds);
        float right = ScreenEdge(camera, true);
        var midpoint = resourceCanvas.pixelRect.center;
        float currentX = (left + right) * .5f;
        if (Mathf.Abs(midpoint.x - currentX) < .05f) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, midpoint, camera, out var target) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(currentX, midpoint.y), camera, out var current))
        {
            var previous = resourceStrip.position;
            resourceStrip.anchoredPosition += new Vector2(target.x - current.x, 0);
            if (tributeBadge != null) tributeBadge.position += resourceStrip.position - previous;
        }
    }

    private float ScreenEdge(Camera camera, bool right)
    {
        float edge = right ? float.NegativeInfinity : float.PositiveInfinity;
        foreach (var corner in resourceBounds)
        {
            float x = RectTransformUtility.WorldToScreenPoint(camera, corner).x;
            edge = right ? Mathf.Max(edge, x) : Mathf.Min(edge, x);
        }
        return edge;
    }

    private IEnumerator WaitForGlobalResources()
    {
        while (GlobalResourceManager.Instance == null)
            yield return null;
        foreach (var cell in globalCells)
            if (cell?.resource != null && cell.count != null)
            {
                cell.lastAmount = GlobalResourceManager.Instance.GetResourceAmount(cell.resource);
                cell.hasAmount = true;
                cell.count.text = FormatGlobalCount(cell.resource, cell.lastAmount);
            }
        _waitForResources = null;
    }

    private void DisableGlobalResources()
    {
        foreach (var cell in globalCells)
        {
            if (cell == null) continue;
            if (cell.animation != null) StopCoroutine(cell.animation);
            cell.animation = null;
            if (cell.count != null && cell.initialized)
            {
                cell.count.transform.localScale = cell.originalScale;
                cell.count.color = cell.originalColor;
            }
        }
        GlobalResourceManager.OnResourceChanged -= UpdateGlobalResource;
        GameFoundation.Base.BuildingUpgradeService.Changed -= RefreshHousingCount;
        GameFoundation.Base.CraftProduction.Changed -= RefreshHousingCount;
        if (_waitForResources != null)
        {
            StopCoroutine(_waitForResources);
            _waitForResources = null;
        }
    }

    private void UpdateGlobalResource(ResourceType type, int amount)
    {
        foreach (var cell in globalCells)
            if (cell?.resource == type && cell.count != null)
            {
                cell.count.text = FormatGlobalCount(type, amount);
                if (cell.hasAmount && amount != cell.lastAmount && isActiveAndEnabled)
                {
                    if (cell.animation != null) StopCoroutine(cell.animation);
                    cell.animation = StartCoroutine(AnimateCount(cell.count, cell.originalScale, cell.originalColor,
                        amount > cell.lastAmount ? IncreaseColor : DecreaseColor));
                }
                cell.lastAmount = amount;
                cell.hasAmount = true;
            }
    }

    private static string FormatGlobalCount(ResourceType type, int amount)
    {
        var housing = GameFoundation.Base.BuildingUpgradeService.Catalog?.Find("housing");
        return housing != null && type == housing.capacityResource
            ? $"{amount} / {GameFoundation.Base.BuildingUpgradeService.Capacity("housing")} ({GameFoundation.Base.CraftProduction.FreeResidents(type)})"
            : amount.ToString();
    }

    private void RefreshHousingCount()
    {
        var human = GameFoundation.Base.BuildingUpgradeService.Catalog?.Find("housing")?.capacityResource;
        if (human != null && GlobalResourceManager.Instance != null)
            UpdateGlobalResource(human, GlobalResourceManager.Instance.GetResourceAmount(human));
    }
}
