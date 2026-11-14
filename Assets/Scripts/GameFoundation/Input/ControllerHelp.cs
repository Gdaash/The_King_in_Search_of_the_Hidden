using System;
using System.Text;
namespace GameFoundation.InputSupport
{
    internal static class ControllerHelp
    {
        internal static string Text
        {
            get
            {
                var text = new StringBuilder("<align=center><size=36><color=#EAD499>" + ControlsText.Get("Controls") + "</color></size></align>");
                text.Append("\n\nRS – ").Append(ControlsText.Get("Cursor"));
                text.Append("\nLS – ").Append(ControlsText.Get("Camera"));
                foreach (ControllerAction action in Enum.GetValues(typeof(ControllerAction)))
                    text.Append("\n{control:").Append(action).Append("} – ").Append(ControlsText.Get(action.ToString()));
                return text.ToString();
            }
        }
    }
}
