using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.Saves;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public enum FieldSite { Empty, Apples, Chickens, Timber, Stone, Boars, Wheat, Iron, Coal, MagicOre, Silk, Ruins, Carts, Carpenter, Forge, Leatherworks, CharcoalPit, Mill, RefugeeCamp, Sawmill, Armory, Smelter, Tannery, Bakery, ParadiseGarden }

    [CreateAssetMenu(menuName = "Game Foundation/World/Field Expedition")]
    public sealed class FieldExpedition : ScriptableObject
    {
        [Serializable] public struct DangerInterval
        {
            [Range(2, MaxDanger - 1)] public int danger;
            public Vector2 percent;
        }

        [Serializable] public class Source
        {
            public FieldSite site;
            public GameObject[] variants;
            public Sprite surveyIcon;
            [Tooltip("Диапазон на опасности 1. Для мастерских, руин и телег это проценты карты. Залежи делят оставшееся место пропорционально своим значениям.")]
            public Vector2 firstDangerPercent;
            [Tooltip("Диапазон на опасности 10. Для мастерских, руин и телег это проценты карты. Залежи делят оставшееся место пропорционально своим значениям.")]
            public Vector2 lastDangerPercent;
            [Tooltip("Дополнительные точки между опасностью 1 и 10. Между точками доля меняется плавно.")]
            public DangerInterval[] intermediate = Array.Empty<DangerInterval>();

            public Vector2 RangeAt(int danger)
            {
                int from = 1, to = MaxDanger;
                Vector2 low = firstDangerPercent, high = lastDangerPercent;
                foreach (var point in intermediate)
                {
                    if (point.danger <= 1 || point.danger >= MaxDanger) continue;
                    if (point.danger == danger) return point.percent;
                    if (point.danger < danger && point.danger > from) { from = point.danger; low = point.percent; }
                    if (point.danger > danger && point.danger < to) { to = point.danger; high = point.percent; }
                }
                return Vector2.Lerp(low, high, Mathf.InverseLerp(from, to, danger));
            }
        }
        [Header("Префабы гексов, от бедного к богатому. У мастерских: сломанная, целая")]
        public Source[] sources;
        [Header("Пустые гексы")]
        [SerializeField, Tooltip("Диапазон доли пустых игровых гексов на опасности 1, в процентах.")]
        private Vector2 emptyAtFirstDanger = new(27, 29);
        [SerializeField, Tooltip("Диапазон доли пустых игровых гексов на опасности 10, в процентах.")]
        private Vector2 emptyAtLastDanger = new(2, 3);
        public Sprite emptyHexIcon;
        [Min(1f), Tooltip("Во сколько раз чаще источник размещается в собственном секторе.")]
        [SerializeField] private float districtWeight = 8f;
        [Header("Открытие опасности в портале")]
        [SerializeField, Min(1)] private int weaponUpgradesPerDanger = 5;
        [Header("Первые вылазки")]
        [Range(.05f, 1f), Tooltip("Доля обычной тревоги за добычу и разведку в учебных вылазках за рудой и копьями.")]
        public float guidedAlarmFraction = .35f;
        [Min(1), Tooltip("Количество руды за цикл в учебной жиле на третьем кольце.")]
        public int trainingOreYield = 2;
        [Header("Мастерские и разведка")]
        [Range(0,1)] public float brokenWorkshopChance = .5f;
        [Range(0,1)] public float brokenWorkshopChanceAtMax = .12f;
        [UnityEngine.Serialization.FormerlySerializedAs("buildingSurveyPrice")]
        public GameFoundation.Base.BuildingUpgradeCatalog.Level contractsPrice;
        public GameFoundation.Base.BuildingUpgradeCatalog.Level[] extraTargetPrices;
        [Header("Лагерь беженцев")]
        public GameObject refugeeCampPrefab;
        public Sprite refugeeCampSurveyIcon;
        [Range(0, 1), Tooltip("Шанс естественного лагеря на каждый игровой гекс с четвёртого кольца, в процентах.")]
        public float refugeeCampPercent = .12f;
        [Header("Райский сад")]
        public GameObject paradiseGardenPrefab;
        [Range(0, 1), Tooltip("Вероятность одного сада на лесную вылазку.")]
        public float paradiseGardenChance = .08f;
        [Header("Награды за опасность")]
        [Min(1)] public float ruinQuantityAtMax = 2f, ruinChanceAtMax = 2.5f;
        [Range(0,1)] public float loadedCartChanceAtMax = .65f, premiumCargoRollAtMax = .65f;
        public ResourceType[] premiumCargo;
        [Range(0, 1)] public float rareRuinBonusAtMax = .3f;
        public ResourceType[] rareRuinMaterials;
        [Min(0)] public int returnDustPerDanger = 10;

        internal static float DifficultyFraction(int danger) => Mathf.InverseLerp(1, MaxDanger, danger);
        internal int SafeReturnDust(int danger) => returnDustPerDanger * Mathf.Clamp(danger, 1, MaxDanger);

        internal ResourceType RollCargo(ResourceType[] choices, int danger, float baseChance)
        {
            float progress = DifficultyFraction(danger);
            if (choices.Length == 0 || UnityEngine.Random.value >= Mathf.Lerp(baseChance, loadedCartChanceAtMax, progress)) return null;
            if (progress > 0 && UnityEngine.Random.value < premiumCargoRollAtMax * progress)
            {
                var premium = choices.Where(item => premiumCargo != null && Array.IndexOf(premiumCargo, item) >= 0).ToArray();
                if (premium.Length > 0) return premium[UnityEngine.Random.Range(0, premium.Length)];
            }
            return choices[UnityEngine.Random.Range(0, choices.Length)];
        }
        private static FieldExpedition settings;
        public static FieldExpedition Settings => settings!=null?settings:settings=Resources.Load<FieldExpedition>("World/Field Expedition");
        public static readonly string[] ResourceIds = { "Apple","Meat","Wood","Stone","Wheat","Hide","SilkWeb","Coal","IronOre","MagicOre","IronIngot","Leather","Cart" };
        public static readonly FieldSite[] Workshops = {FieldSite.Carpenter,FieldSite.Forge,FieldSite.Leatherworks,FieldSite.CharcoalPit,FieldSite.Mill,FieldSite.Sawmill,FieldSite.Armory,FieldSite.Smelter,FieldSite.Tannery,FieldSite.Bakery};
        public static readonly FieldSite[] SurveyBuildings = Workshops.Append(FieldSite.RefugeeCamp).ToArray();
        private const int FirstBuildingRing = 4;
        static readonly FieldSite[] sectors = {FieldSite.Iron,FieldSite.Coal,FieldSite.MagicOre,FieldSite.Silk,FieldSite.Ruins,FieldSite.Wheat};
        static readonly FieldSite[] start = {FieldSite.Apples,FieldSite.Chickens,FieldSite.Apples,FieldSite.Chickens,FieldSite.Timber,FieldSite.Stone};
        public const int MaxDanger = 10;
        private static (int slot, int day) previewContext;
        private static int nextMapSeed;

        // The portal previews the next expedition. Only entering World consumes this seed.
        public static int Seed
        {
            get
            {
                var context = (SaveSlotPrefs.SelectedSlot, DayCycleService.Instance?.Day ?? 1);
                if (previewContext != context)
                {
                    int previous = nextMapSeed;
                    do
                    {
                        nextMapSeed = Guid.NewGuid().GetHashCode() & int.MaxValue;
                    } while (nextMapSeed == previous);
                    previewContext = context;
                }
                return nextMapSeed;
            }
        }

        internal static int TakeMapSeed()
        {
            int seed = Seed;
            previewContext = default;
            return seed;
        }

        public static int UnlockedDanger => Mathf.Clamp(SaveSlotPrefs.GetInt("field.unlockedDanger", 1), 1, MaxDanger);
        public static int Danger => Mathf.Clamp(SaveSlotPrefs.GetInt("field.danger", 1), 1, UnlockedDanger);

        internal (int upgrades, int requiredUpgrades) UnlockProgress(int danger)
        {
            int steps = Mathf.Clamp(danger, 1, MaxDanger) - 1;
            return (PortalWeaponEnhancements.TotalPermanentUpgrades(), steps * weaponUpgradesPerDanger);
        }

        public static void SetDanger(int value)
        {
            int danger = Mathf.Clamp(value, 1, MaxDanger);
            using var batch = SaveSlotPrefs.Batch();
            if (danger > UnlockedDanger)
            {
                var progress = Settings.UnlockProgress(danger);
                if (progress.upgrades < progress.requiredUpgrades) return;
                SaveSlotPrefs.SetInt("field.unlockedDanger", danger);
            }
            SaveSlotPrefs.SetInt("field.danger", danger);
            SaveSlotPrefs.Save();
        }
        public static string Name(FieldSite kind) => GameFoundation.Localization.GameText.Get(kind switch {
            FieldSite.ParadiseGarden => "Райский сад",
            FieldSite.Sawmill=>"Лесопилка",FieldSite.Armory=>"Оружейная мастерская",FieldSite.Smelter=>"Плавильня",
            FieldSite.Tannery=>"Дубильня",FieldSite.Bakery=>"Пекарня",FieldSite.Carpenter=>"Столярный цех",FieldSite.Forge=>"Кузница",FieldSite.Leatherworks=>"Кожевенная мастерская",
            FieldSite.CharcoalPit=>"Яма углежога",FieldSite.Mill=>"Мельница",FieldSite.RefugeeCamp=>"Лагерь беженцев",_=>kind.ToString()});

        public Sprite BuildingSprite(FieldSite site)
        {
            if (site == FieldSite.RefugeeCamp) return refugeeCampSurveyIcon;
            var source=sources.First(s=>s.site==site);
            return source.surveyIcon;
        }
        public readonly struct Tile
        {
            public readonly int Ring, Index; public readonly FieldSite Site; public readonly GameObject Prefab;
            public Tile(int ring,int index,FieldSite site,GameObject prefab) {Ring=ring;Index=index;Site=site;Prefab=prefab;}
        }
        private sealed class Cell
        {
            public int ring, index;
            public FieldSite district;
            public double variantRoll, depth;
            public bool reserved;
            public Source source;
        }

        public float EmptyPercentage(int seed, int danger)
        {
            float roll = (float)new System.Random(seed ^ 0x5e71).NextDouble();
            float easy = Mathf.Clamp(Mathf.Lerp(emptyAtFirstDanger.x, emptyAtFirstDanger.y, roll), 0, 100);
            float hard = Mathf.Clamp(Mathf.Lerp(emptyAtLastDanger.x, emptyAtLastDanger.y, roll), 0, easy);
            return Mathf.Lerp(easy, hard, DifficultyFraction(danger));
        }

        // Keep the authored odds for carts, ruins and workshops. Deposits share the remaining ground.
        public float[] SourcePercentages(int seed, int danger)
        {
            var random = new System.Random(seed);
            var shares = new float[sources.Length];
            float fixedTotal = 0, deposits = 0;
            bool Fixed(Source source) => source.site is FieldSite.Carts or FieldSite.Ruins || Workshops.Contains(source.site);
            for (int i = 0; i < sources.Length; i++)
            {
                var range = sources[i].RangeAt(danger);
                shares[i] = Mathf.Clamp(Mathf.Lerp(range.x, range.y, (float)random.NextDouble()), 0f, 100f);
                if (Fixed(sources[i])) fixedTotal += shares[i];
                else deposits += shares[i];
            }
            float occupied = 100f - EmptyPercentage(seed, danger);
            float fixedScale = fixedTotal > occupied ? occupied / fixedTotal : 1f;
            float depositScale = deposits > 0 ? Mathf.Max(0, occupied - fixedTotal) / deposits : 0;
            for (int i = 0; i < shares.Length; i++)
                shares[i] *= Fixed(sources[i]) ? fixedScale : depositScale;
            return shares;
        }

        // Natural deposits use the biome weights. Workshops are placed afterwards from its building rules.
        private float[] DestinationShares(int seed, int danger, PortalLocationDefinition place)
        {
            var table = Resources.Load<HexDifficultyTable>("World/HexDifficultyTable");
            var weights = new float[sources.Length];
            var native = table.GetGroups(place.Difficulty).SelectMany(group => group.prefabsForGroup);
            foreach (var entry in native)
            {
                if (entry.prefab == null) continue;
                int index = Array.FindIndex(sources, source => source.variants.Contains(entry.prefab));
                if (index >= 0 && !Workshops.Contains(sources[index].site))
                    weights[index] += Mathf.Max(1, entry.count);
            }

            // The old food hint represented apples and meat together. Apple groves now use their own prefab.
            if (place.Resources.Any(h => ResourceCatalog.IsFoodGroup(h.resource)))
            {
                var apple = ResourceCatalog.Find("Apple");
                var wood = ResourceCatalog.Find("Wood");
                int grove = Array.FindIndex(sources, source => source.site == FieldSite.Apples &&
                    source.variants.Any(p => Reconnaissance.Produces(p, apple) && !Reconnaissance.Produces(p, wood)));
                int timber = Array.FindIndex(sources, source => source.site == FieldSite.Timber);
                if (grove >= 0 && timber >= 0)
                {
                    float share = weights[timber] * .35f;
                    weights[timber] -= share;
                    weights[grove] += share;
                }
            }

            var shares = new float[sources.Length];
            float available = 100f - EmptyPercentage(seed, danger);
            float totalWeight = weights.Sum();
            for (int i = 0; i < sources.Length; i++)
            {
                var kind = sources[i].site;
                if (kind == FieldSite.Carts && place.LocationId == "steppes")
                {
                    // Abandoned steppe carts formerly rolled on vacant hexes.
                    shares[i] = EmptyPercentage(seed, danger) * (EntityBalance.Spawn?.steppeCartHexChance ?? .25f);
                    available -= shares[i];
                }
            }
            if (totalWeight > 0)
                for (int i = 0; i < shares.Length; i++)
                    shares[i] += Mathf.Max(0, available) * weights[i] / totalWeight;
            return shares;
        }

        private static int[] SiteCounts(float[] shares, int capacity, int[] reserved)
        {
            var counts = new int[shares.Length];
            int total = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = Mathf.Max(reserved[i], Mathf.RoundToInt(shares[i] * capacity / 100f));
                total += counts[i];
            }
            // Apportion the occupied quota after rounding, keeping the guaranteed first ring.
            int target = Mathf.Clamp(Mathf.RoundToInt(shares.Sum() * capacity / 100f), reserved.Sum(), capacity);
            while (total != target)
            {
                int step = total < target ? 1 : -1;
                int best = -1;
                float bestError = float.NegativeInfinity;
                for (int i = 0; i < counts.Length; i++)
                {
                    if (step < 0 ? counts[i] <= reserved[i] : shares[i] <= 0) continue;
                    float error = step * (shares[i] * capacity / 100f - counts[i]);
                    if (error <= bestError) continue;
                    best = i;
                    bestError = error;
                }
                counts[best] += step;
                total += step;
            }
            return counts;
        }

        public List<Tile> Generate(int seed, int danger, int ringCount = 10) =>
            Generate(seed, danger, ringCount, null,
                DayCycleService.GetPortalLocations().FirstOrDefault(place => place.DangerSkulls == danger));

        private List<Tile> Generate(int seed, int danger, int ringCount, List<HexBlocker[]> playable, PortalLocationDefinition place)
        {
            var random = new System.Random(seed);
            var districts = sectors.OrderBy(_ => random.Next()).ToArray();
            double rotation = random.NextDouble() * districts.Length;
            var empty = new Source { site = FieldSite.Empty };
            var cells = new List<Cell>(3 * ringCount * (ringCount + 1));
            for (int ring = 1; ring <= ringCount; ring++)
            for (int index = 0; index < 6 * ring; index++)
            {
                if (playable != null && playable[ring - 1][index] == null) continue;
                double angle = index / (double)ring + rotation + 6 + (random.NextDouble() - .5) * .7;
                cells.Add(new Cell { ring = ring, index = index, district = districts[(int)angle % 6],
                    variantRoll = random.NextDouble(), depth = (ring - 1d) / Math.Max(1, ringCount - 1), source = empty });
            }

            var inner = start.OrderBy(_ => random.Next()).ToArray();
            bool startingForest = place == null || place.LocationId == "forest";
            foreach (var cell in cells.Where(c => startingForest && c.ring == 1))
                Reserve(cell, sources.First(s => s.site == inner[cell.index]));


            var reserved = sources.Select(s => cells.Count(c => c.reserved && c.source == s)).ToArray();
            var previous = reserved;
            int selected = Mathf.Clamp(danger, 1, MaxDanger);
            for (int level = place == null ? 1 : selected; level <= selected; level++)
            {
                var shares = place == null ? SourcePercentages(seed, level) : DestinationShares(seed, level, place);
                var counts = SiteCounts(shares, cells.Count, reserved);
                var additions = new List<Source>();
                var replaceable = new Dictionary<Source, int>();
                int released = 0;
                for (int s = 0; s < sources.Length; s++)
                {
                    var source = sources[s];
                    int delta = counts[s] - previous[s];
                    if (delta < 0)
                    {
                        replaceable.Add(source, -delta);
                        released -= delta;
                    }
                    for (int n = 0; n < delta; n++) additions.Add(source);
                }
                previous = counts;
                int vacant = additions.Count - released;
                if (vacant > 0) replaceable.Add(empty, vacant);
                for (int n = 0; n < -vacant; n++) additions.Add(empty);
                // Each danger step exchanges only surplus sites. Existing rare finds keep their coordinates.
                for (int i = additions.Count - 1; i >= 0; i--)
                {
                    int draw = random.Next(i + 1);
                    var source = additions[draw];
                    additions[draw] = additions[i];
                    var cell = ChooseCell(cells, replaceable, source.site, random);
                    if (cell == null) throw new InvalidOperationException("Field expedition site quotas exceed the available hexes.");
                    replaceable[cell.source]--;
                    cell.source = source;
                }
            }

            // Keep all premium deposits outside the starter weapon's reach without changing map totals.
            bool Basic(Cell c) => c.source.site is FieldSite.Empty or FieldSite.Apples or FieldSite.Chickens or FieldSite.Timber or FieldSite.Stone;
            var outerStock = cells.Where(c => c.ring > 2 && Basic(c)).OrderBy(_ => random.Next()).ToList();
            foreach (var innerCell in cells.Where(c => startingForest && c.ring <= 2 && !Basic(c)))
            {
                if (outerStock.Count == 0) break;
                var other = outerStock[outerStock.Count - 1];
                outerStock.RemoveAt(outerStock.Count - 1);
                (innerCell.source, other.source) = (other.source, innerCell.source);
            }
            if (place != null)
                PlaceWorkshops(cells, place, empty, new System.Random(seed ^ 0x3511));
            PlaceRefugeeCamps(cells, empty, new System.Random(seed ^ 0x59A21));
            if (place != null && ringCount >= 3)
            {
                var target = FieldSite.Empty;
                if (GameFoundation.Quests.RequiredTutorialProgress.CraftPractice)
                {
                    if (startingForest) target = FieldSite.Sawmill;
                    if (place.LocationId == "ruined_city") target = FieldSite.Armory;
                }
                else if (startingForest && GameFoundation.Quests.StartingExpeditionQuests.Active("first_reconnaissance"))
                    target = FieldSite.MagicOre;
                if (target != FieldSite.Empty)
                {
                    var trainingSite = cells.Where(c => c.ring == 3 && Basic(c)).OrderBy(_ => random.Next()).FirstOrDefault()
                        ?? cells.First(c => c.ring == 3);
                    var old = cells.FirstOrDefault(c => c.ring > 3 && c.source.site == target);
                    if (old != null) old.source = trainingSite.source;
                    trainingSite.source = sources.First(s => s.site == target);
                    trainingSite.variantRoll = 1;
                }
            }
            if (place?.LocationId == "forest" && paradiseGardenPrefab != null)
            {
                var gardenRandom = new System.Random(seed ^ 0x51AD);
                if (gardenRandom.NextDouble() < paradiseGardenChance)
                {
                    var clearings = cells.Where(c => c.ring > 2 && c.source.site == FieldSite.Empty).ToList();
                    if (clearings.Count > 0)
                        clearings[gardenRandom.Next(clearings.Count)].source = new Source
                        {
                            site = FieldSite.ParadiseGarden, variants = new[] { paradiseGardenPrefab }
                        };
                }
            }
            float brokenChance = Mathf.Lerp(brokenWorkshopChance, brokenWorkshopChanceAtMax, DifficultyFraction(selected));
            var tiles = new List<Tile>(cells.Count);
            foreach (var cell in cells)
            {
                var source = cell.source;
                GameObject prefab = null;
                if (source.variants != null && source.variants.Length > 0)
                {
                    double richness = .42 * cell.variantRoll + .44 * cell.depth + .14 * (selected - 1) / (MaxDanger - 1);
                    int variant = Workshops.Contains(source.site) ? (cell.variantRoll < brokenChance ? 0 : 1)
                        : (int)(richness * source.variants.Length);
                    prefab = source.variants[Math.Min(variant, source.variants.Length - 1)];
                }
                tiles.Add(new Tile(cell.ring, cell.index, source.site, prefab));
            }
            return tiles;
        }

        private void PlaceWorkshops(List<Cell> cells, PortalLocationDefinition place, Source empty, System.Random random)
        {
            foreach (var rule in place.Workshops)
            {
                if (random.NextDouble() >= rule.chance) continue;
                var source = Array.Find(sources, entry => entry.site == rule.site);
                if (source == null) continue;
                int count = Mathf.Clamp(Mathf.RoundToInt(cells.Count * rule.mapPercent * .01f), 1, rule.maximum);
                var sites = cells.Where(c => c.ring >= rule.firstRing && !SurveyBuildings.Contains(c.source.site))
                    .OrderBy(_ => random.Next()).ToList();
                for (int i = 0; i < count && sites.Count > 0; i++)
                {
                    // Reserve a near example, with additional buildings spread through the outer rings.
                    int closest = i == 0 ? sites.Min(c => c.ring) : 0;
                    var candidates = i == 0 ? sites.Where(c => c.ring == closest) : sites;
                    var spot = candidates.OrderBy(c => c.source == empty).First();
                    spot.source = source;
                    sites.Remove(spot);
                }
            }
        }

        private static void Reserve(Cell cell, Source source)
        {
            cell.source = source;
            cell.reserved = true;
        }

        private void PlaceRefugeeCamps(List<Cell> cells, Source empty, System.Random random)
        {
            if (refugeeCampPrefab == null) return;
            var outer = cells.Where(c => c.ring >= FirstBuildingRing).ToList();
            int count = outer.Count(_ => random.NextDouble() * 100 < refugeeCampPercent);
            if (count == 0) return;
            var camp = new Source { site = FieldSite.RefugeeCamp, variants = new[] { refugeeCampPrefab } };
            var candidates = outer.Where(c => !Workshops.Contains(c.source.site)).OrderBy(_ => random.Next()).ToList();
            var bearings = new List<double>();
            while (bearings.Count < count)
            {
                bool firstMark = bearings.Count == 0;
                var spot = candidates.Where(c => (!firstMark || c.ring == FirstBuildingRing) &&
                    bearings.All(b => {
                        double gap = Math.Abs(b - (double)c.index / c.ring);
                        return Math.Min(gap, 6 - gap) >= 2;
                    })).OrderBy(c => c.source != empty).FirstOrDefault();
                if (spot == null) break;
                // Prefer empty ground and preserve a displaced deposit whenever a free hex is available.
                if (spot.source != empty)
                {
                    var spare = candidates.FirstOrDefault(c => c.source == empty);
                    if (spare != null) spare.source = spot.source;
                }
                spot.source = camp;
                bearings.Add((double)spot.index / spot.ring);
                candidates.Remove(spot);
            }
        }

        private Cell ChooseCell(List<Cell> cells, Dictionary<Source, int> replaceable, FieldSite site, System.Random random)
        {
            bool common = site is FieldSite.Apples or FieldSite.Chickens or FieldSite.Timber or FieldSite.Stone;
            double total = 0;
            Cell chosen = null;
            foreach (var cell in cells)
            {
                if (cell.reserved || replaceable.GetValueOrDefault(cell.source) <= 0) continue;
                double weight = common ? 2 - cell.depth : .4 + 1.6 * cell.depth;
                if (site == cell.district) weight *= districtWeight;
                total += weight;
                if (random.NextDouble() * total < weight) chosen = cell;
            }
            return chosen;
        }

        public void Populate(HexMapGenerator grid,HexBlocker[] hexes,int seed,int danger)
        {
            var rings = Enumerable.Range(1, grid.rings.Count).Select(i => grid.OrderedRingHexes(hexes, i)).ToList();
            while (rings.Count > 0 && !rings[rings.Count - 1].Any(h => h != null))
                rings.RemoveAt(rings.Count - 1);
            var place = DayCycleService.GetPortalLocation(DayCycleService.CurrentPortalLocationId);
            var tiles = Generate(seed, danger, rings.Count, rings, place);
            foreach(var tile in tiles)
            {
                var hex=rings[tile.Ring-1][tile.Index];
                if(hex==null)continue;
                var dangerSource = tile.Prefab!=null ? tile.Prefab.GetComponentInChildren<DangerSource>(true) : null;
                hex.AssignContent(tile.Prefab,dangerSource!=null ? dangerSource.dangerLevel : 0,false);
                hex.HasAbandonedCart=tile.Site==FieldSite.Carts;
                hex.FieldSite=tile.Site;
                hex.FieldDanger=danger;
            }
            Reconnaissance.MarkField(rings);
        }
    }
}
