using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Game Foundation/World/Alarm Difficulty Table")]
public sealed class AlarmDifficultyTable : ScriptableObject
{
    public enum Formation { Authored, Scouts, Stream, Front, Boss, Surround, Spiders, Escort }
    [Serializable]
    public sealed class EncounterRoute
    {
        [Range(1, 6)] public int danger;
        public Formation[] stages;
        public GameObject boss, escortLeader;
        [Tooltip("Элитный босс последней ступени. Если совпадает с обычным боссом, всегда появляется элитным.")]
        public GameObject eliteBoss;
    }
    [Header("Построения волн по опасности портала")]
    public List<EncounterRoute> encounterRoutes = new();
    public GameObject smallSpider, scout, flyingScout;
    [Min(.1f)] public float scoutSpacing = 2.8f, streamSpacing = .55f, frontSpacing = 1.2f;
    [Range(3, 48)] public int spiderPackSize = 16;
    [Serializable]
    public sealed class Difficulty
    {
        [Range(1, GameFoundation.MetaProgression.DayCycleService.MaxPortals)] public int level = 1;
        [Min(1)] public float maximumAlarm = 300f;
        [Min(0)] public float minimumWaveSpawnDistance;
        public List<AlarmThreshold> thresholds = new();
    }

    public ForestWaveBudget forestWaves = new();
    public List<Difficulty> difficulties = new();
    [Header("Повторы последней волны")]
    [Range(0f, 1f)] public float finalCountGrowth = .15f;
    [Min(1)] public int finalCountMultiplierLimit = 2;
    [Min(1)] public int finalRanksPerRepeat = 2;
    [Range(.01f, 1f)] public float finalHealthGrowth = .18f;
    [Min(1)] public int finalAliveLimit = 192;
    [Range(.01f, 1f), Tooltip("При заполненной карте за каждый интервал ожидания подкрепления усиливается урон живых врагов.")]
    public float blockedReinforcementDamageGrowth = .18f;
    [Min(0f), Tooltip("Сколько секунд тишины до начала фонового роста тревоги. На полной шкале ожидания нет.")]
    public float quietGraceSeconds = 60f;
    [Header("Элитные враги")]
    [Range(0f, 1f)] public float initialEliteChance = .02f, finalEliteChance = .05f;
    public float EliteChance(int tier, int tierCount) => tier < 2 ? 0f :
        Mathf.Lerp(initialEliteChance, finalEliteChance, Mathf.InverseLerp(2, tierCount, tier));
    public int FinalCount(int original, int repeat) => Mathf.RoundToInt(original *
        Mathf.Min(finalCountMultiplierLimit, 1f + finalCountGrowth * repeat));
    public float FinalHealthMultiplier(int repeat) =>
        (float)Math.Min(1e20, Math.Pow(1.0 + finalHealthGrowth, repeat));
    public float GetMinimumWaveSpawnDistance(int level) =>
        difficulties.FirstOrDefault(item => item.level == level)?.minimumWaveSpawnDistance ?? 0;

    public IReadOnlyList<AlarmThreshold> GetThresholds(int level)
    {
        Difficulty selected = difficulties.FirstOrDefault(item => item.level == level);
        selected ??= difficulties.FirstOrDefault(item => item.level == 1);
        return selected != null ? selected.thresholds : Array.Empty<AlarmThreshold>();
    }
    public float GetMaximumAlarm(int level)
    {
        var selected=difficulties.FirstOrDefault(item=>item.level==level) ?? difficulties.FirstOrDefault(item=>item.level==1);
        return Mathf.Max(1,selected != null ? selected.maximumAlarm : 300f);
    }
}
