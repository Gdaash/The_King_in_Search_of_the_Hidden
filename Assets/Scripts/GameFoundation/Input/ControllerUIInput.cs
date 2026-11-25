using UnityEngine;
using UnityEngine.EventSystems;
namespace GameFoundation.InputSupport
{
    public sealed class ControllerUIInput : BaseInput
    {
        public override bool mousePresent => ControllerInput.Active || base.mousePresent;
        public override Vector2 mousePosition => PlayerInput.mousePosition;
        public override Vector2 mouseScrollDelta => PlayerInput.mouseScrollDelta;
        public override bool GetMouseButton(int button) => PlayerInput.GetMouseButton(button);
        public override bool GetMouseButtonDown(int button) => PlayerInput.GetMouseButtonDown(button);
        public override bool GetMouseButtonUp(int button) => PlayerInput.GetMouseButtonUp(button);
        // A is a pointer press, never a simultaneous Submit event.
        public override bool GetButtonDown(string name) => !ControllerInput.Active && (!GameFoundation.Quests.TutorialInputGate.Locked || name == "Submit" && UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject == GameFoundation.Quests.TutorialInputGate.Current?.gameObject) && base.GetButtonDown(name);
        public override float GetAxisRaw(string name) => ControllerInput.Active || GameFoundation.Quests.TutorialInputGate.Locked ? 0 : base.GetAxisRaw(name);
    }
}
