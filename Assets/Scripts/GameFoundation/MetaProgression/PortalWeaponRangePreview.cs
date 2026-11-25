using System.Collections.Generic;
using GameFoundation.InputSupport;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace GameFoundation.MetaProgression
{
    /// <summary>Presentation only: the active weapon's actual targeting circle on the world's 32-pixel grid.</summary>
    [DisallowMultipleComponent]
    public sealed class PortalWeaponRangePreview : MonoBehaviour
    {
        private const float PixelsPerUnit = 32;
        private const float SelectionSeconds = 1;
        private const float FadeSeconds = .3f;
        private static readonly int TintId = Shader.PropertyToID("_Color");
        private static readonly Color32 Stroke = new(245, 229, 184, 255);
        private static readonly Color32 Edge = new(66, 43, 65, 235);
        private ArcherTower tower;
        private PortalWeaponController weapons;
        private SpriteRenderer body;
        private Health health;
        private Camera worldCamera;
        private MeshRenderer outline;
        private Mesh geometry;
        private PortalTowerBalance.Weapon observedWeapon;
        private float showUntil = float.NegativeInfinity;
        private float drawnRadius = -1;
        private bool targetVisible;
        private float fadeStart, fadeFrom;
        private MaterialPropertyBlock tint;
        private readonly List<Vector3> vertices = new();
        private readonly List<Color32> colors = new();
        private readonly List<int> triangles = new();
        private readonly List<RaycastResult> uiHits = new();
        private PointerEventData pointerEvent;
        private EventSystem pointerSystem;

        public bool Visible => outline != null && outline.enabled && Opacity > 0;
        public float Opacity { get; private set; }
        public float Radius { get; private set; }
        public PortalTowerBalance.Weapon DisplayedWeapon { get; private set; }

        private void Awake() => tint = new MaterialPropertyBlock();

        internal void Initialize(ArcherTower source, PortalWeaponController controller, Material material)
        {
            tower = source;
            weapons = controller;
            health = source.GetComponent<Health>();
            body = health != null ? health.BodyRenderer : null;
            if (body == null) body = source.GetComponentInChildren<SpriteRenderer>();
            worldCamera = Camera.main;
            var root = new GameObject("Portal weapon range", typeof(MeshFilter), typeof(MeshRenderer));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            outline = root.GetComponent<MeshRenderer>();
            outline.sharedMaterial = material;
            outline.sortingLayerName = "OverLight";
            outline.sortingOrder = 90;
            outline.enabled = false;
            geometry = new Mesh { name = "Pixel dashed weapon range", indexFormat = IndexFormat.UInt32 };
            root.GetComponent<MeshFilter>().sharedMesh = geometry;
            SelectionChanged();
        }

        private PortalTowerBalance.Weapon AvailableWeapon
        {
            get
            {
                var progression = weapons != null ? weapons.progression : null;
                if (tower == null || progression == null || !progression.WeaponsAvailable || progression.ExpeditionEnded ||
                    health != null && health.IsDead) return PortalTowerBalance.Weapon.None;
                var active = progression.ActiveWeapon;
                return active != PortalTowerBalance.Weapon.None && progression.HasWeapon(active)
                    ? active : PortalTowerBalance.Weapon.None;
            }
        }

        internal void SelectionChanged()
        {
            observedWeapon = AvailableWeapon;
            // A different weapon replaces the old radius immediately; hover exits and Off fade out.
            if (observedWeapon != PortalTowerBalance.Weapon.None && observedWeapon != DisplayedWeapon)
                Hide();
            showUntil = observedWeapon == PortalTowerBalance.Weapon.None
                ? float.NegativeInfinity : Time.unscaledTime + SelectionSeconds;
            Present();
        }

        private void LateUpdate()
        {
            if (outline == null) return;
            if (observedWeapon != AvailableWeapon) SelectionChanged();
            else Present();
        }

        private void Present()
        {
            if (outline == null) return;
            var active = AvailableWeapon;
            bool show = active != PortalTowerBalance.Weapon.None && !PopupMotion.AnyOpen &&
                !PortalTowerProgression.IsChoosingUpgrade &&
                (Time.unscaledTime < showUntil || Hovered(PlayerInput.mousePosition));
            if (active != PortalTowerBalance.Weapon.None && (show || Opacity > 0))
            {
                float radius = weapons.ActiveWeaponRange;
                if (!(radius > 0) || float.IsInfinity(radius)) { Hide(); return; }
                if (Mathf.Abs(radius - drawnRadius) > .5f / PixelsPerUnit) Draw(radius);
                Radius = radius;
                DisplayedWeapon = active;
            }
            if (tower == null) { Hide(); return; }
            outline.transform.SetPositionAndRotation(tower.transform.position, Quaternion.identity);
            outline.transform.localScale = Vector3.one;
            if (targetVisible != show)
            {
                fadeFrom = Opacity;
                fadeStart = Time.unscaledTime;
                targetVisible = show;
            }
            float progress = Mathf.Clamp01((Time.unscaledTime - fadeStart) / FadeSeconds);
            Opacity = Mathf.Lerp(fadeFrom, targetVisible ? 1 : 0, Mathf.SmoothStep(0, 1, progress));
            tint.SetColor(TintId, new Color(1, 1, 1, Opacity));
            outline.SetPropertyBlock(tint);
            outline.enabled = Opacity > 0;
            if (!targetVisible && progress >= 1) Hide();
        }

        private bool Hovered(Vector2 pointer)
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null || !worldCamera.pixelRect.Contains(pointer) || body == null ||
                !body.enabled || !body.gameObject.activeInHierarchy) return false;
            var system = EventSystem.current;
            if (system != null)
            {
                if (pointerEvent == null || pointerSystem != system)
                { pointerSystem = system; pointerEvent = new PointerEventData(system); }
                pointerEvent.position = pointer;
                uiHits.Clear();
                system.RaycastAll(pointerEvent, uiHits);
                foreach (var hit in uiHits)
                {
                    if (!(hit.module is UnityEngine.UI.GraphicRaycaster)) continue;
                    var canvas = hit.gameObject.GetComponentInParent<Canvas>();
                    if (canvas == null || canvas.renderMode != RenderMode.WorldSpace ||
                        hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return false;
                }
            }
            Vector3 point = worldCamera.ScreenToWorldPoint(pointer);
            Bounds bounds = body.bounds;
            return point.x >= bounds.min.x && point.x <= bounds.max.x &&
                point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        private void Hide()
        {
            if (outline != null) outline.enabled = false;
            Opacity = fadeFrom = 0;
            targetVisible = false;
            DisplayedWeapon = PortalTowerBalance.Weapon.None;
            Radius = 0;
        }

        private void Draw(float radius)
        {
            drawnRadius = radius;
            vertices.Clear(); colors.Clear(); triangles.Clear();
            float r = radius * PixelsPerUnit;
            float innerSquared = Mathf.Max(0, r - 2) * Mathf.Max(0, r - 2);
            float outerSquared = (r + 2) * (r + 2);
            float strokeInnerSquared = Mathf.Max(0, r - 1) * Mathf.Max(0, r - 1);
            float strokeOuterSquared = (r + 1) * (r + 1);
            int extent = Mathf.CeilToInt(r + 2);
            int dashes = Mathf.Max(12, Mathf.RoundToInt(2 * Mathf.PI * r / 16));
            float phaseScale = dashes / (2 * Mathf.PI);
            // Visit only the thin boundary: O(circumference), not a radius-squared texture scan.
            for (int y = -extent; y < extent; y++)
            {
                float py = y + .5f;
                float pySquared = py * py;
                if (pySquared > outerSquared) continue;
                int start = Mathf.Max(0, Mathf.FloorToInt(Mathf.Sqrt(Mathf.Max(0, innerSquared - pySquared))) - 1);
                int end = Mathf.CeilToInt(Mathf.Sqrt(outerSquared - pySquared));
                for (int x = start; x < end; x++)
                {
                    float px = x + .5f;
                    float distanceSquared = px * px + pySquared;
                    if (distanceSquared < innerSquared || distanceSquared > outerSquared) continue;
                    Color32 tint = distanceSquared >= strokeInnerSquared && distanceSquared <= strokeOuterSquared ? Stroke : Edge;
                    AddDashPixel(x, y, Mathf.Atan2(py, px), phaseScale, tint);
                    AddDashPixel(-x - 1, y, Mathf.Atan2(py, -px), phaseScale, tint);
                }
            }
            geometry.Clear();
            geometry.SetVertices(vertices);
            geometry.SetColors(colors);
            geometry.SetTriangles(triangles, 0);
            geometry.RecalculateBounds();
        }

        private void AddDashPixel(int x, int y, float angle, float phaseScale, Color32 tint)
        {
            if (angle < 0) angle += 2 * Mathf.PI;
            if (Mathf.Repeat(angle * phaseScale, 1) >= .55f) return;
            int n = vertices.Count;
            float left = x / PixelsPerUnit, bottom = y / PixelsPerUnit, pixel = 1 / PixelsPerUnit;
            vertices.Add(new Vector3(left, bottom));
            vertices.Add(new Vector3(left + pixel, bottom));
            vertices.Add(new Vector3(left + pixel, bottom + pixel));
            vertices.Add(new Vector3(left, bottom + pixel));
            for (int i = 0; i < 4; i++) colors.Add(tint);
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3);
        }

        private void OnDisable() { Hide(); showUntil = float.NegativeInfinity; }
        private void OnDestroy()
        {
            if (outline != null) Destroy(outline.gameObject);
            if (geometry != null) Destroy(geometry);
        }
    }
}
