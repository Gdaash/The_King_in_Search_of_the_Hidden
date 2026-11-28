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
        var table=AssetDatabase.LoadAssetAtPath<GameFoundation.Localization.LocalizationTable>("Assets/Resources/Localization/Base Localization.asset");
        var texts=JsonUtility.FromJson<TextCatalog>(System.IO.File.ReadAllText("Assets/Resources/UI/RequiredTutorialTexts.json"));
        foreach(var item in texts.entries) { var entry=table.entries.Find(e=>e.key=="tutorial.required."+item.id); if(entry==null){entry=new GameFoundation.Localization.LocalizationTable.Entry{key="tutorial.required."+item.id};table.entries.Add(entry);}
            entry.values.Clear(); foreach(var lang in table.languages){int i=Array.IndexOf(texts.languages,lang);entry.values.Add(item.texts[Mathf.Max(0,i)]);} }
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }
}
#endif
