using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public sealed class ForestWaveBudget
{
    [Serializable]
    public sealed class Tier
    {
        [Min(1)] public int basePower = 6;
        [Range(1, 3)] public int spawnGroups = 1;
    }

    [Serializable]
    public sealed class Enemy
    {
        public GameObject prefab;
        [Min(1)] public int power = 2;
        [Tooltip("Относительная частота выбора среди доступных видов.")]
        [Min(1)] public int weight = 1;
    }

    [Tooltip("Прибавка за каждую ступень опасности портала, в процентах от базовой мощности.")]
    [Min(0)] public int extraPowerPercent = 50;
    [Tooltip("При большой мощности основу волны выбираем из более дорогих врагов, чтобы сдержать размер толпы.")]
    [Min(2)] public int maximumCoreSize = 96;
    [Range(0f, 1f)] public float twoCoreTypesChance = .35f;
    [Range(0f, 1f)] public float supportBudgetShare = .25f;
    [Range(0f, 1f)] public float firstSupportChance = .85f;
    [Range(0f, 1f)] public float furtherSupportChance = .55f;
    [Tooltip("По порядку уровней тревоги, начиная с первого.")]
    public List<Tier> tiers = new();
    public List<Enemy> enemies = new();
    public bool IsConfigured => tiers.Count > 0 && enemies.Count > 0;

    public int PowerFor(Tier tier, int difficulty)
    {
        int steps = Mathf.Clamp(difficulty, 1, GameFoundation.MetaProgression.FieldExpedition.MaxDanger) - 1;
        return Mathf.RoundToInt(tier.basePower * (1f + steps * extraPowerPercent / 100f));
    }

    public AlarmWaveComposition CreateWave(int alarmTier, int difficulty)
    {
        if (alarmTier < 1 || tiers.Count == 0) return new AlarmWaveComposition();
        var tier = tiers[Mathf.Min(alarmTier, tiers.Count) - 1];
        int budget = PowerFor(tier, difficulty);
        var eligible = enemies.FindAll(e => e?.prefab != null && e.power > 0 && e.power <= budget && e.weight > 0);
        AlarmWaveComposition best = null;
        int leastUnused = int.MaxValue;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            var wave = Compose(new List<Enemy>(eligible), budget, alarmTier, tier.spawnGroups, out int unused);
            if (unused <= Mathf.Max(1, budget / 12)) return wave;
            if (unused < leastUnused) { best = wave; leastUnused = unused; }
        }
        return best;
    }

    private AlarmWaveComposition Compose(List<Enemy> pool, int budget, int alarmTier, int spawnGroups, out int remaining)
    {
        var wave = new AlarmWaveComposition { groups = spawnGroups };
        remaining = budget;

        // A core is a group the budget can sustain. Expensive specialists can still join as support.
        int minCorePower = Mathf.CeilToInt((float)budget / Mathf.Max(2, maximumCoreSize));
        int maxCorePower = budget / Mathf.Max(2, alarmTier);
        var main = Pick(pool, e => e.power >= minCorePower && e.power <= maxCorePower)
            ?? Pick(pool, e => e.power <= maxCorePower) ?? Pick(pool, e => true);
        if (main == null) return wave;
        pool.RemoveAll(e => e.prefab == main.prefab);

        Enemy partner = null;
        if (alarmTier > 1 && Random.value < twoCoreTypesChance)
        {
            partner = Pick(pool, e => e.power >= minCorePower &&
                e.power * 2 >= main.power && e.power <= main.power * 2 &&
                main.power + e.power <= budget / 2);
            if (partner != null) pool.RemoveAll(e => e.prefab == partner.prefab);
        }

        int coreCost = main.power + (partner?.power ?? 0);
        int supportBudget = Mathf.Min(Mathf.FloorToInt(budget * supportBudgetShare), budget - 2 * coreCost);
        int coreTypes = partner == null ? 1 : 2;
        for (int i = coreTypes; i < alarmTier; i++)
        {
            if (Random.value >= (i == coreTypes ? firstSupportChance : furtherSupportChance)) break;
            var support = Pick(pool, e => e.power <= supportBudget);
            if (support == null) break;
            pool.RemoveAll(e => e.prefab == support.prefab);
            int count = Random.Range(1, Mathf.Min(2, supportBudget / support.power) + 1);
            wave.units.Add(new AlarmWaveUnit { prefab = support.prefab, count = count });
            supportBudget -= count * support.power;
            remaining -= count * support.power;
        }

        int pairs = remaining / coreCost;
        remaining %= coreCost;
        int mainCount = pairs + remaining / main.power;
        remaining %= main.power;
        wave.units.Insert(0, new AlarmWaveUnit { prefab = main.prefab, count = mainCount });
        if (partner != null)
        {
            wave.units.Insert(1, new AlarmWaveUnit { prefab = partner.prefab, count = pairs + remaining / partner.power });
            remaining %= partner.power;
        }
        return wave;
    }

    private static Enemy Pick(List<Enemy> pool, Predicate<Enemy> eligible)
    {
        Enemy selected = null;
        int totalWeight = 0;
        foreach (var enemy in pool)
        {
            if (!eligible(enemy)) continue;
            totalWeight += enemy.weight;
            if (Random.Range(0, totalWeight) < enemy.weight) selected = enemy;
        }
        return selected;
    }
}
