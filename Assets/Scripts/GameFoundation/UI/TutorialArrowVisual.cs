using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.UI
{
    // The anchor follows the target in its own coordinate system. Only the overlay draws the sprite.
    [DefaultExecutionOrder(31000)]
    internal sealed class TutorialArrowVisual : MonoBehaviour
    {
        private static Canvas overlay;
        private readonly Vector3[] corners = new Vector3[4];
        private Canvas sourceCanvas;
        private Image image;
        internal RectTransform Anchor { get; private set; }

        internal static TutorialArrowVisual Create(Transform parent, bool inWorld = false)
        {
            var sprite = Resources.Load<Sprite>("UI/Tutorial Arrow");
            if (sprite == null) return null;
            var anchor = new GameObject("Tutorial arrow", typeof(RectTransform)).GetComponent<RectTransform>();
            anchor.SetParent(parent, false);
            anchor.sizeDelta = inWorld ? (Vector2)sprite.bounds.size : sprite.rect.size * 2;
            var guide = anchor.gameObject.AddComponent<TutorialArrowVisual>();
            guide.Anchor = anchor;
            guide.sourceCanvas = inWorld ? null : parent.GetComponentInParent<Canvas>()?.rootCanvas;
            if (overlay == null)
            {
                overlay = new GameObject("Tutorial arrows", typeof(Canvas)).GetComponent<Canvas>();
                overlay.renderMode = RenderMode.ScreenSpaceOverlay;
                overlay.sortingOrder = 32751;
                overlay.pixelPerfect = true;
            }
            guide.image = new GameObject("Arrow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            guide.image.transform.SetParent(overlay.transform, false);
            guide.image.sprite = sprite;
            guide.image.material = Graphic.defaultGraphicMaterial;
            guide.image.raycastTarget = false;
            guide.image.enabled = false;
            return guide;
        }

        private void LateUpdate()
        {
            if (image == null || Anchor == null) return;
            bool screenSpace = sourceCanvas != null && sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay;
            var camera = screenSpace ? null : sourceCanvas != null && sourceCanvas.worldCamera != null ? sourceCanvas.worldCamera : Camera.main;
            float depth = camera != null ? camera.WorldToScreenPoint(Anchor.position).z : 0;
            image.enabled = !GameFoundation.Settings.GameMenuController.IsOpen &&
                !MetaProgression.PortalCloudTransition.IsLoading &&
                (screenSpace || (camera != null && depth >= camera.nearClipPlane && depth <= camera.farClipPlane));
            if (!image.enabled) return;
            Anchor.GetWorldCorners(corners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var topLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
            var topRight = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            var across = topRight - topLeft;
            var rect = image.rectTransform;
            rect.position = (bottomLeft + topRight) * .5f;
            rect.sizeDelta = new Vector2(across.magnitude, (topLeft - bottomLeft).magnitude);
            rect.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg);
        }

        private void OnDisable() { if (image != null) image.enabled = false; }
        private void OnDestroy() { if (image != null) Destroy(image.gameObject); }
    }
}
