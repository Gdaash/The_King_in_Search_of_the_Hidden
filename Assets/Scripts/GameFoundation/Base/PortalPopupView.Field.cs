using System.Collections.Generic;
using System.Linq;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class PortalPopupView
    {
        private TMP_Text fieldDanger, scoutLevel, mapCaption, resourcesCaption, scoutCaption, scoutMessage;
        private Button lowerDanger, raiseDanger, improveScout, findBuildings, contracts, chooseTarget;
        private readonly List<(ResourceType type,TMP_Text count)> fieldRows = new();
        private int displayedDanger = -1, displayedSeed;
        internal void InstallFieldPortal(RectTransform map,RectTransform post,RectTransform list,Text oldCaption)
        {
            if(list!=null)list.gameObject.SetActive(false);
            if(oldCaption!=null)oldCaption.gameObject.SetActive(false);
            foreach(Transform child in post)child.gameObject.SetActive(false);
            portalLevel.gameObject.SetActive(false);
            var mapControls=FieldControls.Panel(map,"Field Map Settings");
            mapCaption=mapControls.Find("Title").GetComponent<TMP_Text>();
            lowerDanger=FieldControls.Bind(mapControls,"Decrease",()=>ChangeDanger(-1));
            raiseDanger=FieldControls.Bind(mapControls,"Increase",()=>ChangeDanger(1));
            fieldDanger=mapControls.Find("Danger").GetComponent<TMP_Text>();
            resourcesCaption=mapControls.Find("Resources").GetComponent<TMP_Text>();
            for(int i=0;i<FieldExpedition.ResourceIds.Length;i++)
            {
                var resource=ResourceCatalog.Find(FieldExpedition.ResourceIds[i]);
                if(resource==null)continue;
                float x=i%2==0?-119:119,y=50-i/2*46;
                var row=FieldControls.Rect(map,resource.Id,x,y,230,45);
                row.gameObject.AddComponent<Image>().color=i/2%2==0?new Color(.17f,.14f,.195f):new Color(.135f,.11f,.16f);
                var icon=FieldControls.Rect(row,"Icon",-67,0,48,48).gameObject.AddComponent<Image>();
                ResourceIconSizing.Apply(icon,resource.resourceIcon);
                var count=FieldControls.Label(row,"",25,0,120,44);
                var button=row.gameObject.AddComponent<Button>();button.targetGraphic=row.GetComponent<Image>();
                BaseDisabledButtonHint.Set(button,BaseDisabledButtonHint.Reason.Resources,actionDetail:resource.DisplayName);
                fieldRows.Add((resource,count));
            }
            var scout=FieldControls.Panel(post,"Field Scout Post");
            scoutCaption=scout.Find("Title").GetComponent<TMP_Text>();
            scoutLevel=scout.Find("Level").GetComponent<TMP_Text>();
            scoutMessage=scout.Find("Description").GetComponent<TMP_Text>();
            improveScout=FieldControls.Bind(scout,"Upgrade",()=>{Reconnaissance.BuildOrUpgrade();Refresh();});
            GameFoundation.Quests.QuestTutorialArrow.Attach(improveScout,()=>Reconnaissance.Level==0 && Reconnaissance.CanBuildOrUpgrade && GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance"));
            findBuildings=FieldControls.Bind(scout,"Survey",()=>{
                if(Reconnaissance.Level>0 && !Reconnaissance.SurveyBuildings)
                    BuildingUpgradeService.TryPurchaseDistrictCost(FieldExpedition.Settings.buildingSurveyPrice,()=>SaveSlotPrefs.SetInt("field.survey.buildings",1));
                Refresh();});
            chooseTarget = FieldControls.Bind(scout, "Target", () => OpenReconnaissance(true));
            contracts=FieldControls.Bind(scout,"Contracts",()=>{
                var district=FindFirstObjectByType<MilitaryBuildingsController>();
                district?.OpenReconContracts(()=>{UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(contracts.gameObject);Refresh();});});
        }
        private void ChangeDanger(int offset){FieldExpedition.SetDanger(FieldExpedition.Danger+offset);Refresh();}
        private void RefreshFieldPortal()
        {
            if(fieldDanger==null)return;
            int danger=FieldExpedition.Danger,seed=FieldExpedition.Seed;
            lowerDanger.interactable=danger>1;raiseDanger.interactable=danger<6;
            mapCaption.text=GameText.Get("Карта");mapCaption.color=scoutCaption.color=FieldControls.Theme.popupTitleColor;
            fieldDanger.text=GameText.Get("Опасность")+" "+danger;
            resourcesCaption.text=GameText.Get("Источники ресурсов на карте");
            if(danger!=displayedDanger || seed!=displayedSeed)
            {
                displayedDanger=danger;displayedSeed=seed;
                var tiles=FieldExpedition.Settings.Generate(seed,danger);
                var byPrefab=tiles.Where(t=>t.Prefab!=null && !FieldExpedition.Workshops.Contains(t.Site)).GroupBy(t=>t.Prefab).ToArray();
                foreach(var row in fieldRows)
                {
                    int count=row.type.Id=="Cart"?tiles.Count(t=>t.Site==FieldSite.Carts):
                        byPrefab.Where(g=>Reconnaissance.Produces(g.Key,row.type)).Sum(g=>g.Count());
                    row.count.text=count.ToString();
                }
            }
            int level=Reconnaissance.Level;
            scoutCaption.text=GameText.Get("Пост разведки");
            scoutLevel.text=level==0?GameText.Get("Не построено"):GameText.Get("Уровень")+" "+level+" / 3";
            scoutMessage.text=GameText.Get("Метки указывают на ближайшие гексы с выбранной находкой.")+" ×"+Mathf.Max(level,1);
            SetPrice(improveScout,level==0?"Построить":"Улучшить",Reconnaissance.NextCost,Reconnaissance.CanBuildOrUpgrade);
            improveScout.gameObject.SetActive(Reconnaissance.NextCost!=null);
            var price=FieldExpedition.Settings.buildingSurveyPrice;
            SetPrice(findBuildings,"Поиск зданий",Reconnaissance.SurveyBuildings?null:price,level>0 && !Reconnaissance.SurveyBuildings && BuildingUpgradeService.CanPurchaseDistrictCost(price));
            findBuildings.gameObject.SetActive(!Reconnaissance.SurveyBuildings);
            chooseTarget.interactable = level > 0;
            string target = confirmedBuilding != FieldSite.Empty ? FieldExpedition.Name(confirmedBuilding) : confirmedResource?.DisplayName;
            chooseTarget.GetComponentInChildren<TMP_Text>().text = string.IsNullOrEmpty(target)
                ? GameText.Get("Выбрать цель разведки") : GameText.Get("Цель разведки") + " · " + target;
            var actions = new[] { improveScout, findBuildings, chooseTarget, contracts };
            int actionRow = 0;
            foreach (var action in actions.Where(action => action.gameObject.activeSelf))
                ((RectTransform)action.transform).anchoredPosition = new Vector2(0, 32 - actionRow++ * 78);
            contracts.GetComponentInChildren<TMP_Text>().text=GameText.Get("Задания на вылазку");contracts.interactable=level>0;
        }
        private static void SetPrice(Button button,string caption,BuildingUpgradeCatalog.Level cost,bool enabled)
        {
            var label=button.transform.GetChild(0).GetComponent<TMP_Text>();
            label.text=GameText.Get(caption);
            label.rectTransform.anchoredPosition=new Vector2(cost==null?0:-75,0);
            label.rectTransform.sizeDelta=new Vector2(cost==null?420:260,58);
            void ShowAmount(int index,ResourceType resource,int count,float x)
            {
                var slot=(RectTransform)button.transform.Find("Price "+index);
                slot.gameObject.SetActive(resource!=null && count>0);
                if(!slot.gameObject.activeSelf)return;
                slot.anchoredPosition=new Vector2(x,0);
                ResourceIconSizing.Apply(slot.Find("Icon").GetComponent<Image>(),resource.resourceIcon);
                slot.Find("Amount").GetComponent<TMP_Text>().text=count.ToString();
            }
            ShowAmount(0,cost?.resourceA,cost?.costA??0,cost?.costB>0?49:129);
            ShowAmount(1,cost?.resourceB,cost?.costB??0,136);
            button.interactable=enabled;
        }
    }
}
