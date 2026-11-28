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

        internal void Show(RectTransform area, string value, float x, float top, float bottom)
        {
            if (string.IsNullOrWhiteSpace(value)) { Hide(); return; }
            if (frame == null)
            {
                frame = FieldControls.Rect(area, "Tutorial instruction", 0, 0, 0, 0);
                FieldControls.Frame(frame, FieldControls.Theme.popupPanelSprite).raycastTarget = false;
                text = FieldControls.Label(frame, "", 0, 0, 0, 0, 22);
            }
            frame.gameObject.SetActive(true);
            if (frame.GetSiblingIndex() != area.childCount - 1) frame.SetAsLastSibling();
            text.text = value;
            float width = Mathf.Min(area.rect.width - 32, Mathf.Clamp(text.preferredWidth + 36, 120, 360));
            float height = text.GetPreferredValues(value, width - 32, Mathf.Infinity).y + 22;
            text.rectTransform.sizeDelta = new Vector2(width - 32, height);
            frame.sizeDelta = new Vector2(width, height);
            float y = top + height * .5f + 8;
            if (y + height * .5f > area.rect.yMax - 6) y = bottom - height * .5f - 8;
            frame.position = area.TransformPoint(new Vector2(
                Mathf.Clamp(x, area.rect.xMin + width * .5f + 6, area.rect.xMax - width * .5f - 6),
                Mathf.Clamp(y, area.rect.yMin + height * .5f + 6, area.rect.yMax - height * .5f - 6)));
        }
    }
}
