using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Formation = AlarmDifficultyTable.Formation;

[Serializable]
public sealed class AlarmWaveUnit
{
    public GameObject prefab;
    [Min(1)] public int count = 1;
}

[Serializable]
public sealed class AlarmWaveComposition
{
    public string name;
    [Range(1, 3)] public int groups = 1;
    public List<AlarmWaveUnit> units = new();
}

public partial class AlarmSystem
{
    public enum WaveStage { Dormant, Countdown, Attacking, Rest }
    [Header("Последовательные волны")]
    [SerializeField, Min(0f)] private float waveRestDuration = 5f;
    [SerializeField, Min(.1f)] private float waveClusterRadius = .65f;
    [SerializeField, Range(0f, 1f)] private float waveRelocationChance = .4f;
    public WaveStage CurrentWaveStage { get; private set; }
    public float WaveSecondsRemaining { get; private set; }
    public float WavePreparationDuration { get; private set; }
    public int WaveNumber { get; private set; }
    public AlarmDifficultyTable.Formation CurrentFormation { get; private set; }
    public static int ProvokeRewardForSeconds(float seconds) => Mathf.FloorToInt(Mathf.Max(0, seconds) / 10f);
    public int ProvokeReward => CurrentWaveStage == WaveStage.Countdown ? ProvokeRewardForSeconds(WaveSecondsRemaining) * Mathf.Max(1, _activatedThresholds.Count) : 0;
    public bool CanProvoke => isActiveAndEnabled && CurrentWaveStage == WaveStage.Countdown && ProvokeReward > 0 && !GameFoundation.MetaProgression.WorldEscapeController.ResultsActive &&
        !GameFoundation.MetaProgression.FirstRunLightTutorial.BlocksInput && !GameFoundation.MetaProgression.PortalCloudTransition.IsLoading &&
        GameFoundation.MetaProgression.PortalTowerProgression.Instance != null && GameFoundation.MetaProgression.PortalTowerProgression.Instance.CanReceiveWaveReward;
    public bool TryProvokeWave()
    {
        if (!CanProvoke) return false;
        int reward = ProvokeReward;
        // Claim the countdown before granting experience: a second click cannot grant it again.
        WaveSecondsRemaining = 0;
        GameFoundation.MetaProgression.PortalTowerProgression.Instance.AwardWaveCrystals(reward);
        WaveChanged?.Invoke();
        return true;
    }
    public event Action WaveChanged;
    public IEnumerable<GameObject> CurrentWaveEnemyTypes => directedCounts.Keys;
    public int GetWaveEnemyCount(GameObject prefab) => prefab != null && directedCounts.TryGetValue(prefab, out int count) ? count : 0;
    private readonly Dictionary<GameObject, int> directedCounts = new();
    private readonly Dictionary<AlarmThreshold, int> compositionIndices = new();
    private readonly List<DirectedSpawnGroup> directedGroups = new();
    private Coroutine directedRoutine;
    private int directedWaveId;
    private int stoppedWaveId;
    private int finalWavesStarted;
    private float blockedReinforcementSeconds;
    public float ReinforcementDamageMultiplier { get; private set; } = 1f;
    private readonly Dictionary<int, (int remaining, int tier)> uncompletedWaves = new();
    private bool continuousFirstRunWaves;
    private int pendingDirectedEnemies;
    private float nextTelegraphRefresh;
    private bool hasWaveDirection, avoidPreviousSpawnPoints;
    private float waveDirectionAngle;
    private void OnEnable() { if (spawnPool != null) EnsureDirectedWaves(); }

    private sealed class DirectedSpawnGroup
    {
        public Vector2 direction;
        public Vector3 position;
        public WaveSpawnTelegraph visual;
    }

    private void EnsureDirectedWaves()
    {
        if (spawnPool != null && directedRoutine == null && isActiveAndEnabled)
            directedRoutine = StartCoroutine(DirectedWaves());
    }

