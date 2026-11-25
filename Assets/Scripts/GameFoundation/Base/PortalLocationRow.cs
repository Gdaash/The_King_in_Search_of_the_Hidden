using GameFoundation.MetaProgression;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class PortalLocationRow : MonoBehaviour
    {
        public PortalLocationDefinition location;
        public Button button;
        public Image surface, border, selection, lockIcon;
        public Text title, status;
        public GameObject demoOverlay;
        private PortalPopupView owner;
        private PopupChoiceRowStyle rowStyle;

        private void OnEnable()
        {
            button.onClick.RemoveListener(Choose);
            button.onClick.AddListener(Choose);
        }
        public void Bind(PortalPopupView view) => owner = view;
        private void Choose() => owner?.Select(location);
        private void OnDisable() => button.onClick.RemoveListener(Choose);

        public void Refresh(PortalLocationDefinition current)
        {
            // Locked destinations remain selectable so their requirements can be inspected.
            button.interactable = true;
            if (rowStyle == null)
            {
                surface.enabled = false;
                if (selection != null) selection.enabled = false;
                status.fontSize = 22;
                title.fontSize = Mathf.Max(22, title.fontSize - 1);
                rowStyle = new PopupChoiceRowStyle(button, border);
                ConfigureDetails();
            }
            bool unlocked = PortalProgression.IsUnlocked(location);
            title.text = PortalProgression.Name(location);
            title.color = unlocked ? new Color(.94f, .91f, .82f) : new Color(.68f, .63f, .72f);
            (status.text, status.color) = PopupChoiceRowStyle.PurchaseStatus(unlocked, true, false, portal: true);
            if (!unlocked)
                status.text = $"{PortalProgression.OpenedHexes(PortalProgression.PreviousDestination(location))} / {PortalProgression.HexesRequired}";
            if (lockIcon != null) lockIcon.enabled = !unlocked;
            PopupChoiceRowStyle.PlaceCaptions(title, status, 64, 18, 18);
            BaseDisabledButtonHint.Set(button, BaseDisabledButtonHint.Reason.PortalLevel,
                actionDetail: unlocked ? null : PortalPopupView.AccessRequirement(location));
            if (demoOverlay != null) demoOverlay.SetActive(false);
            rowStyle.SetSelected(current == location);
        }

        private void ConfigureDetails()
        {
            if (lockIcon != null)
            {
                lockIcon.sprite = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme").lockIconSprite;
                ResourceIconSizing.Apply(lockIcon, lockIcon.sprite);
                PlaceLeft(lockIcon.rectTransform, 34, 0);
            }
        }

        private static void PlaceLeft(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
        }
    }
}
