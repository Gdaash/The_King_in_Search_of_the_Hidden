#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GameFoundation.Base;
using GameFoundation.Combat;
using UnityEditor;
using UnityEngine;

public static class ManualInspectorGallery
{
    [Serializable] public sealed class Entry
    {
        public string title, category, path, component;
        public List<string> images = new();
        [NonSerialized] public UnityEngine.Object target;
        [NonSerialized] public string[] expand;
    }
    [Serializable] public sealed class Manifest { public List<Entry> entries = new(); }
    public static bool Running { get; private set; }
    public static async void Export()
    {
        if (Running) return;
        Running = true;
        var manifest = new Manifest();
        var seen = new HashSet<string>();
        void Add(UnityEngine.Object target, string title, string category, params string[] expand)
        {
            if (target == null) return;
            string key = GlobalObjectId.GetGlobalObjectIdSlow(target) + "|" + title;
            if (!seen.Add(key)) return;
            manifest.entries.Add(new Entry {target=target,title=title,category=category,path=AssetDatabase.GetAssetPath(target),component=target.GetType().Name,expand=expand});
        }
        foreach (var prefab in ProjectReferences.Instance.balancePrefabs.Where(p=>p!=null))
        foreach (var entity in prefab.GetComponentsInChildren<EntityBalanceSettings>(true))
        {
            string title = QuestAuthoringConditions.BuildingTitle(entity.entityId);
            var expanded = new List<string> {"building", "building.constructionCost"};
            if (entity.entityId == "housing") expanded.Add("daily");
            if (entity.entityId == "barracks") {expanded.Add("progression");expanded.Add("recruits");expanded.Add("recruits.Array.data[0]");}
            if (entity.entityId == "portal") {expanded.Add("spawn");expanded.Add("hitEffects");}
            if (entity.entityId == "refugees") expanded.Add("arrivals");
            Add(entity, title + " – постройка и основные настройки", "Здания базы", expanded.ToArray());
            for (int i=0;i<entity.recipes.Count;i++)
                Add(entity,title+" – рецепт "+entity.recipes[i].id,"Производство", "recipes", "recipes.Array.data["+i+"]");
            if (entity.improvements.Count>0) Add(entity,title+" – улучшения снаряжения и производства","Производство","improvements","improvements.Array.data[0]","improvements.Array.data[0].prices");
            if (entity.trainingPrices.Count>0) Add(entity,title+" – цены найма и разведки","Войска и разведка","trainingPrices","trainingPrices.Array.data[0]","recruits","recruits.Array.data[0]");
            if (entity.entityId=="magic_library")
            {
                Add(entity,"Кольцо – цены, качество и сила ячеек","Магическая башня","ring");
                Add(entity,"Кристаллы – боевые усиления и штрафы","Магическая башня","crystalUpgrades","crystalUpgrades.Array.data[0]");
            }
            if(entity.entityId=="reconnaissance")Add(entity,"Разведка – цели вылазок и ценность наград","Войска и разведка","contracts","contracts.templates","contracts.bonuses");
            foreach(var asset in entity.sharedSettings.Where(a=>a!=null))
                if(!manifest.entries.Any(e=>e.target==asset))Add(asset,asset.name,"Общие таблицы","levels","levels.Array.data[0]","weapons","weapons.Array.data[0]","entries","entries.Array.data[0]","resources","resources.Array.data[0]");
        }
        foreach(var unit in AssetDatabase.FindAssets("t:UnitDescriptionDefinition").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameFoundation.UI.UnitDescriptionDefinition>))
        {
            if(unit==null||unit.unitPrefab==null||unit.resource?.Id=="Engineer"||AssetDatabase.GetAssetPath(unit.unitPrefab).Contains("Archive"))continue;
            var combat=unit.unitPrefab.GetComponent<Combatant>();
            string title=string.IsNullOrEmpty(unit.fallbackTitle)?unit.name:unit.fallbackTitle;
            string category=unit.isEnemy?"Враги":"Жители и воины";
            Add(combat,title+" – базовые характеристики и оружие",category);
            foreach(var ai in unit.unitPrefab.GetComponents<MonoBehaviour>().Where(c=>c!=null&&(c.GetType().Name.Contains("AI")||c.GetType().Name=="SpearmanTactics")))Add(ai,title+" – "+ai.GetType().Name,category);
        }
        foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs/Buildings"}))
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            foreach(var requester in prefab.GetComponentsInChildren<ResourceRequester>(true))Add(requester,prefab.name+" – требования и добыча ("+requester.name+")","Добыча на карте","requirements","requirements.Array.data[0]","outputResources","outputResources.Array.data[0]");
            foreach(var timer in prefab.GetComponentsInChildren<TimerController>(true))Add(timer,prefab.name+" – время цикла ("+timer.name+")","Добыча на карте");
        }
        var manager=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Managers/GlobalResourceManager.prefab");
        Add(manager?.GetComponent<GlobalResourceManager>(),"Начальные запасы ресурсов","Старт игры","initialValues","initialValues.Array.data[0]");
        foreach(var resource in ProjectReferences.Instance.resources.Where(r=>r!=null))Add(resource,"Ресурс: "+resource.resourceName,"Ресурсы");
        var window=ScriptableObject.CreateInstance<InspectorDocumentationWindow>();window.titleContent=new GUIContent("Inspector – справочник");window.position=new Rect(40,40,1000,900);window.ShowUtility();
        const string folder="Docs/ProjectManual/inspector-gallery";Directory.CreateDirectory(folder);
        try
        {
            for(int i=0;i<manifest.entries.Count;i++)
            {
                var entry=manifest.entries[i];
                window.Inspect(entry.target,entry.title,entry.expand);await Task.Delay(100);
                int pages=Mathf.Clamp(Mathf.CeilToInt(window.ContentHeight/780f),1,5);
                for(int page=0;page<pages;page++)
                {
                    window.ScrollTo(page*780);await Task.Delay(50);
                    string name=$"{i+1:000}-{page+1}.png";EditorWindowCapture.Save(window,folder+"/"+name);entry.images.Add("inspector-gallery/"+name);
                }
                if(i%5==0)File.WriteAllText("Logs/quest-builder-20261124/gallery-progress.txt",$"{i+1}/{manifest.entries.Count}");
            }
            File.WriteAllText(folder+"/catalog.json",JsonUtility.ToJson(manifest,true));
            File.WriteAllText("Logs/quest-builder-20261124/gallery-finished.txt",manifest.entries.Count+" inspector places; "+manifest.entries.Sum(e=>e.images.Count)+" screenshots");
        }
        catch(Exception ex){File.WriteAllText("Logs/quest-builder-20261124/gallery-error.txt",ex.ToString());Debug.LogException(ex);}
        finally{window.Close();Running=false;}
    }
}
#endif
