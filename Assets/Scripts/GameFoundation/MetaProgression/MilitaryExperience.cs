using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PlayerPrefs = GameFoundation.Saves.SaveSlotPrefs;

namespace GameFoundation.MetaProgression
{
    [Serializable]
    public sealed class MilitaryProfile
    {
        public string id;
        public string type;
        public int experience;
        public float combatSecondsRemainder;
        public GameFoundation.Base.EquipmentItem weaponItem, armorItem;
        // Kept as a percentage so level bonuses to maximum health remain compatible.
        public float healthPercent = 1f;
    }
    [Serializable] internal sealed class MilitaryProfileSave { public int progressionVersion; public List<MilitaryProfile> profiles = new(); }

    public static class MilitaryExperienceService
    {
        private const string SaveKey = "military.experience";
        private static MilitaryProfileSave save;
        private static int loadedSlot = -1;
        private static readonly HashSet<string> deployed = new();

        private static MilitaryProfileSave SaveData
        {
            get
            {
                if (save != null && loadedSlot == PlayerPrefs.SelectedSlot) return save;
                loadedSlot = PlayerPrefs.SelectedSlot;
                deployed.Clear();
                save = PlayerPrefs.HasKey(SaveKey) ? JsonUtility.FromJson<MilitaryProfileSave>(PlayerPrefs.GetString(SaveKey)) : null;
                save ??= new MilitaryProfileSave();
                save.profiles ??= new List<MilitaryProfile>();
                if (save.progressionVersion < 2)
                {
                    foreach (var profile in save.profiles)
                    {
                        int rank = 0, spent = 0;
                        while (rank < 10 && profile.experience >= spent + 50 + 25 * rank)
                        { spent += 50 + 25 * rank; rank++; }
                        float fraction = rank < 10 ? Mathf.Clamp01((profile.experience - spent) / (float)(50 + 25 * rank)) : 0;
                        profile.experience = ExperienceForLevel(rank) + Mathf.FloorToInt(fraction * ExperienceForNextStar(rank));
                    }
                    save.progressionVersion = 2;
                    Persist();
                }
                return save;
            }
        }

        public static IReadOnlyList<MilitaryProfile> GetStored(ResourceType resource, int requiredCount)
        {
            if (resource == null) return Array.Empty<MilitaryProfile>();
            List<MilitaryProfile> matching = SaveData.profiles.Where(profile => profile.type == resource.Id && !deployed.Contains(profile.id)).ToList();
            bool created = matching.Count < requiredCount;
            while (matching.Count < requiredCount)
            {
                MilitaryProfile profile = new() { id = Guid.NewGuid().ToString("N"), type = resource.Id, healthPercent = 1f };
                SaveData.profiles.Add(profile); matching.Add(profile);
            }
            if (created) Persist();
            return matching.Take(requiredCount).ToList();
        }

        // Ordinary residents share the Human count. Only residents with training need a personal record.
        internal static List<MilitaryProfile> TrainedResidents() =>
            SaveData.profiles.Where(p => p.type == "Human").OrderBy(p => p.experience).ToList();

        internal static void LimitResidents(ResourceType resource, int count)
        {
            if (resource?.Id != "Human") return;
            var trained = TrainedResidents();
            int excess = trained.Count - Mathf.Max(0, count);
            if (excess <= 0) return;
            foreach (var profile in trained.Take(excess)) SaveData.profiles.Remove(profile);
            Persist();
        }

        internal static void ChangeRole(MilitaryProfile profile, string role, GameFoundation.Base.EquipmentItem weapon,
            GameFoundation.Base.EquipmentItem armor)
        {
            profile.type = role;
            profile.weaponItem = weapon;
            profile.armorItem = armor;
            Persist();
        }

