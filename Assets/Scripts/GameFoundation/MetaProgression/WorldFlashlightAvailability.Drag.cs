using System.Collections;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public sealed partial class WorldFlashlightAvailability
    {
        [Header("Light dragging")]
        [SerializeField, Min(0)] private float activationDelay = .1f;
        [SerializeField] private Vector3 activationButtonWorldOffset = new(0, -3, 0);
        [SerializeField, Min(1)] private float dragThresholdPixels = 6f;
        private FlashlightActivationButton activationButton;
        private int pendingDragLight = -1, draggedLight = -1;
        private Vector2 dragPointerDown, dragOrigin, dragOffset;
        private bool pointerStartedInWorld, pointerMoved;
        private bool dragHadAssignment, dragDetached;
        private Transform dragOriginAnchor;
        public bool LightsActivated { get; private set; }
        private bool ModalBlocksLightInput => FieldWorkshopPopup.IsOpen || GameFoundation.Quests.TutorialInputGate.BlocksWorldInput || PortalTowerProgression.IsChoosingUpgrade || PortalArsenalPopup.IsOpen || WorldEscapeController.ResultsActive || PortalCloudTransition.IsLoading;
        public bool CanActivateLights => !ModalBlocksLightInput && !escaped && !LightsActivated && lights.Length > 0 &&
            (!FirstRunLightTutorial.BlocksInput || FirstRunLightTutorial.AllowsLightActivation);
        public bool IsDragging => draggedLight >= 0;
        public Vector2 DragPosition => draggedLight >= 0 ? lights[draggedLight].beam.MarkerPosition : Vector2.zero;
        public bool IsDraggingFlag(LogisticFlag flag) => draggedLight >= 0 && lights[draggedLight].beam.Flag == flag;

        private void InitializeDragControls()
        {
            for (int i = 0; i < lights.Length; i++)
                lights[i].position = lights[i].beam.MarkerPosition;
            if (lights.Length == 0) return;
            activationButton = lights[0].beam.ActivationButton;
            if (activationButton == null)
            {
                Debug.LogError("Flashlight prefab requires its light activation button.", this);
                return;
            }
            activationButton.Bind(this);
            activationButton.transform.position = lights[0].beam.transform.position + activationButtonWorldOffset;
            activationButton.gameObject.SetActive(true);
        }

        public void ActivateAvailableLights()
        {
            if (!CanActivateLights) return;
            LightsActivated = true;
            LightsTurnedOn?.Invoke();
            if (activationButton != null) activationButton.gameObject.SetActive(false);
            StartCoroutine(ActivateBeams());
        }

        private IEnumerator ActivateBeams()
        {
            for (int i = 0; i < lights.Length && !escaped; i++)
            {
                lights[i].beam.ShowIdle(lights[i].position);
                TryStartAtLight(i);
                if (activationDelay > 0) yield return new WaitForSecondsRealtime(activationDelay);
            }
        }

        private bool CanDragLight(int index) => !escaped && LightsActivated &&
            !ModalBlocksLightInput && (!FirstRunLightTutorial.BlocksInput || FirstRunLightTutorial.AllowsLightDrag) && index >= 0 && index < lights.Length &&
            lights[index].beam.MarkerVisible;

        // This is also exercised by the Play Mode audit with screen-space pointer sequences.
        internal void ProcessDragPointer(Vector2 screenPosition, bool pressed, bool held, bool released)
        {
            if (FirstRunLightTutorial.BlocksInput && !FirstRunLightTutorial.AllowsLightDrag) { CancelDrag(); return; }
            if (PortalWeaponController.OwnsPointer) { CancelDrag(); return; }
            if (escaped || !LightsActivated || worldCamera == null || ModalBlocksLightInput)
            { CancelDrag(); return; }
            bool onScreen = worldCamera.pixelRect.Contains(screenPosition);
            bool blocked = !onScreen || IsPointerOverBlockingUI(screenPosition);
            Vector2 point = worldCamera.ScreenToWorldPoint(screenPosition);
            if (pressed)
            {
                pendingDragLight = -1;
                pointerStartedInWorld = !blocked;
                pointerMoved = false;
                dragPointerDown = screenPosition;
                if (!blocked)
                {
                    float nearest = float.MaxValue;
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (!CanDragLight(i) || !lights[i].beam.ContainsMarkerPoint(point)) continue;
                        float distance = (point - lights[i].beam.MarkerPosition).sqrMagnitude;
                        if (distance < nearest) { nearest = distance; pendingDragLight = i; }
                    }
                    if (pendingDragLight >= 0)
                    {
                        dragOffset = lights[pendingDragLight].beam.MarkerPosition - point;
                        int index = pendingDragLight;
                        pendingDragLight = -1;
                        BeginDrag(index);
                    }
                }
            }
            if (pointerStartedInWorld && (held || released) &&
                (screenPosition - dragPointerDown).sqrMagnitude >= dragThresholdPixels * dragThresholdPixels)
                pointerMoved = true;
            if (pendingDragLight >= 0 && (held || released) && pointerMoved)
            {
                int index = pendingDragLight;
                pendingDragLight = -1;
                if (!blocked) BeginDrag(index);
            }
            bool wasDragging = draggedLight >= 0;
            if (wasDragging)
            {
                if (!blocked && (held || released)) DragTo(point + dragOffset);
                if (released)
                {
                    if (blocked) CancelDrag();
                    else DropAt(point + dragOffset);
                }
                // Losing mouse capture must never leave a beam attached to the cursor.
                else if (!held && !pressed) CancelDrag();
            }
            if (released)
            {
                if (!FirstRunLightTutorial.BlocksInput && pointerStartedInWorld && !pointerMoved && !blocked)
                {
                    var workshop = FieldWorkshop.At(point);
                    if(workshop != null) FieldWorkshopPopup.Open(workshop);
                    else StartAtIlluminatedHex(point);
                }
                pendingDragLight = -1;
                pointerStartedInWorld = false;
            }
        }

        public bool BeginDrag(int index)
        {
            if (draggedLight >= 0 || !CanDragLight(index)) return false;
            dragOrigin = lights[index].beam.MarkerPosition;
            var assignment = lights[index];
            dragOriginAnchor = HexAnchor(assignment.requester != null ? assignment.requester.transform :
                assignment.hex != null ? assignment.hex.transform : assignment.beam.Flag.transform);
            dragHadAssignment = assignment.occupied;
            dragDetached = false;
            draggedLight = index;
            // Capture immediately; visual movement and job ownership are independent.
            return true;
        }

        private bool IsOverDragOrigin(Vector2 point)
        {
            if (dragOriginAnchor != null)
            {
                var magnet = dragOriginAnchor.GetComponent<HexMagnet>();
                if (magnet != null) return magnet.IsPointOverMagnet(point);
                var hex = dragOriginAnchor.GetComponent<HexLightUnlocker>();
                if (hex != null) return hex.IsPointOverHex(point);
            }
            return (point - dragOrigin).sqrMagnitude <= buildingSelectionRadius * buildingSelectionRadius;
        }

        private void DetachDragOrigin(int index)
        {
            if (dragDetached) return;
            dragDetached = true;
            if (lights[index].military) return;
            var previousRequester = lights[index].requester != null ? lights[index].requester : GetHoverTarget(dragOrigin).Requester;
            lights[index].restartPending = false;
            lights[index].fogReopenPending = false;
            if (lights[index].occupied)
            {
                bool pausing = lights[index].working ||
                    (lights[index].requester != null && lights[index].requester.IsCyclePaused);
                Release(index);
                GameFoundation.UI.GameNotifications.Post(pausing ? GameFoundation.Localization.GameText.Get("Работа приостановлена") : GameFoundation.Localization.GameText.Get("Действие отменено"));
            }
            previousRequester?.RecallIdleHumans();
        }

        public void DragTo(Vector2 point)
        {
            if (draggedLight < 0 || !CanDragLight(draggedLight)) return;
            if (!dragDetached && !IsOverDragOrigin(point)) DetachDragOrigin(draggedLight);
            ShowDraggedLight(draggedLight, point);
        }

        private void ShowDraggedLight(int index, Vector2 point)
        {
            var assignment = lights[index];
            assignment.beam.Show(point, !dragDetached ? assignment.requester : null, true,
                openingHex: !dragDetached && assignment.hex != null);
        }

        public bool DropAt(Vector2 point)
        {
            if (draggedLight < 0) return false;
            int index = draggedLight;
            if (!CanDragLight(index)) { CancelDrag(); return false; }
            if (lights[index].military && OpenMilitaryHex(point) == null)
            {
                lights[index].military = false;
                lights[index].beam.Flag.SetMilitaryMode(false);
                MilitaryPositionsChanged?.Invoke();
            }
            if (!dragDetached && IsOverDragOrigin(point))
            {
                ShowDraggedLight(index, dragOrigin);
                draggedLight = pendingDragLight = -1;
                return true;
            }
            if (lights[index].military)
            {
                var destination = OpenMilitaryHex(point);
                if (destination == null)
                {
                    // A closed destination converts the beam back to civilian scouting/work mode.
                    lights[index].military = false;
                    lights[index].beam.Flag.SetMilitaryMode(false);
                    MilitaryPositionsChanged?.Invoke();
                }
                else
                {
                lights[index].position = destination.position;
                lights[index].beam.Flag.SetMilitaryMode(true, destination);
                lights[index].beam.ShowIdle(destination.position);
                draggedLight = pendingDragLight = -1;
                MilitaryPositionsChanged?.Invoke();
                return true;
                }
            }
            DetachDragOrigin(index);
            var target = GetHoverTarget(point);
            if (FirstRunLightTutorial.AllowsLightDrag)
            {
                Vector2 destination = target.Anchor != null ? (Vector2)target.Anchor.position : SnapToOpenHex(point);
                bool onHex = target.Anchor != null;
                if (!onHex) foreach (var magnet in HexMagnet.ActiveInstances)
                    if (magnet != null && magnet.IsPointOverMagnet(point)) { onHex = true; break; }
                if (!onHex || !FirstRunLightTutorial.IsAllowedDragTarget(destination)) { CancelDrag(); return false; }
            }
            draggedLight = -1;
            pendingDragLight = -1;
            if (target.State == HoverState.Available && target.LightIndex == index)
            {
                TargetClicked?.Invoke(target);
                bool accepted = target.Hex != null ? OpenHex(index, target.Hex) : ReserveBuilding(index, target.Requester);
                if (accepted && ((Vector2)target.Anchor.position - dragOrigin).sqrMagnitude > .01f)
                    LightDraggedToHex?.Invoke(target.Anchor.position);
                return accepted;
            }
            // Empty ground parks the free light. An invalid/occupied target returns it without starting an action.
            lights[index].position = target.Anchor == null ? SnapToOpenHex(point) : dragOrigin;
            lights[index].beam.ShowIdle(lights[index].position);
            if (target.Anchor != null) RestoreDragOrigin(index);
            else if ((lights[index].position - dragOrigin).sqrMagnitude > .01f)
                foreach (var magnet in HexMagnet.ActiveInstances)
                    if (magnet != null && magnet.IsPointOverMagnet(point))
                    { LightDraggedToHex?.Invoke(lights[index].position); break; }
            return false;
        }

        private static Vector2 SnapToOpenHex(Vector2 point)
        {
            Vector2 result = point;
            float nearest = float.MaxValue;
            foreach (var magnet in HexMagnet.ActiveInstances)
            {
                if (magnet == null || !magnet.IsPointOverMagnet(point)) continue;
                float distance = (point - (Vector2)magnet.transform.position).sqrMagnitude;
                if (distance < nearest) { nearest = distance; result = magnet.transform.position; }
            }
            return result;
        }

        public void CancelDrag()
        {
            pointerStartedInWorld = false;
            pendingDragLight = -1;
            if (draggedLight < 0) return;
            int index = draggedLight;
            draggedLight = -1;
            if (dragDetached) RestoreDragOrigin(index);
            else if (!escaped) ShowDraggedLight(index, dragOrigin);
        }

        private void RestoreDragOrigin(int index)
        {
            var assignment = lights[index];
            assignment.position = dragOrigin;
            if (escaped) return;
            assignment.beam.ShowIdle(dragOrigin);
            if (!dragHadAssignment) return;
            var target = ResolveTarget(dragOrigin, index);
            if (target.State != HoverState.Available || target.LightIndex != index) return;
            // Reattach even during global pause; the simulation clock still keeps the timer frozen.
            if (target.Hex != null) OpenHex(index, target.Hex);
            else ReserveBuilding(index, target.Requester);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) CancelDrag(); }
    }
}
