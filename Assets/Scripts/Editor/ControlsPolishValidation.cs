#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using TMPro;
using GameFoundation.InputSupport;
using GameFoundation.Settings;
using GameFoundation.UI;

public static class ControlsPolishValidation
{
    public static string Status="Not started";
    private const string folder=".ai/controls-polish/";
    private static int count;
    private static Gamepad pad;
    private static Keyboard keyboard;
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);count++;File.AppendAllText(folder+"tests.txt","PASS "+message+"\n");}
    private static async Task Frames(int frames=3){int start=Time.frameCount;while(Time.frameCount<start+frames)await Task.Delay(20);}
    private static async Task Send(GamepadState state,int ms=140){UnityEngine.EventSystems.EventSystem.current?.SendMessage("OnApplicationFocus",true);InputSystem.QueueStateEvent(pad,state);await Frames();await Task.Delay(ms);}
    private static void Point(RectTransform rect){typeof(ControllerInput).GetProperty("Pointer").SetValue(null,RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center)));}
    private static async Task Shot(string name){await Task.Delay(400);ScreenCapture.CaptureScreenshot(Path.GetFullPath(folder+name+".png"));await Task.Delay(250);}
    public static void Resolution(int width,int height)
    {
        var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var asm=typeof(Editor).Assembly;var sizesType=asm.GetType("UnityEditor.GameViewSizes");var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);var sizes=singleton.GetProperty("instance").GetValue(null);var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new object[]{0});
        var size=Activator.CreateInstance(asm.GetType("UnityEditor.GameViewSize"),flags,null,new object[]{Enum.ToObject(asm.GetType("UnityEditor.GameViewSizeType"),1),width,height,"Controls QA"},null);group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
        var view=EditorWindow.GetWindow(asm.GetType("UnityEditor.GameView"));view.GetType().GetProperty("selectedSizeIndex",flags).SetValue(view,(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1);
    }
    public static async void Run()
    {
        if (!Application.isPlaying) { Status="Requires Play Mode"; return; }
        Status="Running";count=0;File.WriteAllText(folder+"tests.txt","");
        GameObject qa=null; string original=PlayerPrefs.GetString(ControllerBindings.PreferenceKey,"");
        var locale=GameFoundation.Localization.LocalizationService.Instance;string language=locale.Language;
        Application.runInBackground=true;ControllerInput.SimulateFocusedPlayerForTests=true;
        try
        {
            ControllerBindings.ResetDefaults();
            var settings=UnityEngine.Object.FindObjectsByType<SettingsPopupController>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
            settings.Open();settings.transform.SetAsLastSibling();await Task.Delay(600);
            var view=settings.GetComponent<SettingsControlsView>();view.ShowControls(true);view.ShowDevice(true);await Task.Delay(180);
            Check(!ControllerInput.Active,"reading gamepad page does not force gamepad mode");
            Check(view.status.text.Contains("не подключён"),"disconnected gamepad is explained");
            Check(!view.scroll.content.Find("Confirm/Binding").GetComponent<Button>().IsInteractable(),"rebinding disabled without device");
            view.ShowDevice(false);await Shot("keyboard-deck");
            view.ShowControls(false);await Shot("general-deck");view.ShowControls(true);view.ShowDevice(true);
            pad=InputSystem.AddDevice<Gamepad>();keyboard=InputSystem.AddDevice<Keyboard>();
            await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
            Check(ControllerInput.Active,"gamepad movement switches active device; frame="+Time.frameCount+" simulated="+ControllerInput.SimulateFocusedPlayerForTests+" focus="+Application.isFocused+" current="+Gamepad.current?.deviceId);
            Check(view.scroll.content.Find("Confirm/Binding").GetComponent<Button>().IsInteractable(),"reconnect enables binding buttons");
            await Shot("gamepad-deck");
            Point(view.scroll.viewport);float scrollBefore=view.scroll.verticalNormalizedPosition;
            await Send(new GamepadState{leftStick=Vector2.down},550);await Send(default);
            Check(view.scroll.verticalNormalizedPosition<scrollBefore,"left stick scrolls controls list");view.scroll.verticalNormalizedPosition=1;
            view.scroll.content.Find("Confirm/Binding").GetComponent<Button>().onClick.Invoke();await Send(default);
            Check(ControllerBindings.Capturing==ControllerAction.Confirm,"binding button starts capture");await Shot("binding-capture-deck");
            await Send(new GamepadState().WithButton(GamepadButton.West));await Send(default);await Send(default);
            Check(ControllerBindings.Get(ControllerAction.Confirm)==GamepadButton.West,"captured X becomes confirm");
            Check(ControllerBindings.Get(ControllerAction.Context)==GamepadButton.South,"old confirm becomes context by swapping");
            Check(ControllerBindings.Capturing==null&&!GameFoundation.InputSupport.PlayerInput.GetMouseButton(0),"capture does not leak a confirm click");
            ControllerBindings.Reload();Check(ControllerBindings.Get(ControllerAction.Confirm)==GamepadButton.West,"rebinding survives preference reload");

            qa=new GameObject("Control verification",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var canvas=qa.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
            var buttonObject=new GameObject("Click target",typeof(RectTransform),typeof(Image),typeof(Button));buttonObject.transform.SetParent(qa.transform,false);
            var rect=(RectTransform)buttonObject.transform;rect.sizeDelta=new Vector2(200,70);rect.anchoredPosition=new Vector2(0,-100);
            int clicks=0;buttonObject.GetComponent<Button>().onClick.AddListener(()=>clicks++);Point(rect);await Task.Delay(150);
            await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default);Check(clicks==0,"old A no longer confirms");
            await Send(new GamepadState().WithButton(GamepadButton.West));await Send(default);Check(clicks==1,"new X activates real uGUI button once");
            var label=new GameObject("Adaptive prompt",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();label.transform.SetParent(qa.transform,false);
            label.font=Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");label.fontSize=26;label.rectTransform.sizeDelta=new Vector2(650,90);
            InlineKeycaps.SetText(label,"{control:Confirm} {key:1} {key:2}");await Task.Delay(200);
            Check(label.text.Contains("key:X")&&label.text.Contains("key:L3")&&label.text.Contains("key:RB"),"prompts resolve actual bindings and weapon keys");
            ControllerBindings.Assign(ControllerAction.NextWeapon,GamepadButton.LeftTrigger);await Task.Delay(160);
            Check(label.text.Contains("key:LT")&&!label.text.Contains("key:RB"),"open prompt updates after rebinding");
            label.maxVisibleCharacters=0;await Task.Delay(160);Check(label.GetComponentsInChildren<Image>().Length==0,"typewriter hides keys before their text appears");
            label.maxVisibleCharacters=int.MaxValue;await Task.Delay(160);Check(label.GetComponentsInChildren<Image>().Length==3,"typewriter reveals key artwork");
            // Simulated keyboard is allowed even when the tooling window has focus.
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Enter));await Task.Delay(160);
            Check(!ControllerInput.Active,"keyboard activity automatically switches device");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());await Task.Delay(100);
            Check(label.text.Contains("key:LMB")&&label.text.Contains("key:1")&&label.text.Contains("key:2"),"same open prompt restores keyboard labels");
            await Send(new GamepadState{rightStick=Vector2.left});await Send(default);
            Check(label.text.Contains("key:X"),"same prompt returns to remapped gamepad labels");
            var mouse=InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(80,80)});await Task.Delay(180);
            Check(!ControllerInput.Active,"mouse movement automatically switches device");
            await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
            InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(80,80),buttons=2});await Task.Delay(180);
            Check(!ControllerInput.Active,"right mouse click switches device without motion");InputSystem.RemoveDevice(mouse);
            await Send(new GamepadState{rightStick=Vector2.left});await Send(default);
            ControllerBindings.Begin(ControllerAction.Back);await Send(default);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));await Task.Delay(150);
            Check(ControllerBindings.Capturing==null,"Escape cancels rebinding");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());await Send(default);
            UnityEngine.Object.Destroy(qa);qa=null;
            ControllerBindings.Begin(ControllerAction.Back);await Send(default);InputSystem.RemoveDevice(pad);pad=null;await Task.Delay(200);
            Check(ControllerBindings.Capturing==null&&!ControllerInput.Active,"disconnect cancels capture and returns to keyboard");
            Check(!view.scroll.content.Find("Confirm/Binding").GetComponent<Button>().IsInteractable(),"disconnected page updates while open");
            pad=InputSystem.AddDevice<Gamepad>();await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
            ControllerBindings.ResetDefaults();Check(ControllerBindings.Get(ControllerAction.Confirm)==GamepadButton.South&&ControllerBindings.Get(ControllerAction.NextWeapon)==GamepadButton.RightShoulder,"reset restores default mappings");
            foreach(var size in new[]{new Vector2Int(1280,800),new Vector2Int(1920,1080)})
            {
                Resolution(size.x,size.y);await Task.Delay(500);
                foreach(string lang in locale.Table.languages)
                {
                    locale.SetLanguage(lang);view.ShowDevice(true);await Task.Delay(200);Canvas.ForceUpdateCanvases();
                    var corners=new Vector3[4];((RectTransform)settings.transform).GetWorldCorners(corners);
                    Check(corners.All(v=>v.x>=0&&v.y>=0&&v.x<=Screen.width&&v.y<=Screen.height),"settings inside "+size+" "+lang);
                    bool fit=view.controlsPanel.GetComponentsInChildren<TMP_Text>().Where(t=>t.text.Length>0).All(t=>t.GetPreferredValues(t.text,t.rectTransform.rect.width,Mathf.Infinity).y<=t.rectTransform.rect.height+4);
                    Check(fit,"controls text fits "+size+" "+lang);
                }
                locale.SetLanguage("ru");view.ShowDevice(true);await Shot(size.x==1280?"gamepad-deck":"gamepad-fullhd");
            }
            Status="PASS "+count;File.AppendAllText(folder+"tests.txt",Status);
        }
        catch(Exception e){Status="FAIL "+e;File.AppendAllText(folder+"tests.txt",Status);Debug.LogException(e);}
        finally
        {
            if(qa!=null)UnityEngine.Object.Destroy(qa);if(pad!=null)InputSystem.RemoveDevice(pad);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            pad=null;keyboard=null;locale.SetLanguage(language);ControllerBindings.Cancel();
            if(original.Length==0)PlayerPrefs.DeleteKey(ControllerBindings.PreferenceKey);else PlayerPrefs.SetString(ControllerBindings.PreferenceKey,original);
            PlayerPrefs.Save();ControllerBindings.Reload();ControllerInput.SimulateFocusedPlayerForTests=false;
        }
    }
}
#endif
