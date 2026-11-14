#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using GameFoundation.InputSupport;
public static class ControllerMenuValidation
{
 private static void EventSystemFocus() { UnityEngine.EventSystems.EventSystem.current?.SendMessage("OnApplicationFocus",true); }
    public static string Status="Not started";static Gamepad pad;static string path=".ai/deck/menu-tests.txt";
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(path,"PASS "+name+"\n");}
 static async Task Send(GamepadState state,int ms=160){EventSystemFocus();InputSystem.QueueStateEvent(pad,state);await Task.Delay(ms);}
 static async Task Click(Button button){var c=button.GetComponentInParent<Canvas>();var r=(RectTransform)button.transform;typeof(ControllerInput).GetProperty("Pointer").SetValue(null,RectTransformUtility.WorldToScreenPoint(c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera,r.TransformPoint(r.rect.center)));await Task.Delay(120);await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default,400);}
 public static async void Run(){Status="Running";ControllerInput.SimulateFocusedPlayerForTests=true;Application.runInBackground=true;UnityEngine.EventSystems.EventSystem.current.SendMessage("OnApplicationFocus",true);File.WriteAllText(path,"");try{
 pad=InputSystem.AddDevice<Gamepad>();await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
 await Click(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name=="Play"));var slots=UnityEngine.Object.FindFirstObjectByType<GameFoundation.Saves.SaveSlotsPopupView>();Check(slots!=null,"A opens save slots from main menu");slots.RequestDelete(1);await Task.Delay(400);Check(slots.confirmation.activeInHierarchy,"save delete confirmation visible");await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,400);Check(!slots.confirmation.activeSelf&&slots.gameObject.activeInHierarchy,"B cancels delete without closing save list");await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,400);Check(!slots.gameObject.activeInHierarchy,"B closes save list");
 await Send(new GamepadState().WithButton(GamepadButton.Select));await Send(default,500);Check(ControllerInput.HelpVisible,"View opens controller guide");ScreenCapture.CaptureScreenshot(Path.GetFullPath(".ai/deck/controller-guide-final.png"));await Task.Delay(250);await Send(new GamepadState().WithButton(GamepadButton.East));await Send(default,400);Check(!ControllerInput.HelpVisible&&!GameFoundation.UI.PopupMotion.AnyOpen,"B closes animated controller guide");
 UnityEngine.SceneManagement.SceneManager.LoadScene("IntroComic");await Task.Delay(1000);var intro=UnityEngine.Object.FindFirstObjectByType<GameFoundation.Intro.IntroComicController>();int before=intro.RevealedSections;var advance=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.isActiveAndEnabled);await Click(advance);Check(intro.RevealedSections>before||intro.PageIndex>0,"A advances intro comic");ScreenCapture.CaptureScreenshot(Path.GetFullPath(".ai/deck/intro.png"));Status="PASS";
 }catch(Exception e){Status="FAIL "+e;Debug.LogException(e);}finally{ControllerInput.SimulateFocusedPlayerForTests=false;if(pad!=null)InputSystem.RemoveDevice(pad);File.AppendAllText(path,Status);}}
}
#endif