    private AlarmThreshold CurrentWaveThreshold()
    {
        AlarmThreshold selected = null;
        foreach (var threshold in thresholds)
            if (threshold != null && _activatedThresholds.Contains(threshold) &&
                (selected == null || threshold.alarmValue > selected.alarmValue)) selected = threshold;
        return selected;
    }

    private IEnumerator DirectedWaves()
    {
        while (isActiveAndEnabled)
        {
            var threshold = CurrentWaveThreshold();
            if (threshold == null) { yield return null; continue; }
            bool final = !continuousFirstRunWaves && threshold == thresholds[thresholds.Count - 1] && difficultyTable != null;
            int waveDanger = thresholds.IndexOf(threshold) + 1;
            compositionIndices.TryGetValue(threshold, out int repeat);
            compositionIndices[threshold] = repeat + 1;
            var composition = SelectComposition(threshold, repeat);
            var route = difficultyTable?.encounterRoutes.Find(entry => entry.danger == expeditionDifficulty);
            CurrentFormation = ChooseFormation(route, waveDanger, repeat);
            composition = ShapeComposition(composition, route, waveDanger);
            if (final && composition != null)
            {
                var larger = new AlarmWaveComposition { name = composition.name, groups = composition.groups };
                foreach (var unit in composition.units)
                    if (unit?.prefab != null && unit.count > 0)
                        larger.units.Add(new AlarmWaveUnit { prefab = unit.prefab, count =
                            IsLeader(unit.prefab, route) ? 1 : difficultyTable.FinalCount(unit.count, finalWavesStarted) });
                composition = larger;
            }
#if UNITY_EDITOR
            composition = PrepareEditorWave(composition);
#endif
            if (composition == null || composition.units.Count == 0) { yield return new WaitForSeconds(1); continue; }
            foreach (var unit in composition.units)
            {
                if (unit.prefab == null || unit.count <= 0) continue;
                directedCounts.TryGetValue(unit.prefab, out int previous);
                directedCounts[unit.prefab] = previous + unit.count;
                pendingDirectedEnemies += unit.count;
            }
            if (pendingDirectedEnemies == 0) { yield return new WaitForSeconds(1); continue; }
            foreach (var group in composition.units.Where(unit => unit.prefab != null && unit.count > 0).GroupBy(unit => unit.prefab))
                spawnPool.PlanReserve(group.Key, group.Sum(unit => unit.count));
            WaveNumber++;
            directedWaveId++;
            CreateDirectedGroups(composition.groups);
            CurrentWaveStage = WaveStage.Countdown;
            WavePreparationDuration = Mathf.Max(.1f, threshold.waveCountdown);
            WaveSecondsRemaining = WavePreparationDuration;
            WaveChanged?.Invoke();
            while (WaveSecondsRemaining > 0)
            {
                if (Time.time >= nextTelegraphRefresh)
                {
                    RefreshDirectedGroups();
                    nextTelegraphRefresh = Time.time + .2f;
                }
                WaveSecondsRemaining = Mathf.Max(0, WaveSecondsRemaining - Time.deltaTime);
                yield return null;
            }
            RefreshDirectedGroups();
            if (final) { finalWavesStarted++; RefreshEnemyLevel(); }
            if (!continuousFirstRunWaves)
                uncompletedWaves[directedWaveId] = (composition.units.Where(u => u.prefab != null).Sum(u => u.count), waveDanger);
            CurrentWaveStage = WaveStage.Attacking;
            GameSpeedControls.ResetForWave();
#if UNITY_EDITOR
            editorPreparedWave = null;
            editorCountdownAdditions.Clear();
#endif
            WaveChanged?.Invoke();
            CheckFirstWaveWeapon();
            int ordinal = 0;
            int planned = composition.units.Sum(entry => entry.count);
            float eliteChance = continuousFirstRunWaves || difficultyTable == null ? 0f : difficultyTable.EliteChance(waveDanger, thresholds.Count);
            foreach (var unit in composition.units)
            {
                if (unit.prefab == null) continue;
                for (int i = 0; i < unit.count; i++)
                {
                    while (final && aliveEnemyCount >= difficultyTable.finalAliveLimit)
                    {
                        AdvanceBlockedReinforcements(Time.deltaTime);
                        yield return null;
                    }
                    float delay = SpawnDelay(ordinal, planned);
                    if (delay > 0) yield return new WaitForSeconds(delay);
                    var group = directedGroups[ordinal % directedGroups.Count];
                    Vector2 offset = FormationOffset(group, ordinal);
                    var instance = spawnPool.Rent(unit.prefab, group.position + (Vector3)offset, Quaternion.identity,
                        (CurrentFormation == AlarmDifficultyTable.Formation.Escort && IsLeader(unit.prefab, route)) ||
                        (CurrentFormation == Formation.Boss && unit.prefab == route.eliteBoss) ||
                        (CurrentFormation != AlarmDifficultyTable.Formation.Scouts && eliteChance > 0 && UnityEngine.Random.value < eliteChance));
                    RegisterSpawnedEnemy(unit.prefab, instance, directedWaveId);
                    if (++ordinal % 8 == 0) yield return null;
                }
            }
            ClearDirectedGroups(animate: true);
            // Final reinforcements and the introductory expedition use their own countdown regardless of survivors.
            if (continuousFirstRunWaves || final) continue;
            while (pendingDirectedEnemies > 0 && CurrentWaveThreshold() != thresholds[thresholds.Count - 1]) yield return null;
            CurrentWaveStage = WaveStage.Rest;
            WaveSecondsRemaining = 0;
            WaveChanged?.Invoke();
            yield return new WaitForSeconds(waveRestDuration);
        }
    }

