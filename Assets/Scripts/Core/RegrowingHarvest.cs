using UnityEngine;
using UnityEngine.Serialization;

public class RegrowingHarvest : ResourceRequester
{
    [SerializeField, FormerlySerializedAs("silkWeb")] private ResourceType workerCargo;
    [SerializeField, FormerlySerializedAs("web")] private SpriteRenderer ripeVisual;
    [SerializeField] private AutoProgressBar regrowthBar;
    [SerializeField, Min(.1f)] private float regrowthSeconds = 10f;
    private float darknessRemaining;

    public override bool ProducesResource(ResourceType resource) =>
        resource != null && (resource == workerCargo || base.ProducesResource(resource));

    internal bool CanRegrowInDarkness => IsStorageFull() &&
        Warehouse.Instance?.LightsStartingHex(WorkerPosition) != true &&
        !LogisticFlag.Illuminates(WorkerPosition) &&
        !GameFoundation.MetaProgression.WorldMilitaryLightRules.BlocksWork(WorkerPosition);

    public override bool IsStorageFull() => darknessRemaining > 0f;

    public override void FinishProcessing()
    {
        if (IsStorageFull() || !CrystalResourcesReady || WorldHexFog.BlocksWork(WorkerPosition)) return;
        if (Warehouse.Instance?.SendHumanHomeFrom(WorkerPosition, cargo: workerCargo) != true) return;
        darknessRemaining = regrowthSeconds;
        ripeVisual.enabled = false;
        regrowthBar.SetProgress(0f);
        regrowthBar.Show();
        base.FinishProcessing();
        OnHarvestComplete();
    }

    protected virtual void OnHarvestComplete() { }

    protected override void Update()
    {
        if (CanRegrowInDarkness)
        {
            darknessRemaining = Mathf.Max(0f, darknessRemaining - Time.unscaledDeltaTime * GameSpeedControls.SimulationSpeed);
            regrowthBar.SetProgress(1f - darknessRemaining / regrowthSeconds);
            if (IsStorageFull()) regrowthBar.Show();
            else ripeVisual.enabled = true;
        }
        base.Update();
    }
}
