using GameFoundation.Audio;
using GameFoundation.Localization;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>Automatic flour-to-bread production at the daily housing transition.</summary>
    public sealed class BakeryCardView : MonoBehaviour
    {
        [SerializeField] private Text title, description, status, caption;
        [SerializeField] private Button action;
        [SerializeField] private Image[] priceIcons;
        [SerializeField] private Text[] priceAmounts;
        [SerializeField] private PriceButtonLayout priceLayout;
        [SerializeField] private Text inputAmount, outputAmount;
        private LocalizationService language;
        public Button Action => action;
        private void OnEnable()
        {
            action.onClick.AddListener(Act);
            BuildingUpgradeService.Changed += Refresh;
            GlobalResourceManager.OnResourceChanged += ResourceChanged;
            language = LocalizationService.Instance;
            if (language != null) language.LanguageChanged += Refresh;
            Refresh();
        }
        private void OnDisable()
        {
            action.onClick.RemoveListener(Act);
            BuildingUpgradeService.Changed -= Refresh;
            GlobalResourceManager.OnResourceChanged -= ResourceChanged;
            if (language != null) language.LanguageChanged -= Refresh;
        }
        private void ResourceChanged(ResourceType _, int __) => Refresh();
        private static string T(string key, string fallback) => UnitDescriptionText.Get("base.bakery." + key, fallback);
        private void Act()
        {
            bool result = BuildingUpgradeService.IsBuilt("bakery")
                ? BuildingUpgradeService.TryUpgrade("bakery") : BuildingUpgradeService.TryBuildAnnex("bakery");
            if (result) GameAudioController.PlayUI(GameAudioCue.BuildingComplete, .7f);
            Refresh();
        }
        public void Refresh()
        {
            bool built = BuildingUpgradeService.IsBuilt("bakery");
            int capacity = built ? HousingDistrict.BakeryCapacity : 1;
            inputAmount.text = capacity.ToString(); outputAmount.text = (capacity * 2).ToString();
            title.text = T("name", "Пекарня");
            description.text = T("description", "Каждый день печёт хлеб из муки. Рабочие не нужны.");
            status.text = T("daily_hint", "Пекарня работает автоматически при смене дня, пока есть мука.");
            var cost = built ? BuildingUpgradeService.Next("bakery") : BuildingUpgradeService.Catalog?.Find("bakery")?.constructionCost;
            string key = !built ? "base.building.build" : cost != null ? "base.upgrade.action" : "base.upgrade.max";
            caption.text = UnitDescriptionText.Get(key, !built ? "Построить" : cost != null ? "Улучшить" : "Максимум");
            action.interactable = built ? BuildingUpgradeService.CanUpgrade("bakery") : BuildingUpgradeService.CanBuildAnnex("bakery");
            for (int i = 0; i < priceIcons.Length; i++)
            {
                var resource = i == 0 ? cost?.resourceA : cost?.resourceB;
                int amount = i == 0 ? cost?.costA ?? 0 : cost?.costB ?? 0;
                bool show = resource != null && amount > 0;
                priceIcons[i].gameObject.SetActive(show); priceAmounts[i].gameObject.SetActive(show);
                if (!show) continue;
                ResourceIconSizing.Apply(priceIcons[i], resource.resourceIcon);
                priceAmounts[i].text = amount.ToString();
                priceAmounts[i].color = GlobalResourceManager.Instance != null && GlobalResourceManager.Instance.GetResourceAmount(resource) >= amount
                    ? new Color(.55f,.85f,.54f) : new Color(1,.38f,.37f);
            }
            BaseDisabledButtonHint.Set(action, BaseDisabledButtonHint.Reason.Resources,
                cost == null ? T("maximum_hint", "Достигнут предел: 4 муки в 8 хлеба за день.") :
                built ? T("upgrade_hint", "Увеличивает дневной предел на 1 муку и 2 хлеба. Три улучшения.") : status.text);
            priceLayout.Invalidate(); priceLayout.Refresh();
        }
    }
}
