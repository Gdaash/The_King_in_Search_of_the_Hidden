using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.Quests
{
    internal sealed class QuestTutorialArrow : MonoBehaviour
    {
        private Func<bool> visible;
        private Image arrow;
        private bool fromLeft;
        internal static bool TooltipShowing => TooltipManager.Instance?.IsShowing == true ||
            GameFoundation.Base.BuildingConstructionTooltip.Instance?.IsShowing == true;

        internal static void Attach(Button target, Func<bool> condition, bool pointFromLeft = false, string stepId = null)
        {
            if (target == null) return;
            var guide = target.GetComponent<QuestTutorialArrow>() ?? target.gameObject.AddComponent<QuestTutorialArrow>();
            guide.visible = condition;
            guide.fromLeft = pointFromLeft || target.transform.parent?.name == "Weapon upgrade rings";
            int priority = target.name.Contains("Next Day") ? 10 : target.name == "Portal" ? 20 : 50;
            if (target.name is "Quest Presentation OK" or "Claim Return Reward") priority = 1100;
            TutorialInputGate.Bind(target, condition, stepId ?? target.name, priority);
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
            if (!show) return;
            var rect = arrow.rectTransform;
            float bounce = 3 * Mathf.Sin(Time.unscaledTime * 3);
            rect.anchorMin = rect.anchorMax = fromLeft ? new Vector2(0, .5f) : new Vector2(.5f, 1f);
            rect.localRotation = fromLeft ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            rect.anchoredPosition = fromLeft
                ? new Vector2(-rect.rect.width * .5f - 4 - bounce, 0)
                : new Vector2(0, rect.rect.height * .5f + 4 + bounce);
        }
    }
}
