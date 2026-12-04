using PlayerPrefs = GameFoundation.Saves.SaveSlotPrefs;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    [Serializable]
    public class PortalSite
    {
        public string locationId;
        public int difficulty;
        public bool active;
        [HideInInspector] public float x;
        [HideInInspector] public float y;
    }
    [DefaultExecutionOrder(-100)]
    public sealed class DayCycleService : MonoBehaviour
    {
        [SerializeField] private GameFoundation.Base.ForestForagingSettings forestForaging;
        private void Update()
        {
            GameFoundation.Base.ForestForagingService.CompleteIfReady(forestForaging);
            GameFoundation.Base.ForagingInputLock.SetLocked(GameFoundation.Base.ForestForagingService.IsPending);
        }
        public readonly struct FoodForecast
        {
            public readonly int Humans;
            public readonly int Swordsmen;
            public readonly int Archers;
            public readonly int Spearmen;
            public readonly int Slingers;
            public readonly int Residents;
            public readonly int Berries;
            public readonly int Crowns;
            public readonly int BattleDeaths, Homeless;
            public int Food => Berries;
            public int Starving => Mathf.Max(0, Residents - Food);
            public int BattleScore => Score(BattleDeaths == 0);
            public int FoodScore => Score(Starving == 0);
            public int HousingScore => Score(Homeless == 0);
            public int CrownDelta => BattleScore + FoodScore + HousingScore;
            private static int Score(bool met) => met ? GameFoundation.Base.EntityBalance.Daily?.crownsPerMetCondition ?? 1
                : -(GameFoundation.Base.EntityBalance.Daily?.crownsPerMissedCondition ?? 1);

            public FoodForecast(int humans, int swordsmen, int archers, int berries, int crowns, int spearmen = 0, int slingers = 0, int otherWarriors = 0,
                int battleDeaths = 0, int homeless = 0)
            {
                Humans = humans;
                Swordsmen = swordsmen;
                Archers = archers;
                Spearmen = spearmen;
                Slingers = slingers;
                Residents = humans + swordsmen + archers + spearmen + slingers + otherWarriors;
                Berries = berries;
                Crowns = crowns;
                BattleDeaths = battleDeaths;
                Homeless = homeless;
            }
        }
        public static DayCycleService Instance { get; private set; }
        public static int CurrentPortalDifficulty => Instance != null ? Instance.SelectedPortalDifficulty : 1;
        public static string CurrentPortalLocationId => Instance != null ? Instance.SelectedPortalLocationId : "forest";
        public int Day { get; private set; } = 1; public bool SearchedToday { get; private set; } public bool EnteredToday { get; private set; }
        public int SelectedPortalDifficulty { get; private set; } = 1;
        public string SelectedPortalLocationId { get; private set; } = "forest";
        public int RefugeesAvailable { get; private set; } = 2;
        public int SharedBeds { get; private set; }
        private bool arrangingBeds;
        private static int BedPrice(int places) => places == 0 ? 0 : 1 + places / 2;
        public int SharingPrice(int homeless) => BedPrice(SharedBeds + homeless) - BedPrice(SharedBeds);

        public bool TryShareHousing()
        {
            if (arrangingBeds || GameFoundation.Base.ForestForagingService.IsPending) return false;
            var forecast = GetFoodForecast();
            if (forecast.Homeless == 0) return false;
            int price = SharingPrice(forecast.Homeless);
            if (forecast.Crowns < price) return false;
            using var save = PlayerPrefs.Batch();
            arrangingBeds = true;
            try
            {
                if (price > 0 && !GlobalResourceManager.Instance.TrySpendResource(Find("Crown"), price)) return false;
                SharedBeds += forecast.Homeless;
                Save();
                Changed?.Invoke();
                return true;
            }
            finally { arrangingBeds = false; }
        }
        public bool CanAdmitRefugee => RefugeesAvailable > 0 && GlobalResourceManager.Instance != null;
        public List<PortalSite> Portals { get; private set; } = new(); public event Action Changed;
        public const int MaxPortals = 6;
        private const string Key="foundation.daycycle";
        private int totalPortalEntries;
        internal static int ExpeditionNumber => Instance?.totalPortalEntries ?? 0;
        private bool firstPortalRun;
        public static bool IsFirstPortalRun => !PlaytestSettings.TutorialsAndQuestsDisabled && (Instance != null ? Instance.firstPortalRun || Instance.totalPortalEntries == 0 :
            (JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Key, "{}")) ?? new Data()).totalPortalEntries == 0);
        private void OnEnable()
        {
            // Awake does not run again after a Play Mode script reload.
            if (Instance == null) Instance = this;
            PlayerPrefs.SelectionChanged -= ReloadSelectedSlot;
            PlayerPrefs.SelectionChanged += ReloadSelectedSlot;
        }
        private void OnDisable() => PlayerPrefs.SelectionChanged -= ReloadSelectedSlot;
        private void ReloadSelectedSlot()
        {
            if (Instance != this) return;
            // This persistent service survives the menu; an empty slot has no saved fields to overwrite it.
            Day = 1; SharedBeds = 0; SearchedToday = EnteredToday = false;
            totalPortalEntries = 0; firstPortalRun = false;
            RefugeesAvailable = GameFoundation.Base.EntityBalance.Arrivals?.firstArrival ?? 2; SelectedPortalDifficulty = 1; SelectedPortalLocationId = "forest";
            Portals = new List<PortalSite>();
            Load();
            EnsureFixedPortals();
            PortalProgression.MigrateLegacyAccess(Portals);
            Changed?.Invoke();
        }
        private void OnDestroy()
        {
            GameFoundation.Base.ForagingInputLock.SetLocked(false);
            if (Instance == this) Instance = null;
        }
        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Load();
            EnsureFixedPortals();
            PortalProgression.MigrateLegacyAccess(Portals);
            Save();
        }

        public static IReadOnlyList<PortalLocationDefinition> GetPortalLocations() =>
            (ProjectReferences.Instance != null ? ProjectReferences.Instance.portalLocations : Array.Empty<PortalLocationDefinition>())
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.LocationId))
                .OrderBy(item => item.DangerSkulls)
                .ToArray();

        public static PortalLocationDefinition GetPortalLocation(string locationId) =>
            GetPortalLocations().FirstOrDefault(item => item.LocationId == locationId);

        public void Search() { }

        public bool Activate(PortalSite site)
        {
            if (site == null || !Portals.Contains(site) || site.active) return false;
            PortalLocationDefinition location = GetPortalLocation(site.locationId);
            if (!PortalProgression.IsUnlocked(location)) return false;
            site.active = true;
            Save();
            Changed?.Invoke();
            return true;
        }

        public const int MinimumExpeditionResidents = 2;
        public static int MissingExpeditionResidents => Mathf.Max(0, MinimumExpeditionResidents -
            GameFoundation.Base.CraftProduction.FreeResidents(ResourceCatalog.Find("Human")));
        public static int MissingExpeditionCarts => Mathf.Max(0, 1 -
            (GlobalResourceManager.Instance?.GetResourceAmount(ResourceCatalog.Find("Cart")) ?? 0));
        public bool HasExpeditionResidents => MissingExpeditionResidents == 0;
        public bool HasExpeditionParty => HasExpeditionResidents && MissingExpeditionCarts == 0;

        public bool Enter(PortalSite site)
        {
            if (GameFoundation.Base.ForestForagingService.IsPending) return false;
            if (site == null || !Portals.Contains(site) || EnteredToday || !HasExpeditionParty) return false;
            PortalLocationDefinition location = GetPortalLocation(site.locationId);
            if (!PortalProgression.IsUnlocked(location)) return false;
            PlayerPrefs.BeginRunCheckpoint();
            site.active = true;
            EnteredToday = true;
            firstPortalRun = totalPortalEntries == 0;
            totalPortalEntries++;
            SelectedPortalLocationId = location.LocationId;
            SelectedPortalDifficulty = location.DangerSkulls;
            ExpeditionContracts.Begin(location.LocationId);
            Save();
            Changed?.Invoke();
            return true;
        }

        public void DeactivateSelectedPortal()
        {
            firstPortalRun = false;
            PortalSite selected = Portals.FirstOrDefault(item => item.locationId == SelectedPortalLocationId);
            if (selected == null || !selected.active) return;
            selected.active = false;
            Save();
            Changed?.Invoke();
        }
        /// <summary>Debug calendar shift shared by every day-based quest; skips the daily economy.</summary>
        public void ShiftQuestDays(int delta)
        {
            int target = (int)Math.Max(1L,Math.Min(int.MaxValue,(long)Day+delta));
            if (target == Day) return;
            Day = target; Save(); Changed?.Invoke();
            GameFoundation.Quests.QuestProgress.NotifyChanged();
        }
        public void NextDay()
        {
            if (GameFoundation.Base.ForestForagingService.IsPending) return;
            using var save = GameFoundation.Saves.SaveSlotPrefs.Batch();
            DayResourceLedger.EnterShelter();
            // A resident already accepted at the camp belongs to this night's population, even mid-flight.
            GameFoundation.UI.BaseResourceFeedback.RecoverDeliveries();
            using var quiet = GameFoundation.UI.BaseResourceFeedback.At(null, true);
            GameFoundation.Base.HousingDistrict.Produce();
            var night = GetFoodForecast(false);
            ConsumeFood(night);
            ApplyColdDeaths();
            GameFoundation.Base.CraftProduction.ReconcileWorkers();
            MilitaryExperienceService.HealAll();
            UpdateCrowns(night.CrownDelta);
            DayResourceLedger.FinishDay(Day);
            Day++;
            SharedBeds = 0;
            SearchedToday = false;
            EnteredToday = false;
            firstPortalRun = false;
            RefugeesAvailable = PlayerPrefs.GetInt("foundation.refugees.firstArrival", 0) == 0 ? (GameFoundation.Base.EntityBalance.Arrivals?.firstArrival ?? 2) : UnityEngine.Random.Range(GameFoundation.Base.EntityBalance.Arrivals?.minimumArrival ?? 1, (GameFoundation.Base.EntityBalance.Arrivals?.maximumArrival ?? 3) + 1);
            Save();
            DayResourceLedger.StartNextDay(Day);
            GameFoundation.Base.BuildingUpgradeService.NotifyChanged();
            Changed?.Invoke();
        }
        // Only a settled expedition advances workshop time. The marker is part of
        // the run checkpoint, so abandoning a run cannot consume a working day.
        public void CompleteProductionDay()
        {
            const string key = "foundation.craft.completedDay";
            if (!EnteredToday || PlayerPrefs.GetInt(key, 0) >= Day) return;
            using var save = PlayerPrefs.Batch();
            PlayerPrefs.SetInt(key, Day);
            PlayerPrefs.SetInt(GameFoundation.Quests.StartingExpeditionQuests.ReturnedKey,
                Mathf.Max(totalPortalEntries, PlayerPrefs.GetInt(GameFoundation.Quests.StartingExpeditionQuests.ReturnedKey)));
            ResolvingProduction = true;
            try { GameFoundation.Base.CraftProduction.AdvanceDay(); }
            finally { ResolvingProduction = false; }
            PlayerPrefs.Save();
        }
        internal bool ResolvingProduction { get; private set; }
        public bool AdmitRefugee()
        {
            if (!CanAdmitRefugee || Find("Human") is not ResourceType human) return false;
            using var save = PlayerPrefs.Batch();
            // The initial group may already be in camp before the first house is built.
            PlayerPrefs.SetInt("foundation.refugees.firstArrival", 1);
            RefugeesAvailable--;
            GlobalResourceManager.Instance.AddResource(human, 1);
            Save();
            Changed?.Invoke();
            return true;
        }
        public void EnsureFirstRefugees()
        {
            if (PlayerPrefs.GetInt("foundation.refugees.firstArrival", 0) != 0) return;
            RefugeesAvailable = GameFoundation.Base.EntityBalance.Arrivals?.firstArrival ?? 2;
            PlayerPrefs.SetInt("foundation.refugees.firstArrival", 1);
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.RefugeesArrival, .7f);
            Save(); Changed?.Invoke();
        }
        public FoodForecast GetFoodForecast(bool includeProduction = true)
        {
            var resources = GlobalResourceManager.Instance;
            if (resources == null) return new FoodForecast(0, 0, 0, 0, 0);
            var humans = Find("Human");
            var swordsmen = Find("Swordsman");
            var archers = Find("Archer");
            var berries = Find("Berry");
            var crowns = Find("Crown");
            var incoming = GameFoundation.UI.BaseResourceFeedback.IncomingForNight;
            int residents = humans == null ? 0 : (int)Math.Min(int.MaxValue, resources.GetResourceAmount(humans) + incoming.residents);
            return new FoodForecast(
                residents,
                swordsmen == null ? 0 : resources.GetResourceAmount(swordsmen),
                archers == null ? 0 : resources.GetResourceAmount(archers),
                (int)Math.Min(int.MaxValue, incoming.food + (berries == null ? 0 : resources.GetResourceAmount(berries)) +
                    (includeProduction ? GameFoundation.Base.HousingDistrict.Forecast().Food : 0)),
                crowns == null ? 0 : resources.GetResourceAmount(crowns),
                Find("Spearman") is ResourceType spearmen ? resources.GetResourceAmount(spearmen) : 0,
                Find("Slinger") is ResourceType slingers ? resources.GetResourceAmount(slingers) : 0,
                ResourceCatalog.All.Where(r => r.isMilitaryUnit && r.Id != "Swordsman" && r.Id != "Archer" && r.Id != "Spearman" && r.Id != "Slinger").Sum(resources.GetResourceAmount),
                DayResourceLedger.BattleDeathsToday(Day), Unhoused(residents));
        }

        private int Unhoused(int civilians) => Mathf.Max(0, civilians - GameFoundation.Base.HousingDistrict.Capacity - SharedBeds);

        private int ConsumeFood(FoodForecast forecast)
        {
            var resources = GlobalResourceManager.Instance;
            var humans = Find("Human");
            if (resources == null || humans == null) return 0;
            var need = forecast.Residents;
            var food = Find("Berry");
            int take = Mathf.Min(need, forecast.Food);
            if (take > 0 && resources.TrySpendResource(food, take)) need -= take;
            if (need > 0)
            {
                int deaths = KillRandomResidents(resources, forecast, need);
                DayResourceLedger.RecordStarvation(deaths);
                return deaths;
            }
            return 0;
        }

        private void ApplyColdDeaths()
        {
            var resources = GlobalResourceManager.Instance;
            var humans = Find("Human");
            if (resources == null || humans == null) return;
            int homeless = Unhoused(resources.GetResourceAmount(humans));
            int deaths = 0;
            for (int i = 0; i < homeless; i++)
                if (UnityEngine.Random.value < (GameFoundation.Base.EntityBalance.Daily?.homelessDeathChance ?? .5f)) deaths++;
            if (deaths == 0) return;
            resources.TrySpendResource(humans, deaths);
            DayResourceLedger.RecordColdDeaths(deaths);
        }

        private static void UpdateCrowns(int delta)
        {
            GlobalResourceManager resources = GlobalResourceManager.Instance;
            ResourceType crowns = Find("Crown");
            if (resources == null || crowns == null) return;
            if (delta < 0) resources.TrySpendResource(crowns, Mathf.Min(resources.GetResourceAmount(crowns), -delta));
            else if (delta > 0) resources.AddResource(crowns, delta);
        }

        private static int KillRandomResidents(GlobalResourceManager resources, FoodForecast forecast, int requestedDeaths)
        {
            var population = ResourceCatalog.All.Where(r => r.isHumanResource || r.isMilitaryUnit)
                .Select(r => (Type: r, Count: resources.GetResourceAmount(r))).Where(r => r.Count > 0).ToList();
            int deaths = Mathf.Min(requestedDeaths, population.Sum(r => r.Count));
            for (int i = 0; i < deaths; i++)
            {
                int roll = UnityEngine.Random.Range(0, population.Sum(r => r.Count));
                for (int j = 0; j < population.Count; j++)
                {
                    var entry = population[j];
                    if (roll >= entry.Count) { roll -= entry.Count; continue; }
                    resources.TrySpendResource(entry.Type, 1);
                    population[j] = (entry.Type, entry.Count - 1);
                    if (entry.Type.isMilitaryUnit)
                    {
                        var lost = MilitaryExperienceService.RemoveStored(entry.Type);
                        if (lost?.weaponItem?.Valid == true)
                        {
                            resources.AddResource(Find(lost.weaponItem.type), 1, lost.weaponItem);
                            if (lost.armorItem?.Valid == true) resources.AddResource(Find(lost.armorItem.type), 1, lost.armorItem);
                            break;
                        }
                        var recruitment = GameFoundation.Base.EntityBalance.Recruitment(entry.Type);
                        if (recruitment != null)
                        {
                            if (recruitment.weapon != null && recruitment.weaponAmount > 0) resources.AddResource(recruitment.weapon, recruitment.weaponAmount);
                            if (recruitment.armor != null && recruitment.armorAmount > 0) resources.AddResource(recruitment.armor, recruitment.armorAmount);
                            break;
                        }
                        string weapon = entry.Type.Id switch { "Swordsman" => "Sword", "Archer" => "Bow", "Spearman" => "Spear", "Crossbowman" => "Crossbow", _ => null };
                        if (weapon != null) resources.AddResource(Find(weapon), 1);
                        string armor = entry.Type.Id switch { "Swordsman" or "Crossbowman" => "IronArmor", "Archer" => "LeatherArmor", _ => null };
                        if (armor != null) resources.AddResource(Find(armor), 1);
                    }
                    break;
                }
            }
            return deaths;
        }

        private static ResourceType Find(string name) => ResourceCatalog.Find(name);
        private void EnsureFixedPortals()
        {
            IReadOnlyList<PortalLocationDefinition> locations = GetPortalLocations();
            if (locations.Count == 0) return;
            List<PortalSite> previous = Portals ?? new List<PortalSite>();
            var fixedPortals = new List<PortalSite>(locations.Count);
            foreach (PortalLocationDefinition location in locations)
            {
                PortalSite saved = previous.FirstOrDefault(item => item.locationId == location.LocationId);
                if (saved == null)
                    saved = previous.FirstOrDefault(item => string.IsNullOrEmpty(item.locationId) && item.difficulty == location.Difficulty);
                fixedPortals.Add(new PortalSite
                {
                    locationId = location.LocationId,
                    difficulty = location.Difficulty,
                    active = saved != null && saved.active
                });
            }
            Portals = fixedPortals;
            SearchedToday = true;
        }

        private void Save(){PlayerPrefs.SetString(Key,JsonUtility.ToJson(new Data{sharedBeds=SharedBeds,totalPortalEntries=totalPortalEntries,firstPortalRun=firstPortalRun,day=Day,searched=SearchedToday,entered=EnteredToday,refugees=RefugeesAvailable,selectedDifficulty=SelectedPortalDifficulty,selectedLocationId=SelectedPortalLocationId,portals=Portals}));PlayerPrefs.Save();}
        private void Load(){if(!PlayerPrefs.HasKey(Key))return;var json=PlayerPrefs.GetString(Key);var d=JsonUtility.FromJson<Data>(json);if(d==null)return;SharedBeds=Mathf.Max(0,d.sharedBeds);totalPortalEntries=json.Contains("\"totalPortalEntries\"")?d.totalPortalEntries:(d.day>1||d.entered?1:0);firstPortalRun=d.firstPortalRun;Day=Mathf.Max(1,d.day);SearchedToday=d.searched;EnteredToday=d.entered;RefugeesAvailable=json.Contains("\"refugees\"")?d.refugees:2;SelectedPortalDifficulty=Mathf.Clamp(d.selectedDifficulty<=0?1:d.selectedDifficulty,1,FieldExpedition.MaxDanger);SelectedPortalLocationId=string.IsNullOrEmpty(d.selectedLocationId)?"forest":d.selectedLocationId;Portals=d.portals??new();}
        [Serializable] private class Data{public int sharedBeds;public int totalPortalEntries;public bool firstPortalRun;public int day=1;public bool searched,entered;public int refugees=2;public int selectedDifficulty=1;public string selectedLocationId="forest";public List<PortalSite> portals;}
    }
}


