using System.Collections;
using GameFoundation.Saves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using GameFoundation.Audio;

namespace GameFoundation.Quests
{
    public sealed class QuestDialogueView : MonoBehaviour
    {
        [SerializeField] private QuestDialogueDefinition[] conversations;
        [SerializeField] private GameObject window;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private TMP_Text dialogue;
        [SerializeField] private Image portrait;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;
        [SerializeField] private QuestPanel questPanel;
        [SerializeField] private QuestPanel parallelQuestPanel;
        private QuestPanel ringQuestPanel;
        [SerializeField] private GameFoundation.UI.ButtonVisualTheme buttonTheme;
        private QuestDialogueDefinition current;
        private string[] activeLines;
        private System.Action externalClosed;
        private bool temporaryConversation;
        private int line;
        private bool presenting;
        internal bool Busy => current != null || presenting;
        private GameObject presentationOverlay;
        private QuestPanel presentationDestination;
        private Coroutine rewardPresentation;
        [Header("Печать по словам")]
        [SerializeField, Min(.02f)] private float wordInterval = .12f;
        [SerializeField, Range(0, 1)] private float wordSoundVolume = .2f;
        private DialogueHoldButton holdButton;
        private const string FirstButtonGuideKey = "foundation.dialogue.firstButtonGuideSeen";
        private Coroutine typing;
        private string displayedLanguage;
        private bool requiredWaiting;
        private Vector2 waitingOriginalSize, waitingOriginalPosition;
        internal void SetRequiredWaiting(bool waiting)
        {
            if (current != null || presenting || requiredWaiting == waiting) return;
            var bubble = dialogue.transform.parent as RectTransform;
            if (waiting)
            {
                waitingOriginalSize = bubble.sizeDelta; waitingOriginalPosition = bubble.anchoredPosition;
                float left = bubble.anchoredPosition.x - bubble.rect.width * bubble.pivot.x;
                bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 260);
                bubble.anchoredPosition = new Vector2(left + bubble.rect.width * bubble.pivot.x,bubble.anchoredPosition.y);
                speaker.text = GameFoundation.Localization.GameText.Get("Стайк Пью");
                dialogue.text = GameFoundation.Localization.GameText.Get("Подождём.");
                dialogue.maxVisibleCharacters = int.MaxValue;
                foreach (var definition in conversations) if (definition != null && definition.speakerName == "Стайк Пью") { portrait.sprite = definition.portrait; break; }
                nextButton.gameObject.SetActive(false); window.SetActive(true); transform.SetAsLastSibling();
            }
            else { bubble.sizeDelta = waitingOriginalSize; bubble.anchoredPosition = waitingOriginalPosition; window.SetActive(false); nextButton.gameObject.SetActive(true); }
            requiredWaiting = waiting;
        }
        public bool IsTyping { get; private set; }
        private const string OfferDayKey = "foundation.storyQuest.offerDay";
        private const string OfferIdKey = "foundation.storyQuest.offerId";
        private string DoneKey(QuestDialogueDefinition d) => "foundation.dialogue." + d.id + ".seen";
        private void OnEnable() { nextButton.onClick.AddListener(RevealText); QuestProgress.Changed += Evaluate; GameFoundation.Base.BuildingUpgradeService.Changed += Evaluate; GameFoundation.UI.PopupMotion.AllClosed += ActivateIfNeeded; }
        private void Awake()
        {
            QuestTutorialArrow.Attach(nextButton, () => current != null && !presenting &&
                SaveSlotPrefs.GetInt(FirstButtonGuideKey, 0) == 0, pointFromLeft: true);
            TutorialInputGate.Bind(nextButton, () => current != null && !presenting, "dialogue", 1000);
            holdButton = nextButton.GetComponent<DialogueHoldButton>();
            if (holdButton == null) holdButton = nextButton.gameObject.AddComponent<DialogueHoldButton>();
            holdButton.Configure(() => current != null && !presenting && !IsTyping, Advance);
            window.SetActive(false);
        }
        private void RevealText() { if (holdButton != null && holdButton.ConsumeClick()) return; if (IsTyping) Advance(); }
        private void OnDisable()
        {
            nextButton.onClick.RemoveListener(RevealText); QuestProgress.Changed -= Evaluate;
            GameFoundation.Base.BuildingUpgradeService.Changed -= Evaluate;
            GameFoundation.UI.PopupMotion.AllClosed -= ActivateIfNeeded;
            if (temporaryConversation && current != null) Destroy(current.gameObject);
            temporaryConversation = false; externalClosed = null;
            current = null; line = 0; window.SetActive(false);
            StopTyping();
            StopAllCoroutines();
            rewardPresentation = null;
            if (presentationOverlay != null) Destroy(presentationOverlay);
            if (presentationDestination != null) presentationDestination.Refresh();
            presentationDestination = null; presenting = false;
        }
        private void Start()
        {
            if (parallelQuestPanel != null)
            {
                ringQuestPanel = Instantiate(parallelQuestPanel, parallelQuestPanel.transform.parent);
                ringQuestPanel.name = "First Ring Quest";
                ringQuestPanel.BindRingTutorial(parallelQuestPanel);
            }
            ActivateIfNeeded();
        }

