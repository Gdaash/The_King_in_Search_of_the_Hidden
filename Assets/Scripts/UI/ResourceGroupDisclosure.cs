using System.Collections.Generic;
using GameFoundation.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class ResourceGroupDisclosure : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    [SerializeField] private RectTransform arrow, panel, itemTemplate;
    [SerializeField] private TMP_Text emptyLabel;
    private readonly List<(ResourceType resource, RectTransform row, TMP_Text amount)> items = new();
    private RectTransform header;
    private ResourceTooltipTrigger headerHint;
    private string groupName;
    private Button button;

    internal void Bind(RectTransform cell, string nameKey, string[] resources)
    {
        header = cell;
        groupName = nameKey;
        headerHint = cell.GetComponent<ResourceTooltipTrigger>();
        button = GetComponent<Button>();
        // Keep the list outside the header's hover area and button scale animation.
        panel.SetParent(cell.parent, false);
        panel.anchoredPosition = cell.anchoredPosition + new Vector2(cell.rect.width * .5f, -cell.rect.height - 4);
        foreach (string id in resources)
        {
            var resource = ResourceCatalog.Find(id);
            if (resource == null) continue;
            var row = Instantiate(itemTemplate, panel);
            row.name = id;
            ResourceIconSizing.Apply(row.Find("Icon").GetComponent<Image>(), resource.resourceIcon);
            row.GetComponent<ResourceTooltipTrigger>().Initialize(resource, row);
            items.Add((resource, row, row.Find("Amount").GetComponent<TMP_Text>()));
        }
        button.onClick.AddListener(Toggle);
        SetOpen(false);
    }

    private void Toggle() => SetOpen(!panel.gameObject.activeSelf);

    public void OnSelect(BaseEventData eventData) => headerHint?.OnSelect(eventData);
    public void OnDeselect(BaseEventData eventData) => headerHint?.OnDeselect(eventData);

    internal void SetOpen(bool open)
    {
        panel.gameObject.SetActive(open);
        arrow.localRotation = Quaternion.Euler(0, 0, open ? 0 : 180);
        headerHint.Initialize(groupName, open ? panel : header);
        if (!open) return;
        TooltipManager.Instance?.ApplyBackground(panel.GetComponent<Image>());
        Refresh();
    }

    internal void Refresh()
    {
        if (!panel.gameObject.activeSelf || GlobalResourceManager.Instance == null) return;
        int visible = 0;
        RectTransform last = null;
        foreach (var (resource, row, amount) in items)
        {
            int stock = GlobalResourceManager.Instance.GetResourceAmount(resource);
            if (stock <= 0 && EventSystem.current?.currentSelectedGameObject == row.gameObject)
                button.Select();
            row.gameObject.SetActive(stock > 0);
            if (stock <= 0) continue;
            row.anchoredPosition = new Vector2(visible % 2 == 0 ? -54 : 54, -34 - visible / 2 * 50);
            amount.text = stock.ToString();
            last = row;
            visible++;
        }
        if (visible % 2 == 1) last.anchoredPosition = new Vector2(0, last.anchoredPosition.y);
        emptyLabel.gameObject.SetActive(visible == 0);
        if (visible == 0) emptyLabel.text = GameText.Get("Нет в запасе");
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, visible == 0 ? 58 : 18 + ((visible + 1) / 2) * 50);
    }

    private void OnEnable()
    {
        if (LocalizationService.Instance != null) LocalizationService.Instance.LanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        if (LocalizationService.Instance != null) LocalizationService.Instance.LanguageChanged -= Refresh;
        if (header != null && panel != null) SetOpen(false);
    }
}
