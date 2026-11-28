using System.Collections.Generic;
using System.Linq;
using GameFoundation.MetaProgression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class PortalPopupView
    {
        private const int IconsPerLine = 5;
        private readonly List<(ResourceType type, Button button)> resourceIcons = new();
        private readonly List<(Image background, TMP_Text label)> frequencyRows = new();
        private ScrollRect frequencyList;
        private Image frequencyRowTemplate;

        private void InstallResourceGroups()
        {
            var root = resourceList.transform;
            frequencyList = root.Find("Frequency list").GetComponent<ScrollRect>();
            frequencyRowTemplate = root.Find("Frequency row template").GetComponent<Image>();
            var iconTemplate = root.Find("Resource icon template").GetComponent<Button>();
            foreach (var resource in DayCycleService.GetPortalLocations().SelectMany(place => place.Resources)
                .Select(hint => hint.resource).Where(resource => resource != null).Distinct())
                AddIcon(resource, resource.Id, resource.resourceIcon);
            AddIcon(null, "Empty Hex", FieldExpedition.Settings.emptyHexIcon);

            void AddIcon(ResourceType resource, string id, Sprite sprite)
            {
                var button = Instantiate(iconTemplate, frequencyList.content);
                button.name = id;
                ResourceIconSizing.Apply(button.transform.Find("Icon").GetComponent<Image>(), sprite);
                resourceIcons.Add((resource, button));
            }
        }

        private void RefreshResourceGroups(PortalLocationDefinition place, float emptyPercent)
        {
            var visible = new List<((ResourceType type, Button button) icon, (string key, string text) grade)>();
            foreach (var icon in resourceIcons)
            {
                icon.button.gameObject.SetActive(false);
                if (icon.type == null)
                    visible.Add((icon, PortalResourceAbundance.ForPercentage(emptyPercent)));
                else
                {
                    var hint = place.Resources.FirstOrDefault(h => h.resource == icon.type);
                    if (hint != null && hint.abundanceKey != "base.portal.abundance.absent")
                        visible.Add((icon, (hint.abundanceKey, hint.fallbackAbundance)));
                }
            }
            var groups = visible.GroupBy(entry => entry.grade.key)
                .OrderByDescending(g => PortalResourceAbundance.Rank(g.Key)).ToArray();
            frequencyList.verticalNormalizedPosition = 1;
            int Lines(int count) => (count + IconsPerLine - 1) / IconsPerLine;
            int lines = groups.Sum(group => Lines(group.Count()));
            float lineHeight = Mathf.Clamp(frequencyList.viewport.rect.height / Mathf.Max(1, lines), 46, 51);
            float top = 0;
            for (int i = 0; i < groups.Length; i++)
            {
                var group = groups[i];
                if (i == frequencyRows.Count)
                {
                    var background = Instantiate(frequencyRowTemplate, frequencyList.content);
                    background.rectTransform.anchorMin = background.rectTransform.anchorMax = new Vector2(.5f, 1);
                    background.color = i % 2 == 0 ? new Color(.17f, .14f, .195f) : new Color(.135f, .11f, .16f);
                    frequencyRows.Add((background, background.GetComponentInChildren<TMP_Text>(true)));
                }
                var (band, label) = frequencyRows[i];
                band.gameObject.SetActive(true);
                band.name = group.Key;
                label.text = Tr(group.Key, group.First().grade.text);
                label.color = PortalResourceAbundance.ColorFor(group.Key);
                float height = lineHeight * Lines(group.Count());
                band.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height - 1);
                band.rectTransform.anchoredPosition = new Vector2(0, -top - height * .5f);
                top += height;

                int index = 0;
                foreach (var entry in group)
                {
                    var (resource, button) = entry.icon;
                    var cell = (RectTransform)button.transform;
                    cell.SetParent(band.transform, false);
                    cell.SetSiblingIndex(index + 1); // The frequency label is the first child.
                    cell.anchoredPosition = new Vector2(-24 + index % IconsPerLine * 51,
                        height * .5f - (index / IconsPerLine + .5f) * lineHeight);
                    string name = resource != null ? resource.DisplayName : Tr("field.hex.empty", "Пустой гекс");
                    BaseDisabledButtonHint.Set(button, BaseDisabledButtonHint.Reason.Resources, actionDetail: name);
                    button.gameObject.SetActive(true);
                    index++;
                }
            }
            for (int i = groups.Length; i < frequencyRows.Count; i++)
                frequencyRows[i].background.gameObject.SetActive(false);
            frequencyList.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top);
        }
    }
}
