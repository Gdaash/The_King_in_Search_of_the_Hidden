using UnityEngine;

namespace GameFoundation.MetaProgression
{
    internal sealed class ReconnaissanceMarker : MonoBehaviour
    {
        private HexBlocker hex;
        private SpriteRenderer cover;
        private Color originalCoverColor;
        private bool coverTinted;
        private SpriteRenderer icon;
        private Vector3 iconSize;

        internal static void Add(HexBlocker hex, ResourceType resource)
        {
            Add(hex,resource.resourceIcon);
        }

        internal static void Add(HexBlocker hex, Sprite sprite)
        {
            if (sprite == null) return;
            var siblings = hex.GetComponentsInChildren<ReconnaissanceMarker>();
            var cover = hex.GetComponent<SpriteRenderer>();
            var root = new GameObject("Reconnaissance marker");
            root.transform.SetParent(hex.transform, false);
            var marker = root.AddComponent<ReconnaissanceMarker>();
            marker.hex = hex;
            if (siblings.Length == 0) marker.cover = cover;
            for (int i = 0; i <= siblings.Length; i++)
            {
                var current = i < siblings.Length ? siblings[i] : marker;
                current.transform.localPosition = Vector3.right * ((i - siblings.Length * .5f) * .68f);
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
            if (!coverTinted && cover != null && !hex.IsBlocked)
            {
                originalCoverColor = cover.color;
                cover.color = originalCoverColor * new Color(.57f, .56f, .58f, 1f);
                coverTinted = true;
            }
            icon.transform.localScale = iconSize * (1f + .075f * Mathf.Sin(Time.unscaledTime * 2.1f));
        }

        private void OnDisable()
        {
            if (!coverTinted || cover == null) return;
            // The cover can already be fading as the hex opens.
            originalCoverColor.a = cover.color.a;
            cover.color = originalCoverColor;
            coverTinted = false;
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
