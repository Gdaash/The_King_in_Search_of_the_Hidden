#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>A live Unity Inspector used to capture readable handbook examples.</summary>
public sealed class InspectorDocumentationWindow : EditorWindow
{
    [SerializeField] private UnityEngine.Object inspected;
    [SerializeField] private string caption;
    [SerializeField] private Vector2 scroll;
    private Editor inspector;
    public float ContentHeight { get; private set; }
    public void Inspect(UnityEngine.Object target, string title, string[] expand = null)
    {
        inspected = target; caption = title; scroll = Vector2.zero;
        if (inspector != null) DestroyImmediate(inspector);
        Editor.CreateCachedEditor(target, null, ref inspector);
        var iterator = inspector.serializedObject.GetIterator();
        while (iterator.Next(true)) if (iterator.hasVisibleChildren) iterator.isExpanded = false;
        if (expand != null) foreach (string path in expand)
        {
            var property = inspector.serializedObject.FindProperty(path);
            if (property != null) property.isExpanded = true;
        }
        Repaint();
    }
    public void ScrollTo(float y) { scroll.y = y; Repaint(); }
    private void OnGUI()
    {
        GUILayout.Space(8); GUILayout.Label(caption ?? "Настройки в Inspector", new GUIStyle(EditorStyles.boldLabel) {fontSize = 17}, GUILayout.Height(26));
        GUILayout.Label(inspected == null ? "" : AssetDatabase.GetAssetPath(inspected), EditorStyles.wordWrappedMiniLabel);
        GUILayout.Space(7);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (inspected != null)
        {
            Editor.CreateCachedEditor(inspected, null, ref inspector);
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 320;
            try { inspector.OnInspectorGUI(); }
            finally { EditorGUIUtility.labelWidth = labelWidth; }
        }
        if (Event.current.type == EventType.Repaint) ContentHeight = GUILayoutUtility.GetLastRect().yMax;
        EditorGUILayout.EndScrollView();
    }
    private void OnDisable() { if (inspector != null) DestroyImmediate(inspector); }
}
#endif
