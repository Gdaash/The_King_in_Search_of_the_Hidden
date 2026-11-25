#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Quests;
using UnityEditor;
using UnityEngine;

public static class QuestAuthoringService
{
    public const string DialogueHost = "Assets/Prefabs/UI/Dialogue/Quest Dialogue.prefab";
    public static QuestDialogueDefinition[] Dialogues() => AssetDatabase.FindAssets("t:Prefab", new[] {"Assets/Prefabs/Quests"})
        .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
        .Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<QuestDialogueDefinition>(true)).ToArray();
    public static QuestDefinition Create(string path, QuestDefinition source = null)
    {
        var quest = source == null ? ScriptableObject.CreateInstance<QuestDefinition>() : UnityEngine.Object.Instantiate(source);
        quest.id = Guid.NewGuid().ToString("N");
        quest.title = source == null ? "Новое задание" : source.title + " (копия)";
        if (source == null) { quest.inProgressStatus = "Выполни задачу"; quest.requirements.Add(new QuestDefinition.Requirement()); }
        AssetDatabase.CreateAsset(quest, AssetDatabase.GenerateUniqueAssetPath(path));
        Undo.RegisterCreatedObjectUndo(quest, "Создать задание"); QuestAuthoringConditions.Invalidate(); return quest;
    }
    public static QuestDialogueDefinition CreateDialogue(QuestDefinition quest, string path)
    {
        var go = new GameObject(quest.name + " Dialogue");
        try
        {
            var dialogue = go.AddComponent<QuestDialogueDefinition>();
            dialogue.id = Guid.NewGuid().ToString("N"); dialogue.quest = quest;
            dialogue.lines = new[] {"Есть для тебя одно дело. Слушай внимательно!"};
            dialogue.portrait = Dialogues().FirstOrDefault(d => d.speakerName == dialogue.speakerName)?.portrait;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, AssetDatabase.GenerateUniqueAssetPath(path));
            return prefab.GetComponent<QuestDialogueDefinition>();
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
    public static bool Registered(QuestDefinition quest, QuestDialogueDefinition dialogue)
    {
        var catalog = Resources.Load<QuestCatalog>("Quests/Quest Catalog");
        var host = AssetDatabase.LoadAssetAtPath<GameObject>(DialogueHost)?.GetComponent<QuestDialogueView>();
        if (catalog == null || host == null || dialogue == null || !(catalog.quests?.Contains(quest) ?? false)) return false;
        var list = new SerializedObject(host).FindProperty("conversations");
        return Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == dialogue);
    }
    public static void Register(QuestDefinition quest, QuestDialogueDefinition dialogue, QuestCatalog catalog = null, GameObject hostAsset = null)
    {
        if (quest == null || dialogue == null || dialogue.quest != quest) throw new ArgumentException("Диалог должен выдавать выбранное задание");
        catalog = catalog != null ? catalog : Resources.Load<QuestCatalog>("Quests/Quest Catalog");
        hostAsset = hostAsset != null ? hostAsset : AssetDatabase.LoadAssetAtPath<GameObject>(DialogueHost);
        var host = hostAsset?.GetComponent<QuestDialogueView>();
        if (catalog == null || host == null) throw new InvalidOperationException("Не найден каталог или основной префаб диалогов");
        Undo.RecordObject(catalog, "Включить задание в игру");
        catalog.quests = (catalog.quests ?? Array.Empty<QuestDefinition>()).Append(quest).Distinct().ToArray(); EditorUtility.SetDirty(catalog);
        var serialized = new SerializedObject(host); var list = serialized.FindProperty("conversations");
        if (!Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == dialogue))
        { int index = list.arraySize++; list.GetArrayElementAtIndex(index).objectReferenceValue = dialogue; serialized.ApplyModifiedProperties(); }
        PrefabUtility.SavePrefabAsset(hostAsset); AssetDatabase.SaveAssetIfDirty(catalog);
    }
    public static List<string> Validate(QuestDefinition quest, QuestDialogueDefinition dialogue = null)
    {
        var issues = new List<string>();
        if (quest == null) { issues.Add("Не выбрано задание."); return issues; }
        if (string.IsNullOrWhiteSpace(quest.id)) issues.Add("Нет постоянного ID задания.");
        if (QuestAuthoringConditions.Quests().Any(q => q != quest && q.id == quest.id)) issues.Add("ID задания повторяется в другом ассете.");
        if (string.IsNullOrWhiteSpace(quest.title)) issues.Add("Не заполнен заголовок.");
        if (quest.requirements.Count == 0) issues.Add("Нет ни одной цели.");
        foreach (var goal in quest.requirements)
        {
            if (goal == null) { issues.Add("Пустая цель."); continue; }
            if (goal.amount < 1) issues.Add("Количество цели должно быть больше нуля.");
            int modes = (!string.IsNullOrEmpty(goal.milestoneKey) ? 1 : 0) + (!string.IsNullOrEmpty(goal.buildingId) ? 1 : 0) +
                (goal.enhancedWeapon != GameFoundation.MetaProgression.PortalTowerBalance.Weapon.None ? 1 : 0);
            if (modes > 1) issues.Add("У цели одновременно заполнено несколько типов условий. Выберите тип заново.");
            if (modes == 0 && goal.resource == null) issues.Add("Не выбран ресурс цели.");
            if (!string.IsNullOrEmpty(goal.buildingId) && !QuestAuthoringConditions.BuildingIds().Contains(goal.buildingId)) issues.Add("Неизвестное здание: " + goal.buildingId);
            if (!string.IsNullOrEmpty(goal.buildingId) && goal.amount != 1) issues.Add("Постройка конкретного здания имеет порог 1.");
            if (quest.consumeRequirementsOnClaim && modes != 0) issues.Add("Сдача ресурсов несовместима с целью по счётчику, зданию или оружию.");
        }
        foreach (var reward in quest.resourceRewards)
            if (reward == null || reward.resource == null || reward.amount < 1) issues.Add("Награда содержит пустой ресурс или неверное количество.");
        if (quest.unlockRewards.Any(u => u == null)) issues.Add("Пустая ссылка на открываемый контент.");
        if (dialogue != null)
        {
            if (dialogue.quest != quest) issues.Add("Этот диалог выдаёт другое задание.");
            if (string.IsNullOrWhiteSpace(dialogue.id)) issues.Add("Не заполнен ID диалога.");
            if (Dialogues().Any(other => other != dialogue && other.id == dialogue.id)) issues.Add("ID диалога повторяется в другом префабе.");
            if (dialogue.lines == null || dialogue.lines.Length == 0 || dialogue.lines.Any(string.IsNullOrWhiteSpace)) issues.Add("В диалоге есть пустая реплика.");
            if (dialogue.prerequisite == quest) issues.Add("Квест не может зависеть от самого себя.");
            var seen = new HashSet<QuestDefinition> {quest}; var prerequisite = dialogue.prerequisite;
            while (prerequisite != null)
            {
                if (!seen.Add(prerequisite)) { issues.Add("Обнаружен цикл зависимостей заданий."); break; }
                prerequisite = Dialogues().FirstOrDefault(d => d.quest == prerequisite)?.prerequisite;
            }
        }
        return issues.Distinct().ToList();
    }
}
#endif
