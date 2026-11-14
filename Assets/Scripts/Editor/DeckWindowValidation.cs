#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.Base;
public static class DeckWindowValidation
{
 public static string Status="Not started";
 public static async void Run(){Status="Running";var report=new List<object>();var ui=UnityEngine.Object.FindFirstObjectByType<BaseUIController>();var language=GameFoundation.Localization.LocalizationService.Instance;var original=language.Language;try{
 var methods=new[]{"OpenHousing","OpenBlacksmith","OpenLaboratory","OpenMap","OpenMagicLibrary","NextDay","OpenSettings"};
 foreach(var method in methods){typeof(BaseUIController).GetMethod(method).Invoke(ui,null);await Task.Delay(650);
 foreach(var lang in new[]{"ru","en","de","fr","it","es-ES","pt-BR","zh-Hans"}){language.SetLanguage(lang);await Task.Delay(130);Canvas.ForceUpdateCanvases();var windows=UnityEngine.Object.FindObjectsByType<GameFoundation.UI.CanvasWindowFit>(FindObjectsSortMode.None).Where(f=>f.enabled).Select(f=>Measure((RectTransform)f.transform)).ToArray();report.Add(new{method,lang,windows});if(lang=="ru")ScreenCapture.CaptureScreenshot(Path.GetFullPath(".ai/deck/"+method+".png"));}
 language.SetLanguage(original);var close=method switch{"OpenHousing"=>"CloseHousing","OpenBlacksmith"=>"CloseBlacksmith","OpenLaboratory"=>"CloseLaboratory","OpenMap"=>"CloseMap","OpenMagicLibrary"=>"CloseMagicLibrary","NextDay"=>"CancelNextDay",_=>"CloseSettings"};typeof(BaseUIController).GetMethod(close).Invoke(ui,null);await Task.Delay(450);}
 Status="Completed "+report.Count+" states";
 }catch(Exception e){Status="FAIL "+e;}finally{language.SetLanguage(original);File.WriteAllText(".ai/deck/windows.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));File.WriteAllText(".ai/deck/windows-status.txt",Status);}}
 static object Measure(RectTransform r){var corners=new Vector3[4];r.GetWorldCorners(corners);var canvas=r.GetComponentInParent<Canvas>();var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;var points=corners.Select(c=>RectTransformUtility.WorldToScreenPoint(cam,c)).ToArray();float left=points.Min(p=>p.x),right=points.Max(p=>p.x),bottom=points.Min(p=>p.y),top=points.Max(p=>p.y);return new{name=r.name,left,right,bottom,top,fits=left>=0&&bottom>=0&&right<=Screen.width+.5f&&top<=Screen.height+.5f};}
}
#endif
