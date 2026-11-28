using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public static class Reconnaissance
    {
        private const string LevelKey = "foundation.reconnaissance.level";
        internal readonly struct Target
        {
            public readonly ResourceType Resource;
            public readonly FieldSite Building;
            public Target(ResourceType resource, FieldSite building) { Resource = resource; Building = building; }
            public bool IsBuilding => Building != FieldSite.Empty;
            public Sprite Icon => IsBuilding ? FieldExpedition.Settings.BuildingSprite(Building) : Resource.resourceIcon;
        }
        private static readonly List<Target> pending = new();
        internal const int Maximum = 3;
        private const string ContractsKey = "field.survey.contracts";
        internal static bool ContractsUnlocked => Level > 0 && SaveSlotPrefs.GetInt(ContractsKey) != 0;
        internal static void BuyContracts()
        {
            if (Level > 0 && !ContractsUnlocked)
                BuildingUpgradeService.TryPurchaseDistrictCost(FieldExpedition.Settings.contractsPrice, () => SaveSlotPrefs.SetInt(ContractsKey, 1));
        }
        private const string SlotsKey = "field.survey.extraTargets";
        internal static int TargetLimit => 1 + Mathf.Clamp(SaveSlotPrefs.GetInt(SlotsKey), 0, Maximum - 1);
        internal static BuildingUpgradeCatalog.Level TargetPrice => TargetLimit >= Maximum ? null : FieldExpedition.Settings.extraTargetPrices?.ElementAtOrDefault(TargetLimit - 1);
        internal static void BuyTargetSlot()
        {
            if (Level > 0 && TargetLimit < Maximum && TargetPrice != null)
                BuildingUpgradeService.TryPurchaseDistrictCost(TargetPrice, () => SaveSlotPrefs.SetInt(SlotsKey, TargetLimit));
        }
        private static List<BuildingUpgradeCatalog.Level> Prices => EntityBalance.Find("reconnaissance")?.trainingPrices;
        internal static int Level => Mathf.Clamp(SaveSlotPrefs.GetInt(LevelKey), 0, Maximum);
        internal static int MarkerCount => Mathf.Clamp(Level, 1, Maximum);
        internal static BuildingUpgradeCatalog.Level NextCost => Level >= Maximum ? null : Prices != null ? (Level < Prices.Count ? Prices[Level] : null) : new BuildingUpgradeCatalog.Level
        {
            resourceA = ResourceCatalog.Find("Wood"), costA = Level == 0 ? 4 : 6 + 4 * Level,
            resourceB = ResourceCatalog.Find("Stone"), costB = Level == 0 ? 0 : 2 + 3 * Level
        };

        private static bool PostAvailable => Level > 0 || PlaytestSettings.TutorialsAndQuestsDisabled ||
            SaveSlotPrefs.GetInt(GameFoundation.Quests.StartingExpeditionQuests.ReturnedKey) >= 2;
        internal static bool CanBuildOrUpgrade => PostAvailable && BuildingUpgradeService.CanPurchaseDistrictCost(NextCost);
        internal static void BuildOrUpgrade()
        {
            if (!CanBuildOrUpgrade) return;
            BuildingUpgradeService.TryPurchaseDistrictCost(NextCost,
            () => {
                SaveSlotPrefs.SetInt(LevelKey, Level + 1);
                GameFoundation.Quests.ContentUnlocks.NotifyChanged();
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => pending.Clear();
        internal static void Prepare(IEnumerable<Target> targets)
        {
            pending.Clear();
            if (Level == 0) return;
            pending.AddRange(targets.Where(t => t.IsBuilding ? FieldExpedition.SurveyBuildings.Contains(t.Building) :
                t.Resource != null).Distinct().Take(TargetLimit));
        }

        internal static void MarkField(IEnumerable<HexBlocker[]> rings)
        {
            foreach (var target in pending)
            {
                int needed = MarkerCount;
                foreach (var ring in rings)
                {
                    var candidates = ring.Where(h => h != null && (target.IsBuilding ? h.FieldSite == target.Building :
                        target.Resource.Id == "Cart" ? h.HasAbandonedCart :
                        !FieldExpedition.Workshops.Contains(h.FieldSite) && Produces(h.prefabToSpawn, target.Resource)))
                        .OrderBy(h => h.GetComponentInChildren<ReconnaissanceMarker>() != null).ThenBy(_ => Random.value);
                    foreach (var hex in candidates)
                    {
                        if (!target.IsBuilding && target.Resource.Id != "Cart") hex.AddSurveyResource(target.Resource);
                        ReconnaissanceMarker.Add(hex, target.Icon);
                        if (--needed == 0) break;
                    }
                    if (needed == 0) break;
                }
            }
            pending.Clear();
        }

        internal static bool Produces(GameObject prefab, ResourceType resource) => prefab != null &&
            (prefab.GetComponentsInChildren<ResourceRequester>(true).Any(item => item.ProducesResource(resource)) ||
             prefab.GetComponentsInChildren<ResourceItem>(true).Any(item => ResourceCatalog.Matches(resource, item.type)) ||
             resource.Id == "Hide" && prefab.GetComponentsInChildren<ExpeditionAnimalSource>(true)
                 .Any(source => source.Animal == ExpeditionAnimalSource.Kind.Boar));

        internal static void Mark(HexBlocker[] hexes, IReadOnlyList<HexManager.HexGroupSettings> groups)
        {
            ResourceType resource = pending.FirstOrDefault(t => !t.IsBuilding).Resource;
            pending.Clear();
            if (resource == null || Level == 0) return;

            var generator = Object.FindAnyObjectByType<HexMapGenerator>();
            if (generator == null) return;
            int count = MarkerCount;
            var rings = new List<HexBlocker[]>();
            for (int ring = 1; ring <= generator.rings.Count; ring++)
                rings.Add(generator.OrderedRingHexes(hexes, ring));

            foreach (var ring in rings)
                if (TryMarkRing(ring, resource, count)) return;

            // A rare resource may miss its normal spawn roll. Use its authored content on a compatible ring.
            foreach (var ring in rings)
            {
                foreach (var hex in ring.OrderBy(_ => Random.value))
                {
                    if (hex == null || hex.WillAutoUnlock || hex.prefabToSpawn != null || hex.HasAbandonedCart) continue;
                    var group = groups.FirstOrDefault(item => item.groupID == hex.groupID);
                    var entry = group?.prefabsForGroup.FirstOrDefault(item => !item.autoUnlockHex && Produces(item.prefab, resource));
                    if (entry == null || !TryChooseMarkers(ring, hex, count, out var markers)) continue;
                    var danger = entry.prefab.GetComponentInChildren<DangerSource>(true);
                    hex.AssignContent(entry.prefab, danger != null ? danger.dangerLevel : 0, false);
                    MarkSelection(hex, markers, resource);
                    return;
                }
            }
            foreach (var ring in rings)
            {
                foreach (var hex in ring.Where(hex => hex != null && !hex.WillAutoUnlock)
                    .OrderBy(hex => hex.prefabToSpawn != null || hex.HasAbandonedCart).ThenBy(_ => Random.value))
                {
                    if (!TryChooseMarkers(ring, hex, count, out var markers)) continue;
                    MarkSelection(hex, markers, resource);
                    return;
                }
            }
            Debug.LogWarning($"No compatible reconnaissance hex was found for {resource.Id}.");
        }

        private static bool TryMarkRing(HexBlocker[] ring, ResourceType resource, int count)
        {
            foreach (var hex in ring.Where(hex => hex != null && !hex.WillAutoUnlock &&
                (Produces(hex.prefabToSpawn, resource) || resource.Id == "Cart" && hex.HasAbandonedCart)).OrderBy(_ => Random.value))
            {
                if (!TryChooseMarkers(ring, hex, count, out var markers)) continue;
                MarkSelection(hex, markers, resource);
                return true;
            }
            return false;
        }

        private static void MarkSelection(HexBlocker actual, List<HexBlocker> markers, ResourceType resource)
        {
            if (!(resource.Id == "Cart" && actual.HasAbandonedCart) &&
                (actual.prefabToSpawn == null || !actual.prefabToSpawn.GetComponentsInChildren<ResourceItem>(true).Any(item => ResourceCatalog.Matches(resource, item.type))))
                actual.AddSurveyResource(resource);
            foreach (var marker in markers) ReconnaissanceMarker.Add(marker, resource);
        }

        private static bool TryChooseMarkers(HexBlocker[] ring, HexBlocker targetHex, int count, out List<HexBlocker> markers)
        {
            markers = new List<HexBlocker> { targetHex };
            if (count == 1) return true;
            int targetIndex = System.Array.IndexOf(ring, targetHex);
            var candidates = Enumerable.Range(0, ring.Length)
                .Where(i => ring[i] != null && !ring[i].WillAutoUnlock && Distance(i, targetIndex, ring.Length) >= 2)
                .OrderBy(_ => Random.value).ToArray();
            foreach (int first in candidates)
            {
                if (count == 2) { markers.Add(ring[first]); return true; }
                foreach (int second in candidates)
                {
                    int gap = Distance(first, second, ring.Length);
                    // The six-cell inner ring can fit three spaced marks only on alternating hexes.
                    if (gap < 2 || ring.Length > 6 &&
                        Mathf.Max(gap, Distance(first, targetIndex, ring.Length), Distance(second, targetIndex, ring.Length)) < 3)
                        continue;
                    markers.Add(ring[first]);
                    markers.Add(ring[second]);
                    return true;
                }
            }
            return false;
        }

        private static int Distance(int a, int b, int count)
        {
            int delta = Mathf.Abs(a - b);
            return Mathf.Min(delta, count - delta);
        }
    }
}
