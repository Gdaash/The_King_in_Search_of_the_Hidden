#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.Quests;
using UnityEditor;
using UnityEngine;

[CreateAssetMenu(menuName = "Those UnderHex/Quest condition names")]
public sealed class QuestConditionCatalog : ScriptableObject
{
    [Serializable] public sealed class Counter
    {
        public string title, key;
        [TextArea] public string description;
    }
    public List<Counter> counters = new();
}

public static class QuestAuthoringConditions
{
    public const string CatalogPath = "Assets/Editor/Quest Conditions.asset";
    public enum Kind { Resource, Building, Weapon, Counter }
    public readonly struct Option
    {
        public readonly string Title, Key, Description;
        public readonly Kind Type;
        public Option(string title, Kind type, string key = "", string description = "")
        { Title = title; Type = type; Key = key; Description = description; }
    }
    private static Option[] cache;
    public static void Invalidate() => cache = null;
    public static QuestDefinition[] Quests() => AssetDatabase.FindAssets("t:QuestDefinition").Select(AssetDatabase.GUIDToAssetPath)
        .Select(AssetDatabase.LoadAssetAtPath<QuestDefinition>).Where(q => q != null).OrderBy(q => q.title).ToArray();
    public static QuestConditionCatalog Catalog => AssetDatabase.LoadAssetAtPath<QuestConditionCatalog>(CatalogPath);
    public static Option[] All
    {
        get
        {
            if (cache != null) return cache;
            var list = new List<Option>
            {
                new("Ресурсы/Иметь ресурс в запасе", Kind.Resource),
                new("Здания/Построить здание", Kind.Building),
                new("Башня/Усилить оружие башни", Kind.Weapon)
            };
            if (Catalog != null) foreach (var counter in Catalog.counters.Where(c => !string.IsNullOrWhiteSpace(c.key)))
                list.Add(new Option(counter.title, Kind.Counter, counter.key, counter.description));
            foreach (var quest in Quests())
            {
                foreach (var goal in quest.requirements.Where(g => g != null && !string.IsNullOrEmpty(g.milestoneKey)))
                    if (!list.Any(o => o.Key == goal.milestoneKey)) list.Add(new Option("Другие счётчики/" + (string.IsNullOrEmpty(goal.purpose) ? goal.milestoneKey : goal.purpose), Kind.Counter, goal.milestoneKey));
                foreach (var stage in new[] {("accepted", "принять"), ("completed", "выполнить"), ("claimed", "получить награду")})
                    list.Add(new Option("Задания/" + quest.title + "/" + stage.Item2, Kind.Counter, "foundation.quest." + quest.id + "." + stage.Item1));
            }
            foreach (var unit in AssetDatabase.FindAssets("t:UnitDescriptionDefinition").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameFoundation.UI.UnitDescriptionDefinition>))
                if (unit != null && unit.isEnemy && unit.unitPrefab != null && unit.unitPrefab.TryGetComponent<GameFoundation.Bestiary.EnemyIdentity>(out var enemy))
                    list.Add(new Option("Враги/Победить: " + unit.fallbackTitle, Kind.Counter, "foundation.arsenal.kills." + enemy.Id, "Всего убито врагов этого вида за кампанию, не только за текущую вылазку."));
            return cache = list.ToArray();
        }
    }
    public static void Apply(SerializedProperty goal, Option option)
    {
        goal.FindPropertyRelative("milestoneKey").stringValue = option.Type == Kind.Counter ? option.Key : "";
        goal.FindPropertyRelative("buildingId").stringValue = option.Type == Kind.Building ? BuildingIds().FirstOrDefault() ?? "housing" : "";
        goal.FindPropertyRelative("enhancedWeapon").intValue = option.Type == Kind.Weapon ? 1 : 0;
        if (option.Type != Kind.Resource) { goal.FindPropertyRelative("resource").objectReferenceValue = null; goal.FindPropertyRelative("fulfilledByBuilding").stringValue = ""; }
    }
    public static string[] BuildingIds() => ProjectReferences.Instance?.balancePrefabs?
        .Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<EntityBalanceSettings>(true)).Select(p => p.entityId).Distinct().OrderBy(s => s).ToArray() ?? Array.Empty<string>();
    public static string BuildingTitle(string id)
    {
        string title = EntityBalance.Find(id)?.building?.displayName;
        if (!string.IsNullOrEmpty(title) && title != id) return title;
        return id switch
        {
            "blacksmith" => "Ремесленный квартал", "housing" => "Жилой квартал", "barracks" => "Казарма", "fort" => "Форт",
            "archery_range" => "Стрельбище", "magic_library" => "Магическая башня", "laboratory" => "Лаборатория",
            "portal" => "Портал", "refugees" => "Приём жителей", "warehouse" => "Склад", "square" => "Площадь", "castle" => "Замок",
            "garrison" => "Гарнизон", "reconnaissance" => "Пост разведки", "craft_smithy" => "Кузница",
            "craft_leather_shop" => "Мастерская кожевника", "craft_charcoal_pit" => "Углежог", "housing_fields" => "Огороды",
            "bakery" => "Пекарня", "coop" or "chicken_coop" => "Курятник", _ => id
        };
    }
    public static void DrawBuilding(SerializedProperty property, string caption, bool allowEmpty = true)
    {
        var values = BuildingIds().ToList();
        if (allowEmpty) values.Insert(0, "");
        if (!values.Contains(property.stringValue)) values.Add(property.stringValue);
        int index = Mathf.Max(0, values.IndexOf(property.stringValue));
        EditorGUI.BeginChangeCheck();
        index = EditorGUILayout.Popup(caption, index, values.Select(v => v == "" ? "Не требуется" : BuildingTitle(v)).ToArray());
        if (EditorGUI.EndChangeCheck()) property.stringValue = values[index];
    }
    public static string Text(QuestDefinition.Requirement goal) => !string.IsNullOrEmpty(goal.milestoneKey)
        ? All.FirstOrDefault(o => o.Key == goal.milestoneKey).Title ?? goal.milestoneKey
        : goal.enhancedWeapon != GameFoundation.MetaProgression.PortalTowerBalance.Weapon.None ? "Усилить оружие: " + goal.enhancedWeapon
        : !string.IsNullOrEmpty(goal.buildingId) ? "Построить: " + BuildingTitle(goal.buildingId)
        : goal.resource != null ? goal.resource.name : "Ресурс не выбран";
}
#endif