        internal void QueueRewards()
        {
            if (rewardPresentation != null || ReadyRewardPanel() == null) return;
            gameObject.SetActive(true);
            rewardPresentation = StartCoroutine(PresentReadyRewards());
        }

        private QuestPanel ReadyRewardPanel()
        {
            if (questPanel != null && questPanel.ReadyReward != null) return questPanel;
            if (parallelQuestPanel != null && parallelQuestPanel.ReadyReward != null) return parallelQuestPanel;
            return ringQuestPanel != null && ringQuestPanel.ReadyReward != null ? ringQuestPanel : null;
        }
        internal bool HasPendingReward => rewardPresentation != null || ReadyRewardPanel() != null;

        private IEnumerator PresentReadyRewards()
        {
            // Let the action that completed the quest start its feedback before covering the screen.
            yield return null;
            var constructionEffects = FindObjectsByType<GameFoundation.Base.BuildingConstructionEffect>();
            while (ReadyRewardPanel() is { } panel)
            {
                if (GameFoundation.MetaProgression.PortalCloudTransition.IsLoading ||
                    (GameFoundation.UI.PopupMotion.AnyOpen && !panel.ReadyReward.allowOverPopups) ||
                    GameFoundation.Base.DayReportPopup.BlocksQuestDialogues ||
                    GameFoundation.Base.FirstExpeditionRecovery.Pending || GameFoundation.Base.ResidentRecovery.Pending ||
                    System.Array.Exists(constructionEffects, effect => effect != null && effect.IsPlaying))
                {
                    yield return null;
                    continue;
                }
                if (current != null || presenting)
                {
                    yield return null;
                    continue;
                }
                yield return PresentQuest(panel, panel.ReadyReward);
            }
            rewardPresentation = null;
            Evaluate();
        }

