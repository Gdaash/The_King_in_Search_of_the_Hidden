using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GameFoundation.InputSupport
{
    public enum ControllerAction
    {
        Confirm, Context, Back, Menu, Pause, PreviousWeapon, NextWeapon, WeaponOff,
        Drag, Zoom, Precision, Help, NavigateUp, NavigateDown, NavigateLeft, NavigateRight
    }

    // One binding per button. Rebinding swaps assignments so Back/Confirm cannot be lost.
    public static class ControllerBindings
    {
        public const string PreferenceKey = "foundation.controls.gamepad.bindings.v1";
        // Slots 8/9 retain saved trigger assignments from the old two-button zoom scheme.
        private static readonly GamepadButton[] defaults = {
            GamepadButton.South, GamepadButton.West, GamepadButton.East, GamepadButton.Start,
            GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftStick, GamepadButton.LeftTrigger, GamepadButton.RightTrigger,
            GamepadButton.RightStick, GamepadButton.Select, GamepadButton.DpadUp,
            GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight
        };
        private static GamepadButton[] bindings;
        public static int Revision { get; private set; }
        public static ControllerAction? Capturing { get; private set; }
        private static bool released, suppressUntilRelease;
        private static float captureUntil;
        [Serializable] private sealed class Saved { public int[] buttons; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reload()
        {
            bindings = (GamepadButton[])defaults.Clone(); Capturing = null;
            released = suppressUntilRelease = false; Revision++;
            try
            {
                var saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(PreferenceKey, "{}"));
                if (saved?.buttons == null || saved.buttons.Length != defaults.Length) return;
                var seen = new System.Collections.Generic.HashSet<int>();
                foreach (int value in saved.buttons)
                    if (Array.IndexOf(defaults, (GamepadButton)value) < 0 || !seen.Add(value)) return;
                for (int i = 0; i < bindings.Length; i++) bindings[i] = (GamepadButton)saved.buttons[i];
            }
            catch (ArgumentException) { /* A malformed preference uses safe defaults. */ }
        }
        public static GamepadButton Get(ControllerAction action) { if (bindings == null) Reload(); return bindings[(int)action]; }
        public static bool Held(Gamepad pad, ControllerAction action) => pad != null && pad[Get(action)].isPressed;
        public static bool Pressed(Gamepad pad, ControllerAction action) => pad != null && pad[Get(action)].wasPressedThisFrame;
        public static float Value(Gamepad pad, ControllerAction action) => pad == null ? 0 : pad[Get(action)].ReadValue();
        public static string Label(ControllerAction action) => ControllerGlyphs.Format(Get(action) switch {
            GamepadButton.South => "A", GamepadButton.East => "B", GamepadButton.West => "X", GamepadButton.North => "Y",
            GamepadButton.LeftShoulder => "LB", GamepadButton.RightShoulder => "RB", GamepadButton.LeftTrigger => "LT", GamepadButton.RightTrigger => "RT",
            GamepadButton.LeftStick => "L3", GamepadButton.RightStick => "R3", GamepadButton.Start => "Menu", GamepadButton.Select => "View",
            GamepadButton.DpadUp => "↑", GamepadButton.DpadDown => "↓", GamepadButton.DpadLeft => "←", _ => "→"
        });
        public static void Assign(ControllerAction action, GamepadButton button)
        {
            if (bindings == null) Reload();
            int other = Array.IndexOf(bindings, button);
            if (other < 0) throw new ArgumentOutOfRangeException(nameof(button));
            var old = bindings[(int)action]; bindings[(int)action] = button; bindings[other] = old;
            Save();
        }
        public static void ResetDefaults() { bindings = (GamepadButton[])defaults.Clone(); Save(); }
        private static void Save()
        {
            var saved = new Saved { buttons = Array.ConvertAll(bindings, x => (int)x) };
            PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(saved)); PlayerPrefs.Save(); Revision++;
        }
        public static bool Begin(ControllerAction action)
        {
            if (Gamepad.current == null) return false;
            Capturing = action; released = false; captureUntil = Time.unscaledTime + 15; Revision++; return true;
        }
        public static void Cancel() { if (Capturing == null) return; Capturing = null; suppressUntilRelease = true; Revision++; }
        internal static bool AnyHeld(Gamepad pad)
        {
            if (pad == null) return false;
            foreach (var button in defaults) if (pad[button].isPressed) return true;
            return false;
        }
        internal static bool AnyPressed(Gamepad pad)
        {
            if (pad == null) return false;
            foreach (var button in defaults) if (pad[button].wasPressedThisFrame) return true;
            return false;
        }
        internal static bool UpdateCapture(Gamepad pad)
        {
            if (Capturing != null)
            {
                if (pad == null || Time.unscaledTime >= captureUntil || Keyboard.current?.escapeKey.wasPressedThisFrame == true) Cancel();
                else if (!released) released = !AnyHeld(pad);
                else foreach (var button in defaults)
                    if (pad[button].wasPressedThisFrame) { Assign(Capturing.Value, button); Cancel(); break; }
                return true;
            }
            if (!suppressUntilRelease) return false;
            suppressUntilRelease = AnyHeld(pad); return true;
        }
    }
}
