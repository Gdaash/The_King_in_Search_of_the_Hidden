using System;
using System.Linq;
using System.Collections.Generic;
using GameFoundation.Base;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal static class FieldControls
{
    internal static ButtonVisualTheme Theme => Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
    internal static RectTransform Panel(Transform parent, string prefab)
    {
        var template = Resources.Load<GameObject>("UI/" + prefab);
        return (RectTransform)UnityEngine.Object.Instantiate(template,parent,false).transform;
    }
    internal static Button Bind(Transform panel, string path, Action clicked, string caption=null)
    {
        var button=panel.Find(path).GetComponent<Button>();
        button.onClick.AddListener(()=>clicked());
        if(caption!=null)button.GetComponentInChildren<TMP_Text>().text=GameText.Get(caption);
        return button;
    }
    internal static RectTransform Dialog(Transform overlay, string title, float width,float height, Action close)
    {
        var window=Panel(overlay,"Field Dialog");
        window.name="Window";
        window.sizeDelta=new Vector2(width,height);
        window.Find("Title").GetComponent<TMP_Text>().text=title;
        Bind(window,"Close",close);
        window.GetComponent<CanvasWindowFit>().Fit();
        return window;
    }
    internal static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w,h);
        rect.anchoredPosition = new Vector2(x,y);
        return rect;
    }
    internal static Image Frame(RectTransform rect, Sprite sprite)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        return image;
    }
    internal static TMP_Text Label(Transform parent, string value, float x,float y,float w,float h,int size=24)
    {
        var label = Rect(parent,"Caption",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Theme.neutralLabelColor;
        label.raycastTarget = false;
        label.text = value;
        return label;
    }
    internal static Button Button(Transform parent,string value,float x,float y,float w,float h,Action action=null)
    {
        var row = Rect(parent,value,x,y,w,h);
        var image = Frame(row,Theme.textButtonSprite);
        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        row.gameObject.AddComponent<UnifiedButtonFeedback>();
        Label(row,value,0,0,w-16,h-6);
        if(action!=null) button.onClick.AddListener(()=>action());
        return button;
    }
    // Search only inside this modal. Diagonal neighbours are useful between differently sized rows.
    internal static void ConfineNavigation(IEnumerable<Button> controls)
    {
        var buttons = controls.Where(b => b != null && b.IsActive() && b.IsInteractable()).ToArray();
        foreach (var button in buttons)
        {
            Vector2 position = button.transform.position;
            Button Next(Vector2 direction)
            {
                Button best = null;
                float bestScore = 0;
                foreach (var other in buttons)
                {
                    Vector2 delta = (Vector2)other.transform.position - position;
                    float distance = delta.magnitude;
                    if (distance < .001f) continue;
                    float alignment = Vector2.Dot(direction, delta / distance);
                    if (alignment <= .45f) continue;
                    float score = alignment * alignment * alignment / distance;
                    if (score > bestScore) { best = other; bestScore = score; }
                }
                return best;
            }
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = Next(Vector2.left), selectOnRight = Next(Vector2.right),
                selectOnUp = Next(Vector2.up), selectOnDown = Next(Vector2.down) };
        }
    }
    internal static void Amount(Transform parent, ResourceType resource, int count,float x,float y)
    {
        if(resource==null)return;
        var icon = Rect(parent,resource.Id,x,y,48,48).gameObject.AddComponent<Image>();
        ResourceIconSizing.Apply(icon,resource.resourceIcon);
        icon.raycastTarget=false;
        Label(parent,count.ToString(),x+42,y,40,44);
    }
}

