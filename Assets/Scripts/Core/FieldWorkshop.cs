using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.MetaProgression;
using TMPro;
using UnityEngine;

public sealed class FieldWorkshop : MonoBehaviour
{
    public FieldSite kind;
    public ResourceRequester production;
    public TimerController timer;
    [SerializeField] private FieldWorkshop recipeSource;
    [SerializeField] private List<EntityBalanceSettings.Recipe> recipes = new();
    public IEnumerable<EntityBalanceSettings.Recipe> Recipes => recipeSource != null ? recipeSource.recipes : recipes;
    public bool Ready => production != null && production.gameObject.activeInHierarchy;
    internal EntityBalanceSettings.Recipe Current { get; private set; }
    internal int Remaining { get; private set; }
    internal bool Teaching => (kind == FieldSite.Armory || kind == FieldSite.Sawmill) && GameFoundation.Quests.RequiredTutorialProgress.CraftPractice;
    private EntityBalanceSettings.Recipe next;
    private int nextCount, nextCrystals;
    public int Crystals { get; private set; }
    private HexMagnet tile;
    private TextMeshPro marker;
    internal bool CanReplaceUnstartedOrder => !production.IsProcessing && production.requirements.All(r=>
        r.resourceType.isHumanResource || r.currentAmount==0 && r.reservedAmount==0);
    internal bool HasQueuedOrder => next!=null;
    private static readonly HashSet<FieldWorkshop> active = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => active.Clear();
    private void Awake()
    {
        production.PrepareFieldWorkshop();
        tile=production.GetDropHex();
        production.OnActionExecuted.AddListener(Finished);
        marker = new GameObject("Recipe question").AddComponent<TextMeshPro>();
        marker.transform.SetParent(transform,false);
        var artwork = production.transform.Find("Artwork").GetComponent<SpriteRenderer>();
        float roof = artwork.sprite.vertices.Max(vertex => vertex.y);
        Vector3 roofPosition = transform.InverseTransformPoint(artwork.transform.TransformPoint(0, roof, 0));
        marker.transform.localPosition = new Vector3(0, roofPosition.y + .32f, 0);
        marker.font=Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
        marker.text="?";marker.fontSize=6;marker.color=new Color32(255,220,124,255);
        marker.alignment=TextAlignmentOptions.Center;
        marker.renderer.sortingLayerID=production.GetComponent<SpriteRenderer>().sortingLayerID;
        marker.renderer.sortingOrder=100;
    }
    private void OnEnable()=>active.Add(this);
    private void OnDisable()=>active.Remove(this);
    private void Update()
    {
        bool visible=Ready && !WorldHexFog.BlocksWork(transform.position);
        marker.enabled=visible && Current==null;
        if(visible && Current==null && production.ResidentHumanCount>0 && Warehouse.Instance!=null)
            production.SendHumansHome(ResourceCatalog.Find("Human"),Warehouse.Instance);
    }
    internal static FieldWorkshop At(Vector2 point)
    {
        foreach(var shop in active)
            if(shop.Ready && (shop.tile!=null?shop.tile.IsPointOverMagnet(point):((Vector2)shop.transform.position-point).sqrMagnitude<1.6f) && !WorldHexFog.BlocksWork(shop.transform.position)) return shop;
        return null;
    }
    public void Order(EntityBalanceSettings.Recipe recipe,int cycles) => Order(recipe, cycles, 0);
    public void Order(EntityBalanceSettings.Recipe recipe,int cycles,int crystals)
    {
        if(!Ready || recipe?.input==null || recipe.output==null || !Recipes.Contains(recipe) || cycles==0 || cycles < -1)return;
        crystals = EquipmentItem.Supported(recipe.output.Id) ? Mathf.Clamp(crystals,0,10) : 0;
        if (crystals > 0 && PortalTowerProgression.Instance?.ExperienceCrystalResource == null) return;
        if(Current!=null && !CanReplaceUnstartedOrder)
        {
            next=recipe;
            nextCount=cycles;
            nextCrystals=crystals;
            Remaining=1;
            production.SetOrderCycles(Remaining);
            return;
        }
        next=null;
        Begin(recipe,cycles,crystals);
    }
    internal void StopAfterCycle()
    {
        next=null;
        if(Current==null)return;
        if(!CanReplaceUnstartedOrder){Remaining=1;
            production.SetOrderCycles(Remaining);return;}
        Current=null;
        Remaining=0;
        production.SetOrderCycles(0);
        production.enabled=false;
        production.UpdateIndicator();
    }
    private void Begin(EntityBalanceSettings.Recipe recipe,int cycles,int crystals)
    {
        Current=recipe;Remaining=cycles;
        Crystals=crystals;
        production.ConfigureFieldRecipe(recipe,crystals);
        production.SetOrderCycles(cycles);
        timer.SetRecipeDuration(recipe.seconds);
        production.enabled=true;
        FindAnyObjectByType<WorldFlashlightAvailability>()?.StartWorkshopUnderLight(this);
        OrderManager.Instance?.ForceUpdateOrders();
    }
    private void Finished()
    {
        if(Current==null)return;
        if (Teaching && Current.id == "Spear")
            GameFoundation.Quests.RequiredTutorialProgress.RecordFieldSpear();
        if(Remaining>0)Remaining--;
        production.SetOrderCycles(Remaining);
        if(Remaining!=0)return;
        production.ReleaseWorkshopInputs();
        Current=null;production.enabled=false;
        if(next!=null){var recipe=next;next=null;Begin(recipe,nextCount,nextCrystals);}

    }
}
