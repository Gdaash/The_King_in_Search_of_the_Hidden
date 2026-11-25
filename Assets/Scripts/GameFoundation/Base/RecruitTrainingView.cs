using GameFoundation.Localization;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class RecruitTrainingView : MonoBehaviour
    {
        [SerializeField] private string facility;
        [SerializeField] private Text heading, description, caption;
        [SerializeField] private Button upgrade;
        [SerializeField] private Image[] icons;
        [SerializeField] private Text[] amounts;
        [SerializeField] private PriceButtonLayout priceLayout;
        private LocalizationService localization;
        public Button UpgradeButton => upgrade;
        public string Facility => facility;
        private void OnEnable()
        {
            upgrade.onClick.AddListener(Purchase);
            BuildingUpgradeService.Changed += Refresh;
            GlobalResourceManager.OnResourceChanged += ResourceChanged;
            localization = LocalizationService.Instance;
            if (localization != null) localization.LanguageChanged += Refresh;
            Refresh();
        }
        private void OnDisable()
        {
            upgrade.onClick.RemoveListener(Purchase);
            BuildingUpgradeService.Changed -= Refresh;
            GlobalResourceManager.OnResourceChanged -= ResourceChanged;
            if (localization != null) localization.LanguageChanged -= Refresh;
        }
        private void Purchase() { RecruitTraining.TryUpgrade(facility); Refresh(); }
        private void ResourceChanged(ResourceType _, int __) => Refresh();
        public void Refresh()
        {
            int level = RecruitTraining.Level(facility);
            heading.text = string.Format(UnitDescriptionText.Get("military.training.level", "Уровень новобранцев: {0}"), level);
            description.text = UnitDescriptionText.Get("military.training.description", "Каждое улучшение даёт +1 уровень новым бойцам этого здания.");
            bool maximum = level >= RecruitTraining.MaximumFor(facility);
            caption.text = UnitDescriptionText.Get(maximum ? "military.training.maximum" : "military.training.upgrade", maximum ? "Максимум" : "Улучшить");
            upgrade.interactable = RecruitTraining.CanUpgrade(facility);
            var cost = RecruitTraining.NextCost(facility);
            for (int i = 0; i < icons.Length; i++)
            {
                var resource = i == 0 ? cost?.resourceA : cost?.resourceB;
                int amount = i == 0 ? cost?.costA ?? 0 : cost?.costB ?? 0;
                bool show = resource != null && amount > 0;
                icons[i].gameObject.SetActive(show); amounts[i].gameObject.SetActive(show);
                if (!show) continue;
                ResourceIconSizing.Apply(icons[i], resource.resourceIcon);
                amounts[i].text = amount.ToString();
                amounts[i].color = GlobalResourceManager.Instance != null && GlobalResourceManager.Instance.GetResourceAmount(resource) >= amount ? new Color(.55f,.85f,.54f) : new Color(1,.38f,.37f);
            }
            BaseDisabledButtonHint.Set(upgrade, maximum ? BaseDisabledButtonHint.Reason.Maximum : BaseDisabledButtonHint.Reason.Resources,
                UnitDescriptionText.Get("military.training.hint", "Улучшение действует только на новых бойцов. Уже нанятые воины сохраняют свой уровень и опыт."));
            priceLayout.Invalidate(); priceLayout.Refresh();
        }
    }
}
