using System.Linq;
using GameFoundation.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>Presentation only. Purchases and save state remain in GlobalStats.</summary>
    public sealed class LaboratoryUpgradeList : MonoBehaviour
    {
        public GameFoundation.MetaProgression.PortalTowerProgression portalProgression;
        public GlobalStats stats;
        public RectTransform content;
        public LaboratoryUpgradeRow rowPrefab;
        public ScrollRect scroll;
        public Text totalLabel, detailTitle, detailLevel, detailDescription, detailRequirement, detailStatus, detailCost;
        public Image detailIcon, detailCostIcon;
        public GameObject detailPrice;
        public Button researchButton;
        public Text researchLabel;
        private LaboratoryUpgradeRow[] rows;
        private LaboratoryUpgradeRow selected;
        private ILookup<string, ScientificUpgradeTable.Entry> available;
        private LocalizationService language;

        private void OnEnable()
        {
            if (researchButton != null) researchButton.onClick.AddListener(ResearchSelected);
            GlobalResourceManager.OnResourceChanged += ResourceChanged;
            GameFoundation.Quests.ContentUnlocks.Changed += Refresh;
            if (stats != null) stats.OnStatsUpdated += Refresh;
            if (portalProgression != null) portalProgression.Changed += Refresh;
            language = LocalizationService.Instance;
            if (language != null) language.LanguageChanged += Refresh;
            Refresh();
            if (scroll != null) scroll.verticalNormalizedPosition = 1;
        }
        private void OnDisable()
        {
            if (researchButton != null) researchButton.onClick.RemoveListener(ResearchSelected);
            GlobalResourceManager.OnResourceChanged -= ResourceChanged;
            GameFoundation.Quests.ContentUnlocks.Changed -= Refresh;
            if (stats != null) stats.OnStatsUpdated -= Refresh;
            if (portalProgression != null) portalProgression.Changed -= Refresh;
            if (language != null) language.LanguageChanged -= Refresh;
            language = null;
        }
        private void ResourceChanged(ResourceType _, int __) => Refresh();
        public void Refresh()
        {
            if (portalProgression != null) { RefreshPortal(); return; }
            if (stats == null || stats.UpgradeTable == null || content == null) return;
            rows ??= content.GetComponentsInChildren<LaboratoryUpgradeRow>(true);
            available = stats.UpgradeTable.Levels.Where(e => e != null && e.IsAvailable).ToLookup(e => e.GroupId);
            var groups = available.OrderBy(g => g.First().equipment == EquipmentKind.None)
                .ThenBy(g => g.Min(e => e.requiredPurchases))
                .ThenBy(g => g.First().equipment == EquipmentKind.None ? g.Key : "", System.StringComparer.Ordinal);
            foreach (var row in rows) row.gameObject.SetActive(available.Contains(row.groupId));
            int index = 0;
            foreach (var group in groups)
            {
                var row = rows.FirstOrDefault(r => r.groupId == group.Key);
                if (row == null && rowPrefab != null)
                {
                    row = Instantiate(rowPrefab, content);
                    row.name = group.Key;
                    row.groupId = group.Key;
                    rows = rows.Append(row).ToArray();
                }
                if (row == null) continue;
                var levels = group.OrderBy(e => e.level).ToArray();
                var next = levels.FirstOrDefault(e => !stats.HasUpgrade(e)) ?? levels.Last();
                row.gameObject.SetActive(true);
                row.transform.SetSiblingIndex(index++);
                row.Bind(this);
                row.Refresh(next, levels.Count(stats.HasUpgrade), levels.Length, stats);
            }
            totalLabel.text = Tr("laboratory.total", GameFoundation.Localization.GameText.Get("Изучено улучшений")) + ": " + stats.PurchasedUpgradeCount + " / " + available.Sum(group => group.Count());
            if (selected == null || !selected.gameObject.activeSelf)
                selected = rows.Where(r => r.gameObject.activeSelf).OrderBy(r => r.transform.GetSiblingIndex()).FirstOrDefault();
            if (selected != null) Select(selected);
            else
            {
                detailTitle.text = GameFoundation.Localization.GameText.Get("Исследования пока не открыты");
                detailLevel.text = detailDescription.text = detailRequirement.text = detailStatus.text = "";
                detailPrice.SetActive(false); detailIcon.enabled = false;
            }
        }
        public string Title(ScientificUpgradeTable.Entry entry) => portalProgression != null || entry.equipment != EquipmentKind.None ? entry.title :
            Tr("laboratory.group." + entry.GroupId, string.IsNullOrEmpty(entry.groupTitle) ? entry.title : entry.groupTitle);
        public void Select(LaboratoryUpgradeRow row)
        {
            if (row.Entry == null) return;
            selected = row;
            foreach (var item in rows)
                if (item.gameObject.activeSelf && item.Entry != null) item.SetSelected(item == row);
            if (portalProgression != null) { SelectPortal(row); RefreshResearch(row); return; }
            var entry = row.Entry;
            var levels = available[entry.GroupId];
            detailTitle.text = Title(entry);
            detailLevel.text = Tr("laboratory.learned_levels", GameFoundation.Localization.GameText.Get("Изучено уровней")) + ": " + levels.Count(stats.HasUpgrade) + " / " + levels.Count();
            bool equipment = entry.equipment != EquipmentKind.None;
            detailDescription.text = equipment ? EquipmentDescription(entry, row.IsComplete) : Tr("skill." + entry.id + ".description", entry.description);
            ResourceIconSizing.Apply(detailIcon, entry.icon);
            detailIcon.enabled = entry.icon != null;
            detailRequirement.text = equipment ? "" : Tr("laboratory.requirement", GameFoundation.Localization.GameText.Get("Нужно изучить улучшений")) + ": " + entry.requiredPurchases +
                "\n" + Tr("laboratory.already", GameFoundation.Localization.GameText.Get("Уже изучено")) + ": " + stats.PurchasedUpgradeCount;
            detailPrice.SetActive(true);
            ResourceIconSizing.Apply(detailCostIcon, entry.costResource != null ? entry.costResource.resourceIcon : null);
            detailCost.text = entry.cost.ToString();
            detailStatus.text = row.IsComplete ? Tr("laboratory.maximum", GameFoundation.Localization.GameText.Get("Все уровни этого улучшения изучены")) :
                !stats.IsUpgradeUnlocked(entry) ? Tr("laboratory.unlock_hint", GameFoundation.Localization.GameText.Get("Изучайте другие улучшения, чтобы открыть этот уровень")) :
                row.CanPurchase ? string.Empty :
                Tr("laboratory.no_resources", GameFoundation.Localization.GameText.Get("Не хватает ресурсов"));
            detailStatus.color = row.statusLabel.color;
            RefreshResearch(row);
        }
        private static string EquipmentDescription(ScientificUpgradeTable.Entry entry, bool complete)
        {
            string stat = entry.equipment switch
            {
                EquipmentKind.Cart => Tr("laboratory.equipment.speed", "Скорость телег"),
                EquipmentKind.LeatherArmor or EquipmentKind.IronArmor => Tr("laboratory.equipment.health", "Дополнительное здоровье от доспехов"),
                _ => Tr("laboratory.equipment.damage", "Урон этого оружия")
            };
            int current = EquipmentUpgrades.Level(entry.equipment) * (int)entry.effectValue;
            return stat + "\n+" + current + "%" + (complete ? "" : " → +" + (current + (int)entry.effectValue) + "%");
        }
        private void ResearchSelected()
        {
            if (selected != null && selected.CanPurchase) Purchase(selected.Entry.id);
        }
        private void RefreshResearch(LaboratoryUpgradeRow row)
        {
            if (researchButton == null) return;
            researchLabel.text = Tr("laboratory.research", "Исследовать");
            researchButton.interactable = row.CanPurchase;
            BaseDisabledButtonHint.Set(researchButton, row.PurchaseBlock);
            detailCost.color = row.costLabel.color;
            detailCostIcon.gameObject.SetActive(!row.IsComplete);
            detailCost.gameObject.SetActive(!row.IsComplete);
            researchButton.GetComponent<GameFoundation.UI.PriceButtonLayout>()?.Refresh();
        }
        public bool Purchase(string id)
        {
            bool purchased = portalProgression != null ? portalProgression.Purchase(id) : stats != null && stats.TryPurchaseUpgrade(id);
            Refresh();
            return purchased;
        }
        public static string Tr(string key, string fallback)
        {
            string value = LocalizationService.Instance != null ? LocalizationService.Instance.Get(key) : key;
            return value == key ? fallback : value;
        }
        private bool English => LocalizationService.Instance != null && LocalizationService.Instance.Language == "en";
        private string Text(string ru, string en) => English ? en : ru;
        private void RefreshPortal()
        {
            if (content == null || portalProgression.Balance == null) return;
            rows ??= content.GetComponentsInChildren<LaboratoryUpgradeRow>(true);
            var upgrades = portalProgression.Balance.upgrades;
            foreach (var row in rows) row.gameObject.SetActive(upgrades.Any(u => u.id == row.groupId));
            int index = 0;
            foreach (var upgrade in upgrades)
            {
                var row = rows.FirstOrDefault(r => r.groupId == upgrade.id);
                if (row == null && rowPrefab != null)
                {
                    row = Instantiate(rowPrefab, content);
                    row.name = upgrade.id; row.groupId = upgrade.id;
                    rows = rows.Append(row).ToArray();
                }
                if (row == null) continue;
                row.gameObject.SetActive(true); row.transform.SetSiblingIndex(index++); row.Bind(this);
                int rank = portalProgression.Rank(upgrade.id);
                var entry = new ScientificUpgradeTable.Entry { id = upgrade.id, groupId = upgrade.id,
                    title = Text(upgrade.title, upgrade.englishTitle), description = Text(upgrade.description, upgrade.englishDescription),
                    icon = upgrade.icon, cost = 1, level = portalProgression.IsComplete(upgrade) ? rank : rank + 1 };
                row.Refresh(entry, rank, upgrade.maximumRank, null);
            }
            totalLabel.text = Text(GameFoundation.Localization.GameText.Get("Уровень башни: "), "Tower level: ") + portalProgression.Level +
                Text(GameFoundation.Localization.GameText.Get("  ·  Очки улучшений: "), "  ·  Upgrade points: ") + portalProgression.LevelPoints;
            var availableButtons = rows.Where(r => r.gameObject.activeSelf && r.purchaseButton.interactable)
                .OrderBy(r => r.transform.GetSiblingIndex()).Select(r => r.purchaseButton).ToArray();
            for (int i = 0; i < availableButtons.Length; i++)
            {
                availableButtons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = availableButtons[(i + availableButtons.Length - 1) % availableButtons.Length],
                    selectOnDown = availableButtons[(i + 1) % availableButtons.Length] };
            }
            if (selected == null || !selected.gameObject.activeSelf || selected.IsComplete)
                selected = rows.FirstOrDefault(r => r.gameObject.activeSelf && !r.IsComplete &&
                    portalProgression.IsUnlocked(portalProgression.Balance.Find(r.groupId))) ?? rows.FirstOrDefault(r => r.gameObject.activeSelf);
            if (selected != null) Select(selected);
        }
        private void SelectPortal(LaboratoryUpgradeRow row)
        {
            var upgrade = portalProgression.Balance.Find(row.Entry.id);
            int rank = portalProgression.Rank(upgrade.id);
            detailTitle.text = row.Entry.title;
            detailLevel.text = Text(GameFoundation.Localization.GameText.Get("Улучшений: "), "Upgrades: ") + rank +
                (upgrade.maximumRank > 0 ? " / " + upgrade.maximumRank : " / ∞");
            detailDescription.text = row.Entry.description;
            ResourceIconSizing.Apply(detailIcon, upgrade.icon); detailIcon.enabled = upgrade.icon != null;
            detailRequirement.text = Text(GameFoundation.Localization.GameText.Get("Очков уровня: "), "Level points: ") + portalProgression.LevelPoints +
                (upgrade.requiresAttack && !portalProgression.CanAttack ? Text(GameFoundation.Localization.GameText.Get("\nСначала откройте стрельбу башни."), "\nUnlock tower attacks first.") : "");
            detailPrice.SetActive(true);
            ResourceIconSizing.Apply(detailCostIcon, portalProgression.Balance.levelPointIcon);
            detailCost.text = "1";
            detailStatus.text = row.IsComplete ? Text(GameFoundation.Localization.GameText.Get("Все уровни улучшения получены"), "Upgrade fully learned") :
                !portalProgression.IsUnlocked(upgrade) ? Text(GameFoundation.Localization.GameText.Get("Сначала откройте стрельбу башни"), "Unlock tower attacks first") :
                Text(GameFoundation.Localization.GameText.Get("Выберите улучшение слева. Цена – одно очко уровня."), "Choose an upgrade on the left. Cost: one level point.");
            detailStatus.color = row.statusLabel.color;
        }
    }
}