    private AlarmWaveComposition SelectComposition(AlarmThreshold threshold, int index)
    {
        if (usesForestWaves)
        {
            int alarmTier = thresholds.IndexOf(threshold) + 1;
            return difficultyTable.forestWaves.CreateWave(alarmTier, expeditionDifficulty);
        }
        if (threshold.waves != null && threshold.waves.Count > 0)
            return threshold.waves[index % threshold.waves.Count];
        // Compatibility for existing authored/test tables until explicit compositions are set.
        var result = new AlarmWaveComposition { name = "Wave", groups = 1 };
        var entries = threshold.enemies;
        if (entries == null || entries.Count == 0) return result;
        int total = Mathf.Max(1, threshold.minEnemiesPerWave + (index % Mathf.Max(1, threshold.maxEnemiesPerWave - threshold.minEnemiesPerWave + 1)));
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i]?.prefab == null || entries[i].weight <= 0) continue;
            int count = total / entries.Count + (i < total % entries.Count ? 1 : 0);
            if (count > 0) result.units.Add(new AlarmWaveUnit { prefab = entries[(i + index) % entries.Count].prefab, count = count });
        }
        return result;
    }

    private Formation ChooseFormation(AlarmDifficultyTable.EncounterRoute route, int tier, int repeat)
    {
        if (route?.stages == null || route.stages.Length == 0) return Formation.Authored;
        if (continuousFirstRunWaves || (expeditionDifficulty == 1 && WaveNumber < 2)) return Formation.Scouts;
        int stage = Mathf.Clamp(tier - 1, 0, route.stages.Length - 1);
        // Repeated alerts revisit the last two formations, including during the final siege.
        int back = repeat % 4 == 1 ? 1 : repeat % 4 == 3 ? 2 : 0;
        return route.stages[Mathf.Max(0, stage - back)];
    }

    private bool IsLeader(GameObject prefab, AlarmDifficultyTable.EncounterRoute route) => route != null &&
        ((CurrentFormation == Formation.Boss && (prefab == route.boss || prefab == route.eliteBoss)) ||
         (CurrentFormation == Formation.Escort && prefab == route.escortLeader));

    private AlarmWaveComposition ShapeComposition(AlarmWaveComposition original, AlarmDifficultyTable.EncounterRoute route, int tier)
    {
        if (original == null || CurrentFormation == Formation.Authored) return original;
        var wave = new AlarmWaveComposition { name = original.name };
        int count = original.units.Sum(unit => unit.count);
        void Add(GameObject prefab, int amount)
        {
            if (prefab && amount > 0) wave.units.Add(new AlarmWaveUnit { prefab = prefab, count = amount });
        }
        switch (CurrentFormation)
        {
            case Formation.Scouts:
                GameObject scout = UnityEngine.Random.value < .35f ? difficultyTable.flyingScout : difficultyTable.scout;
                int scouts = Mathf.Clamp(count, 2, 3 + expeditionDifficulty / 2);
                Add(scout, scouts);
                wave.groups = Mathf.Min(4, scouts);
                break;
            case Formation.Surround:
                int swarm = Mathf.Clamp(count * 2, 12, 72);
                Add(difficultyTable.scout, swarm / 2);
                Add(difficultyTable.flyingScout, swarm - swarm / 2);
                wave.groups = 6;
                break;
            case Formation.Spiders:
                Add(difficultyTable.smallSpider, Mathf.Clamp(count, difficultyTable.spiderPackSize, 3 * difficultyTable.spiderPackSize));
                break;
            case Formation.Boss:
                Add(tier >= route.stages.Length && route.eliteBoss ? route.eliteBoss : route.boss, 1);
                break;
            case Formation.Escort:
                Add(route.escortLeader, 1);
                foreach (var unit in original.units)
                    if (unit.prefab != route.escortLeader) Add(unit.prefab, unit.count);
                if (wave.units.Count == 1) Add(difficultyTable.scout, Mathf.Max(3, tier));
                break;
            default:
                wave.units.AddRange(original.units);
                break;
        }
        return wave.units.Count > 0 ? wave : original;
    }

    private float SpawnDelay(int index, int count)
    {
        if (index == 0) return 0;
        return CurrentFormation switch
        {
            Formation.Scouts => difficultyTable.scoutSpacing,
            Formation.Stream => Mathf.Min(difficultyTable.streamSpacing, 12f / count),
            Formation.Front when index % 4 == 0 => Mathf.Min(difficultyTable.frontSpacing, 32f / count),
            Formation.Spiders when index % difficultyTable.spiderPackSize == 0 => .8f,
            _ => 0
        };
    }

    private Vector2 FormationOffset(DirectedSpawnGroup group, int index)
    {
        Vector2 parallel = ((Vector2)group.position - (Vector2)GetMapCenter()).normalized;
        Vector2 across = new Vector2(-parallel.y, parallel.x);
        return CurrentFormation switch
        {
            Formation.Stream => across * UnityEngine.Random.Range(-.07f, .07f),
            Formation.Front => across * ((index % 4 - 1.5f) * .55f),
            Formation.Spiders => across * ((index % 4 - 1.5f) * .29f) +
                parallel * ((index % difficultyTable.spiderPackSize / 4) * .28f),
            Formation.Escort when index == 0 => Vector2.zero,
            _ => UnityEngine.Random.insideUnitCircle * waveClusterRadius
        };
    }

    private void AdvanceBlockedReinforcements(float seconds)
    {
        blockedReinforcementSeconds += seconds;
        float interval = Mathf.Max(.1f, WavePreparationDuration);
        int ticks = Mathf.FloorToInt(blockedReinforcementSeconds / interval);
        if (ticks == 0) return;
        blockedReinforcementSeconds -= ticks * interval;
        ReinforcementDamageMultiplier = (float)Math.Min(1e20, ReinforcementDamageMultiplier *
            Math.Pow(1.0 + difficultyTable.blockedReinforcementDamageGrowth, ticks));
    }

    internal void RemoveDirectedWaveEnemy(int waveId, GameObject prefab)
    {
        if (waveId <= stoppedWaveId || waveId > directedWaveId ||
            !directedCounts.TryGetValue(prefab, out int count) || count <= 0) return;
        directedCounts[prefab] = count - 1;
        pendingDirectedEnemies = Mathf.Max(0, pendingDirectedEnemies - 1);
        if (uncompletedWaves.TryGetValue(waveId, out var wave))
        {
            if (wave.remaining > 1) uncompletedWaves[waveId] = (wave.remaining - 1, wave.tier);
            else
            {
                uncompletedWaves.Remove(waveId);
                GameFoundation.MetaProgression.ExpeditionContracts.Record("wave", count: wave.tier);
            }
        }
        WaveChanged?.Invoke();
    }

    private void CreateDirectedGroups(int count)
    {
        ClearDirectedGroups();
        avoidPreviousSpawnPoints = hasWaveDirection && UnityEngine.Random.value < waveRelocationChance;
        if (!hasWaveDirection) waveDirectionAngle = UnityEngine.Random.Range(0f, 360f);
        else if (avoidPreviousSpawnPoints) waveDirectionAngle = Mathf.Repeat(waveDirectionAngle + UnityEngine.Random.Range(45f, 315f), 360f);
        hasWaveDirection = true;
        float angle = waveDirectionAngle;
        count = Mathf.Clamp(count, 1, 6);
        for (int i = 0; i < count; i++)
        {
            float radians = (angle + i * 360f / count) * Mathf.Deg2Rad;
            var group = new DirectedSpawnGroup { direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) };
            var go = new GameObject("Wave spawn telegraph");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            group.visual = go.AddComponent<WaveSpawnTelegraph>();
            directedGroups.Add(group);
        }
        RefreshDirectedGroups();
    }

    private void RefreshDirectedGroups()
    {
        Vector2 center = GetMapCenter();
        var used = new HashSet<HexBlocker>();
        foreach (var group in directedGroups)
        {
            HexBlocker best = null;
            int bestPriority = int.MaxValue;
            float nearest = float.PositiveInfinity, outerRadius = 3;
            foreach (var hex in HexBlocker.ActiveInstances)
            {
                if (hex == null) continue;
                Vector2 delta = (Vector2)hex.transform.position - center;
                float distance = delta.sqrMagnitude;
                outerRadius = Mathf.Max(outerRadius, Mathf.Sqrt(distance));
                if (!hex.IsBlocked || distance < .01f) continue;

                float alignment = Vector2.Dot(delta.normalized, group.direction);
                int priority = alignment >= .86f ? 0 : alignment > 0 ? 1 : 2;
                if (used.Contains(hex)) priority += 4;
                if (priority > bestPriority || (priority == bestPriority && distance >= nearest)) continue;
                best = hex;
                bestPriority = priority;
                nearest = distance;
            }

            if (best != null) used.Add(best);
            group.position = best != null ? best.transform.position : (Vector3)(center + group.direction * (outerRadius + 2));
            if (group.visual != null) group.visual.transform.position = group.position;
        }
    }

    private void ClearDirectedGroups(bool animate = false)
    {
        foreach (var group in directedGroups)
        {
            if (group.visual == null) continue;
            if (animate) group.visual.Collapse();
            else Destroy(group.visual.gameObject);
        }
        directedGroups.Clear();
    }

    private void StopDirectedWaves()
    {
#if UNITY_EDITOR
        editorPreparedWave = null;
        editorQueuedEnemies.Clear();
        editorCountdownAdditions.Clear();
#endif
        if (directedRoutine != null) StopCoroutine(directedRoutine);
        directedRoutine = null;
        continuousFirstRunWaves = false;
        stoppedWaveId = directedWaveId++;
        directedCounts.Clear();
        compositionIndices.Clear();
        uncompletedWaves.Clear();
        finalWavesStarted = 0;
        blockedReinforcementSeconds = 0;
        ReinforcementDamageMultiplier = 1f;
        pendingDirectedEnemies = 0;
        hasWaveDirection = false;
        ClearDirectedGroups();
        CurrentWaveStage = WaveStage.Dormant;
        WaveChanged?.Invoke();
    }
}
