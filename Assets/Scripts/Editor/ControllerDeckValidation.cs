#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using GameFoundation.InputSupport;

public static class ControllerDeckValidation
{
    public static string Status = "Not started";
    private const string Folder = ".ai/deck-input-fix-20261114/";
    private static async Task Frames(int count = 4)
    {
        int start = Time.frameCount;
        while (Time.frameCount < start + count) await Task.Delay(20);
    }
    private static void Point(Vector2 point) => typeof(ControllerInput).GetProperty("Pointer").SetValue(null, point);
    private static void Check(bool ok, string name)
    {
        File.AppendAllText(Folder + "regression.txt", (ok ? "PASS " : "FAIL ") + name + "\n");
        if (!ok) throw new Exception(name);
    }
    public static async void RunInputs()
    {
        if (!Application.isPlaying) { Status = "Requires Play Mode"; return; }
        Status = "Running"; File.WriteAllText(Folder + "regression.txt", "");
        Gamepad pad = null; Mouse mouse = null; GameObject root = null;
        string bindings = PlayerPrefs.GetString(ControllerBindings.PreferenceKey, "");
        var raycasters = UnityEngine.Object.FindObjectsByType<GraphicRaycaster>().Where(x => x.enabled).ToArray();
        try
        {
            Application.runInBackground = true; ControllerInput.SimulateFocusedPlayerForTests = true;
            EventSystem.current.SendMessage("OnApplicationFocus", true); ControllerBindings.ResetDefaults();
            foreach (var raycaster in raycasters) raycaster.enabled = false;
            root = new GameObject("Deck input regression", typeof(Canvas), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var hud = new GameObject("HUD button", typeof(RectTransform), typeof(Image), typeof(Button)); hud.transform.SetParent(root.transform, false);
            var rect = (RectTransform)hud.transform; rect.sizeDelta = new Vector2(400, 80);
            int clicks = 0; hud.GetComponent<Button>().onClick.AddListener(() => clicks++);
            pad = InputSystem.AddDevice<Gamepad>(); mouse = InputSystem.AddDevice<Mouse>();
            async Task Send(GamepadState state) { InputSystem.QueueStateEvent(pad, state); await Frames(); }
            Vector2 centre = new Vector2(Screen.width, Screen.height) * .5f;
            Vector2 world = new Vector2(Screen.width * .15f, Screen.height * .3f);
            Point(centre); await Send(new GamepadState { leftStick = Vector2.right });
            Check(ControllerInput.Pan.x > .5f, "HUD button does not swallow camera pan");
            for (int i = 0; i < 20; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(40 + i * 3, 40) }); await Frames(2);
                Check(ControllerInput.Active && ControllerInput.Pan.x > .5f, "steady stick with mouse jitter " + i);
            }
            await Send(default); InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(180, 90) }); await Frames();
            Check(!ControllerInput.Active, "mouse takes over after releasing gamepad");
            await Send(new GamepadState { leftStick = Vector2.right });
            Check(ControllerInput.Active && ControllerInput.Pan.x > .5f, "stick alone resumes control without a button");
            await Send(new GamepadState().WithButton(GamepadButton.RightStick));
            centre = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Point(centre); await Frames();
            var input = UnityEngine.Object.FindAnyObjectByType<ControllerInput>();
            var visual = (Vector2)typeof(ControllerInput).GetMethod("VisualPointer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(input, null);
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            float right = corners.Max(c => RectTransformUtility.WorldToScreenPoint(null, c).x);
            Check(visual.x > right + 7 && ControllerInput.Pointer == centre, "cursor drawn outside button; hit target preserved: " + visual + " right=" + right + " pointer=" + ControllerInput.Pointer + " centre=" + centre);
            await Send(new GamepadState().WithButton(GamepadButton.South)); await Send(default);
            Check(clicks == 1, "A still clicks uGUI exactly once");
            await Send(new GamepadState { leftTrigger = 1 });
            Check(!ControllerInput.Held(0), "LT cannot press UI buttons");
            Point(world); await Frames(); Check(!ControllerInput.Held(0), "grip begun on UI cannot leak into world"); await Send(default);
            Point(world); await Send(new GamepadState { leftTrigger = 1 });
            Check(ControllerInput.Held(0), "LT starts world hold without A");
            var start = ControllerInput.Pointer;
            await Send(new GamepadState { leftTrigger = 1, rightStick = Vector2.right });
            Check(ControllerInput.Held(0) && ControllerInput.Pointer.x > start.x && ControllerInput.Zoom == 0, "LT plus RS drags without zoom");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(184, 90) }); await Frames();
            Check(ControllerInput.Active && ControllerInput.Held(0), "mouse jitter cannot release held grip");
            await Send(default); Check(!ControllerInput.Held(0), "releasing LT releases world pointer");
            await Send(new GamepadState { rightTrigger = 1 }); Check(ControllerInput.Zoom == 0, "RT alone does not zoom");
            await Send(new GamepadState { rightTrigger = 1, leftStick = Vector2.up });
            Check(ControllerInput.Zoom > 0 && ControllerInput.Pan == Vector2.zero, "RT plus LS up zooms without panning");
            await Send(new GamepadState { rightTrigger = 1, leftStick = Vector2.down });
            Check(ControllerInput.Zoom < 0 && ControllerInput.Pan == Vector2.zero, "RT plus LS down zooms out"); await Send(default);
            ControllerBindings.Assign(ControllerAction.Drag, GamepadButton.West); ControllerBindings.Reload();
            Check(ControllerBindings.Get(ControllerAction.Drag) == GamepadButton.West && ControllerBindings.Get(ControllerAction.Context) == GamepadButton.LeftTrigger, "grip rebinding swaps and survives reload");
            await Send(new GamepadState().WithButton(GamepadButton.West)); Check(ControllerInput.Held(0), "rebound grip operates world pointer"); await Send(default);
            ControllerBindings.ResetDefaults();
            InputSystem.RemoveDevice(pad); pad = null; await Frames(); Check(!ControllerInput.Active && !ControllerInput.Held(0), "disconnect releases input");
            pad = InputSystem.AddDevice<Gamepad>(); await Send(new GamepadState { leftStick = Vector2.right });
            Check(ControllerInput.Active && ControllerInput.Pan.x > .5f, "reconnected stick resumes without button"); await Send(default);
            var listObject = new GameObject("Actual list", typeof(RectTransform), typeof(Image), typeof(ScrollRect)); listObject.transform.SetParent(root.transform, false);
            var listRect = (RectTransform)listObject.transform; listRect.sizeDelta = new Vector2(400, 100);
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>(); content.SetParent(listRect, false); content.sizeDelta = new Vector2(380, 500);
            var list = listObject.GetComponent<ScrollRect>(); list.content = content; list.viewport = listRect; list.vertical = true; list.horizontal = false;
            Point(centre); await Send(new GamepadState { leftStick = Vector2.down });
            Check(ControllerInput.Scroll.y < 0 && ControllerInput.Pan == Vector2.zero, "scrollable list captures left stick");
            content.sizeDelta = new Vector2(380, 50); await Frames();
            Check(ControllerInput.Pan.y < 0 && ControllerInput.Scroll == Vector2.zero, "non-scrollable list does not swallow pan");
            Status = "PASS";
        }
        catch (Exception e) { Status = "FAIL " + e; Debug.LogException(e); }
        finally
        {
            if (pad != null) InputSystem.RemoveDevice(pad); if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (root != null) UnityEngine.Object.Destroy(root);
            foreach (var raycaster in raycasters) if (raycaster != null) raycaster.enabled = true;
            if (bindings == "") PlayerPrefs.DeleteKey(ControllerBindings.PreferenceKey); else PlayerPrefs.SetString(ControllerBindings.PreferenceKey, bindings);
            PlayerPrefs.Save(); ControllerBindings.Reload(); ControllerInput.SimulateFocusedPlayerForTests = false;
        }
    }
    public static async void Probe(string output)
    {
        if (!Application.isPlaying) { Status = "Requires Play Mode"; return; }
        Status = "Running";
        Gamepad pad = null; Mouse mouse = null; GameObject root = null;
        var raycasters = UnityEngine.Object.FindObjectsByType<GraphicRaycaster>().Where(x => x.enabled).ToArray();
        try
        {
            Application.runInBackground = true; ControllerInput.SimulateFocusedPlayerForTests = true;
            EventSystem.current.SendMessage("OnApplicationFocus", true);
            foreach (var raycaster in raycasters) raycaster.enabled = false;
            root = new GameObject("Deck input probe", typeof(Canvas), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var hud = new GameObject("HUD", typeof(RectTransform), typeof(Image)); hud.transform.SetParent(root.transform, false);
            ((RectTransform)hud.transform).sizeDelta = new Vector2(300, 100);
            pad = InputSystem.AddDevice<Gamepad>(); mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(40, 40) }); await Frames();
            Point(new Vector2(Screen.width, Screen.height) * .5f);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.right }); await Frames();
            bool hudPan = ControllerInput.Pan.x > .5f;
            Point(new Vector2(Screen.width * .2f, Screen.height * .3f)); await Frames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(43, 40) }); await Frames();
            bool steadyStick = ControllerInput.Active && ControllerInput.Pan.x > .5f;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.right }.WithButton(GamepadButton.RightStick)); await Frames();
            bool buttonRecovers = ControllerInput.Active && ControllerInput.Pan.x > .5f;
            File.WriteAllText(Folder + output, $"HUD permits pan: {hudPan}\nSteady stick survives mouse jitter: {steadyStick}\nButton recovers pan: {buttonRecovers}\n");
            Status = $"hud={hudPan}, steady={steadyStick}, button={buttonRecovers}";
        }
        catch (Exception e) { Status = "FAIL " + e; Debug.LogException(e); }
        finally
        {
            if (pad != null) InputSystem.RemoveDevice(pad); if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (root != null) UnityEngine.Object.Destroy(root);
            foreach (var raycaster in raycasters) if (raycaster != null) raycaster.enabled = true;
            ControllerInput.SimulateFocusedPlayerForTests = false;
        }
    }
}
#endif
