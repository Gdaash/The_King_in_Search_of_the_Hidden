using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameFoundation.Saves;

namespace GameFoundation.UI
{
    // One prefab owns all resource flights. Credits are delivered, not merely displayed, on arrival.
    public sealed class BaseResourceFeedback : MonoBehaviour
    {
        [SerializeField] private float flightSeconds = .6f;
        [SerializeField] private float focusSeconds = .45f;
        [SerializeField] private float gainFlightSeconds = .85f;
        [SerializeField] private float focusDistance = 140;
        [UnityEngine.Serialization.FormerlySerializedAs("gainScale")]
        [SerializeField] private float flightScale = 1.3f;
        [SerializeField] private float arcHeight = 48;
        [SerializeField] private Image icon;
        [SerializeField] private TMPro.TMP_Text amount;
        private Action arrived;
        private static RectTransform actionSource;
        private static int quiet;
        private const string DeliveriesKey = "foundation.ui.resource_deliveries";
        [Serializable] private sealed class Delivery { public string id, resource; public int amount, slot; public GameFoundation.Base.EquipmentItem gear; }
        [Serializable] private sealed class Deliveries { public List<Delivery> items = new(); }
        private static Deliveries Read() => JsonUtility.FromJson<Deliveries>(SaveSlotPrefs.GetString(DeliveriesKey, "{}")) ?? new Deliveries();
        internal static bool HasPendingPartyDelivery() => Read().items?.Exists(
            item => item.resource == "Human" || item.resource == "Cart") == true;
        internal static long PendingResidents => IncomingForNight.residents;
        internal static (long residents, long food) IncomingForNight
        {
            get
            {
                long residents = 0, food = 0;
                var items = Read().items;
                if (items != null)
                    foreach (var item in items)
                    {
                        if (item.resource == "Human") residents += item.amount;
                        else if (item.resource == "Berry" || Array.IndexOf(ResourceCatalog.FoodResources, item.resource) >= 0)
                            food += item.amount;
                    }
                return (residents, food);
            }
        }
        private static BaseResourceFeedback Prefab => Resources.Load<BaseResourceFeedback>("UI/Feedback/Resource Transfer");
        public static float FlightSeconds => Prefab != null ? Prefab.flightSeconds : .6f;
        public static float GainSeconds => Prefab != null ? Prefab.focusSeconds + Prefab.gainFlightSeconds : 1.3f;
        public static float FlightScale => Prefab != null ? Prefab.flightScale : 1.3f;
        internal static Vector3 ScaleAtProgress(float peak, float progress)
        {
            float landing = Mathf.InverseLerp(.65f, 1f, progress);
            return Vector3.one * Mathf.SmoothStep(peak, 1f, landing);
        }
        public static RectTransform Source => actionSource != null ? actionSource :
            EventSystem.current?.currentSelectedGameObject?.GetComponentInParent<Button>()?.transform as RectTransform;
        public static IDisposable At(RectTransform source, bool suppress = false) => new Scope(source, suppress);
        private sealed class Scope : IDisposable
        {
            readonly RectTransform previous; readonly bool muted; private bool disposed;
            public Scope(RectTransform source, bool suppress) { previous = actionSource; actionSource = source; muted = suppress; if (muted) quiet++; }
            public void Dispose() { if (disposed) return; disposed = true; actionSource = previous; if (muted) quiet--; }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { actionSource = null; quiet = 0; }
        private static bool ActionAvailable => Application.isPlaying && quiet == 0 &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Base" && Source != null && Source.gameObject.activeInHierarchy;
        private static Image Endpoint(ResourceType resource, bool dust = false)
        {
            foreach (var hud in UnityEngine.Object.FindObjectsByType<ResourceUI>(FindObjectsSortMode.None))
                if (hud.DisplaysGlobalResources)
                { var image = dust ? hud.CrystalDustIcon : hud.GetResourceIcon(resource); if (image != null) return image; }
            return null;
        }
        public static void Changed(ResourceType resource, int delta)
        { if (ActionAvailable && delta != 0) Fly(resource, delta, Source); }
        public static bool TryDeliver(ResourceType resource, int value, GameFoundation.Base.EquipmentItem gear = null) => TryDeliver(resource != null ? resource.Id : null, resource, value, false, gear);
        public static bool TryDeliverDust(int value) => TryDeliver("$dust", null, value, true);
        private static bool TryDeliver(string id, ResourceType resource, int value, bool dust, GameFoundation.Base.EquipmentItem gear = null)
        {
            if (!ActionAvailable || value <= 0 || id == null || Prefab == null) return false;
            var target = Endpoint(resource, dust); var sprite = dust ? Resources.Load<Sprite>("UI/Crystal Dust") : resource.resourceIcon;
            if (target == null || sprite == null) return false;
            using var batch = SaveSlotPrefs.Batch();
            var state = Read(); state.items ??= new List<Delivery>();
            var delivery = new Delivery { id = Guid.NewGuid().ToString("N"), resource = id, amount = value, slot = SaveSlotPrefs.SelectedSlot, gear = gear };
            state.items.Add(delivery); SaveSlotPrefs.SetString(DeliveriesKey, JsonUtility.ToJson(state));
            Spawn(sprite, target, Source, value, () => Complete(delivery.id, delivery.slot));
            return true;
        }
        private static void Complete(string id, int slot)
        {
            if (GameSaveService.WritesSuspended || slot != SaveSlotPrefs.SelectedSlot || GlobalResourceManager.Instance == null) return;
            var state = Read(); var paid = state.items?.Find(item => item.id == id);
            if (paid == null) return;
            using var batch = SaveSlotPrefs.Batch();
            using var silent = At(null, true);
            state.items.Remove(paid); SaveSlotPrefs.SetString(DeliveriesKey, JsonUtility.ToJson(state));
            if (paid.resource == "$dust") GameFoundation.MetaProgression.WeaponRingDiagram.AddDust(paid.amount);
            else GlobalResourceManager.Instance.AddResource(ResourceCatalog.Find(paid.resource == "Iron" ? "IronOre" : paid.resource), paid.amount, paid.gear);
        }
        public static void RecoverDeliveries(string resourceId = null)
        {
            if (GameSaveService.WritesSuspended) return;
            var state = Read();
            if (state.items != null) foreach (var item in state.items.ToArray())
                if (resourceId == null || item.resource == resourceId) Complete(item.id, item.slot);
        }
        public static bool Fly(ResourceType resource, int delta, RectTransform source, Action onArrival = null)
        {
            var target = resource != null ? Endpoint(resource) : null;
            if (source == null || resource == null || delta == 0 || target == null || Prefab == null)
            { onArrival?.Invoke(); return false; }
            Spawn(resource.resourceIcon, target, source, delta, onArrival); return true;
        }
        public static void DustChanged(int delta)
        {
            if (!ActionAvailable || delta == 0) return;
            var target = Endpoint(null, true);
            if (target != null) Spawn(Resources.Load<Sprite>("UI/Crystal Dust"), target, Source, delta, null);
        }
        private static void Spawn(Sprite sprite, Image endpoint, RectTransform source, int delta, Action callback)
        {
            var layer = endpoint.GetComponentInParent<ResourceUI>().FlightLayer;
            FlyBetween(sprite, delta, delta < 0 ? endpoint.rectTransform : source,
                delta < 0 ? source : endpoint.rectTransform, endpoint, layer, callback);
        }
        // A signed debt flies into the tribute counter even though its label is negative.
        internal static void FlyBetween(Sprite sprite, int delta, RectTransform from, RectTransform to,
            Image styleReference, RectTransform layer, Action callback)
        {
            if (Prefab == null || sprite == null || from == null || to == null) { callback?.Invoke(); return; }
            var effect = Instantiate(Prefab, layer, false);
            var rt = (RectTransform)effect.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            ResourceIconSizing.Apply(effect.icon, sprite);
            effect.arrived = callback;
            if (effect.amount != null)
            {
                var counter = styleReference.transform.parent.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (counter != null) { effect.amount.font = counter.font; effect.amount.fontSharedMaterial = counter.fontSharedMaterial; effect.amount.fontStyle = counter.fontStyle; }
                effect.amount.fontStyle |= TMPro.FontStyles.Bold;
                effect.amount.text = (delta > 0 ? "+" : "") + delta;
                effect.amount.color = delta > 0 ? DamageText.HealingColor : DamageText.DamageColor;
                float width = Mathf.Max(32, effect.amount.preferredWidth + 8);
                effect.amount.rectTransform.sizeDelta = new Vector2(width, 40);
                effect.amount.rectTransform.anchoredPosition = new Vector2(-(effect.icon.rectTransform.rect.width + width)*.5f - 8, 0);
            }
            effect.StartCoroutine(effect.Travel(from, to, delta > 0));
        }
        private Vector2 Point(RectTransform target)
        {
            var c = target.GetComponentInParent<Canvas>()?.rootCanvas;
            var screen = RectTransformUtility.WorldToScreenPoint(c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null, target.TransformPoint(target.rect.center));
            var own = GetComponentInParent<Canvas>().rootCanvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen,
                own.renderMode == RenderMode.ScreenSpaceOverlay ? null : own.worldCamera, out var result);
            return result;
        }
        private IEnumerator Travel(RectTransform start, RectTransform end, bool gain)
        {
            Vector2 origin = Point(start), destination = Point(end);
            icon.rectTransform.localScale = Vector3.one * flightScale;
            if (gain)
            {
                var focus = origin + Vector2.ClampMagnitude(-origin * .25f, focusDistance);
                for (float t = 0; t < focusSeconds; t += Time.unscaledDeltaTime)
                {
                    float p = Mathf.SmoothStep(0,1,t/focusSeconds);
                    icon.rectTransform.anchoredPosition = Vector2.Lerp(origin, focus, p) + Vector2.up*(Mathf.Sin(p*Mathf.PI)*arcHeight*.35f);
                    yield return null;
                }
                origin = focus;
            }
            float duration = gain ? gainFlightSeconds : flightSeconds;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                if (end != null) destination = Point(end);
                float p = Mathf.Clamp01(t/duration);
                icon.rectTransform.localScale = ScaleAtProgress(flightScale, p);
                icon.rectTransform.anchoredPosition = Vector2.Lerp(origin, destination, Mathf.SmoothStep(0,1,p)) + Vector2.up*(Mathf.Sin(p*Mathf.PI)*arcHeight);
                yield return null;
            }
            icon.rectTransform.localScale = Vector3.one;
            icon.rectTransform.anchoredPosition = end != null ? Point(end) : destination;
            var complete = arrived; arrived = null; complete?.Invoke(); Destroy(gameObject);
        }
        private void OnDestroy() { var complete = arrived; arrived = null; complete?.Invoke(); }
    }
}
