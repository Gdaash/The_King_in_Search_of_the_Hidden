#if UNITY_EDITOR
using System.Linq;
using GameFoundation.Settings;
using GameFoundation.InputSupport;
using GameFoundation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class SettingsControlsPrefabBuilder
{
    private static ButtonVisualTheme theme;
    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false); rect.sizeDelta = size; rect.anchoredPosition = position; return rect;
    }
    private static TMP_Text Text(string name, Transform parent, Vector2 size, Vector2 position, string caption)
    {
        var text = Rect(name,parent,size,position).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI"); text.fontSize = 26;
        text.color = theme.neutralLabelColor; text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false; text.text = caption; return text;
    }
    private static Button Button(string name, Transform parent, Vector2 size, Vector2 position, string caption)
    {
        var rect = Rect(name,parent,size,position); var image = rect.gameObject.AddComponent<Image>();
        image.sprite = theme.textButtonSprite; image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 100f / (image.sprite.pixelsPerUnit*2);
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None;
        var label = Text("Label",rect,size-new Vector2(20,8),Vector2.zero,caption);
        label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(10,4); label.rectTransform.offsetMax = new Vector2(-10,-4);
        rect.gameObject.AddComponent<UnifiedButtonFeedback>(); return button;
    }
    [MenuItem("Tools/Input/Build settings controls")]
    public static void Build()
    {
        const string path = "Assets/Prefabs/UI/SettingsPopup.prefab";
        theme = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (string name in new[]{"Settings General Tab","Settings Controls Tab","Controls Panel"})
                if (root.transform.Find(name) != null) Object.DestroyImmediate(root.transform.Find(name).gameObject);
            var view = root.GetComponent<SettingsControlsView>() ?? root.AddComponent<SettingsControlsView>();
            string[] generalNames = {"Master Label","Master","Music Label","Music","Effects Label","Effects","Fullscreen","VSync","Language Options"};
            view.generalObjects = generalNames.Select(n=>root.transform.Find(n)?.gameObject).Where(x=>x!=null).ToArray();
            view.generalTab = Button("Settings General Tab",root.transform,new Vector2(310,56),new Vector2(-166,310),"Общие");
            view.controlsTab = Button("Settings Controls Tab",root.transform,new Vector2(310,56),new Vector2(166,310),"Управление");
            var panel = Rect("Controls Panel",root.transform,new Vector2(1000,700),Vector2.zero);
            view.controlsPanel = panel.gameObject;
            view.keyboardTab = Button("Keyboard",panel,new Vector2(466,54),new Vector2(-245,235),"Клавиатура и мышь");
            view.gamepadTab = Button("Gamepad",panel,new Vector2(466,54),new Vector2(245,235),"Геймпад");
            view.status = Text("Input status",panel,new Vector2(956,46),new Vector2(0,179),"Способ управления меняется автоматически"); view.status.fontSize=22;
            var scrollRoot = Rect("Control list",panel,new Vector2(956,432),new Vector2(0,-64));
            var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>(); view.scroll = scroll;
            var viewport = Rect("Viewport",scrollRoot,new Vector2(936,432),new Vector2(-10,0));
            var image = viewport.gameObject.AddComponent<Image>(); image.color = new Color(0,0,0,0); viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content",viewport,new Vector2(936,0),Vector2.zero);
            content.anchorMin = new Vector2(0,1); content.anchorMax=Vector2.one; content.pivot = new Vector2(.5f,1); content.sizeDelta=Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 8;
            layout.padding = new RectOffset(4,4,4,4); layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var track = Rect("Scrollbar",scrollRoot,new Vector2(8,424),new Vector2(474,0));
            track.gameObject.AddComponent<Image>().color = new Color(.14f,.11f,.17f);
            var handle = Rect("Handle",track,new Vector2(8,80),Vector2.zero);
            handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;handle.offsetMin=handle.offsetMax=Vector2.zero;
            var handleImage = handle.gameObject.AddComponent<Image>(); handleImage.color = new Color(.50f,.43f,.56f);
            var bar = track.gameObject.AddComponent<Scrollbar>(); bar.direction=Scrollbar.Direction.BottomToTop; bar.handleRect=handle; bar.targetGraphic=handleImage;
            scroll.viewport=viewport; scroll.content=content; scroll.horizontal=false; scroll.vertical=true; scroll.scrollSensitivity=42;
            scroll.movementType=ScrollRect.MovementType.Clamped; scroll.verticalScrollbar=bar; scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            var row = Rect("Row Template",content,new Vector2(928,64),Vector2.zero);
            row.gameObject.AddComponent<Image>().color=new Color(.16f,.135f,.19f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight=64;
            var label = Text("Action",row,new Vector2(676,60),new Vector2(-112,0),"Перемещение камеры"); label.alignment=TextAlignmentOptions.MidlineLeft;
            Button("Binding",row,new Vector2(208,52),new Vector2(342,0),"A");
            view.rowTemplate=row; row.gameObject.SetActive(false);
            var keyboardContent = Object.Instantiate(content,viewport); keyboardContent.name="Keyboard Content";
            Object.DestroyImmediate(keyboardContent.GetChild(0).gameObject);
            view.keyboardContent=keyboardContent;view.gamepadContent=content;content.name="Gamepad Content";
            var padRows=new System.Collections.Generic.List<SettingsControlsView.ControlRow>();
            var keyboardRows=new System.Collections.Generic.List<SettingsControlsView.ControlRow>();
            void Add(string action,string fixedKey,RectTransform parent,System.Collections.Generic.List<SettingsControlsView.ControlRow> rows)
            {
                var item=Object.Instantiate(row,parent);item.name=action;item.gameObject.SetActive(true);
                item.GetComponent<Image>().color=rows.Count%2==0?new Color(.16f,.135f,.19f,1):new Color(.08f,.065f,.10f,0);
                var label=item.Find("Action").GetComponent<TMP_Text>();label.text=ControlsText.Get(action);
                var button=item.Find("Binding").GetComponent<Button>();var key=button.GetComponentInChildren<TMP_Text>();
                key.text=fixedKey==null?ControllerBindings.Label((ControllerAction)System.Enum.Parse(typeof(ControllerAction),action)):fixedKey=="Wheel"?ControlsText.Get("Wheel"):fixedKey;
                if(fixedKey!=null){button.enabled=false;button.GetComponent<UnifiedButtonFeedback>().enabled=false;button.targetGraphic.raycastTarget=false;}
                else button.interactable=false;
                rows.Add(new SettingsControlsView.ControlRow{label=label,key=key,button=button,action=action,fixedKey=fixedKey});
            }
            Add("Cursor","RS",content,padRows);Add("Camera","LS",content,padRows);
            foreach(ControllerAction action in System.Enum.GetValues(typeof(ControllerAction)))Add(action.ToString(),null,content,padRows);
            string[] actions={"MoveCamera","Confirm","Context","ZoomScroll","WeaponOff","Weapons","Speed","Pause","Back"};
            string[] keys={"W A S D","LMB","RMB","Wheel","1","2 – 7","F1 F2 F3","Space","Esc"};
            for(int i=0;i<actions.Length;i++)Add(actions[i],keys[i],keyboardContent,keyboardRows);
            view.keyboardRows=keyboardRows.ToArray();view.gamepadRows=padRows.ToArray();
            content.gameObject.SetActive(false);scroll.content=keyboardContent;
            view.footer=Text("Rebinding help",panel,new Vector2(956,72),new Vector2(0,-328),""); view.footer.fontSize=22;
            view.resetButton=Button("Reset bindings",panel,new Vector2(330,56),new Vector2(0,-396),"По умолчанию");
            panel.gameObject.SetActive(false);
            view.ApplyLayout();
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
#endif
