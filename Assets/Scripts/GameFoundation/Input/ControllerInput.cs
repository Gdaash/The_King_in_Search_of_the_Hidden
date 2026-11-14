using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using GameFoundation.UI;
using GameFoundation.MetaProgression;

namespace GameFoundation.InputSupport
{
    [DefaultExecutionOrder(-10000)]
    public sealed class ControllerInput : MonoBehaviour
    {
        public static bool Active { get; private set; }
        public static Vector2 Pointer { get; private set; }
        public static Vector2 Pan { get; private set; }
        public static Vector2 Scroll { get; private set; }
        public static float Zoom { get; private set; }
        public static bool HelpVisible { get; private set; }
        public static bool CapturingInput { get; private set; }
#if UNITY_EDITOR
        public static bool SimulateFocusedPlayerForTests { get; set; }
#endif
        private static ControllerInput instance;
        private static readonly bool[] held = new bool[2], down = new bool[2], up = new bool[2];
        private static bool escape, pause;
        private readonly List<RaycastResult> hits = new();
        private EventSystem boundSystem;
        private PointerEventData pointerEvent;
        private Vector2 lastMouse;
        private bool worldPress;
        private Selectable hoveredControl;
        private readonly Vector3[] controlCorners = new Vector3[4];
        private float nextNavigation;
        private bool hadFocus;
        private bool hidCursor;
        private void LateUpdate()
        {
            if (Active) { Cursor.visible = false; hidCursor = true; }
            else if (hidCursor) { Cursor.visible = true; hidCursor = false; }
        }
        public static bool Held(int i) => i >= 0 && i < 2 && held[i];
        public static bool Down(int i) => i >= 0 && i < 2 && down[i];
        public static bool Up(int i) => i >= 0 && i < 2 && up[i];
        public static bool KeyDown(KeyCode key) => key == KeyCode.Escape ? escape : key == KeyCode.Space && pause;
        public static bool PanKey(KeyCode key) => Active && (key == KeyCode.W && Pan.y > .1f || key == KeyCode.S && Pan.y < -.1f || key == KeyCode.A && Pan.x < -.1f || key == KeyCode.D && Pan.x > .1f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            instance = null; Active = HelpVisible = escape = pause = false;
#if UNITY_EDITOR
            SimulateFocusedPlayerForTests = false;
#endif
            Pan = Scroll = Pointer = Vector2.zero; Zoom = 0;
            for (int i = 0; i < 2; i++) held[i] = down[i] = up[i] = false;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var root = new GameObject("Controller Input");
            instance = root.AddComponent<ControllerInput>(); DontDestroyOnLoad(root);
            var guide = new GameObject("Controller Guide", typeof(RectTransform), typeof(ControllerGuide)); guide.transform.SetParent(root.transform,false);
        }
        private void Awake() { lastMouse = UnityEngine.Input.mousePosition; Pointer = new Vector2(Screen.width, Screen.height) * .5f; }
        private void BindUI()
        {
            var system = EventSystem.current;
            if (system == null || boundSystem == system) return;
            boundSystem = system; pointerEvent = new PointerEventData(system);
            var module = system.GetComponent<StandaloneInputModule>();
            // All shipping scenes use the legacy uGUI module. Its input override shares our pointer.
            if (module != null) module.inputOverride = system.GetComponent<ControllerUIInput>() ?? system.gameObject.AddComponent<ControllerUIInput>();
        }
        private void Update()
        {
            BindUI(); escape = pause = false; Pan = Scroll = Vector2.zero; Zoom = 0;
            for (int i = 0; i < 2; i++) { down[i] = false; up[i] = false; }
            var pad = Gamepad.current;
            bool capturing = CapturingInput = ControllerBindings.UpdateCapture(pad);
            bool focused = Application.isFocused;
#if UNITY_EDITOR
            focused = focused || SimulateFocusedPlayerForTests;
#endif
            if (!focused || pad == null)
            {
                Release(); Active = HelpVisible = false; hadFocus = false; return;
            }
            var mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : (Vector2)UnityEngine.Input.mousePosition;
            bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 4;
            bool mouseInside = mouse.x >= 0 && mouse.y >= 0 && mouse.x < Screen.width && mouse.y < Screen.height;
            bool physicalInput = mouseMoved || UnityEngine.Input.GetMouseButtonDown(0) || UnityEngine.Input.GetMouseButtonDown(1) ||
                UnityEngine.Input.GetMouseButtonDown(2) || UnityEngine.Input.mouseScrollDelta.sqrMagnitude > 0 || Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame || Mouse.current.scroll.ReadValue().sqrMagnitude > 0);
#if UNITY_EDITOR
            // Automated virtual-device tests run behind the editor tooling window.
            // Input from that other window must not change the simulated player's device.
            if (SimulateFocusedPlayerForTests && !Application.isFocused) {
                bool virtualMouse = Mouse.current != null && !Mouse.current.native;
                if (!virtualMouse) mouseMoved = false;
                physicalInput = Keyboard.current != null && !Keyboard.current.native && Keyboard.current.anyKey.wasPressedThisFrame ||
                    virtualMouse && (mouseMoved || Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame || Mouse.current.scroll.ReadValue().sqrMagnitude > 0);
            }
#endif
            Vector2 leftValue = pad.leftStick.ReadValue(), rightValue = pad.rightStick.ReadValue();
            // A steady stick or held trigger is ongoing input, even without a new state event.
            // Mouse jitter / Steam Input emulation must not interrupt a pan or a drag.
            bool padIntent = leftValue.sqrMagnitude > .04f || rightValue.sqrMagnitude > .04f ||
                ControllerBindings.AnyHeld(pad) || ControllerBindings.AnyPressed(pad);
            // Steam Deck can mix a mouse-emulating trackpad with gamepad buttons.
            // Preserve that pointer when A takes over instead of jumping to the screen centre.
            if (!Active && mouseMoved && mouseInside) Pointer = mouse;
            if (!Active && padIntent) Active = true;
            else if (Active && physicalInput && !padIntent)
            { Release(); Active = HelpVisible = false; if (mouseMoved && mouseInside) Pointer = mouse; }
            lastMouse = mouse;
            if (capturing) { Release(); return; }
            if (!Active) return;
            if (!hadFocus) { hadFocus = true; Release(); }
            bool locked = GameFoundation.Base.BuildingConstructionEffect.BlocksInput || PortalCloudTransition.IsLoading || boundSystem != null && !boundSystem.enabled;
            if (ControllerBindings.Pressed(pad, ControllerAction.Help)) HelpVisible = !HelpVisible;
            if (HelpVisible && ControllerBindings.Pressed(pad, ControllerAction.Back)) { HelpVisible = false; return; }
            if (locked || HelpVisible) { Release(); return; }
            var cursor = pad.rightStick.ReadValue();
            float precision = ControllerBindings.Held(pad, ControllerAction.Precision) ? .3f : 1;
            Pointer += cursor * (Screen.height * .85f * precision * Time.unscaledDeltaTime);
            Pointer = new Vector2(Mathf.Clamp(Pointer.x, 4, Screen.width-4), Mathf.Clamp(Pointer.y, 4, Screen.height-4));
            var hit = Raycast(Pointer);
            hoveredControl = hit != null ? hit.GetComponentInParent<Selectable>() : null;
            var list = hit != null ? hit.GetComponentInParent<ScrollRect>() : null;
            bool scrolling = list != null && list.isActiveAndEnabled && list.vertical && list.content != null &&
                list.content.rect.height > (list.viewport != null ? list.viewport.rect.height : ((RectTransform)list.transform).rect.height) + .5f;
            Vector2 left = pad.leftStick.ReadValue();
            if (scrolling) Scroll = new Vector2(0, left.y * Time.unscaledDeltaTime * 28);
            else if (!PopupMotion.AnyOpen)
            {
                if (ControllerBindings.Held(pad, ControllerAction.Zoom)) Zoom = left.y * Time.unscaledDeltaTime * 3;
                else Pan = left;
            }
            // The shoulder grip starts in the world only. Crossing UI while dragging cannot click it.
            var hitCanvas = hit != null ? hit.GetComponentInParent<Canvas>() : null;
            bool blocksWorld = hit != null && (hitCanvas == null || hitCanvas.renderMode != RenderMode.WorldSpace || hoveredControl != null);
            if (ControllerBindings.Pressed(pad, ControllerAction.Drag) && !blocksWorld && !PopupMotion.AnyOpen) worldPress = true;
            if (!ControllerBindings.Held(pad, ControllerAction.Drag) || PopupMotion.AnyOpen) worldPress = false;
            SetButton(0, ControllerBindings.Held(pad, ControllerAction.Confirm) || worldPress);
            SetButton(1, ControllerBindings.Held(pad, ControllerAction.Context));
            if (ControllerBindings.Pressed(pad, ControllerAction.Back) || ControllerBindings.Pressed(pad, ControllerAction.Menu))
            {
                if (!TryBack() && !PopupMotion.AnyOpen) escape = true;
            }
            pause = !PopupMotion.AnyOpen && ControllerBindings.Pressed(pad, ControllerAction.Pause);
            if (!PopupMotion.AnyOpen)
            {
                if (ControllerBindings.Pressed(pad, ControllerAction.WeaponOff)) foreach (var slots in FindObjectsByType<PortalWeaponSlots>())
                    if (slots.HasVisibleBattleSlots) { slots.Activate(0); break; }
                int direction = ControllerBindings.Pressed(pad, ControllerAction.NextWeapon) ? 1 : ControllerBindings.Pressed(pad, ControllerAction.PreviousWeapon) ? -1 : 0;
                if (direction != 0) foreach (var slots in FindObjectsByType<PortalWeaponSlots>())
                    if (slots.HasVisibleBattleSlots) { slots.Cycle(direction); break; }
            }
            Vector2 nav = new Vector2(ControllerBindings.Value(pad, ControllerAction.NavigateRight)-ControllerBindings.Value(pad, ControllerAction.NavigateLeft),
                ControllerBindings.Value(pad, ControllerAction.NavigateUp)-ControllerBindings.Value(pad, ControllerAction.NavigateDown));
            if (nav.sqrMagnitude < .1f) nextNavigation = 0;
            else if (!held[0] && Time.unscaledTime >= nextNavigation) { Navigate(nav); nextNavigation = Time.unscaledTime + (nextNavigation == 0 ? .35f : .14f); }
        }
        private static void SetButton(int index, bool value) { down[index] = value && !held[index]; up[index] = !value && held[index]; held[index] = value; }
        private static void Release()
        {
            if (instance != null) { instance.worldPress = false; instance.hoveredControl = null; }
            for (int i=0;i<2;i++) { up[i] = held[i]; held[i] = down[i] = false; }
        }
        private GameObject Raycast(Vector2 point)
        {
            if (boundSystem == null || pointerEvent == null) return null;
            pointerEvent.position = point; hits.Clear(); boundSystem.RaycastAll(pointerEvent, hits);
            foreach (var hit in hits) if (hit.module is GraphicRaycaster) return hit.gameObject;
            return null;
        }
        private bool Visible(Selectable item, out Vector2 point)
        {
            point = default;
            if (!item.isActiveAndEnabled || item.transform is not RectTransform rect) return false;
            var canvas = item.GetComponentInParent<Canvas>();
            if (canvas == null) return false;
            point = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            if (point.x < 4 || point.y < 4 || point.x > Screen.width-4 || point.y > Screen.height-4) return false;
            var hit = Raycast(point);
            return hit != null && (hit.transform == item.transform || hit.transform.IsChildOf(item.transform));
        }
        private void Navigate(Vector2 direction)
        {
            Selectable best = null; Vector2 target = Pointer; float score = float.PositiveInfinity;
            foreach (var item in Selectable.allSelectablesArray)
            {
                if (!Visible(item, out var point)) continue;
                Vector2 delta = point-Pointer; float along = Vector2.Dot(delta, direction.normalized);
                if (along < 8) continue;
                float across = Mathf.Abs(delta.x*direction.y-delta.y*direction.x);
                float candidate = delta.magnitude + across*2;
                if (candidate < score) { score = candidate; best = item; target = point; }
            }
            if (best != null) { Pointer = target; boundSystem.SetSelectedGameObject(null); }
        }
        private bool TryBack()
        {
            var saves = FindAnyObjectByType<GameFoundation.Saves.SaveSlotsPopupView>();
            if (saves != null && saves.confirmation != null && saves.confirmation.activeInHierarchy)
            { saves.CancelDelete(); return true; }
            // Dropdown lists have a native Cancel handler; close them before their owning window.
            var selected = boundSystem != null ? boundSystem.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponentInParent<Dropdown>() is Dropdown dropdown && dropdown.transform.Find("Dropdown List") != null)
            { dropdown.Hide(); return true; }
            foreach (var item in Selectable.allSelectablesArray)
            {
                if (item is not Button button || !button.IsInteractable()) continue;
                bool close = item.GetComponent<PopupClosePlacement>() != null || item.name == "Cancel" || item.name == "Cancel Button";
                if (!close || !Visible(item, out _)) continue;
                button.onClick.Invoke(); return true;
            }
            return false;
        }
        private void OnApplicationFocus(bool focus)
        {
#if UNITY_EDITOR
            if (SimulateFocusedPlayerForTests) return;
#endif
            if (!focus) { Release(); Active = HelpVisible = false; hadFocus = false; }
        }
        private void OnDestroy() { if (instance == this) { Release(); Active = false; instance = null; if (hidCursor) Cursor.visible = true; } }
        private void OnGUI()
        {
            if (!Active) return;
            var old = GUI.color;
            GUI.color = new Color(.88f,.76f,.45f,1);
            var position = VisualPointer();
            var p = new Vector2(position.x,Screen.height-position.y);
            GUI.DrawTexture(new Rect(p.x-7,p.y-1,15,3),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(p.x-1,p.y-7,3,15),Texture2D.whiteTexture);
            GUI.color = old;
        }
        private Vector2 VisualPointer()
        {
            // Keep the hit-test point on the control; draw beside its frame so labels and prices stay visible.
            if (worldPress || hoveredControl == null || !hoveredControl.isActiveAndEnabled ||
                hoveredControl is Slider || hoveredControl is Scrollbar) return Pointer;
            var rect = (RectTransform)hoveredControl.transform;
            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            rect.GetWorldCorners(controlCorners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, controlCorners[0]);
            Vector2 max = min;
            for (int i = 1; i < controlCorners.Length; i++)
            {
                var corner = RectTransformUtility.WorldToScreenPoint(camera, controlCorners[i]);
                min = Vector2.Min(min, corner); max = Vector2.Max(max, corner);
            }
            float x = max.x + 10 < Screen.width - 8 ? max.x + 10 : min.x - 10;
            return new Vector2(Mathf.Clamp(x, 8, Screen.width - 8), Mathf.Clamp(Pointer.y, min.y, max.y));
        }
    }
    internal static class ControllerButtonExtensions
    {
        internal static bool ExistsButtonPress(this UnityEngine.InputSystem.Utilities.ReadOnlyArray<InputControl> controls)
        {
            foreach (var control in controls) if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.isPressed) return true;
            return false;
        }
    }
}
