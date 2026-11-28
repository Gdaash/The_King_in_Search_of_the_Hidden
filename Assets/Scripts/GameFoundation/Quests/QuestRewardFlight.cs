using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.Base;
using GameFoundation.UI;

namespace GameFoundation.Quests
{
    /// <summary>Visual-only effect hosted outside the quest panel, which disappears on claim.</summary>
    public sealed class QuestRewardFlight : MonoBehaviour
    {
        sealed class Particle
        {
            public Image image, target;
            public RectTransform targetRect;
            public Canvas targetCanvas;
            public Color tint = Color.white;
            public float arcHeight = 65f;
            public Vector2 origin;
            public float delay;
            public System.Action arrived;
        }
        readonly List<Particle> particles = new();
        RectTransform rect;
        Camera uiCamera;
        float elapsed;
        bool unlockFlight;
        float duration;
        float flightScale;

        void Awake()
        {
            duration = BaseResourceFeedback.GainSeconds;
            flightScale = BaseResourceFeedback.FlightScale;
        }

        static QuestRewardFlight CreateResourceFlight(string name, Image destination)
        {
            var layer = destination.GetComponentInParent<ResourceUI>().FlightLayer;
            var go = new GameObject(name, typeof(RectTransform), typeof(QuestRewardFlight));
            var effect = go.GetComponent<QuestRewardFlight>();
            effect.rect = (RectTransform)go.transform;
            effect.rect.SetParent(layer, false);
            effect.rect.anchorMin = Vector2.zero;
            effect.rect.anchorMax = Vector2.one;
            effect.rect.offsetMin = effect.rect.offsetMax = Vector2.zero;
            var canvas = destination.canvas.rootCanvas;
            effect.uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return effect;
        }

