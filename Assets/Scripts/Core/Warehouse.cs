using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class Warehouse : MonoBehaviour
{
    public static event System.Action<ResourceType> ResourceDeposited;
    public static Warehouse Instance { get; private set; }
    public static List<Warehouse> AllWarehouses = new List<Warehouse>();

    [Header("Настройки склада")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Material portalTravellerMaterial;
    public float checkRadius = 2f;
    [SerializeField] private GameObject humanPrefab;
    [SerializeField] private ResourceType humanResourceType;
    [SerializeField] private ResourceType cartResourceType;
    
    [Header("Префаб носильщика")]
    [Tooltip("Префаб носильщика (Porter), который будет спауниться за 1 человека")]
    [SerializeField] private GameObject porterPrefab;

    private Collider2D _myCollider;
    private List<HumanUnit> _humansInside = new List<HumanUnit>();

    private void Awake()
    {
        if (Instance == null) Instance = this;
        _myCollider = GetComponent<Collider2D>();
        if (spawnPoint == null) spawnPoint = transform;
    }

    private void OnEnable()
    {
        if (!AllWarehouses.Contains(this)) AllWarehouses.Add(this);
    }

    private void OnDisable()
    {
        AllWarehouses.Remove(this);
        if (Instance == this) Instance = null;
    }

    private HexMapGenerator map;
    internal bool LightsStartingHex(Vector2 point)
    {
        if (map == null) map = FindFirstObjectByType<HexMapGenerator>();
        return map != null && map.gameObject.scene == gameObject.scene && map.ContainsStartingHex(point);
    }

    public Vector3 GetSpawnPoint() => spawnPoint != null ? spawnPoint.position : transform.position;
    public Transform GetSpawnPointTransform() => spawnPoint != null ? spawnPoint : transform;

    public GameObject SpawnTraveller(GameObject prefab)
    {
        var unit = CreateTraveller(prefab, GetSpawnPoint());
        PortalUnitPassage.Play(unit, GetSpawnPointTransform(), portalTravellerMaterial, false);
        return unit;
    }

    internal void ShowPortalEntry(GameObject unit) =>
        PortalUnitPassage.Play(unit, GetSpawnPointTransform(), portalTravellerMaterial, true);

    private GameObject CreateTraveller(GameObject prefab, Vector3 position)
    {
        var unit = Instantiate(prefab, position, Quaternion.identity);
        PortalDoorwayDepth.Bind(unit, GetSpawnPointTransform());
        return unit;
    }

    public HumanUnit SpawnHumanForJob(ResourceRequester job, ResourceType resourceType, bool shouldReserve = true)
    {
        if (humanPrefab == null || resourceType == null || GlobalResourceManager.Instance == null) return null;
        if (GlobalResourceManager.Instance.GetResourceAmount(resourceType) <= 0) return null;

        GameObject humanObj = SpawnTraveller(humanPrefab);
        HumanUnit human = humanObj.GetComponent<HumanUnit>();
        if (human != null) human.AssignTask(job, shouldReserve);
        return human;
    }

    internal bool DispatchCartRecovery(ResourceItem cart)
    {
        if (cart == null || !cart.IsRecoverableCart || cart.isReserved || cart.gameObject.scene != gameObject.scene ||
            humanPrefab == null || porterPrefab == null || !porterPrefab.TryGetComponent<Porter>(out _) ||
            OrderManager.CountHumansAtPortal(humanResourceType) < 1) return false;
        var worker = SpawnTraveller(humanPrefab);
        if (!worker.TryGetComponent<HumanUnit>(out var human))
        {
            Destroy(worker);
            return false;
        }
        human.RecoverCart(cart);
        return true;
    }

    internal bool TryRecoverCart(HumanUnit human, ResourceItem cart)
    {
        if (human == null || cart == null || !cart.IsRecoverableCart || !cart.isReserved ||
            !cart.gameObject.activeInHierarchy || porterPrefab == null) return false;
        var porterObject = CreateTraveller(porterPrefab, human.transform.position);
        if (!porterObject.TryGetComponent<Porter>(out var porter))
        {
            Destroy(porterObject);
            return false;
        }
        if (human.TryGetComponent<Health>(out var health) && porter.TryGetComponent<Health>(out var porterHealth))
            porterHealth.SetNormalizedHealth(health.NormalizedHealth);
        porter.InitializeCart(cart.type);
        porter.ReturnRecoveredCart(cart.CartCargo);
        cart.gameObject.SetActive(false);
        human.gameObject.SetActive(false);
        Destroy(cart.gameObject);
        Destroy(human.gameObject);
        return true;
    }

    public void ReturnHuman(HumanUnit human)
    {
        if (human == null) return;
        if (!human.TryCompletePortalReturn()) return;
        ShowPortalEntry(human.gameObject);
        if (human.PortalCargo != null) DepositResource(human.PortalCargo);
    }

    public Sprite HumanSprite => humanPrefab != null ? humanPrefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite : null;
    public ResourceType HumanResource => humanResourceType;
    public bool SendHumanHomeFrom(Vector3 position, float healthFraction = 1f, ResourceType cargo = null)
    {
        if (humanPrefab == null) return false;
        GameObject humanObject = CreateTraveller(humanPrefab, position);
        if (humanObject.TryGetComponent(out HumanUnit human))
        {
            human.PortalCargo = cargo;
            human.ReturnToPortal();
            human.GetComponent<Health>()?.SetNormalizedHealth(healthFraction);
            return true;
        }
        Destroy(humanObject);
        return false;
    }

    public bool CanSpawnPorter()
    {
        if (GlobalResourceManager.Instance == null || humanResourceType == null || cartResourceType == null || porterPrefab == null || porterPrefab.GetComponent<Porter>() == null) return false;

        return OrderManager.CountHumansAtPortal(humanResourceType) >= 1
            && GlobalResourceManager.Instance.GetResourceAmount(cartResourceType) >= 1;
    }

    public Porter SpawnPorter()
    {
        if (!CanSpawnPorter()) return null;
        using var notification = GameFoundation.UI.GameNotifications.BeginTransfer(humanResourceType, cartResourceType);
        
        if (!GlobalResourceManager.Instance.TrySpendResource(cartResourceType, 1))
            return null;

        GameObject porterObj = SpawnTraveller(porterPrefab);
        var porter = porterObj.GetComponent<Porter>();
        porter.InitializeCart(cartResourceType);
        return porter;
    }

    /// <summary>
    /// Носильщик возвращает телегу в хранилище; сам носильщик остаётся в общем населении.
    /// </summary>
    public void DespawnPorter(Porter porter)
    {
        if (porter == null || cartResourceType == null || GlobalResourceManager.Instance == null) return;
        if (!porter.TryCompletePortalReturn()) return;
        ShowPortalEntry(porter.gameObject);
        if (porter.RecoveredCart && gameObject.scene.name == "World")
            GameFoundation.MetaProgression.ExpeditionContracts.Record("cart");
        porter.gameObject.SetActive(false);
        using (GameFoundation.UI.GameNotifications.BeginTransfer(humanResourceType, cartResourceType))
            GlobalResourceManager.Instance.AddResource(cartResourceType, 1);
        if (porter.RecoveredCargo != null) DepositResource(porter.RecoveredCargo);
        
        Debug.Log("[Warehouse] Носильщик вернул телегу в запас.");
        
        // Уничтожаем носильщика
        Destroy(porter.gameObject);
    }

    /// <summary>Commit returned carts before closing a run, and prevent late refunds for abandoned carts.</summary>
    public static void SettlePorterCarts()
    {
        foreach (var porter in Object.FindObjectsByType<Porter>())
        {
            if (!porter.OwnsCart) continue;
            if (OrderManager.IsPorterAwayFromPortal(porter)) porter.ForfeitCart();
            else
            {
                var warehouse = AllWarehouses.FirstOrDefault(w => w != null && w.gameObject.scene == porter.gameObject.scene);
                if (warehouse != null) warehouse.DespawnPorter(porter);
                else porter.ForfeitCart();
            }
        }
    }

    internal static bool IsWellWater(ResourceType resource) => resource != null && resource.Id == "Water";

    public void DepositResource(ResourceType type, ResourceItem item = null)
    {
        if (IsWellWater(type)) return;
        var tower = GameFoundation.MetaProgression.PortalTowerProgression.Instance;
        if (tower != null && tower.TryDeliverCrystal(type, transform.position)) return;
        if (type != null && type.Id == "CrystalDust")
        {
            GameFoundation.MetaProgression.WeaponRingDiagram.AddDust(1);
            GameFoundation.Saves.SaveSlotPrefs.Save();
            ResourceDeposited?.Invoke(type);
            return;
        }
        if (GlobalResourceManager.Instance != null && type != null)
        {
            GlobalResourceManager.Instance.AddResource(type, 1, item?.Equipment);
            if (gameObject.scene.name == "World")
            {
                GameFoundation.MetaProgression.ExpeditionContracts.Record("deliver", type.Id);
                if (item != null && item.FromScoutedHex)
                    GameFoundation.MetaProgression.ExpeditionContracts.Record("scout", type.Id);
            }
            if (item != null && item.FromScoutedHex && type.Id == "MagicOre" && gameObject.scene.name == "World")
                GameFoundation.Quests.StartingExpeditionQuests.Record(GameFoundation.Quests.StartingExpeditionQuests.ReconOreKey);
            ResourceDeposited?.Invoke(type);
        }
    }

    public Dictionary<ResourceType, int> GetInventoryData()
    {
        return GlobalResourceManager.Instance != null ? GlobalResourceManager.Instance.GetAllResourcesData() : new Dictionary<ResourceType, int>();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent<HumanUnit>(out var human) && !_humansInside.Contains(human))
            _humansInside.Add(human);
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.TryGetComponent<HumanUnit>(out var human))
            _humansInside.Remove(human);
    }
}
