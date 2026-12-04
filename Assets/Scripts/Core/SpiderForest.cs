public sealed class SpiderForest : RegrowingHarvest
{
    protected override void OnHarvestComplete()
    {
        FindAnyObjectByType<GameFoundation.MetaProgression.FirstRunLightTutorial>()?.QueueSilkLesson(this);
    }
}
