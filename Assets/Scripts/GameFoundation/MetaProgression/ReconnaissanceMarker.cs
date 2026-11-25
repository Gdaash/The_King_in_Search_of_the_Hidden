using UnityEngine;

namespace GameFoundation.MetaProgression
{
    internal sealed class ReconnaissanceMarker : MonoBehaviour
    {
        private HexBlocker hex;
        private SpriteRenderer icon;
        private Vector3 iconSize;

        internal static void Add(HexBlocker hex, ResourceType resource)
        {
            Add(hex,resource.resourceIcon);
        }

        internal static void Add(HexBlocker hex, Sprite sprite)
        {
            if (sprite == null) return;
            var cover = hex.GetComponentInChildren<SpriteRenderer>(true);
            var root = new GameObject("Reconnaissance marker");
            root.transform.SetParent(hex.transform, false);
            var marker = root.AddComponent<ReconnaissanceMarker>();
            marker.hex = hex;
            if (cover != null && cover.sprite != null)
            {
                var shade = CreateSprite(root.transform, "Hex shade", cover.sprite, cover.sortingLayerID, cover.sortingOrder + 1);
                shade.transform.position = cover.transform.position;
                shade.transform.rotation = cover.transform.rotation;
                shade.transform.localScale = root.transform.InverseTransformVector(cover.transform.TransformVector(Vector3.one));
                shade.color = new Color(.035f, .025f, .055f, .45f);
            }
            marker.icon = CreateSprite(root.transform, "Resource", sprite, cover != null ? cover.sortingLayerID : 0,
                cover != null ? cover.sortingOrder + 3 : 3);
            float scale = .85f / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            marker.iconSize = Vector3.one * scale;
            var halo = CreateSprite(root.transform, "Resource glow", sprite, marker.icon.sortingLayerID, marker.icon.sortingOrder - 1);
            halo.transform.localScale = marker.iconSize * 1.16f;
            halo.color = new Color(1f, .78f, .4f, .34f);
        }

        private void Update()
        {
            if (hex == null || hex.IsExplored) { Destroy(gameObject); return; }
            icon.transform.localScale = iconSize * (1f + .075f * Mathf.Sin(Time.unscaledTime * 2.1f));
        }

        private static SpriteRenderer CreateSprite(Transform parent, string name, Sprite sprite, int layer, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
