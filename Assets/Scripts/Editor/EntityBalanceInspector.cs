#if UNITY_EDITOR
using GameFoundation.Base;
using GameFoundation.Combat;
using UnityEditor;
using UnityEngine;

internal static class InlineBalanceInspector
{
    internal static void Draw(UnityEngine.Object asset, ref Editor editor)
    {
        if (asset == null) return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(asset.name, EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Общие настройки. Изменения сохраняются в этом ассете и действуют для всех его пользователей.", MessageType.Info);
        Editor.CreateCachedEditor(asset, null, ref editor);
        EditorGUI.indentLevel++;
        editor.OnInspectorGUI();
        EditorGUI.indentLevel--;
    }
}

[CustomEditor(typeof(EntityBalanceSettings)), CanEditMultipleObjects]
public sealed class EntityBalanceSettingsInspector : Editor
{
    private Editor[] inline = System.Array.Empty<Editor>();
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("Настройки этой сущности – на данном префабе. Рецепты и цены в игре читаются отсюда. ID сущности и рецепта сохраняйте неизменными.", MessageType.Info);
        var settingsObject = (EntityBalanceSettings)target;
        void Field(string name) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
        Field("entityId");Field("building");
        if (settingsObject.recipes.Count > 0 || settingsObject.entityId is "blacksmith" or "craft_smithy" or "craft_leather_shop" or "craft_charcoal_pit") Field("recipes");
        if (settingsObject.improvements.Count > 0 || settingsObject.entityId == "laboratory") Field("improvements");
        if (settingsObject.recruits.Count > 0) Field("recruits");
        if (settingsObject.trainingPrices.Count > 0) Field("trainingPrices");
        if (settingsObject.entityId == "magic_library") { Field("ring");Field("crystalUpgrades"); }
        if (settingsObject.entityId == "housing") Field("daily");
        if (settingsObject.entityId == "refugees") Field("arrivals");
        if (settingsObject.entityId == "reconnaissance") Field("contracts");
        if (settingsObject.entityId == "barracks") Field("progression");
        if (settingsObject.entityId == "portal") { Field("hitEffects");Field("spawn"); }
        if (settingsObject.sharedSettings.Length > 0) Field("sharedSettings");
        serializedObject.ApplyModifiedProperties();
        if (targets.Length != 1) return;
        var settings = ((EntityBalanceSettings)target).sharedSettings;
        if (inline.Length != settings.Length) { Dispose(); inline = new Editor[settings.Length]; }
        for (int i = 0; i < settings.Length; i++) InlineBalanceInspector.Draw(settings[i], ref inline[i]);
    }
    private void Dispose() { foreach (var editor in inline) if (editor != null) DestroyImmediate(editor); }
    private void OnDisable() => Dispose();
}

[CustomEditor(typeof(EntityBalanceRoot))]
public sealed class EntityBalanceRootInspector : Editor
{
    private int selection;
    private Editor selectedEditor;
    public override void OnInspectorGUI()
    {
        var entities = ((EntityBalanceRoot)target).GetComponentsInChildren<EntityBalanceSettings>(true);
        if (entities.Length == 0) { EditorGUILayout.HelpBox("Нет настроек сущностей на этом префабе.", MessageType.Warning);return; }
        var labels = System.Array.ConvertAll(entities, e => string.IsNullOrEmpty(e.building?.displayName) ? e.name : e.building.displayName);
        selection = EditorGUILayout.Popup("Выбрать здание", Mathf.Clamp(selection,0,entities.Length-1), labels);
        Editor.CreateCachedEditor(entities[selection], null, ref selectedEditor);
        selectedEditor.OnInspectorGUI();
    }
    private void OnDisable() { if (selectedEditor != null) DestroyImmediate(selectedEditor); }
}

[CustomEditor(typeof(BlacksmithProductionView))]
public sealed class BlacksmithProductionBalanceInspector : Editor
{
    private Editor balance;
    private bool links;
    public override void OnInspectorGUI()
    {
        var root=((BlacksmithProductionView)target).GetComponent<EntityBalanceRoot>();
        if(root!=null){Editor.CreateCachedEditor(root,null,ref balance);balance.OnInspectorGUI();}
        links=EditorGUILayout.Foldout(links,"Служебные ссылки интерфейса",true);
        if(links||root==null)DrawDefaultInspector();
    }
    private void OnDisable(){if(balance!=null)DestroyImmediate(balance);}
}

[CustomEditor(typeof(GameFoundation.Quests.QuestDialogueDefinition))]
public sealed class QuestDialogueBalanceInspector : Editor
{
    private Editor quest;
    public override void OnInspectorGUI(){DrawDefaultInspector();InlineBalanceInspector.Draw(((GameFoundation.Quests.QuestDialogueDefinition)target).quest,ref quest);}
    private void OnDisable(){if(quest!=null)DestroyImmediate(quest);}
}

[CustomEditor(typeof(Combatant)), CanEditMultipleObjects]
public sealed class CombatantBalanceInspector : Editor
{
    private Editor weapon;
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (targets.Length == 1) InlineBalanceInspector.Draw(((Combatant)target).weapon, ref weapon);
    }
    private void OnDisable() { if (weapon != null) DestroyImmediate(weapon); }
}
#endif
