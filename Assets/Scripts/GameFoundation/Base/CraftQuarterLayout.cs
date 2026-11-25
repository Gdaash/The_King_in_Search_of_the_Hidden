using System.Collections.Generic;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using TMPro;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    internal sealed class CraftQuarterLayout : MonoBehaviour
    {
        private const float WindowWidth = 1746, DetailsWidth = 1238, RecipeWidth = 1190;
        private const float ActionWidth = 480, ProduceX = -165, UpgradeX = 331;
        internal const string Smithy = "craft_smithy";
        internal const string LeatherShop = "craft_leather_shop";
        internal const string Tannery = "craft_tannery";
        internal const string CharcoalPit = "craft_charcoal_pit";
        private static readonly string[] WorkshopIds = { null, Smithy, LeatherShop, CharcoalPit };
        private static readonly int[] WorkshopIndices = { CraftProduction.Carpentry, CraftProduction.Smithy, CraftProduction.LeatherShop, CraftProduction.CharcoalPit };
        private static readonly Color Gold = new(.9f, .78f, .47f);
        private static readonly Color Muted = new(.69f, .64f, .75f);
        private static readonly Color Ink = new(.94f, .90f, .81f);
        private static readonly string[] Names = { "Столярный цех", "Кузница", "Кожевенная мастерская", "Яма углежога" };
        private readonly List<(Text Label, string Source)> localized = new();
        private readonly PopupChoiceRowStyle[] cards = new PopupChoiceRowStyle[4];
        private readonly Text[] workshopTitles = new Text[4];
        private readonly Text[] statuses = new Text[4];
        private readonly GameObject[] pages = new GameObject[4];
        private readonly PopupChoicePrice[,] cardPrices = new PopupChoicePrice[4, 2];
        private readonly PopupChoicePrice[,] buttonPrices = new PopupChoicePrice[4, 2];
        private readonly RectTransform[] cardPriceAreas = new RectTransform[4];
        private readonly Button[] construction = new Button[4];
        private readonly List<(Button button, int quantity)> batchButtons = new();
        private int selectedBatch = 1;
        private BlacksmithProductionView productionView;
        private DayCycleService calendar;
        private RectTransform swordRecipe, armorRecipe, tanneryRecipe, coalRecipe, ingotRecipe, ironArmorRecipe, crossbowRecipe, slingRecipe;
        private Font font;
        private LocalizationService language;

        internal void Build(RectTransform window, RectTransform[] recipes, BlacksmithProductionView production)
        {
            productionView = production;
            var title = window.Find("Title").GetComponent<Text>();
            font = title.font;
            var oldLocalization = title.GetComponent<LocalizedText>();
            if (oldLocalization != null) oldLocalization.enabled = false;
            localized.Add((title, "Ремесленный квартал"));
            title.color = Gold;
            title.fontSize = 36;
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 72);

            var priceFont = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
            var buttonTemplate = recipes[0].Find("Upgrade Equipment").GetComponent<Button>();
            swordRecipe = recipes[3];
            var frame = window.Find("Artwork Frame").GetComponent<Image>();
            window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, WindowWidth);
            frame.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, WindowWidth);
            var left = Panel(window, "Workshops", frame, 436, 642, -631, -37);
            var details = Panel(window, "Workshop details", frame, DetailsWidth, 642, 230, -37);
            var batchPanel = window.Find("Craft batch controls") as RectTransform;
            if (batchPanel == null) throw new System.InvalidOperationException("Missing authored craft batch controls");
            batchPanel.SetParent(window, false);
            batchPanel.gameObject.SetActive(false);
            Pose(batchPanel, 332, 550, 0, 0);
            foreach (var pair in new[] { ("One", 1), ("Five", 5), ("Maximum", 0) })
            {
                var button = batchPanel.Find(pair.Item1).GetComponent<Button>();
                batchButtons.Add((button, pair.Item2));
                int quantity = pair.Item2;
                button.onClick.AddListener(() => SelectBatch(quantity));
            }
            foreach (var caption in batchPanel.GetComponentsInChildren<Text>(true))
                localized.Add((caption, caption.text));
            Label(left, "Мастерские", 392, 36, 0, 278, 24, Muted);
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                var card = Rect(left, Names[i], 392, 98, 0, 201 - i * 112);
                var image = card.gameObject.AddComponent<Image>();
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                cards[i] = new PopupChoiceRowStyle(button, image);
                button.onClick.AddListener(() => Select(index));
                workshopTitles[i] = Label(card, Names[i], 208, 62, -76, 12, 24, Ink);
                statuses[i] = Label(card, "", 360, 28, 0, -31, 22, Muted);
                if (i > 0)
                {
                    var prices = cardPriceAreas[i] = Rect(card, "Construction price", 352, 48, 0, 0);
                    cardPrices[i, 0] = new PopupChoicePrice(prices, priceFont, 86);
                    cardPrices[i, 1] = new PopupChoicePrice(prices, priceFont, 0);
                }

                var page = Rect(details, Names[i], RecipeWidth, 600, 0, 0);
                pages[i] = page.gameObject;
                Label(page, Names[i], RecipeWidth, 40, 0, 278, 24, Muted);
                if (i > 0) AddBuildButton(page, i, buttonTemplate, priceFont);
            }

            for (int i = 0; i < recipes.Length; i++)
                ArrangeRecipe(recipes[i], pages[i == 3 ? 1 : 0].transform, i == 3 ? 0 : i + 1);
            var boards = MakeRecipe(recipes[1], CraftProduction.Carpentry, 0, "Board recipe", "Доски", "Распилить на доски");
            boards.SetSiblingIndex(recipes[0].GetSiblingIndex());
            production.BindBoards(boards);
            SetRecipeLabel(recipes[2].Find("Produce").GetComponent<PriceButtonLayout>().label, "Сделать");

            tanneryRecipe = MakeRecipe(recipes[1], CraftProduction.LeatherShop, 0, "Leather recipe", "Кожа", "Выделать кожу");
            armorRecipe = MakeRecipe(recipes[1], CraftProduction.LeatherShop, 2, "Leather armor recipe", "Кожаный доспех", "Сделать доспех");
            production.BindTannery(tanneryRecipe);
            production.BindLeatherArmor(armorRecipe);
            slingRecipe = MakeRecipe(recipes[1], CraftProduction.LeatherShop, 1, "Sling recipe", "Пращи", "Сделать");
            production.BindSling(slingRecipe);
            coalRecipe = MakeRecipe(recipes[1], CraftProduction.CharcoalPit, 0, "Coal recipe", "Уголь", "Сделать уголь");
            ingotRecipe = MakeRecipe(recipes[1], 1, 0, "Iron ingot recipe", "Железный слиток", "Выплавить");
            ironArmorRecipe = MakeRecipe(recipes[1], 1, 2, "Iron armor recipe", "Железная броня", "Сковать броню");
            ArrangeRecipe(swordRecipe, pages[1].transform, 1);
            production.BindForge(coalRecipe, ingotRecipe, ironArmorRecipe);
            crossbowRecipe = MakeRecipe(recipes[1], CraftProduction.Smithy, 3, "Crossbow recipe", "Арбалет", "Сделать арбалет");
            production.BindCrossbow(crossbowRecipe);

            var upgrades = GetComponent<BlacksmithUpgradeView>();
            AddUpgrade(upgrades, recipes[1], EquipmentKind.Spear, "Wood", 2);
            AddUpgrade(upgrades, armorRecipe, EquipmentKind.LeatherArmor, "Leather", 2);
            AddUpgrade(upgrades, ironArmorRecipe, EquipmentKind.IronArmor, "IronIngot", 2);
            AddUpgrade(upgrades, tanneryRecipe, EquipmentKind.LeatherProduction, "SilkWeb", 0);
            AddUpgrade(upgrades, crossbowRecipe, EquipmentKind.Crossbow, "IronIngot", 3);
            AddUpgrade(upgrades, slingRecipe, EquipmentKind.Sling, "Leather", 1);
            upgrades.Refresh();
            foreach (string name in new[] { "Craft Header Divider", "Product Column", "Price Column", "Stock Column", "Recipes Scroll" })
                if (window.Find(name) is Transform old) old.gameObject.SetActive(false);
            CraftProduction.CompleteLegacyCraftOrders();
            SelectBatch(1);
            Select(0);
            RefreshLanguage();
            RefreshConstruction();
        }

        private void OnEnable()
        {
            BuildingUpgradeService.Changed += RefreshConstruction;
            CraftProduction.Changed += RefreshProduction;
            calendar = DayCycleService.Instance;
            if (calendar != null) calendar.Changed += RefreshConstruction;
            GlobalResourceManager.OnResourceChanged += OnResourceChanged;
            language = LocalizationService.Instance;
            if (language != null) language.LanguageChanged += RefreshLanguage;
            RefreshLanguage();
            RefreshConstruction();
        }

        private void OnDisable()
        {
            BuildingUpgradeService.Changed -= RefreshConstruction;
            CraftProduction.Changed -= RefreshProduction;
            if (calendar != null) calendar.Changed -= RefreshConstruction;
            GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
            if (language != null) language.LanguageChanged -= RefreshLanguage;
            language = null;
        }

        private void AddBuildButton(RectTransform page, int index, Button template, TMP_FontAsset priceFont)
        {
            var button = construction[index] = Instantiate(template, page);
            button.name = "Build workshop";
            Pose((RectTransform)button.transform, ActionWidth, 64, 0, 0);
            var label = button.GetComponentInChildren<Text>(true);
            Pose(label.rectTransform, 194, 48, -118, 0);
            label.fontSize = 22;
            localized.Add((label, "Построить"));
            button.transform.Find("Upgrade Resource").gameObject.SetActive(false);
            button.transform.Find("Upgrade Cost").gameObject.SetActive(false);
            buttonPrices[index, 0] = new PopupChoicePrice((RectTransform)button.transform, priceFont, 110);
            buttonPrices[index, 1] = new PopupChoicePrice((RectTransform)button.transform, priceFont, 22);
            button.onClick.AddListener(() =>
            {
                if (BuildingUpgradeService.TryBuildAnnex(WorkshopIds[index]))
                    GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.BuildingComplete);
            });
        }

        private RectTransform MakeRecipe(RectTransform template, int workshop, int index, string name, string title, string action)
        {
            int page = System.Array.IndexOf(WorkshopIndices, workshop);
            var row = Instantiate(template, pages[page].transform);
            row.name = name;
            ArrangeRecipe(row, pages[page].transform, index);
            SetRecipeLabel(row.Find("Title").GetComponent<Text>(), title);
            SetRecipeLabel(row.Find("Produce").GetComponentInChildren<Text>(true), action);
            return row;
        }

        private static void AddUpgrade(BlacksmithUpgradeView view, RectTransform recipe, EquipmentKind kind, string cost, int index)
        {
            var source = System.Array.Find(view.rows, row => row.equipment == EquipmentKind.Sword);
            var button = Instantiate(source.button, recipe);
            button.name = "Upgrade Equipment";
            var level = Instantiate(source.level, recipe);
            level.name = "Equipment Level";
            var pips = Instantiate(source.pips, recipe);
            pips.name = "Equipment Level Pips";
            Text successChance = null;
            if (kind == EquipmentKind.LeatherProduction)
            {
                successChance = Instantiate(source.level, recipe);
                successChance.name = "Production success chance";
                Pose(successChance.rectTransform, ActionWidth, 40, ProduceX, 46);
            }
            view.AddRow(new BlacksmithUpgradeView.Row
            {
                successChance = successChance,
                equipment = kind, resource = ResourceCatalog.Find(cost), button = button, level = level, pips = pips,
                label = button.GetComponentInChildren<Text>(true),
                icon = button.transform.Find("Upgrade Resource").GetComponent<Image>(),
                amount = button.transform.Find("Upgrade Cost").GetComponent<Text>()
            });
            ArrangeRecipe(recipe, recipe.parent, index);
        }


        private void SelectBatch(int quantity)
        {
            selectedBatch = quantity;
            foreach (var entry in batchButtons)
                entry.button.GetComponent<UnifiedButtonFeedback>()?.SetGoldSelection(entry.quantity == quantity);
            productionView?.SetBatchMode(quantity);
            GetComponent<WarehouseCartPurchaseView>()?.SetBatchMode(quantity);
        }

        private void RefreshProduction()
        {
            if (ironArmorRecipe == null) return;
            productionView.RefreshProduction();
            GetComponent<WarehouseCartPurchaseView>()?.RefreshProduction();
        }

        private void OnResourceChanged(ResourceType _, int __) => RefreshConstruction();

        private void RefreshConstruction()
        {
            if (swordRecipe == null || construction[3] == null) return;
            swordRecipe.gameObject.SetActive(BuildingUpgradeService.IsBuilt(Smithy));
            armorRecipe.gameObject.SetActive(BuildingUpgradeService.IsBuilt(LeatherShop));
            slingRecipe.gameObject.SetActive(BuildingUpgradeService.IsBuilt(LeatherShop));
            tanneryRecipe.gameObject.SetActive(BuildingUpgradeService.IsBuilt(LeatherShop));
            bool smithyBuilt = BuildingUpgradeService.IsBuilt(Smithy);
            coalRecipe.gameObject.SetActive(BuildingUpgradeService.IsBuilt(CharcoalPit));
            ingotRecipe.gameObject.SetActive(smithyBuilt);
            ironArmorRecipe.gameObject.SetActive(smithyBuilt);
            crossbowRecipe.gameObject.SetActive(smithyBuilt);
            (statuses[0].text, statuses[0].color) = PopupChoiceRowStyle.PurchaseStatus(true, false, false, construction: true);
            PopupChoiceRowStyle.PlaceCaptions(workshopTitles[0], statuses[0], 20, 20, 20);
            for (int i = 1; i < WorkshopIds.Length; i++)
            {
                if (construction[i] == null) continue;
                string id = WorkshopIds[i];
                bool built = BuildingUpgradeService.IsBuilt(id);
                var cost = built ? null : BuildingUpgradeService.Catalog?.Find(id)?.constructionCost;
                construction[i].gameObject.SetActive(!built && cost != null);
                construction[i].interactable = BuildingUpgradeService.CanBuildAnnex(id);
                (statuses[i].text, statuses[i].color) = PopupChoiceRowStyle.PurchaseStatus(
                    built, cost == null, construction[i].interactable, construction: true);
                float titleRight = cost == null ? 20 : cost.costB > 0 ? 176 : 90;
                PopupChoiceRowStyle.PlaceCaptions(workshopTitles[i], statuses[i], 20, titleRight, 20);
                cardPriceAreas[i].anchoredPosition = new Vector2(cost?.costB > 0 ? 0 : 86, 13);
                cardPrices[i, 0].Set(cost?.resourceA, cost?.costA ?? 0);
                cardPrices[i, 1].Set(cost?.resourceB, cost?.costB ?? 0);
                buttonPrices[i, 0].Set(cost?.resourceA, cost?.costA ?? 0);
                buttonPrices[i, 1].Set(cost?.resourceB, cost?.costB ?? 0);
            }
            RefreshProduction();
        }

        private void Select(int selected)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                cards[i].SetSelected(i == selected);
                pages[i].SetActive(i == selected);
            }
        }

        private static void ArrangeRecipe(RectTransform row, Transform parent, int index)
        {
            row.SetParent(parent, false);
            Pose(row, RecipeWidth, 126, 0, 187 - index * 136);
            if (row.TryGetComponent<Image>(out var plate))
            {
                plate.sprite = null;
                plate.type = Image.Type.Simple;
                plate.material = null;
                plate.color = index % 2 == 0 ? new Color(.17f, .14f, .195f) : new Color(.135f, .11f, .16f);
            }

            Place(row, "Title", 276, 44, -433, 41);
            Place(row, "Cart Title", 276, 44, -433, 41);
            Place(row, "Output Icon", 0, 0, -547, -25);
            Place(row, "Output Amount", 84, 46, -473, -25);
            Place(row, "Cart Icon", 0, 0, -547, -25);
            Place(row, "Cart Amount", 84, 46, -473, -25);
            if (row.Find("Accent") is Transform accent) accent.gameObject.SetActive(false);
            if (row.Find("Stock Caption") is Transform caption) caption.gameObject.SetActive(false);
            var make = (row.Find("Produce") ?? row.Find("Make Cart")) as RectTransform;
            if (make != null) {
                Pose(make, ActionWidth, 64, ProduceX, -25);
                if (make.TryGetComponent<PriceButtonLayout>(out var productionPrices)) productionPrices.wrapLabel = false;
            }
            var upgrade = row.Find("Upgrade Equipment") as RectTransform;
            if (upgrade == null) return;
            Pose(upgrade, ActionWidth, 64, UpgradeX, -25);
            if (upgrade.TryGetComponent<PriceButtonLayout>(out var upgradePrices)) upgradePrices.wrapLabel = false;
            var label = upgrade.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                Pose(label.rectTransform, 178, 48, -30, 0);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.fontSize = 22;
            }
            Place(upgrade, "Upgrade Resource", 0, 0, 70, 0);
            Place(upgrade, "Upgrade Cost", 28, 48, 105, 0);
            Place(row, "Equipment Level", ActionWidth, 40, UpgradeX, 46);
            Place(row, "Equipment Level Pips", 156, 16, UpgradeX, 19);
        }

        private void SetRecipeLabel(Text label, string source)
        {
            var previous = label.GetComponent<LocalizedText>();
            if (previous != null) previous.enabled = false;
            localized.Add((label, source));
        }

        private void RefreshLanguage()
        {
            foreach (var entry in localized) entry.Label.text = GameText.Get(entry.Source);
            RefreshConstruction();
            SelectBatch(selectedBatch);
        }

        private Text Label(Transform parent, string source, float width, float height, float x, float y, int size, Color color)
        {
            var rect = Rect(parent, source, width, height, x, y);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            if (!string.IsNullOrEmpty(source)) localized.Add((label, source));
            return label;
        }

        private static RectTransform Panel(Transform parent, string name, Image frame, float width, float height, float x, float y)
        {
            var rect = Rect(parent, name, width, height, x, y);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = frame.sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = false;
            image.pixelsPerUnitMultiplier = frame.pixelsPerUnitMultiplier;
            image.color = frame.color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Rect(Transform parent, string name, float width, float height, float x, float y)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Pose(rect, width, height, x, y);
            return rect;
        }

        private static void Place(Transform parent, string name, float width, float height, float x, float y)
        {
            if (parent.Find(name) is RectTransform rect)
                Pose(rect, width > 0 ? width : rect.rect.width, height > 0 ? height : rect.rect.height, x, y);
        }

        private static void Pose(RectTransform rect, float width, float height, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            rect.localScale = Vector3.one;
        }
    }
}
