using System;
using System.Collections.Generic;
using GameFoundation.MetaProgression;
using GameFoundation.Saves;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameFoundation.Quests
{
    // Owns the permission for a required action. Arrows, pointer input and shortcuts share it.
    [DefaultExecutionOrder(-500)]
    internal sealed class TutorialInputGate : MonoBehaviour
    {
        private sealed class Target
        {
            internal Button button;
            internal Func<bool> required;
            internal int priority;
            internal string id;
        }
        private static readonly List<Target> targets = new();
        private static TutorialInputGate instance;
        internal static Button Current { get; private set; }
        internal static string StepId { get; private set; }
        internal static bool CameraLesson { get; set; }
        internal static bool Waiting { get; set; }
        internal static bool MenuOpen => GameFoundation.Settings.GameMenuController.IsOpen;
        internal static bool Locked => instance != null && !PlaytestSettings.TutorialsAndQuestsDisabled && !MenuOpen &&
            !GameFoundation.Base.ResidentAdmissionWarning.IsOpen &&
            !GameFoundation.Base.NextDayEconomyView.ChoosingRelief(Current) &&
            (Current != null || CameraLesson || Waiting);
        internal static bool BlocksWorldInput => Locked && !CameraLesson;
        internal static bool IndependentHintsPending { get; private set; }
        internal static bool CanShowIndependentHint => !Locked && !MenuOpen && !PortalCloudTransition.IsLoading &&
            !(instance != null && instance.waitingDialogue != null && instance.waitingDialogue.Busy);
        private TutorialInputShield shield;
        private string previousStep;
        private int migratedSlot = -1;
        private QuestDialogueView waitingDialogue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { targets.Clear(); instance = null; Current = null; StepId = null; CameraLesson = false; Waiting = false; IndependentHintsPending = false; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null || PlaytestSettings.TutorialsAndQuestsDisabled) return;
            var root = new GameObject("Required tutorial input");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<TutorialInputGate>();
        }
        internal static void Bind(Button button, Func<bool> required, string id, int priority = 50)
        {
            if (button == null || PlaytestSettings.TutorialsAndQuestsDisabled) return;
            var target = targets.Find(t => t.button == button);
            if (target == null) { target = new Target { button = button }; targets.Add(target); }
            target.required = required; target.id = id; target.priority = priority;
        }
        internal static bool Allows(Button button) => !Locked || button == Current ||
            button != null && button.GetComponent<GameFoundation.Settings.GameMenuLauncher>() != null;
        internal static bool AllowsKey(KeyCode key)
        {
            if (!Locked) return true;
            if (key == KeyCode.Escape) return true;
            if (CameraLesson && Current == null) return key is KeyCode.W or KeyCode.A or KeyCode.S or KeyCode.D or KeyCode.UpArrow or KeyCode.DownArrow or KeyCode.LeftArrow or KeyCode.RightArrow;
            return key is KeyCode.Return or KeyCode.Space;
        }
        internal static bool AllowsPointer(Vector2 point)
        {
            if (!Locked) return true;
            if (Current != null && Contains(Current, point)) return true;
            foreach (var launcher in UnityEngine.Object.FindObjectsByType<GameFoundation.Settings.GameMenuLauncher>(FindObjectsSortMode.None))
                if (Contains(launcher.GetComponent<Button>(), point)) return true;
            return false;
        }
        private static bool Contains(Button button, Vector2 point)
        {
            if (button == null || !button.gameObject.activeInHierarchy) return false;
            var canvas = button.GetComponentInParent<Canvas>();
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, point,
                canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null);
        }
        private void OnEnable() { instance = this; SceneManager.sceneLoaded += SceneLoaded; }
        private void OnDisable() => SceneManager.sceneLoaded -= SceneLoaded;
        private void SceneLoaded(Scene scene, LoadSceneMode mode) { RequiredTutorialLessons.SceneChanged(); waitingDialogue = null; Current = null; CameraLesson = false; Waiting = false; }
        private void Update()
        {
            if (migratedSlot != SaveSlotPrefs.SelectedSlot && SceneManager.GetActiveScene().name is "Base" or "World") { migratedSlot = SaveSlotPrefs.SelectedSlot; RequiredTutorialLessons.SceneChanged(); RequiredTutorialProgress.Migrate(); }
            targets.RemoveAll(t => t.button == null);
            Target chosen = null;
            string sceneName = SceneManager.GetActiveScene().name;
            IndependentHintsPending = !PlaytestSettings.TutorialsAndQuestsDisabled &&
                GameFoundation.Tutorials.TutorialStep.AnyPendingIn(sceneName);
            // The player can gather ore and use any tower weapon to meet the ruins requirement.
            bool preparing = SceneManager.GetActiveScene().name == "Base" && RequiredTutorialProgress.PreparingForRuins;
            if (!MenuOpen && !PlaytestSettings.TutorialsAndQuestsDisabled && SceneManager.GetActiveScene().name is "Base" or "World")
                foreach (var target in targets)
                    if ((!preparing && !IndependentHintsPending || target.priority >= 1000) && target.button.isActiveAndEnabled && target.required?.Invoke() == true &&
                        (chosen == null || target.priority > chosen.priority)) chosen = target;
            bool confirmingResident = GameFoundation.Base.ResidentAdmissionWarning.IsOpen;
            bool choosingResidents = confirmingResident || GameFoundation.Base.PortalPopupView.AidChoiceActive;
            if (confirmingResident || (choosingResidents && chosen?.priority < 1000)) chosen = null;
            if (!IndependentHintsPending && !preparing && !choosingResidents && chosen == null && !PortalCloudTransition.IsLoading && RequiredTutorialProgress.StoryActive && SceneManager.GetActiveScene().name == "Base" && GameFoundation.UI.PopupMotion.AnyOpen && !GameFoundation.Base.PortalPopupView.ChoosingTargets && !MenuOpen)
            {
                foreach (var close in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                    if (close.IsInteractable() && (close.GetComponent<GameFoundation.UI.PopupClosePlacement>() != null || close.name == "Close"))
                    {
                        QuestTutorialArrow.Attach(close, () => close.isActiveAndEnabled && GameFoundation.UI.PopupMotion.AnyOpen && !GameFoundation.Base.PortalPopupView.ChoosingTargets, pointFromLeft:true);
                        Bind(close, () => close.isActiveAndEnabled && GameFoundation.UI.PopupMotion.AnyOpen && !GameFoundation.Base.PortalPopupView.ChoosingTargets, "popup.close", 1);
                        chosen = targets.Find(t => t.button == close); break;
                    }
            }
            Current = chosen?.button;
            StepId = Waiting ? "waiting" : CameraLesson ? "camera" : chosen?.id;
            if (chosen != null && !MenuOpen) RequiredTutorialLessons.TryExplain(chosen.id);
            if (!IndependentHintsPending && !choosingResidents && !Waiting && (chosen == null || chosen.priority < 1000) && !MenuOpen && !FirstRunLightTutorial.BlocksInput) RequiredTutorialLessons.Tick();
            if (chosen?.id == "Portal" && RequiredTutorialProgress.MilitarySortie) RequiredTutorialLessons.TryExplain("soldiers");
            if (chosen?.id == "Portal" && RequiredTutorialProgress.TowerSortie) RequiredTutorialLessons.TryExplain("safety");
            if (StepId != previousStep)
            {
                previousStep = StepId;
                if (StepId != null)
                {
                    SaveSlotPrefs.SetInt("foundation.tutorial.required.version", 2);
                    SaveSlotPrefs.SetString("foundation.tutorial.required.step", StepId);
                    SaveSlotPrefs.Save();
                }
            }
            if (shield == null)
            {
                var root = new GameObject("Required action shield", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                root.transform.SetParent(transform, false);
                var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32750;
                var surface = new GameObject("Input shield", typeof(RectTransform), typeof(CanvasRenderer), typeof(TutorialInputShield));
                surface.transform.SetParent(root.transform, false);
                shield = surface.GetComponent<TutorialInputShield>();
                shield.rectTransform.anchorMin = Vector2.zero; shield.rectTransform.anchorMax = Vector2.one;
                shield.rectTransform.sizeDelta = Vector2.zero; shield.color = new Color(0, 0, 0, .24f);
            }
            shield.gameObject.SetActive(Locked);
            if (SceneManager.GetActiveScene().name == "Base")
            {
                if (waitingDialogue == null) waitingDialogue = UnityEngine.Object.FindAnyObjectByType<QuestDialogueView>(FindObjectsInactive.Include);
                waitingDialogue?.SetRequiredWaiting(chosen != null && !chosen.button.interactable && !MenuOpen);
            }
            if (Locked)
            {
                shield.SetVerticesDirty();
                var selected = EventSystem.current?.currentSelectedGameObject;
                if (selected != null && selected.GetComponent<Button>() is Button button && !Allows(button))
                    EventSystem.current.SetSelectedGameObject(Current != null ? Current.gameObject : null);
            }
        }
        private void OnDestroy() { if (instance == this) { instance = null; Current = null; CameraLesson = false; Waiting = false; } }
    }
    internal sealed class TutorialInputShield : MaskableGraphic, ICanvasRaycastFilter
    {
        public bool IsRaycastLocationValid(Vector2 point, Camera camera) => !TutorialInputGate.AllowsPointer(point);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var whole = rectTransform.rect;
            var target = TutorialInputGate.Current;
            if (target == null) { Add(vh, whole); return; }
            var corners = new Vector3[4]; ((RectTransform)target.transform).GetWorldCorners(corners);
            var canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, RectTransformUtility.WorldToScreenPoint(camera,corners[0]), null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, RectTransformUtility.WorldToScreenPoint(camera,corners[2]), null, out var max);
            min -= Vector2.one * 8; max += Vector2.one * 8;
            Add(vh, Rect.MinMaxRect(whole.xMin,whole.yMin,min.x,whole.yMax));
            Add(vh, Rect.MinMaxRect(max.x,whole.yMin,whole.xMax,whole.yMax));
            Add(vh, Rect.MinMaxRect(min.x,whole.yMin,max.x,min.y));
            Add(vh, Rect.MinMaxRect(min.x,max.y,max.x,whole.yMax));
        }
        private void Add(VertexHelper vh, Rect rect)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            int i=vh.currentVertCount;
            vh.AddVert(new Vector3(rect.xMin,rect.yMin),color,Vector2.zero); vh.AddVert(new Vector3(rect.xMin,rect.yMax),color,Vector2.zero);
            vh.AddVert(new Vector3(rect.xMax,rect.yMax),color,Vector2.zero); vh.AddVert(new Vector3(rect.xMax,rect.yMin),color,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2); vh.AddTriangle(i,i+2,i+3);
        }
    }
}
