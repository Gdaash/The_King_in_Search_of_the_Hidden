using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.Localization;
namespace GameFoundation.MetaProgression
{
 public sealed class WorldCasualtyPopup:MonoBehaviour
 {
  public Font font;
  public Sprite panelSprite,buttonSprite;
  public Button closeTemplate;
  public RectTransform windowTemplate;
  private RectTransform window;
  private RectTransform content;
  private ScrollRect scroll;
  private Button close;
  private Button okay;
  private readonly List<CanvasGroup> icons=new();
  private Action completed;
  public static float RevealInterval(int count)=>count>0?Mathf.Min(.5f,2f/count):0;
  public static int DisplayedIcons(int count)=>count<10?Mathf.Max(0,count):1;
  private RectTransform Rect(Transform parent,string name,Vector2 size,Vector2 position)
  {var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.sizeDelta=size;rect.anchoredPosition=position;return rect;}
  private Text Text(Transform parent,string text,Vector2 size,Vector2 position,int sizeFont=26)
  {var rect=Rect(parent,"Label",size,position);var label=rect.gameObject.AddComponent<Text>();label.font=font;label.fontSize=sizeFont;label.text=text;label.color=new Color(.94f,.91f,.82f);label.alignment=TextAnchor.MiddleCenter;label.horizontalOverflow=HorizontalWrapMode.Wrap;label.raycastTarget=false;GameFoundation.UI.QuestReadingText.Ensure(label);return label;}
  public void Show(IReadOnlyDictionary<ResourceType,int> dead,IReadOnlyDictionary<ResourceType,int> missing,Action onComplete,int dustAmount=0)
  {
   StopAllCoroutines();if(window!=null){window.gameObject.SetActive(false);Destroy(window.gameObject);}icons.Clear();completed=onComplete;
   gameObject.SetActive(true);transform.SetAsLastSibling();
   var backdrop=GetComponent<Image>();backdrop.color=new Color(0,0,0,.75f);backdrop.raycastTarget=true;
   window=Instantiate(windowTemplate,transform);window.name="Losses Window";window.gameObject.SetActive(true);
   var viewport=(RectTransform)window.Find("Viewport");content=(RectTransform)viewport.Find("Content");scroll=viewport.GetComponent<ScrollRect>();
   GameFoundation.UI.QuestReadingText.Ensure(window.Find("Title").GetComponent<Text>());
   float top=0;Block(dead,"world.losses.dead","Погибли в бою",ref top);Block(missing,"world.losses.missing","Не вернулись в портал",ref top);Promotions(ref top);
   content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,top);
   var canvasRect=GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
   float maximumHeight=canvasRect!=null?canvasRect.rect.height-200:800;
   float height=Mathf.Min(Mathf.Max(300,top+174),maximumHeight);window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
   viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height-174);
   var track=(RectTransform)window.Find("Scrollbar");track.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height-174);track.gameObject.SetActive(top>height-174+.5f);
   close=window.Find("Close").GetComponent<Button>();close.onClick=new Button.ButtonClickedEvent();close.onClick.AddListener(Acknowledge);close.GetComponent<GameFoundation.UI.PopupClosePlacement>().Refresh();close.gameObject.SetActive(false);
   okay=window.Find("OK").GetComponent<Button>();var buttonRect=(RectTransform)okay.transform;buttonRect.anchoredPosition=new Vector2(0,-height+76);okay.onClick.AddListener(Acknowledge);
   GameFoundation.Quests.QuestTutorialArrow.Attach(okay, () => gameObject.activeInHierarchy && GameFoundation.Quests.RequiredTutorialProgress.StoryActive, pointFromLeft:true, stepId:"world.losses");
   GameFoundation.UI.QuestReadingText.Ensure(okay.GetComponentInChildren<Text>());okay.gameObject.SetActive(false);
   GameFoundation.UI.PopupMotion.Show(gameObject,window,backdrop);
   StartCoroutine(Reveal());
  }
  private static string Tr(string key,string fallback){var value=LocalizationService.Instance?.Get(key);return string.IsNullOrEmpty(value)||value==key?fallback:value;}
  private void Promotions(ref float top)
  {
   var values=WorldCasualties.Promotions.OrderBy(p=>p.type,StringComparer.Ordinal).ThenBy(p=>p.id,StringComparer.Ordinal).ToArray();
   if(values.Length==0)return;
   var heading=Text(content,Tr("world.losses.promoted","Повысили уровень"),new Vector2(684,42),new Vector2(0,-top),28);heading.color=new Color(.62f,.91f,.50f);top+=54;
   int index=0;
   var descriptions=Resources.Load<GameFoundation.UI.UnitDescriptionCatalog>("UI/Unit Details/Unit Description Catalog");
   foreach(var promotion in values)
   {
    var resource=ResourceCatalog.Find(promotion.type);var sprite=resource!=null?resource.resourceIcon:null;
    Vector2 size=sprite!=null?sprite.rect.size*2:new Vector2(48,48);
    string level=string.Format(Tr("world.losses.promotion","{0} → {1} (+{2})"),Rank(promotion.before),Rank(promotion.after),promotion.after-promotion.before);
    if(promotion.died)level+=" · <color=#FF7D7D>"+Tr("world.losses.promotion.dead","Погиб в бою")+"</color>";
    else if(promotion.didNotReturn)level+=" · <color=#FFD673>"+Tr("world.losses.promotion.missing","Не вернулся в портал")+"</color>";
    string name=(descriptions?.Find(promotion.type)?.Title??(resource!=null?resource.DisplayName:promotion.type))+" #"+(++index);
    float width=628-size.x;
    var row=Rect(content,"Promotion "+promotion.id,new Vector2(684,90),new Vector2(0,-top));
    var background=row.gameObject.AddComponent<Image>();background.color=index%2==1?new Color(.16f,.14f,.20f):new Color(.10f,.09f,.13f);background.raycastTarget=false;
    var group=row.gameObject.AddComponent<CanvasGroup>();group.alpha=0;icons.Add(group);
    var nameLabel=Text(row,name,new Vector2(width,38),new Vector2(size.x*.5f+8,-8),24);nameLabel.alignment=TextAnchor.MiddleLeft;
    var levelLabel=Text(row,level,new Vector2(width,36),new Vector2(size.x*.5f+8,-52),22);levelLabel.alignment=TextAnchor.MiddleLeft;levelLabel.color=new Color(.62f,.91f,.50f);
    var rendered=levelLabel.GetComponentInChildren<TMPro.TMP_Text>(true);
    float textHeight=rendered!=null?Mathf.Max(36,Mathf.Ceil(rendered.GetPreferredValues(level,width,float.PositiveInfinity).y)+2):Mathf.Max(36,levelLabel.preferredHeight+2);
    levelLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,textHeight);
    float rowHeight=Mathf.Max(64+textHeight,size.y+20);row.sizeDelta=new Vector2(684,rowHeight);
    var iconRect=Rect(row,"Icon",size,new Vector2(-326+size.x*.5f,-(rowHeight-size.y)*.5f));var icon=iconRect.gameObject.AddComponent<Image>();ResourceIconSizing.Apply(icon,sprite);icon.raycastTarget=false;
    top+=rowHeight+8;
   }
   top+=12;
  }
  private static string Rank(int rank)=>string.Format(Tr(MilitaryExperienceService.IsVeteran(rank)?"military.rank.veteran":"military.rank.recruit",MilitaryExperienceService.IsVeteran(rank)?"Ветеран {0}":"Уровень {0}"),MilitaryExperienceService.DisplayLevel(rank));
  private void Block(IReadOnlyDictionary<ResourceType,int> losses,string key,string fallback,ref float top)
  {
   var values=losses.Where(pair=>pair.Key!=null&&pair.Value>0).OrderBy(pair=>pair.Key.isHumanResource?0:1).ThenBy(pair=>pair.Key.Id,StringComparer.Ordinal).ToArray();if(values.Length==0)return;
   var heading=Text(content,Tr(key,fallback),new Vector2(708,42),new Vector2(0,-top),28);heading.color=key.EndsWith("dead")?new Color(1,.49f,.49f):new Color(1,.84f,.45f);top+=54;
   float x=-342,rowHeight=0;
   foreach(var pair in values)
   {
    bool grouped=pair.Value>=10;int number=DisplayedIcons(pair.Value);
    for(int i=0;i<number;i++)
    {
     Vector2 size=pair.Key.resourceIcon!=null?pair.Key.resourceIcon.rect.size*2:new Vector2(48,48);float width=grouped?Mathf.Max(148,size.x+92):Mathf.Max(60,size.x+12);float height=Mathf.Max(56,size.y+8);
     if(x+width>354){top+=rowHeight+12;x=-342;rowHeight=0;}
     var cell=Rect(content,"Lost "+pair.Key.Id,new Vector2(width,height),new Vector2(x+width*.5f,-top));var group=cell.gameObject.AddComponent<CanvasGroup>();group.alpha=0;icons.Add(group);
     var iconRect=Rect(cell,"Icon",size,new Vector2(grouped?-width*.5f+size.x*.5f+4:0,-(height-size.y)*.5f));var icon=iconRect.gameObject.AddComponent<Image>();ResourceIconSizing.Apply(icon,pair.Key.resourceIcon);icon.raycastTarget=false;
     if(grouped){var count=Text(cell,"×"+pair.Value,new Vector2(width-size.x-12,height),new Vector2(size.x*.5f+2,0),26);count.resizeTextForBestFit=true;count.resizeTextMinSize=16;count.resizeTextMaxSize=26;}
     x+=width+6;rowHeight=Mathf.Max(rowHeight,height);
    }
   }
   top+=rowHeight+24;
  }
  private IEnumerator Reveal()
  {
   float interval=RevealInterval(icons.Count);
   foreach(var icon in icons){icon.alpha=1;yield return new WaitForSecondsRealtime(interval);}
   okay.gameObject.SetActive(true);
   if(close!=null)close.gameObject.SetActive(true);
  }
  private void Acknowledge(){var callback=completed;completed=null;GameFoundation.UI.PopupMotion.Hide(gameObject,callback);}
 }
}
