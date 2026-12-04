#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using UnityEditor;
using UnityEngine;

public static class PrefabBalanceSetup
{
    [MenuItem("Tools/Those UnderHex/Balance/Migrate settings to entity prefabs")]
    public static void Install()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before migrating balance");
        var references = AssetDatabase.LoadAssetAtPath<ProjectReferences>("Assets/Resources/Project References.asset");
        bool migrateDetection = references.balancePrefabs == null || references.balancePrefabs.Length == 0;
        var definitions = references.buildingUpgrades.buildings;
        T Clone<T>(T value) where T:class => value == null ? null : JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        var sources = new Dictionary<string,string>
        {
            ["blacksmith"]="Blacksmith",["housing"]="Housing",["barracks"]="Barracks",["fort"]="Fort",["archery_range"]="Archery Range",
            ["magic_library"]="Magic Library",["laboratory"]="Laboratory",["portal"]="Portal",["refugees"]="Refugees",["warehouse"]="Warehouse",["square"]="Square",["castle"]="Castle"
        };
        var owned = new Dictionary<string,string> { ["craft_smithy"]="blacksmith",["craft_leather_shop"]="blacksmith",["craft_charcoal_pit"]="blacksmith",
            ["garrison"]="barracks",["reconnaissance"]="barracks",["housing_fields"]="housing",["bakery"]="housing",["chicken_coop"]="housing" };
        var sceneCosts = new Dictionary<string,BuildingUpgradeCatalog.Level>();
        foreach (var component in UnityEngine.Object.FindObjectsByType<BaseBuildingConstruction>(FindObjectsInactive.Include))
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(component.gameObject).Contains("Backup")) continue;
            var so = new SerializedObject(component);
            sceneCosts[component.BuildingId] = new BuildingUpgradeCatalog.Level { resourceA=(ResourceType)so.FindProperty("wood").objectReferenceValue,
                resourceB=(ResourceType)so.FindProperty("stone").objectReferenceValue,costA=so.FindProperty("woodCost").intValue,costB=so.FindProperty("stoneCost").intValue };
        }
        var training = Resources.Load<RecruitTrainingCatalog>("Base/Recruit Training");
        var oldUpgrades = CombatUpgradeCatalog.All.ToArray();
        var paths = new List<string>();
        ResourceType R(string id) => string.IsNullOrEmpty(id) ? null : references.resources.FirstOrDefault(r=>r!=null&&r.Id==id);
        foreach (var pair in sources)
        {
            string path=pair.Key=="castle"?"Assets/Prefabs/Base/Buttons/Buildings/Castle Button.prefab":"Assets/Prefabs/Base/"+pair.Value+" Popup.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)==null) continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(root.GetComponent<EntityBalanceRoot>()==null)root.AddComponent<EntityBalanceRoot>();
                var holder=root.transform.Find("Balance settings");
                if(holder==null){var go=new GameObject("Balance settings");go.transform.SetParent(root.transform,false);holder=go.transform;}
                EntityBalanceSettings Add(string id)
                {
                    var existing=holder.GetComponentsInChildren<EntityBalanceSettings>(true).FirstOrDefault(p=>p.entityId==id);
                    if(existing!=null)
                    {
                        if(existing.building==null||string.IsNullOrEmpty(existing.building.id))existing.building=new BuildingUpgradeCatalog.Building{id=id,displayName=id,constructionCapacity=0};
                        if(references.prefabBalanceVersion==0&&sceneCosts.TryGetValue(id,out var authoredCost))existing.building.constructionCost=Clone(authoredCost);
                        return existing;
                    }
                    var go=new GameObject(definitions.FirstOrDefault(b=>b.id==id)?.displayName??id);go.transform.SetParent(holder,false);
                    var p=go.AddComponent<EntityBalanceSettings>();p.entityId=id;
                    p.building=Clone(definitions.FirstOrDefault(b=>b.id==id))??new BuildingUpgradeCatalog.Building{id=id,displayName=id,constructionCapacity=0};
                    if(p.building!=null&&sceneCosts.TryGetValue(id,out var cost))p.building.constructionCost=Clone(cost);
                    return p;
                }
                var main=Add(pair.Key);
                foreach(var id in owned.Where(x=>x.Value==pair.Key).Select(x=>x.Key))Add(id);
                // Include all authored annexes even when their historical ID differs.
                if(pair.Key=="housing")foreach(var b in definitions.Where(b=>b.id.StartsWith("housing_")||b.id=="coop"||b.id=="chicken_coop"))Add(b.id);
                void Recipe(string owner,string input,int cost,string output,int quantity=1,string secondary=null,int fuel=0,bool chance=false)
                {
                    var p=Add(owner);if(p.recipes.Any(r=>r.id==output))return;
                    p.recipes.Add(new EntityBalanceSettings.Recipe{id=output,input=R(input),inputAmount=cost,output=R(output),outputAmount=quantity,
                        secondaryInput=R(secondary),secondaryAmount=fuel,rollSuccess=chance,baseSuccessPercent=chance?30:100,successUpgrade=chance?EquipmentKind.LeatherProduction:EquipmentKind.None});
                }
                void Improve(string owner,EquipmentKind kind,string resource)
                {
                    var p=Add(owner);if(p.improvements.Any(x=>x.equipment==kind))return;
                    int max=kind is EquipmentKind.Cart or EquipmentKind.LeatherProduction?5:10;
                    int Price(int n)=>kind switch{EquipmentKind.LeatherProduction=>1+n,EquipmentKind.Sword or EquipmentKind.Spear or EquipmentKind.Crossbow or EquipmentKind.Sling=>5+3*n,
                        EquipmentKind.LeatherArmor or EquipmentKind.IronArmor=>2+n,EquipmentKind.Bow=>10+5*n,EquipmentKind.Cart=>n==0?5:10+10*n,_=>0};
                    p.improvements.Add(new EntityBalanceSettings.Improvement{equipment=kind,resource=R(resource),percentPerLevel=kind==EquipmentKind.LeatherArmor?5:10,prices=Enumerable.Range(0,max).Select(Price).ToArray()});
                }
                if(pair.Key=="blacksmith")
                {
                    Recipe("blacksmith","Wood",1,"Board",2);
                    Recipe("blacksmith","Wood",6,"Cart");Recipe("blacksmith","Wood",1,"Spear");Recipe("blacksmith","Wood",1,"Bow",1,"SilkWeb",3);
                    Recipe("craft_smithy","IronIngot",1,"Sword");Recipe("craft_smithy","IronOre",1,"IronIngot",1,"Coal",1);
                    Recipe("craft_smithy","IronIngot",2,"IronArmor");Recipe("craft_smithy","IronIngot",1,"Crossbow",1,"SilkWeb",6);
                    Recipe("craft_leather_shop","Hide",1,"Leather",2,chance:true);Recipe("craft_leather_shop","Leather",1,"LeatherArmor");Recipe("craft_leather_shop","Leather",1,"Sling");
                    Recipe("craft_charcoal_pit","Wood",1,"Coal");
                    Improve("craft_leather_shop",EquipmentKind.LeatherProduction,"SilkWeb");
                }
                if(pair.Key=="laboratory")
                {
                    Improve("laboratory",EquipmentKind.Spear,"Wood");Improve("laboratory",EquipmentKind.Sling,"Leather");
                    Improve("laboratory",EquipmentKind.Bow,"Wood");Improve("laboratory",EquipmentKind.Sword,"IronIngot");
                    Improve("laboratory",EquipmentKind.Crossbow,"IronIngot");Improve("laboratory",EquipmentKind.LeatherArmor,"Leather");
                    Improve("laboratory",EquipmentKind.IronArmor,"IronIngot");Improve("laboratory",EquipmentKind.Cart,"Wood");
                }
                if(pair.Key=="housing")main.daily??=new EntityBalanceSettings.DailyProduction();
                if(pair.Key=="refugees")main.arrivals??=new EntityBalanceSettings.ArrivalSettings();
                if(pair.Key=="barracks")
                {
                    main.progression??=new EntityBalanceSettings.MilitaryProgression();
                    var recon=Add("reconnaissance");if(recon.trainingPrices.Count==0)for(int n=0;n<3;n++)recon.trainingPrices.Add(new BuildingUpgradeCatalog.Level{
                        resourceA=R("Wood"),costA=n==0?4:6+4*n,resourceB=R("Stone"),costB=n==0?0:2+3*n});
                    if(references.prefabBalanceVersion<2 && (recon.contracts==null || recon.contracts.templates.Count==0))
                    {
                        recon.contracts=new EntityBalanceSettings.ContractSettings();
                        void Contract(string kind,string resource,string location,Vector3Int targets,Vector3Int points,int day=1,int army=0)=>recon.contracts.templates.Add(new EntityBalanceSettings.ContractTemplate{kind=kind,resource=resource,location=location,targets=targets,points=points,firstDay=day,minimumArmy=army});
                        Contract("hex",null,null,new(12,18,30),new(35,55,100));
                        Contract("safe",null,null,new(12,18,24),new(50,75,105));
                        Contract("kill","Octopus","forest",new(15,25,40),new(35,55,85));
                        Contract("wave",null,null,new(2,3,4),new(40,65,90));
                        Contract("army",null,null,new(2,3,4),new(60,90,130),army:6);
                        Contract("dust",null,null,new(1,2,3),new(35,60,95),day:3);
                        Contract("deliver","Wood","forest",new(10,15,20),new(30,40,55));
                        Contract("deliver","Berry","forest",new(6,10,16),new(30,45,70));
                        Contract("scout","MagicOre","forest",new(1,1,1),new(30,30,30));
                        foreach(var entry in new[]{("Wood",3,""),("Coal",7,""),("IronIngot",16,""),("Cart",30,""),("Spear",20,"barracks")})
                            recon.contracts.bonuses.Add(new EntityBalanceSettings.ContractBonus{resource=R(entry.Item1),value=entry.Item2,requiredBuilding=entry.Item3});
                    }
                }
                if(pair.Key is "barracks" or "archery_range" or "fort")if(main.trainingPrices.Count==0&&training!=null)main.trainingPrices=training.levels.Select(Clone).ToList();
                if(main.recruits.Count==0)
                {
                    void Recruit(string unit,string weapon,string armor=null)=>main.recruits.Add(new EntityBalanceSettings.Recruitment{warrior=R(unit),weapon=R(weapon),armor=R(armor)});
                    if(pair.Key=="barracks"){Recruit("Spearman","Spear");Recruit("Slinger","Sling");}
                    if(pair.Key=="archery_range"){Recruit("Archer","Bow","LeatherArmor");Recruit("Crossbowman","Crossbow","IronArmor");}
                    if(pair.Key=="fort")Recruit("Swordsman","Sword","IronArmor");
                }
                if(pair.Key=="magic_library")
                {
                    main.ring??=new EntityBalanceSettings.RingSettings();
                    if(main.crystalUpgrades.Count==0)foreach(var upgrade in oldUpgrades)main.crystalUpgrades.Add(new EntityBalanceSettings.CrystalUpgrade{
                        bonus=upgrade.bonus,drawback=upgrade.drawback,benefit=upgrade.benefit,penalties=new Vector3(upgrade.Penalty(PortalTowerProgression.UpgradeCrystal.Green),upgrade.Penalty(PortalTowerProgression.UpgradeCrystal.Blue),upgrade.Penalty(PortalTowerProgression.UpgradeCrystal.Purple))});
                    main.sharedSettings=AssetDatabase.FindAssets("t:ScriptableObject",new[]{"Assets/Resources/World"}).Select(AssetDatabase.GUIDToAssetPath)
                        .Where(p=>p.Contains("PortalTower")||p.Contains("Weapon")||p.Contains("PortalArsenal")||p.Contains("Magic Tower Unlocks")).Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>).Where(a=>a!=null).ToArray();
                }
                if(pair.Key=="laboratory")main.sharedSettings=new ScriptableObject[]{AssetDatabase.LoadAssetAtPath<ScientificUpgradeTable>("Assets/Resources/ScientificUpgradeTable.asset")};
                if(pair.Key=="castle")main.sharedSettings=AssetDatabase.FindAssets("t:RoyalDecreeDefinition").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>).Where(a=>a!=null).ToArray();
                if(pair.Key=="portal")
                {
                    main.hitEffects??=new EntityBalanceSettings.HitEffects();main.spawn??=new EntityBalanceSettings.SpawnRules();
                    main.sharedSettings=references.portalLocations.Cast<ScriptableObject>().Concat(new ScriptableObject[]{Resources.Load<HexDifficultyTable>("World/HexDifficultyTable"),Resources.Load<AlarmDifficultyTable>("World/AlarmDifficultyTable")}).Where(a=>a!=null).ToArray();
                }
                if(references.prefabBalanceVersion<2)
                    foreach(var entity in holder.GetComponentsInChildren<EntityBalanceSettings>(true))
                    {
                        // Unity expands a null inline Level into its constructor defaults.
                        // No resource means this slot was never an authored price.
                        var cost=entity.building?.constructionCost;
                        if(cost!=null){if(cost.resourceA==null)cost.costA=0;if(cost.resourceB==null)cost.costB=0;}
                    }
                PrefabUtility.SaveAsPrefabAsset(root,path);paths.Add(path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        // Buildings without a dedicated popup retain their own button prefab as the owner.
        foreach(var definition in definitions.Where(b=>!sources.ContainsKey(b.id)&&!owned.ContainsKey(b.id)&&!b.id.StartsWith("housing_")))
        {
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs/Base/Buttons/Buildings"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(asset.GetComponent<BaseBuildingConstruction>()?.BuildingId!=definition.id)continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try{var p=root.GetComponent<EntityBalanceSettings>();if(p==null){p=root.AddComponent<EntityBalanceSettings>();p.entityId=definition.id;p.building=Clone(definition);if(sceneCosts.TryGetValue(definition.id,out var cost))p.building.constructionCost=Clone(cost);}PrefabUtility.SaveAsPrefabAsset(root,path);paths.Add(path);}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }
        // The old detectionRange field was ignored. Seed it with the formerly effective value.
        foreach(string guid in migrateDetection ? AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Prefabs","Assets/Resources/Units"}) : Array.Empty<string>())
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(asset.GetComponentsInChildren<EnemyAI>(true).Length==0)continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            try{bool changed=false;foreach(var ai in root.GetComponentsInChildren<EnemyAI>(true)){var so=new SerializedObject(ai);var field=so.FindProperty("detectionRange");if(field.floatValue==3)continue;field.floatValue=3;so.ApplyModifiedPropertiesWithoutUndo();changed=true;}if(changed)PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        Undo.RecordObject(references,"Configure prefab balance sources");references.balancePrefabs=paths.Distinct().Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToArray();
        references.prefabBalanceVersion=2;EditorUtility.SetDirty(references);AssetDatabase.SaveAssets();EntityBalance.Reset();
        System.IO.File.WriteAllText("Logs/prefab-balance-20261124/migrated-prefabs.txt",string.Join("\n",paths));
    }
}
#endif
