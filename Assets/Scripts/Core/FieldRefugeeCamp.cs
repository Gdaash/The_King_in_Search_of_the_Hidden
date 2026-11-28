using UnityEngine;

[RequireComponent(typeof(ResourceWorkforce))]
public sealed class FieldRefugeeCamp : ResourceRequester
{
    [SerializeField, Min(1)] private int minimumRefugees = 1;
    [SerializeField, Min(1)] private int maximumRefugees = 3;
    [SerializeField] private TimerController rescueTimer;
    public int Remaining { get; private set; }

    protected override void Awake()
    {
        Remaining = Random.Range(minimumRefugees, Mathf.Max(minimumRefugees, maximumRefugees) + 1);
        base.Awake();
        rescueTimer.BindCrystalOwner(this);
        SetCrystalFlag(null);
    }

    public override bool IsStorageFull() => Remaining == 0;

    public override void FinishProcessing()
    {
        if (!IsProcessing || Remaining == 0 || !CrystalResourcesReady ||
            !HasLogisticFlag() || WorldHexFog.BlocksWork(WorkerPosition)) return;
        var warehouse = Warehouse.Instance;
        var stock = GlobalResourceManager.Instance;
        if (warehouse == null || stock == null || SendHumansHome(warehouse.HumanResource, warehouse) == 0) return;

        // The rescuer is already in the population. The new resident is counted as away until arrival.
        if (warehouse.SendHumanHomeFrom(WorkerPosition + Vector3.right * .3f))
        {
            Remaining--;
            stock.AddResource(warehouse.HumanResource, 1);
        }
        base.FinishProcessing();
        if (Remaining == 0) Destroy(gameObject);
    }
}
