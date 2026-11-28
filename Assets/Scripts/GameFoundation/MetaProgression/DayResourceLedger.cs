using PlayerPrefs = GameFoundation.Saves.SaveSlotPrefs;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public static class DayResourceLedger
    {
        [Serializable]
        public sealed class Entry
        {
            public string resource;
            public int start;
            public int runChange;
            public int baseGained;
            public int baseSpent;
            public int end;
            // Net-zero exchanges still belong in the report. Older saves fall back to their recorded totals.
            public bool hadChanges;
            public bool HasChanges => hadChanges || start != end || runChange != 0 || baseGained != 0 || baseSpent != 0;
            public long ShelterChange => (long)baseGained - baseSpent;
        }

        [Serializable]
        public sealed class Report
        {
            public int frozen;
            public int day;
            public int starved;
            public int runDurationSeconds;
            public List<Entry> entries = new();
        }

        [Serializable]
        private sealed class State
        {
            public int battleDeaths;
            public int frozen;
            public int day;
            public int starved;
            public int runDurationSeconds;
            public bool runActive;
            public List<Entry> entries = new();
            public List<Entry> runStart = new();
        }

        private const string SaveKey = "foundation.dayResourceLedger";
        private static State _state;
        private static float _runStartedAt;
        public static Report LastReport { get; private set; }

        internal static int BattleDeathsToday(int day)
        {
            EnsureDay(day);
            return _state.battleDeaths;
        }

        public static void ResetForSlot()
        {
            _state = null;
            LastReport = null;
            _runStartedAt = 0f;
        }

        public static void EnsureDay(int day)
        {
            if (_state == null && PlayerPrefs.HasKey(SaveKey))
            {
                _state = JsonUtility.FromJson<State>(PlayerPrefs.GetString(SaveKey));
                if (_state != null)
                {
                    foreach (var entry in _state.entries) if (entry.resource == "Berry") entry.resource = "Apple";
                    foreach (var entry in _state.runStart) if (entry.resource == "Berry") entry.resource = "Apple";
                    MergeLegacyIron(_state.entries);
                    MergeLegacyIron(_state.runStart);
                }
            }
            if (_state != null && _state.day == day) return;
            _state = new State { day = day };
            foreach (var pair in Snapshot())
                _state.entries.Add(new Entry { resource = pair.Key, start = pair.Value });
            Save();
        }

        private static void MergeLegacyIron(List<Entry> entries)
        {
            var legacy = entries.Find(entry => entry.resource == "Iron");
            if (legacy == null) return;
            var ore = entries.Find(entry => entry.resource == "IronOre");
            if (ore == null)
            {
                legacy.resource = "IronOre";
                return;
            }
            ore.start += legacy.start;
            ore.end += legacy.end;
            ore.runChange += legacy.runChange;
            ore.baseGained += legacy.baseGained;
            ore.baseSpent += legacy.baseSpent;
            ore.hadChanges |= legacy.hadChanges;
            entries.Remove(legacy);
        }

        public static void BeginRun()
        {
            EnsureDay(DayCycleService.Instance != null ? DayCycleService.Instance.Day : 1);
            if (_state.runActive) return;
            _state.runActive = true;
            _runStartedAt = Time.realtimeSinceStartup;
            _state.runStart.Clear();
            foreach (var pair in Snapshot())
                _state.runStart.Add(new Entry { resource = pair.Key, start = pair.Value });
            Save();
        }

        public static void EnterShelter()
        {
            EnsureDay(DayCycleService.Instance != null ? DayCycleService.Instance.Day : 1);
            // A restored save or a direct scene change may leave an unfinished run in the ledger.
            // Close its snapshot before shelter purchases or the next day's upkeep change resources.
            EndRun();
        }

        public static void EndRun(int durationSeconds = -1, int battleDeaths = 0)
        {
            if (_state == null || !_state.runActive) return;
            var end = Snapshot();
            var start = new Dictionary<string, int>();
            foreach (var entry in _state.runStart) start[entry.resource] = entry.start;
            var names = new HashSet<string>(start.Keys);
            names.UnionWith(end.Keys);
            foreach (string name in names)
            {
                start.TryGetValue(name, out int before);
                end.TryGetValue(name, out int after);
                Entry entry = GetEntry(name);
                entry.runChange += after - before;
                entry.hadChanges |= after != before;
            }
            _state.runDurationSeconds += durationSeconds >= 0 ? durationSeconds
                : _runStartedAt > 0f ? Mathf.Max(0, Mathf.FloorToInt(Time.realtimeSinceStartup - _runStartedAt)) : 0;
            _state.runActive = false;
            _state.battleDeaths += battleDeaths;
            _state.runStart.Clear();
            Save();
        }

        public static void RecordResourceChange(ResourceType type, int change)
        {
            if (type == null || change == 0) return;
            GameFoundation.UI.GameNotifications.Resource(type, change);
            if (GameFoundation.UI.GameNotifications.IsTransfer(type)) return;
            bool atShelter = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Base" ||
                DayCycleService.Instance?.ResolvingProduction == true;
            if (!atShelter && (_state == null || !_state.runActive)) return;
            EnsureDay(DayCycleService.Instance != null ? DayCycleService.Instance.Day : 1);
            if (atShelter) EndRun();
            Entry entry = GetEntry(type.Id);
            if (_state.runActive)
            {
                // The run's net result is still calculated by EndRun, including deployed troops.
                // Persist this flag only once per resource, rather than on every delivery.
                if (!entry.hadChanges) { entry.hadChanges = true; Save(); }
                return;
            }
            entry.hadChanges = true;
            if (change > 0) entry.baseGained += change;
            else entry.baseSpent -= change;
            Save();
        }

        public static void RecordColdDeaths(int deaths)
        {
            if (deaths <= 0) return;
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Format("Умерли от холода: {0}", deaths), GameFoundation.UI.NotificationKind.Negative);
            EnsureDay(DayCycleService.Instance != null ? DayCycleService.Instance.Day : 1);
            _state.frozen += deaths;
            Save();
        }

        public static void RecordStarvation(int deaths)
        {
            if (deaths <= 0) return;
            GameFoundation.UI.GameNotifications.Post(GameFoundation.Localization.GameText.Get("Умерли от голода: ") + deaths, GameFoundation.UI.NotificationKind.Negative);
            EnsureDay(DayCycleService.Instance != null ? DayCycleService.Instance.Day : 1);
            _state.starved += deaths;
            Save();
        }

        public static Report FinishDay(int day)
        {
            EnsureDay(day);
            EndRun();
            var end = Snapshot();
            foreach (var pair in end) GetEntry(pair.Key);
            var report = new Report { day = day, starved = _state.starved, frozen = _state.frozen, runDurationSeconds = _state.runDurationSeconds };
            foreach (var entry in _state.entries)
            {
                end.TryGetValue(entry.resource, out int amount);
                report.entries.Add(new Entry
                {
                    resource = entry.resource, start = entry.start, runChange = entry.runChange,
                    baseGained = entry.baseGained, baseSpent = entry.baseSpent, end = amount, hadChanges = entry.hadChanges
                });
            }
            LastReport = report;
            return report;
        }

        public static void StartNextDay(int day)
        {
            _state = null;
            EnsureDay(day);
        }

        private static Entry GetEntry(string resource)
        {
            foreach (var entry in _state.entries)
                if (entry.resource == resource) return entry;
            var added = new Entry { resource = resource };
            _state.entries.Add(added);
            return added;
        }

        private static Dictionary<string, int> Snapshot()
        {
            var result = new Dictionary<string, int>();
            foreach (var pair in CaptureOwnedResources())
                result[pair.Key.Id] = pair.Value;
            return result;
        }

        public static Dictionary<ResourceType, int> CaptureOwnedResources()
        {
            var result = new Dictionary<ResourceType, int>();
            var manager = GlobalResourceManager.Instance;
            if (manager == null) return result;
            foreach (var pair in manager.GetAllResourcesData())
                if (pair.Key != null) result[pair.Key] = pair.Value;
            if (manager.AvailableResources != null)
                foreach (var resource in manager.AvailableResources)
                    if (resource != null && !result.ContainsKey(resource))
                        result[resource] = manager.GetResourceAmount(resource);
            foreach (var porter in UnityEngine.Object.FindObjectsByType<Porter>())
                if (porter.OwnsCart)
                {
                    result.TryGetValue(porter.CartResource, out int stored);
                    result[porter.CartResource] = stored + 1;
                }
            foreach (var deployment in UnityEngine.Object.FindObjectsByType<WorldMilitaryDeploymentController>(FindObjectsSortMode.None))
                deployment.AddDeployedToSnapshot(result);
            return result;
        }

        private static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(_state));
            PlayerPrefs.Save();
        }
    }
}


