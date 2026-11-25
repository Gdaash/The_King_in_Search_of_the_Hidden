using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>One consistent daily forecast card per automatic production building.</summary>
    public sealed class NextDayEconomyView : MonoBehaviour
    {
        private RectTransform buildings;
        private readonly RectTransform[] cards = new RectTransform[3];
        private readonly Text[] headings = new Text[3];
        private readonly Text[,] labels = new Text[3,3], amounts = new Text[3,3];
        private readonly Image[,] icons = new Image[3,3];
        private static readonly Color Ink = new(.94f,.90f,.81f), Green = new(.55f,.85f,.54f);

        public static void Refresh(GameObject popup)
        {
            if (popup == null) return;
            var view = popup.GetComponent<NextDayEconomyView>() ?? popup.AddComponent<NextDayEconomyView>();
            view.RefreshData();
        }

        private void Build()
        {
            var prefab=Resources.Load<GameObject>("UI/Daily Buildings");
            buildings=(RectTransform)Instantiate(prefab,transform,false).transform;
            buildings.name="Daily buildings";
            for(int i=0;i<cards.Length;i++)
            {
                cards[i]=(RectTransform)buildings.Find("Daily building "+i);
                headings[i]=cards[i].Find("Building heading").GetComponent<Text>();
                for(int j=0;j<3;j++)
                {
                    var row=cards[i].Find("Daily result "+j);
                    labels[i,j]=row.Find("Label").GetComponent<Text>();
                    icons[i,j]=row.Find("Resource icon").GetComponent<Image>();
                    amounts[i,j]=row.Find("Amount").GetComponent<Text>();
                }
            }
        }

        private void RefreshData()
        {
            if (buildings == null) Build();
            var p=HousingDistrict.Forecast();
            cards[0].gameObject.SetActive(ExpeditionTasks.CoopBuilt);
            cards[1].gameObject.SetActive(BuildingUpgradeService.IsBuilt(HousingDistrict.Fields));
            cards[2].gameObject.SetActive(HousingDistrict.BakeryCapacity>0);
            headings[0].text=UnitDescriptionText.Get("base.district.coop_name","Курятник");
            headings[1].text=UnitDescriptionText.Get("base.district.fields_name","Огороды");
            headings[2].text=UnitDescriptionText.Get("base.bakery.name","Пекарня");
            Result(0,0,"Новые цыплята","Chicken",p.ChicksKept);
            Result(0,1,"Еда от яиц","Meat",p.Eggs);
            Result(0,2,"Еда от лишних цыплят","Meat",p.Chicks-p.ChicksKept);
            Result(1,0,"Еда с огородов","Apple",p.FieldFood);
            Result(2,0,"Расход муки","Flour",-p.FlourUsed);
            Result(2,1,"Выпечка хлеба","Bread",p.Bread);
            Result(2,2,"Предел в день","Flour",HousingDistrict.BakeryCapacity,false);
            for(int j=1;j<3;j++)labels[1,j].transform.parent.gameObject.SetActive(false);
            Layout(GetComponent<ForestForagingView>()?.block.activeSelf == true);
        }

        private void Result(int card,int row,string caption,string resourceId,int value,bool change=true)
        {
            labels[card,row].text=GameText.Get(caption);
            ResourceIconSizing.Apply(icons[card,row],ResourceCatalog.Find(resourceId)?.resourceIcon);
            amounts[card,row].text=(change&&value>0?"+":"")+value;
            amounts[card,row].color=!change||value==0?Ink:value>0?Green:new Color(1,.38f,.37f);
        }

        private static float TextWidth(Text label)
        {
            var display = label.GetComponentInChildren<TMPro.TMP_Text>();
            float width = display != null ? display.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x : label.preferredWidth;
            return Mathf.Ceil(width) + 4;
        }

        private static void CenterResourcePair(RectTransform icon, Text amount, float y)
        {
            float width = TextWidth(amount), iconWidth = icon.rect.width;
            float left = -(iconWidth + 12 + width) * .5f;
            icon.anchoredPosition = new Vector2(left + iconWidth*.5f,y);
            amount.rectTransform.sizeDelta = new Vector2(width,48);
            amount.alignment = TextAnchor.MiddleLeft;
            amount.rectTransform.anchoredPosition = new Vector2(left + iconWidth + 12 + width*.5f,y);
        }

        public void Layout(bool foraging)
        {
            if(buildings==null)return;
            int count=0;
            foreach(var card in cards)if(card.gameObject.activeSelf)count++;
            buildings.gameObject.SetActive(count>0);
            int index=0;
            foreach(var card in cards)
                if(card.gameObject.activeSelf)card.anchoredPosition=new Vector2((index++-(count-1)*.5f)*408,0);
            transform.Find("Close")?.gameObject.SetActive(false);
            float panelHeight=count>0?342:0;
            // Keep a 24-unit gap between the last content block and the action buttons.
            float height=(count>0?326+panelHeight:315)+(foraging?248:0);
            float top=height*.5f;
            Place("Artwork Frame",1280,height,0,0);
            Place("Title",1088,72,0,top-43);
            Place("Description",1200,126,0,top-148);
            var forecast=transform.Find("Description");
            var frame=transform.Find("Artwork Frame").GetComponent<Image>();
            for(int i=0;i<forecast.childCount;i++)
            {
                var row=(RectTransform)forecast.GetChild(i);
                row.sizeDelta=new Vector2(274,126);
                row.anchoredPosition=new Vector2(-459+306*i,0);
                if(row.TryGetComponent<Image>(out var background))
                {
                    background.sprite=frame.sprite; background.type=Image.Type.Sliced;
                    background.pixelsPerUnitMultiplier=frame.pixelsPerUnitMultiplier;
                    background.color=Color.white;
                }
                ((RectTransform)row.Find("Label")).sizeDelta=new Vector2(250,56);
                CenterResourcePair((RectTransform)row.Find("Icon"),row.Find("Amount").GetComponent<Text>(),-24);
            }
            buildings.anchoredPosition=new Vector2(0,top-222-panelHeight*.5f);
            float panelBottom=top-222-panelHeight;
            Place("Forest Foraging",1096,224,0,count>0?panelBottom-136:top-347);
            Place("Confirm",340,56,-182,-top+52);
            Place("Cancel",340,56,182,-top+52);
            var canvas=GetComponentInParent<Canvas>()?.rootCanvas.transform as RectTransform;
            float fit=canvas==null?1:Mathf.Min(1,(canvas.rect.height-120)/height,(canvas.rect.width-64)/1280);
            foreach(string name in new[]{"Artwork Frame","Title","Description","Daily buildings","Forest Foraging","Confirm","Cancel"})
            {
                var rect=transform.Find(name) as RectTransform;
                if(rect==null)continue;
                rect.localScale=new Vector3(fit,fit,1); rect.anchoredPosition*=fit;
            }
        }

        private void Place(string name, float w, float h, float x, float y)
        {
            var r = transform.Find(name) as RectTransform;
            if (r == null) return;
            r.sizeDelta = new Vector2(w,h); r.anchoredPosition = new Vector2(x,y);
        }
    }
}
