using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace GameFoundation.Quests
{
    internal sealed class QuestTutorialArrow : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ISubmitHandler
    {
        private Func<bool> visible;
        private Image arrow;
        private bool fromLeft;
        private TutorialCatalog.Step step;
        private bool pressed;
        private float resumeAt;
        private readonly TutorialHintBubble hint = new();
        public void OnPointerDown(PointerEventData _) { pressed = true; hint.Hide(); }
        public void OnPointerUp(PointerEventData _) { pressed = false; resumeAt = Time.unscaledTime + .12f; }
        public void OnSubmit(BaseEventData _) { resumeAt = Time.unscaledTime + .2f; hint.Hide(); }
        private void OnDisable() { pressed = false; hint.Hide(); }
        private void OnDestroy() => hint.Dispose();

        private void ShowHint(RectTransform tip)
        {
            if (step == null || string.IsNullOrEmpty(step.Text) || pressed || Time.unscaledTime < resumeAt) { hint.Hide(); return; }
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var area = (RectTransform)canvas.transform;
            Vector2 pos = area.InverseTransformPoint(tip.position);
            ((RectTransform)transform).GetWorldCorners(hint.Corners);
            float top = area.InverseTransformPoint(hint.Corners[2]).y;
            float bottom = area.InverseTransformPoint(hint.Corners[0]).y;
            hint.Show(area, step.Text, pos.x, Mathf.Max(top, pos.y + tip.rect.height * .5f), bottom);
        }
        internal static bool HasRequiredHint(Button button) => button != null && button.IsInteractable() &&
            TutorialInputGate.Current == button && button.TryGetComponent<QuestTutorialArrow>(out var guide) &&
            !string.IsNullOrEmpty(guide.step?.Text);

        internal static bool TooltipShowing => TooltipManager.Instance?.IsShowing == true ||
            GameFoundation.Base.BuildingConstructionTooltip.Instance?.IsShowing == true;

        internal static void Attach(Button target, Func<bool> condition, bool pointFromLeft = false, string stepId = null)
        {
            if (target == null || PlaytestSettings.TutorialsAndQuestsDisabled) return;
            var guide = target.GetComponent<QuestTutorialArrow>() ?? target.gameObject.AddComponent<QuestTutorialArrow>();
            guide.step = TutorialCatalog.Find(stepId ?? target.name);
            guide.visible = () => condition() && (guide.step?.Available ?? true);
            guide.fromLeft = pointFromLeft || target.transform.parent?.name == "Weapon upgrade rings";
            int priority = target.name.Contains("Next Day") ? 10 : target.name == "Portal" ? 20 : 50;
            if (target.name is "Quest Presentation OK" or "Claim Return Reward") priority = 1100;
            TutorialInputGate.Bind(target, guide.visible, stepId ?? target.name, guide.step?.priority > 0 ? guide.step.priority : priority);
        }

        private void LateUpdate()
        {
            bool show = visible?.Invoke() == true && !TooltipShowing &&
                (!TutorialInputGate.Locked || TutorialInputGate.Current?.gameObject == gameObject);
            if (show && arrow == null)
            {
                var sprite = Resources.Load<Sprite>("UI/Tutorial Arrow");
                if (sprite == null) return;
                arrow = new GameObject("Tutorial arrow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                arrow.transform.SetParent(transform, false);
                arrow.sprite = sprite;
                arrow.raycastTarget = false;
                arrow.rectTransform.sizeDelta = sprite.rect.size * 2;
            }
            if (arrow == null) return;
            if (arrow.enabled != show) arrow.enabled = show;
            if (!show) { hint.Hide(); return; }
            var rect = arrow.rectTransform;
            float bounce = 3 * Mathf.Sin(Time.unscaledTime * 3);
            rect.anchorMin = rect.anchorMax = fromLeft ? new Vector2(0, .5f) : new Vector2(.5f, 1f);
            rect.localRotation = fromLeft ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            rect.anchoredPosition = fromLeft
                ? new Vector2(-rect.rect.width * .5f - 4 - bounce, 0)
                : new Vector2(0, rect.rect.height * .5f + 4 + bounce);
            ShowHint(rect);
        }
    }
}
