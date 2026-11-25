using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;

[DefaultExecutionOrder(-100)]
public class HexManager : MonoBehaviour
{
    [System.Serializable]
    public class HexPrefabData
    {
        public string contentID; 
        public GameObject prefab;
        public bool isMandatory; 
        public bool autoUnlockHex; 
        public bool startLocked;
        [Min(1)] public int count = 1;
    }

    [System.Serializable]
    public class HexGroupSettings
    {
        public int groupID;
        public List<HexPrefabData> prefabsForGroup;
    }

    [Header("Глобальные настройки")]
    [SerializeField] private GlobalStats globalHexStats;
    public GlobalStats Stats => globalHexStats;

    [Header("Настройки групп префабов")]
    [SerializeField] private List<HexGroupSettings> groups;
    [SerializeField] private HexDifficultyTable difficultyTable;
    public IReadOnlyList<HexGroupSettings> ConfiguredGroups => groups;
    public HexDifficultyTable DifficultyTable => difficultyTable;

#if UNITY_EDITOR
    public void ReplaceConfiguredGroups(List<HexGroupSettings> value)
    {
        groups = value ?? new List<HexGroupSettings>();
    }
#endif

    [Header("Настройки анимации появления (бамп)")]
    [SerializeField] private float bumpScaleUp = 1.1f;
    [SerializeField] private float bumpScaleDown = 0.95f;
    [SerializeField] private float bumpDurationPerPhase = 0.12f;

    private void Awake()
    {
        if (globalHexStats != null) 
        {
            globalHexStats.LoadStats();
        }
        AssignHexContents();
    }

    private void Start() { }

    private void AssignHexContents()
    {
        int difficulty = GameFoundation.MetaProgression.DayCycleService.CurrentPortalDifficulty;
        if (gameObject.scene.name == "World" && GameFoundation.MetaProgression.FieldExpedition.Settings is { } field)
        {
            var grid = FindAnyObjectByType<HexMapGenerator>();
            foreach(Transform root in grid.transform)
                if(root.name.StartsWith("Ring") && int.TryParse(root.name.Substring(4).Split('_')[0],out int ring) && ring>GameFoundation.MetaProgression.FieldExpedition.Rings)
                    root.gameObject.SetActive(false);
            field.Populate(grid, grid.GetComponentsInChildren<HexBlocker>(), GameFoundation.MetaProgression.FieldExpedition.Seed, difficulty);
            return;
        }
        bool forest = gameObject.scene.name == "World" &&
            GameFoundation.MetaProgression.DayCycleService.CurrentPortalLocationId == "forest";
        IReadOnlyList<HexGroupSettings> activeGroups = groups;
        if (gameObject.scene.name == "World" && difficultyTable != null && difficultyTable.TryGetExactGroups(difficulty, out var configuredGroups))
            activeGroups = configuredGroups;
        HexBlocker[] allHexes = Object.FindObjectsByType<HexBlocker>(FindObjectsSortMode.None);
        var groupedHexes = allHexes.GroupBy(h => h.groupID);

        foreach (var group in groupedHexes)
        {
            int currentID = group.Key;
            List<HexBlocker> hexesInGroup = group.ToList();
            HexGroupSettings settings = activeGroups.FirstOrDefault(g => g.groupID == currentID);
            
            if (settings != null && settings.prefabsForGroup.Count > 0)
            {
                var entries = settings.prefabsForGroup;
                if (forest && currentID == 2)
                    entries = entries.Where(entry => entry.contentID != "magic_ore_mine").ToList();
                List<HexPrefabData> spawnPool = PrepareSpawnPool(entries, hexesInGroup.Count);
                ShuffleList(hexesInGroup);

                for (int i = 0; i < hexesInGroup.Count; i++)
                {
                    if (i >= spawnPool.Count) break;

                    HexPrefabData selectedData = spawnPool[i];
                    GameObject chosenPrefab = selectedData.prefab;

                    int dangerLevel = 0;
                    if (chosenPrefab != null)
                    {
                        DangerSource dangerSourceRoot = chosenPrefab.GetComponent<DangerSource>();
                        DangerSource dangerSourceChild = chosenPrefab.GetComponentInChildren<DangerSource>(true);
                        
                        if (dangerSourceRoot != null)
                        {
                            dangerLevel = dangerSourceRoot.dangerLevel;
                        }
                        else if (dangerSourceChild != null)
                        {
                            dangerLevel = dangerSourceChild.dangerLevel;
                        }
                    }

                    hexesInGroup[i].AssignContent(chosenPrefab, dangerLevel, selectedData.autoUnlockHex);
                }
            }
        }
        if (forest)
        {
            if (Random.value < (GameFoundation.Base.EntityBalance.Spawn?.forestSecondRingOreChance ?? .3f)) EnsureForestOre(allHexes, activeGroups, GameFoundation.Base.EntityBalance.Spawn?.forestChanceRing ?? 2);
            EnsureForestOre(allHexes, activeGroups, GameFoundation.Base.EntityBalance.Spawn?.forestGuaranteedOreRing ?? 3);
        }
        if (gameObject.scene.name == "World" && GameFoundation.MetaProgression.DayCycleService.CurrentPortalLocationId == "steppes")
        {
            int cartCount = allHexes.Count(_ => Random.value < (GameFoundation.Base.EntityBalance.Spawn?.steppeCartHexChance ?? .25f));
            var empty = allHexes.Where(hex => hex.prefabToSpawn == null).ToList();
            ShuffleList(empty);
            for (int i = 0; i < Mathf.Min(cartCount, empty.Count); i++)
                empty[i].HasAbandonedCart = true;
        }
        if (gameObject.scene.name == "World")
            GameFoundation.MetaProgression.Reconnaissance.Mark(allHexes, activeGroups);
    }

