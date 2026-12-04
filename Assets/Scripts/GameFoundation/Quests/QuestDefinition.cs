using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Quests
{
    [CreateAssetMenu(menuName = "Game/Quests/Resource quest")]
    public sealed class QuestDefinition : ScriptableObject
    {
        [Tooltip("Явное исключение: разрешить показ задания и награды поверх открытого попапа.")]
        public bool allowOverPopups;
        [Tooltip("Не блокирует основную цепочку до принятия. Принятое обучение временно занимает основной журнал.")]
        public bool opportunisticTutorial;
        [Serializable]
        public sealed class Requirement
        {
            public ResourceType resource;
            [Min(1)] public int amount = 1;
            public string purpose;
            [Tooltip("Для цели строительства укажите id здания, например blacksmith. Resource оставьте пустым.")]
            public string buildingId;
            public GameFoundation.MetaProgression.PortalTowerBalance.Weapon enhancedWeapon;
            public Sprite buildingIcon;
            public string milestoneKey;
            [Tooltip("Построенное здание засчитывает уже потраченные на него материалы этой цели.")]
            public string fulfilledByBuilding;
            public int CurrentAmount(Func<ResourceType, int> stock) => !string.IsNullOrEmpty(milestoneKey) ?
                GameFoundation.Saves.SaveSlotPrefs.GetInt(milestoneKey) : enhancedWeapon != GameFoundation.MetaProgression.PortalTowerBalance.Weapon.None ?
                GameFoundation.MetaProgression.PortalWeaponEnhancements.Rank(enhancedWeapon) : !string.IsNullOrWhiteSpace(buildingId) ?
                (GameFoundation.Base.BuildingUpgradeService.IsBuilt(buildingId) ? 1 : 0) :
                !string.IsNullOrEmpty(fulfilledByBuilding) && GameFoundation.Base.BuildingUpgradeService.IsBuilt(fulfilledByBuilding) ? amount : resource != null && stock != null ? stock(resource) : 0;
        }
        [Tooltip("Stable save identifier. Do not change after publishing the quest.")]
        public string id;
        public GameFoundation.Tutorials.TutorialStep[] hintsOnAccept;
        internal void StartHints()
        {
            if (hintsOnAccept == null || hintsOnAccept.Length == 0) return;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            foreach (var hint in hintsOnAccept)
                if (hint != null) hint.Begin();
        }
        public string title;
        [TextArea] public string description;
        public string inProgressStatus = "Доставьте ресурсы в портал";
        public List<Requirement> requirements = new();
        [Serializable]
        public sealed class ResourceReward
        {
            public ResourceType resource;
            [Min(1)] public int amount = 1;
        }
        [Header("Награда – выдаётся только по кнопке")]
        public List<ResourceReward> resourceRewards = new();
        public List<ContentUnlockDefinition> unlockRewards = new();
        [Tooltip("Открыть наградной контент сразу после выполнения условий. Кнопка награды всё ещё завершает задание.")]
        public bool unlockRewardsOnCompletion;
        [Header("Срок, сдача и штраф")]
        public bool parallelQuest;
        [Min(0)] public int deadlineDays;
        public bool consumeRequirementsOnClaim;
        public ResourceType penaltyResource;
        [Min(0)] public int penaltyAmount;
        public bool confiscateResourcesOnFailure;
        public List<ResourceType> protectedResources = new();

        internal bool CanConfiscate(ResourceType resource) =>
            resource != null && resource != penaltyResource && !resource.isMilitaryUnit && !protectedResources.Contains(resource);
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = System.Guid.NewGuid().ToString("N");
        }

        public bool HasRequiredStock(Func<ResourceType, int> stock)
        {
            if (stock == null || requirements.Count == 0) return false;
            foreach (var goal in requirements)
                if (goal == null || goal.amount < 1 || goal.CurrentAmount(stock) < RoyalTributeService.Required(this, goal)) return false;
            return true;
        }
    }
}