        public bool TryShowMessage(string name, string[] lines, System.Action closed, QuestDefinition rewardQuest = null, bool allowOverPopups = false)
        {
            if (current != null || presenting || GameFoundation.Base.DayReportPopup.BlocksQuestDialogues ||
                (GameFoundation.UI.PopupMotion.AnyOpen && !allowOverPopups)) return false;
            gameObject.SetActive(true);
            var definition = new GameObject("Temporary dialogue").AddComponent<QuestDialogueDefinition>();
            definition.transform.SetParent(transform, false); definition.speakerName = name; definition.lines = lines; definition.quest = rewardQuest;
            definition.allowOverPopups = allowOverPopups;
            foreach (var source in conversations)
                if (source != null && source.speakerName == name) { definition.portrait = source.portrait; break; }
            externalClosed = closed; temporaryConversation = true; Begin(definition); return true;
        }
        private void Begin(QuestDialogueDefinition definition)
        {
            SetRequiredWaiting(false);
            current = definition; activeLines = definition.lines;
            if (definition.quest?.id == "first_weapon_enhancement" && StartingExpeditionQuests.OfferFirstRing())
            {
                var expanded = new System.Collections.Generic.List<string>(activeLines)
                {
                    "Я добавил в твой запас немного кристальной пыли. Она пригодится в башне."
                };
                activeLines = expanded.ToArray();
            }
            if (RoyalTributeService.IsRoyal(definition.quest) && (RoyalTributeService.CartDebt > 0 || RoyalTributeService.ResidentDebt > 0))
            {
                var expanded = new System.Collections.Generic.List<string>(activeLines);
                if (RoyalTributeService.CartDebt > 0) expanded.Add(RoyalTributeService.DebtLineTemplate);
                if (RoyalTributeService.ResidentDebt > 0) expanded.Add(RoyalTributeService.ResidentDebtTemplate);
                activeLines = expanded.ToArray();
            }
            line = 0; transform.SetAsLastSibling(); window.SetActive(true); window.transform.SetAsLastSibling();
            GameAudioController.PlayUI(GameAudioCue.DialogueOpen, .65f); ShowLine();
        }
        private bool Available(QuestDialogueDefinition d) => d != null && !string.IsNullOrWhiteSpace(d.id) &&
            (!GameFoundation.UI.PopupMotion.AnyOpen || d.allowOverPopups) &&
            !PlaytestSettings.TutorialsAndQuestsDisabled &&
            !GameFoundation.Base.DayReportPopup.BlocksQuestDialogues &&
            (d.minimumReturnedExpeditions == 0 ||
                GameFoundation.Saves.SaveSlotPrefs.GetInt(StartingExpeditionQuests.ReturnedKey) >= d.minimumReturnedExpeditions) &&
            (!RoyalTributeService.IsRoyal(d.quest) || RequiredTutorialProgress.CoreFinished) &&
            d.RequiredBuildingBuilt && d.BuildingNightPassed && d.PrerequisiteNightPassed && d.ChallengeAvailable &&
            d.lines != null && d.lines.Length > 0 &&
            (d.quest != null ? !QuestProgress.IsAccepted(d.quest) : SaveSlotPrefs.GetInt(DoneKey(d), 0) != 1) &&
            (d.prerequisite == null || (d.prerequisiteAccepted ? QuestProgress.IsAccepted(d.prerequisite) : QuestProgress.IsClaimed(d.prerequisite)));
        public void ActivateIfNeeded() => Evaluate();

        private QuestDialogueDefinition NextDialogue(int day)
        {
            // Contextual lessons must not wait behind the daily story queue once their conditions are met.
            foreach (var lesson in conversations)
                if (lesson?.quest != null && lesson.quest.opportunisticTutorial && Available(lesson)) return lesson;
            bool alreadyOffered = SaveSlotPrefs.GetInt(OfferDayKey) == day;
            string offeredId = alreadyOffered ? SaveSlotPrefs.GetString(OfferIdKey) : null;
            QuestDialogueDefinition tower = null, tribute = null;
            foreach (var definition in conversations)
            {
                if (!Available(definition)) continue;
                if (definition.quest == null) return definition;
                if (alreadyOffered)
                {
                    bool immediateFollowUp = definition.continueChainSameDay || definition.quest.id is "build_smithy_two_bows" or "recruit_two_archers" or "build_blacksmith";
                    bool prerequisiteFinishedToday = definition.prerequisite != null && QuestProgress.IsClaimed(definition.prerequisite) &&
                        SaveSlotPrefs.GetInt("foundation.quest." + definition.prerequisite.id + ".claimedDay", -1) == day;
                    if (definition.id == offeredId || immediateFollowUp && prerequisiteFinishedToday) return definition;
                    continue;
                }
                if (definition.quest.id == "first_weapon_enhancement") tower = definition;
                else if (RoyalTributeService.IsRoyal(definition.quest)) tribute = definition;
                else return definition;
            }
            return tower ?? tribute;
        }

