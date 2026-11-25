using UnityEngine;

namespace GameFoundation.InputSupport
{
    // One pointer for world input and uGUI. Existing physical input is preserved.
    public static class PlayerInput
    {
        public static Vector3 mousePosition => ControllerInput.Active || ControllerInput.Up(0) || ControllerInput.Up(1)
            ? (Vector3)ControllerInput.Pointer : UnityEngine.Input.mousePosition;
        public static Vector2 mouseScrollDelta => GameFoundation.Quests.TutorialInputGate.BlocksWorldInput ? Vector2.zero : ControllerInput.Active ? ControllerInput.Scroll : UnityEngine.Input.mouseScrollDelta;
        public static bool GetMouseButton(int button) => GameFoundation.Quests.TutorialInputGate.AllowsPointer(mousePosition) && (ControllerInput.Active ? ControllerInput.Held(button) : UnityEngine.Input.GetMouseButton(button));
        public static bool GetMouseButtonDown(int button) => GameFoundation.Quests.TutorialInputGate.AllowsPointer(mousePosition) && (ControllerInput.Active ? ControllerInput.Down(button) : UnityEngine.Input.GetMouseButtonDown(button));
        public static bool GetMouseButtonUp(int button) => ControllerInput.Up(button) || (!ControllerInput.Active && UnityEngine.Input.GetMouseButtonUp(button));
        public static bool GetKeyDown(KeyCode key) => GameFoundation.Quests.TutorialInputGate.AllowsKey(key) && !ControllerInput.CapturingInput && (UnityEngine.Input.GetKeyDown(key) || ControllerInput.KeyDown(key));
        public static bool GetKey(KeyCode key) => GameFoundation.Quests.TutorialInputGate.AllowsKey(key) && (UnityEngine.Input.GetKey(key) || ControllerInput.PanKey(key));
        public static float GetAxisRaw(string axis) => GameFoundation.Quests.TutorialInputGate.BlocksWorldInput ? 0 : ControllerInput.Active ? GetAxis(axis) : UnityEngine.Input.GetAxisRaw(axis);
        public static float GetAxis(string axis)
        {
            if (GameFoundation.Quests.TutorialInputGate.BlocksWorldInput) return 0;
            if (!ControllerInput.Active) return UnityEngine.Input.GetAxis(axis);
            return axis switch { "Horizontal" => ControllerInput.Pan.x, "Vertical" => ControllerInput.Pan.y,
                "Mouse ScrollWheel" => ControllerInput.Zoom, _ => 0f };
        }
        public static int touchCount => UnityEngine.Input.touchCount;
        public static bool touchSupported => UnityEngine.Input.touchSupported;
        public static Touch GetTouch(int index) => UnityEngine.Input.GetTouch(index);
    }
}
