using GameFoundation.MetaProgression;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class PortalPopupView
    {
        private Button aidEntry, aidConfirm;
        private RectTransform aidOverlay, aidControls;
        private int requestedPeople, requestedCarts;
        private bool submittingAid;
        private static PortalPopupView aidOwner;
        internal static bool AidChoiceActive => aidOwner != null && aidOwner.isActiveAndEnabled &&
            aidOwner.aidOverlay != null;

        internal void InstallCrownAid(RectTransform party)
        {
            var panel = FieldControls.Panel(party, "Crown Aid Entry");
            aidEntry = FieldControls.Bind(panel, "Request", OpenCrownAid);
            GameFoundation.Quests.QuestTutorialArrow.Attach(aidEntry, () =>
                GameFoundation.Quests.RequiredTutorialProgress.StoryActive && DayCycleService.Instance?.EnteredToday == false &&
                aidOverlay == null && reconOverlay == null && aidEntry.gameObject.activeInHierarchy, pointFromLeft: true);
        }

        internal bool RefreshCrownAidEntry()
        {
            bool available = CartRecoveryService.OffersAid;
            aidEntry.gameObject.SetActive(available);
            aidEntry.interactable = CartRecoveryService.CanRequest;
            aidEntry.GetComponentInChildren<TMP_Text>(true).text = Tr("portal.aid.request", "Запросить помощь у короны");
            aidOwner = this;
            return available;
        }

        private void OpenCrownAid()
        {
            if (aidOverlay != null || reconOverlay != null || !CartRecoveryService.CanRequest) return;
            requestedPeople = DayCycleService.MissingExpeditionResidents;
            requestedCarts = DayCycleService.MissingExpeditionCarts;
            aidOverlay = ReconRect(transform, "Crown aid overlay", Vector2.zero, Vector2.zero);
            aidOverlay.anchorMin = Vector2.zero;
            aidOverlay.anchorMax = Vector2.one;
            aidOverlay.SetAsLastSibling();
            aidOverlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
            var window = FieldControls.Dialog(aidOverlay, "", 700, 438, () => CloseCrownAid(true));
            aidControls = FieldControls.Panel(window, "Crown Aid Controls");
            BindAidRow("Human", true);
            BindAidRow("Cart", false);
            aidConfirm = FieldControls.Bind(aidControls, "Confirm", SubmitAid);
            var group = closeButton.transform.parent.GetComponent<CanvasGroup>();
            if (group != null) group.interactable = false;
            RefreshCrownAid();
            PopupMotion.ShowDimmed(aidOverlay.gameObject);
            var firstControl = aidConfirm.interactable ? aidConfirm.transform : aidControls.Find("Human/Increase");
            EventSystem.current?.SetSelectedGameObject(firstControl.gameObject);
        }

        private void BindAidRow(string name, bool human)
        {
            var row = aidControls.Find(name);
            void Adjust(int by)
            {
                ref int amount = ref (human ? ref requestedPeople : ref requestedCarts);
                amount = (int)System.Math.Clamp((long)amount + by, 0L, int.MaxValue);
                RefreshCrownAid();
            }
            FieldControls.Bind(row, "Decrease", () => Adjust(-1));
            FieldControls.Bind(row, "Increase", () => Adjust(1));
        }

        private void RefreshCrownAid()
        {
            if (aidOverlay == null || aidControls == null || aidConfirm == null || submittingAid) return;
            if (!CartRecoveryService.CanRequest) { CloseCrownAid(true); return; }
            aidControls.parent.Find("Title").GetComponent<TMP_Text>().text = Tr("portal.aid.title", "Помощь короны");
            aidControls.Find("Explanation").GetComponent<TMP_Text>().text = Tr("portal.aid.terms",
                "За каждого человека и каждую телегу к ближайшей дани добавится одна единица магической руды.");
            SetAidRow("Human", requestedPeople);
            SetAidRow("Cart", requestedCarts);
            long amount = (long)requestedPeople + requestedCarts;
            aidControls.Find("Debt/Name").GetComponent<TMP_Text>().text = Tr("portal.aid.debt", "Прибавка к дани");
            aidControls.Find("Debt/Amount").GetComponent<TMP_Text>().text = "+" + amount;
            aidConfirm.GetComponentInChildren<TMP_Text>().text = Tr("portal.aid.confirm", "Попросить");
            aidConfirm.interactable = amount > 0;
            FieldControls.ConfineNavigation(aidControls.parent.GetComponentsInChildren<Button>());
        }

        private void SetAidRow(string id, int amount)
        {
            var row = aidControls.Find(id);
            row.Find("Name").GetComponent<TMP_Text>().text = ResourceCatalog.Find(id).DisplayName;
            row.Find("Amount").GetComponent<TMP_Text>().text = amount.ToString();
            row.Find("Decrease").GetComponent<Button>().interactable = amount > 0;
        }

        private void SubmitAid()
        {
            if (aidOverlay == null || submittingAid || !aidConfirm.interactable) return;
            ResidentAdmissionWarning.BeforeAccept(requestedPeople, aidOverlay, aidConfirm, RequestAid);
        }

        private void RequestAid()
        {
            if (aidOverlay == null || submittingAid || !aidConfirm.interactable) return;
            submittingAid = true;
            try
            {
                if (CartRecoveryService.Request(requestedPeople, requestedCarts, (RectTransform)aidConfirm.transform,
                    (RectTransform)aidControls.Find("Debt/Amount")))
                    CloseCrownAid(true);
            }
            finally { submittingAid = false; }
            Refresh();
        }

        private void CloseCrownAid(bool focus)
        {
            if (aidOverlay == null) return;
            aidOverlay.gameObject.SetActive(false);
            Destroy(aidOverlay.gameObject);
            aidOverlay = null;
            aidControls = null;
            aidConfirm = null;
            var group = closeButton.transform.parent.GetComponent<CanvasGroup>();
            if (group != null) group.interactable = true;
            if (focus) EventSystem.current?.SetSelectedGameObject(
                CartRecoveryService.CanRequest ? aidEntry.gameObject : travelButton.IsInteractable() ? travelButton.gameObject : closeButton.gameObject);
        }
    }
}
