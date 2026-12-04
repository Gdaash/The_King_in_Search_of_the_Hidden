#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using GameFoundation.Combat;
using GameFoundation.MetaProgression;
[CustomEditor(typeof(CombatWeapon))]
public sealed class CombatWeaponEditor : Editor
{
    private bool freezesHex;
    private void OnEnable()
    {
        var config = Resources.Load<PortalTowerBalance>("World/PortalTowerBalance");
        freezesHex = config?.FindWeapon(PortalTowerBalance.Weapon.FrostSeal)?.combat == target;
    }

    public override void OnInspectorGUI()
    {
        var w = (CombatWeapon)target;
        if (freezesHex)
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script", "radius");
            serializedObject.ApplyModifiedProperties();
        }
        else DrawDefaultInspector();
        EditorGUILayout.HelpBox($"Базовый DPS по одной цели: {w.SingleTargetDps:0.##}. Для области – при попадании в цель каждого тика/кольца. Броня одинаково вычитается из любого попадания. Эффект физического попадания задаётся на оружии.",MessageType.Info);
    }
}
#endif
