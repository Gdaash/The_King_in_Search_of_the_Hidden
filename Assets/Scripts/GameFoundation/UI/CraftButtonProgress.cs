using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.Localization;

namespace GameFoundation.UI
{
    // One reusable visual prefab, shared by every craft action, including carts.
    public sealed class CraftButtonProgress : MonoBehaviour
    {
        [SerializeField] private float productionSeconds = 1.3f;
        [SerializeField] private float resultSeconds = .65f;
        [SerializeField] private bool flashFailure;
        [SerializeField] private Material progressTint;
        private Material fillMaterial;
        [SerializeField] private Color progressColor = new Color(.85f,.76f,1,1);
        [SerializeField] private RectTransform clip;
        [SerializeField] private Image fill;
        [SerializeField] private Image inactiveBackground;
        private Material inactiveMaterial;
        [SerializeField] private Text result;
        [SerializeField] private Image resultIcon;
        [SerializeField] private float shakeSeconds = .22f;
        [SerializeField] private float shakeDistance = 3;
        private RectTransform shakenVisual;
        private Vector2 restingPosition;
        private float shakeRemaining;
        private Button button;
        private bool busy;
        private readonly System.Collections.Generic.List<CanvasGroup> hidden = new();
        public static bool IsBusy(Button button) => button != null && button.GetComponentInChildren<CraftButtonProgress>(true)?.busy == true;
        public static bool Run(Button button, int batches, ResourceType input, int price, ResourceType fuel, int fuelCost,
            ResourceType output, Func<bool> canProduce, Func<bool> begin, Func<int> outcome, Func<int> finish, Action refresh, float seconds = -1, bool showFailureAnimation = false)
        {
            if (button == null || !button.IsInteractable() || IsBusy(button) || !canProduce()) return false;
            var prefab = Resources.Load<CraftButtonProgress>(showFailureAnimation || input != null && output != null && input.Id == "Hide" && output.Id == "Leather"
                ? "UI/Feedback/Leather Craft Button Progress" : "UI/Feedback/Craft Button Progress");
            if (prefab == null) return false;
            var visual = button.targetGraphic != null ? button.targetGraphic.transform : button.transform;
            var effect = Instantiate(prefab, visual, false);
            if (seconds >= 0) effect.productionSeconds = Mathf.Max(.01f, seconds);
            effect.button = button; effect.busy = true;
            var rect = (RectTransform)effect.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (button.targetGraphic is Image image) { effect.fill.sprite = image.sprite; effect.fill.type = image.type; effect.fill.pixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
                if (effect.inactiveBackground != null) { effect.inactiveBackground.sprite=image.sprite; effect.inactiveBackground.type=image.type; effect.inactiveBackground.pixelsPerUnitMultiplier=image.pixelsPerUnitMultiplier; } }
            effect.fill.color = effect.progressColor;
            if (effect.progressTint != null)
            {
                effect.fillMaterial = new Material(effect.progressTint);
                effect.fillMaterial.SetColor("_Color", effect.progressColor);
                effect.fillMaterial.SetFloat("_Brightness", 1.4f);
                effect.fill.material = effect.fillMaterial; effect.fill.color = Color.white;
            }
            if (effect.inactiveBackground != null && effect.progressTint != null)
            {
                effect.inactiveMaterial = new Material(effect.progressTint);
                float gray = button.colors.disabledColor.grayscale;
                effect.inactiveMaterial.SetColor("_Color", new Color(gray,gray,gray,1));
                effect.inactiveMaterial.SetFloat("_Brightness", 1.4f);
                effect.inactiveBackground.material = effect.inactiveMaterial;
                effect.inactiveBackground.color = Color.white;
            }
            var caption = button.GetComponentInChildren<Text>(true);
            if (caption != null) effect.result.font = caption.font;
            effect.transform.SetAsFirstSibling();
            // Run on the resource HUD, so closing a workshop cannot discard an in-flight transaction.
            var runner = UnityEngine.Object.FindFirstObjectByType<ResourceUI>();
            if (runner == null) { Destroy(effect.gameObject); return false; }
            runner.StartCoroutine(effect.Work(batches, input, price, fuel, fuelCost, output, canProduce, begin, outcome, finish, refresh));
            return true;
        }
        private void LateUpdate()
        {
            if (busy && button != null) button.interactable = false;
            if (shakenVisual == null || shakeRemaining <= 0) return;
            shakeRemaining = Mathf.Max(0, shakeRemaining - Time.unscaledDeltaTime);
            float fade = shakeRemaining / Mathf.Max(.01f,shakeSeconds);
            shakenVisual.anchoredPosition = restingPosition + new Vector2(Mathf.Sin((shakeSeconds-shakeRemaining)*90)*shakeDistance*fade,0);
            if (shakeRemaining <= 0) shakenVisual.anchoredPosition = restingPosition;
        }
        private void Shake()
        {
            shakenVisual = button != null ? button.targetGraphic?.rectTransform : null;
            if (shakenVisual == null) return;
            if (shakeRemaining <= 0) restingPosition = shakenVisual.anchoredPosition;
            shakeRemaining = shakeSeconds;
        }
        private IEnumerator Work(int batches, ResourceType input, int price, ResourceType fuel, int fuelCost,
            ResourceType output, Func<bool> canProduce, Func<bool> begin, Func<int> outcome, Func<int> finish, Action refresh)
        {
            var origin = button.transform as RectTransform;
            for (int i = 0; i < batches; i++)
            {
                if (!canProduce()) break;
                bool started;
                using (BaseResourceFeedback.At(origin, true)) started = begin();
                if (!started) break;
                if (this != null) { ShowResult(false); clip.anchorMax = new Vector2(0,1); }
                int inputs = fuel != null && fuelCost > 0 ? 2 : 1;
                BaseResourceFeedback.Fly(input, -price, origin, () => inputs--);
                if (fuel != null && fuelCost > 0) BaseResourceFeedback.Fly(fuel, -fuelCost, origin, () => inputs--);
                while(inputs > 0) yield return null;
                for (float t = 0; t < productionSeconds; t += Time.unscaledDeltaTime)
                {
                    if (this != null) { clip.anchorMax = new Vector2(Mathf.Clamp01(t/productionSeconds),1); fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ((RectTransform)transform).rect.width); }
                    yield return null;
                }
                int gained = outcome();
                if (gained < 0) break;
                if (this != null) Shake();
                if (this != null)
                {
                    clip.anchorMax = Vector2.one; ShowResult(true);
                    result.text = gained > 0 ? "+" + gained : GameText.Get("Неудача");
                    result.color = gained > 0 ? DamageText.HealingColor : DamageText.DamageColor;
                    resultIcon.gameObject.SetActive(gained > 0);
                    if (gained > 0) ResourceIconSizing.Apply(resultIcon, output.resourceIcon);
                }
                bool delivered = false;
                void Deliver() { using(BaseResourceFeedback.At(origin,true)) finish(); delivered = true; }
                if (gained > 0)
                {
                    bool flying = BaseResourceFeedback.Fly(output, gained, this != null ? resultIcon.rectTransform : origin, Deliver);
                    if (flying && this != null) { result.gameObject.SetActive(false); resultIcon.gameObject.SetActive(false); }
                }
                else Deliver();
                for(float t=0; t<resultSeconds || !delivered; t+=Time.unscaledDeltaTime)
                {
                    if(this != null) result.canvasRenderer.SetAlpha(gained == 0 && flashFailure ? .5f+.5f*Mathf.Abs(Mathf.Cos(t*12)) : 1);
                    yield return null;
                }
            }
            if(this != null) { busy=false; ShowResult(false); Destroy(gameObject); }
            refresh?.Invoke();
        }
        private void ShowResult(bool visible)
        {
            foreach(var group in hidden) if(group != null) group.alpha=1;
            hidden.Clear();
            if(visible && transform.parent != null)
                foreach(Transform child in transform.parent)
                    if(child != transform) { var group=child.GetComponent<CanvasGroup>(); if(group == null) group=child.gameObject.AddComponent<CanvasGroup>(); group.alpha=0; hidden.Add(group); }
            result.gameObject.SetActive(visible); if(!visible) resultIcon.gameObject.SetActive(false);
        }
        private void OnDestroy() { if(shakenVisual != null && shakeRemaining > 0) shakenVisual.anchoredPosition = restingPosition; foreach(var group in hidden) if(group != null) group.alpha=1; if(fillMaterial != null) Destroy(fillMaterial); if(inactiveMaterial != null) Destroy(inactiveMaterial); }
    }
}
