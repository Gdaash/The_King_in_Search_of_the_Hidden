using UnityEngine;

public class ResourceItem : MonoBehaviour
{
    public bool IsIlluminated => Warehouse.Instance?.LightsStartingHex(transform.position) == true ||
        LogisticFlag.Illuminates(transform.position);
    internal bool IsRecoverableCart { get; private set; }
    internal ResourceType CartCargo { get; private set; }
    public GameFoundation.Base.EquipmentItem Equipment { get; internal set; }
    internal bool FromScoutedHex { get; set; }
    internal static void DropScoutedResource(ResourceType resource, Vector3 position, UnityEngine.SceneManagement.Scene scene)
    {
        if (ResourceCatalog.IsFoodGroup(resource)) resource = ResourceCatalog.Find("Apple");
        if (resource.Id == "Cart") { DropCart(resource, position, scene); return; }
        var drop = new GameObject("Scouted resource", typeof(SpriteRenderer));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(drop, scene);
        drop.transform.position = position;
        drop.tag = "Resource";
        var visual = drop.GetComponent<SpriteRenderer>();
        visual.sprite = resource.groundSprite != null ? resource.groundSprite : resource.resourceIcon;
        visual.sortingOrder = 2;
        var item = drop.AddComponent<ResourceItem>();
        item.type = resource;
        item.FromScoutedHex = true;
        item.carrySprite = resource.defaultCarrySprite;
    }
    internal static void DropCart(ResourceType cart, Vector3 position, UnityEngine.SceneManagement.Scene scene,
        ResourceType cargo = null, int sortingOrder = 2)
    {
        var drop = new GameObject("Dropped cart", typeof(SpriteRenderer));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(drop, scene);
        drop.transform.position = position;
        var visual = drop.GetComponent<SpriteRenderer>();
        visual.sprite = cart.groundSprite != null ? cart.groundSprite : cart.resourceIcon;
        visual.sortingOrder = sortingOrder;
        var item = drop.AddComponent<ResourceItem>();
        item.type = cart;
        item.IsRecoverableCart = true;
        item.CartCargo = cargo;
        if (cargo != null && cargo.defaultCarrySprite != null)
        {
            var load = new GameObject("Cart cargo", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            load.transform.SetParent(drop.transform, false);
            load.transform.localPosition = new Vector3(.09375f, .1875f, 0f);
            load.sprite = cargo.defaultCarrySprite;
            load.sortingOrder = visual.sortingOrder + 1;
        }
    }

    public ResourceType type;
    public Sprite carrySprite;
    public float weight = 0.2f;

    private void Awake()
    {
        if (type == null) return;
        if (type.groundSprite != null && TryGetComponent<SpriteRenderer>(out var visual))
            visual.sprite = type.groundSprite;
        if (type.defaultCarrySprite != null) carrySprite = type.defaultCarrySprite;
    }

    [HideInInspector] public bool isReserved = false; // Кем-то уже выбран как цель

    private void OnDisable()
    {
        // Если ресурс исчезает (удален или выключен) и он был забронирован
        if (isReserved)
        {
            NotifySystemAboutLoss();
        }
    }

    private void NotifySystemAboutLoss()
    {
        // Ищем всех носильщиков в сцене
        Porter[] allPorters = Object.FindObjectsByType<Porter>(FindObjectsSortMode.None);
        foreach (var p in allPorters)
        {
            // Если носильщик направлялся именно к этому ресурсу
            // (Важно: у носильщика _currentTarget меняется на здание ТОЛЬКО после поднятия ресурса)
            if (p.GetTarget() == this.transform && !p.IsCarryingResource())
            {
                p.ResetTask();
            }
        }
        isReserved = false;
    }
}
