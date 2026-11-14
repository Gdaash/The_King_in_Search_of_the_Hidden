#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using GameFoundation.InputSupport;
using GameFoundation.MetaProgression;
public static class ControllerWorldValidation
{
 private static void EventSystemFocus() { UnityEngine.EventSystems.EventSystem.current?.SendMessage("OnApplicationFocus",true); }
    public static string Status="Not started";
 static Gamepad pad;
 static string path=".ai/deck/world-tests.txt";
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(path,"PASS "+name+"\n");}
 static void Point(Vector2 p)=>typeof(ControllerInput).GetProperty("Pointer").SetValue(null,p);
 static async Task Send(GamepadState state,int ms=180){EventSystemFocus();InputSystem.QueueStateEvent(pad,state);await Task.Delay(ms);}
 public static async void Run(){Status="Running";ControllerInput.SimulateFocusedPlayerForTests=true;Application.runInBackground=true;UnityEngine.EventSystems.EventSystem.current.SendMessage("OnApplicationFocus",true);File.WriteAllText(path,"");try{
 await Task.Delay(1200);pad=InputSystem.AddDevice<Gamepad>();await Send(new GamepadState{rightStick=Vector2.right});await Send(default);
 var light=UnityEngine.Object.FindFirstObjectByType<WorldFlashlightAvailability>();light.ActivateAvailableLights();await Task.Delay(500);
 var beam=UnityEngine.Object.FindObjectsByType<CrystalLightBeam>(FindObjectsSortMode.None).First(b=>b.MarkerVisible);
 Point(Camera.main.WorldToScreenPoint(beam.MarkerPosition));await Task.Delay(150);
 await Send(new GamepadState{leftTrigger=1});Check(light.IsDragging,"LT picks up real light marker without A");
 var pointerBefore=ControllerInput.Pointer;
 await Send(new GamepadState{leftTrigger=1,rightStick=Vector2.right},250);
 Check(light.IsDragging && ControllerInput.Pointer.x>pointerBefore.x,"LT stays held while right stick moves real beam");
 await Send(default);Check(!light.IsDragging,"LT release drops real light marker");
 Point(Camera.main.WorldToScreenPoint(beam.MarkerPosition));await Task.Delay(150);
 await Send(new GamepadState().WithButton(GamepadButton.South));Check(light.IsDragging,"A picks up real light marker");
 var hex=HexBlocker.ActiveInstances.First(h=>h.groupID==0);Point(Camera.main.WorldToScreenPoint(hex.transform.position));await Send(new GamepadState().WithButton(GamepadButton.South));await Send(default);Check(!light.IsDragging,"A release drops light on hex");Check((beam.MarkerPosition-(Vector2)hex.transform.position).sqrMagnitude<1,"light snapped to target hex");
 hex.AssignContent(null,0,false);hex.RemoveHex();await Task.Delay(1000);
 var military=UnityEngine.Object.FindFirstObjectByType<WorldMilitaryDeploymentController>();
 if(military.ActiveUnits.Count==0){GlobalResourceManager.Instance.AddResource(ResourceCatalog.Find("Slinger"),1);military.RefreshAndDeployStoredWarriors();await Task.Delay(350);}
 Point(Camera.main.WorldToScreenPoint(beam.MarkerPosition));Check(light.CanToggleMilitaryAt(beam.MarkerPosition),"opened lit hex permits military order with a warrior");
 await Send(new GamepadState().WithButton(GamepadButton.West));await Send(default,300);Check(beam.Flag.MilitaryMode,"X enables defensive mode on actual hex");
 await Send(new GamepadState().WithButton(GamepadButton.West));await Send(default,300);Check(!beam.Flag.MilitaryMode,"X disables defensive mode on actual hex");
 Point(new Vector2(Screen.width*.75f,Screen.height*.5f));var pos=Camera.main.transform.position;await Send(new GamepadState{leftStick=Vector2.right},500);await Send(default);Check((Camera.main.transform.position-pos).sqrMagnitude>.01f,"left stick pans battle camera");
 float zoom=Camera.main.orthographicSize;await Send(new GamepadState{rightTrigger=1,leftStick=Vector2.up},500);await Send(default);Check(Camera.main.orthographicSize<zoom,"RT plus left stick zooms battle camera");
 GameSpeedControls.SetSimulationSpeed(1);await Send(new GamepadState().WithButton(GamepadButton.North));await Send(default);Check(GameSpeedControls.SimulationSpeed==0,"Y pauses battle");await Send(new GamepadState().WithButton(GamepadButton.North));await Send(default);Check(GameSpeedControls.SimulationSpeed>0,"Y resumes battle");
 var tower=PortalTowerProgression.Instance;typeof(PortalTowerProgression).GetMethod("PrepareWeaponPractice",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(tower,null);await Task.Delay(200);await Send(new GamepadState().WithButton(GamepadButton.RightShoulder));await Send(default);Check(tower.ActiveWeapon==PortalTowerBalance.Weapon.Bolts,"RB selects available weapon");await Send(new GamepadState().WithButton(GamepadButton.LeftShoulder));await Send(default);Check(tower.ActiveWeapon==PortalTowerBalance.Weapon.None,"LB returns to weapon off slot");
 ScreenCapture.CaptureScreenshot(Path.GetFullPath(".ai/deck/world-controller.png"));Status="PASS";
 }catch(Exception e){Status="FAIL "+e;Debug.LogException(e);}finally{ControllerInput.SimulateFocusedPlayerForTests=false;if(pad!=null)InputSystem.RemoveDevice(pad);File.AppendAllText(path,Status);}}
}
#endif
