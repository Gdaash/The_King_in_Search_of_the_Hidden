using UnityEngine;

public sealed class SpiderForest : ResourceRequester
{
    [SerializeField] private ResourceType silkWeb;
    [SerializeField] private SpriteRenderer web;
    [SerializeField] private AutoProgressBar regrowthBar;
    [SerializeField, Min(.1f)] private float regrowthSeconds = 10f;
    private float darknessRemaining;
    public override bool ProducesResource(ResourceType resource) => resource != null &&
        (resource == silkWeb || base.ProducesResource(resource));
    internal bool CanRegrowInDarkness => IsStorageFull() && Warehouse.Instance?.LightsStartingHex(WorkerPosition) != true &&
        !LogisticFlag.Illuminates(WorkerPosition) &&
        !GameFoundation.MetaProgression.WorldMilitaryLightRules.BlocksWork(WorkerPosition);

    public override bool IsStorageFull() => darknessRemaining > 0f;

    public override void FinishProcessing()
    {
        if (IsStorageFull() || !CrystalResourcesReady || WorldHexFog.BlocksWork(WorkerPosition)) return;
        var warehouse = Warehouse.Instance;
        if (warehouse == null || !warehouse.SendHumanHomeFrom(WorkerPosition, cargo: silkWeb)) return;
        darknessRemaining = regrowthSeconds;
        web.enabled = false;
        regrowthBar.SetProgress(0f);
        regrowthBar.Show();
        base.FinishProcessing();
        FindAnyObjectByType<GameFoundation.MetaProgression.FirstRunLightTutorial>()?.QueueSilkLesson(this);
    }

    protected override void Update()
    {
        if (CanRegrowInDarkness)
        {
            darknessRemaining = Mathf.Max(0f, darknessRemaining - Time.unscaledDeltaTime * GameSpeedControls.SimulationSpeed);
            regrowthBar.SetProgress(1f - darknessRemaining / regrowthSeconds);
            if (IsStorageFull()) regrowthBar.Show();
            else web.enabled = true;
        }
        base.Update();
    }
}
