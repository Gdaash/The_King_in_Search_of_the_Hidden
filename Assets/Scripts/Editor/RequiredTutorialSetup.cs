#if UNITY_EDITOR
using System;
using System.Linq;
using GameFoundation.Quests;
using UnityEditor;
using UnityEngine;

public static class RequiredTutorialSetup
{
    [Serializable] private sealed class TextEntry { public string id; public string[] texts; }
    [Serializable] private sealed class TextCatalog { public string[] languages; public TextEntry[] entries; }
    public static void Install()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode");
        QuestDefinition Quest(string name) => AssetDatabase.LoadAssetAtPath<QuestDefinition>("Assets/Resources/Quests/"+name+".asset");
        var hire=Quest("Recruit Two Archers");
        hire.description="Найми двух копейщиков, отправься с ними в Лес, переведи луч в военный режим и вернись после боя.";
        hire.inProgressStatus=hire.description;
        hire.requirements[0].milestoneKey="foundation.tutorial.required.hired";
        hire.requirements[0].amount=2;
        if (!hire.requirements.Any(r=>r.milestoneKey=="foundation.tutorial.required.military_returned"))
            hire.requirements.Add(new QuestDefinition.Requirement {amount=1,milestoneKey="foundation.tutorial.required.military_returned",buildingIcon=hire.requirements[0].resource.resourceIcon,purpose="Вернись из боя с отрядом"});
        EditorUtility.SetDirty(hire);
        var ring=Quest("First Weapon Enhancement");
        ring.opportunisticTutorial=false;
        ring.requirements[0].milestoneKey="foundation.tutorial.required.ring_complete";
        ring.inProgressStatus="Создай кольцо, поверни его, улучши сектор и назначь оружие.";
        EditorUtility.SetDirty(ring);
        var craft=Quest("Build Blacksmith");
        craft.description="Построй ремесленный квартал и изготовь первое копьё. Работники и ожидание смены дня больше не нужны.";
        craft.inProgressStatus=craft.description;
        if (!craft.requirements.Any(r=>r.milestoneKey=="foundation.tutorial.required.crafted"))
            craft.requirements.Add(new QuestDefinition.Requirement {amount=1,milestoneKey="foundation.tutorial.required.crafted",resource=AssetDatabase.LoadAssetAtPath<ResourceType>("Assets/Resources/ResourceTypes/Spear.asset"),purpose="Изготовь предмет в мастерской"});
        EditorUtility.SetDirty(craft);
        var path="Assets/Prefabs/Quests/First Weapon Enhancement.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try {var d=root.GetComponent<QuestDialogueDefinition>();d.prerequisite=hire;d.minimumReturnedExpeditions=0;PrefabUtility.SaveAsPrefabAsset(root,path);}
        finally {PrefabUtility.UnloadPrefabContents(root);}
        var table=AssetDatabase.LoadAssetAtPath<GameFoundation.Localization.LocalizationTable>("Assets/Resources/Localization/Base Localization.asset");
        var texts=JsonUtility.FromJson<TextCatalog>(System.IO.File.ReadAllText("Assets/Resources/UI/RequiredTutorialTexts.json"));
        foreach(var item in texts.entries) { var entry=table.entries.Find(e=>e.key=="tutorial.required."+item.id); if(entry==null){entry=new GameFoundation.Localization.LocalizationTable.Entry{key="tutorial.required."+item.id};table.entries.Add(entry);}
            entry.values.Clear(); foreach(var lang in table.languages){int i=Array.IndexOf(texts.languages,lang);entry.values.Add(item.texts[Mathf.Max(0,i)]);} }
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }
}
#endif
