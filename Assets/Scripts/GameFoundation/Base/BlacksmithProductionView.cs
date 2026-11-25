using GameFoundation.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class BlacksmithProductionView : MonoBehaviour
    {
        [System.Serializable]
        private sealed class RecipeView
        {
            [System.NonSerialized] public string balanceId;
            [System.NonSerialized] public Image fuelIcon;
            public ResourceType input;
            [Min(1)] public int inputAmount = 1;
            public ResourceType output;
            [Min(1)] public int outputAmount = 1;
            public Button produceButton;
            public Image inputIcon;
            public Text inputAmountText;
            public Image outputIcon;
            public Text outputAmountText;
            public ResourceType fuel;
            public int fuelAmount;
            public Text fuelAmountText;
            public string action;
            [System.NonSerialized] public Text caption;
        }

        [SerializeField] private RecipeView swordRecipe;
        [SerializeField] private RecipeView bowRecipe;
        [SerializeField] private RecipeView spearRecipe;
        private RecipeView boardRecipe, leatherArmorRecipe, tanneryRecipe, coalRecipe, ingotRecipe, ironArmorRecipe, crossbowRecipe, slingRecipe;
        [SerializeField] private Color enoughColor = new Color(0.55f, 0.85f, 0.35f);
        [SerializeField] private Color notEnoughColor = new Color(0.95f, 0.38f, 0.35f);
        [SerializeField] private Color stockColor = new Color(0.94f, 0.91f, 0.82f);

        public bool CanProduceAny => EntityBalance.Find("blacksmith") != null
            ? CanImproveEquipment() || EntityBalance.CanCraftAny || BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.Smithy) || BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.LeatherShop) || BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.CharcoalPit)
            : CanImproveEquipment() || CraftProduction.CanQueue(CraftProduction.Carpentry, ResourceCatalog.Find("Wood"), WarehouseCartPurchaseView.DefaultWoodCost) ||
            CanProduce(boardRecipe) || CanProduce(bowRecipe) || CanProduce(spearRecipe) ||
            (transform.Find("Window/Recipes Scroll") == null || BuildingUpgradeService.IsBuilt(CraftQuarterLayout.Smithy)) && CanProduce(swordRecipe) ||
            BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.Smithy) ||
            BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.LeatherShop) ||
            BuildingUpgradeService.CanBuildAnnex(CraftQuarterLayout.CharcoalPit) ||
            CraftProduction.CanQueue(CraftProduction.LeatherShop, ResourceCatalog.Find("Leather"), 1) ||
            CraftProduction.CanQueue(CraftProduction.LeatherShop, ResourceCatalog.Find("Hide"), 1) ||
            CraftProduction.CanQueue(CraftProduction.CharcoalPit, ResourceCatalog.Find("Wood"), 1) ||
            CraftProduction.CanQueue(CraftProduction.Smithy, ResourceCatalog.Find("IronOre"), 1, ResourceCatalog.Find("Coal"), 1) ||
            CraftProduction.CanQueue(CraftProduction.Smithy, ResourceCatalog.Find("IronIngot"), 1,
                ResourceCatalog.Find("SilkWeb"), 6);

        private static bool CanImproveEquipment() =>
            BuildingUpgradeService.IsBuilt("blacksmith") && (
                EquipmentUpgrades.CanBuy(EquipmentKind.Cart, ResourceCatalog.Find("Wood")) ||
                EquipmentUpgrades.CanBuy(EquipmentKind.Spear, ResourceCatalog.Find("Wood")) ||
                EquipmentUpgrades.CanBuy(EquipmentKind.Bow, ResourceCatalog.Find("Wood")) ||
                BuildingUpgradeService.IsBuilt(CraftQuarterLayout.LeatherShop) && (EquipmentUpgrades.CanBuy(EquipmentKind.Sling, ResourceCatalog.Find("Leather")) || EquipmentUpgrades.CanBuy(EquipmentKind.LeatherArmor, ResourceCatalog.Find("Leather")) || EquipmentUpgrades.CanBuy(EquipmentKind.LeatherProduction, ResourceCatalog.Find("SilkWeb"))) ||
                BuildingUpgradeService.IsBuilt(CraftQuarterLayout.Smithy) && (
                    EquipmentUpgrades.CanBuy(EquipmentKind.Sword, ResourceCatalog.Find("IronOre")) ||
                    EquipmentUpgrades.CanBuy(EquipmentKind.Crossbow, ResourceCatalog.Find("IronIngot")) ||
                    EquipmentUpgrades.CanBuy(EquipmentKind.IronArmor, ResourceCatalog.Find("IronIngot"))));

        private int batchMode = 1;
        internal void SetBatchMode(int value) { batchMode = value; Refresh(); }

        private void Awake()
        {
            if (swordRecipe != null)
            {
                swordRecipe.input = ResourceCatalog.Find("IronIngot");
                swordRecipe.inputAmount = 1;
            }
            Bind(swordRecipe);
            if (bowRecipe != null) BindSecondaryInput(bowRecipe, "SilkWeb", 3);
            Bind(bowRecipe);
            Bind(spearRecipe);
        }

        private void Start()
        {
            var window = transform.Find("Window") as RectTransform;
            var content = window != null ? window.Find("Recipes Scroll/Viewport/Content") : null;
            if (content != null &&
                content.Find("Cart Recipe") is RectTransform cart &&
                content.Find("Spear Recipe") is RectTransform spear &&
                content.Find("Bow Recipe") is RectTransform bow &&
                content.Find("Sword Recipe") is RectTransform sword)
                gameObject.AddComponent<CraftQuarterLayout>().Build(window, new[] { cart, spear, bow, sword }, this);
        }

        private void OnEnable()
        {
            GlobalResourceManager.OnResourceChanged += OnResourceChanged;
            EquipmentUpgrades.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
            EquipmentUpgrades.Changed -= Refresh;
        }

        private void OnDestroy()
        {
            Unbind(boardRecipe);
            Unbind(swordRecipe);
            Unbind(bowRecipe);
            Unbind(spearRecipe);
            Unbind(leatherArmorRecipe);
            Unbind(tanneryRecipe);
            Unbind(coalRecipe);
            Unbind(ingotRecipe);
            Unbind(ironArmorRecipe);
            Unbind(crossbowRecipe);
            Unbind(slingRecipe);
        }

        internal void BindBoards(RectTransform row) => boardRecipe = BindRecipe(row, "Wood", "Board");

        internal void BindLeatherArmor(RectTransform row) =>
            leatherArmorRecipe = BindRecipe(row, "Leather", "LeatherArmor");

        internal void BindSling(RectTransform row) => slingRecipe = BindRecipe(row, "Leather", "Sling");

        internal void BindTannery(RectTransform row)
        {
            tanneryRecipe = BindRecipe(row, "Hide", "Leather");
            tanneryRecipe.outputAmount = 2;
            Configure(tanneryRecipe);
        }

        internal void BindCrossbow(RectTransform row)
        {
            crossbowRecipe = BindRecipe(row, "IronIngot", "Crossbow");
            BindSecondaryInput(crossbowRecipe, "SilkWeb", 6);
            Configure(crossbowRecipe);
        }

        internal void BindForge(RectTransform coal, RectTransform ingot, RectTransform armor)
        {
            coalRecipe = BindRecipe(coal, "Wood", "Coal");
            ingotRecipe = BindRecipe(ingot, "IronOre", "IronIngot");
            BindSecondaryInput(ingotRecipe, "Coal", 1);
            ironArmorRecipe = BindRecipe(armor, "IronIngot", "IronArmor");
            ironArmorRecipe.inputAmount = 2;
            Configure(ironArmorRecipe);
        }

        private void BindSecondaryInput(RecipeView recipe, string resourceId, int quantity)
        {
            recipe.fuel = ResourceCatalog.Find(resourceId);
            recipe.fuelAmount = quantity;
            if (recipe.fuelAmountText != null) return;
            var button = recipe.produceButton;
            var layout = button.GetComponent<GameFoundation.UI.PriceButtonLayout>();
            if (layout == null)
            {
                layout = button.gameObject.AddComponent<GameFoundation.UI.PriceButtonLayout>();
                layout.visual = (RectTransform)button.transform;
                foreach (var text in button.GetComponentsInChildren<Text>(true))
                    if (text != recipe.inputAmountText)
                    {
                        layout.label = text;
                        break;
                    }
            }
            Transform visual = layout.visual != null ? layout.visual : button.transform;
            var icon = Instantiate(recipe.inputIcon, visual);
            recipe.fuelIcon = icon;
            icon.name = "Secondary Input Icon";
            ApplyIcon(icon, recipe.fuel);
            var amount = recipe.fuelAmountText = Instantiate(recipe.inputAmountText, visual);
            amount.name = "Secondary Input Amount";
            amount.text = quantity.ToString();
            layout.prices = new[] { recipe.inputIcon.rectTransform, recipe.inputAmountText.rectTransform,
                icon.rectTransform, amount.rectTransform };
            layout.Invalidate();
        }

        private RecipeView BindRecipe(RectTransform row, string input, string output)
        {
            var button = row.Find("Produce").GetComponent<Button>();
            var recipe = new RecipeView
            {
                input = ResourceCatalog.Find(input),
                output = ResourceCatalog.Find(output),
                produceButton = button,
                inputIcon = button.transform.Find("Input Icon").GetComponent<Image>(),
                inputAmountText = button.transform.Find("Input Amount").GetComponent<Text>(),
                outputIcon = row.Find("Output Icon").GetComponent<Image>(),
                outputAmountText = row.Find("Output Amount").GetComponent<Text>()
            };
            Bind(recipe);
            return recipe;
        }

        private void Bind(RecipeView recipe)
        {
            if (recipe?.produceButton != null)
            {
                recipe.balanceId ??= recipe.output?.Id;
                Configure(recipe);
                var caption = recipe.caption = recipe.produceButton.GetComponentInChildren<Text>(true);
                caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (recipe.produceButton.TryGetComponent<GameFoundation.UI.PriceButtonLayout>(out var prices)) prices.wrapLabel = false;
                var localization = caption.GetComponent<GameFoundation.Localization.LocalizedText>();
                if (localization != null) localization.enabled = false;
                recipe.action = recipe.output?.Id switch
                {
                    "Board" => "Распилить на доски",
                    "Sword" => "Выковать",
                    "Leather" => "Выделать шкуру",
                    "IronIngot" => "Выплавить",
                    _ => "Сделать"
                };
                recipe.produceButton.onClick.AddListener(() => Produce(recipe));
                GameFoundation.Quests.QuestTutorialArrow.Attach(recipe.produceButton, () => recipe.output?.Id == "Spear" && (recipe.produceButton.interactable || GameFoundation.UI.CraftButtonProgress.IsBusy(recipe.produceButton)) && GameFoundation.Quests.RequiredTutorialProgress.CraftPractice && !GameFoundation.Quests.RequiredTutorialProgress.NeedsCartRecovery, pointFromLeft:true, stepId:"craft");
            }
        }

        private void Unbind(RecipeView recipe)
        {
            if (recipe?.produceButton != null)
                recipe.produceButton.onClick.RemoveAllListeners();
        }

        private void Produce(RecipeView recipe)
        {
            if (recipe?.input == null || recipe.output == null || !GameFoundation.Quests.TutorialInputGate.Allows(recipe.produceButton)) return;
            CraftProduction.PendingCraft pending = null;
            GameFoundation.UI.CraftButtonProgress.Run(recipe.produceButton, BatchSize(recipe), recipe.input, recipe.inputAmount,
                recipe.fuel, recipe.fuelAmount, recipe.output,
                () => CraftProduction.CanQueue(WorkshopOf(recipe), recipe.input, recipe.inputAmount, recipe.fuel, recipe.fuelAmount),
                () => (pending = CraftProduction.Begin(WorkshopOf(recipe), recipe.input, recipe.inputAmount, recipe.output, recipe.outputAmount, recipe.fuel, recipe.fuelAmount, recipe.balanceId)) != null,
                () => CraftProduction.Ready(pending),
                () => CraftProduction.Finish(pending),
                () => { if (this != null) Refresh(); }, EntityBalance.Recipe(recipe.balanceId)?.seconds ?? -1, EntityBalance.Recipe(recipe.balanceId)?.rollSuccess ?? false);
        }

        private int BatchSize(RecipeView recipe) => batchMode > 0 ? batchMode : Mathf.Max(1,
            CraftProduction.MaximumBatches(recipe.input, recipe.inputAmount, recipe.output, recipe.outputAmount, recipe.fuel, recipe.fuelAmount));

        private int WorkshopOf(RecipeView recipe) =>
            recipe == leatherArmorRecipe || recipe == slingRecipe ? CraftProduction.LeatherShop :
            recipe == tanneryRecipe ? CraftProduction.LeatherShop :
            recipe == coalRecipe ? CraftProduction.CharcoalPit :
            recipe == swordRecipe || recipe == ingotRecipe || recipe == ironArmorRecipe || recipe == crossbowRecipe
                ? CraftProduction.Smithy : CraftProduction.Carpentry;

        internal void RefreshProduction() => Refresh();

        private void OnResourceChanged(ResourceType _, int __) => Refresh();

        private void Refresh()
        {
            Refresh(boardRecipe);
            Refresh(swordRecipe);
            Refresh(bowRecipe);
            Refresh(spearRecipe);
            Refresh(leatherArmorRecipe);
            Refresh(tanneryRecipe);
            Refresh(coalRecipe);
            Refresh(ingotRecipe);
            Refresh(ironArmorRecipe);
            Refresh(crossbowRecipe);
            Refresh(slingRecipe);
        }

        private void Refresh(RecipeView recipe)
        {
            if (recipe == null) return;
            Configure(recipe);
            GlobalResourceManager manager = GlobalResourceManager.Instance;
            int outputStock = manager != null && recipe.output != null ? manager.GetResourceAmount(recipe.output) : 0;
            bool canProduce = CanProduce(recipe);

            if (recipe.produceButton != null) recipe.produceButton.interactable = canProduce && !GameFoundation.UI.CraftButtonProgress.IsBusy(recipe.produceButton);
            BaseDisabledButtonHint.Set(recipe.produceButton, BaseDisabledButtonHint.Reason.Resources,
                recipe == tanneryRecipe ? GameFoundation.Localization.GameText.Format(
                    "Успех выделки: {0}%", EquipmentUpgrades.LeatherSuccessPercent) : null,
                reasonText: CraftProduction.StartBlockReason(WorkshopOf(recipe)));
            if (recipe.inputAmountText != null)
            {
                recipe.inputAmountText.text = (recipe.inputAmount * BatchSize(recipe)).ToString();
                recipe.inputAmountText.color = manager != null && recipe.input != null &&
                    manager.GetResourceAmount(recipe.input) >= recipe.inputAmount * BatchSize(recipe) ? enoughColor : notEnoughColor;
            }
            if (recipe.outputAmountText != null)
            {
                recipe.outputAmountText.text = outputStock.ToString();
                recipe.outputAmountText.color = stockColor;
            }
            if (recipe.fuelAmountText != null)
            {
                int cost = SecondaryCost(recipe, BatchSize(recipe));
                recipe.fuelAmountText.text = cost.ToString();
                recipe.fuelAmountText.color = manager != null && recipe.fuel != null && manager.GetResourceAmount(recipe.fuel) >= cost ? enoughColor : notEnoughColor;
            }
            if (recipe.produceButton != null)
            {
                var caption = recipe.caption;
                if (caption != null) caption.text = GameFoundation.Localization.GameText.Get(recipe.action) + " ×" + BatchSize(recipe);
            }
            ApplyIcon(recipe.inputIcon, recipe.input);
            ApplyIcon(recipe.outputIcon, recipe.output);
        }

        private bool CanProduce(RecipeView recipe) => recipe?.output != null &&
            CraftProduction.MaximumBatches(recipe.input, recipe.inputAmount, recipe.output, recipe.outputAmount, recipe.fuel, recipe.fuelAmount) >= BatchSize(recipe) &&
            CraftProduction.CanQueue(WorkshopOf(recipe), recipe.input, recipe.inputAmount * BatchSize(recipe), recipe.fuel, SecondaryCost(recipe, BatchSize(recipe)));

        private static int SecondaryCost(RecipeView recipe, int quantity) =>
            recipe.fuel != null ? recipe.fuelAmount * quantity : 0;

        private void Configure(RecipeView recipe)
        {
            recipe.balanceId ??= recipe.output?.Id;
            var settings = EntityBalance.Recipe(recipe.balanceId);
            if (settings == null) return;
            recipe.input = settings.input; recipe.inputAmount = settings.inputAmount;
            recipe.output = settings.output; recipe.outputAmount = settings.outputAmount;
            recipe.fuel = settings.secondaryInput; recipe.fuelAmount = settings.secondaryAmount;
            if (recipe.fuel != null && recipe.fuelAmount > 0 && recipe.fuelAmountText == null)
                BindSecondaryInput(recipe, recipe.fuel.Id, recipe.fuelAmount);
            if (recipe.fuelIcon != null)
            {
                recipe.fuelIcon.gameObject.SetActive(recipe.fuel != null && recipe.fuelAmount > 0);
                recipe.fuelAmountText.gameObject.SetActive(recipe.fuel != null && recipe.fuelAmount > 0);
                ApplyIcon(recipe.fuelIcon, recipe.fuel);
            }
        }

        private static void ApplyIcon(Image image, ResourceType resource)
        {
            if (image == null || resource == null) return;
            ResourceIconSizing.Apply(image, resource.resourceIcon);
            image.preserveAspect = true;
        }
    }
}
