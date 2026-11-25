using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.MetaProgression;
using GameFoundation.Localization;
public static class WorldCasualtyPopupSetup
{
 public static void ConfigureWindow(WorldCasualtyPopup view)
 {
  if(view.windowTemplate!=null)UnityEngine.Object.DestroyImmediate(view.windowTemplate.gameObject);
  RectTransform Rect(Transform parent,string name,Vector2 size,Vector2 position){var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);rect.sizeDelta=size;rect.anchoredPosition=position;return rect;}
  Text Label(Transform parent,string name,string text,string key,Vector2 size,Vector2 position,int fontSize){var rect=Rect(parent,name,size,position);var label=rect.gameObject.AddComponent<Text>();label.font=view.font;label.fontSize=fontSize;label.text=text;label.color=new Color(.94f,.91f,.82f);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;label.gameObject.AddComponent<LocalizedText>().SetKey(key);return label;}
  var window=Rect(view.transform,"Window Template",new Vector2(780,800),Vector2.zero);window.anchorMin=window.anchorMax=window.pivot=new Vector2(.5f,.5f);var background=window.gameObject.AddComponent<Image>();background.sprite=view.panelSprite;background.type=Image.Type.Sliced;
  Label(window,"Title","Итоги отряда","world.losses.title",new Vector2(620,44),new Vector2(0,-24),30);
  var viewport=Rect(window,"Viewport",new Vector2(720,626),new Vector2(0,-82));viewport.gameObject.AddComponent<Image>().color=new Color(0,0,0,.01f);viewport.gameObject.AddComponent<Mask>().showMaskGraphic=false;
  var content=Rect(viewport,"Content",new Vector2(708,100),Vector2.zero);var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;
  var standard=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Base/Laboratory Popup.prefab").GetComponentInChildren<Scrollbar>(true);
  var scrollbar=UnityEngine.Object.Instantiate(standard,window);scrollbar.name="Scrollbar";
  var track=(RectTransform)scrollbar.transform;track.anchorMin=track.anchorMax=track.pivot=new Vector2(.5f,1);track.sizeDelta=new Vector2(8,626);track.anchoredPosition=new Vector2(364,-82);
  scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
  var close=UnityEngine.Object.Instantiate(view.closeTemplate,window);close.name="Close";close.onClick=new Button.ButtonClickedEvent();var placement=close.GetComponent<GameFoundation.UI.PopupClosePlacement>()??close.gameObject.AddComponent<GameFoundation.UI.PopupClosePlacement>();placement.frame=window;placement.Refresh();
  var buttonRect=Rect(window,"OK",new Vector2(280,52),new Vector2(0,-724));var image=buttonRect.gameObject.AddComponent<Image>();image.sprite=Resources.Load<GameFoundation.UI.ButtonVisualTheme>("UI/ButtonVisualTheme")?.textButtonSprite??view.buttonSprite;image.type=Image.Type.Sliced;var button=buttonRect.gameObject.AddComponent<Button>();button.targetGraphic=image;button.transition=Selectable.Transition.None;buttonRect.gameObject.AddComponent<GameFoundation.UI.UnifiedButtonFeedback>();var caption=Label(buttonRect,"Label","OK","world.losses.ok",new Vector2(248,40),new Vector2(0,-4),24);buttonRect.gameObject.AddComponent<GameFoundation.UI.ActionButtonLabelColor>().Configure(caption);
  view.windowTemplate=window;window.gameObject.SetActive(false);
 }
 public static string Apply()
 {
  const string path="Assets/Prefabs/UI/Screens/World Screen HUD.prefab";var root=PrefabUtility.LoadPrefabContents(path);
  try
  {
   var escape=root.GetComponentInChildren<WorldEscapeController>(true);var prior=root.transform.Find("World Casualties");if(prior!=null)UnityEngine.Object.DestroyImmediate(prior.gameObject);
   var popup=new GameObject("World Casualties",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(Image),typeof(WorldCasualtyPopup));popup.transform.SetParent(root.transform,false);
   var rect=(RectTransform)popup.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
   var canvas=popup.GetComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=32760;
   var common=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Game Menu.prefab").transform.Find("Window");var view=popup.GetComponent<WorldCasualtyPopup>();view.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Pixellari Cyrillic/Pixellari-Cyrillic.ttf");view.panelSprite=common.GetComponent<Image>().sprite;view.buttonSprite=common.Find("Settings").GetComponent<Button>().image.sprite;
   view.closeTemplate=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Base/Barracks Popup.prefab").transform.Find("Window/Close").GetComponent<Button>();
   ConfigureWindow(view);
   var so=new SerializedObject(escape);so.FindProperty("casualtyPopup").objectReferenceValue=view;so.ApplyModifiedPropertiesWithoutUndo();popup.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
  }finally{PrefabUtility.UnloadPrefabContents(root);}
  var table=AssetDatabase.LoadAssetAtPath<LocalizationTable>("Assets/Resources/Localization/Base Localization.asset");
  void Add(string key,string[] values){var e=table.entries.Find(x=>x.key==key);if(e==null){e=new LocalizationTable.Entry{key=key};table.entries.Add(e);}e.values=values.ToList();}
  Add("world.losses.dead",new[]{"Погибли в бою","Killed in battle","Morts au combat","战斗中阵亡","Caduti in battaglia","Im Kampf gefallen","Caídos en combate","Mortos em combate"});
  Add("world.losses.missing",new[]{"Не вернулись в портал","Did not return to the portal","Non revenus au portail","未能返回传送门","Non tornati al portale","Nicht zum Portal zurückgekehrt","No regresaron al portal","Não retornaram ao portal"});
  Add("world.return.received",new[]{"Получено","Received","Obtenu","获得","Ricevuto","Erhalten","Recibido","Recebido"});
  Add("world.losses.ok",new[]{"OK","OK","OK","确定","OK","OK","Aceptar","OK"});EditorUtility.SetDirty(table);AssetDatabase.SaveAssetIfDirty(table);return "World losses popup installed and localized in eight languages";
 }
}