        public void Evaluate()
        {
            if (current != null || presenting || GameFoundation.Base.FirstExpeditionRecovery.Pending || GameFoundation.Base.ResidentRecovery.Pending) return;
            if (ReadyRewardPanel() != null)
            {
                QueueRewards();
                return;
            }
            if (rewardPresentation != null) return;
            int day = GameFoundation.MetaProgression.DayCycleService.Instance?.Day ?? 1;
            var definition = NextDialogue(day);
            if (definition == null) return;
            if (definition.quest != null && !definition.quest.opportunisticTutorial && (SaveSlotPrefs.GetInt(OfferDayKey) != day || SaveSlotPrefs.GetString(OfferIdKey) != definition.id))
            {
                using var batch = SaveSlotPrefs.Batch();
                SaveSlotPrefs.SetInt(OfferDayKey, day);
                SaveSlotPrefs.SetString(OfferIdKey, definition.id);
                SaveSlotPrefs.Save();
            }
            gameObject.SetActive(true);
            Begin(definition);
        }
        private void ShowLine()
        {
            displayedLanguage = GameFoundation.Localization.LocalizationService.Instance?.Language;
            speaker.text = GameFoundation.Localization.GameText.Get(current.speakerName);
            GameFoundation.UI.InlineKeycaps.SetText(dialogue, activeLines[line] == RoyalTributeService.DebtLineTemplate ? RoyalTributeService.DebtLine :
                activeLines[line] == RoyalTributeService.ResidentDebtTemplate ? GameFoundation.Localization.GameText.Format(RoyalTributeService.ResidentDebtTemplate, RoyalTributeService.ResidentDebt) :
                GameFoundation.Localization.GameText.Get(GameFoundation.Localization.GameText.Source(activeLines[line])));
            StopTyping();
            dialogue.ForceMeshUpdate();
            dialogue.maxVisibleCharacters = 0;
            IsTyping = true;
            typing = StartCoroutine(TypeWords());
            portrait.sprite = current.portrait;
            if (portrait.sprite != null) portrait.rectTransform.sizeDelta = portrait.sprite.rect.size * 2;
            UpdateButtonLabel();
        }
        private void Update()
        {
            if(current!=null&&!presenting&&displayedLanguage!=GameFoundation.Localization.LocalizationService.Instance?.Language)ShowLine();
        }
        private void UpdateButtonLabel()
        {
            if (current == null) return;
            nextLabel.text = line < activeLines.Length - 1 ? GameFoundation.Localization.GameText.Get("Дальше") : current.quest != null && !RoyalTributeService.IsRoyal(current.quest) ? GameFoundation.Localization.GameText.Get("Взять задание") : GameFoundation.Localization.GameText.Get("Закрыть");
            if (buttonTheme != null) nextLabel.color = line < activeLines.Length - 1 ? buttonTheme.neutralLabelColor :
                current.quest != null ? buttonTheme.positiveLabelColor : buttonTheme.neutralLabelColor;
        }
        public void Advance()
        {
            if (current == null || presenting) return;
            if (SaveSlotPrefs.GetInt(FirstButtonGuideKey, 0) == 0)
            {
                SaveSlotPrefs.SetInt(FirstButtonGuideKey, 1);
                SaveSlotPrefs.Save();
            }
            if (IsTyping) { StopTyping(); GameAudioController.PlayUI(GameAudioCue.DialogueNext, .45f); return; }
            if (++line < activeLines.Length) { GameAudioController.PlayUI(GameAudioCue.DialogueNext, .55f); ShowLine(); return; }
            var finished = current;
            presenting = finished.quest != null;
            if (!temporaryConversation) { SaveSlotPrefs.SetInt(DoneKey(finished), 1); SaveSlotPrefs.Save(); }
            window.SetActive(false); current = null;
            var callback = externalClosed; externalClosed = null;
            if (temporaryConversation) { temporaryConversation = false; Destroy(finished.gameObject); callback?.Invoke(); }
            if (finished.quest != null && QuestProgress.Accept(finished.quest) && !RoyalTributeService.IsRoyal(finished.quest))
                StartCoroutine(PresentQuest(finished.quest.id == "first_weapon_enhancement" ? ringQuestPanel :
                    finished.quest.parallelQuest ? parallelQuestPanel : questPanel, allowOverPopups: finished.allowOverPopups || finished.quest.allowOverPopups));
            else { presenting = false; Evaluate(); }
            if (finished.quest == null) GameAudioController.PlayUI(GameAudioCue.DialogueClose, .6f);
        }
        private void StopTyping()
        {
            if (typing != null) StopCoroutine(typing);
            typing = null; IsTyping = false;
            dialogue.maxVisibleCharacters = int.MaxValue;
            holdButton?.ResetHold(); UpdateButtonLabel();
        }
        private IEnumerator TypeWords()
        {
            var info = dialogue.textInfo;
            int words = info.wordCount;
            for (int i = 0; i < words; i++)
            {
                int end = i + 1 < words ? info.wordInfo[i + 1].firstCharacterIndex : info.characterCount;
                dialogue.maxVisibleCharacters = end;
                GameAudioController.PlayUI(GameAudioCue.DialogueWord, wordSoundVolume, .94f, 1.06f, .02f);
                if (i + 1 < words) yield return new WaitForSecondsRealtime(wordInterval);
            }
            dialogue.maxVisibleCharacters = int.MaxValue; IsTyping = false; typing = null;
            holdButton?.ResetHold(); UpdateButtonLabel();
        }
        private static void FitPresentation(RectTransform panel, RectTransform confirm, RectTransform viewport)
        {
            const float margin = 24, gap = 16;
            float width = Mathf.Max(1, viewport.rect.width - margin * 2);
            float height = Mathf.Max(1, viewport.rect.height - margin * 2);
            float buttonScale = Mathf.Min(1, width / Mathf.Max(1, confirm.rect.width), height / Mathf.Max(1, confirm.rect.height));
            confirm.localScale = Vector3.one * buttonScale;
            float buttonHeight = confirm.rect.height * buttonScale;
            float scale = Mathf.Max(.01f, Mathf.Min(1.35f, width / Mathf.Max(1, panel.rect.width),
                Mathf.Max(1, height - buttonHeight - gap) / Mathf.Max(1, panel.rect.height)));
            panel.localScale = Vector3.one * scale;
            panel.anchoredPosition = new Vector2(0, (buttonHeight + gap) * .5f);
            confirm.anchoredPosition = new Vector2(0, panel.anchoredPosition.y - panel.rect.height * scale * .5f - gap - buttonHeight * .5f);
        }
        private IEnumerator PresentQuest(QuestPanel destinationPanel, QuestDefinition rewardQuest = null, bool allowOverPopups = false)
        {
            if (destinationPanel == null) { presenting = false; Evaluate(); yield break; }
            presenting = true;
            while (GameFoundation.UI.PopupMotion.AnyOpen && !allowOverPopups && !(rewardQuest != null && rewardQuest.allowOverPopups))
                yield return null;
            bool claimingReward = rewardQuest != null;
            destinationPanel.gameObject.SetActive(true); destinationPanel.Refresh();
            var target = (RectTransform)destinationPanel.transform;
            var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            presentationDestination = destinationPanel;
            presentationOverlay = new GameObject("Quest Presentation Overlay", typeof(RectTransform));
            var overlayRect = (RectTransform)presentationOverlay.transform;
            overlayRect.SetParent(canvas.transform, false);
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
            overlayRect.sizeDelta = Vector2.zero;
            var dimmer = new GameObject("Presentation Dimmer", typeof(RectTransform), typeof(Image));
            var dimmerRect = (RectTransform)dimmer.transform;
            dimmerRect.SetParent(overlayRect, false);
            dimmerRect.anchorMin = Vector2.zero; dimmerRect.anchorMax = Vector2.one;
            dimmerRect.sizeDelta = Vector2.one * 8192;
            dimmer.GetComponent<Image>().color = new Color(0, 0, 0, .74f);
            // An independent visual copy keeps HUD alignment and layout ownership intact.
            var copy = Instantiate(target.gameObject, overlayRect, false);
            copy.name = claimingReward ? "Completed Quest Presentation" : "Accepted Quest Presentation";
            var copyPanel = copy.GetComponent<QuestPanel>();
            Destroy(copyPanel);
            var align = copy.GetComponent<GameFoundation.UI.BesideMilitaryPanel>(); if (align != null) align.enabled = false;
            var stack = copy.GetComponent<QuestPanelStackBelow>(); if (stack != null) stack.enabled = false;
            var expansion = copy.GetComponent<QuestPanelExpansion>(); if (expansion != null) expansion.SetExpanded(true, true);
            if (expansion != null) expansion.KeepExpanded(true);
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.localScale = Vector3.one * 1.35f;
            var group = copy.GetComponent<CanvasGroup>(); group.alpha = 1; group.blocksRaycasts = true; group.interactable = false;
            if (!claimingReward)
            {
                var realGroup = target.GetComponent<CanvasGroup>();
                realGroup.alpha = 0; realGroup.blocksRaycasts = false; realGroup.interactable = false;
            }
            Canvas.ForceUpdateCanvases();
            // The cloned rows need a layout pass before their preferred height is known.
            if (expansion != null) expansion.SetExpanded(true, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Canvas.ForceUpdateCanvases();
            // Scale the layout parent so button hover owns the button's local scale.
            var buttonSlot = new GameObject("Quest Action Slot", typeof(RectTransform)).GetComponent<RectTransform>();
            buttonSlot.SetParent(overlayRect, false);
            var confirm = claimingReward ? destinationPanel.CreateRewardButton(buttonSlot, rewardQuest)
                : Instantiate(nextButton, buttonSlot, false);
            confirm.name = claimingReward ? "Claim Return Reward" : "Quest Presentation OK";
            var clonedHold = confirm.GetComponent<DialogueHoldButton>();
            if (clonedHold != null) { clonedHold.enabled = false; Destroy(clonedHold); }
            foreach (string decoration in new[] { "Hold Progress", "Hold LMB Tooltip", "Tutorial arrow" })
            {
                var child = confirm.transform.Find(decoration);
                if (child != null) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            }
            confirm.gameObject.SetActive(true); confirm.interactable = true;
            confirm.onClick = new Button.ButtonClickedEvent();
            var label = confirm.GetComponentInChildren<TMP_Text>(true);
            if (label != null && !claimingReward)
            {
                label.text = GameFoundation.Localization.GameText.Get("Дальше");
                if (buttonTheme != null) label.color = buttonTheme.neutralLabelColor;
            }
            var confirmRect = (RectTransform)confirm.transform;
            confirmRect.anchorMin = confirmRect.anchorMax = confirmRect.pivot = new Vector2(.5f, .5f);
            confirmRect.anchoredPosition = Vector2.zero;
            confirmRect.localScale = Vector3.one;
            buttonSlot.sizeDelta = confirmRect.rect.size;
            FitPresentation(rect, buttonSlot, overlayRect);
            bool confirmed = false;
            QuestTutorialArrow.Attach(confirm, () => !confirmed && confirm.IsInteractable(), pointFromLeft: true);
            confirm.onClick.AddListener(() =>
            {
                if (claimingReward && !destinationPanel.TryClaimReward(rewardQuest, confirmRect)) return;
                confirmed = true;
                confirm.interactable = false;
            });
            if (claimingReward)
            {
                var buttonGroup = buttonSlot.gameObject.AddComponent<CanvasGroup>();
                buttonGroup.blocksRaycasts = false;
                GameAudioController.PlayUI(GameAudioCue.QuestFly, .6f);
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .24f)
                {
                    FitPresentation(rect, buttonSlot, overlayRect);
                    var offset = Vector2.down * (48 * (1 - t) * (1 - t));
                    rect.anchoredPosition += offset;
                    buttonSlot.anchoredPosition += offset;
                    group.alpha = buttonGroup.alpha = t;
                    yield return null;
                }
                group.alpha = buttonGroup.alpha = 1;
                buttonGroup.blocksRaycasts = true;
            }
            while (!confirmed && (!claimingReward || destinationPanel.ReadyReward == rewardQuest))
            {
                FitPresentation(rect, buttonSlot, overlayRect);
                yield return null;
            }
            confirm.gameObject.SetActive(false);
            if (claimingReward)
            {
                Destroy(presentationOverlay); presentationOverlay = null;
                presentationDestination = null; presenting = false; Evaluate();
                yield break;
            }
            if (expansion != null) expansion.KeepExpanded(false);
            var start = rect.position;
            var presentationScale = rect.localScale;
            GameAudioController.PlayUI(GameAudioCue.QuestFly, .6f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .85f)
            {
                float eased = t * t * (3 - 2 * t);
                rect.position = Vector3.Lerp(start, target.TransformPoint(target.rect.center), eased);
                rect.localScale = Vector3.Lerp(presentationScale, Vector3.one, eased);
                if (expansion != null && t > .65f) expansion.SetExpanded(false);
                yield return null;
            }
            Destroy(presentationOverlay); presentationOverlay = null;
            presentationDestination = null; destinationPanel.Refresh(); presenting = false; Evaluate();
        }
    }
}
