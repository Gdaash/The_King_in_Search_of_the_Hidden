using System;
using GameFoundation.Localization;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class ResidentAdmissionWarning : MonoBehaviour
    {
        [SerializeField] private LocalizedText title, question;
        [SerializeField] private Button yes, no, close;
        private static ResidentAdmissionWarning current;
        private CanvasGroup ownerGroup;
        private bool ownerWasInteractable;
        private Button origin;
        private Action accept;

        internal static bool IsOpen => current != null && current.isActiveAndEnabled;

        internal static void BeforeAccept(int people, Transform owner, Button source, Action onAccept)
        {
            if (IsOpen) return;
            var stock = GlobalResourceManager.Instance;
            if (stock == null) return;
            if (people == 0 || (long)stock.GetResourceAmount(ResourceCatalog.Find("Human")) +
                BaseResourceFeedback.PendingResidents + people <= HousingDistrict.Capacity)
            {
                onAccept();
                return;
            }

            Show(owner, source, people == 1 ? "housing.admission.one" : "housing.admission.many", onAccept);
        }

        internal static void Cancel() => current?.Finish(false);

        internal static void Show(Transform owner, Button source, string questionKey, Action onAccept, string titleKey = "housing.admission.title")
        {
            if (IsOpen) return;
            var prefab = Resources.Load<ResidentAdmissionWarning>("UI/Resident Admission Warning");
            var warning = Instantiate(prefab, owner, false);
            current = warning;
            warning.origin = source;
            warning.accept = onAccept;
            if (!owner.TryGetComponent(out warning.ownerGroup))
                warning.ownerGroup = owner.gameObject.AddComponent<CanvasGroup>();
            warning.ownerWasInteractable = warning.ownerGroup.interactable;
            warning.ownerGroup.interactable = false;
            warning.title.SetKey(titleKey);
            warning.question.SetKey(questionKey);
            warning.yes.onClick.AddListener(() => warning.Finish(true));
            warning.no.onClick.AddListener(() => warning.Finish(false));
            warning.close.onClick.AddListener(() => warning.Finish(false));
            PopupMotion.ShowDimmed(warning.gameObject);
            EventSystem.current?.SetSelectedGameObject(warning.no.gameObject);
        }

        private void Finish(bool confirmed)
        {
            if (current != this) return;
            var action = accept;
            var source = origin;
            gameObject.SetActive(false);
            if (source == null || !source.isActiveAndEnabled) return;
            EventSystem.current?.SetSelectedGameObject(source.gameObject);
            if (confirmed) action();
        }

        private void OnDisable()
        {
            if (current != this) return;
            current = null;
            accept = null;
            if (ownerGroup != null) ownerGroup.interactable = ownerWasInteractable;
            Destroy(gameObject);
        }
    }
}
