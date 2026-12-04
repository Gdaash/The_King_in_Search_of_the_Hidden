#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class DirectedWavesSetup
{
    [MenuItem("Tools/Game Foundation/World/Configure Directed Waves")]
    public static void Apply()
    {
        var table = AssetDatabase.LoadAssetAtPath<AlarmDifficultyTable>("Assets/Resources/World/AlarmDifficultyTable.asset");
        foreach (var difficulty in table.difficulties)
        foreach (var threshold in difficulty.thresholds)
        {
            if (threshold.waves.Count > 0) continue;
            var enemies = threshold.enemies.Where(e => e.prefab != null && e.weight > 0).ToArray();
            if (enemies.Length == 0) continue;
            for (int variant = 0; variant < 3; variant++)
            {
                int total = Mathf.Max(2, variant == 0 ? threshold.minEnemiesPerWave : variant == 1
                    ? (threshold.minEnemiesPerWave + threshold.maxEnemiesPerWave) / 2 : threshold.maxEnemiesPerWave);
                if (enemies.Length == 1) total = threshold.minEnemiesPerWave + variant;
                var wave = new AlarmWaveComposition { name = "Danger " + threshold.alarmValue + " / " + (variant + 1), groups = threshold.alarmValue >= 100 ? 2 : 1 };
                var counts = new int[enemies.Length];
                // Deliberate compositions: alternate the main threat rather than rolling every enemy.
                int focus = variant % enemies.Length;
                for (int i = 0; i < total; i++)
                    counts[i % 3 == 0 ? (i / 3 + variant) % enemies.Length : focus]++;
                for (int i = 0; i < counts.Length; i++)
                    if (counts[i] > 0) wave.units.Add(new AlarmWaveUnit { prefab = enemies[i].prefab, count = counts[i] });
                threshold.waves.Add(wave);
            }
        }
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }
}
#endif
