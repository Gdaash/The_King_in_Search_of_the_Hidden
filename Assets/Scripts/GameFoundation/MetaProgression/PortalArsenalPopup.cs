using Input = GameFoundation.InputSupport.PlayerInput;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Localization;
using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.MetaProgression
{
    public sealed partial class PortalArsenalPopup : MonoBehaviour
    {
        public TMP_Text heading, listHeading, detailHeading, description, requirement, actionLabel;
        public UnityEngine.UI.Button closeButton, actionButton;
        public UnityEngine.UI.Image costIcon;
        public TMP_Text costAmount;
        public RectTransform list, stats;
        public UnityEngine.UI.ScrollRect statsScroll;
        public PortalArsenalWeaponRow rowTemplate;
        public UnitStatRowView statTemplate;
        [SerializeField] private UnitDescriptionView unitStatStyle;
        [SerializeField] private Sprite projectileStatIcon, areaStatIcon, energyStatIcon;
        [SerializeField] private PortalArsenalCatalog baseUnlockCatalog;
        [SerializeField] private RectTransform statHeader;
        public PortalWeaponSlots weaponSlots;
        public TMP_Text slotInstructions;
        private string instructionScheme;
        public ArcherTower baseTowerPreview;
        public bool IsBaseArsenal { get; private set; }
        public PortalTowerBalance.Weapon SelectedWeapon { get; private set; } = PortalTowerBalance.Weapon.Bolts;
        private PortalTowerBalance baseBalance;
        public PortalTowerBalance Balance => IsBaseArsenal ? baseBalance : progression != null ? progression.Balance : null;
        public bool CanAssign(PortalTowerBalance.Weapon weapon) => IsBaseArsenal && Balance != null && Balance.arsenal.Find(weapon) != null && PortalArsenalProgress.IsUnlocked(weapon);
        public static bool IsOpen => opened != null;
        public static int ClosedFrame { get; private set; } = -1;
        private static PortalArsenalPopup opened;
        private readonly List<PortalArsenalWeaponRow> rows = new();
        private readonly List<UnitStatRowView> statRows = new();
        private PortalTowerProgression progression;
        private ArcherTower tower;
        private PortalTowerBalance.Weapon preview;
        private float previousSpeed;
        private LocalizationService language;
        private ButtonVisualTheme theme;
        private const float ProfileTabsTopInset = 90f;
        private const float ProfileTabsHeight = 42f;
        private RectTransform modeTabs;
        private readonly List<(TMP_Text label, UnifiedButtonFeedback feedback)> modeButtons = new();
        private PortalWeaponMode previewMode;
        public static string T(string suffix, string fallback)
        {
            string key = "arsenal." + suffix;
            string value = LocalizationService.Instance?.Get(key);
            return string.IsNullOrEmpty(value) || value == key ? fallback : value;
        }
        public static string WeaponTitle(PortalTowerBalance.WeaponDefinition weapon) => T("weapon." + weapon.weapon, weapon.title);
        public void Open(PortalTowerProgression owner, ArcherTower source)
        {
            if (IsOpen || owner == null || !owner.UsesArsenal || owner.UsesEnergyLoadout || owner.ExpeditionEnded || PortalTowerProgression.IsChoosingUpgrade || FirstRunLightTutorial.BlocksInput) return;
            IsBaseArsenal = false; progression = owner; tower = source; preview = owner.ActiveWeapon;
            OpenWindow();
        }
        private System.Action returnToPortal;

        public bool OpenBase(PortalTowerBalance config, System.Action onClose = null)
        {
            if (IsOpen || config == null || !config.useEnergyLoadout) return false;
            returnToPortal = onClose;
            IsBaseArsenal = true; baseBalance = config; progression = null; tower = baseTowerPreview;
            preview = SelectedWeapon = PortalTowerBalance.Weapon.Bolts;
            previewMode = PortalWeaponProfiles.Selected(preview);
            OpenWindow();
            return true;
        }
        private void OpenWindow()
        {
            theme = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
            previousSpeed = GameSpeedControls.SimulationSpeed; opened = this;
            gameObject.SetActive(true); GameSpeedControls.SetSimulationSpeed(0);
            closeButton.onClick.RemoveAllListeners(); closeButton.onClick.AddListener(Close);
            GameFoundation.Quests.QuestTutorialArrow.Attach(closeButton, () => IsBaseArsenal && (GameFoundation.Quests.RequiredTutorialProgress.RingClose || GameFoundation.Quests.RequiredTutorialProgress.RingUpgrade && GlobalResourceManager.Instance.GetResourceAmount(ResourceCatalog.Find("MagicOre")) < weaponRing.UpgradePrice), pointFromLeft:true);
            actionButton.onClick.RemoveAllListeners(); actionButton.onClick.AddListener(Act);
            if (progression != null) progression.Changed += Refresh;
            PortalWeaponLoadout.Changed += Refresh;
            PortalWeaponLoadout.Changed += GuideFirstAssignment;
            GlobalResourceManager.OnResourceChanged += ResourceChanged;
            language = LocalizationService.Instance; if (language != null) language.LanguageChanged += Refresh;
            PortalArsenalProgress.RecordPopulation();
            if (rows.Count == 0)
                foreach (var entry in Balance.arsenal.entries)
                {
                    var row = Instantiate(rowTemplate, list); row.gameObject.SetActive(true);
                    row.Bind(this, entry.weapon); rows.Add(row);
                }
            foreach (var row in IsBaseArsenal ? rows.OrderBy(row => WeaponOrder(row.Weapon)) : rows.AsEnumerable())
                row.transform.SetAsLastSibling();
            if (weaponSlots != null) { weaponSlots.gameObject.SetActive(IsBaseArsenal); weaponSlots.Bind(Balance, PortalWeaponSlots.Context.Assignment, this); }
            if (slotInstructions != null) slotInstructions.gameObject.SetActive(IsBaseArsenal);
            Refresh();
            PopupMotion.Show(gameObject, transform.Find("Frame") as RectTransform,
                transform.Find("Dimmer")?.GetComponent<Image>());
            EventSystem.current?.SetSelectedGameObject(null);
            if (IsBaseArsenal && GameFoundation.Quests.StartingExpeditionQuests.Active("first_weapon_enhancement"))
                GameNotifications.Post(T("ring.quest_intro", "Стайк Пью: начнём с магических снарядов. Нажми \"Создать кольцо\" – и посмотрим, какие ячейки оно откроет."));
            GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.UiConfirm);
        }
        private void ResourceChanged(ResourceType type, int amount) => Refresh();
        private void RefreshSlotInstructions()
        {
            instructionScheme = GameFoundation.InputSupport.ControllerGlyphs.Scheme;
            if (slotInstructions != null && IsBaseArsenal)
                GameFoundation.UI.InlineKeycaps.SetText(slotInstructions, GameFoundation.InputSupport.ControllerInput.Active
                    ? GameFoundation.InputSupport.ControllerPrompts.Slots
                    : T("slots.instructions", "Перетащите оружие в ячейку или нажмите её номер. Клавиша {key:1} выключает оружие."));
        }
        private void Update()
        {
            if (opened != this) return;
            if (instructionScheme != GameFoundation.InputSupport.ControllerGlyphs.Scheme) RefreshSlotInstructions();
            if ((!IsBaseArsenal && (progression == null || progression.ExpeditionEnded)) || PortalCloudTransition.IsLoading || WorldEscapeController.ResultsActive) { Close(true, false); return; }
            if (Input.GetKeyDown(KeyCode.Escape) && !GameFoundation.Quests.TutorialInputGate.Locked) Close();
        }
        // Transfer the existing pause to a mandatory reward without briefly resuming combat.
        public static float ReleaseForUpgrade(float fallbackSpeed)
        {
            if (opened == null) return fallbackSpeed;
            float speed = opened.previousSpeed;
            opened.Close(false);
            return speed;
        }
        public void Close()
        {
            if (!GameFoundation.Quests.TutorialInputGate.Allows(closeButton)) return;
            if (GameFoundation.Quests.RequiredTutorialProgress.RingClose) GameFoundation.Quests.RequiredTutorialProgress.Record("ring_complete");
            if (opened == this) PopupMotion.AnimateClose(gameObject, () => Close(true, true));
        }
        private void Close(bool restoreSpeed, bool navigateBack = false)
        {
            if (opened != this) return;
            var onClose = returnToPortal;
            returnToPortal = null;
            if (ringControlsRoutine != null) StopCoroutine(ringControlsRoutine);
            ringControlsRoutine = null;
            hideRingSummary?.Invoke();
            opened = null; ClosedFrame = Time.frameCount;
            if (progression != null) progression.Changed -= Refresh;
            PortalWeaponLoadout.Changed -= Refresh;
            PortalWeaponLoadout.Changed -= GuideFirstAssignment;
            GlobalResourceManager.OnResourceChanged -= ResourceChanged;
            if (language != null) language.LanguageChanged -= Refresh;
            gameObject.SetActive(false); EventSystem.current?.SetSelectedGameObject(null);
            if (restoreSpeed && !PortalCloudTransition.IsLoading && (progression == null || !progression.ExpeditionEnded)) GameSpeedControls.SetSimulationSpeed(previousSpeed);
            if (navigateBack) onClose?.Invoke();
        }
        private void OnDisable() => Close(true);
        public void PreviewWeapon(PortalTowerBalance.Weapon weapon)
        {
            if (preview == weapon) return;
            preview = weapon;
            previewMode = IsBaseArsenal ? PortalWeaponProfiles.Selected(weapon) : PortalWeaponMode.Balanced;
            RefreshDetails(); statsScroll.verticalNormalizedPosition = 1;
        }
        public void ClickWeapon(PortalTowerBalance.Weapon weapon)
        {
            if (IsBaseArsenal) { SelectedWeapon = weapon; PreviewWeapon(weapon); Refresh(); return; }
            PreviewWeapon(weapon);
            if (progression.OwnsWeapon(weapon)) progression.SelectWeapon(weapon);
        }
        private PortalArsenalCatalog BaseUnlocks(PortalTowerBalance config) => baseUnlockCatalog != null ? baseUnlockCatalog : config.arsenal;

        public bool HasAffordableBaseUnlock(PortalTowerBalance config)
        {
            var catalog = BaseUnlocks(config);
            if (PortalWeaponEnhancements.HasAvailable) return true;
            if (catalog == null) return false;
            foreach (var entry in catalog.entries)
                if (PortalArsenalProgress.CanUnlock(entry)) return true;
            return false;
        }

        private PortalArsenalCatalog.Entry UnlockEntry(PortalTowerBalance.Weapon weapon) =>
            (IsBaseArsenal ? BaseUnlocks(Balance) : Balance.arsenal).Find(weapon);

        private void GuideFirstAssignment()
        {
            const string key = "foundation.arsenal.guide.assignment";
            if (!IsBaseArsenal || weaponSlots == null || weaponSlots.slots == null ||
                GameFoundation.Saves.SaveSlotPrefs.GetInt(key) != 0) return;
            if (!BaseUnlocks(Balance).entries.Any(entry => entry != null && entry.weapon != PortalTowerBalance.Weapon.Bolts &&
                entry.weapon != PortalTowerBalance.Weapon.None && PortalArsenalProgress.IsUnlocked(entry.weapon))) return;
            for (int i = 1; i < Mathf.Min(PortalWeaponLoadout.SlotCount, weaponSlots.slots.Length); i++)
            {
                if (PortalWeaponLoadout.Get(i) != PortalTowerBalance.Weapon.None || weaponSlots.slots[i]?.button == null) continue;
                GameFoundation.Saves.SaveSlotPrefs.SetInt(key, 1);
                GameFoundation.Saves.SaveSlotPrefs.Save();
                StartCoroutine(PulseGuide(weaponSlots.slots[i].button.targetGraphic));
                if (slotInstructions != null) StartCoroutine(PulseGuide(slotInstructions));
                break;
            }
        }

        internal static System.Collections.IEnumerator PulseGuide(params Graphic[] targets)
        {
            var colors = System.Array.ConvertAll(targets, target => target != null ? target.color : Color.white);
            var gold = new Color32(255, 221, 139, 255);
            try
            {
                for (float time = 0; time < 1.35f; time += Time.unscaledDeltaTime)
                {
                    float pulse = Mathf.Sin(time / 1.35f * Mathf.PI * 2);
                    for (int i = 0; i < targets.Length; i++)
                        if (targets[i] != null) targets[i].color = Color.Lerp(colors[i], gold, Mathf.Abs(pulse) * .85f);
                    yield return null;
                }
            }
            finally
            {
                for (int i = 0; i < targets.Length; i++)
                    if (targets[i] != null) targets[i].color = colors[i];
            }
        }

        private void Act()
        {
            if (IsBaseArsenal)
            {
                if (PortalArsenalProgress.IsUnlocked(preview)) PortalWeaponProfiles.Select(preview, previewMode);
                else if (PortalArsenalProgress.TryUnlock(UnlockEntry(preview)))
                {
                    GameFoundation.Audio.GameAudioController.PlayUI(GameFoundation.Audio.GameAudioCue.ContentUnlock);
                    Refresh();
                    GuideFirstAssignment();
                    return;
                }
                Refresh(); return;
            }
            if (progression.OwnsWeapon(preview)) progression.SelectWeapon(preview);
            else progression.UnlockWeapon(preview);
            Refresh();
        }
        public void Refresh()
        {
            if (Balance == null) return;
            heading.text = IsBaseArsenal ? T("base.title", "Магическая башня") : T("title", "Оружие башни портала");
            listHeading.text = T("weapons", "Выберите оружие");
            for (int i = 0; i < rows.Count; i++)
            {
                var entry = Balance.arsenal.entries[i]; var row = rows[i];
                var weapon = Balance.FindWeapon(entry.weapon);
                row.gameObject.SetActive(weapon != null && (IsBaseArsenal || !weapon.IsSupport));
                if (!row.gameObject.activeSelf) continue;
                row.title.gameObject.SetActive(!IsBaseArsenal);
                row.state.gameObject.SetActive(!IsBaseArsenal);
                row.title.text = WeaponTitle(weapon); ResourceIconSizing.Apply(row.icon, weapon.icon);
                bool unlocked = IsBaseArsenal ? PortalArsenalProgress.IsUnlocked(entry.weapon) : progression.OwnsWeapon(entry.weapon), active = !IsBaseArsenal && progression.ActiveWeapon == entry.weapon;
                row.icon.color = unlocked ? Color.white : new Color(.42f,.39f,.46f);
                if (IsBaseArsenal)
                    row.SetPurchase(UnlockEntry(entry.weapon), unlocked);
                else
                {
                    row.state.text = active ? T("active", "Активно") : unlocked ? T("available", "Доступно") : T("locked", "Закрыто");
                    row.state.color = active ? theme.positiveLabelColor : theme.popupSubtitleColor;
                }
                row.SetSelected(IsBaseArsenal ? SelectedWeapon == entry.weapon : active);
            }
            RefreshSlotInstructions();
            RefreshDetails();
        }
        private WeaponRingDiagram weaponRing;
        private string ringLanguage;

        private void RefreshDetails()
        {
            var weapon = Balance.FindWeapon(preview); if (weapon == null) return;
            if (IsBaseArsenal && PortalWeaponProfiles.Enabled && modeTabs == null) CreateModeTabs();
            if (modeTabs != null) modeTabs.gameObject.SetActive(IsBaseArsenal && PortalWeaponProfiles.Enabled);
            var equippedMode = IsBaseArsenal ? PortalWeaponProfiles.Selected(preview) : PortalWeaponMode.Balanced;
            for (int i = 0; IsBaseArsenal && i < modeButtons.Count; i++)
            {
                var mode = (PortalWeaponMode)i;
                var (label, feedback) = modeButtons[i];
                label.text = ModeTitle(mode);
                label.color = theme.neutralLabelColor;
                feedback.Toggled = mode == equippedMode;
                feedback.SetGoldSelection(mode == previewMode);
            }
            var entry = UnlockEntry(preview);
            detailHeading.text = WeaponTitle(weapon);
            description.text = T("description." + preview, weapon.description) + (weapon.IsSupport ? "" : "\n" + GameFoundation.Combat.CombatEffectText.Description(weapon.damageType));
            bool unlocked = IsBaseArsenal ? PortalArsenalProgress.IsUnlocked(preview) : progression.OwnsWeapon(preview);
            bool active = !IsBaseArsenal && progression.ActiveWeapon == preview;
            requirement.gameObject.SetActive(!IsBaseArsenal);
            bool applyMode = IsBaseArsenal && PortalWeaponProfiles.Enabled && unlocked && previewMode != equippedMode;
            actionButton.gameObject.SetActive(!IsBaseArsenal || !unlocked || applyMode);

            float textHeight = Mathf.Clamp(description.GetPreferredValues(description.text, description.rectTransform.rect.width, 1000).y + 4, 48, 164);
            var detail = (RectTransform)statsScroll.transform.parent;
            float descriptionTop = detail.rect.yMax - (IsBaseArsenal ? ProfileTabsTopInset + (PortalWeaponProfiles.Enabled ? ProfileTabsHeight + 8 : 0) : 66);
            description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
            description.rectTransform.anchoredPosition = new Vector2(0, descriptionTop - textHeight * .5f);
            float top = descriptionTop - textHeight - 10;
            if (statHeader != null)
            {
                statHeader.anchoredPosition = new Vector2(0, top - 14);
                top -= 32;
            }
            var action = (RectTransform)actionButton.transform;
            float bottom = !IsBaseArsenal ? requirement.rectTransform.anchoredPosition.y + requirement.rectTransform.rect.height * .5f + 8
                : unlocked && !applyMode && PortalWeaponEnhancements.Table?.Find(preview) == null ? detail.rect.yMin + 20 : action.anchoredPosition.y + action.rect.height * .5f + 12;
            var viewportRect = (RectTransform)statsScroll.transform;
            viewportRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top - bottom);
            viewportRect.anchoredPosition = new Vector2(0, (top + bottom) * .5f);
            statsScroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top - bottom);
            RefreshEnhancements(unlocked);
            int current = PortalArsenalProgress.Progress(entry);
            if (!IsBaseArsenal) requirement.text = unlocked ? T("permanent", "Открыто навсегда для этого сохранения.") : RequirementText(entry, current);
            actionLabel.text = applyMode ? T("mode.apply", "Выбрать") : active ? T("active", "Активно") : string.Format(
                unlocked ? T("equipNamed", "Выбрать: {0}") : T("unlockNamed", "Открыть: {0}"), WeaponTitle(weapon));
            actionButton.interactable = !active &&
                (unlocked || PortalArsenalProgress.CanUnlock(entry));
            bool paid = !unlocked && entry.requirement == PortalArsenalCatalog.Requirement.Resource;
            var hint = actionButton.GetComponent<GameFoundation.Base.BaseDisabledButtonHint>();
            if (paid)
            {
                var reason = !PortalArsenalProgress.MeetsPrerequisites(entry)
                    ? GameFoundation.Base.BaseDisabledButtonHint.Reason.PortalLevel
                    : GameFoundation.Base.BaseDisabledButtonHint.Reason.Resources;
                GameFoundation.Base.BaseDisabledButtonHint.Set(actionButton, reason, reasonText:
                    reason == GameFoundation.Base.BaseDisabledButtonHint.Reason.PortalLevel
                        ? PortalArsenalProgress.PrerequisiteHint(entry)
                        : null);
                actionButton.GetComponent<GameFoundation.Base.BaseDisabledButtonHint>().enabled = true;
            }
            else if (hint != null) hint.enabled = false;
            costIcon.gameObject.SetActive(paid); costAmount.gameObject.SetActive(paid);
            if (paid)
            {
                ResourceIconSizing.Apply(costIcon, entry.resource != null ? entry.resource.resourceIcon : null);
                costAmount.text = entry.amount.ToString(); costAmount.color = current >= entry.amount ? new Color(.45f,.85f,.45f) : new Color(1,.3f,.35f);
            }
            actionLabel.alignment = applyMode ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            actionLabel.rectTransform.offsetMax = new Vector2(paid ? -160 : -20, -4);
            var lines = PortalWeaponDescription.Stats(progression, weapon, tower, IsBaseArsenal ? previewMode : PortalWeaponMode.Balanced);
            if (RefreshWeaponRing(detail, weapon.icon, lines, weapon.damageType, unlocked)) return;
            var equippedValues = IsBaseArsenal && previewMode != equippedMode
                ? PortalWeaponDescription.Stats(null, weapon, tower, equippedMode).ToDictionary(line => line.key)
                : null;
            for (int i = 0; i < lines.Count; i++)
            {
                if (i == statRows.Count) statRows.Add(Instantiate(statTemplate, stats));
                var row = statRows[i]; row.gameObject.SetActive(true);
                var line = lines[i];
                string value = line.value;
                if (equippedValues != null && equippedValues.TryGetValue(line.key, out var equipped))
                {
                    string comparison = $"({equipped.value})";
                    if (line.value != equipped.value)
                    {
                        bool lowerIsBetter = line.key is "interval" or "supportInterval" or "tick" or "burnTick"
                            or "echoDelay" or "energyCost" or "supportEnergy" or "energyPerSecond" or "energyPerMinute";
                        bool improved = lowerIsBetter ? line.amount < equipped.amount : line.amount > equipped.amount;
                        string color = ColorUtility.ToHtmlStringRGB(improved ? theme.positiveLabelColor : new Color(.99f, .49f, .50f));
                        comparison = $"<color=#{color}>{comparison}</color>";
                    }
                    value += " " + comparison;
                }
                if (unitStatStyle != null)
                    unitStatStyle.PresentStat(row, StatIcon(line.key, weapon.damageType), line.label, value, i, line.key is "energyCost" or "supportEnergy" or "energyPerSecond" or "energyPerMinute");
                else
                    row.Present(null, line.label, value, new Color(.94f,.91f,.82f), i % 2 == 0 ? new Color(.17f,.14f,.195f) : Color.clear);
            }
            for (int i = lines.Count; i < statRows.Count; i++) statRows[i].gameObject.SetActive(false);
        }

        private bool RefreshWeaponRing(RectTransform detail, Sprite icon,
            System.Collections.Generic.List<(string key, string label, string value, float amount)> lines, DamageType damageType, bool unlocked)
        {
            bool show = IsBaseArsenal && lines.Count > 0;
            var frame = (RectTransform)detail.parent;
            var weapons = (RectTransform)frame.Find("Weapons");
            float extra = show ? 244f : 0f;

            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1576 + extra);
            weapons.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, IsBaseArsenal ? 208 : 616);
            weapons.localScale = Vector3.one;

            float left = frame.rect.xMin + 36;
            weapons.localPosition = new Vector3(left - weapons.rect.xMin * weapons.localScale.x, 29, 0);
            detail.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 872 + extra);
            detail.anchoredPosition = new Vector2(320, 29);
            if (IsBaseArsenal)
            {
                ExpandTowerVertically(frame, weapons, detail);
                const float gutter = 24;
                weapons.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 208);
                float columnLeft = frame.rect.xMin + gutter;
                weapons.localPosition = new Vector3(columnLeft - weapons.rect.xMin, weapons.localPosition.y, 0);
                float detailLeft = columnLeft + weapons.rect.width + gutter;
                float detailRight = frame.rect.xMax - gutter;
                detail.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, detailRight - detailLeft);
                detail.localPosition = new Vector3((detailLeft + detailRight) * .5f, detail.localPosition.y, 0);
            }
            detailHeading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, detail.rect.width - 40);
            description.gameObject.SetActive(!show);
            statsScroll.gameObject.SetActive(!show);
            if (statHeader != null) statHeader.gameObject.SetActive(!show);
            if (weaponRing != null) weaponRing.gameObject.SetActive(show);
            if (show && weaponRing != null && (weaponRing.Weapon != preview || ringLanguage != language?.Language))
            {
                if (ringControlsRoutine != null) StopCoroutine(ringControlsRoutine);
                ringControlsRoutine = null;
                hideRingSummary?.Invoke();
                weaponRing.gameObject.SetActive(false);
                Destroy(weaponRing.gameObject);
                weaponRing = null;
            }
            if (!show) hideRingSummary?.Invoke();
            if (!show)
            {
                if (ringShade != null) ringShade.gameObject.SetActive(false);
                return false;
            }
            if (enhanceButton != null) enhanceButton.gameObject.SetActive(false);
            if (weaponRing == null)
            {
                ringLanguage = language?.Language;
                weaponRing = new GameObject("Weapon upgrade rings", typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasGroup), typeof(WeaponRingDiagram)).GetComponent<WeaponRingDiagram>();
                weaponRing.rectTransform.SetParent(detail, false);
                float headingAreaWidth = (detail.rect.width - RingActionsWidth - 60) / RingScale(detail);
                weaponRing.rectTransform.sizeDelta = new Vector2(headingAreaWidth, 758);
                weaponRing.raycastTarget = false;
                lines = lines.Where(line => line.key is not ("energyPerMinute" or "echoDelay")).ToList();
                weaponRing.Build(preview, icon, description.font != null ? description.font : Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI"), lines, key => StatIcon(key, damageType), Balance.minimumRingAttackInterval, Balance.FindWeapon(preview));
                CreateRingControls(weaponRing, lines, damageType);
            }
            SetRingLocked(detail, !unlocked);
            if (ringControlsRoutine == null && refreshRingControls != null) ringControlsRoutine = StartCoroutine(refreshRingControls());
            var rect = weaponRing.rectTransform;
            rect.anchoredPosition = RingCenter(detail);
            rect.localScale = Vector3.one * RingScale(detail);
            return true;
        }
        private float towerFrameHeight, weaponColumnHeight, detailColumnHeight;
        private const float RingFooterExtraHeight = 40;
        private const float RingActionsWidth = 308, RingActionHeight = 88, RingActionGap = 12;
        private static float RingScale(RectTransform detail) => Mathf.Min(
            (detail.rect.width - RingActionsWidth - 60) / 1090, (detail.rect.height - 44) / 900);
        private static Vector2 RingCenter(RectTransform detail) => new Vector2(-(RingActionsWidth + 20) * .5f, -2);
        private Vector3 towerFramePosition;
        private Vector3 headingPosition, instructionsPosition, slotsPosition;
        private float weaponHeadingY, detailHeadingY, weaponScrollHeight, weaponViewportHeight;

        private void ExpandTowerVertically(RectTransform frame, RectTransform weapons, RectTransform detail)
        {
            const float bottomExtension = 40 + RingFooterExtraHeight, headerReduction = 18;
            var viewport = (RectTransform)list.parent;
            var scroll = (RectTransform)viewport.parent;
            if (towerFrameHeight == 0)
            {
                weaponHeadingY = listHeading.rectTransform.anchoredPosition.y;
                detailHeadingY = detailHeading.rectTransform.anchoredPosition.y;
                weaponScrollHeight = scroll.rect.height;
                weaponViewportHeight = viewport.rect.height;
                towerFrameHeight = frame.rect.height;
                weaponColumnHeight = weapons.rect.height;
                detailColumnHeight = detail.rect.height;
                towerFramePosition = frame.localPosition;
                headingPosition = heading.rectTransform.localPosition;
                if (slotInstructions != null) instructionsPosition = slotInstructions.rectTransform.localPosition;
                if (weaponSlots != null) slotsPosition = weaponSlots.transform.localPosition;
            }

            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, towerFrameHeight + bottomExtension);
            frame.localPosition = towerFramePosition + Vector3.down * (bottomExtension * (1 - frame.pivot.y));
            float topShift = bottomExtension * (1 - frame.pivot.y);
            float bottomShift = -bottomExtension * frame.pivot.y;
            heading.rectTransform.localPosition = headingPosition + Vector3.up * (topShift + headerReduction);
            if (slotInstructions != null) slotInstructions.rectTransform.localPosition = instructionsPosition + Vector3.up * bottomShift;
            if (weaponSlots != null) weaponSlots.transform.localPosition = slotsPosition + Vector3.up * bottomShift;

            float columnGrowth = bottomExtension + headerReduction;
            float centerShift = (topShift + headerReduction + bottomShift) * .5f;
            weapons.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, weaponColumnHeight + columnGrowth);
            detail.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, detailColumnHeight + columnGrowth);
            weapons.localPosition += Vector3.up * centerShift;
            detail.anchoredPosition += Vector2.up * centerShift;
            listHeading.rectTransform.anchoredPosition = new Vector2(listHeading.rectTransform.anchoredPosition.x, weaponHeadingY + columnGrowth * .5f);
            detailHeading.rectTransform.anchoredPosition = new Vector2(detailHeading.rectTransform.anchoredPosition.x, detailHeadingY + columnGrowth * .5f);
            scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, weaponScrollHeight + columnGrowth);
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, weaponViewportHeight + columnGrowth);
            scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, weapons.rect.width - 24);
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, weapons.rect.width - 32);
            listHeading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, weapons.rect.width - 32);
            listHeading.enableAutoSizing = true;
            listHeading.fontSizeMin = 22;
            listHeading.fontSizeMax = 28;
            listHeading.textWrappingMode = TextWrappingModes.Normal;
        }

        private Image ringShade;
        private bool ringLocked;

        private void SetRingLocked(RectTransform detail, bool locked)
        {
            ringLocked = locked;
            var controls = weaponRing.GetComponent<CanvasGroup>();
            controls.interactable = controls.blocksRaycasts = !locked;
            if (locked) hideRingSummary?.Invoke();
            if (ringShade == null)
            {
                ringShade = new GameObject("Locked weapon shade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                ringShade.transform.SetParent(detail, false);
                ringShade.rectTransform.anchorMin = Vector2.zero;
                ringShade.rectTransform.anchorMax = Vector2.one;
                ringShade.rectTransform.offsetMin = ringShade.rectTransform.offsetMax = Vector2.zero;
                ringShade.color = new Color32(12, 9, 15, 165);
            }
            ringShade.gameObject.SetActive(locked);
            if (!locked) return;
            ringShade.transform.SetAsLastSibling();
            var action = (RectTransform)actionButton.transform;
            action.SetAsLastSibling();
            var center = detail.TransformPoint(detail.rect.center);
            action.position = new Vector3(action.position.x, center.y, action.position.z);
        }

        private System.Action hideRingSummary;
        private bool ringSummaryVisible;
        private System.Func<System.Collections.IEnumerator> refreshRingControls;
        private Coroutine ringControlsRoutine;
        private RectTransform ringSummaryButton;
        private void CreateRingControls(WeaponRingDiagram ring,
            List<(string key, string label, string value, float amount)> lines, DamageType damageType)
        {
            Button Control(string title, float x, float width)
            {
                var go = new GameObject(title, typeof(RectTransform), typeof(Image), typeof(Button));
                var rect = (RectTransform)go.transform;
                rect.SetParent(ring.transform, false);
                rect.anchoredPosition = new Vector2(x, -418);
                rect.sizeDelta = new Vector2(width, 60);
                var image = go.GetComponent<Image>();
                image.sprite = theme.textButtonSprite;
                image.type = Image.Type.Sliced;
                var button = go.GetComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.None;
                go.AddComponent<UnifiedButtonFeedback>();
                var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                text.transform.SetParent(rect, false);
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                text.font = actionLabel.font;
                text.fontSize = 22;
                text.text = title;
                text.color = theme.neutralLabelColor;
                text.alignment = TextAlignmentOptions.Center;
                text.raycastTarget = false;
                return button;
            }

            void Position(Button button, float x, float y) =>
                ((RectTransform)button.transform).anchoredPosition = new Vector2(x, y);

            Button ResourceControl(string title, int price, float x, float y, float width, Sprite sprite)
            {
                var button = Control(title, x, width);
                Position(button, x, y);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.rectTransform.offsetMin = new Vector2(20, 0);
                label.rectTransform.offsetMax = new Vector2(-95, 0);
                label.enableAutoSizing = true;
                label.fontSizeMin = 22;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.fontSizeMax = 22;
                var icon = RingIcon(button.transform, "UI/Crystal Dust", new Vector2(width * .5f - 71, 0));
                ResourceIconSizing.Apply(icon.GetComponent<Image>(), sprite);
                var amount = Instantiate(label, button.transform);
                amount.name = "Resource amount";
                amount.alignment = TextAlignmentOptions.Center;
                amount.rectTransform.anchorMin = amount.rectTransform.anchorMax = new Vector2(1, .5f);
                amount.rectTransform.sizeDelta = new Vector2(42, 46);
                amount.rectTransform.anchoredPosition = new Vector2(-32, 0);
                amount.text = price.ToString();
                return button;
            }

            System.Action Hint(Button button, System.Func<string> message, bool above = true)
            {
                var trigger = button.gameObject.AddComponent<EventTrigger>();
                void Bind(EventTriggerType type, System.Action action)
                {
                    var entry = new EventTrigger.Entry { eventID = type };
                    entry.callback.AddListener(_ => action());
                    trigger.triggers.Add(entry);
                }
                void ShowHint() => TooltipManager.Instance?.Show(message(), (RectTransform)button.transform, alwaysAbove: above);
                void HideHint() => TooltipManager.Instance?.Hide();
                Bind(EventTriggerType.PointerEnter, ShowHint);
                Bind(EventTriggerType.Select, ShowHint);
                Bind(EventTriggerType.PointerExit, HideHint);
                Bind(EventTriggerType.Deselect, HideHint);
                return ShowHint;
            }

            var dustPrices = new List<(TMP_Text amount, int cost)>();
            var dustSprite = Resources.Load<Sprite>("UI/Crystal Dust");
            Button DustControl(string title, int price, float x, float y, float width)
            {
                var button = ResourceControl(title, price, x, y, width, dustSprite);
                dustPrices.Add((button.transform.Find("Resource amount").GetComponent<TMP_Text>(), price));
                return button;
            }

            const float columnWidth = RingActionsWidth;
            const float columnOffset = 0;
            var controlRows = new List<(Button button, int row)>();
            void PlaceControl(Button button, int row)
            {
                var parent = (RectTransform)ring.transform.parent;
                float scale = RingScale(parent);
                var rect = (RectTransform)button.transform;
                // Keep action geometry in Canvas units while the wheel grows independently.
                rect.localScale = Vector3.one / scale;
                Vector2 center = RingCenter(parent);
                Vector2 position = row < 0
                    ? new Vector2(parent.rect.xMin + 24 + (row == -1 ? 40 : 128), parent.rect.yMin + 24 + 36)
                    : new Vector2(parent.rect.xMax - 20 - columnWidth * .5f,
                        parent.rect.yMin + 24 + RingActionHeight * .5f + (7 - row) * (RingActionHeight + RingActionGap));
                rect.anchoredPosition = (position - center) / scale;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, row < 0 ? 72 : RingActionHeight);
            }
            void RegisterControl(Button button, int row)
            {
                controlRows.Add((button, row));
                PlaceControl(button, row);
            }
            string MissingDust(int price)
            {
                int missing = price - WeaponRingDiagram.Dust;
                return missing > 0 ? "\n" + string.Format(T("ring.missing_dust", "Не хватает кристальной пыли: {0}"), missing) : "";
            }

            var generate = DustControl(T("ring.generate", "Создать кольцо"), GameFoundation.Quests.StartingExpeditionQuests.RingCost, -columnOffset, 0, columnWidth);
            RegisterControl(generate, 1);
            GameFoundation.Quests.QuestTutorialArrow.Attach(generate, () => ring != null &&
                ring.Weapon == PortalTowerBalance.Weapon.Bolts && !ring.HasGeneratedRing &&
                GameFoundation.Quests.StartingExpeditionQuests.Active("first_weapon_enhancement"), pointFromLeft:true, stepId:"ring.create");
            Hint(generate, () => string.Format(T("ring.generate_hint", "Открытых ячеек: от {0} до {1}"),
                WeaponRingDiagram.MinimumGeneratedHoles, WeaponRingDiagram.MaximumGeneratedHoles)
                + (ring.HasGeneratedRing ? "\n" + T("ring.replace_hint", "Заменит текущее кольцо и сбросит риск разрушения.") : "")
                + MissingDust(GameFoundation.Quests.StartingExpeditionQuests.RingCost));
            var shuffle = DustControl(T("ring.shuffle", "Перемешать сектора"), (GameFoundation.Base.EntityBalance.Ring?.shufflePrice ?? 5), 0, 0, columnWidth);
            RegisterControl(shuffle, 2);
            Hint(shuffle, () => T("ring.shuffle_hint", "Характеристики поменяются местами. Отверстия останутся на своих местах, поэтому итоговые характеристики могут измениться.") + MissingDust(GameFoundation.Base.EntityBalance.Ring?.shufflePrice ?? 5));
            shuffle.onClick.AddListener(() => { if (!ringLocked && ring.CanShuffle && WeaponRingDiagram.SpendDust(GameFoundation.Base.EntityBalance.Ring?.shufflePrice ?? 5)) ring.Shuffle(); });

            const float arrowWidth = 80, arrowGap = 8;
            float firstArrowX = 0;
            Button RotateControl(int direction, float x)
            {
                var button = Control("", x, arrowWidth);
                button.name = direction < 0 ? "Rotate ring left" : "Rotate ring right";
                Position(button, x, 0);
                RegisterControl(button, direction < 0 ? -1 : -2);
                var icon = RingIcon(button.transform, "UI/Ring Rotate", Vector2.zero);
                if (direction > 0) icon.localScale = new Vector3(-1, 1, 1);
                Hint(button, () => direction > 0
                    ? T("ring.rotate_clockwise", "Повернуть кольцо на один сектор по часовой стрелке")
                    : T("ring.rotate_counterclockwise", "Повернуть кольцо на один сектор против часовой стрелки"));
                button.onClick.AddListener(() =>
                {
                if (ringLocked || !ring.HasGeneratedRing || ring.IsRotating) return;
                    bool practicingRotation = GameFoundation.Quests.RequiredTutorialProgress.RingRotate;
                    ring.Rotate(direction);
                    if (practicingRotation) StartCoroutine(FinishTutorialRotation());
                    const string key = "foundation.arsenal.guide.rotation";
                    if (GameFoundation.Saves.SaveSlotPrefs.GetInt(key) != 0) return;
                    GameFoundation.Saves.SaveSlotPrefs.SetInt(key, 1);
                    GameFoundation.Saves.SaveSlotPrefs.Save();
                    if (ringSummaryButton != null) StartCoroutine(PulseGuide(ringSummaryButton.GetComponent<Image>()));
                });
                return button;
            }

            System.Collections.IEnumerator FinishTutorialRotation() { while (ring != null && ring.IsRotating) yield return null; if (ring != null) GameFoundation.Quests.RequiredTutorialProgress.Record("ring_rotated"); }
            var left = RotateControl(-1, firstArrowX);
            var right = RotateControl(1, firstArrowX + arrowWidth + arrowGap);
            GameFoundation.Quests.QuestTutorialArrow.Attach(left, () => ring.Weapon == PortalTowerBalance.Weapon.Bolts && GameFoundation.Quests.RequiredTutorialProgress.RingRotate, pointFromLeft:true, stepId:"ring.rotate");
            float qualityWidth = columnWidth;
            float qualityX = columnOffset;
            var quality = ResourceControl(T("ring.quality_raise", "Повысить качество"),
                ring.QualityPrice, qualityX, 0, qualityWidth, dustSprite);
            RegisterControl(quality, 3);
            var qualityLabel = quality.transform.Find("Label").GetComponent<TMP_Text>();
            var qualityAmount = quality.transform.Find("Resource amount").GetComponent<TMP_Text>();
            var qualityIcon = quality.transform.Find("Resource icon");
            string QualityHint()
            {
                string description = string.Format(T("ring.quality_current", "Текущее качество кольца: {0}."), ring.QualityTitle)
                    + "\n" + T("ring.quality_hint", "Повышение качества снижает риск разрушения. Качество сохраняется для этого оружия при разрушении и создании нового кольца. Состав отверстий не меняется.");
                if (ring.Quality >= 4) return description + "\n" + T("ring.quality_max", "Достигнуто легендарное качество.");
                return description + "\n" + string.Format(T("ring.quality_reduction", "Снижение исходного риска: {0}% → {1}% (с округлением вверх)."),
                    (100 * (1 - WeaponRingDiagram.QualityRiskMultiplier(ring.Quality))).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture),
                    (100 * (1 - WeaponRingDiagram.QualityRiskMultiplier(ring.Quality + 1))).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)) + MissingDust(ring.QualityPrice) +
                    (!ring.HasGeneratedRing ? "\n" + T("ring.generate_first", "Сначала создайте кольцо.") : "");
            }
            var updateQualityHint = Hint(quality, QualityHint);
            quality.onClick.AddListener(() => { if (!ringLocked && ring.ImproveQuality()) updateQualityHint(); });

            generate.onClick.AddListener(() =>
            {
                if (ringLocked || !WeaponRingDiagram.SpendDust(GameFoundation.Quests.StartingExpeditionQuests.RingCost)) return;
                ring.Generate();
                if (ring.Weapon == PortalTowerBalance.Weapon.Bolts)
                    GameFoundation.Quests.StartingExpeditionQuests.Record(GameFoundation.Quests.StartingExpeditionQuests.FirstRingKey);
                const string key = "foundation.arsenal.guide.ring";
                if (GameFoundation.Saves.SaveSlotPrefs.GetInt(key) != 0) return;
                GameFoundation.Saves.SaveSlotPrefs.SetInt(key, 1);
                GameFoundation.Saves.SaveSlotPrefs.Save();
                StartCoroutine(GuideFirstRing());
            });
            System.Collections.IEnumerator GuideFirstRing()
            {
                GameFoundation.UI.GameNotifications.Post(T("ring.first_hint", "Действуют только открытые ячейки."));
                yield return PulseGuide(ring.RevealedModifiers().Cast<Graphic>().ToArray());
                if (ring != null && ring.gameObject.activeInHierarchy)
                    yield return PulseGuide(left.targetGraphic, right.targetGraphic);
            }

            var reset = ResourceControl(T("ring.reset", "Сбросить улучшения"), 0, columnOffset, 0, columnWidth,
                ResourceCatalog.Find("MagicOre")?.resourceIcon);
            RegisterControl(reset, 7);
            var refundAmount = reset.transform.Find("Resource amount").GetComponent<TMP_Text>();
            refundAmount.color = theme.positiveLabelColor;
            var refundIcon = reset.transform.Find("Resource icon");
            Hint(reset, () =>
            {
                if (ring.UpgradeRefund <= 0) return T("ring.reset_empty", "Нет улучшений для сброса.");
                var affected = BaseUnlocks(Balance).entries
                    .Where(entry => entry != null && entry.requiredWeapon == ring.Weapon && entry.requiredEnhancements > 0 &&
                        entry.weapon != PortalTowerBalance.Weapon.Bolts && PortalArsenalProgress.IsUnlocked(entry.weapon))
                    .Select(entry => Balance.FindWeapon(entry.weapon))
                    .Where(weapon => weapon != null)
                    .Select(WeaponTitle).ToArray();
                return affected.Length == 0 ? T("ring.reset_hint", "Сбросит улучшения секторов этого оружия.") :
                    string.Format(T("ring.reset_lock_hint", "Снова заблокируется и будет снято с быстрого доступа: {0}."), string.Join(", ", affected));
            });
            reset.onClick.AddListener(() => { if (!ringLocked) { ring.ResetUpgrades(BaseUnlocks(Balance)); Refresh(); } });

            var edits = new List<(WeaponRingDiagram.HoleEdit edit, Button button, CanvasGroup shade, RectTransform padlock)>();
            float unlockElapsed = ring.HasGeneratedRing ? 1f : 0f;
            string EditBlockReason(WeaponRingDiagram.HoleEdit edit)
            {
                if (!ring.HasGeneratedRing) return "\n" + T("ring.generate_first", "Сначала создайте кольцо.");
                if (!ring.CanEdit(edit))
                {
                    if (ring.IsRotating) return "\n" + T("ring.wait_rotation", "Дождитесь завершения поворота.");
                    return "\n" + (edit switch
                    {
                        WeaponRingDiagram.HoleEdit.CloseNegative => T("ring.no_open_penalties", "Нет открытых ячеек со штрафом."),
                        WeaponRingDiagram.HoleEdit.OpenPositive => T("ring.no_closed_bonuses", "Нет закрытых ячеек с бонусом."),
                        _ => T("ring.no_closed_cells", "Нет закрытых ячеек для открытия.")
                    });
                }
                return MissingDust(WeaponRingDiagram.EditPrice(edit));
            }

            void EditControl(WeaponRingDiagram.HoleEdit edit, string title, float x)
            {
                var button = DustControl(title, WeaponRingDiagram.EditPrice(edit), x, 0, columnWidth);
                RegisterControl(button, 4 + (int)edit);
                var updateHint = Hint(button, () => string.Format(T("ring.risk", "Шанс разрушить кольцо: {0}%"), ring.EditRisk(edit)) + EditBlockReason(edit));
                button.onClick.AddListener(() =>
                {
                    if (ringLocked) return;
                    ring.EditHole(edit);
                    if (ring.CanEdit(edit) && WeaponRingDiagram.Dust >= WeaponRingDiagram.EditPrice(edit)) updateHint();
                    else TooltipManager.Instance?.Hide();
                });
                var overlay = new GameObject("Ring lock shade", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                var overlayRect = (RectTransform)overlay.transform;
                overlayRect.SetParent(button.transform, false);
                overlayRect.anchorMin = Vector2.zero;
                overlayRect.anchorMax = Vector2.one;
                overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
                var shade = overlay.GetComponent<Image>();
                shade.color = new Color32(15, 11, 22, 177);
                shade.raycastTarget = false;
                var padlock = new GameObject("Padlock", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                padlock.transform.SetParent(overlayRect, false);
                padlock.raycastTarget = false;
                ResourceIconSizing.Apply(padlock, theme.lockIconSprite);
                edits.Add((edit, button, overlay.GetComponent<CanvasGroup>(), padlock.rectTransform));
            }
            EditControl(WeaponRingDiagram.HoleEdit.RandomOpening, T("ring.open_random", "Добавить ячейку"), -columnOffset);
            EditControl(WeaponRingDiagram.HoleEdit.CloseNegative, T("ring.close_negative", "Закрыть отрицательную"), 0);
            EditControl(WeaponRingDiagram.HoleEdit.OpenPositive, T("ring.open_positive", "Открыть положительную"), columnOffset);

            var magicOre = ResourceCatalog.Find("MagicOre");
            var upgrade = ResourceControl(T("ring.upgrade", "Улучшить"), ring.UpgradePrice, 0, 0, 286, magicOre?.resourceIcon);
            int selectedSector = -1;
            Hint(upgrade, () => ring.AtUpgradeLimit(selectedSector)
                ? GameFoundation.Base.PortalPopupView.Tr("base.upgrade.max", "Максимум")
                : GameFoundation.Base.EntityBalance.RingGrowthText(T("ring.upgrade_hint", "Базовая характеристика улучшается на 10% от исходного значения.\nЗначения во всех ячейках сектора увеличиваются на 100% от их исходных значений с сохранением знака.")), above: false);
            var upgradeAmount = upgrade.transform.Find("Resource amount").GetComponent<TMP_Text>();
            upgrade.onClick.AddListener(() => { if (!ringLocked) { ring.Upgrade(selectedSector); Refresh(); } });
            GameFoundation.Quests.QuestTutorialArrow.Attach(upgrade, () => ring.Weapon == PortalTowerBalance.Weapon.Bolts && GameFoundation.Quests.RequiredTutorialProgress.RingUpgrade, pointFromLeft:true, stepId:"ring.upgrade");
            upgrade.gameObject.SetActive(false);
            refreshRingControls = RefreshRingControls;

            System.Collections.IEnumerator RefreshRingControls()
            {
                while (ring != null)
                {
                    foreach (var (button, row) in controlRows)
                    {
                        PlaceControl(button, row);
                    }
                    if (GameFoundation.Quests.RequiredTutorialProgress.RingUpgrade && ringSummaryVisible) hideRingSummary?.Invoke();
                    var canvas = ring.GetComponentInParent<Canvas>();
                    Vector2 pointer = GameFoundation.InputSupport.ControllerInput.Active ? GameFoundation.InputSupport.ControllerInput.Pointer : (Vector2)Input.mousePosition;
                    var camera = canvas != null ? canvas.worldCamera : null;
                    ring.SetPointerOverWheel(pointer, camera, !ringLocked && ring.gameObject.activeInHierarchy && !ringSummaryVisible);
                    int sector = ring.HoveredSector(pointer, camera);
                    var rect = (RectTransform)upgrade.transform;
                    bool onUpgrade = upgrade.gameObject.activeSelf &&
                        RectTransformUtility.RectangleContainsScreenPoint(rect, pointer, canvas != null ? canvas.worldCamera : null);
                    if (ring.Weapon == PortalTowerBalance.Weapon.Bolts && GameFoundation.Quests.RequiredTutorialProgress.RingUpgrade) selectedSector = ring.TutorialRangeSector;
                    else if (!onUpgrade) selectedSector = sector;
                    bool showUpgrade = !ringLocked && ring.gameObject.activeInHierarchy && !ringSummaryVisible && selectedSector >= 0;
                    upgrade.gameObject.SetActive(showUpgrade);
                    if (showUpgrade)
                    {
                        rect.anchoredPosition = ring.UpgradePosition(selectedSector);
                        int oreStock = GlobalResourceManager.Instance?.GetResourceAmount(magicOre) ?? 0;
                        int price = ring.UpgradePrice;
                        upgradeAmount.text = price.ToString();
                        upgradeAmount.color = ButtonVisualTheme.PriceColor(oreStock, price);
                        upgrade.interactable = oreStock >= price && ring.CanUpgradeSector(selectedSector);
                    }
                    unlockElapsed = ring.HasGeneratedRing ? Mathf.Min(1, unlockElapsed + Time.unscaledDeltaTime / .32f) : 0;
                    foreach (var (edit, button, shade, padlock) in edits)
                    {
                        button.gameObject.SetActive(true);
                        shade.alpha = 1 - Mathf.SmoothStep(0, 1, unlockElapsed);
                        shade.gameObject.SetActive(unlockElapsed < 1);
                        padlock.localScale = Vector3.one * (1 + .3f * Mathf.Sin(unlockElapsed * Mathf.PI * .5f));
                        button.interactable = unlockElapsed >= 1 && !ringLocked && ring.CanEdit(edit) && WeaponRingDiagram.Dust >= WeaponRingDiagram.EditPrice(edit);
                    }
                    left.interactable = right.interactable = ring.HasGeneratedRing;
                    int refund = ring.UpgradeRefund;
                    reset.interactable = !ringLocked && ring.CanResetUpgrades;
                    refundAmount.gameObject.SetActive(refund > 0);
                    refundIcon.gameObject.SetActive(refund > 0);
                    if (refund > 0) refundAmount.text = $"+{refund}";
                    qualityLabel.text = T("ring.quality_raise", "Повысить качество");
                    qualityLabel.color = ring.QualityColor;
                    qualityAmount.text = ring.QualityPrice.ToString();
                    int dust = WeaponRingDiagram.Dust;
                    qualityAmount.color = ButtonVisualTheme.PriceColor(dust, ring.QualityPrice);
                    foreach (var price in dustPrices)
                        price.amount.color = ButtonVisualTheme.PriceColor(dust, price.cost);
                    qualityAmount.gameObject.SetActive(ring.Quality < 4);
                    qualityIcon.gameObject.SetActive(ring.Quality < 4);
                    quality.interactable = !ringLocked && ring.HasGeneratedRing && !ring.IsRotating && ring.Quality < 4 && WeaponRingDiagram.Dust >= ring.QualityPrice;
                    generate.interactable = WeaponRingDiagram.Dust >= GameFoundation.Quests.StartingExpeditionQuests.RingCost;
                    shuffle.interactable = ring.CanShuffle && dust >= (GameFoundation.Base.EntityBalance.Ring?.shufflePrice ?? 5);
                    yield return null;
                }
            }

            int ringContentCount = ring.transform.childCount;
            var summary = Control(T("stats", "Характеристики"), 0, 354);
            ringSummaryButton = (RectTransform)summary.transform;
            summary.name = "Ring characteristics";
            GameFoundation.Quests.QuestTutorialArrow.Attach(summary, () => ring.Weapon == PortalTowerBalance.Weapon.Bolts && GameFoundation.Quests.RequiredTutorialProgress.RingStats, pointFromLeft:true, stepId:"ring.stats");
            summary.onClick.AddListener(() => { if (GameFoundation.Quests.RequiredTutorialProgress.RingStats) { GameFoundation.Quests.RequiredTutorialProgress.Record("ring_stats"); GameNotifications.Post(GameFoundation.Base.EntityBalance.RingGrowthText(T("ring.upgrade_hint", "Базовая характеристика улучшается на 10% от исходного значения. Значения ячеек – на 100% от исходных."))); } });
            summary.GetComponentInChildren<TMP_Text>().textWrappingMode = TextWrappingModes.Normal;
            ringSummaryButton.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, columnWidth);
            RegisterControl(summary, 0);
            var caption = summary.GetComponentInChildren<TMP_Text>();
            var feedback = summary.GetComponent<UnifiedButtonFeedback>();
            var panel = new GameObject("Final stat table", typeof(RectTransform), typeof(Image));
            var table = (RectTransform)panel.transform;
            table.SetParent(ring.transform, false);
            table.sizeDelta = new Vector2(1088, 850);
            table.anchoredPosition = Vector2.zero;
            var background = panel.GetComponent<Image>();
            background.color = new Color32(25, 20, 28, 255);
            background.raycastTarget = false;
            var rows = new List<UnitStatRowView>();
            for (int i = 0; i < lines.Count; i++)
            {
                var row = Instantiate(statTemplate, table);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(1010, 56);
                rect.anchoredPosition = new Vector2(0, 300 - Mathf.Min(62f, 600f / Mathf.Max(1, lines.Count - 1)) * i);
                row.gameObject.SetActive(true);
                rows.Add(row);
            }
            panel.AddComponent<CanvasGroup>().blocksRaycasts = false;
            panel.SetActive(false);
            foreach (var (button, _) in controlRows) button.transform.SetAsLastSibling();
            summary.transform.SetAsLastSibling();

            void Show(bool visible)
            {
                if (visible && (ringLocked || !GameFoundation.Quests.TutorialInputGate.Allows(summary))) return;
                for (int i = 0; i < ringContentCount; i++)
                {
                    var child = ring.transform.GetChild(i);
                    if (child.GetComponent<Button>() == null) child.gameObject.SetActive(!visible);
                }
                ringSummaryVisible = visible;
                panel.SetActive(visible);
                caption.color = visible ? theme.positiveLabelColor : theme.neutralLabelColor;
                feedback.SetGoldSelection(visible);
                if (!visible) return;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    float final = ring.ValueFor(line.key, line.amount);
                    float baseline = WeaponRingDiagram.QuantizedBase(line.key, line.amount);
                    bool lowerIsBetter = WeaponRingDiagram.LowerIsBetter(line.key);
                    bool improved = lowerIsBetter ? final < baseline : final > baseline;
                    string suffix = line.value.EndsWith("%") ? "%" : line.value.EndsWith("°") ? "°" : "";
                    string value = $"{final:0.##}{suffix}";
                    if (!Mathf.Approximately(final, baseline))
                    {
                        var color = improved ? theme.positiveLabelColor : new Color(.99f, .49f, .50f);
                        value = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{value}</color>";
                    }
                    value += $" ({baseline:0.##}{suffix})";
                    if (unitStatStyle != null)
                        unitStatStyle.PresentStat(rows[i], StatIcon(line.key, damageType), line.label, value, i, line.key == "energyCost");
                    else
                        rows[i].Present(StatIcon(line.key, damageType), line.label, value, theme.neutralLabelColor,
                            i % 2 == 0 ? new Color(.17f, .14f, .195f) : Color.clear);
                }
            }

            var trigger = summary.gameObject.AddComponent<EventTrigger>();
            void Bind(EventTriggerType type, bool visible)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => Show(visible));
                trigger.triggers.Add(entry);
            }
            Bind(EventTriggerType.PointerEnter, true);
            Bind(EventTriggerType.PointerExit, false);
            Bind(EventTriggerType.Select, true);
            Bind(EventTriggerType.Deselect, false);
            ring.MaskChanged += () => { if (panel.activeSelf) Show(true); };
            hideRingSummary = () => Show(false);
        }

        private static RectTransform RingIcon(Transform parent, string path, Vector2 position)
        {
            var icon = new GameObject("Resource icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(parent, false);
            icon.rectTransform.anchoredPosition = position;
            icon.raycastTarget = false;
            ResourceIconSizing.Apply(icon, Resources.Load<Sprite>(path));
            return icon.rectTransform;
        }

        private void CreateModeTabs()
        {
            var root = new GameObject("Weapon profile tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            modeTabs = (RectTransform)root.transform;
            modeTabs.SetParent(statsScroll.transform.parent, false);
            modeTabs.anchorMin = new Vector2(0, 1);
            modeTabs.anchorMax = Vector2.one;
            modeTabs.pivot = new Vector2(.5f, 1);
            modeTabs.offsetMin = new Vector2(22, -ProfileTabsTopInset - ProfileTabsHeight);
            modeTabs.offsetMax = new Vector2(-22, -ProfileTabsTopInset);
            var layout = root.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 14;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            for (int i = 0; i < 3; i++)
            {
                var mode = (PortalWeaponMode)i;
                var tab = new GameObject("Weapon profile " + mode, typeof(RectTransform), typeof(Image), typeof(Button));
                tab.transform.SetParent(modeTabs, false);
                var image = tab.GetComponent<Image>();
                image.sprite = theme.textButtonSprite;
                image.type = Image.Type.Sliced;
                var button = tab.GetComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.None;
                var feedback = tab.AddComponent<UnifiedButtonFeedback>();
                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(tab.transform, false);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(8, 3);
                label.rectTransform.offsetMax = new Vector2(-8, -3);
                label.font = actionLabel.font;
                label.fontSize = 22;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.raycastTarget = false;
                button.onClick.AddListener(() =>
                {
                    previewMode = mode;
                    RefreshDetails();
                    statsScroll.verticalNormalizedPosition = 1;
                });
                modeButtons.Add((label, feedback));
            }
        }

        internal static string ModeTitle(PortalWeaponMode mode) => mode switch
        {
            PortalWeaponMode.Economical => T("mode.economical", "Экономный"),
            PortalWeaponMode.Overcharged => T("mode.overcharged", "Усиленный"),
            _ => T("mode.balanced", "Оптимальный")
        };

        private static int WeaponOrder(PortalTowerBalance.Weapon weapon) => weapon switch
        {
            PortalTowerBalance.Weapon.Bolts => 0,
            PortalTowerBalance.Weapon.FrostSeal => 1,
            PortalTowerBalance.Weapon.Lightning => 5,
            PortalTowerBalance.Weapon.Rings => 6,
            PortalTowerBalance.Weapon.FireShot => 3,
            PortalTowerBalance.Weapon.ElectricOrb => 9,
            PortalTowerBalance.Weapon.Beam => 8,
            PortalTowerBalance.Weapon.HealingRay => 2,
            PortalTowerBalance.Weapon.MagicShield => 4,
            _ => 7
        };
        private Sprite StatIcon(string key, DamageType type)
        {
            var damage = type switch
            {
                DamageType.Fire => UnitStat.FireDamage,
                DamageType.Ice => UnitStat.IceDamage,
                DamageType.Physical => UnitStat.PhysicalDamage,
                DamageType.Electric => UnitStat.ElectricDamage,
                _ => UnitStat.MagicDamage
            };
            return key switch
            {
                "healing" => unitStatStyle.StatIcon(UnitStat.Regeneration),
                "shield" => unitStatStyle.StatIcon(UnitStat.Defense),
                "armor" => unitStatStyle.StatIcon(UnitStat.Armor),
                "range" => unitStatStyle.StatIcon(UnitStat.AttackRange),
                "interval" or "supportInterval" or "tick" or "duration" or "burnDuration" or "burnTick" or "chillDuration" or "stunDuration" or "echoDelay"
                    => unitStatStyle.StatIcon(UnitStat.AttackRate),
                "speed" or "projectileSpeed" => unitStatStyle.StatIcon(UnitStat.MovementSpeed),
                "targets" or "chainCount" => unitStatStyle.StatIcon(UnitStat.TargetPriority),
                "projectiles" or "spread" => projectileStatIcon,
                "areas" or "radius" or "ringWidth" or "impactRadius" or "blastSize" => areaStatIcon,
                "areaSlow" => unitStatStyle.StatIcon(UnitStat.IceDamage),
                "energyCost" or "supportEnergy" or "energyPerSecond" or "energyPerMinute" => energyStatIcon,
                _ => unitStatStyle.StatIcon(damage)
            };
        }

        private static string RequirementText(PortalArsenalCatalog.Entry entry, int progress)
        {
            if (entry == null) return "";
            string format = entry.requirement switch
            {
                PortalArsenalCatalog.Requirement.EnemyKills => T("require.kills", "Победить: {2}. Прогресс: {0} / {1}"),
                PortalArsenalCatalog.Requirement.Population => T("require.population", "Достичь населения {1}. Рекорд: {0}"),
                PortalArsenalCatalog.Requirement.ExploredHexes => T("require.hexes", "Открыть гексы: {0} / {1}"),
                PortalArsenalCatalog.Requirement.TowerLevel => T("require.level", "Достичь уровня башни {1}. Рекорд: {0}"),
                PortalArsenalCatalog.Requirement.Resource => T("require.resource", "Разблокировать за ресурсы. Цена указана на кнопке."),
                _ => T("available", "Доступно")
            };
            return string.Format(format, progress, entry.amount, T("enemy." + entry.enemyId, entry.enemyId));
        }
    }
}
