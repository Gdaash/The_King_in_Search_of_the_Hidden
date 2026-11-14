#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameFoundation.InputSupport;

public static class ControllerPlayValidation
{
    private static void EventSystemFocus() { UnityEngine.EventSystems.EventSystem.current?.SendMessage("OnApplicationFocus",true); }
    public static string Status = "Not started";
    private static Gamepad pad;
    private static int count;
    private static readonly string report=".ai/deck/controller-tests.txt";
    private static void Check(bool condition,string name){if(!condition)throw new Exception(name);count++;File.AppendAllText(report,"PASS "+name+"\n");}
    private static async Task Send(GamepadState state,int ms=110){EventSystemFocus();InputSystem.QueueStateEvent(pad,state);await Task.Delay(ms);}
    private static void Point(Vector2 point){typeof(ControllerInput).GetProperty("Pointer").SetValue(null,point);}
    public static async void Run()
    {
        Status="Running";ControllerInput.SimulateFocusedPlayerForTests=true;Application.runInBackground=true;UnityEngine.EventSystems.EventSystem.current.SendMessage("OnApplicationFocus",true);Directory.CreateDirectory(".ai/deck");File.WriteAllText(report,"");count=0;
        GameObject root=null;
        try
        {
            await Task.Delay(1500);pad=InputSystem.AddDevice<Gamepad>();
            await Send(new GamepadState{rightStick=new Vector2(.6f,0)});
            Check(ControllerInput.Active,"gamepad switches input mode");
            Point(new Vector2(Screen.width*.4f,Screen.height*.5f));var before=ControllerInput.Pointer;
            await Send(new GamepadState{rightStick=new Vector2(.8f,0)},180);
            File.AppendAllText(report,"Pointer "+before+" -> "+ControllerInput.Pointer+" ES "+EventSystem.current.enabled+" loading "+GameFoundation.MetaProgression.PortalCloudTransition.IsLoading+"\\n");Check(ControllerInput.Pointer.x>before.x+10,"right stick moves visible/shared pointer");
            await Send(default);
            Check(EventSystem.current.GetComponent<StandaloneInputModule>().inputOverride is ControllerUIInput,"uGUI shares controller input");
            root=new GameObject("Controller QA",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31000;
            var buttonObj=new GameObject("QA button",typeof(RectTransform),typeof(Image),typeof(Button));buttonObj.transform.SetParent(root.transform,false);
            var rect=buttonObj.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(180,80);rect.anchoredPosition=Vector2.zero;
            int clicks=0;var button=buttonObj.GetComponent<Button>();button.targetGraphic=buttonObj.GetComponent<Image>();button.onClick.AddListener(()=>clicks++);
            Canvas.ForceUpdateCanvases();Point(RectTransformUtility.WorldToScreenPoint(null,rect.position));await Task.Delay(120);
            await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default);
            Check(clicks==1,"A dispatches exactly one real uGUI click");
            button.interactable=false;
            await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default);
            Check(clicks==1,"disabled button cannot be activated");button.interactable=true;
            int completed=0;var hold=buttonObj.AddComponent<GameFoundation.Quests.DialogueHoldButton>();hold.Configure(()=>true,()=>completed++,.3f,Color.yellow);
            await Send(new GamepadState().WithButton(GamepadButton.South),420);await Send(default);
            Check(completed==1,"A hold completes dialogue hold action once");
            await Send(new GamepadState().WithButton(GamepadButton.South),100);InputSystem.RemoveDevice(pad);pad=null;await Task.Delay(180);
            Check(!ControllerInput.Active&&!GameFoundation.InputSupport.PlayerInput.GetMouseButton(0)&&hold.Progress==0,"disconnect releases pointer and cancels unfinished hold");
            await Task.Delay(1500);pad=InputSystem.AddDevice<Gamepad>();await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
            Check(ControllerInput.Active,"reconnect recovers without scene reload");
            UnityEngine.Object.Destroy(root);root=null;await Task.Delay(120);
            var baseUi=UnityEngine.Object.FindFirstObjectByType<GameFoundation.Base.BaseUIController>();
            if(baseUi!=null){baseUi.OpenBlacksmith();await Task.Delay(700);Check(GameFoundation.UI.PopupMotion.AnyOpen,"craft popup opened");await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,450);Check(!GameFoundation.UI.PopupMotion.AnyOpen,"B closes popup through authored close action");}
            if(baseUi!=null){
                baseUi.OpenLaboratory();await Task.Delay(650);
                var scroll=UnityEngine.Object.FindObjectsByType<ScrollRect>(FindObjectsSortMode.None).First(s=>s.vertical&&s.content.rect.height>s.viewport.rect.height);
                Point(RectTransformUtility.WorldToScreenPoint(null,scroll.viewport.TransformPoint(scroll.viewport.rect.center)));await Task.Delay(100);
                float previous=scroll.verticalNormalizedPosition;await Send(new GamepadState{leftStick=Vector2.down},500);await Send(default);
                Check(scroll.verticalNormalizedPosition<previous,"left stick scrolls actual laboratory list");
                var oldPointer=ControllerInput.Pointer;await Send(new GamepadState().WithButton(GamepadButton.DpadDown));await Send(default);
                Check((ControllerInput.Pointer-oldPointer).sqrMagnitude>8,"D-pad navigates visible UI targets");
                baseUi.CloseLaboratory();await Task.Delay(450);baseUi.OpenSettings();await Task.Delay(600);
                var slider=UnityEngine.Object.FindObjectsByType<Slider>(FindObjectsSortMode.None).First();float value=slider.value;
                var sliderRect=(RectTransform)slider.transform;Point(RectTransformUtility.WorldToScreenPoint(null,slider.handleRect.position));await Task.Delay(120);
                await Send(new GamepadState().WithButton(GamepadButton.South));
                Point(RectTransformUtility.WorldToScreenPoint(null,sliderRect.TransformPoint(new Vector2(Mathf.Lerp(sliderRect.rect.xMin,sliderRect.rect.xMax,slider.normalizedValue>.5f?.2f:.8f),sliderRect.rect.center.y))));
                await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default);
                Check(!Mathf.Approximately(slider.value,value),"A drag adjusts actual settings slider");slider.value=value;
                await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,450);
                baseUi.NextDay();await Task.Delay(600);await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,450);
                Check(!GameFoundation.UI.PopupMotion.AnyOpen,"B cancels day confirmation without starting day");
                baseUi.OpenMagicLibrary();await Task.Delay(600);
                var arsenal=UnityEngine.Object.FindFirstObjectByType<GameFoundation.MetaProgression.PortalArsenalPopup>();
                Check(arsenal!=null&&arsenal.slotInstructions.text.Contains("key:A"),"open arsenal displays controller assignment prompt");
                InputSystem.RemoveDevice(pad);pad=null;await Task.Delay(250);
                Check(arsenal.slotInstructions.text.Contains("key:1"),"open arsenal restores keyboard prompt on disconnect");
                Point(new Vector2(Screen.width*.7f,Screen.height*.4f));var reconnectPointer=ControllerInput.Pointer;
                pad=InputSystem.AddDevice<Gamepad>();await Send(new GamepadState().WithButton(GamepadButton.RightStick));await Send(default,250);
                Check((ControllerInput.Pointer-reconnectPointer).sqrMagnitude<1,"controller reconnect preserves pointer instead of centring it");
                Check(arsenal.slotInstructions.text.Contains("key:A"),"open arsenal updates prompt after controller reconnect");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(".ai/deck/arsenal-controller.png"));await Task.Delay(250);
                await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,450);
            }
            Status="PASS "+count;File.AppendAllText(report,Status);
        }
        catch(Exception e){Status="FAIL "+e;File.AppendAllText(report,Status);Debug.LogException(e);}
        finally{ControllerInput.SimulateFocusedPlayerForTests=false;if(root!=null)UnityEngine.Object.Destroy(root);if(pad!=null)InputSystem.RemoveDevice(pad);pad=null;}
    }
}
#endif

