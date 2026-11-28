using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameFoundation.MetaProgression
{
    public sealed class RunSceneRouter : MonoBehaviour
    {
        [SerializeField] private string baseScene = "Base";
        [SerializeField] private string runScene = "World";
        public bool CanEnterRun => PortalCloudTransition.CanLoad(runScene);
        public void EnterRun()
        {
            if (!CanEnterRun) return;
            GameFoundation.Saves.SaveSlotPrefs.BeginRunCheckpoint();
            GameFoundation.Quests.RequiredTutorialProgress.BeginRun();
            ExpeditionTasks.Begin();
            DayResourceLedger.BeginRun();
            PortalCloudTransition.Load(runScene);
        }
        public void ReturnToBase()
        {
            if (!PortalCloudTransition.CanLoad(baseScene)) return;
            var military = FindAnyObjectByType<WorldMilitaryDeploymentController>();
            if (military != null) military.FinalizeSurvivors();
            Warehouse.SettlePorterCarts();
            GameFoundation.Quests.RequiredTutorialProgress.ReturnRun();
            ExpeditionTasks.Settle();
            ExpeditionContracts.Settle();
            DayResourceLedger.EndRun(battleDeaths: WorldCasualties.PeopleKilled); DayCycleService.Instance?.CompleteProductionDay(); GameFoundation.Saves.SaveSlotPrefs.CompleteRunCheckpoint(); PortalCloudTransition.Load(baseScene);
        }
    }
}
