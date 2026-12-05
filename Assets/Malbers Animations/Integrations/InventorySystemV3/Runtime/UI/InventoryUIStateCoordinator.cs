using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryUIScreenState
    {
        NothingOpen,
        Inventory,
        Chest,
        Shop,
        Cooking,
        Loot,
        Dialogue,
        Modal,
        Locked,
        // Appended: enum values are serialized as integers in scenes and prefabs, so never reorder.
        /// <summary>A crafting station window. The legacy <see cref="Cooking"/> screen counts as the same screen.</summary>
        Station,
        /// <summary>The Controls screen, opened on its own (from gameplay or a game's menu) rather than inside the inventory.</summary>
        Controls
    }

    [Serializable]
    public sealed class InventoryUIScreenStateEvent : UnityEvent<InventoryUIScreenState>
    {
    }

    [DisallowMultipleComponent]
    public sealed class InventoryUIStateCoordinator : MonoBehaviour
    {
        [SerializeField] private Behaviour[] disableWhileScreenOpen;
        [SerializeField] private bool manageCursor = true;
        [SerializeField] private InventoryUIScreenStateEvent onStateChanged = new InventoryUIScreenStateEvent();

        private readonly List<IInventoryScreenGate> gates = new List<IInventoryScreenGate>();
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        public InventoryUIScreenState CurrentState { get; private set; }
        public bool BlocksGameplay => CurrentState != InventoryUIScreenState.NothingOpen;
        /// <summary>True for the station window and for the legacy cooking screen, which stations replace.</summary>
        public bool IsStationScreen => IsStation(CurrentState);
        /// <summary>Cooking is an alias of Station: both are a crafting screen.</summary>
        public static bool IsStation(InventoryUIScreenState state) =>
            state == InventoryUIScreenState.Station || state == InventoryUIScreenState.Cooking;

        public event Action<InventoryUIScreenState, InventoryUIScreenState> Changed;
        /// <summary>Raised by <see cref="RequestCloseAll"/>. Screen owners close themselves in response.</summary>
        public event Action CloseRequested;

        /// <summary>
        /// Raised when a screen state wakes. Optional integrations (QuestForge's screen bridge) attach themselves here at
        /// runtime, so they never have to be saved into scenes or prefabs that ship to projects without them.
        /// </summary>
        public static event Action<InventoryUIStateCoordinator> Awoken;

        private void Awake() => Awoken?.Invoke(this);

        public void RegisterGate(IInventoryScreenGate gate)
        {
            if (gate != null && !gates.Contains(gate)) gates.Add(gate);
        }

        public void UnregisterGate(IInventoryScreenGate gate) => gates.Remove(gate);

        /// <summary>
        /// True while a registered system blocks gameplay with a screen of its own. Closing the inventory then hands the
        /// cursor and character lock over to that system instead of restoring them.
        /// </summary>
        public bool IsGameplayHeldElsewhere
        {
            get
            {
                foreach (IInventoryScreenGate gate in gates)
                {
                    if (gate != null && gate.HoldsGameplay) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Whether a screen may open now. Opening from gameplay asks every registered gate; moving between screens that
        /// are already open does not, and nothing opens while the UI is locked.
        /// </summary>
        public bool CanOpen(InventoryUIScreenState state)
        {
            if (state == InventoryUIScreenState.NothingOpen) return true;
            if (CurrentState == InventoryUIScreenState.Locked) return false;
            if (CurrentState != InventoryUIScreenState.NothingOpen) return true;
            foreach (IInventoryScreenGate gate in gates)
            {
                if (gate != null && !gate.AllowsOpening(state)) return false;
            }

            return true;
        }

        /// <summary>
        /// Asks every open screen to close (used when another UI system takes over). Returns true when nothing is open
        /// afterwards. A locked UI stays locked.
        /// </summary>
        public bool RequestCloseAll()
        {
            if (CurrentState == InventoryUIScreenState.Locked) return false;
            if (CurrentState != InventoryUIScreenState.NothingOpen) CloseRequested?.Invoke();
            return CurrentState == InventoryUIScreenState.NothingOpen;
        }

        public bool TryOpen(InventoryUIScreenState state)
        {
            if (state == InventoryUIScreenState.NothingOpen)
            {
                return CloseCurrent();
            }

            if (CurrentState == InventoryUIScreenState.Locked ||
                (CurrentState != InventoryUIScreenState.NothingOpen && CurrentState != InventoryUIScreenState.Inventory))
            {
                return false;
            }

            if (!CanOpen(state)) return false;
            SetState(state);
            return true;
        }

        public bool CloseCurrent()
        {
            if (CurrentState == InventoryUIScreenState.Locked)
            {
                return false;
            }

            SetState(InventoryUIScreenState.NothingOpen);
            return true;
        }

        public void Lock()
        {
            SetState(InventoryUIScreenState.Locked);
        }

        public void Unlock()
        {
            SetState(InventoryUIScreenState.NothingOpen);
        }

        public void ForceState(InventoryUIScreenState state)
        {
            SetState(state);
        }

        private void SetState(InventoryUIScreenState state)
        {
            if (CurrentState == state) return;
            InventoryUIScreenState previous = CurrentState;
            CurrentState = state;
            bool blocked = BlocksGameplay;
            if (disableWhileScreenOpen != null)
            {
                foreach (Behaviour behaviour in disableWhileScreenOpen)
                {
                    if (behaviour != null) behaviour.enabled = !blocked;
                }
            }

            if (manageCursor)
            {
                if (blocked && previous == InventoryUIScreenState.NothingOpen)
                {
                    previousCursorLock = Cursor.lockState;
                    previousCursorVisible = Cursor.visible;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else if (!blocked && !IsGameplayHeldElsewhere)
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = previousCursorVisible;
                }
            }

            Changed?.Invoke(previous, state);
            onStateChanged.Invoke(state);
        }

#if UNITY_EDITOR
        public void EditorConfigure(Behaviour[] gameplayBehaviours, bool controlCursor)
        {
            disableWhileScreenOpen = gameplayBehaviours;
            manageCursor = controlCursor;
        }
#endif
    }
}
