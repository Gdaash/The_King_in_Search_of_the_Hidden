using UnityEngine;

namespace GameFoundation.UI
{
    /// <summary>Keeps an authored window inside its full-screen Canvas, including ultrawide views.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CanvasWindowFit : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float margin = 20f;
        [SerializeField, Min(0f)] private float footerSpace;
        private RectTransform window;
        private RectTransform canvasRect;
        private ResourceUI resourceHud;
        private readonly Vector3[] hudCorners = new Vector3[4];

        private void OnEnable() => Fit();
        private void LateUpdate() => Fit();
        public void ReserveFooter(float height) { if (!Mathf.Approximately(footerSpace, height)) footerSpace = height; }
        public void Fit()
        {
            if (window == null) window = (RectTransform)transform;
            if (canvasRect == null) canvasRect = GetComponentInParent<Canvas>()?.rootCanvas.transform as RectTransform;
            if (canvasRect == null || window.rect.width <= 0 || window.rect.height <= 0) return;
            float bottom = canvasRect.rect.yMin + margin;
            float top = ResourceClearanceTop();
            float factor = Mathf.Clamp(Mathf.Min((canvasRect.rect.width - 2f * margin) / window.rect.width,
                (top - bottom) / (window.rect.height + 2f * footerSpace)), .01f, 1f);
            Vector3 scale = new(factor, factor, 1f);
            if (window.localScale != scale) window.localScale = scale;
            var center = canvasRect.InverseTransformPoint(window.TransformPoint(window.rect.center));
            float halfHeight = window.rect.height * factor * .5f;
            float target = Mathf.Min(canvasRect.rect.center.y, top - halfHeight);
            target = Mathf.Max(bottom + halfHeight + footerSpace * factor, target);
            window.position += canvasRect.TransformVector(new Vector3(0, target - center.y, 0));
        }

        private float ResourceClearanceTop()
        {
            float top = canvasRect.rect.yMax - margin;
            if (resourceHud == null || !resourceHud.isActiveAndEnabled)
                resourceHud = System.Array.Find(FindObjectsByType<ResourceUI>(FindObjectsSortMode.None),
                    hud => hud.isActiveAndEnabled && hud.DisplaysGlobalResources);
            if (resourceHud == null || !(resourceHud.transform is RectTransform hudRect)) return top;

            var hudCanvas = resourceHud.GetComponentInParent<Canvas>()?.rootCanvas;
            var popupCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            hudRect.GetWorldCorners(hudCorners);
            float hudBottom = float.PositiveInfinity;
            foreach (var corner in hudCorners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(hudCanvas?.worldCamera, corner);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, point, popupCanvas?.worldCamera, out var local))
                    hudBottom = Mathf.Min(hudBottom, local.y);
            }
            return Mathf.Min(top, hudBottom - margin);
        }

        internal static void CenterVertically(RectTransform window, RectTransform canvasRect)
        {
            if (canvasRect == null || window == canvasRect) return;
            var center = canvasRect.InverseTransformPoint(window.TransformPoint(window.rect.center));
            float offset = canvasRect.rect.center.y - center.y;
            if (Mathf.Abs(offset) > .001f)
                window.position += canvasRect.TransformVector(new Vector3(0, offset, 0));
        }
    }
}