        public static void Deploy(MilitaryProfile profile) { if (profile != null) deployed.Add(profile.id); }
        public static void Return(MilitaryProfile profile) { if (profile != null) deployed.Remove(profile.id); }
        public static void Remove(MilitaryProfile profile)
        {
            if (profile == null) return;
            deployed.Remove(profile.id); SaveData.profiles.RemoveAll(item => item.id == profile.id); Persist();
        }
        public static MilitaryProfile RemoveStored(ResourceType resource)
        {
            if (resource == null) return null;
            MilitaryProfile profile = SaveData.profiles.Where(item => item.type == resource.Id && !deployed.Contains(item.id))
                .OrderBy(item => item.experience).FirstOrDefault();
            Remove(profile);
            return profile;
        }
        public static void Award(MilitaryProfile profile, int amount)
        {
            if (profile == null || amount <= 0) return;
            int maximum = ExperienceForLevel(MaximumRank);
            if (profile.experience >= maximum) return;
            profile.experience = Mathf.Max(0, profile.experience);
            profile.experience += Mathf.Min(amount, maximum - profile.experience); Persist();
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "World")
                GameFoundation.Quests.RequiredTutorialProgress.Record("run_military");
        }
        public static int ExperienceForLevel(int level)
        {
            int experience = 0;
            for (int i = 0; i < Mathf.Clamp(level, 0, MaximumRank); i++) experience += ExperienceForNextStar(i);
            return experience;
        }
        public static MilitaryProfile CreateRecruit(ResourceType resource, int level, GameFoundation.Base.EquipmentItem weapon = null, GameFoundation.Base.EquipmentItem armor = null)
        {
            if (resource == null) return null;
            var profile = new MilitaryProfile { id = Guid.NewGuid().ToString("N"), type = resource.Id,
                experience = ExperienceForLevel(level), healthPercent = 1f, weaponItem = weapon, armorItem = armor };
            SaveData.profiles.Add(profile); Persist();
            return profile;
        }
        public static float HealthPercent(MilitaryProfile profile) => profile == null || profile.healthPercent <= 0f
            ? 1f : Mathf.Clamp01(profile.healthPercent);
        public static void StoreHealth(MilitaryProfile profile, float normalizedHealth)
        {
            if (profile == null) return;
            profile.healthPercent = Mathf.Clamp01(normalizedHealth);
            Persist();
        }
        public static void HealAll()
        {
            foreach (MilitaryProfile profile in SaveData.profiles) profile.healthPercent = 1f;
            Persist();
        }
        internal static float StatMultiplier(int rank) => 1f + rank * (GameFoundation.Base.EntityBalance.Progression?.statGrowthPerRank ?? .1f);
        public static int Stars(MilitaryProfile profile) => profile == null ? 0 : Stars(profile.experience);
        public const int VeteranRank = 10;
        public const int MaximumRank = 19;
        public static bool IsVeteran(int rank) => rank >= VeteranRank;
        public static int DisplayLevel(int rank) => IsVeteran(rank) ? rank - VeteranRank + 1 : rank;
        public static int ExperienceForNextStar(int currentStars) => currentStars < VeteranRank
            ? (GameFoundation.Base.EntityBalance.Progression?.recruitFirstSeconds ?? 100) + (GameFoundation.Base.EntityBalance.Progression?.recruitIncrement ?? 20) * Mathf.Clamp(currentStars, 0, 9)
            : (GameFoundation.Base.EntityBalance.Progression?.veteranFirstSeconds ?? 600) + (GameFoundation.Base.EntityBalance.Progression?.veteranIncrement ?? 120) * Mathf.Clamp(currentStars - VeteranRank, 0, 8);
        public static int Stars(int experience)
        {
            int stars = 0, spent = 0;
            while (stars < MaximumRank && experience >= spent + ExperienceForNextStar(stars))
            {
                spent += ExperienceForNextStar(stars);
                stars++;
            }
            return stars;
        }
        private static void Persist() { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(SaveData)); PlayerPrefs.Save(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { save = null; loadedSlot = -1; deployed.Clear(); }
    }

    public sealed class MilitaryExperience : MonoBehaviour
    {
        // XP is intentionally stored on the persistent profile, never on a battle instance.
        private MilitaryProfile profile;
        private Health health;
        private EnemyAI melee;
        private EnemyAI_Ranged ranged;
        private bool returningToPortal;
        private Transform retreatThreat;
        private float nextThreatCheck;
        private int supportedCombatFrame = -1;
        private float supportedVisionRange;
        public MilitaryProfile Profile => profile;
        public int Stars => MilitaryExperienceService.Stars(profile);
        public float StatMultiplier => MilitaryExperienceService.StatMultiplier(Stars);

