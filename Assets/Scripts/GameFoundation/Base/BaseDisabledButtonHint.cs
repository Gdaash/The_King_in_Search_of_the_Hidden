using GameFoundation.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    /// <summary>Explains the actual availability state without making disabled buttons clickable.</summary>
    public sealed class BaseDisabledButtonHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public enum Reason { Resources, Housing, Refugees, Residents, MilitaryCapacity, Weapons, Warriors, Maximum, Research, Quest, Demo, TravelUsed, PortalLevel, Busy, ForagingUsed, NoHunger, Coop, Tannery, MagicTower, ArcheryRange }
        public static readonly string[] Russian = { "Недостаточно ресурсов", "Нет свободных домов", "Нет ожидающих беженцев", "Нет доступных жителей", "Нет свободных мест для воинов", "Недостаточно оружия", "Нет воинов для разоружения", "Достигнут максимальный уровень", "Изучите больше улучшений для разблокировки", "Сначала выполните необходимое задание", "Недоступно в демо", "Сегодня переход уже использован", "Требуется улучшение портала", "Дождитесь возвращения жителей", "Поиск еды уже использован сегодня", "Еды достаточно, поиски не требуются", "Постройте курятник", "Постройте дубильню", "Постройте магическую башню", "Улучшите стрельбище" };
        public static readonly string[] English = { "Not enough resources", "No vacant housing", "No refugees are waiting", "No residents available", "No room for more warriors", "Not enough weapons", "No warriors to disarm", "Maximum level reached", "Research more upgrades to unlock this", "Complete the required quest first", "Unavailable in the demo", "Travel has already been used today", "Upgrade the portal first", "Wait for the residents to return", "Foraging has already been used today", "There is enough food; foraging is not needed", "Build a chicken coop", "Build a tannery", "Build the Magic Tower", "Upgrade the range" };
        public static string Key(Reason reason) => "base.disabled." + reason.ToString().ToLowerInvariant();
        private Button button;
        private Reason reason;
        private bool hovering;
        private string shown;
        private string actionDetail;
        private TMPro.TMP_SpriteAsset inlineIcons;
        private string reasonText;
        private float bottomPadding;
        private bool aboveTarget;
        private static BaseDisabledButtonHint owner;

        public static void Set(Button button, Reason reason, string actionDetail = null, string reasonText = null, TMPro.TMP_SpriteAsset inlineIcons = null, float extraBottomPadding = 0, bool aboveTarget = false)
        {
            if (button == null) return;
            var hint = button.GetComponent<BaseDisabledButtonHint>() ?? button.gameObject.AddComponent<BaseDisabledButtonHint>();
            hint.button = button; hint.reason = reason; hint.actionDetail = actionDetail; hint.reasonText = reasonText; hint.inlineIcons = inlineIcons; hint.bottomPadding = extraBottomPadding;
            hint.aboveTarget = aboveTarget;
        }
        private static readonly System.Collections.Generic.Dictionary<string, TMPro.TMP_SpriteAsset> resourceIcons = new();

        internal static void SetRefund(Button button, Reason reason, string detail, params (ResourceType resource, int amount)[] refunds)
        {
            var icons = new System.Collections.Generic.List<TMPro.TMP_SpriteAsset>();
            var pieces = new System.Collections.Generic.List<string>();
            foreach (var (resource, amount) in refunds)
            {
                if (resource == null || amount <= 0 || resource.resourceIcon == null) continue;
                if (!resourceIcons.TryGetValue(resource.Id, out var icon))
                    resourceIcons[resource.Id] = icon = TributeTooltip.Make(resource.resourceIcon, "Refund" + resource.Id + "Icon");
                icons.Add(icon);
                // The tooltip reading font has an ascent of 0.8 em. Match the normal 2x Canvas icon size.
                string iconSize = (resource.resourceIcon.rect.height * 2.5f).ToString(System.Globalization.CultureInfo.InvariantCulture);
                pieces.Add($"+{amount} <size={iconSize}><sprite name=\"Refund{resource.Id}Icon\"></size>");
            }
            TMPro.TMP_SpriteAsset inline = null;
            if (icons.Count > 0)
            {
                string key = "refund:" + string.Join(",", System.Array.ConvertAll(refunds, refund => refund.resource != null && refund.amount > 0 ? refund.resource.Id : ""));
                if (!resourceIcons.TryGetValue(key, out inline))
                {
                    inline = Instantiate(icons[0]);
                    inline.fallbackSpriteAssets = icons.GetRange(1, icons.Count - 1);
                    resourceIcons[key] = inline;
                }
                detail += "\n" + string.Join("   ", pieces);
            }
            Set(button, reason, actionDetail: detail, inlineIcons: inline);
        }

        public void OnPointerEnter(PointerEventData _) { hovering = true; Refresh(); }
        public void OnPointerExit(PointerEventData _) { hovering = false; Hide(); }
        public void OnSelect(BaseEventData _) { hovering = true; Refresh(); }
        public void OnDeselect(BaseEventData _) { hovering = false; Hide(); }
        private void Update() { if (hovering) Refresh(); }
        private void Refresh()
        {
            if (GameFoundation.UI.CraftButtonProgress.IsBusy(button) || GameFoundation.Quests.QuestTutorialArrow.HasRequiredHint(button)) { Hide(); return; }
            if (button == null || !button.gameObject.activeInHierarchy) { Hide(); return; }
            var language = LocalizationService.Instance;
            string key = Key(reason), text = reasonText ?? language?.Get(key);
            if (string.IsNullOrEmpty(text) || text == key) text = language?.Language == "en" ? English[(int)reason] : Russian[(int)reason];
            if (button.interactable) text = actionDetail;
            else if (!string.IsNullOrEmpty(actionDetail)) text = actionDetail + "\n" + text;
            if (string.IsNullOrEmpty(text)) { Hide(); return; }
            if (TooltipManager.Instance == null) return;
            if (shown == text && owner == this) return;
            BuildingConstructionTooltip.Instance?.Hide();
            TooltipManager.Instance.Show(text, (RectTransform)transform, alwaysBelow: !aboveTarget, aboveTargetCanvas: true, inlineIcons: inlineIcons, extraBottomPadding: bottomPadding, alwaysAbove: aboveTarget);
            owner = this; shown = text;
        }
        private void Hide()
        {
            if (owner == this) { TooltipManager.Instance?.Hide(); owner = null; }
            shown = null;
        }
        private void OnDisable() { hovering = false; Hide(); }
    }
}
