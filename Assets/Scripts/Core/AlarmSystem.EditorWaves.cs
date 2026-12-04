#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class AlarmSystem
{
    private readonly Dictionary<GameObject, int> editorQueuedEnemies = new();
    public event Action EditorQueueChanged;
    public int EditorAddedCount(GameObject prefab) => prefab != null && editorQueuedEnemies.TryGetValue(prefab, out int count) ? count : 0;

    public void EditorAdjustNextWave(GameObject prefab, int delta)
    {
        if (prefab == null || !prefab.CompareTag("Enemy1") || prefab.GetComponent<Health>() == null || delta == 0) return;
        var additions = editorQueuedEnemies;
        int before = EditorAddedCount(prefab);
        int after = (int)Math.Max(0, Math.Min(int.MaxValue, (long)before + delta));
        int change = after - before;
        if (change == 0) return;
        if (after == 0) additions.Remove(prefab); else additions[prefab] = after;
        EditorQueueChanged?.Invoke();
    }
    public void EditorClearNextWaveAdditions()
    {
        foreach (var prefab in new List<GameObject>(editorQueuedEnemies.Keys)) EditorAdjustNextWave(prefab, -EditorAddedCount(prefab));
    }
    private AlarmWaveComposition PrepareEditorWave(AlarmWaveComposition source)
    {
        if (source == null) return null;
        // Never modify the difficulty asset or an earlier wave's list.
        var copy = new AlarmWaveComposition { name = source.name, groups = source.groups };
        foreach (var unit in source.units)
            if (unit != null) copy.units.Add(new AlarmWaveUnit { prefab = unit.prefab, count = unit.count });
        foreach (var pair in editorQueuedEnemies)
            copy.units.Add(new AlarmWaveUnit { prefab = pair.Key, count = pair.Value });
        editorQueuedEnemies.Clear();
        EditorQueueChanged?.Invoke();
        return copy;
    }
}
#endif
