using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Base
{
    [CreateAssetMenu(menuName = "Those UnderHex/Recruit training")]
    public sealed class RecruitTrainingCatalog : ScriptableObject
    {
        public List<BuildingUpgradeCatalog.Level> levels = new();
    }
}
