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
        private static ResourceType target;
        private static List<BuildingUpgradeCatalog.Level> Prices => EntityBalance.Find("reconnaissance")?.trainingPrices;
        internal static int Level => Mathf.Clamp(SaveSlotPrefs.GetInt(LevelKey), 0, Prices?.Count ?? 3);
        internal static int MarkerCount => Mathf.Clamp(Level, 1, 3);
        internal static BuildingUpgradeCatalog.Level NextCost => Prices != null ? (Level < Prices.Count ? Prices[Level] : null) : Level >= 3 ? null : new BuildingUpgradeCatalog.Level
        {
            resourceA = ResourceCatalog.Find("Wood"), costA = Level == 0 ? 4 : 6 + 4 * Level,
            resourceB = ResourceCatalog.Find("Stone"), costB = Level == 0 ? 0 : 2 + 3 * Level
        };

        internal static bool CanBuildOrUpgrade => BuildingUpgradeService.CanPurchaseDistrictCost(NextCost);
        internal static void BuildOrUpgrade() => BuildingUpgradeService.TryPurchaseDistrictCost(NextCost,
            () => SaveSlotPrefs.SetInt(LevelKey, Level + 1));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { target=null; buildingTarget=FieldSite.Empty; }

        internal static FieldSite buildingTarget;
        internal static bool SurveyBuildings => SaveSlotPrefs.GetInt("field.survey.buildings") != 0;
        internal static void Prepare(ResourceType resource,FieldSite building=FieldSite.Empty)
        {target=resource;buildingTarget=SurveyBuildings?building:FieldSite.Empty;}
        internal static void MarkField(IEnumerable<HexBlocker[]> rings)
        {
            var item=target;var building=buildingTarget;Prepare(null);
            if(Level==0 || item==null && building==FieldSite.Empty)return;
            int needed=MarkerCount;
            foreach(var ring in rings)
            {
                var candidates=ring.Where(h=>h!=null && (building!=FieldSite.Empty ? h.FieldSite==building :
                    item.Id=="Cart"?h.HasAbandonedCart:!FieldExpedition.Workshops.Contains(h.FieldSite) && Produces(h.prefabToSpawn,item)))
                    .OrderBy(_=>Random.value);
                foreach(var hex in candidates)
                {
                    if(building==FieldSite.Empty && item.Id!="Cart")hex.ReconnaissanceResource=item;
                    ReconnaissanceMarker.Add(hex,building==FieldSite.Empty?item.resourceIcon:FieldExpedition.Settings.BuildingSprite(building));
                    if(--needed==0)return;
                }
            }
        }

        internal static bool Produces(GameObject prefab, ResourceType resource) => prefab != null &&
            (prefab.GetComponentsInChildren<ResourceRequester>(true).Any(item => item.ProducesResource(resource)) ||
             prefab.GetComponentsInChildren<ResourceItem>(true).Any(item => ResourceCatalog.Matches(resource, item.type)) ||
             resource.Id == "Hide" && prefab.GetComponentsInChildren<ExpeditionAnimalSource>(true)
                 .Any(source => source.Animal == ExpeditionAnimalSource.Kind.Boar));

        internal static void Mark(HexBlocker[] hexes, IReadOnlyList<HexManager.HexGroupSettings> groups)
        {
            ResourceType resource = target;
            target = null;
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
                actual.ReconnaissanceResource = resource;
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
