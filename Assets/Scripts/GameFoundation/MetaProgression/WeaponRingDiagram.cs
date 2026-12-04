using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.MetaProgression
{
    public sealed class WeaponRingDiagram : MaskableGraphic
    {
        private const int RingCount = 5;
        private const float Inner = 42, Step = 64;
        private static readonly Color Gold = new Color32(225, 195, 124, 255);
        private static Color ModifierColor(string key, bool positive) => positive != LowerIsBetter(key)
            ? new Color32(153, 215, 129, 255) : new Color32(242, 142, 148, 255);
        private int sectors;
        private int populated;
        private readonly HashSet<int> holes = new();
        private readonly Dictionary<int, TMP_Text> numbers = new();
        private readonly Dictionary<int, float> offsets = new();
        private readonly Dictionary<(string key, int parity), float[]> cellMagnitudes = new();
        internal event System.Action MaskChanged;
        private float minimumRingAttackInterval;
        private PortalTowerBalance.WeaponDefinition definition;
        private static bool IsAttackCadence(string key) => key is "interval" or "supportInterval" or "tick";
        internal static float Resolve(string key, float value, float delta, float minimumRingAttackInterval = 0f,
            PortalTowerBalance.WeaponDefinition definition = null)
        {
            float limit = definition?.RingLimit(key) ?? 0;
            float resolved = ResolveUncapped(key, value + delta, minimumRingAttackInterval);
            if (limit <= 0) return resolved;
            return LowerIsBetter(key) ? Mathf.Max(resolved, limit) : Mathf.Min(resolved, limit);
        }
        private static float ResolveUncapped(string key, float amount, float floor) => key switch
        {
            "interval" or "supportInterval" or "tick" => Mathf.Max(Mathf.Max(PortalTowerBalance.MinimumInterval, floor), amount),
            "burnTick" => Mathf.Max(PortalTowerBalance.MinimumInterval, amount),
            "projectiles" or "areas" or "targets" => Mathf.Max(1, amount),
            "energyCost" or "supportEnergy" => Mathf.Max(.25f, amount),
            "damage" or "healing" or "shield" or "armor" or "range" or "projectileSpeed" or "speed" => Mathf.Max(1, amount),
            "blastSize" or "radius" or "ringWidth" or "impactRadius" or "duration" or "burnDuration" or "chillDuration" or "stunDuration" or "energyPerSecond" => Mathf.Max(.25f, amount),
            "echoChance" or "echoDamage" => Mathf.Clamp(amount, 0, 100),
            _ => Mathf.Max(0, amount)
        };
        private float LimitFor(string key) => Mathf.Max(IsAttackCadence(key) ? minimumRingAttackInterval : 0, definition?.RingLimit(key) ?? 0);
        private float SectorValue(string key,float value,float offset) => Resolve(key,value,offset,minimumRingAttackInterval,definition);
        internal static bool LowerIsBetter(string key) => key is "interval" or "supportInterval" or "tick" or "burnTick"
            or "energyCost" or "supportEnergy" or "energyPerSecond";

        private int rotation;
        private bool equipped;
        private bool previewUncovered;
        internal void PreviewUncovered() { previewUncovered = true; UpdateMask(); }

        internal PortalTowerBalance.Weapon Weapon { get; private set; }
        private static string MaskKeyFor(PortalTowerBalance.Weapon weapon) =>
            $"foundation.arsenal.{weapon.ToString().ToLowerInvariant()}.ringMask.v2";
        private string MaskKey => MaskKeyFor(Weapon);
        private void SaveMask()
        {
            GameFoundation.Saves.SaveSlotPrefs.SetInt(MaskKey + ".equipped", equipped ? 1 : 0);
            GameFoundation.Saves.SaveSlotPrefs.SetString(MaskKey, rotation + ":" + string.Join(",", holes));

            for (int i = 0; i < populated; i++)
                GameFoundation.Saves.SaveSlotPrefs.SetFloat(MaskKey + "." + keys[i], TotalOffset(i));
            GameFoundation.Saves.SaveSlotPrefs.Save();
        }
        private readonly List<string> keys = new();
        internal static float Bonus(PortalTowerBalance.Weapon weapon, string key) =>
            GameFoundation.Saves.SaveSlotPrefs.GetFloat(MaskKeyFor(weapon) + "." + key);

        private static void MigrateFrostSector(PortalTowerBalance.Weapon weapon)
        {
            if (weapon != PortalTowerBalance.Weapon.FrostSeal) return;
            string prefix = MaskKeyFor(weapon);
            string oldRank = prefix + ".upgrade.radius";
            if (GameFoundation.Saves.SaveSlotPrefs.HasKey(oldRank))
            {
                GameFoundation.Saves.SaveSlotPrefs.SetInt(prefix + ".upgrade.chillDuration", GameFoundation.Saves.SaveSlotPrefs.GetInt(oldRank));
                GameFoundation.Saves.SaveSlotPrefs.DeleteKey(oldRank);
            }
            string order = GameFoundation.Saves.SaveSlotPrefs.GetString(prefix + ".order");
            if (order.Contains("radius")) GameFoundation.Saves.SaveSlotPrefs.SetString(prefix + ".order", order.Replace("radius", "chillDuration"));
        }

        internal static void RefreshSavedBonuses(PortalTowerBalance balance, ArcherTower tower)
        {
            if (balance?.arsenal == null) return;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            foreach (var entry in balance.arsenal.entries)
            {
                if (entry == null) continue;
                var definition = balance.FindWeapon(entry.weapon);
                if (definition == null) continue;
                MigrateFrostSector(entry.weapon);
                var stats = PortalWeaponDescription.Stats(null, definition, tower, PortalWeaponProfiles.Selected(entry.weapon));
                stats.RemoveAll(stat => stat.key is "energyPerMinute" or "echoDelay");
                string prefix = MaskKeyFor(entry.weapon);
                var order = GameFoundation.Saves.SaveSlotPrefs.GetString(prefix + ".order").Split(',');
                if (order.Length == stats.Count && new HashSet<string>(order).Count == stats.Count &&
                    System.Array.TrueForAll(order, key => stats.Exists(stat => stat.key == key)))
                    stats.Sort((a, b) => System.Array.IndexOf(order, a.key).CompareTo(System.Array.IndexOf(order, b.key)));
                int sectorCount = stats.Count + stats.Count % 2;
                if (sectorCount == 0) continue;
                var saved = GameFoundation.Saves.SaveSlotPrefs.GetString(prefix).Split(':');
                var openings = new HashSet<int>();
                int turn = 0;
                if (saved.Length == 2 && int.TryParse(saved[0], out turn))
                    foreach (string cell in saved[1].Split(',')) if (int.TryParse(cell, out int id)) openings.Add(id);
                turn = Mathf.Clamp(turn, 0, sectorCount - 1);
                bool hasRing = GameFoundation.Saves.SaveSlotPrefs.GetInt(prefix + ".equipped", openings.Count > 0 ? 1 : 0) == 1;
                for (int sector = 0; sector < stats.Count; sector++)
                {
                    var stat = stats[sector];
                    int rank = GameFoundation.Saves.SaveSlotPrefs.GetInt(prefix + ".upgrade." + stat.key);
                    float sum = RoundedBaseOffset(stat.key, stat.amount, rank);
                    if (hasRing)
                    {
                        var magnitudes = CreateMagnitudes(entry.weapon, stat.key, stat.amount, sector);
                        for (int ring = 2; ring <= RingCount; ring++)
                            for (int cell = 0; cell < ring; cell++)
                                if (openings.Contains(ring * 1000 + ((sector - turn + sectorCount) % sectorCount) * ring + cell))
                                {
                                    sum += CellDelta(magnitudes, sector, ring, cell, rank);
                                }
                    }
                    GameFoundation.Saves.SaveSlotPrefs.SetFloat(prefix + "." + stat.key, sum);
                }
            }
        }

        internal enum HoleEdit { RandomOpening, CloseNegative, OpenPositive }
        internal bool HasGeneratedRing => equipped;
        internal bool IsRotating => rotationAnimation != null;
        internal int Quality => Mathf.Clamp(GameFoundation.Saves.SaveSlotPrefs.GetInt(MaskKey + ".quality"), 0, 4);
        internal int QualityPrice => GameFoundation.Base.EntityBalance.Ring?.qualityPrices is { } prices ? (Quality < prices.Length ? prices[Quality] : 0) : Quality switch { 0 => 10, 1 => 20, 2 => 40, 3 => 80, _ => 0 };
        internal static float QualityRiskMultiplier(int quality) => GameFoundation.Base.EntityBalance.Ring?.qualityRiskMultipliers is { Length: > 0 } multipliers
            ? multipliers[Mathf.Clamp(quality, 0, multipliers.Length - 1)] : quality switch { 1 => .4f, 2 => .2f, 3 => .08f, 4 => .025f, _ => 1f };
        internal Color QualityColor => Quality switch
        {
            1 => new Color32(128, 211, 113, 255), 2 => new Color32(111, 179, 244, 255),
            3 => new Color32(194, 133, 237, 255), 4 => new Color32(246, 170, 70, 255),
            _ => new Color32(184, 180, 188, 255)
        };
        internal string QualityTitle => PortalArsenalPopup.T("ring.quality." + Quality,
            Quality switch { 1 => "Зелёное", 2 => "Синее", 3 => "Фиолетовое", 4 => "Легендарное", _ => "Серое" });
        internal bool ImproveQuality()
        {
            GameFoundation.Quests.RequiredTutorialLessons.Queue("ring.edit");
            if (!equipped || IsRotating || Quality >= 4) return false;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            int next = Quality + 1;
            if (!SpendDust(QualityPrice)) return false;
            GameFoundation.Saves.SaveSlotPrefs.SetInt(MaskKey + ".quality", next);
            GameFoundation.Saves.SaveSlotPrefs.Save();
            SetVerticesDirty();
            return true;
        }
        private string RiskKey(HoleEdit edit) => MaskKey + ".risk." + edit;
        private static int OpeningPairs(int ring, bool maximum)
        {
            var settings = GameFoundation.Base.EntityBalance.Ring;
            var pairs = maximum ? settings?.maximumOpeningPairs : settings?.minimumOpeningPairs;
            return Mathf.Clamp(pairs != null && ring - 2 < pairs.Length ? pairs[ring - 2] : maximum ? ring / 2 : 1, 0, ring / 2);
        }
        internal static int MinimumGeneratedHoles { get { int total=0;for(int ring=2;ring<=RingCount;ring++)total+=2*Mathf.Min(OpeningPairs(ring,false),OpeningPairs(ring,true));return total; } }
        internal static int MaximumGeneratedHoles { get { int total=0;for(int ring=2;ring<=RingCount;ring++)total+=2*OpeningPairs(ring,true);return total; } }
        internal static int EditPrice(HoleEdit edit) => GameFoundation.Base.EntityBalance.Ring?.editPrices is { Length: > 2 } prices ? prices[(int)edit] : edit == HoleEdit.RandomOpening ? 3 : edit == HoleEdit.CloseNegative ? 6 : 10;
        internal int EditRisk(HoleEdit edit)
        {
            int initial = edit == HoleEdit.RandomOpening ? 8 : edit == HoleEdit.CloseNegative ? 12 : 15;
            if (GameFoundation.Base.EntityBalance.Ring?.editRisks is { Length: > 2 } risks) initial = risks[(int)edit];
            float multiplier = QualityRiskMultiplier(Quality);
            return Mathf.CeilToInt(Mathf.Min(100, initial + GameFoundation.Saves.SaveSlotPrefs.GetInt(RiskKey(edit))) * multiplier);
        }

        private bool IsEditCandidate(HoleEdit edit, int ring, int sector, int cell)
        {
            bool open = Open(ring, sector, cell);
            float delta = offsets[ring * 1000 + sector * ring + cell];
            bool beneficial = LowerIsBetter(keys[sector]) ? delta < 0 : delta > 0;
            return edit == HoleEdit.RandomOpening ? !open :
                edit == HoleEdit.CloseNegative ? open && delta != 0 && !beneficial : !open && beneficial;
        }

        internal bool CanEdit(HoleEdit edit) => equipped && rotationAnimation == null && FindEditCandidate(edit, false) >= 0;

        private int FindEditCandidate(HoleEdit edit, bool random)
        {
            int selected = -1, seen = 0;
            for (int ring = 2; ring <= RingCount; ring++)
                for (int sector = 0; sector < populated; sector++)
                    for (int cell = 0; cell < ring; cell++)
                    {
                        if (!IsEditCandidate(edit, ring, sector, cell)) continue;
                        int id = ring * 1000 + ((sector - rotation + sectors) % sectors) * ring + cell;
                        if (!random) return id;
                        if (Random.Range(0, ++seen) == 0) selected = id;
                    }
            return selected;
        }

        internal void EditHole(HoleEdit edit)
        {
            GameFoundation.Quests.RequiredTutorialLessons.Queue("ring.edit");
            if (!equipped || rotationAnimation != null) return;
            int selected = FindEditCandidate(edit, true);
            if (selected < 0) return;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            if (!SpendDust(EditPrice(edit))) return;
            int risk = EditRisk(edit);
            GameFoundation.Saves.SaveSlotPrefs.SetInt(RiskKey(edit), Mathf.Min(100, GameFoundation.Saves.SaveSlotPrefs.GetInt(RiskKey(edit)) + (GameFoundation.Base.EntityBalance.Ring?.riskIncrease ?? 2)));
            if (Random.Range(0, 100) < risk)
            {
                equipped = false;
                holes.Clear();
                rotation = 0;
                visualRotation = 0;
                GameFoundation.UI.GameNotifications.Post(PortalArsenalPopup.T("ring.destroyed", "Кольцо разрушилось"));
            }
            else if (edit == HoleEdit.CloseNegative) holes.Remove(selected);
            else holes.Add(selected);
            SaveMask();
            UpdateMask(refreshHeadings: true);
        }

        internal IEnumerable<TMP_Text> RevealedModifiers()
        {
            foreach (var entry in numbers)
            {
                int ring = entry.Key / 1000, slot = entry.Key % 1000;
                if (ring > 1 && Open(ring, slot / ring, slot % ring)) yield return entry.Value;
            }
        }

        internal void Generate()
        {
            foreach (HoleEdit edit in System.Enum.GetValues(typeof(HoleEdit)))
                GameFoundation.Saves.SaveSlotPrefs.SetInt(RiskKey(edit), 0);
            previewUncovered = false;
            if (rotationAnimation != null) StopCoroutine(rotationAnimation);
            rotationAnimation = null;
            visualRotation = 0;
            holes.Clear();
            rotation = 0;
            equipped = true;
            for (int ring = 2; ring <= RingCount; ring++)
            {
                int maximum = OpeningPairs(ring, true);
                int pairs = Random.Range(Mathf.Min(OpeningPairs(ring, false), maximum), maximum + 1);
                for (int parity = 0; parity < 2; parity++)
                {
                    int remaining = pairs;
                    while (remaining > 0)
                    {
                        int slot = 2 * Random.Range(0, sectors * ring / 2) + parity;
                        if (holes.Add(ring * 1000 + slot)) remaining--;
                    }
                }
            }
            UpdateMask(refreshHeadings: true);
            SaveMask();
        }

        private Coroutine rotationAnimation;
        private float visualRotation;

        internal void Rotate(int direction)
        {
            if (!equipped || rotationAnimation != null) return;
            previewUncovered = false;
            rotationAnimation = StartCoroutine(AnimateRotation(direction));
        }

        private System.Collections.IEnumerator AnimateRotation(int direction)
        {
            const float travel = .42f, duration = .5f, overshoot = .07f;
            float elapsed = 0;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / travel);
                float settle = Mathf.Clamp01((elapsed - travel) / (duration - travel));
                float step = elapsed < travel
                    ? (1 + overshoot) * t * t
                    : Mathf.Lerp(1 + overshoot, 1, Mathf.SmoothStep(0, 1, settle));
                visualRotation = rotation + direction * step;
                UpdateMask();
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            rotation = (rotation + direction + sectors) % sectors;
            visualRotation = rotation;
            rotationAnimation = null;
            UpdateMask(refreshHeadings: true);
            SaveMask();
        }

        protected override void OnDisable()
        {
            if (rotationAnimation != null)
            {
                StopCoroutine(rotationAnimation);
                rotationAnimation = null;
                visualRotation = rotation;
                UpdateMask();
            }
            base.OnDisable();
        }

        private bool Open(int ring, int sector, int cell) => !equipped || ring == 1 ||
            holes.Contains(ring * 1000 + ((sector - rotation + sectors) % sectors) * ring + cell);

        private bool pointerOverWheel;

        internal void SetPointerOverWheel(Vector2 point, Camera camera, bool visible)
        {
            bool hovered = visible &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point, camera, out var local) &&
                local.sqrMagnitude <= Mathf.Pow(Inner + RingCount * Step, 2);
            if (pointerOverWheel == hovered) return;
            pointerOverWheel = hovered;
            UpdateMask();
        }

        private void UpdateMask(bool refreshHeadings = false)
        {
            foreach (var pair in numbers)
            {
                int ring = pair.Key / 1000, slot = pair.Key % 1000;
                int maskSlot = Mathf.FloorToInt(slot + .5f - visualRotation * ring);
                maskSlot = (maskSlot % (sectors * ring) + sectors * ring) % (sectors * ring);
                bool revealed = previewUncovered || ring == 1 || holes.Contains(ring * 1000 + maskSlot);
                pair.Value.enabled = true;
                pair.Value.alpha = revealed ? 1f : pointerOverWheel ? .17f : 0f;
            }
            if (refreshHeadings)
                for (int sector = 0; sector < populated; sector++) LayoutHeading(sector);
            SetVerticesDirty();
            MaskChanged?.Invoke();
        }

        internal float TotalOffset(int sector) => AddOpenCells(sector, SectorUpgrade(keys[sector], sectorStats[sector].amount));

        private float AddOpenCells(int sector, float sum)
        {
            if (!equipped) return sum;
            for (int ring = 2; ring <= RingCount; ring++)
                for (int cell = 0; cell < ring; cell++)
                    if (Open(ring, sector, cell)) sum += offsets[ring * 1000 + sector * ring + cell];
            return sum;
        }

        private string UpgradeKey => MaskKey + ".upgrade.";
        internal static int Dust => GameFoundation.Saves.SaveSlotPrefs.GetInt("foundation.crystalDust");
        internal static event System.Action DustChanged;
        internal static void AddDust(int amount)
        {
            if (GameFoundation.UI.BaseResourceFeedback.TryDeliverDust(amount)) return;
            GameFoundation.UI.BaseResourceFeedback.DustChanged(amount);
            GameFoundation.Saves.SaveSlotPrefs.SetInt("foundation.crystalDust", (int)System.Math.Clamp((long)Dust + amount, 0L, int.MaxValue));
            DustChanged?.Invoke();
        }

        internal static bool SpendDust(int amount)
        {
            if (Dust < amount) return false;
            AddDust(-amount);
            return true;
        }

        internal static int SectorUpgradeCount(PortalTowerBalance.Weapon weapon) =>
            GameFoundation.Saves.SaveSlotPrefs.GetInt(MaskKeyFor(weapon) + ".upgrade.count");

        internal static int FrostTileCount => 1 + Mathf.Clamp(GameFoundation.Saves.SaveSlotPrefs.GetInt(
            MaskKeyFor(PortalTowerBalance.Weapon.FrostSeal) + ".upgrade.chillDuration"), 0, 2);

        internal static event System.Action SectorUpgradesChanged;

        internal int UpgradePrice
        {
            get
            {
                int count = SectorUpgradeCount(Weapon);
                if (GameFoundation.Base.EntityBalance.Ring is { } settings) return settings.SectorPrice(count);
                long a = 1, b = 1;
                for (int i = 0; i < count && a < int.MaxValue; i++) (a, b) = (b, a + b);
                return (int)System.Math.Min(a, int.MaxValue);
            }
        }

        internal int HoveredSector(Vector2 point, Camera camera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point, camera, out var local) ||
                local.magnitude < Inner || local.magnitude > Inner + RingCount * Step) return -1;
            int sector = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(local.x, local.y) / (2 * Mathf.PI) * sectors + .5f, sectors));
            return sector < populated ? sector : -1;
        }

        internal int TutorialRangeSector => keys.IndexOf("range");
        internal string SectorLabel(int sector) => sectorStats[sector].label;
        internal Vector2 UpgradePosition(int sector) => At(sector + .5f, 215);

        internal bool AtUpgradeLimit(int sector)
        {
            if (sector < 0 || sector >= populated) return false;
            var stat = sectorStats[sector];
            float limit = LimitFor(stat.key);
            return limit > 0 && Mathf.Approximately(SectorValue(stat.key, stat.amount, TotalOffset(sector)), limit);
        }

        internal bool CanUpgradeSector(int sector)
        {
            if (sector < 0 || sector >= populated || IsRotating) return false;
            var stat = sectorStats[sector];
            if (LimitFor(stat.key) <= 0) return true;

            float current = ValueFor(stat.key, stat.amount);
            if (Mathf.Approximately(current, LimitFor(stat.key))) return false;
            int nextRank = SectorRank(stat.key) + 1;
            float nextOffset = RoundedBaseOffset(stat.key, stat.amount, nextRank);
            if (equipped)
            {
                var magnitudes = Magnitudes(stat.key, stat.amount, sector);
                for (int ring = 2; ring <= RingCount; ring++)
                    for (int cell = 0; cell < ring; cell++)
                        if (Open(ring, sector, cell)) nextOffset += CellDelta(magnitudes, sector, ring, cell, nextRank);
            }
            float next = SectorValue(stat.key, stat.amount, nextOffset);
            return !Mathf.Approximately(next, current) && (LowerIsBetter(stat.key) ? next < current : next > current);
        }

        internal void Upgrade(int sector)
        {
            if (!CanUpgradeSector(sector)) return;
            bool lesson = Weapon == PortalTowerBalance.Weapon.Bolts && GameFoundation.Quests.RequiredTutorialProgress.RingUpgrade;
            if (lesson && sector != TutorialRangeSector) return;
            int price = UpgradePrice;
            int paid = GameFoundation.Saves.SaveSlotPrefs.GetInt(UpgradeKey + "paid");
            if (price > int.MaxValue - paid || GlobalResourceManager.Instance == null) return;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            if (!GlobalResourceManager.Instance.TrySpendResource(ResourceCatalog.Find("MagicOre"), price)) return;
            string key = UpgradeKey + keys[sector];
            GameFoundation.Saves.SaveSlotPrefs.SetInt(key, GameFoundation.Saves.SaveSlotPrefs.GetInt(key) + 1);
            GameFoundation.Saves.SaveSlotPrefs.SetInt(UpgradeKey + "paid", paid + price);
            GameFoundation.Saves.SaveSlotPrefs.SetInt(UpgradeKey + "count", GameFoundation.Saves.SaveSlotPrefs.GetInt(UpgradeKey + "count") + 1);
            RefreshUpgrades();
            if (lesson && GameFoundation.Saves.SaveSlotPrefs.GetInt(key) >= 3)
                GameFoundation.Quests.RequiredTutorialProgress.Record("ring_upgraded");
        }

        internal int UpgradeRefund => GameFoundation.Saves.SaveSlotPrefs.GetInt(UpgradeKey + "paid");
        internal bool CanResetUpgrades => UpgradeRefund > 0 && GlobalResourceManager.Instance != null && rotationAnimation == null;

        internal void ResetUpgrades(PortalArsenalCatalog catalog)
        {
            if (!CanResetUpgrades) return;
            int paid = UpgradeRefund;
            using var batch = GameFoundation.Saves.SaveSlotPrefs.Batch();
            foreach (var key in keys) GameFoundation.Saves.SaveSlotPrefs.SetInt(UpgradeKey + key, 0);
            GameFoundation.Saves.SaveSlotPrefs.SetInt(UpgradeKey + "paid", 0);
            GameFoundation.Saves.SaveSlotPrefs.SetInt(UpgradeKey + "count", 0);
            PortalArsenalProgress.RelockDependents(catalog, Weapon);
            GlobalResourceManager.Instance.AddResource(ResourceCatalog.Find("MagicOre"), paid);
            RefreshUpgrades();
        }

        private void RefreshUpgrades()
        {
            for (int sector = 0; sector < populated; sector++)
                for (int ring = 1; ring <= RingCount; ring++)
                    for (int cell = 0; cell < ring; cell++)
                    {
                        int id = ring * 1000 + sector * ring + cell;
                        var (value, color, delta) = Cell(sectorStats[sector], sector, ring, cell);
                        numbers[id].text = value;
                        numbers[id].color = color;
                        offsets[id] = delta;
                    }
            SaveMask();
            UpdateMask(refreshHeadings: true);
            SectorUpgradesChanged?.Invoke();
        }

        private int SectorRank(string key) => GameFoundation.Saves.SaveSlotPrefs.GetInt(UpgradeKey + key);

        private float SectorUpgrade(string key, float value)
        {
            return RoundedBaseOffset(key, value, SectorRank(key));
        }

        private static float RoundedBaseOffset(string key, float value, int rank) =>
            RoundedBaseValue(key, value, rank) - value;

        private static float RoundedBaseValue(string key, float value, int rank)
        {
            float initial = QuantizedBase(key, value);
            float step = Mathf.Abs(initial) * (GameFoundation.Base.EntityBalance.Ring?.baseGrowthPercent ?? 10) * .01f * (LowerIsBetter(key) ? -1 : 1);
            return QuantizedBase(key, Resolve(key, initial, step * rank));
        }

        internal static float QuantizedBase(string key, float value)
        {
            float rounded = RoundCellValue(Resolve(key, value, 0));
            float protectedValue = Resolve(key, rounded, 0);
            // Keep the existing minimum without displaying an unusable value below it.
            return protectedValue > rounded
                ? (float)(decimal.Ceiling((decimal)protectedValue * 10m) / 10m) : rounded;
        }

        private readonly List<(TMP_Text caption, Image icon, TMP_Text level, TMP_Text contribution)> headings = new();
        private List<(string key, string label, string value, float amount)> sectorStats;
        private System.Func<string, Sprite> getStatIcon;
        private string OrderKey => MaskKey + ".order";

        internal float ValueFor(string key, float amount)
        {
            int sector = keys.IndexOf(key);
            return SectorValue(key, amount, sector < 0 ? 0 : TotalOffset(sector));
        }

        internal bool CanShuffle => rotationAnimation == null && sectorStats != null && populated >= 2;
        internal void Shuffle()
        {
            if (!CanShuffle) return;
            var previous = string.Join(",", keys);
            do
            {
                for (int i = populated - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (sectorStats[i], sectorStats[j]) = (sectorStats[j], sectorStats[i]);
                }
            } while (string.Join(",", sectorStats.ConvertAll(stat => stat.key)) == previous);

            keys.Clear();
            for (int sector = 0; sector < populated; sector++)
            {
                var stat = sectorStats[sector];
                keys.Add(stat.key);
                for (int ring = 1; ring <= RingCount; ring++)
                    for (int cell = 0; cell < ring; cell++)
                    {
                        int id = ring * 1000 + sector * ring + cell;
                        var (value, color, delta) = Cell(stat, sector, ring, cell);
                        numbers[id].text = value;
                        numbers[id].color = color;
                        offsets[id] = delta;
                    }
            }
            GameFoundation.Saves.SaveSlotPrefs.SetString(OrderKey, string.Join(",", keys));
            SaveMask();
            UpdateMask(refreshHeadings: true);
        }

        internal static float RoundCellValue(float value)
        {
            // Convert before rounding so float representation noise cannot flip a midpoint.
            decimal number = (decimal)value;
            return (float)(System.Math.Abs(number) >= 10m
                ? decimal.Round(number, 0, System.MidpointRounding.AwayFromZero)
                : decimal.Truncate(number * 10m) / 10m);
        }

        private static string FormatCellNumber(float value) =>
            RoundCellValue(value).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        private static string CellUnit(string value) => value.EndsWith("%") ? "%" : value.EndsWith("°") ? "°" : "";

        private (string value, Color color, float delta) Cell(
            (string key, string label, string value, float amount) stat, int sector, int ring, int cell)
        {
            string unit = CellUnit(stat.value);
            if (ring == 1)
            {
                float upgradedBase = RoundedBaseValue(stat.key, stat.amount, SectorRank(stat.key));
                return (FormatCellNumber(SectorValue(stat.key, upgradedBase, 0)) + unit, Gold, 0);
            }
            float delta = CellDelta(Magnitudes(stat.key, stat.amount, sector), sector, ring, cell, SectorRank(stat.key));
            string value = Mathf.Abs(delta) <= .0001f ? "–" :
                (delta > 0 ? "+" : "−") + FormatCellNumber(Mathf.Abs(delta)) + unit;
            return (value, ModifierColor(stat.key, PositiveCell(sector, ring, cell)), delta);
        }

        private static bool PositiveCell(int sector, int ring, int cell) =>
            (sector * ring + cell + (ring == 5 ? 1 : 0)) % 2 == 0;

        private static float CellDelta(float[] magnitudes, int sector, int ring, int cell, int rank)
        {
            float magnitude = RoundCellValue(magnitudes[ring * (ring - 1) / 2 + cell - 1] *
                (1f + rank * (GameFoundation.Base.EntityBalance.Ring?.cellGrowthPercent ?? 100) * .01f));
            return PositiveCell(sector, ring, cell) ? magnitude : -magnitude;
        }

        private float[] Magnitudes(string key, float amount, int sector)
        {
            var cacheKey = (key, sector % 2);
            if (cellMagnitudes.TryGetValue(cacheKey, out var existing)) return existing;
            var values = CreateMagnitudes(Weapon, key, amount, sector);
            cellMagnitudes.Add(cacheKey, values);
            return values;
        }

        private static float[] CreateMagnitudes(PortalTowerBalance.Weapon weapon, string key, float amount, int sector)
        {
            amount = QuantizedBase(key, amount);
            var values = new float[RingCount * (RingCount + 1) / 2 - 1];
            var positive = new List<int>();
            var negative = new List<int>();
            for (int ring = 2; ring <= RingCount; ring++)
                for (int cell = 0; cell < ring; cell++)
                {
                    int index = ring * (ring - 1) / 2 + cell - 1;
                    values[index] = Mathf.Max(0, Modifier(weapon, key, amount, ring, cell)) * (GameFoundation.Base.EntityBalance.Ring?.cellStrengthMultiplier ?? 1.35f);
                    (PositiveCell(sector, ring, cell) ? positive : negative).Add(index);
                }
            for (int i = 0; i < positive.Count; i++)
            {
                float midpoint = (values[positive[i]] + values[negative[i]]) * .5f;
                values[positive[i]] = values[negative[i]] = midpoint;
            }
            int seed = (int)weapon;
            foreach (char letter in key) seed = unchecked(seed * 31 + letter);
            var random = new System.Random(seed);
            VaryMagnitudes(values, positive, random);
            VaryMagnitudes(values, negative, random);
            for (int i = 0; i < values.Length; i++) values[i] = RoundCellValue(values[i]);
            return values;
        }

        private static void VaryMagnitudes(float[] values, List<int> cells, System.Random random)
        {
            var original = (float[])values.Clone();
            for (int i = 0; i < cells.Count * 4; i++)
            {
                int from = cells[random.Next(cells.Count)];
                int to = cells[random.Next(cells.Count)];
                if (from == to) continue;
                float variation = Mathf.Clamp01((GameFoundation.Base.EntityBalance.Ring?.cellVariationPercent ?? 50) * .01f);
                float room = Mathf.Min(values[from] - original[from] * (1-variation), original[to] * (1+variation) - values[to]);
                float moved = Mathf.Max(0, room) * (float)random.NextDouble();
                values[from] -= moved;
                values[to] += moved;
            }
        }

        internal void Build(PortalTowerBalance.Weapon weaponType, Sprite weapon, TMP_FontAsset font,
            List<(string key, string label, string value, float amount)> stats, System.Func<string, Sprite> statIcon, float minimumRingAttackInterval,
            PortalTowerBalance.WeaponDefinition definition)
        {
            Weapon = weaponType;
            this.minimumRingAttackInterval = minimumRingAttackInterval;
            this.definition = definition;
            MigrateFrostSector(weaponType);
            cellMagnitudes.Clear();
            sectorStats = new(stats);
            getStatIcon = statIcon;
            var savedOrder = GameFoundation.Saves.SaveSlotPrefs.GetString(OrderKey).Split(',');
            if (savedOrder.Length == stats.Count && new HashSet<string>(savedOrder).Count == stats.Count &&
                System.Array.TrueForAll(savedOrder, key => stats.Exists(stat => stat.key == key)))
                sectorStats.Sort((a, b) => System.Array.IndexOf(savedOrder, a.key).CompareTo(System.Array.IndexOf(savedOrder, b.key)));
            populated = sectorStats.Count;
            sectors = populated + populated % 2;
            var icon = new GameObject("Weapon icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(transform, false);
            icon.raycastTarget = false;
            ResourceIconSizing.Apply(icon, weapon);
            for (int sector = 0; sector < populated; sector++)
            {
                var stat = sectorStats[sector];
                keys.Add(stat.key);
                var caption = Label(stat.label, Vector2.zero, 23, 158, 60, Gold, font);
                caption.alignment = TextAlignmentOptions.MidlineLeft;
                caption.textWrappingMode = TextWrappingModes.Normal;
                caption.enableAutoSizing = true;
                caption.fontSizeMin = 17;
                caption.fontSizeMax = 23;
                var marker = new GameObject("Stat icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                marker.transform.SetParent(transform, false);
                marker.raycastTarget = false;
                var level = Label("", Vector2.zero, 20, 158, 32, new Color32(244, 206, 137, 255), font);
                var contribution = Label("", Vector2.zero, 22, 100, 32, Gold, font);
                contribution.name = "Cell contribution";
                contribution.rectTransform.SetParent(caption.rectTransform, false);
                contribution.textWrappingMode = TextWrappingModes.NoWrap;
                headings.Add((caption, marker, level, contribution));
                for (int ring = 1; ring <= RingCount; ring++)
                {
                    for (int cell = 0; cell < ring; cell++)
                    {
                        var (value, ink, delta) = Cell(stat, sector, ring, cell);
                        int id = ring * 1000 + sector * ring + cell;
                        offsets[id] = delta;
                        float radius = Inner + (ring - .5f) * Step;
                        float cellWidth = 2f * radius * Mathf.Sin(Mathf.PI / (sectors * ring)) * .92f;
                        numbers[id] = Label(value, At(sector + (cell + .5f) / ring, radius),
                            ring == 1 ? 34 : 32, cellWidth, 40, ink, font);
                    }
                }
            }
            var saved = GameFoundation.Saves.SaveSlotPrefs.GetString(MaskKey).Split(':');
            if (saved.Length == 2 && int.TryParse(saved[0], out rotation))
            {
                rotation = Mathf.Clamp(rotation, 0, sectors - 1);
                foreach (string item in saved[1].Split(','))
                    if (int.TryParse(item, out int id)) holes.Add(id);
                equipped = GameFoundation.Saves.SaveSlotPrefs.GetInt(MaskKey + ".equipped", holes.Count > 0 ? 1 : 0) == 1;
                visualRotation = rotation;
            }
            SaveMask();
            UpdateMask(refreshHeadings: true);

        }

        private static float Modifier(PortalTowerBalance.Weapon weapon, string key, float current, int ring, int cell)
        {
            var ranks = PortalWeaponEnhancements.Table?.Find(weapon)?.ranks;
            if (ranks == null || ranks.Count == 0)
                return Mathf.Max(.01f, Mathf.Round(Mathf.Abs(current) * (GameFoundation.Base.EntityBalance.Ring?.fallbackCellPercent ?? 15)) / 100f);
            int first = ring switch { 2 => 0, 3 => 1, 4 => 3, _ => 5 };
            int index = Mathf.Min(ranks.Count - 1, first + cell / 2);
            var rank = ranks[index];
            var previous = index == 0 ? null : ranks[index - 1];
            if (key == "energyPerMinute") return 0;
            if (key == "damage") return rank.damage - (previous?.damage ?? 0);
            if (key == "interval") return rank.intervalReduction - (previous?.intervalReduction ?? 0);

            // The first real cadence upgrade sets the reference for prototype-only stats.
            // Scale their own units instead of treating one energy as one damage.
            return Mathf.Max(.01f, Mathf.Round(Mathf.Abs(current) * (GameFoundation.Base.EntityBalance.Ring?.fallbackCellPercent ?? 15)) / 100f);
        }

        private Vector2 At(float sector, float radius)
        {
            float angle = (sector - .5f) * 2 * Mathf.PI / sectors;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
        }

        private TMP_Text Label(string value, Vector2 position, float size, float width, float height, Color ink, TMP_FontAsset font)
        {
            var label = new GameObject(value, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(transform, false);
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.font = font;
            label.text = value;
            label.fontSize = size;
            if (height == 40)
            {
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 16;
                label.fontSizeMax = size;
            }
            label.alignment = TextAlignmentOptions.Center;
            label.color = ink;
            label.raycastTarget = false;
            return label;
        }

        private void LayoutHeading(int sector)
        {
            const float maxWidth = 158, captionHeight = 48, gap = 6;
            var (caption, icon, level, contribution) = headings[sector];
            var stat = sectorStats[sector];
            string label = stat.label, key = stat.key;
            var sprite = getStatIcon(key);
            // Each individual cell is already quantized to tenths. Preserve that precision in the sum.
            float cells = AddOpenCells(sector, 0);
            if (LimitFor(key) > 0)
            {
                float rankOffset = SectorUpgrade(key, stat.amount);
                cells = SectorValue(key, stat.amount, rankOffset + cells) - SectorValue(key, stat.amount, rankOffset);
            }
            float delta = Mathf.Round(cells * 10f) / 10f;
            contribution.enabled = delta != 0;
            float contributionSpace = 0;
            if (contribution.enabled)
            {
                string amount = Mathf.Abs(delta).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                contribution.text = $"({(delta > 0 ? "+" : "−")}{amount}{CellUnit(stat.value)})";
                contribution.color = ModifierColor(key, delta > 0);
                contribution.ForceMeshUpdate(true);
                contributionSpace = gap + contribution.textBounds.size.x;
            }
            else contribution.text = "";
            float panelHalfWidth = rectTransform.rect.width * .5f;
            var axis = At(sector + .5f, 1);
            bool vertical = Mathf.Abs(axis.x) < .01f;
            float radius = Inner + RingCount * Step;
            caption.text = label;
            // Reusing a caption after shuffle must not inherit its previous auto-sized font.
            caption.fontSize = caption.fontSizeMax;
            ResourceIconSizing.Apply(icon, sprite);
            float iconWidth = sprite != null ? icon.rectTransform.rect.width : 0;
            float halfHeight = Mathf.Max(captionHeight + 24, icon.rectTransform.rect.height) * .5f;
            float y = vertical ? Mathf.Sign(axis.y) * (radius + halfHeight) : Mathf.Clamp(axis.y * 390, -271, 300);
            float closestY = Mathf.Max(0, Mathf.Abs(y) - halfHeight);
            float edge = Mathf.Sqrt(Mathf.Max(0, radius * radius - closestY * closestY)) + 10;
            float headingWidth = vertical ? 290 : maxWidth;
            float available = vertical ? headingWidth : panelHalfWidth - edge - iconWidth - gap - contributionSpace;
            float width = Mathf.Min(headingWidth, Mathf.Max(1, available), caption.GetPreferredValues(label, Mathf.Infinity, Mathf.Infinity).x + 4);
            float groupWidth = iconWidth + gap + width + contributionSpace;
            float x = vertical ? -groupWidth * .5f : axis.x > 0 ? edge : -edge - groupWidth;
            caption.rectTransform.sizeDelta = new Vector2(width, captionHeight);
            caption.rectTransform.anchoredPosition = new Vector2(x + iconWidth + gap + width * .5f, y + 8);
            caption.ForceMeshUpdate(true);
            var bounds = caption.textBounds;
            if (contribution.enabled)
            {
                var numberBounds = contribution.textBounds;
                contribution.rectTransform.anchoredPosition = new Vector2(bounds.max.x + gap - numberBounds.min.x,
                    bounds.center.y - numberBounds.center.y);
            }
            if (vertical)
            {
                // Mirror the actual caption/icon group around the wheel, independently of
                // one/two-line wrapping and without including the separate level caption.
                float groupHeight = Mathf.Max(bounds.size.y, icon.rectTransform.rect.height);
                float centerY = Mathf.Sign(axis.y) * (radius + 14 + groupHeight * .5f);
                caption.rectTransform.anchoredPosition = new Vector2(caption.rectTransform.anchoredPosition.x,
                    centerY - bounds.center.y);
            }
            float captionY = caption.rectTransform.anchoredPosition.y;
            icon.rectTransform.anchoredPosition = new Vector2(x + iconWidth * .5f, captionY + bounds.center.y);
            int rank = SectorRank(key);
            level.alignment = TextAlignmentOptions.TopLeft;
            level.rectTransform.anchoredPosition = new Vector2(Mathf.Min(panelHalfWidth - maxWidth * .5f, x + iconWidth + gap + maxWidth * .5f),
                captionY + bounds.min.y - 4 - level.rectTransform.rect.height * .5f);
            level.text = rank > 0 ? PortalArsenalPopup.T("ring.level", GameFoundation.Localization.LocalizationService.Instance?.Language == "en" ? "Level:" : "Уровень:") + " " + (rank + 1) : "";
            if (vertical)
            {
                level.alignment = TextAlignmentOptions.Top;
                level.rectTransform.anchoredPosition = new Vector2(caption.rectTransform.anchoredPosition.x,
                    level.rectTransform.anchoredPosition.y);
                level.ForceMeshUpdate(true);
                if (axis.y > 0 && rank > 0)
                {
                    float shift = Mathf.Max(0, radius + 14 - level.rectTransform.anchoredPosition.y - level.textBounds.min.y);
                    caption.rectTransform.anchoredPosition += Vector2.up * shift;
                    icon.rectTransform.anchoredPosition += Vector2.up * shift;
                    level.rectTransform.anchoredPosition += Vector2.up * shift;
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (int sector = 0; sector < sectors; sector++)
            {
                Arc(mesh, sector, sector + 1, 0, Inner, new Color32(50, 38, 60, 255));
                for (int ring = 1; ring <= RingCount; ring++)
                {
                    for (int cell = 0; cell < ring; cell++)
                    {
                        float start = sector + (float)cell / ring;
                        float end = sector + (cell + 1f) / ring;
                        float radius = Inner + (ring - 1) * Step;
                        var ink = sector >= populated ? new Color32(34, 29, 39, 255) :
                            sector % 2 == 0 ? new Color32(81, 65, 57, 255) : new Color32(65, 52, 51, 255);
                        Arc(mesh, start, end, radius, radius + Step, ink);
                        Bevel(mesh, start, end, radius, new Color32(132, 103, 76, 255), new Color32(44, 33, 34, 255));
                    }
                }
            }
            if (previewUncovered) return;
            for (int sector = 0; sector < sectors; sector++)
            {
                byte opacity = pointerOverWheel ? (byte)239 : (byte)255;
                Color shade = sector % 2 == 0 ? new Color32(35, 28, 47, opacity) : new Color32(24, 21, 36, opacity);
                if (equipped)
                {
                    shade = Color.Lerp(shade, QualityColor, sector % 2 == 0 ? .18f : .11f);
                    shade.a = opacity / 255f;
                }
                for (int ring = 2; ring <= RingCount; ring++)
                {
                    float radius = Inner + (ring - 1) * Step;
                    for (int cell = 0; cell < ring; cell++)
                    {
                        float start = sector + visualRotation + (float)cell / ring;
                        float end = start + 1f / ring;
                        if (holes.Contains(ring * 1000 + sector * ring + cell))
                        {
                            Bevel(mesh, start, end, radius, new Color32(170, 137, 98, 255), new Color32(91, 68, 86, 255));
                            continue;
                        }
                        Arc(mesh, start, end, radius, radius + Step, shade);
                        Bevel(mesh, start, end, radius, new Color32(69, 56, 87, 255), new Color32(17, 14, 26, 255));
                    }
                }
            }
            if (equipped)
            {
                // A continuous inset metal rim follows the wheel, rather than a low-sided polygon.
                float radius = Inner + RingCount * Step;
                Arc(mesh, 0, sectors, radius - 5, radius, new Color32(12, 10, 19, 255));
                Arc(mesh, 0, sectors, radius - 4, radius - 1, Color.Lerp(QualityColor, Color.black, .35f));
                Arc(mesh, 0, sectors, radius - 4, radius - 3, Color.Lerp(QualityColor, Color.white, .28f));
                Arc(mesh, 0, sectors, radius - 1, radius, Color.Lerp(QualityColor, Color.black, .65f));
            }
        }

        private void Bevel(VertexHelper mesh, float start, float end, float radius, Color light, Color shadow)
        {
            float edge = Mathf.Min((end - start) * .12f, sectors * 2f / (2f * Mathf.PI * radius));
            Arc(mesh, start, end, radius, radius + 2, light);
            Arc(mesh, start, start + edge, radius + 2, radius + Step - 2, light);
            Arc(mesh, end - edge, end, radius + 2, radius + Step - 2, shadow);
            Arc(mesh, start, end, radius + Step - 2, radius + Step, shadow);
        }

        private void Arc(VertexHelper mesh, float start, float end, float inner, float outer, Color ink)
        {
            // Keep equal angular detail for a tiny cell and a full-circle quality border.
            // A fixed count made the full border a visibly broken ten-sided outline.
            int segments = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(end - start) / Mathf.Max(1, sectors) * 256));
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.Lerp(start, end, (float)i / segments);
                float b = Mathf.Lerp(start, end, (float)(i + 1) / segments);
                int vertex = mesh.currentVertCount;
                mesh.AddVert(At(a, inner), ink, Vector2.zero);
                mesh.AddVert(At(a, outer), ink, Vector2.zero);
                mesh.AddVert(At(b, outer), ink, Vector2.zero);
                mesh.AddVert(At(b, inner), ink, Vector2.zero);
                mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
                mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
            }
        }
    }
}
