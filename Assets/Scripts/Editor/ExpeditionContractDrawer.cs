#if UNITY_EDITOR
using System;
using System.Linq;
using GameFoundation.Base;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(EntityBalanceSettings.ContractTemplate))]
public sealed class ExpeditionContractDrawer : PropertyDrawer
{
    private static readonly string[] Kinds = {"hex", "safe", "kill", "wave", "army", "dust", "deliver", "scout", "cart"};
    private static readonly string[] Titles = {"Открыть гексы", "Открыть гексы без потерь людей", "Убить врагов", "Завершить волну при нужной тревоге", "Завершить волну без оружия башни", "Распылить кристаллы", "Доставить ресурс", "Добыть с отмеченного разведкой гекса", "Вернуть телеги"};
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => 7 * 23 + 8;
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        bool wide = EditorGUIUtility.wideMode;
        EditorGUIUtility.wideMode = true;
        try { Draw(position, property, label); }
        finally { EditorGUIUtility.wideMode = wide; }
    }
    private void Draw(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var r = new Rect(position.x + 8, position.y + 3, position.width - 16, 21);
        var kind = property.FindPropertyRelative("kind");
        int index = Array.IndexOf(Kinds, kind.stringValue);
        var kinds = Kinds.ToList(); var titles = Titles.ToList();
        if (index < 0) { kinds.Add(kind.stringValue); titles.Add("Неизвестное условие: " + kind.stringValue); index = kinds.Count - 1; }
        EditorGUI.BeginChangeCheck(); int next = EditorGUI.Popup(r, "Условие", index, titles.ToArray());
        if (EditorGUI.EndChangeCheck()) kind.stringValue = kinds[next]; r.y += 23;
        void Field(string name, string title) { EditorGUI.PropertyField(r, property.FindPropertyRelative(name), new GUIContent(title)); r.y += 23; }
        Field("resource", kind.stringValue == "kill" ? "ID врага" : "ID ресурса");
        Field("location", "ID локации (пусто – любая)"); Field("targets", "Количество: лёгк./сред./слож."); Field("points", "Ценность: лёгк./сред./слож.");
        Field("firstDay", "Доступно с дня"); Field("minimumArmy", "Минимум воинов в запасе");
        EditorGUI.EndProperty();
    }
}
#endif
