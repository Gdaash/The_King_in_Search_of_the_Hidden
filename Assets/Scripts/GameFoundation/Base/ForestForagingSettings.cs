using UnityEngine;
namespace GameFoundation.Base
{
    [CreateAssetMenu(menuName = "Game Foundation/Forest Foraging Settings")]
    public sealed class ForestForagingSettings : ScriptableObject
    {
        public ResourceType food;
        [Min(.1f)] public float duration = 2f;
        [Range(0,1)] public float survivalChance = .5f;
        [Min(0)] public int minimumFood = 1;
        [Min(0)] public int maximumFood = 2;
    }
}
