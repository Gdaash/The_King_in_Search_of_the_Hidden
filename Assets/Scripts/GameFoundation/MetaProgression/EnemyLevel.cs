using UnityEngine;

namespace GameFoundation.MetaProgression
{
    /// <summary>Spawn-time rank. Enemies never earn military experience.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyLevel : MonoBehaviour
    {
        private bool initialized;
        public int Level { get; private set; } = 1;
        public float WaveHealthMultiplier { get; private set; } = 1f;
        public bool IsElite { get; private set; }
        public float EliteMultiplier => IsElite ? 3f : 1f;
        public float StatMultiplier => MultiplierForLevel(Level) * EliteMultiplier;
        public static float EliteFactor(Component unit) => unit.TryGetComponent<EnemyLevel>(out var rank) ? rank.EliteMultiplier : 1f;
        public static float MultiplierForLevel(int level) => 1f + (Mathf.Clamp(level, 1, 50) - 1) * (GameFoundation.Base.EntityBalance.Progression?.enemyGrowthPerRank ?? .1f);

        private void Awake() => Initialize(AlarmSystem.Instance != null ? AlarmSystem.Instance.EnemyLevel : 1);

        public void ResetForSpawn(int level, bool elite = false)
        {
            initialized = false;
            IsElite = elite;
            Initialize(level);
        }

        public void Initialize(int level)
        {
            if (initialized) return;
            initialized = true;
            Level = Mathf.Clamp(level, 1, 50);
            WaveHealthMultiplier = AlarmSystem.Instance != null ? AlarmSystem.Instance.SpawnHealthMultiplier : 1f;
            if (TryGetComponent<Health>(out var health)) health.SetNormalizedHealth(1f);
        }
    }
}