        public static void PlayUnlocks(Canvas canvas, Vector2 screenOrigin, List<ContentUnlockDefinition> unlocks)
        {
            if (canvas == null || unlocks == null || unlocks.Count == 0) return;
            canvas = canvas.rootCanvas;
            QuestRewardFlight effect = null;
            var used = new HashSet<RectTransform>();
            Canvas.ForceUpdateCanvases();
            foreach (var building in Object.FindObjectsByType<BaseBuildingConstruction>(FindObjectsSortMode.None))
            {
                if (building.IsBuilt || building.RequiredUnlock == null ||
                    !unlocks.Contains(building.RequiredUnlock) || building.ConstructionButton == null) continue;
                var button = building.ConstructionButton;
                var target = (RectTransform)button.transform;
                if (!used.Add(target)) continue;
                var highlight = button.GetComponent<BuildingButtonHighlight>() ?? building.GetComponent<BuildingButtonHighlight>();
                if (highlight == null || highlight.StarSprite == null) continue;
                if (effect == null)
                {
                    var go = new GameObject("Quest building unlock flight", typeof(RectTransform), typeof(Canvas), typeof(QuestRewardFlight));
                    go.transform.SetParent(canvas.transform, false);
                    var overlay = go.GetComponent<Canvas>();
                    overlay.overrideSorting = true; overlay.sortingOrder = 32010;
                    effect = go.GetComponent<QuestRewardFlight>();
                    effect.unlockFlight = true;
                    effect.duration = .8f;
                    effect.rect = (RectTransform)go.transform;
                    effect.rect.anchorMin = Vector2.zero; effect.rect.anchorMax = Vector2.one;
                    effect.rect.offsetMin = effect.rect.offsetMax = Vector2.zero;
                    effect.uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(effect.rect, screenOrigin, effect.uiCamera, out var start);
                var targetCanvas = button.GetComponentInParent<Canvas>().rootCanvas;
                for (int i = 0; i < 8; i++)
                {
                    var image = new GameObject("Unlock star", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    image.transform.SetParent(effect.rect, false);
                    image.sprite = highlight.StarSprite;
                    image.rectTransform.sizeDelta = image.sprite.rect.size * 2f;
                    image.raycastTarget = false;
                    image.rectTransform.anchoredPosition = start;
                    image.color = Color.clear;
                    effect.particles.Add(new Particle
                    {
                        image = image, targetRect = target, targetCanvas = targetCanvas,
                        origin = start, delay = i * .065f, tint = highlight.StarColor,
                        arcHeight = 80f + (i % 3) * 14f
                    });
                }
            }
        }

        public static void Play(Canvas canvas, Vector2 screenOrigin, List<QuestDefinition.ResourceReward> rewards)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Base" && GameFoundation.UI.BaseResourceFeedback.Source != null) return;
            if (canvas == null || rewards == null) return;
            var destinations = new Dictionary<ResourceType, Image>();
            Image firstDestination = null;
            foreach (var panel in Object.FindObjectsByType<ResourceUI>(FindObjectsSortMode.None))
                if (panel.DisplaysGlobalResources)
                    foreach (var reward in rewards)
                    {
                        if (reward?.resource == null) continue;
                        var icon = panel.GetResourceIcon(reward.resource);
                        if (icon == null || !icon.isActiveAndEnabled) continue;
                        destinations[reward.resource] = icon;
                        firstDestination ??= icon;
                    }
            if (firstDestination == null) return;
            var effect = CreateResourceFlight("Quest reward flight", firstDestination);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(effect.rect, screenOrigin, effect.uiCamera, out var start);
            int group = 0;
            foreach (var reward in rewards)
            {
                if (reward?.resource == null || reward.amount <= 0 || !destinations.TryGetValue(reward.resource, out var destination)) continue;
                int count = Mathf.Min(6, reward.amount);
                for (int i = 0; i < count; i++)
                {
                    var image = new GameObject("Reward icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    image.transform.SetParent(effect.rect, false); image.raycastTarget = false;
                    ResourceIconSizing.Apply(image, reward.resource.resourceIcon);
                    image.rectTransform.anchoredPosition = start;
                    image.color = Color.clear;
                    effect.particles.Add(new Particle { image = image, target = destination, origin = start, delay = i * .07f + group * .1f });
                }
                group++;
            }
            if (effect.particles.Count == 0) Destroy(effect.gameObject);
        }
        /// <summary>One full-size resource icon per unit. Ownership is committed only on arrival.</summary>
        public static void PlayGrant(Canvas canvas, ResourceType resource, int count, System.Action arrived, Vector2 centerOffset = default)
        {
            if (count <= 0) return;
            Image destination = null;
            if (canvas != null)
                foreach (var ui in Object.FindObjectsByType<ResourceUI>(FindObjectsSortMode.None))
                    if (ui.DisplaysGlobalResources && ui.GetResourceIcon(resource) is Image icon && icon.isActiveAndEnabled) destination = icon;
            if (canvas == null || destination == null)
            {
                for (int i = 0; i < count; i++) arrived?.Invoke();
                return;
            }
            var effect = CreateResourceFlight("Royal aid resource flight", destination);
            int rows = Mathf.CeilToInt(count / 8f);
            Vector2 size = resource.resourceIcon != null ? resource.resourceIcon.rect.size * 2f : new Vector2(48,48);
            for (int i = 0; i < count; i++)
            {
                int row = i / 8, column = i % 8, inRow = Mathf.Min(8, count - row * 8);
                Vector2 origin = new Vector2((column - (inRow - 1) * .5f) * (size.x + 16), ((rows - 1) * .5f - row) * (size.y + 16));
                var image = new GameObject("Aid icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(effect.rect, false); image.raycastTarget = false;
                ResourceIconSizing.Apply(image, resource.resourceIcon); image.rectTransform.anchoredPosition = origin + centerOffset;
                effect.particles.Add(new Particle { image = image, target = destination, origin = origin + centerOffset, delay = .6f + i * .09f, arrived = arrived });
            }
        }
        public static void PlayChanges(Canvas canvas, List<QuestDefinition.ResourceReward> changes, System.Action completed, bool paidTribute = false)
        {
            if (canvas == null || changes == null || changes.Count == 0) { completed?.Invoke(); return; }
            QuestRewardFlight effect = null;
            int remaining = changes.Count;
            void Arrive() { if (--remaining == 0) completed?.Invoke(); }
            for (int i = 0; i < changes.Count; i++)
            {
                var change = changes[i]; Image destination = null;
                if (paidTribute && change.amount < 0 && DayTributeHud.FindCounter(change.resource) is Image tributeCounter)
                {
                    BaseResourceFeedback.Fly(change.resource, change.amount, tributeCounter.rectTransform, Arrive);
                    continue;
                }
                foreach (var panel in Object.FindObjectsByType<ResourceUI>(FindObjectsSortMode.None))
                    if (panel.DisplaysGlobalResources && change.resource != null) destination = panel.GetResourceIcon(change.resource) ?? destination;
                if (destination == null || change.amount == 0) { Arrive(); continue; }
                effect ??= CreateResourceFlight("Resource changes flight", destination);
                var image = new GameObject("Resource delta",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(effect.rect,false); image.raycastTarget = false; ResourceIconSizing.Apply(image,change.resource.resourceIcon);
                Vector2 origin = new Vector2((i%3-1)*220,((Mathf.CeilToInt(changes.Count/3f)-1)*.5f-i/3)*80);
                if (changes.Count < 3) origin.x = (i-(changes.Count-1)*.5f)*220;
                image.rectTransform.anchoredPosition = origin;
                var text = new GameObject("Signed amount",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                text.transform.SetParent(image.transform,false); text.font = Resources.Load<TMPro.TMP_FontAsset>("Fonts/Pixellari Reading UI");
                text.fontSize = 28; text.fontStyle = TMPro.FontStyles.Bold; text.raycastTarget = false;
                text.text = (change.amount>0?"+":"")+change.amount; text.color = change.amount>0?DamageText.HealingColor:DamageText.DamageColor;
                text.alignment = TMPro.TextAlignmentOptions.MidlineLeft; text.rectTransform.sizeDelta = new Vector2(150,48);
                text.rectTransform.anchoredPosition = new Vector2(image.rectTransform.rect.width*.5f+80,0);
                effect.particles.Add(new Particle {image=image,target=destination,origin=origin,delay=.65f+i*.09f,arrived=Arrive});
            }
        }
        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            bool remaining = false;
            foreach (var particle in particles)
            {
                if (particle.image == null) continue;
                if (particle.target == null && particle.targetRect == null) { using (GameFoundation.UI.BaseResourceFeedback.At(null, true)) { particle.arrived?.Invoke(); } particle.arrived = null; Destroy(particle.image.gameObject); continue; }
                float t = (elapsed - particle.delay) / duration;
                if (!unlockFlight && t >= 0)
                    particle.image.rectTransform.localScale = BaseResourceFeedback.ScaleAtProgress(flightScale, t);
                if (t >= 1) { using (GameFoundation.UI.BaseResourceFeedback.At(null, true)) { particle.arrived?.Invoke(); } particle.arrived = null; Destroy(particle.image.gameObject); continue; }
                remaining = true;
                if (t < 0) continue;
                var destinationCanvas = particle.targetCanvas != null ? particle.targetCanvas : particle.target.canvas.rootCanvas;
                var camera = destinationCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : destinationCanvas.worldCamera;
                var destination = particle.targetRect != null ? particle.targetRect : particle.target.rectTransform;
                var screen = RectTransformUtility.WorldToScreenPoint(camera, destination.TransformPoint(destination.rect.center));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, uiCamera, out var end);
                float eased = t * t * (3 - 2 * t);
                particle.image.rectTransform.anchoredPosition = Vector2.Lerp(particle.origin, end, eased) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * particle.arcHeight);
                var color = particle.tint;
                color.a *= Mathf.Clamp01((1 - t) * 8);
                particle.image.color = color;
            }
            if (!remaining)
            {
                if (unlockFlight) GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.ContentUnlock, .5f);
                Destroy(gameObject);
            }
        }
    }
}
