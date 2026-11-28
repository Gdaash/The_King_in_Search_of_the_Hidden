using GameFoundation.Quests;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameFoundation.Base
{
    /// <summary>Delivers previously promised aid and presents the royal settlement.</summary>
    public sealed class CartRecoveryService : MonoBehaviour
    {
        private const string PendingCartsKey = "foundation.royal.pendingCartAid";
        public const string RescueText = "Рыцарь, да как же ты умудрился остаться без последней телеги? Даже колёса не сберёг! Ладно, не вешай нос. Я раздобыл у королевского писаря парочку телег. Только он и доброту в ведомость заносит: за каждую телегу придётся отдать ещё единицу магической руды к ближайшей королевской подати.";
        private ResourceType cart;
        private float nextCheck;
        private bool showing;
        private void OnEnable() => SceneManager.sceneLoaded += SceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= SceneLoaded;
        private void SceneLoaded(Scene scene, LoadSceneMode mode) { showing = false; nextCheck = 0; }
        private void Start() => cart = ResourceCatalog.Find("Cart");

        private void Update()
        {
            if (showing || Time.unscaledTime < nextCheck || PlaytestSettings.TutorialsAndQuestsDisabled) return;
            nextCheck = Time.unscaledTime + .5f;
            if (DayReportPopup.BlocksQuestDialogues || FirstRunLightTutorial.BlocksInput || PortalTowerProgression.IsChoosingUpgrade || PortalCloudTransition.IsLoading) return;
            string scene = SceneManager.GetActiveScene().name;
            if (scene != "Base") return;
            var view = Object.FindAnyObjectByType<QuestDialogueView>(FindObjectsInactive.Include);
            if (FirstExpeditionRecovery.Pending)
            {
                if (SaveSlotPrefs.GetInt(FirstExpeditionRecovery.FlightStartedKey, 0) != 0 ||
                    SaveSlotPrefs.GetInt("foundation.quest." + FirstExpeditionRecovery.QuestId + ".accepted", 0) != 0)
                { BeginFirstExpeditionAid(); return; }
                if (view == null) return;
                var lines = SaveSlotPrefs.GetInt(FirstExpeditionRecovery.CartsKey, 0) > 0
                    ? new[] { FirstExpeditionRecovery.Dialogue, FirstExpeditionRecovery.CartDialogue } : new[] { FirstExpeditionRecovery.Dialogue };
                showing = true;
                if (!view.TryShowMessage("Стайк Пью", lines, BeginFirstExpeditionAid)) showing = false;
                return;
            }
            if (SaveSlotPrefs.GetInt(PendingCartsKey, 0) > 0) { BeginAidFlight(false); return; }
            if (ResidentRecovery.Pending)
            {
                if (view == null) return;
                showing = true;
                if (!view.TryShowMessage("Стайк Пью", new[] { ResidentRecovery.Dialogue }, () => BeginAidFlight(true))) showing = false;
                return;
            }
            string notice = SaveSlotPrefs.GetString(RoyalTributeService.NoticeKey, "");
            if (scene == "Base" && !string.IsNullOrEmpty(notice) && view != null)
            {
                string[] parts = notice.Split(':'); int.TryParse(parts.Length > 1 ? parts[1] : "30", out int amount);
                string text = parts[0] == "paid" ? GameText.Format("Подать получена: {0} единиц магической руды. Следующая норма – тридцать единиц через тридцать дней. Не заставляйте корону напоминать дважды.", amount) :
                    GameText.Format("К сроку вы не собрали {0} единиц магической руды. Корона взыскивает оговорённый штраф. Новая норма – тридцать единиц через тридцать дней. Служба продолжается.", amount);
                showing = true;
                if (!view.TryShowMessage("Королевский писарь", new[]{text}, () => ShowRoyalOutcome(view, parts[0] == "paid"))) showing = false;
            }
        }
        private void ShowRoyalOutcome(QuestDialogueView view, bool paid)
        {
            QuestRewardFlight.PlayChanges(AidCanvas(), RoyalTributeService.NoticeChanges(),
                () => StartCoroutine(RoyalOutcome(view, paid)), paid);
        }
        private System.Collections.IEnumerator RoyalOutcome(QuestDialogueView view, bool paid)
        {
            string key = paid ? "royal.pew.paid" : "royal.pew.failed";
            string text = LocalizationService.Instance.Get(key);
            while (view != null && !view.TryShowMessage("Стайк Пью",new[]{text},()=>
            {
                SaveSlotPrefs.SetString(RoyalTributeService.NoticeKey,"");
                SaveSlotPrefs.SetString(RoyalTributeService.ChangesKey,""); SaveSlotPrefs.Save(); showing=false;
            })) yield return null;
        }
        internal static bool OffersAid => SceneManager.GetActiveScene().name == "Base" &&
            GlobalResourceManager.Instance != null && DayCycleService.Instance != null &&
            (PlaytestSettings.TutorialsAndQuestsDisabled || (!DayCycleService.Instance.HasExpeditionParty && !FirstExpeditionRecovery.Pending &&
             !ResidentRecovery.Pending && SaveSlotPrefs.GetInt(PendingCartsKey) == 0));
        internal static bool CanRequest => OffersAid && !GameFoundation.UI.BaseResourceFeedback.HasPendingPartyDelivery();

        internal static bool Request(int people, int carts, RectTransform source, RectTransform debtSource)
        {
            if (people < 0 || carts < 0 || (people == 0 && carts == 0) || !CanRequest) return false;
            var resources = GlobalResourceManager.Instance;
            var human = ResourceCatalog.Find("Human");
            var cartType = ResourceCatalog.Find("Cart");
            long totalDue = (long)RoyalTributeService.ResidentDebt + RoyalTributeService.CartDebt + people + carts;
            long baseQuota = Resources.Load<QuestDefinition>("Quests/Royal Tribute")?.requirements[0].amount ?? 30;
            if (totalDue + baseQuota > int.MaxValue || (long)resources.GetResourceAmount(human) + people > int.MaxValue ||
                (long)resources.GetResourceAmount(cartType) + carts > int.MaxValue) return false;
            using (SaveSlotPrefs.Batch())
            using (GameFoundation.UI.BaseResourceFeedback.At(source))
            {
                RoyalTributeService.AddAidDebt(people, carts, debtSource);
                if (people > 0) resources.AddResource(human, people);
                if (carts > 0) resources.AddResource(cartType, carts);
                SaveSlotPrefs.Save();
            }
            QuestProgress.NotifyChanged();
            return true;
        }

        private void BeginFirstExpeditionAid()
        {
            if (!FirstExpeditionRecovery.Pending || SceneManager.GetActiveScene().name != "Base") { showing = false; return; }
            showing = true;
            SaveSlotPrefs.SetInt(FirstExpeditionRecovery.FlightStartedKey, 1); SaveSlotPrefs.Save();
            var canvas = AidCanvas();
            int people = SaveSlotPrefs.GetInt(FirstExpeditionRecovery.HumansKey, 0);
            int carts = SaveSlotPrefs.GetInt(FirstExpeditionRecovery.CartsKey, 0);
            QuestProgress.NotifyChanged();
            void Fly(ResourceType resource, string key, int count, Vector2 offset)
            {
                QuestRewardFlight.PlayGrant(canvas, resource, count, () =>
                {
                    if (this == null || SceneManager.GetActiveScene().name != "Base" || !FirstExpeditionRecovery.Pending) return;
                    int remaining = SaveSlotPrefs.GetInt(key, 0); if (remaining <= 0) return;
                    using (SaveSlotPrefs.Batch())
                    {
                        SaveSlotPrefs.SetInt(key, remaining - 1);
                        bool complete = SaveSlotPrefs.GetInt(FirstExpeditionRecovery.HumansKey, 0) == 0 &&
                            SaveSlotPrefs.GetInt(FirstExpeditionRecovery.CartsKey, 0) == 0;
                        if (complete) SaveSlotPrefs.SetInt("foundation.quest." + FirstExpeditionRecovery.QuestId + ".claimed", 1);
                        GlobalResourceManager.Instance.AddResource(resource, 1); SaveSlotPrefs.Save();
                    }
                    if (!FirstExpeditionRecovery.Pending) { showing = false; QuestProgress.NotifyChanged(); }
                }, offset);
            }
            bool twoRows = people > 0 && carts > 0;
            Fly(Resources.Load<ResourceType>("ResourceTypes/Human"), FirstExpeditionRecovery.HumansKey, people, new Vector2(0, twoRows ? 40 : 0));
            Fly(cart, FirstExpeditionRecovery.CartsKey, carts, new Vector2(0, twoRows ? -40 : 0));
        }
        private Canvas AidCanvas()
        {
            var canvas = Object.FindAnyObjectByType<QuestDialogueView>(FindObjectsInactive.Include)?.GetComponentInParent<Canvas>();
            if (canvas == null)
                foreach (var ui in Object.FindObjectsByType<ResourceUI>())
                    if (ui.DisplaysGlobalResources) { canvas = ui.GetComponentInParent<Canvas>(); break; }
            return canvas;
        }
        private void BeginAidFlight(bool residents)
        {
            showing = true;
            string pendingKey = residents ? ResidentRecovery.AmountKey : PendingCartsKey;
            var resource = residents ? Resources.Load<ResourceType>("ResourceTypes/Human") : cart;
            var canvas = AidCanvas();
            QuestRewardFlight.PlayGrant(canvas, resource, SaveSlotPrefs.GetInt(pendingKey, 0), () =>
            {
                if (this == null || SceneManager.GetActiveScene().name != "Base") return;
                int remaining = SaveSlotPrefs.GetInt(pendingKey, 0);
                if (remaining <= 0) return;
                using (SaveSlotPrefs.Batch())
                {
                    SaveSlotPrefs.SetInt(pendingKey, remaining - 1);
                    RoyalTributeService.AddAidDebt(residents ? 1 : 0, residents ? 0 : 1, null);
                    GlobalResourceManager.Instance.AddResource(resource, 1);
                    SaveSlotPrefs.Save();
                }
                if (remaining == 1) { showing = false; QuestProgress.NotifyChanged(); }
            });
        }
    }
}
