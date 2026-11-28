using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class NextDayEconomyView : MonoBehaviour
    {
        [SerializeField] private TMP_Text residents, food, starving, homeless;
        [SerializeField] private TMP_Text battleReason, foodReason, housingReason;
        [SerializeField] private TMP_Text battleScore, foodScore, housingScore, total;
        [SerializeField] private TMP_Text lodgingInfo, price;
        [SerializeField] private Button share, confirm, cancel, close;
        [SerializeField] private ForestForagingView forest;
        private static NextDayEconomyView open;
        internal static bool ChoosingRelief(Button step) => open != null && open.isActiveAndEnabled &&
            step == open.confirm && (open.share.isActiveAndEnabled && open.share.IsInteractable() ||
            open.forest.send.isActiveAndEnabled && open.forest.send.IsInteractable());
        private static readonly Color Good = new(.56f, .86f, .51f), Bad = new(1f, .46f, .45f);

        private void OnEnable()
        {
            open = this;
            share.onClick.AddListener(Share);
            RefreshData();
        }

        private void OnDisable()
        {
            if (open == this) open = null;
            share.onClick.RemoveListener(Share);
        }

        public static void Refresh(GameObject popup)
        {
            if (popup != null && popup.activeInHierarchy && popup.TryGetComponent<NextDayEconomyView>(out var view))
                view.RefreshData();
        }

        private void Share()
        {
            using var feedback = BaseResourceFeedback.At((RectTransform)share.transform);
            DayCycleService.Instance?.TryShareHousing();
            RefreshData();
        }

        internal static string Text(string key) => LocalizationService.Instance?.Get("night." + key) ?? key;

        private void RefreshData()
        {
            var day = DayCycleService.Instance;
            if (day == null || !share) return;
            var night = day.GetFoodForecast();
            residents.text = night.Residents.ToString();
            food.text = $"{night.Food} (−{Mathf.Min(night.Residents, night.Food)})";
            starving.text = night.Starving.ToString();
            homeless.text = night.Homeless.ToString();
            starving.color = night.Starving > 0 ? Bad : Good;
            homeless.color = night.Homeless > 0 ? Bad : Good;
            battleReason.text = night.BattleDeaths == 0 ? Text("battle.safe") : string.Format(Text("battle.loss"), night.BattleDeaths);
            foodReason.text = Text(night.Starving == 0 ? "food.safe" : "food.loss");
            housingReason.text = Text(night.Homeless == 0 ? "beds.safe" : "beds.loss");
            Score(battleScore, night.BattleScore);
            Score(foodScore, night.FoodScore);
            Score(housingScore, night.HousingScore);
            Score(total, night.CrownDelta);
            bool busy = ForestForagingService.IsPending;
            confirm.interactable = cancel.interactable = close.interactable = !busy;
            int cost = day.SharingPrice(night.Homeless);
            share.gameObject.SetActive(night.Homeless > 0);
            share.interactable = !busy && night.Crowns >= cost;
            price.text = cost.ToString();
            price.color = ButtonVisualTheme.PriceColor(ResourceCatalog.Find("Crown"), cost);
            lodgingInfo.text = night.Homeless > 0 ? string.Format(Text("beds.offer"), night.Homeless)
                : day.SharedBeds > 0 ? string.Format(Text("beds.shared"), day.SharedBeds) : Text("beds.safe");
            forest.Show(night);
        }

        private static void Score(TMP_Text label, int value)
        {
            label.text = value < 0 ? "−" + (-value) : "+" + value;
            label.color = value < 0 ? Bad : Good;
        }
    }
}
