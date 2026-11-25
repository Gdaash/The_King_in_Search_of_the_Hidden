#if UNITY_EDITOR
using System.Linq;
using GameFoundation.Quests;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(QuestDefinition.Requirement))]
public sealed class QuestRequirementDrawer : PropertyDrawer
{
    private const float Row = 22;
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => 7 * Row + 10;
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var r = new Rect(position.x + 8, position.y + 3, position.width - 16, Row - 2);
        var options = QuestAuthoringConditions.All.ToList();
        string key = property.FindPropertyRelative("milestoneKey").stringValue;
        var kind = !string.IsNullOrEmpty(key) ? QuestAuthoringConditions.Kind.Counter
            : property.FindPropertyRelative("enhancedWeapon").intValue != 0 ? QuestAuthoringConditions.Kind.Weapon
            : !string.IsNullOrEmpty(property.FindPropertyRelative("buildingId").stringValue) ? QuestAuthoringConditions.Kind.Building : QuestAuthoringConditions.Kind.Resource;
        int index = options.FindIndex(o => o.Type == kind && (kind != QuestAuthoringConditions.Kind.Counter || o.Key == key));
        if (index < 0) { options.Add(new QuestAuthoringConditions.Option("Пользовательский счётчик/" + key, kind, key)); index = options.Count - 1; }
        EditorGUI.BeginChangeCheck();
        int chosen = EditorGUI.Popup(r, "Условие", index, options.Select(o => o.Title).ToArray()); r.y += Row;
        if (EditorGUI.EndChangeCheck()) { QuestAuthoringConditions.Apply(property, options[chosen]); kind = options[chosen].Type; }
        void Field(string name, string title) { EditorGUI.PropertyField(r, property.FindPropertyRelative(name), new GUIContent(title)); r.y += Row; }
        if (kind == QuestAuthoringConditions.Kind.Resource) Field("resource", "Ресурс");
        else if (kind == QuestAuthoringConditions.Kind.Weapon) Field("enhancedWeapon", "Оружие башни");
        else if (kind == QuestAuthoringConditions.Kind.Counter) Field("milestoneKey", "Ключ счётчика");
        else
        {
            var id = property.FindPropertyRelative("buildingId");
            var ids = QuestAuthoringConditions.BuildingIds().ToList(); if (!ids.Contains(id.stringValue)) ids.Add(id.stringValue);
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUI.Popup(r, "Здание", Mathf.Max(0, ids.IndexOf(id.stringValue)), ids.Select(QuestAuthoringConditions.BuildingTitle).ToArray());
            if (EditorGUI.EndChangeCheck()) id.stringValue = ids[selected];
            r.y += Row;
        }
        Field("amount", "Нужное количество"); Field("purpose", "Подпись цели");
        if (kind == QuestAuthoringConditions.Kind.Resource)
        {
            var propertyValue = property.FindPropertyRelative("fulfilledByBuilding");
            var ids = QuestAuthoringConditions.BuildingIds().Prepend("").ToList(); if (!ids.Contains(propertyValue.stringValue)) ids.Add(propertyValue.stringValue);
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUI.Popup(r, "Засчитать после постройки", Mathf.Max(0, ids.IndexOf(propertyValue.stringValue)), ids.Select(id => id == "" ? "Не засчитывать автоматически" : QuestAuthoringConditions.BuildingTitle(id)).ToArray());
            if (EditorGUI.EndChangeCheck()) propertyValue.stringValue = ids[selected]; r.y += Row;
        }
        else { EditorGUI.LabelField(r, "Все цели задания выполняются совместно.", EditorStyles.miniLabel); r.y += Row; }
        Field("buildingIcon", "Иконка цели (необязательно)");
        EditorGUI.LabelField(r, new GUIContent(options[chosen].Description), EditorStyles.miniLabel);
        EditorGUI.EndProperty();
    }
}
#endif
