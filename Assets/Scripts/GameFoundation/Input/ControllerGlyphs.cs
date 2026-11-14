using UnityEngine.InputSystem;
using System.Text.RegularExpressions;
namespace GameFoundation.InputSupport
{
    internal static class ControllerGlyphs
    {
        internal static string Scheme => (ControllerInput.Active ? Gamepad.current?.layout ?? "Gamepad" : "Keyboard") + ":" + ControllerBindings.Revision;
        internal static string Resolve(string kind, string token)
        {
            if (kind == "control" && System.Enum.TryParse<ControllerAction>(token, out var action))
                return ControllerInput.Active ? ControllerBindings.Label(action) : KeyboardLabel(action);
            if (!ControllerInput.Active) return token;
            return token switch {
                "1" => ControllerBindings.Label(ControllerAction.WeaponOff), "2" => ControllerBindings.Label(ControllerAction.NextWeapon),
                "W" or "A" or "S" or "D" => "LS", "Esc" => ControllerBindings.Label(ControllerAction.Back),
                "Space" => ControllerBindings.Label(ControllerAction.Pause), "LMB" => ControllerBindings.Label(ControllerAction.Confirm),
                "RMB" => ControllerBindings.Label(ControllerAction.Context), _ => Format(token)
            };
        }
        private static string KeyboardLabel(ControllerAction action) => action switch {
            ControllerAction.Confirm or ControllerAction.Drag => "LMB", ControllerAction.Context => "RMB", ControllerAction.Back or ControllerAction.Menu => "Esc",
            ControllerAction.Pause => "Space", ControllerAction.WeaponOff => "1", ControllerAction.NextWeapon => "2", _ => action.ToString()
        };
        internal static string Format(string text)
        {
            string layout=Gamepad.current?.layout ?? "";
            if (!layout.Contains("DualShock") && !layout.Contains("DualSense")) return text;
            return Regex.Replace(text,@"\b(A|B|X|Y|LB|RB|LT|RT|Menu|View)\b",m=>m.Value switch {
                "A"=>"×", "B"=>"○", "X"=>"□", "Y"=>"△", "LB"=>"L1", "RB"=>"R1", "LT"=>"L2", "RT"=>"R2", "Menu"=>"Options", "View"=>"Share", _=>m.Value });
        }
    }
}