        private void Awake() { health = GetComponent<Health>(); melee = GetComponent<EnemyAI>(); ranged = GetComponent<EnemyAI_Ranged>(); }
        public bool ParticipatingInCombat => profile != null && isActiveAndEnabled &&
            gameObject.scene.name == "World" && (health == null || !health.IsDead) &&
            ((melee != null && melee.isActiveAndEnabled && melee.HasVisibleCombatTarget) ||
             (ranged != null && ranged.isActiveAndEnabled && ranged.HasVisibleCombatTarget) ||
             (returningToPortal && HasRetreatThreat()) || supportedCombatFrame == Time.frameCount);
        // Stationary weapons report their operator's participation without awarding a second clock.
        internal void NotifyCombatParticipation(float visionRange)
        { supportedCombatFrame = Time.frameCount; supportedVisionRange = Mathf.Max(0, visionRange); }
        public void BeginRetreat() { returningToPortal = true; retreatThreat = null; nextThreatCheck = 0; }
        private bool HasRetreatThreat()
        {
            float range = ranged != null ? ranged.DetectionRange : melee != null ? melee.DetectionRange : supportedVisionRange;
            if (Time.time >= nextThreatCheck)
            {
                nextThreatCheck = Time.time + .15f;
                retreatThreat = CombatTargetRegistry.Closest("Enemy1", transform.position);
            }
            return retreatThreat != null && CombatTargetRegistry.IsAlive(retreatThreat) &&
                ((Vector2)(retreatThreat.position - transform.position)).sqrMagnitude <= range * range;
        }
        private void LateUpdate()
        {
            if (Time.timeScale <= 0 || !ParticipatingInCombat || Time.deltaTime <= 0 || Stars >= MilitaryExperienceService.MaximumRank) return;
            profile.combatSecondsRemainder += Time.deltaTime;
            int seconds = Mathf.FloorToInt(profile.combatSecondsRemainder + .00001f);
            if (seconds <= 0) return;
            profile.combatSecondsRemainder = Mathf.Max(0, profile.combatSecondsRemainder - seconds);
            Award(seconds);
        }

        public void Initialize(MilitaryProfile value)
        {
            profile = value;
            GetComponent<GameFoundation.Combat.Combatant>()?.BindEquipment(value);
            GetComponent<EnemyMovement>()?.UpdateSpeed();
            returningToPortal = false;
            supportedCombatFrame = -1; supportedVisionRange = 0;
            MilitaryExperienceService.Deploy(profile);
            Health health = GetComponent<Health>();
            if (health != null) health.SetNormalizedHealth(MilitaryExperienceService.HealthPercent(profile));
        }
        public void Award(int amount)
        {
            int before = Stars;
            MilitaryExperienceService.Award(profile, amount);
            if (Stars > before)
            {
                WorldCasualties.Promoted(profile, before, Stars);
                MilitaryLevelUpEffect.Play(transform, Stars >= MilitaryExperienceService.VeteranRank);
            }
        }
        public void CaptureHealth()
        {
            Health health = GetComponent<Health>();
            if (health != null) MilitaryExperienceService.StoreHealth(profile, health.NormalizedHealth);
        }
        public void ReturnToBase() { returningToPortal = false; MilitaryExperienceService.Return(profile); }
        public void Die() => MilitaryExperienceService.Remove(profile);
        public static float Multiplier(Component component) => component != null ? component.GetComponent<EnemyLevel>()?.StatMultiplier ?? component.GetComponent<MilitaryExperience>()?.StatMultiplier ?? 1f : 1f;
        public static float DamageMultiplier(Component component) =>
            component.TryGetComponent<EnemyLevel>(out var enemy)
                ? enemy.StatMultiplier * (AlarmSystem.Instance?.ReinforcementDamageMultiplier ?? 1f)
                : Multiplier(component);
    }
}
