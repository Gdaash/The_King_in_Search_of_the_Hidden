using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>Positions visible building buttons beside the PSD artwork and applies the unbuilt material.</summary>
    public sealed class WorldBuildingButton : MonoBehaviour
    {
        [SerializeField, HideInInspector] private string artworkRoot = "Base Scene Artwork";
        [Tooltip("Keep the position authored in the scene for World Space buttons.")]
        [SerializeField] private bool manuallyPositioned;
        [SerializeField, HideInInspector] private string[] artworkLayers;
        [SerializeField] private Transform artworkReference;
        [SerializeField] private SpriteRenderer[] artworkSprites;
        [SerializeField] private GameObject buildingLabel;
        [SerializeField] private Vector2 constructionPixelPosition;
        [SerializeField] private Vector2 buttonSize = new(236, 64);
        [SerializeField] private Vector2 documentSize = new(640, 480);
        [SerializeField] private Vector2 upgradeOffset = new(0, -86);
        [Tooltip("Shared lit material used by every unbuilt building. Edit its Tint to change all buildings together.")]
        [SerializeField] private Material unbuiltMaterial;
        [SerializeField] private BaseBuildingConstruction construction;
        [SerializeField] private RectTransform constructionButton;
        [SerializeField] private RectTransform upgradeButton;
        [SerializeField] private RectTransform actionMarker;
        private readonly List<SpriteRenderer> sprites = new();
        private readonly List<Material> originalMaterials = new();
        private RectTransform rect;
        private Transform artwork;
        private bool residentHintVisible;
        public GameObject PointerTarget => !Built && constructionButton != null ? constructionButton.gameObject : gameObject;
        internal bool TryGetVisibleBounds(out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var sprite in sprites)
            {
                if (sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy) continue;
                if (found) bounds.Encapsulate(sprite.bounds);
                else bounds = sprite.bounds;
                found = true;
            }
            return found;
        }
        internal bool AcceptsMapInput => construction == null || !construction.DistrictInterior;
        private bool Built => construction == null || construction.IsBuilt;

        private void Awake() => Resolve();
        private void OnEnable() { BuildingUpgradeService.Changed += Refresh; }
        private void Start() { Refresh(); UpdatePosition(); }
        private void OnDisable() { BuildingUpgradeService.Changed -= Refresh; TooltipManager.Instance?.HideFor(rect); residentHintVisible = false; }
        public void Resolve()
        {
            rect = (RectTransform)transform;
            artwork = artworkReference;
            sprites.Clear(); originalMaterials.Clear();
            foreach (var sprite in artworkSprites ?? System.Array.Empty<SpriteRenderer>())
            {
                if (sprite == null) continue;
                var hit = sprite.GetComponent<WorldBuildingHitArea>();
                if (hit != null) hit.Owner = null;
                sprites.Add(sprite); originalMaterials.Add(sprite.sharedMaterial);
            }
        }
        private void Refresh()
        {
            bool built = Built;
            for (int i = 0; i < sprites.Count; i++)
            {
                sprites[i].gameObject.SetActive(true);
                sprites[i].sharedMaterial = !built && unbuiltMaterial != null ? unbuiltMaterial : originalMaterials[i];
            }
            bool showControl = built && AcceptsMapInput;
            if (TryGetComponent<Image>(out var image)) { image.enabled = showControl; image.raycastTarget = showControl; }
            if (TryGetComponent<Button>(out var button) && button.targetGraphic != null)
                button.targetGraphic.enabled = showControl;
            if (buildingLabel != null) buildingLabel.SetActive(showControl);
        }
        private void LateUpdate()
        {
            if (rect == null) Resolve();
            UpdatePosition();
            RefreshResidentHint();
        }

        private void RefreshResidentHint()
        {
            if (construction == null || construction.BuildingId != "magic_library") return;
            bool hovered = false;
            if (AcceptsMapInput && !GameFoundation.UI.PopupMotion.AnyOpen && Camera.main != null &&
                (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
            {
                Vector2 point = Camera.main.ScreenToWorldPoint(GameFoundation.InputSupport.PlayerInput.mousePosition);
                foreach (var sprite in sprites)
                {
                    if (sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy) continue;
                    var hit = sprite.GetComponent<PolygonCollider2D>();
                    if (hit != null && hit.OverlapPoint(point)) { hovered = true; break; }
                }
            }
            if (hovered && !residentHintVisible)
                TooltipManager.Instance?.Show(GameFoundation.Base.PortalPopupView.Tr("base.magic_tower.resident", "Здесь живёт Стайк Пью."), rect, followPointer: true);
            else if (!hovered && residentHintVisible) TooltipManager.Instance?.HideFor(rect);
            residentHintVisible = hovered && TooltipManager.Instance != null;
        }
        private float ScreenScale => Mathf.Min(Screen.width / documentSize.x, Screen.height / documentSize.y);
        private Vector2 PixelToScreen(Vector2 p) =>
            (new Vector2(Screen.width, Screen.height) - documentSize * ScreenScale) * .5f +
            new Vector2(p.x, documentSize.y - p.y) * ScreenScale;
        private Vector2 LocalPoint(RectTransform parent, Vector2 screen)
        {
            var canvas = GetComponentInParent<Canvas>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen,
                canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null, out var local);
            return local;
        }
        public void UpdatePosition()
        {
            if (manuallyPositioned) return;
            if (rect == null || artwork == null || sprites.Count == 0) return;
            var parent = rect.parent as RectTransform;
            if (parent == null) return;
            Vector2 constructionScreen = PixelToScreen(constructionPixelPosition);
            rect.localPosition = LocalPoint(parent, constructionScreen);
            rect.sizeDelta = buttonSize;
            if (constructionButton != null) constructionButton.anchoredPosition = Vector2.zero;
            if (upgradeButton != null) upgradeButton.anchoredPosition = upgradeOffset;
            if (actionMarker != null) actionMarker.anchoredPosition = new Vector2(8, 8);
        }
    }
}
