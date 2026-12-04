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
        private GameFoundation.UI.TutorialArrowVisual arrow;
        private bool fromLeft;
        private TutorialCatalog.Step step;
        private GameFoundation.Tutorials.TutorialStep independentStep;
        private Func<bool> targetAvailable;
        private GameFoundation.Base.WorldBuildingButton building;
        private RectTransform hintWindow;
        private bool pressed;
        private float resumeAt;
        private readonly TutorialHintBubble hint = new();
        public void OnPointerDown(PointerEventData _) { pressed = true; hint.Hide(); }
        public void OnPointerUp(PointerEventData _) { pressed = false; resumeAt = Time.unscaledTime + .12f; }
        public void OnSubmit(BaseEventData _) { resumeAt = Time.unscaledTime + .2f; hint.Hide(); }
        private void OnDisable() { pressed = false; hint.Hide(); }
        private void OnDestroy() => hint.Dispose();

        private void ShowHint(RectTransform tip, string text, bool independent)
        {
            if (string.IsNullOrEmpty(text) || pressed || Time.unscaledTime < resumeAt) { hint.Hide(); return; }
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var area = (RectTransform)canvas.transform;
            Vector2 pos = area.InverseTransformPoint(tip.position);
            ((RectTransform)transform).GetWorldCorners(hint.Corners);
            if (independent)
            {
                var bounds = new Bounds(area.InverseTransformPoint(hint.Corners[0]), Vector3.zero);
                foreach (var corner in hint.Corners) bounds.Encapsulate(area.InverseTransformPoint(corner));
                tip.GetWorldCorners(hint.Corners);
                foreach (var corner in hint.Corners) bounds.Encapsulate(area.InverseTransformPoint(corner));
                Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 ToLocal(Vector2 screen)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, camera, out var p);
                    return p;
                }
                if (building != null && building.TryGetVisibleBounds(out var art) && Camera.main is Camera world)
                {
                    bounds.Encapsulate(ToLocal(world.WorldToScreenPoint(art.min)));
                    bounds.Encapsulate(ToLocal(world.WorldToScreenPoint(art.max)));
                }
                var view = new Rect();
                view.min = ToLocal(Vector2.zero);
                view.max = ToLocal(new Vector2(Screen.width, Screen.height));
                if (hintWindow != null)
                {
                    hintWindow.GetWorldCorners(hint.Corners);
                    view.min = Vector2.Max(view.min, area.InverseTransformPoint(hint.Corners[0]));
                    view.max = Vector2.Min(view.max, area.InverseTransformPoint(hint.Corners[2]));
                }
                hint.ShowBeside(area, text, Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y),
                    pos, view, independentStep.PointFromRight);
                return;
            }
            float top = area.InverseTransformPoint(hint.Corners[2]).y;
            float bottom = area.InverseTransformPoint(hint.Corners[0]).y;
            hint.Show(area, text, pos.x, Mathf.Max(top, pos.y + tip.rect.height * .5f), bottom);
        }
        private bool ShowingIndependentHint => independentStep != null && independentStep.Pending &&
            TutorialInputGate.CanShowIndependentHint && targetAvailable();
        internal static bool HasRequiredHint(Button button) => button != null && button.IsInteractable() &&
            button.TryGetComponent<QuestTutorialArrow>(out var guide) && (guide.ShowingIndependentHint ||
            TutorialInputGate.Current == button && !string.IsNullOrEmpty(guide.step?.Text));

        internal static void AttachHint(Button target, GameFoundation.Tutorials.TutorialStep definition, Func<bool> available, RectTransform window = null)
        {
            if (target == null || definition == null || PlaytestSettings.TutorialsAndQuestsDisabled) return;
            var guide = target.GetComponent<QuestTutorialArrow>() ?? target.gameObject.AddComponent<QuestTutorialArrow>();
            guide.independentStep = definition;
            guide.targetAvailable = available;
            guide.building = target.GetComponent<GameFoundation.Base.WorldBuildingButton>();
            guide.hintWindow = window;
        }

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
            bool independent = ShowingIndependentHint;
            bool show = independent || (!TutorialInputGate.IndependentHintsPending || TutorialInputGate.Current?.gameObject == gameObject) &&
                visible?.Invoke() == true && !TooltipShowing &&
                (!TutorialInputGate.Locked || TutorialInputGate.Current?.gameObject == gameObject);
            if (show && arrow == null) arrow = GameFoundation.UI.TutorialArrowVisual.Create(transform);
            if (arrow == null) return;
            if (arrow.enabled != show) arrow.enabled = show;
            if (!show) { hint.Hide(); return; }
            var rect = arrow.Anchor;
            float bounce = 3 * Mathf.Sin(Time.unscaledTime * 3);
            bool horizontal = independent || fromLeft;
            bool right = independent && independentStep.PointFromRight;
            rect.anchorMin = rect.anchorMax = horizontal ? new Vector2(right ? 1 : 0, .5f) : new Vector2(.5f, 1f);
            rect.localRotation = horizontal ? Quaternion.Euler(0, 0, right ? -90 : 90) : Quaternion.identity;
            rect.anchoredPosition = horizontal
                ? new Vector2((right ? 1 : -1) * ((independent ? rect.rect.height : rect.rect.width) * .5f + 4 + bounce), 0)
                : new Vector2(0, rect.rect.height * .5f + 4 + bounce);
            ShowHint(rect, independent ? independentStep.Hint : step?.Text, independent);
        }
    }
}
