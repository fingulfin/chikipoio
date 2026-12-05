using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryUIFocusContext
    {
        [Tooltip("The screen state this context applies to. Focus is restored into it when the UI enters this state.")]
        [SerializeField] private InventoryUIScreenState state;
        [Tooltip("The subtree that owns focus for this screen. Keep it tight (the specific window), not the whole canvas, so focus and back-out stay contained.")]
        [SerializeField] private GameObject root;
        [Tooltip("Optional. The control focused first for this screen. Leave empty to use the root's first navigable, non-backdrop control.")]
        [SerializeField] private Selectable firstSelection;

        public InventoryUIScreenState State => state;
        public GameObject Root => root;
        public Selectable FirstSelection => firstSelection;

        public InventoryUIFocusContext(InventoryUIScreenState screenState, GameObject contextRoot, Selectable initialSelection = null)
        {
            state = screenState;
            root = contextRoot;
            firstSelection = initialSelection;
        }
    }

    /// <summary>Restores deterministic UI focus whenever screen context or input device changes.</summary>
    [DisallowMultipleComponent]
    public sealed class InventoryUIFocusController : MonoBehaviour
    {
        [SerializeField] private InventoryUIStateCoordinator stateCoordinator;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private List<InventoryUIFocusContext> contexts = new List<InventoryUIFocusContext>();

        // One entry per open overlay/sub-context (Sort dropdown, Stack Split, etc.). Each frame remembers the
        // selection that was active before it opened so closing restores it (deterministic layered back-out).
        private readonly List<FocusFrame> focusStack = new List<FocusFrame>();

        private readonly struct FocusFrame
        {
            public FocusFrame(GameObject root, Selectable firstSelection, GameObject previousSelection, bool trap)
            {
                Root = root;
                FirstSelection = firstSelection;
                PreviousSelection = previousSelection;
                Trap = trap;
            }

            public GameObject Root { get; }
            public Selectable FirstSelection { get; }
            public GameObject PreviousSelection { get; }
            public bool Trap { get; }
        }

        private void OnEnable()
        {
            if (stateCoordinator != null) stateCoordinator.Changed += HandleStateChanged;
            if (input != null) input.DeviceModeChanged += HandleDeviceChanged;
        }

        private void OnDisable()
        {
            if (stateCoordinator != null) stateCoordinator.Changed -= HandleStateChanged;
            if (input != null) input.DeviceModeChanged -= HandleDeviceChanged;
        }

        // The last control that was validly selected while a UI owned focus. Used to move to the nearest control
        // when the current selection is disabled or destroyed mid-use.
        private GameObject lastSelected;

        private void LateUpdate()
        {
            if (stateCoordinator == null || !stateCoordinator.BlocksGameplay) return;
            GameObject selected = EventSystem.current?.currentSelectedGameObject;
            bool lost = selected == null || !selected.activeInHierarchy;

            // A control that is still active but became non-interactable (or a backdrop) is no longer a valid target.
            if (!lost)
            {
                Selectable current = selected.GetComponent<Selectable>();
                if (current != null && (!current.IsInteractable() || current.navigation.mode == Navigation.Mode.None)) lost = true;
            }

            // A trapped overlay keeps focus inside its own root; if selection escaped it, pull it back.
            if (!lost && focusStack.Count > 0)
            {
                FocusFrame top = focusStack[focusStack.Count - 1];
                if (top.Trap && top.Root != null && !selected.transform.IsChildOf(top.Root.transform)) lost = true;
            }
            if (!lost)
            {
                lastSelected = selected;
                return;
            }

            // Selection was disabled/destroyed or escaped a trap: move to the nearest valid control within the
            // active context — next after the lost control, then previous, then the context's first navigable.
            GameObject root = focusStack.Count > 0 ? focusStack[focusStack.Count - 1].Root : ContextRoot(stateCoordinator.CurrentState);
            if (SelectFallbackNear(root, lastSelected)) return;
            if (focusStack.Count > 0) SelectWithin(focusStack[focusStack.Count - 1]);
            else RestoreFocus(stateCoordinator.CurrentState);
        }

        private GameObject ContextRoot(InventoryUIScreenState state)
        {
            InventoryUIFocusContext ctx = contexts.Find(value => value != null && value.State == state);
            return ctx != null && ctx.Root != null ? ctx.Root : gameObject;
        }

        // Move focus to the nearest valid control relative to a lost one: the next navigable after it in hierarchy
        // order, then the previous, then the first navigable in the root. Returns false if nothing is selectable.
        private bool SelectFallbackNear(GameObject root, GameObject near)
        {
            if (root == null || EventSystem.current == null) return false;
            Selectable[] all = root.GetComponentsInChildren<Selectable>(true); // includes inactive, to locate 'near'
            int index = -1;
            if (near != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].gameObject == near) { index = i; break; }
                }
            }

            if (index >= 0)
            {
                for (int i = index + 1; i < all.Length; i++)
                    if (IsUsable(all[i])) { EventSystem.current.SetSelectedGameObject(all[i].gameObject); return true; }
                for (int i = index - 1; i >= 0; i--)
                    if (IsUsable(all[i])) { EventSystem.current.SetSelectedGameObject(all[i].gameObject); return true; }
            }

            Selectable first = Array.Find(all, IsUsable);
            if (first == null) return false;
            EventSystem.current.SetSelectedGameObject(first.gameObject);
            return true;
        }

        /// <summary>
        /// Opens a focus context for an overlay/sub-screen: remembers the current selection, then focuses the
        /// overlay's preferred control (or its first navigable, non-backdrop control). Closing via
        /// <see cref="PopContext"/> restores the remembered selection. Set <paramref name="trap"/> to keep controller
        /// focus inside the overlay while it is open.
        /// </summary>
        public void PushContext(GameObject root, Selectable firstSelection, bool trap = true)
        {
            PushContext(root, firstSelection, EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null, trap);
        }

        /// <summary>
        /// Overload that records an explicit selection to restore on close. Callers that change the EventSystem
        /// selection between "before open" and this call (e.g. a screen-state transition that re-homes focus) must
        /// pass the true pre-open selection so <see cref="PopContext"/> restores it, not the transient one.
        /// </summary>
        public void PushContext(GameObject root, Selectable firstSelection, GameObject previousSelection, bool trap = true)
        {
            if (EventSystem.current == null) return;
            var frame = new FocusFrame(root, firstSelection, previousSelection, trap);
            focusStack.Add(frame);
            SelectWithin(frame);
        }

        /// <summary>Closes the top focus context and restores the selection that was active before it opened
        /// (or, if that is gone, the current screen's context focus).</summary>
        public void PopContext()
        {
            if (focusStack.Count == 0) return;
            FocusFrame frame = focusStack[focusStack.Count - 1];
            focusStack.RemoveAt(focusStack.Count - 1);
            if (EventSystem.current == null) return;

            if (frame.PreviousSelection != null && frame.PreviousSelection.activeInHierarchy &&
                IsSelectableTarget(frame.PreviousSelection))
            {
                EventSystem.current.SetSelectedGameObject(frame.PreviousSelection);
            }
            else if (focusStack.Count > 0)
            {
                SelectWithin(focusStack[focusStack.Count - 1]);
            }
            else if (stateCoordinator != null)
            {
                RestoreFocus(stateCoordinator.CurrentState);
            }
        }

        /// <summary>
        /// Re-points the current overlay context at a new root and focuses within it, without changing stack depth.
        /// Used when one shared overlay layer switches which screen it shows (e.g. vendor dialogue → shop purchase):
        /// the previous-selection to restore on close stays the one captured when the overlay first opened.
        /// </summary>
        public void FocusInto(GameObject root)
        {
            if (focusStack.Count == 0)
            {
                PushContext(root, null);
                return;
            }

            FocusFrame top = focusStack[focusStack.Count - 1];
            var updated = new FocusFrame(root, null, top.PreviousSelection, top.Trap);
            focusStack[focusStack.Count - 1] = updated;
            SelectWithin(updated);
        }

        /// <summary>True while any overlay focus context is open (the focus stack owns selection).</summary>
        public bool HasOverlayContext => focusStack.Count > 0;

        public bool RestoreFocus(InventoryUIScreenState state)
        {
            // While an overlay owns focus (Sort/Split/feature screens), the stack is authoritative — a broad
            // screen-state restore must not yank selection out of the active overlay.
            if (focusStack.Count > 0) { SelectWithin(focusStack[focusStack.Count - 1]); return true; }

            if (EventSystem.current == null || state == InventoryUIScreenState.NothingOpen) return false;
            InventoryUIFocusContext context = contexts.Find(value => value != null && value.State == state);
            Selectable target = IsUsable(context?.FirstSelection)
                ? context.FirstSelection
                : FirstNavigable(context?.Root != null ? context.Root : gameObject);
            if (target == null) return false;
            EventSystem.current.SetSelectedGameObject(target.gameObject);
            return true;
        }

        private void SelectWithin(FocusFrame frame)
        {
            Selectable target = IsUsable(frame.FirstSelection)
                ? frame.FirstSelection
                : FirstNavigable(frame.Root != null ? frame.Root : gameObject);
            if (target != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        // First active, interactable, navigable child — skipping backdrops (a backdrop is a full-screen click
        // catcher whose navigation is None, so it can be clicked but never becomes the selected control).
        private static Selectable FirstNavigable(GameObject root)
        {
            if (root == null) return null;
            Selectable[] candidates = root.GetComponentsInChildren<Selectable>(false);
            return Array.Find(candidates, IsSelectableTarget);
        }

        private static bool IsUsable(Selectable selectable)
        {
            return selectable != null && selectable.IsActive() && selectable.IsInteractable() &&
                selectable.navigation.mode != Navigation.Mode.None;
        }

        private static bool IsSelectableTarget(Selectable selectable)
        {
            return IsUsable(selectable);
        }

        private static bool IsSelectableTarget(GameObject go)
        {
            Selectable selectable = go != null ? go.GetComponent<Selectable>() : null;
            return IsUsable(selectable);
        }

        private void HandleStateChanged(InventoryUIScreenState previous, InventoryUIScreenState current)
        {
            if (current == InventoryUIScreenState.NothingOpen) return;
            RestoreFocus(current);
        }

        private void HandleDeviceChanged(InventoryInputDeviceMode mode)
        {
            if (mode != InventoryInputDeviceMode.Gamepad || stateCoordinator == null) return;
            // Picking up a controller keeps a valid selection (the press that switched devices is often the one acting
            // on it); focus is only restored when nothing usable is selected in the active context.
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Selectable current = selected != null && selected.activeInHierarchy ? selected.GetComponent<Selectable>() : null;
            GameObject root = focusStack.Count > 0 ? focusStack[focusStack.Count - 1].Root : null;
            if (IsUsable(current) && (root == null || selected.transform.IsChildOf(root.transform))) return;
            RestoreFocus(stateCoordinator.CurrentState);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryUIStateCoordinator coordinator, InventoryInputRouter router,
            params InventoryUIFocusContext[] focusContexts)
        {
            stateCoordinator = coordinator;
            input = router;
            contexts = focusContexts != null
                ? new List<InventoryUIFocusContext>(focusContexts)
                : new List<InventoryUIFocusContext>();
        }
#endif
    }
}
