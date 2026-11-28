using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    [CreateAssetMenu(menuName = "Game Foundation/Portal Location", fileName = "Portal Location")]
    public sealed class PortalLocationDefinition : ScriptableObject
    {
        [System.Serializable]
        public sealed class ResourceHint
        {
            public ResourceType resource;
            public string abundanceKey;
            public string fallbackAbundance;
        }

        [System.Serializable]
        public sealed class WorkshopRule
        {
            public FieldSite site;
            [Min(1)] public int firstRing = 4;
            [Range(0, 1)] public float chance = 1;
            [Range(0, 10)] public float mapPercent = 1;
            [Min(1)] public int maximum = 10;
        }
        [SerializeField] private List<WorkshopRule> workshops = new();
        public IReadOnlyList<WorkshopRule> Workshops => workshops;
        [SerializeField] private Sprite mapIcon;
        public Sprite MapIcon => mapIcon;
        [SerializeField] private string locationId;
        [SerializeField, Tooltip("Номер исходной таблицы гексов и волн этой локации."), Range(1, DayCycleService.MaxPortals)] private int difficulty = 1;
        [SerializeField, Tooltip("Фиксированная опасность локации и ступень открытия."), Range(1, DayCycleService.MaxPortals)] private int dangerSkulls;
        [SerializeField, HideInInspector] private int activationCost; // Legacy map data; access is purchased through portal upgrades.
        [SerializeField, Min(0), Tooltip("Количество улучшений портала для доступа. 0 – доступно сразу.")]
        private int requiredPortalLevel;
        [SerializeField] private string nameKey;
        [SerializeField] private string fallbackName;
        [SerializeField] private string descriptionKey;
        [SerializeField, TextArea] private string fallbackDescription;
        [SerializeField] private List<ResourceHint> resources = new();

        public string LocationId => locationId;
        public int Difficulty => difficulty;
        public int DangerSkulls => dangerSkulls > 0 ? dangerSkulls : Difficulty;
        public int ActivationCost => activationCost;
        public int RequiredPortalLevel => requiredPortalLevel;
        public string NameKey => nameKey;
        public string FallbackName => fallbackName;
        public string DescriptionKey => descriptionKey;
        public string FallbackDescription => fallbackDescription;
        public IReadOnlyList<ResourceHint> Resources => resources;
    }
}
