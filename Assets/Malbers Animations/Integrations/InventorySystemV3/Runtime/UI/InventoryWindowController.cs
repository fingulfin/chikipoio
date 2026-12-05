using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryWindowController : MonoBehaviour
    {
        [SerializeField] private GameObject inventoryWindow;
        [SerializeField] private Button closeButton;
        [SerializeField] private InventoryTabController tabs;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryFeatureShowcaseController featureShowcase;
        [Tooltip("Optional crafting station window. It gets first refusal on Cancel while it is open.")]
        [SerializeField] private InventoryStationWindowController stationWindow;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryUIFocusController focusController;
        [SerializeField] private InventoryUINavigationGroup itemActions;
        [Tooltip("Screens layered over this window (loadout, controls). They get each command first while open.")]
        [SerializeField] private System.Collections.Generic.List<MonoBehaviour> layers = new System.Collections.Generic.List<MonoBehaviour>();

        /// <summary>True while a layer (loadout, controls) is open over the window.</summary>
        public bool LayerOpen
        {
            get
            {
                if (layers == null) return false;
                foreach (MonoBehaviour behaviour in layers)
                    if (behaviour is IInventoryWindowLayer layer && layer.IsOpen) return true;
                return false;
            }
        }
        [SerializeField] private bool openOnStart = true;
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        private bool isOpen;
        private bool interactionEnabled = true;
        private InventoryUIStateCoordinator uiState;
        private InventorySortDropdownController sortDropdown;
        private bool itemActionsFocused;
        private InventoryUpgradePopupPresenter upgradePopup;

        public bool IsOpen => isOpen;
        public bool ItemActionsFocused => itemActionsFocused;

        private void OnEnable()
        {
            uiState = GetComponent<InventoryUIStateCoordinator>();
            if (sortDropdown == null) sortDropdown = GetComponentInChildren<InventorySortDropdownController>(true);
            if (input == null) input = GetComponent<InventoryInputRouter>();
            if (focusController == null) focusController = GetComponent<InventoryUIFocusController>();
            if (itemActions == null) itemActions = FindItemActions();
            if (input != null)
            {
                input.CommandPerformed += HandleCommand;
                input.HotbarSlotPerformed += HandleHotbarSlot;
            }
            if (uiState != null) uiState.CloseRequested += CloseAllScreens;
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
        }

        private void Start()
        {
            SetOpen(openOnStart, false);
        }

        private void OnDisable()
        {
            ExitItemActions();
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
            }
            if (input != null)
            {
                input.CommandPerformed -= HandleCommand;
                input.HotbarSlotPerformed -= HandleHotbarSlot;
            }
            if (uiState != null) uiState.CloseRequested -= CloseAllScreens;
        }

        public void Open()
        {
            if (!interactionEnabled || !CanOpen()) return;
            SetOpen(true, true);
        }

        public void Close()
        {
            SetOpen(false, true);
        }

        public void Toggle()
        {
            if (!interactionEnabled || (!isOpen && !CanOpen())) return;
            SetOpen(!isOpen, true);
        }

        private bool CanOpen() => uiState == null || uiState.CanOpen(InventoryUIScreenState.Inventory);

        /// <summary>Closes the station window, any feature screen and the inventory window (used before a scene change).</summary>
        public void CloseEverything() => CloseAllScreens();

        /// <summary>Closes the station window, any feature screen, and the inventory window.</summary>
        private void CloseAllScreens()
        {
            if (stationWindow != null && stationWindow.IsOpen) stationWindow.Close();
            if (isOpen) Close();
            else featureShowcase?.CloseFeatures();
        }

        public void SetInteractionEnabled(bool value)
        {
            interactionEnabled = value;
            if (!value && isOpen) Close();
        }

        public void SetOpen(bool open, bool notify)
        {
            // Always drop any item-action focus context first. When closing, focus is handed back to the main grid
            // BEFORE the window is torn down so the next open can never reopen trapped on the action buttons.
            ExitItemActions();
            if (!open && layers != null)
            {
                foreach (MonoBehaviour behaviour in layers)
                    if (behaviour is InventoryLoadoutScreen loadoutLayer && loadoutLayer.IsOpen) loadoutLayer.Close();
                    else if (behaviour is IInventoryWindowLayer layer && layer.IsOpen) layer.HandleCommand(InventoryInputCommand.Cancel);
            }
            if (!open)
            {
                InventoryV3Controller grid = GetComponent<InventoryV3Controller>();
                grid?.CancelGamepadCarry(); // never leave a carry (and its ghost) dangling past a close
                if (grid != null && grid.ActivePick != null) grid.CancelPick(); // closing while choosing keeps the scroll
                grid?.FocusGrid();
            }
            isOpen = open;
            if (uiState != null)
            {
                if (open) uiState.ForceState(InventoryUIScreenState.Inventory);
                else if (uiState.CurrentState == InventoryUIScreenState.Inventory) uiState.CloseCurrent();
            }
            if (inventoryWindow != null)
            {
                inventoryWindow.SetActive(open);
            }

            // Opening always starts on the main grid (never the action buttons carried over from a prior session).
            if (open) GetComponent<InventoryV3Controller>()?.FocusGrid();

            if (!open)
            {
                featureShowcase?.CloseFeatures();
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }

            if (notify)
            {
                if (open) onOpened.Invoke();
                else onClosed.Invoke();
            }
        }

        private void HandleCommand(InventoryInputCommand command)
        {
            // The Controls screen opened on its own owns every command until it closes (its host handles them).
            if (uiState != null && uiState.CurrentState == InventoryUIScreenState.Controls) return;
            // An upgrade popup owns every command while it shows (it closes itself on Submit and Cancel).
            if (upgradePopup == null) upgradePopup = GetComponent<InventoryUpgradePopupPresenter>();
            if (upgradePopup != null && upgradePopup.OwnsInput) return;
            if (command == InventoryInputCommand.ToggleInventory)
            {
                if (interactionEnabled) Toggle();
                return;
            }

            // Pick mode ("Choose an item" for a scroll): Back cancels it and keeps the scroll; carrying and quick transfer are off.
            InventoryV3Controller picking = isOpen ? GetComponent<InventoryV3Controller>() : null;
            if (picking != null && picking.ActivePick != null)
            {
                if (command == InventoryInputCommand.Cancel) { picking.CancelPick(); return; }
                if (command == InventoryInputCommand.QuickTransfer || command == InventoryInputCommand.FocusActions) return;
            }

            if (isOpen && layers != null)
            {
                foreach (MonoBehaviour behaviour in layers)
                    if (behaviour is IInventoryWindowLayer layer && layer.IsOpen && layer.HandleCommand(command)) return;
            }

            // Production UI feature screens (chest, vendor, ...) take their own commands before the shared routing.
            if (featureShowcase != null && featureShowcase.HandleScreenCommand(command)) return;

            if (command == InventoryInputCommand.Cancel && uiState != null && uiState.CurrentState != InventoryUIScreenState.NothingOpen)
            {
                // A controller carry in progress is cancelled by B WITHOUT also closing the screen on the same press.
                InventoryV3Controller carryInventory = GetComponent<InventoryV3Controller>();
                bool wasCarrying = (carryInventory != null && carryInventory.CarriedItem != null) ||
                    (loadout != null && loadout.IsCarrying);
                loadout?.CancelGamepadCarry(); // clears both the grid and hotbar carry
                if (wasCarrying) return;

                // Back out exactly one layer: a transient sub-overlay (the Sort dropdown) first, then the screen.
                if (sortDropdown != null && sortDropdown.IsOpen)
                {
                    sortDropdown.Close();
                    return;
                }
                if (itemActionsFocused)
                {
                    ExitItemActions();
                    return;
                }
                // A modal (the New item popup) sits over everything, including the station: it closes first.
                if (uiState.CurrentState == InventoryUIScreenState.Modal)
                {
                    GetComponent<InventoryNotificationPresenter>()?.CloseFirstTime();
                    return;
                }
                // A peripheral feature is a controller layer even when it deliberately shares the Inventory
                // screen state (notably Sort / Stack Split). Give it first refusal so B closes exactly one layer.
                if (stationWindow != null && stationWindow.IsOpen)
                {
                    stationWindow.StepBack();
                    return;
                }
                if (featureShowcase != null && featureShowcase.TryStepBack())
                {
                    return;
                }
                if (uiState.CurrentState == InventoryUIScreenState.Modal)
                    GetComponent<InventoryNotificationPresenter>()?.CloseFirstTime();
                else if (uiState.CurrentState == InventoryUIScreenState.Inventory)
                    Close();
                else if (uiState.CurrentState != InventoryUIScreenState.Locked)
                {
                    featureShowcase?.CloseFeatures();
                }
                return;
            }

            if (command == InventoryInputCommand.QuickTransfer && uiState != null && uiState.CurrentState == InventoryUIScreenState.Chest)
            {
                loadout?.CancelGamepadCarry();
                // Act on the visibly focused storage row: deposit a focused player row, withdraw a focused chest row.
                // Only fall back to the main-inventory selection when focus is not on a storage row.
                GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                InventoryChestSlotDragHandler focusedRow = focused != null
                    ? focused.GetComponent<InventoryChestSlotDragHandler>()
                    : null;
                if (focusedRow != null) focusedRow.QuickTransfer();
                else GetComponent<InventoryV3Controller>()?.QuickTransferSelected();
                return;
            }

            // LT/RT page the Sell screen even though it runs as a peripheral overlay (the inventory window itself is
            // not "open"). Handled before the isOpen gate so triggers reach the sell list.
            if ((command == InventoryInputCommand.PreviousPage || command == InventoryInputCommand.NextPage) &&
                uiState != null && uiState.CurrentState == InventoryUIScreenState.Shop)
            {
                featureShowcase?.PageActiveFeature(command == InventoryInputCommand.PreviousPage ? -1 : 1);
                return;
            }

            if (!isOpen)
            {
                if (command == InventoryInputCommand.PreviousHotbar) CycleHotbar(-1);
                else if (command == InventoryInputCommand.NextHotbar) CycleHotbar(1);
                return;
            }
            switch (command)
            {
                case InventoryInputCommand.QuickTransfer:
                    loadout?.CancelGamepadCarry();
                    GetComponent<InventoryV3Controller>()?.QuickTransferSelected();
                    break;
                case InventoryInputCommand.PreviousTab:
                    // Category shoulder buttons only act while the main Inventory grid owns the screen, never behind
                    // a layered peripheral overlay (chest, shop, cooking, loot).
                    if (uiState == null || uiState.CurrentState == InventoryUIScreenState.Inventory)
                        tabs?.SelectPreviousTab();
                    break;
                case InventoryInputCommand.NextTab:
                    if (uiState == null || uiState.CurrentState == InventoryUIScreenState.Inventory)
                        tabs?.SelectNextTab();
                    break;
                case InventoryInputCommand.PreviousPage:
                    // Triggers page the main inventory grid, but only while it owns the screen (a layered chest/shop
                    // overlay drives its own pager).
                    if (uiState == null || uiState.CurrentState == InventoryUIScreenState.Inventory)
                        GetComponent<InventoryV3Controller>()?.PreviousPage();
                    break;
                case InventoryInputCommand.NextPage:
                    if (uiState == null || uiState.CurrentState == InventoryUIScreenState.Inventory)
                        GetComponent<InventoryV3Controller>()?.NextPage();
                    break;
                case InventoryInputCommand.PreviousHotbar:
                    // D-pad is owned by uGUI navigation while an Inventory V3 screen is open. The same physical
                    // control also feeds HotbarCycle for gameplay, so consuming it here would both move focus and
                    // activate/cycle the hotbar on one press. Gameplay cycling remains handled by the !isOpen path.
                    break;
                case InventoryInputCommand.NextHotbar:
                    break;
                case InventoryInputCommand.FocusActions:
                    FocusItemActions();
                    break;
            }
        }

        // Moves controller/keyboard focus onto the first available Item Details action (Equip/Use/Drop/...), so a
        // selected item's actions are reachable directly instead of only from the bag grid's right edge. Only acts
        // while the main inventory grid owns the screen; a peripheral overlay keeps its own focus.
        private void FocusItemActions()
        {
            if (uiState != null && uiState.CurrentState != InventoryUIScreenState.Inventory) return;
            if (EventSystem.current == null || focusController == null) return;
            if (sortDropdown != null && sortDropdown.IsOpen) return;
            if (itemActionsFocused)
            {
                focusController.FocusInto(itemActions != null ? itemActions.gameObject : null);
                return;
            }
            if (focusController.HasOverlayContext) return;

            if (itemActions == null) itemActions = FindItemActions();
            if (itemActions == null) return;
            itemActions.Rebuild();
            Selectable first = null;
            foreach (Selectable selectable in itemActions.Items)
            {
                if (selectable == null || !selectable.IsActive() || !selectable.IsInteractable() ||
                    selectable.navigation.mode == Navigation.Mode.None) continue;
                first = selectable;
                break;
            }
            if (first == null) return;

            focusController.PushContext(itemActions.gameObject, first, true);
            itemActionsFocused = true;
        }

        /// <summary>Completes or cancels the active item-action choice and restores the slot that opened it.</summary>
        public void ExitItemActions()
        {
            if (!itemActionsFocused) return;
            // A pointer can open Sort even though controller navigation is trapped. Close that newer context first
            // so the action frame remains the one PopContext removes.
            if (sortDropdown != null && sortDropdown.IsOpen) sortDropdown.Close();
            itemActionsFocused = false;
            focusController?.PopContext();
        }

        private InventoryUINavigationGroup FindItemActions()
        {
            Transform actions = transform.Find("Inventory Window/Item Details Panel/Primary Action Grid");
            return actions != null ? actions.GetComponent<InventoryUINavigationGroup>() : null;
        }

        private void HandleHotbarSlot(int index) => loadout?.ActivateHotbarSlot(index);

        private void CycleHotbar(int direction)
        {
            if (loadout?.Hotbar == null || loadout.Hotbar.Capacity <= 0) return;
            int capacity = loadout.Hotbar.Capacity;
            int next = (loadout.Hotbar.ActiveIndex + direction + capacity) % capacity;
            loadout.ActivateHotbarSlot(next);
        }

#if UNITY_EDITOR
        public void EditorSetLayers(System.Collections.Generic.IEnumerable<MonoBehaviour> windowLayers) =>
            layers = new System.Collections.Generic.List<MonoBehaviour>(windowLayers);

        public void EditorSetOpenOnStart(bool value)
        {
            openOnStart = value;
        }

        public void EditorConfigure(
            GameObject window,
            Button close,
            InventoryTabController tabController,
            InventoryLoadoutController loadoutController,
            InventoryFeatureShowcaseController showcase)
        {
            inventoryWindow = window;
            closeButton = close;
            tabs = tabController;
            loadout = loadoutController;
            featureShowcase = showcase;
        }

        public void EditorConfigureActionFocus(InventoryUIFocusController controller,
            InventoryUINavigationGroup actions)
        {
            focusController = controller;
            itemActions = actions;
        }
#endif
    }
}
