using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class WarehouseCartPurchaseView : MonoBehaviour
    {
        [Header("Изготовление телеги")]
        [SerializeField] private ResourceType wood;
        [SerializeField] private ResourceType cart;
        public const int DefaultWoodCost = 6;
        [SerializeField, Min(1)] private int woodCost = DefaultWoodCost;

        [Header("Элементы окна")]
        [SerializeField] private Button buyButton;
        [SerializeField] private Text buyLabelText;
        [SerializeField] private Image woodIcon;
        [SerializeField] private Text woodCostText;
        [SerializeField] private Image cartIcon;
        [SerializeField] private Text cartAmountText;

        [Header("Цвета цены")]
        [SerializeField] private Color enoughWoodColor = new Color(0.55f, 0.85f, 0.35f);
        [SerializeField] private Color notEnoughWoodColor = new Color(0.95f, 0.38f, 0.35f);

        [Header("Остальные цвета")]
        [SerializeField] private Color buyLabelColor = new Color(0.94f, 0.91f, 0.82f);
        [SerializeField] private Color cartAmountColor = new Color(0.94f, 0.91f, 0.82f);
        [SerializeField] private Color woodIconColor = Color.white;
        [SerializeField] private Color cartIconColor = Color.white;
        [SerializeField] private Color buttonNormalColor = Color.white;
        [SerializeField] private Color buttonHighlightedColor = new Color(1f, 0.96f, 0.9f);
        [SerializeField] private Color buttonPressedColor = new Color(0.78f, 0.72f, 0.78f);
        [SerializeField] private Color buttonDisabledColor = new Color(0.42f, 0.39f, 0.43f);

        public int WoodCost => Recipe?.inputAmount ?? woodCost;
        public ResourceType InputResource => Recipe?.input ?? wood;
        private EntityBalanceSettings.Recipe Recipe => EntityBalance.Recipe("Cart");
        private int OutputAmount => Recipe?.outputAmount ?? 1;
        private ResourceType Fuel => Recipe?.secondaryInput;
        private int FuelAmount => Recipe?.secondaryAmount ?? 0;
        private Image extraIcon;
        private Text extraAmount;
        private int batchMode = 1;
        private int BatchSize => batchMode > 0 ? batchMode : Mathf.Max(1, CraftProduction.MaximumBatches(wood, woodCost, cart, OutputAmount, Fuel, FuelAmount));
        internal void SetBatchMode(int value) { batchMode = value; Refresh(); }
        public bool CanBuyCart => CraftProduction.MaximumBatches(wood, woodCost, cart, OutputAmount, Fuel, FuelAmount) >= BatchSize &&
            CraftProduction.CanQueue(CraftProduction.Carpentry, wood, woodCost * BatchSize, Fuel, FuelAmount * BatchSize);

        public bool TryBuy()
        {
            CraftProduction.PendingCraft pending = null;
            return GameFoundation.UI.CraftButtonProgress.Run(buyButton, BatchSize, wood, woodCost, Fuel, FuelAmount, cart,
            () => CraftProduction.CanQueue(CraftProduction.Carpentry, wood, woodCost, Fuel, FuelAmount),
            () => (pending = CraftProduction.Begin(CraftProduction.Carpentry, wood, woodCost, cart, OutputAmount, Fuel, FuelAmount, "Cart")) != null,
            () => CraftProduction.Ready(pending),
                () => CraftProduction.Finish(pending),
            () => { if (this != null) Refresh(); }, Recipe?.seconds ?? -1, Recipe?.rollSuccess ?? false);
        }

        private void OnEnable()
        {
            GameFoundation.Quests.QuestTutorialArrow.Attach(buyButton, () => GameFoundation.Quests.RequiredTutorialProgress.NeedsCartRecovery,
                pointFromLeft: true, stepId: "craft.carts");
            var localization = buyLabelText != null ? buyLabelText.GetComponent<GameFoundation.Localization.LocalizedText>() : null;
            if (localization != null) localization.enabled = false;
            if (buyButton != null && buyButton.TryGetComponent<GameFoundation.UI.PriceButtonLayout>(out var prices)) prices.wrapLabel = false;
            GlobalResourceManager.OnResourceChanged += OnResourceChanged;
            Refresh();
        }

        private void OnDisable()
        {
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
        }

        private void OnResourceChanged(ResourceType type, int _)
        {
            if (type == wood || type == cart)
                Refresh();
        }

        internal void RefreshProduction() => Refresh();

        private void Refresh()
        {
            if (Recipe is { } recipe) { wood = recipe.input; woodCost = recipe.inputAmount; cart = recipe.output; }
            if (Fuel != null && FuelAmount > 0 && extraIcon == null && buyButton != null)
            {
                var layout = buyButton.GetComponent<GameFoundation.UI.PriceButtonLayout>();
                if (layout != null && woodIcon != null && woodCostText != null)
                {
                    extraIcon = Instantiate(woodIcon, layout.visual); extraAmount = Instantiate(woodCostText, layout.visual);
                    extraIcon.name = "Secondary input icon"; extraAmount.name = "Secondary input amount";
                    layout.prices = new[] { woodIcon.rectTransform, woodCostText.rectTransform, extraIcon.rectTransform, extraAmount.rectTransform };layout.Invalidate();
                }
            }
            if (extraIcon != null)
            {
                bool visible = Fuel != null && FuelAmount > 0;extraIcon.gameObject.SetActive(visible);extraAmount.gameObject.SetActive(visible);
                if (visible) { ResourceIconSizing.Apply(extraIcon, Fuel.resourceIcon);extraAmount.text=(FuelAmount*BatchSize).ToString(); }
            }
            GlobalResourceManager manager = GlobalResourceManager.Instance;
            bool canBuy = CanBuyCart;

            ApplyPalette();
            if (buyLabelText != null) buyLabelText.text = GameFoundation.Localization.GameText.Get("Сделать") + " ×" + BatchSize;
            if (buyButton != null) buyButton.interactable = canBuy && !GameFoundation.UI.CraftButtonProgress.IsBusy(buyButton);
            BaseDisabledButtonHint.Set(buyButton, BaseDisabledButtonHint.Reason.Resources,
                reasonText: CraftProduction.StartBlockReason(CraftProduction.Carpentry));
            if (woodCostText != null)
            {
                woodCostText.text = (woodCost * BatchSize).ToString();
                woodCostText.color = canBuy ? enoughWoodColor : notEnoughWoodColor;
            }
            if (cartAmountText != null)
                cartAmountText.text = manager != null && cart != null
                    ? manager.GetResourceAmount(cart).ToString()
                    : "0";
            if (woodIcon != null && wood != null) ResourceIconSizing.Apply(woodIcon, wood.resourceIcon);
            if (cartIcon != null && cart != null) ResourceIconSizing.Apply(cartIcon, cart.resourceIcon);
        }

        private void OnValidate()
        {
            if (woodCostText != null) woodCostText.text = (woodCost * BatchSize).ToString();
            if (woodIcon != null && wood != null) ResourceIconSizing.Apply(woodIcon, wood.resourceIcon);
            if (cartIcon != null && cart != null) ResourceIconSizing.Apply(cartIcon, cart.resourceIcon);
            ApplyPalette();
        }

        private void ApplyPalette()
        {
            if (buyLabelText != null) buyLabelText.color = buyLabelColor;
            if (cartAmountText != null) cartAmountText.color = cartAmountColor;
            if (woodIcon != null) woodIcon.color = woodIconColor;
            if (cartIcon != null) cartIcon.color = cartIconColor;
            if (buyButton == null) return;

            ColorBlock colors = buyButton.colors;
            colors.normalColor = buttonNormalColor;
            colors.highlightedColor = buttonHighlightedColor;
            colors.pressedColor = buttonPressedColor;
            colors.disabledColor = buttonDisabledColor;
            buyButton.colors = colors;
        }
    }
}