    public static bool IsMagicOreContent(GameObject prefab)
    {
        if (prefab == null) return false;
        var ore = Resources.Load<ResourceType>("ResourceTypes/MagicOre");
        if (ore == null) return false;
        return prefab.GetComponentsInChildren<ResourceRequester>(true).Any(requester => requester.ProducesResource(ore));
    }

    private static void EnsureForestOre(HexBlocker[] hexes, IReadOnlyList<HexGroupSettings> activeGroups, int ring)
    {
        var candidates = hexes.Where(hex => hex.GetComponentInParent<HexMapGenerator>() is HexMapGenerator generator &&
            generator.IsRingHex(hex.transform, ring)).ToList();
        if (candidates.Any(hex => IsMagicOreContent(hex.prefabToSpawn))) return;
        candidates.RemoveAll(hex => hex.WillAutoUnlock || hex.prefabToSpawn != null &&
            hex.prefabToSpawn.GetComponentInChildren<SpiderForest>() != null);
        var ore = activeGroups.SelectMany(group => group.prefabsForGroup)
            .FirstOrDefault(data => IsMagicOreContent(data.prefab));
        if (ore == null || candidates.Count == 0)
        {
            Debug.LogError($"[HexManager] Cannot guarantee magical ore: missing ore prefab or ring {ring}.");
            return;
        }
        var target = candidates.OrderBy(hex => hex.prefabToSpawn != null).ThenBy(_ => Random.value).First();
        var danger = ore.prefab.GetComponentInChildren<DangerSource>(true);
        target.AssignContent(ore.prefab, danger != null ? danger.dangerLevel : 0, false);
    }

    public void PlayBumpAnimation(GameObject spawnedObject)
    {
        if (spawnedObject == null) return;

        Transform tr = spawnedObject.transform;
        DOTween.Kill(tr);

        Vector3 baseScale = tr.localScale;
        Sequence seq = DOTween.Sequence();
        
        seq.Append(tr.DOScale(baseScale * bumpScaleUp, bumpDurationPerPhase).SetEase(Ease.OutQuad));
        seq.Append(tr.DOScale(baseScale * bumpScaleDown, bumpDurationPerPhase).SetEase(Ease.InOutQuad));
        seq.Append(tr.DOScale(baseScale, bumpDurationPerPhase).SetEase(Ease.OutQuad));
    }

    private List<HexPrefabData> PrepareSpawnPool(List<HexPrefabData> dataList, int hexCount)
    {
        List<HexPrefabData> pool = new List<HexPrefabData>();

        var allowedData = dataList.Where(d => 
        {
            if (d.startLocked)
            {
                return globalHexStats != null && globalHexStats.unlockedHexContentIDs.Contains(d.contentID);
            }
            return true;
        }).SelectMany(data => Enumerable.Repeat(data, Mathf.Max(1, data.count))).ToList();

        var mandatory = allowedData.Where(d => d.isMandatory).ToList();
        pool.AddRange(mandatory);

        var optional = allowedData.Where(d => !d.isMandatory).ToList();
        ShuffleList(optional);

        int remainingSlots = hexCount - pool.Count;
        for (int i = 0; i < remainingSlots && i < optional.Count; i++)
        {
            pool.Add(optional[i]);
        }

        return pool;
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int rnd = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[rnd];
            list[rnd] = temp;
        }
    }
}