public sealed class FieldWorkshopPopup : MonoBehaviour
{
    static FieldWorkshopPopup open;
    public static bool IsOpen => open!=null;
    private void OnDestroy(){if(open==this)open=null;}
    internal static void Open(FieldWorkshop workshop)
    {
        if(IsOpen || !workshop.Ready)return;
        var canvas = FindFirstObjectByType<GameSpeedControls>()?.GetComponentInParent<Canvas>()?.rootCanvas;
        if(canvas==null)canvas=FindObjectsByType<Canvas>(FindObjectsSortMode.None).FirstOrDefault(c=>c.isRootCanvas && c.renderMode!=RenderMode.WorldSpace);
        if(canvas==null)return;
        var overlay=FieldControls.Rect(canvas.transform,"Field workshop",0,0,0,0);
        overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;
        overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.67f);
        open=overlay.gameObject.AddComponent<FieldWorkshopPopup>();
        open.Build(overlay,workshop);
        GameFoundation.Quests.RequiredTutorialProgress.Record("field_workshop");
    }
    void Build(RectTransform overlay,FieldWorkshop shop)
    {
        var recipes=shop.Recipes.ToArray();
        if(recipes.Length==0){Close();return;}
        var selected=shop.Current??recipes[0];
        int cycles=shop.Current==null?1:shop.Remaining;
        float height=486+(recipes.Length-1)*72;
        var window=FieldControls.Dialog(overlay,FieldExpedition.Name(shop.kind),760,height,Close);
        var productHeading = FieldControls.Label(window, GameText.Get("Продукция"), -142, 0, 345, 36);
        var costHeading = FieldControls.Label(window, GameText.Get("Материалы"), 188, 0, 262, 36);
        productHeading.alignment = TextAlignmentOptions.MidlineLeft;
        var controls=FieldControls.Panel(window,"Field Workshop Controls");
        controls.anchorMin=controls.anchorMax=new Vector2(.5f,0);
        controls.anchoredPosition=new Vector2(0,187);
        var selection=controls.Find("Selection").GetComponent<TMP_Text>();
        var improve=controls.Find("Upgrade").GetComponent<Button>();
        var upgradeLabel=improve.transform.Find("Caption").GetComponent<TMP_Text>();
        var priceIcon=improve.transform.Find("Price").GetComponent<Image>();
        var priceAmount=improve.transform.Find("Amount").GetComponent<TMP_Text>();
        EquipmentKind Improvement() => selected.rollSuccess?selected.successUpgrade:
            Enum.TryParse<EquipmentKind>(selected.id,out var k)?k:EquipmentKind.None;
        var orders=controls.Find("Count").GetComponent<TMP_Text>();
        var buttons=new Button[recipes.Length];
        var styles=new PopupChoiceRowStyle[recipes.Length];
        void Refresh()
        {
            selection.text=GameText.Get("Циклы")+" · "+selected.output.DisplayName;
            var kind=Improvement();
            var info=EntityBalance.Improvement(kind);
            improve.gameObject.SetActive(info!=null);
            float footerReduction = info == null ? 66 : 0;
            selection.rectTransform.anchoredPosition = new Vector2(0, 76 - footerReduction);
            window.sizeDelta = new Vector2(760, height - footerReduction);
            float top = window.sizeDelta.y * .5f;
            productHeading.rectTransform.anchoredPosition = new Vector2(-142, top - 88);
            costHeading.rectTransform.anchoredPosition = new Vector2(188, top - 88);
            for (int i = 0; i < buttons.Length; i++)
                ((RectTransform)buttons[i].transform).anchoredPosition = new Vector2(0, top - 143 - i * 72);
            if(info!=null)
            {
                int current=EquipmentUpgrades.Level(kind);
                upgradeLabel.text=GameText.Get("Улучшить производство")+"  "+current+"/"+EquipmentUpgrades.Maximum(kind);
                improve.interactable=EquipmentUpgrades.CanBuy(kind,info.resource);
                bool hasPrice=current<EquipmentUpgrades.Maximum(kind);
                priceIcon.enabled=hasPrice;priceAmount.gameObject.SetActive(hasPrice);
                if(hasPrice){ResourceIconSizing.Apply(priceIcon,info.resource.resourceIcon);priceAmount.text=EquipmentUpgrades.Cost(kind).ToString();}
            }
            if(selected.rollSuccess)selection.text+=" · "+EquipmentUpgrades.LeatherSuccessPercent+"%";
            orders.text=cycles<0?"∞":cycles.ToString();
            for(int i=0;i<buttons.Length;i++)if(buttons[i]!=null)
                styles[i].SetSelected(recipes[i]==selected);
            FieldControls.ConfineNavigation(window.GetComponentsInChildren<Button>());
        }
        improve.onClick.AddListener(()=>{
            var kind=Improvement();var info=EntityBalance.Improvement(kind);
            if(info!=null)EquipmentUpgrades.TryBuy(kind,info.resource);
            Refresh();
        });
        for(int i=0;i<recipes.Length;i++)
        {
            var recipe=recipes[i];
            var button=FieldControls.Button(window,"",0,0,680,61,()=>{selected=recipe;Refresh();});
            button.name=recipe.id;
            buttons[i]=button;
            styles[i]=new PopupChoiceRowStyle(button, button.image);
            FieldControls.Amount(button.transform,recipe.output,recipe.outputAmount,-293,0);
            FieldControls.Label(button.transform,recipe.output.DisplayName,-68,0,294,54).alignment=TextAlignmentOptions.MidlineLeft;
            FieldControls.Amount(button.transform,recipe.input,recipe.inputAmount,134,0);
            FieldControls.Amount(button.transform,recipe.secondaryInput,recipe.secondaryAmount,245,0);
        }
        FieldControls.Bind(controls,"Decrease",()=>{cycles=Math.Max(1,cycles-1);Refresh();});
        FieldControls.Bind(controls,"Increase",()=>{cycles=Math.Min(999,Math.Max(0,cycles)+1);Refresh();});
        FieldControls.Bind(controls,"Repeat",()=>{cycles=-1;Refresh();});
        FieldControls.Bind(controls,"Order",()=>{shop.Order(selected,cycles);Close();},"Произвести");
        var stop=FieldControls.Bind(controls,"Stop",()=>{shop.StopAfterCycle();Close();},"Завершить цикл");
        stop.interactable=shop.Current!=null;
        Refresh();
        PopupMotion.Show(gameObject,window,overlay.GetComponent<Image>());
        EventSystem.current?.SetSelectedGameObject(buttons[0].gameObject);
    }
    private void Close(){PopupMotion.Hide(gameObject,()=>Destroy(gameObject));}
}
