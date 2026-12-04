using TMPro;
using UnityEngine;

namespace GameFoundation.Quests
{
    internal sealed class TutorialHintBubble
    {
        internal readonly Vector3[] Corners = new Vector3[4];
        private RectTransform frame;
        private TMP_Text text;
        internal void Hide() { if (frame != null) frame.gameObject.SetActive(false); }
        internal void Dispose() { if (frame != null) Object.Destroy(frame.gameObject); }

        private Vector2 Measure(RectTransform area, string value, float maxWidth)
        {
            if (frame == null)
            {
                frame = FieldControls.Rect(area, "Tutorial instruction", 0, 0, 0, 0);
                FieldControls.Frame(frame, FieldControls.Theme.popupPanelSprite).raycastTarget = false;
                text = FieldControls.Label(frame, "", 0, 0, 0, 0, 22);
            }
            frame.gameObject.SetActive(true);
            if (frame.GetSiblingIndex() != area.childCount - 1) frame.SetAsLastSibling();
            text.text = value;
            float width = Mathf.Min(maxWidth, Mathf.Clamp(text.preferredWidth + 36, 120, 360));
            float height = text.GetPreferredValues(value, width - 32, Mathf.Infinity).y + 22;
            text.rectTransform.sizeDelta = new Vector2(width - 32, height);
            frame.sizeDelta = new Vector2(width, height);
            return frame.sizeDelta;
        }

        internal void ShowBeside(RectTransform area, string value, Rect occupied, Vector2 arrow, Rect viewport, bool preferRight)
        {
            const float gap = 8, margin = 14;
            float spaceBeside = (preferRight ? viewport.xMax - occupied.xMax : occupied.xMin - viewport.xMin) - gap - margin;
            float maxWidth = spaceBeside >= 220 ? spaceBeside : viewport.width - margin * 2;
            var half = Measure(area, value, maxWidth) * .5f;
            float left = occupied.xMin - gap - half.x, right = occupied.xMax + gap + half.x;
            float xMin = viewport.xMin + margin + half.x, xMax = viewport.xMax - margin - half.x;
            float yMin = viewport.yMin + margin + half.y, yMax = viewport.yMax - margin - half.y;
            var center = new Vector2(Mathf.Clamp(arrow.x, xMin, xMax), Mathf.Clamp(arrow.y, yMin, yMax));
            if (preferRight && right <= xMax) center.x = right;
            else if (left >= xMin) center.x = left;
            else if (right <= xMax) center.x = right;
            else if (occupied.yMax + gap + half.y <= yMax) center.y = occupied.yMax + gap + half.y;
            else if (occupied.yMin - gap - half.y >= yMin) center.y = occupied.yMin - gap - half.y;
            else { Hide(); return; }
            frame.position = area.TransformPoint(center);
        }

        internal void Show(RectTransform area, string value, float x, float top, float bottom)
        {
            if (string.IsNullOrWhiteSpace(value)) { Hide(); return; }
            var size = Measure(area, value, area.rect.width - 32);
            float width = size.x, height = size.y;
            float y = top + height * .5f + 8;
            if (y + height * .5f > area.rect.yMax - 6) y = bottom - height * .5f - 8;
            frame.position = area.TransformPoint(new Vector2(
                Mathf.Clamp(x, area.rect.xMin + width * .5f + 6, area.rect.xMax - width * .5f - 6),
                Mathf.Clamp(y, area.rect.yMin + height * .5f + 6, area.rect.yMax - height * .5f - 6)));
        }
    }
}
