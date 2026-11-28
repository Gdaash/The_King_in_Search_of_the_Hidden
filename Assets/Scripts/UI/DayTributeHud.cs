using GameFoundation.Base;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.Quests;
using GameFoundation.Saves;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DayTributeHud : MonoBehaviour
{
    [SerializeField] private QuestDefinition tribute;
    [SerializeField] private RectTransform badge, dragon;
    [SerializeField] private Button tributeFocus;
    [SerializeField] private Image oreIcon;
    [SerializeField] private TMP_Text tributeTitle, tributeAmount, tributeDays;

    private Vector2 restingPosition;
    private int tributeInFlight;
    private (int slot, int deadline) tributePeriod;
    private int shownTributeAmount = -1, shownTributeDays = -1;
    private int tributeHintDays = -1, tributeHintResidents, tributeHintCarts;
    private string tributeLanguage;
    private static DayTributeHud active;

    private void Awake() => restingPosition = dragon.anchoredPosition;

    private void OnEnable()
    {
        active = this;
        RoyalTributeService.AidDebtAdded += FlyAidDebt;
        Refresh();
    }

    private void OnDisable()
    {
        RoyalTributeService.AidDebtAdded -= FlyAidDebt;
        if (active == this) active = null;
    }

    internal static Image FindCounter(ResourceType resource) =>
        active != null && active.oreIcon.isActiveAndEnabled && active.tribute.requirements[0].resource == resource
            ? active.oreIcon : null;

    private void FlyAidDebt(int amount, RectTransform origin)
    {
        if (!oreIcon.isActiveAndEnabled) return;
        var ore = tribute.requirements[0].resource;
        foreach (var hud in FindObjectsByType<ResourceUI>(FindObjectsSortMode.None))
        {
            if (!hud.DisplaysGlobalResources || hud.GetResourceIcon(ore) is not Image stock) continue;
            var period = tributePeriod;
            tributeInFlight += amount;
            BaseResourceFeedback.FlyBetween(ore.resourceIcon, -amount, origin != null ? origin : stock.rectTransform,
                oreIcon.rectTransform, stock, hud.FlightLayer, () =>
                {
                    if (this != null && tributePeriod == period) tributeInFlight -= amount;
                });
            break;
        }
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        int deadline = RoyalTributeService.Deadline(tribute);
        var period = (SaveSlotPrefs.SelectedSlot, deadline);
        if (tributePeriod != period) { tributePeriod = period; tributeInFlight = 0; }
        bool visible = deadline > 0;
        if (badge.gameObject.activeSelf != visible)
        {
            badge.gameObject.SetActive(visible);
            dragon.anchoredPosition = visible
                ? restingPosition + Vector2.up * (badge.anchoredPosition.y + badge.rect.height)
                : restingPosition;
        }
        if (!visible) return;

        int amount = RoyalTributeService.Required(tribute, tribute.requirements[0]) - tributeInFlight;
        int days = Mathf.Max(0, deadline - (DayCycleService.Instance?.Day ?? 1));
        if (shownTributeAmount != amount) { shownTributeAmount = amount; tributeAmount.text = amount.ToString(); }
        if (shownTributeDays != days) { shownTributeDays = days; tributeDays.text = days.ToString(); }
        string language = LocalizationService.Instance?.Language ?? "ru";
        bool languageChanged = tributeLanguage != language;
        if (languageChanged)
        {
            tributeLanguage = language;
            tributeTitle.text = language switch
            {
                "ru" => "Дань", "de" => "Tribut", "fr" => "Tribut", "it" => "Tributo",
                "es-ES" => "Tributo", "pt-BR" => "Tributo", "zh-Hans" => "贡赋", _ => "Tribute"
            };
        }
        int residents = RoyalTributeService.ResidentDebt;
        int carts = RoyalTributeService.CartDebt;
        if (tributeHintDays != days || tributeHintResidents != residents || tributeHintCarts != carts || languageChanged)
        {
            tributeHintDays = days;
            tributeHintResidents = residents;
            tributeHintCarts = carts;
            bool russian = language == "ru";
            string dayWord = days % 100 is >= 11 and <= 14 ? "дней" :
                days % 10 == 1 ? "день" : days % 10 is >= 2 and <= 4 ? "дня" : "дней";
            string detail = russian
                ? $"Дань королю: через {days} {dayWord}\n\nШтраф при нехватке руды: конфискация всех запасов (у вас останутся телеги и люди).\nА также вы потеряете {tribute.penaltyAmount} влияния."
                : $"Royal tribute: in {days} {(days == 1 ? "day" : "days")}\n\nIf ore is short, your supplies are seized (you keep your carts and people).\nYou also lose {tribute.penaltyAmount} influence.";
            if (residents > 0) detail += TributeTooltip.Surcharge(residents, "TributeAidPeopleIcon", russian);
            if (carts > 0) detail += TributeTooltip.Surcharge(carts, "TributeAidCartIcon", russian);
            BaseDisabledButtonHint.Set(tributeFocus,
                BaseDisabledButtonHint.Reason.Resources, actionDetail: detail,
                inlineIcons: TributeTooltip.Icons(tribute.requirements[0].resource), extraBottomPadding: 8f, aboveTarget: true);
        }
    }
}
