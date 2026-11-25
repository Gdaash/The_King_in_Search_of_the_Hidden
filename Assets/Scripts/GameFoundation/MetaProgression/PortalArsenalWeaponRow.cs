using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
namespace GameFoundation.MetaProgression
{
    public sealed class PortalArsenalWeaponRow : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public UnityEngine.UI.Button button;
        public UnityEngine.UI.Image icon;
        public TMP_Text title, state;
        public GameFoundation.UI.UnifiedButtonFeedback feedback;
        private PortalArsenalPopup popup;
        private PortalTowerBalance.Weapon weapon;
        public PortalTowerBalance.Weapon Weapon => weapon;
        private bool dragging;
        private int lastDragFrame = -1;
        private PopupChoiceRowStyle rowStyle;
        private PopupChoicePrice price;
        private UnityEngine.UI.Image challengeLock;
        private TMP_Text challengeCount;
        private UnityEngine.UI.Image challengeShade;

        internal void SetPurchase(PortalArsenalCatalog.Entry entry, bool unlocked)
        {
            title.gameObject.SetActive(false);
            state.gameObject.SetActive(false);
            bool showPrice = !unlocked && entry?.requirement == PortalArsenalCatalog.Requirement.Resource;
            if (showPrice) price ??= new PopupChoicePrice((RectTransform)button.transform, state.font, 16);
            price?.Set(showPrice ? entry.resource : null, showPrice ? entry.amount : 0);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(showPrice ? 0 : .5f, .5f);
            icon.rectTransform.anchoredPosition = new Vector2(showPrice ? 40 : 0, 0);
            bool locked = !unlocked && !PortalArsenalProgress.MeetsPrerequisites(entry);
            if (locked && challengeShade == null)
            {
                challengeShade = new GameObject("Challenge shade", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                challengeShade.transform.SetParent(button.transform, false);
                challengeShade.rectTransform.anchorMin = Vector2.zero;
                challengeShade.rectTransform.anchorMax = Vector2.one;
                challengeShade.rectTransform.offsetMin = Vector2.one * 6;
                challengeShade.rectTransform.offsetMax = Vector2.one * -6;
                challengeShade.color = new Color32(17, 13, 23, 200);
                challengeShade.raycastTarget = false;
                challengeLock = new GameObject("Challenge lock", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                challengeLock.transform.SetParent(challengeShade.transform, false);
                challengeLock.rectTransform.anchoredPosition = new Vector2(-16, 0);
                ResourceIconSizing.Apply(challengeLock, Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme").lockIconSprite);
                challengeLock.raycastTarget = false;
                challengeCount = new GameObject("Remaining enhancements", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                challengeCount.transform.SetParent(challengeShade.transform, false);
                challengeCount.rectTransform.sizeDelta = new Vector2(42, 32);
                challengeCount.rectTransform.anchoredPosition = new Vector2(16, 0);
                challengeCount.font = state.font; challengeCount.fontSize = 22;
                challengeCount.alignment = TextAlignmentOptions.Center; challengeCount.raycastTarget = false;
            }
            if (challengeShade != null)
            {
                challengeShade.gameObject.SetActive(locked);
                int remaining = PortalArsenalProgress.RemainingEnhancements(entry);
                challengeCount.gameObject.SetActive(remaining > 0);
                challengeCount.text = remaining.ToString();
                challengeLock.rectTransform.anchoredPosition = new Vector2(remaining > 0 ? -16 : 0, 0);
                challengeShade.transform.SetAsLastSibling();
            }
            var hint = PortalArsenalProgress.PrerequisiteHint(entry);
            var definition = popup.Balance.FindWeapon(weapon);
            string caption = definition != null ? PortalArsenalPopup.WeaponTitle(definition) : title.text;
            GameFoundation.Base.BaseDisabledButtonHint.Set(button, GameFoundation.Base.BaseDisabledButtonHint.Reason.Research,
                actionDetail: locked && !string.IsNullOrEmpty(hint) ? caption + "\n" + hint : caption);
        }

        internal void SetSelected(bool selected)
        {
            if (!popup.IsBaseArsenal)
            {
                feedback.Toggled = selected;
                return;
            }
            rowStyle ??= new PopupChoiceRowStyle(button, (UnityEngine.UI.Image)button.targetGraphic);
            rowStyle.SetSelected(selected);
        }
        public void Bind(PortalArsenalPopup view, PortalTowerBalance.Weapon value)
        {
            popup = view; weapon = value;
            button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => { if (!dragging && Time.frameCount > lastDragFrame) popup.ClickWeapon(weapon); });
        }
        public void OnPointerEnter(PointerEventData data) { if (popup != null && !popup.IsBaseArsenal) popup.PreviewWeapon(weapon); }
        public void OnSelect(BaseEventData data) { if (popup != null && !popup.IsBaseArsenal) popup.PreviewWeapon(weapon); }
        public void OnBeginDrag(PointerEventData data) { dragging = popup != null && popup.weaponSlots != null && popup.weaponSlots.BeginDrag(weapon, data); }
        public void OnDrag(PointerEventData data) { if (dragging) popup.weaponSlots.MoveDrag(data); }
        public void OnEndDrag(PointerEventData data) { if (dragging) { popup.weaponSlots.EndDrag(); lastDragFrame = Time.frameCount; } dragging = false; }
    }
}
