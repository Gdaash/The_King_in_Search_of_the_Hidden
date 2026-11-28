using GameFoundation.MetaProgression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class ForestForagingView : MonoBehaviour
    {
        public ForestForagingSettings settings;
        public GameObject block, offer, results, timer;
        public Button send;
        [SerializeField] private TMP_Text risk, clock, outcome, foodAmount;
        private bool wasPending;

        private void OnEnable()
        {
            send.onClick.AddListener(Send);
            Refresh();
        }
        private void OnDisable() => send.onClick.RemoveListener(Send);
        private void Update()
        {
            bool pending = ForestForagingService.IsPending;
            if (pending != wasPending) Refresh();
            if (pending) clock.text = string.Format(NextDayEconomyView.Text("forest.time"), Mathf.CeilToInt(ForestForagingService.Remaining));
        }
        public void Send()
        {
            if (ForestForagingService.TryStart(settings)) Refresh();
        }
        public void Refresh() => NextDayEconomyView.Refresh(gameObject);

        internal void Show(DayCycleService.FoodForecast night)
        {
            bool used = ForestForagingService.UsedToday;
            wasPending = ForestForagingService.IsPending;
            offer.SetActive(!used);
            timer.SetActive(wasPending);
            results.SetActive(used && !wasPending);
            send.interactable = !used && night.Starving > 0;
            risk.text = string.Format(NextDayEconomyView.Text("forest.risk"), Mathf.RoundToInt(100f * (1f - settings.survivalChance)));
            if (used && !wasPending)
            {
                var trip = ForestForagingService.Current;
                outcome.text = string.Format(NextDayEconomyView.Text("forest.result"), trip.survived, trip.dead);
                foodAmount.text = "+" + trip.food;
            }
        }
    }
}
