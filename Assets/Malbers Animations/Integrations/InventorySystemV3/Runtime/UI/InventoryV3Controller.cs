using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventorySeedEntry
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        public InventoryItemDefinition Item => item;
        public int Quantity => Mathf.Max(1, quantity);

        public InventorySeedEntry()
        {
        }

        public InventorySeedEntry(InventoryItemDefinition definition, int amount)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
        }
    }

    [Serializable]
    public sealed class InventoryItemEvent : UnityEvent<InventoryItemDefinition>
    {
    }

    [DisallowMultipleComponent]
    public sealed class InventoryV3Controller : MonoBehaviour, IInventoryThemeScreen
    {
        [Header("Data")]
        [SerializeField] private string containerId = "inventory-v3-demo";
        [InventoryShowIf(nameof(capacityProfile), InventoryShowWhen.NotSet)]
        [SerializeField, Min(1)] private int capacity = 20;
        [SerializeField] private InventoryCapacityProfile capacityProfile;
        [SerializeField] private InventoryItemCatalog itemCatalog;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private List<InventorySeedEntry> initialItems = new List<InventorySeedEntry>();

        [Header("Persistence")]
        [SerializeField] private bool loadExistingSaveOnStart = true;
        [SerializeField] private bool autoSave = true;
        [SerializeField] private string saveFileName = "inventory-v3-demo.json";

        [Header("Grid")]
        [SerializeField] private InventorySlotView[] slotViews;
        [Tooltip("On: this controller fills the original details panel. Off: a production UI screen draws details from Refreshed.")]
        [SerializeField] private bool legacyDetails = true;
        [SerializeField] private Button previousPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private Text pageLabelText;

        [Header("Details")]
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Image previewIcon;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text detailsLabelText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text itemNameText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text subtitleText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text itemTypeText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text descriptionText;
        [Tooltip("Optional. Outline effect on the Item Preview frame. Its effect colour is tinted to the selected item's rarity colour (neutral default when empty).")]
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Outline itemPreviewOutline;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text statsText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text capacityText;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Text carryWeightText;

        [Header("Actions")]
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Button useButton;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Button dropButton;
        [InventoryShowIf(nameof(legacyDetails))]
        [SerializeField] private Button sortButton;

        [Header("Events")]
        [SerializeField] private InventoryItemEvent onItemUsed = new InventoryItemEvent();
        [SerializeField] private InventoryItemEvent onItemDropped = new InventoryItemEvent();
        [SerializeField] private InventoryItemEvent onItemDeleted = new InventoryItemEvent();
        [SerializeField] private InventoryItemEvent onItemBroken = new InventoryItemEvent();

        private InventoryContainer container;
        private InventorySaveService saveService;
        private InventoryActionRunner actionRunner;
        private InventoryWorldDropService worldDropService;
        private InventoryChestCoordinator chestCoordinator;
        private int[] visibleSlotIndices;
        private readonly List<int> categorySlotIndices = new List<int>();
        private InventoryPageModel pageModel;
        private InventoryCapacityRules capacityRules;
        private int selectedIndex = -1;
        private int hoveredVisibleIndex = -1;
        private int dragSourceIndex = -1;
        private int gamepadCarrySourceIndex = -1;
        private InventoryDragGhost carryGhost;
        private bool carryGhostResolved;
        private InventoryTabCategory activeTab;
        private bool suppressAutoSave;
        private bool started;
        private System.Func<string, bool> equippedResolver;
        private System.Func<string, int> equippedCountResolver;
        private System.Func<string, bool> equippedInstanceResolver;

        public event Action<int> SelectionChanged;
        public event Action<InventoryTabCategory> ActiveTabChanged;
        public event Action<InventoryItemDefinition, int> ItemAdded;

        /// <summary>
        /// Every change to the bag, whatever caused it: an item arrived (Quantity above 0) or left, with the reason set by
        /// the operation (<see cref="InventoryChangeReasons"/>). Moves, splits and sorting inside the bag are not changes.
        /// </summary>
        public event Action<InventoryItemChange> ItemsChanged;

        // What the bag held after the last change, to work out what each change added or removed.
        private readonly Dictionary<string, int> trackedTotals = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> trackedInstances = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, InventoryItemDefinition> trackedDefinitions = new Dictionary<string, InventoryItemDefinition>(StringComparer.Ordinal);
        public event Action<InventoryItemDefinition> ItemBroken;
        /// <summary>Raised after the grid is redrawn, so screens can redraw details, counts, and actions.</summary>
        public event Action Refreshed;

        public InventoryContainer Container => container;
        /// <summary>
        /// Where this player's upgrade results go (enhance, enchant, socket). The upgrade popup shows what is published here;
        /// publish your own upgrades with <see cref="InventoryUpgradeReportBuilder"/>.
        /// </summary>
        public InventoryUpgradeFeed UpgradeFeed => upgradeFeed ?? (upgradeFeed = new InventoryUpgradeFeed(this));
        private InventoryUpgradeFeed upgradeFeed;
        public int SelectedIndex => selectedIndex;
        public InventorySlotState SelectedSlot => GetSelectedSlot();
        public InventoryItemDefinition SelectedItem => GetSelectedSlot()?.Definition;
        public InventoryItemDefinition DraggedItem => dragSourceIndex >= 0 ? container?.GetSlot(dragSourceIndex)?.Definition : null;
        public InventoryItemDefinition CarriedItem => gamepadCarrySourceIndex >= 0
            ? container?.GetSlot(gamepadCarrySourceIndex)?.Definition
            : null;
        public InventoryItemCatalog Catalog => itemCatalog;
        public InventoryCapacityProfile CapacityProfile => capacityProfile;
        public InventoryUITheme Theme => theme;
        public string SavePath => saveService?.SavePath;
        public InventoryTabCategory ActiveTab => activeTab;
        public bool HasVisibleSlotHover => hoveredVisibleIndex >= 0;
        public int PageIndex => pageModel != null ? pageModel.PageIndex : 0;
        public int PageCount => pageModel != null ? Math.Max(1, pageModel.PageCount) : 1;
        public float CarryWeight => container != null ? CalculateWeight() : 0f;
        /// <summary>The capacity profile's carry limit in kilograms; 0 means no limit.</summary>
        public float MaxCarryWeight => capacityProfile != null && capacityProfile.MaxCarryWeight > 0f
            ? (capacityProfile.MaxCarryWeight + (container != null ? container.CarryWeightBonus : 0f)) * CarryWeightScale
            : 0f;

        /// <summary>Slots added by backpack upgrades (saved with the bag).</summary>
        public int BonusSlots => container != null ? container.ExtraSlots : 0;
        /// <summary>Kilograms added to the carry limit by backpack upgrades (saved with the bag).</summary>
        public float BonusCarryWeight => container != null ? container.CarryWeightBonus : 0f;
        /// <summary>The most extra slots upgrades may add (the capacity profile's Max Extra Slots); 0 means no cap.</summary>
        public int MaxExtraSlots => capacityProfile != null ? capacityProfile.MaxExtraSlots : 0;
        /// <summary>True when the profile sets a carry limit (so extra kilograms mean something).</summary>
        public bool HasCarryLimit => capacityProfile != null && capacityProfile.MaxCarryWeight > 0f;

        /// <summary>
        /// Makes the bag bigger for good (a backpack upgrade): extra slots at the end and extra kilograms on the carry limit.
        /// Saved with the bag. Returns false when the profile's cap on extra slots would be passed.
        /// </summary>
        public bool GrowBag(int extraSlots, float extraCarryWeight)
        {
            if (container == null || extraSlots < 0 || extraCarryWeight < 0f) return false;
            if (extraSlots > 0 && MaxExtraSlots > 0 && BonusSlots + extraSlots > MaxExtraSlots) return false;
            if (extraSlots > 0) container.Grow(extraSlots);
            if (extraCarryWeight > 0f)
            {
                container.CarryWeightBonus += extraCarryWeight;
                CarryLimitChanged?.Invoke();
            }
            RefreshAll();
            return true;
        }

        /// <summary>The player's status effects' change to the carry limit (1 is normal).</summary>
        public float CarryWeightScale
        {
            get
            {
                InventoryStatusReceiver status = InventoryStatusReceiver.ForInventory(this);
                return status != null ? status.Totals.CarryWeightMultiplier : 1f;
            }
        }

        /// <summary>Raised when the carry limit changes (for example when an Overburdened effect starts or ends).</summary>
        public event Action CarryLimitChanged;

        /// <summary>Applies the player's status effects to this inventory's rules. The status receiver calls it.</summary>
        public void RefreshStatusRules()
        {
            if (container == null) return;
            float scale = CarryWeightScale;
            if (Mathf.Approximately(container.CarryWeightScale, scale)) return;
            container.CarryWeightScale = scale;
            CarryLimitChanged?.Invoke();
        }
        /// <summary>True when a carry limit is set and the bag weighs more than it.</summary>
        public bool IsOverweight => MaxCarryWeight > 0f && CarryWeight > MaxCarryWeight + 0.0001f;
        /// <summary>Kilograms that can still be carried before the limit; infinity when there is no limit.</summary>
        public float RemainingCarryWeight => MaxCarryWeight > 0f ? Mathf.Max(0f, MaxCarryWeight - CarryWeight) : float.PositiveInfinity;
        /// <summary>True when the capacity profile refuses items over the limit (Over Limit: Block).</summary>
        public bool BlocksOverWeight => capacityProfile != null && capacityProfile.OverLimit == InventoryOverLimitMode.Block && MaxCarryWeight > 0f;

        /// <summary>False when adding <paramref name="extraWeight"/> kilograms would be refused for being too heavy.</summary>
        public bool CanCarry(float extraWeight) => !BlocksOverWeight || extraWeight <= RemainingCarryWeight + 0.0001f;

        /// <summary>Number of occupied stacks a category tab shows.</summary>
        public int CountStacksInTab(InventoryTabCategory tab)
        {
            if (container == null) return 0;
            int count = 0;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && InventoryTabCategoryRules.Contains(tab, slot.Definition)) count++;
            }
            return count;
        }

        private void Awake()
        {
            InventoryMotion.ActiveTheme = theme;
            if (!ValidateConfiguration())
            {
                enabled = false;
                return;
            }

            capacityRules = capacityProfile != null
                ? capacityProfile.CreateRules()
                : new InventoryCapacityRules(capacity);
            container = new InventoryContainer(capacityRules);
            // Tooltips need nothing wired: a canvas built before they existed gets its presenter here.
            if (GetComponent<InventoryTooltipPresenter>() == null && GetComponent<Canvas>() != null)
                gameObject.AddComponent<InventoryTooltipPresenter>();
            // So do upgrade popups.
            if (GetComponent<InventoryUpgradePopupPresenter>() == null && GetComponent<Canvas>() != null)
                gameObject.AddComponent<InventoryUpgradePopupPresenter>();
            // Tracked for the whole lifetime, even while the screens are hidden.
            container.Changed += TrackChanges;
            actionRunner = GetComponent<InventoryActionRunner>();
            worldDropService = GetComponent<InventoryWorldDropService>();
            chestCoordinator = GetComponent<InventoryChestCoordinator>();
            visibleSlotIndices = new int[slotViews.Length];
            pageModel = new InventoryPageModel(slotViews.Length);
            saveService = new InventorySaveService(
                Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", saveFileName),
                containerId);

            for (int i = 0; i < slotViews.Length; i++)
            {
                slotViews[i].Initialize(this);
            }
        }

        private static readonly List<InventoryV3Controller> enabledControllers = new List<InventoryV3Controller>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEnabledControllers() => enabledControllers.Clear();

        /// <summary>
        /// The player's inventory: the first enabled one. Pickups in other scenes (for example a level loaded next to a
        /// bootstrap scene that holds the inventory) use it when they have no inventory assigned.
        /// </summary>
        public static InventoryV3Controller Player
        {
            get
            {
                for (int i = enabledControllers.Count - 1; i >= 0; i--)
                    if (enabledControllers[i] == null) enabledControllers.RemoveAt(i);
                return enabledControllers.Count > 0 ? enabledControllers[0] : null;
            }
        }

        private void OnEnable()
        {
            if (!enabledControllers.Contains(this)) enabledControllers.Add(this);
            if (container == null)
            {
                return;
            }

            container.Changed += HandleContainerChanged;
            if (useButton != null) useButton.onClick.AddListener(UseSelectedItem);
            if (dropButton != null) dropButton.onClick.AddListener(DropSelectedItem);
            if (previousPageButton != null) previousPageButton.onClick.AddListener(PreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.AddListener(NextPage);
            // Holding a dragged item over a page button turns the page.
            AttachDragPageFlip(previousPageButton, -1);
            AttachDragPageFlip(nextPageButton, 1);
        }

        private void Start()
        {
            bool coordinated = GetComponent<InventoryPersistenceCoordinator>() != null;
            suppressAutoSave = true;
            bool loaded = !coordinated && loadExistingSaveOnStart && LoadNow(logFailure: false);
            if (!loaded)
            {
                SeedInventory();
            }

            suppressAutoSave = false;
            started = true;
            SelectFirstOccupiedSlot();
            RefreshAll();
            FocusSelectedSlot();

            if (!coordinated && !loaded && autoSave)
            {
                SaveNow();
            }
        }

        private void OnDisable()
        {
            enabledControllers.Remove(this);
            if (container != null)
            {
                container.Changed -= HandleContainerChanged;
            }

            if (useButton != null) useButton.onClick.RemoveListener(UseSelectedItem);
            if (dropButton != null) dropButton.onClick.RemoveListener(DropSelectedItem);
            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(PreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(NextPage);
        }

        public InventoryOperationResult AddItem(InventoryItemDefinition definition, int quantity)
        {
            InventoryOperationResult result = container != null
                ? container.Add(definition, quantity)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Inventory is not initialized.");
            if (result.Succeeded)
            {
                ItemAdded?.Invoke(definition, result.QuantityChanged);
            }
            return result;
        }

        public InventoryOperationResult AddItem(string itemId, int quantity)
        {
            return itemCatalog != null && itemCatalog.TryGet(itemId, out InventoryItemDefinition definition)
                ? AddItem(definition, quantity)
                : InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, $"Unknown item ID '{itemId}'.");
        }

        /// <summary>
        /// Adds an <b>existing</b> physical item, preserving its identity, durability and acquisition order.
        /// Used by world re-pickup and other ownership transfers so a dropped-then-collected unique item keeps its
        /// instance id and damage instead of being reset by definition-only <see cref="AddItem"/>.
        /// </summary>
        public InventoryOperationResult AddExistingItem(InventoryItemState state)
        {
            if (container == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Inventory is not initialized.");
            }

            InventoryOperationResult result = container.TryInsertExisting(state, out _);
            if (result.Succeeded)
            {
                ItemAdded?.Invoke(state.Definition, result.QuantityChanged);
            }

            return result;
        }

        public InventoryOperationResult RemoveItem(InventoryItemDefinition definition, int quantity) =>
            container != null
                ? container.Remove(definition, quantity)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Inventory is not initialized.");

        public InventoryOperationResult RemoveItem(string itemId, int quantity) => container != null
            ? container.Remove(itemId, quantity)
            : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Inventory is not initialized.");

        public InventoryOperationResult RemoveItemByDisplayName(string displayName, int quantity) => container != null
            ? container.RemoveByDisplayName(displayName, quantity)
            : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Inventory is not initialized.");

        public int ClearActiveCategory()
        {
            int removed = container?.ClearWhere(definition => InventoryTabCategoryRules.Contains(activeTab, definition)) ?? 0;
            KeepSelectionValid();
            return removed;
        }

        public void ClearAllItems()
        {
            container?.Clear();
            KeepSelectionValid();
        }

        public void SetSlotRearrangementLocked(bool locked)
        {
            container?.SetSlotRearrangementLocked(locked);
            CancelGamepadCarry();
            dragSourceIndex = -1;
        }

        public void SetInventoryInteractionEnabled(bool value)
        {
            GetComponent<InventoryWindowController>()?.SetInteractionEnabled(value);
        }

        public void SetActiveTab(InventoryTabCategory tab)
        {
            if (!Enum.IsDefined(typeof(InventoryTabCategory), tab))
            {
                return;
            }

            bool changed = activeTab != tab;
            activeTab = tab;
            pageModel?.SetPage(0);
            RebuildVisibleSlotMap();
            SelectFirstOccupiedSlot();
            RefreshAll();
            FocusSelectedSlot();
            if (changed)
            {
                ActiveTabChanged?.Invoke(activeTab);
            }
        }

        public InventorySlotView GetVisibleSlotView(int visibleIndex)
        {
            return slotViews != null && visibleIndex >= 0 && visibleIndex < slotViews.Length
                ? slotViews[visibleIndex]
                : null;
        }

        public int GetContainerIndexForVisibleSlot(int visibleIndex)
        {
            return visibleSlotIndices != null && visibleIndex >= 0 && visibleIndex < visibleSlotIndices.Length
                ? visibleSlotIndices[visibleIndex]
                : -1;
        }

        public void SelectVisibleSlot(int visibleIndex)
        {
            int containerIndex = GetContainerIndexForVisibleSlot(visibleIndex);
            if (containerIndex >= 0)
            {
                SelectSlot(containerIndex);
            }
        }

        public void SetVisibleSlotHovered(int visibleIndex, bool hovered)
        {
            if (slotViews == null || visibleIndex < 0 || visibleIndex >= slotViews.Length)
            {
                return;
            }

            if (hovered)
            {
                hoveredVisibleIndex = visibleIndex;
            }
            else if (hoveredVisibleIndex == visibleIndex)
            {
                hoveredVisibleIndex = -1;
            }

            bool hasHover = hoveredVisibleIndex >= 0;
            for (int i = 0; i < slotViews.Length; i++)
            {
                slotViews[i]?.SetPointerHover(i == hoveredVisibleIndex, hasHover);
            }
            // Pick mode says why a faded item can't be chosen when the pointer is over it.
            if (ActivePick != null) PickChanged?.Invoke();
        }

        public void ClearVisibleSlotHover()
        {
            hoveredVisibleIndex = -1;
            if (slotViews == null)
            {
                return;
            }

            for (int i = 0; i < slotViews.Length; i++)
            {
                slotViews[i]?.SetPointerHover(false, false);
            }
        }

        public void SubmitVisibleSlot(int visibleIndex)
        {
            int containerIndex = GetContainerIndexForVisibleSlot(visibleIndex);
            if (containerIndex < 0)
            {
                return;
            }

            // Pick mode: confirming on the chosen item upgrades it (no carrying).
            if (ActivePick != null)
            {
                if (containerIndex != selectedIndex) SelectSlot(containerIndex);
                else ConfirmPick();
                return;
            }

            if (gamepadCarrySourceIndex < 0)
            {
                SelectSlot(containerIndex);
                InventorySlotState slot = container.GetSlot(containerIndex);
                if (slot != null && !slot.IsEmpty)
                {
                    gamepadCarrySourceIndex = containerIndex;
                    UpdateCarryGhost(); // show the carry ghost immediately, even if selection did not change
                }
                return;
            }

            InventoryOperationResult result = container.Move(gamepadCarrySourceIndex, containerIndex);
            if (result.Succeeded) selectedIndex = containerIndex;
            gamepadCarrySourceIndex = -1;
            RefreshAll();
        }

        public void CancelGamepadCarry()
        {
            gamepadCarrySourceIndex = -1;
            RefreshAll();
        }

        public void SelectSlot(int index)
        {
            if (container == null || index < 0 || index >= container.Capacity || selectedIndex == index)
            {
                return;
            }

            selectedIndex = index;
            if (PickArmed) PickArmed = false; // a new choice needs its own confirmation
            SelectionChanged?.Invoke(selectedIndex);
            RefreshAll();
        }

        public bool TrySelectItem(string itemId)
        {
            if (container == null || string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && string.Equals(slot.Definition.ItemId, itemId, StringComparison.Ordinal))
                {
                    SetActiveTab(InventoryTabCategoryRules.FromItem(slot.Definition));
                    SelectSlot(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Selects one exact physical inventory item and reveals its category/page.</summary>
        public bool TrySelectInstance(string instanceId)
        {
            if (container == null || string.IsNullOrWhiteSpace(instanceId))
            {
                return false;
            }

            int index = container.FindByInstanceId(instanceId);
            InventorySlotState slot = container.GetSlot(index);
            if (slot == null || slot.IsEmpty)
            {
                return false;
            }

            SetActiveTab(InventoryTabCategoryRules.FromItem(slot.Definition));
            SelectSlot(index);
            return true;
        }

        public bool TryUseItem(string itemId) => UseItem(itemId, InventoryUseSource.Other).Used;

        /// <summary>Uses the first copy of an item (the hotbar's path). A refusal from anywhere but the bag is shown as a notification.</summary>
        public InventoryItemUseResult UseItem(string itemId, InventoryUseSource source)
        {
            if (!TrySelectItem(itemId))
                return new InventoryItemUseResult(InventoryItemUseStatus.Refused, "You don't have it.");
            return UseSelected(source);
        }

        public void BeginDrag(int sourceIndex)
        {
            InventorySlotState source = container?.GetSlot(sourceIndex);
            dragSourceIndex = source != null && !source.IsEmpty ? sourceIndex : -1;
        }

        public void BeginVisibleDrag(int visibleIndex)
        {
            BeginDrag(GetContainerIndexForVisibleSlot(visibleIndex));
        }

        public void DropOn(int destinationIndex)
        {
            if (container == null || dragSourceIndex < 0)
            {
                return;
            }

            InventoryOperationResult result = container.Move(dragSourceIndex, destinationIndex);
            if (result.Succeeded)
            {
                selectedIndex = destinationIndex;
            }
        }

        public void DropOnVisible(int visibleIndex)
        {
            DropOn(GetContainerIndexForVisibleSlot(visibleIndex));
        }

        public void EndDrag()
        {
            dragSourceIndex = -1;
            RefreshAll();
        }

        /// <summary>
        /// The drag ended outside the inventory: drops the dragged item into the world, exactly like the Drop button on
        /// that slot (its checks, Drop actions and unequip all apply). Gamepads use the Drop button instead.
        /// </summary>
        public void DropDraggedIntoWorld()
        {
            if (container == null || dragSourceIndex < 0) return;
            InventorySlotState source = container.GetSlot(dragSourceIndex);
            if (source == null || source.IsEmpty || !source.Definition.Droppable) return;
            selectedIndex = dragSourceIndex;
            DropSelectedItem();
        }

        public InventoryOperationResult QuickTransferSelected()
        {
            return chestCoordinator != null && selectedIndex >= 0
                ? chestCoordinator.QuickTransferPlayerSlot(selectedIndex)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No chest is open.");
        }

        public void UseSelectedItem() => UseSelected(InventoryUseSource.Bag);

        /// <summary>
        /// Uses the selected item: checks every Use action, runs them, then uses one up (unless an action replaced it or it
        /// is waiting for the player to choose a target). Never uses anything up when an action refuses.
        /// </summary>
        public InventoryItemUseResult UseSelected(InventoryUseSource source)
        {
            GetComponent<InventoryWindowController>()?.ExitItemActions();
            InventorySlotState slot = GetSelectedSlot();
            if (slot == null || slot.IsEmpty || !slot.Definition.Usable)
                return new InventoryItemUseResult(InventoryItemUseStatus.Refused, "It can't be used.");

            InventoryStatusReceiver status = InventoryStatusReceiver.ForInventory(this);
            if (status != null && status.IsItemUseBlocked(slot.Definition, out InventoryStatusEffectDefinition silence))
            {
                string blocker = InventoryLocalization.Format("inventory-v3.status.use-blocked.body", "{0} stops you using items.",
                    silence != null ? silence.DisplayName : InventoryLocalization.Get("inventory-v3.status.an-effect", "An effect"));
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                    InventoryLocalization.Get("inventory-v3.status.use-blocked.title", "Can't use items"), blocker);
                return new InventoryItemUseResult(InventoryItemUseStatus.Refused, blocker);
            }

            InventoryItemDefinition usedItem = slot.Definition;
            InventoryActionOutcome outcome = InventoryActionRunner.OutcomeFor(InventoryItemActionPhase.Use, usedItem, slot);
            if (actionRunner != null && !actionRunner.TryCanExecute(
                    InventoryItemActionPhase.Use, usedItem, slot, container, selectedIndex, outcome, out string reason))
            {
                Debug.LogWarning($"[Inventory V3] Cannot use {usedItem.DisplayName}: {reason}", this);
                // The bag already shows the reason on its Unavailable line; elsewhere (the hotbar) the player would see nothing.
                if (source != InventoryUseSource.Bag) NotifyRefused(usedItem, reason);
                UseRefused?.Invoke(usedItem, reason, source);
                return new InventoryItemUseResult(InventoryItemUseStatus.Refused, reason);
            }

            // An item that works on another item (a scroll, a whetstone) waits for the player's choice before anything runs:
            // a custom UI can take the request; otherwise the inventory window's own pick mode does.
            IInventoryTargetedAction targeted = FirstTargetedUseAction(usedItem);
            if (targeted != null)
            {
                var request = new InventoryTargetRequest(this, usedItem, slot.InstanceId, targeted, source);
                if (ChooseTargetRequested != null)
                {
                    ChooseTargetRequested(request);
                    return new InventoryItemUseResult(InventoryItemUseStatus.ChoosingTarget);
                }
                if (BeginPick(request)) return new InventoryItemUseResult(InventoryItemUseStatus.ChoosingTarget);
            }

            // Under the Use reason, so what the actions give shows in the use's one summary, not as a notice per item.
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Use))
                actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Use, usedItem, slot, container, selectedIndex, outcome);
            return FinishUse(usedItem, selectedIndex, outcome);
        }

        /// <summary>Uses one up (unless an action replaced it), tells listeners, and shows what the use gave.</summary>
        internal InventoryItemUseResult FinishUse(InventoryItemDefinition usedItem, int slotIndex, InventoryActionOutcome outcome)
        {
            InventoryOperationResult result;
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Use))
                result = usedItem.ConsumeOnUse && !outcome.ItemReplaced ? container.RemoveAt(slotIndex, 1) : InventoryOperationResult.Success(0);
            if (!result.Succeeded) return new InventoryItemUseResult(InventoryItemUseStatus.Refused, result.Message);
            onItemUsed.Invoke(usedItem);
            InventoryItemEvents.RaiseUsed(usedItem, actionRunner != null ? actionRunner.Actor : gameObject);
            PublishUpgrades(outcome);
            NotifyRewards(usedItem, outcome);
            KeepSelectionValid();
            RefreshAll();
            return new InventoryItemUseResult(InventoryItemUseStatus.Used);
        }

        // ----- Pick mode: a used item that works on another item the player chooses -----

        /// <summary>The slot of the item a pick-mode request is using, or -1 when it is gone.</summary>
        public int FindRequestSlot(InventoryTargetRequest request)
        {
            if (request == null || container == null) return -1;
            if (!string.IsNullOrEmpty(request.InstanceId)) return container.FindByInstanceId(request.InstanceId);
            return request.Item != null ? container.FindFirst(request.Item.ItemId) : -1;
        }

        private InventoryItemActionContext TargetContext(InventoryTargetRequest request, InventoryActionOutcome outcome)
        {
            int used = FindRequestSlot(request);
            InventorySlotState slot = used >= 0 ? container.GetSlot(used) : null;
            outcome ??= InventoryActionRunner.OutcomeFor(InventoryItemActionPhase.Use, request.Item, slot);
            return actionRunner != null
                ? actionRunner.ContextFor(request.Item, slot, container, used, outcome)
                : new InventoryItemActionContext(request.Item, slot, container, used, gameObject, null, InventoryActionServices.For(this, gameObject), outcome);
        }

        /// <summary>True when the slot can take what the request's item does; otherwise the reason (pick mode fades it).</summary>
        public bool IsValidTarget(InventoryTargetRequest request, int slotIndex, out string reason)
        {
            reason = string.Empty;
            InventorySlotState target = container != null ? container.GetSlot(slotIndex) : null;
            return request?.Action != null && request.Action.IsValidTarget(TargetContext(request, null), target, out reason);
        }

        /// <summary>What confirming would change on that slot (the WILL CHANGE list).</summary>
        public IReadOnlyList<InventoryTargetChange> PreviewTarget(InventoryTargetRequest request, int slotIndex) =>
            request?.Action != null && container != null
                ? request.Action.Preview(TargetContext(request, null), container.GetSlot(slotIndex))
                : Array.Empty<InventoryTargetChange>();

        /// <summary>A question to ask before confirming (replacing an enchantment), or null.</summary>
        public string TargetConfirmation(InventoryTargetRequest request, int slotIndex) =>
            request?.Action != null && container != null ? request.Action.ConfirmationFor(TargetContext(request, null), container.GetSlot(slotIndex)) : null;

        /// <summary>
        /// Confirms pick mode on a slot: runs the used item's Use actions on it, then uses the item up. Refused (nothing used
        /// up) when the target is no longer valid or the item is gone.
        /// </summary>
        public InventoryItemUseResult CompleteTargetedUse(InventoryTargetRequest request, int targetIndex)
        {
            if (request == null || request.Done) return new InventoryItemUseResult(InventoryItemUseStatus.Refused, "Nothing is waiting for a choice.");
            request.Done = true;
            int used = FindRequestSlot(request);
            if (used < 0) return new InventoryItemUseResult(InventoryItemUseStatus.Refused, "You no longer have it.");
            InventorySlotState slot = container.GetSlot(used);
            InventorySlotState target = container.GetSlot(targetIndex);
            InventoryActionOutcome outcome = InventoryActionRunner.OutcomeFor(InventoryItemActionPhase.Use, request.Item, slot);
            outcome.Choose(target, targetIndex);
            string reason = string.Empty;
            bool allowed = actionRunner != null
                ? actionRunner.TryCanExecute(InventoryItemActionPhase.Use, request.Item, slot, container, used, outcome, out reason)
                : request.Action.IsValidTarget(TargetContext(request, outcome), target, out reason);
            if (!allowed)
            {
                if (request.Source != InventoryUseSource.Bag) NotifyRefused(request.Item, reason);
                return new InventoryItemUseResult(InventoryItemUseStatus.Refused, reason);
            }
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Use))
            {
                if (actionRunner != null) actionRunner.ExecutePreflighted(InventoryItemActionPhase.Use, request.Item, slot, container, used, outcome);
                else request.Action.ExecuteOn(TargetContext(request, outcome), target, out _);
            }
            return FinishUse(request.Item, used, outcome);
        }

        /// <summary>Cancels pick mode: nothing happens and the item is kept.</summary>
        public void CancelTargetedUse(InventoryTargetRequest request)
        {
            if (request != null) request.Done = true;
        }

        private bool pickOpenedWindow;

        /// <summary>The item waiting in the window's pick mode ("Choose an item"), or null.</summary>
        public InventoryTargetRequest ActivePick { get; private set; }
        /// <summary>True while replacing something waits for a second confirm (as the enchanting station does).</summary>
        public bool PickArmed { get; private set; }
        /// <summary>Raised when pick mode starts, ends, or its choice or confirmation changes.</summary>
        public event Action PickChanged;
        /// <summary>The container slot the pointer is over, or -1.</summary>
        public int HoveredSlotIndex => GetContainerIndexForVisibleSlot(hoveredVisibleIndex);

        /// <summary>Starts the inventory window's pick mode for a request (opening the window when it's closed, as from the hotbar).</summary>
        public bool BeginPick(InventoryTargetRequest request)
        {
            InventoryWindowController window = GetComponent<InventoryWindowController>();
            if (request == null || window == null || container == null) return false;
            ActivePick = request;
            PickArmed = false;
            pickOpenedWindow = !window.IsOpen;
            if (!window.IsOpen) window.Open();
            if (!window.IsOpen)
            {
                ActivePick = null;
                return false;
            }
            // Start on the first tab that has something to choose, on its first valid item.
            int first = -1;
            for (int i = 0; i < container.Capacity && first < 0; i++)
                if (IsValidTarget(request, i, out _)) first = i;
            if (first >= 0)
            {
                SetActiveTab(InventoryTabCategoryRules.FromItem(container.GetSlot(first).Definition));
                SelectSlot(first);
            }
            RefreshAll();
            PickChanged?.Invoke();
            return true;
        }

        /// <summary>Confirms pick mode on the selected slot. Replacing something asks for a second confirm first.</summary>
        public InventoryItemUseResult ConfirmPick()
        {
            InventoryTargetRequest request = ActivePick;
            if (request == null) return new InventoryItemUseResult(InventoryItemUseStatus.Refused, "Nothing is waiting for a choice.");
            if (!IsValidTarget(request, selectedIndex, out string reason)) return new InventoryItemUseResult(InventoryItemUseStatus.Refused, reason);
            if (!PickArmed && !string.IsNullOrEmpty(TargetConfirmation(request, selectedIndex)))
            {
                PickArmed = true;
                PickChanged?.Invoke();
                return new InventoryItemUseResult(InventoryItemUseStatus.ChoosingTarget);
            }
            InventoryItemUseResult result = CompleteTargetedUse(request, selectedIndex);
            EndPick(result.Used && request.Source != InventoryUseSource.Bag);
            return result;
        }

        /// <summary>Leaves pick mode without doing anything: the item is kept.</summary>
        public void CancelPick()
        {
            if (ActivePick == null) return;
            CancelTargetedUse(ActivePick);
            EndPick(true);
        }

        private void EndPick(bool closeIfOpenedForIt)
        {
            bool close = closeIfOpenedForIt && pickOpenedWindow;
            ActivePick = null;
            PickArmed = false;
            pickOpenedWindow = false;
            if (close) GetComponent<InventoryWindowController>()?.Close();
            RefreshAll();
            PickChanged?.Invoke();
        }

        /// <summary>How many items in a tab the active pick can choose (the tab counts in pick mode).</summary>
        public int CountPickTargetsInTab(InventoryTabCategory tab)
        {
            if (ActivePick == null || container == null) return CountStacksInTab(tab);
            int count = 0;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && InventoryTabCategoryRules.Contains(tab, slot.Definition) && IsValidTarget(ActivePick, i, out _)) count++;
            }
            return count;
        }

        /// <summary>Raised when a use is refused (item, reason, where it was used from). The hotbar flashes its slot.</summary>
        public event Action<InventoryItemDefinition, string, InventoryUseSource> UseRefused;
        /// <summary>Raised when a used item needs the player to choose the item it works on. The main window opens pick mode.</summary>
        public event Action<InventoryTargetRequest> ChooseTargetRequested;

        private static IInventoryTargetedAction FirstTargetedUseAction(InventoryItemDefinition item)
        {
            foreach (InventoryItemAction action in item.GetActions(InventoryItemActionPhase.Use))
                if (action is IInventoryTargetedAction targeted && targeted.NeedsPick) return targeted;
            return null;
        }

        private static void NotifyRefused(InventoryItemDefinition item, string reason)
        {
            InventoryNotificationManager manager = InventoryNotificationManager.Instance;
            if (manager == null) return;
            string body = string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim() + "\n";
            body += InventoryLocalization.Get("inventory-v3.use.nothing-used", "Nothing was used up.");
            manager.Notify(new InventoryNotificationRequest(InventoryNotificationKind.Warning,
                InventoryLocalization.Format("inventory-v3.use.refused", "Can't use {0}", item.DisplayName), body)
            {
                Item = item,
                CoalesceKey = "use-refused:" + item.ItemId
            });
        }

        /// <summary>Sends a use's upgrades (scrolls, whetstones) to the upgrade popup; each one shown leaves the reward toast.</summary>
        private void PublishUpgrades(InventoryActionOutcome outcome)
        {
            if (outcome == null || outcome.Upgrades.Count == 0) return;
            foreach (InventoryActionOutcome.Upgrade upgrade in outcome.Upgrades)
            {
                upgrade.Report.Source = InventoryUpgradeSource.ItemAction;
                if (UpgradeFeed.Publish(upgrade.Report)) outcome.RemoveReward(upgrade.RewardLine);
            }
        }

        /// <summary>One "what you got" notification per use: up to four lines, then "+N more", then anything that went partly wrong.</summary>
        private static void NotifyRewards(InventoryItemDefinition item, InventoryActionOutcome outcome)
        {
            InventoryNotificationManager manager = InventoryNotificationManager.Instance;
            if (manager == null || outcome == null || outcome.Rewards.Count == 0 && outcome.Problems.Count == 0) return;
            var lines = new List<string>();
            for (int i = 0; i < outcome.Rewards.Count && i < 4; i++) lines.Add(outcome.Rewards[i]);
            if (outcome.Rewards.Count > 4) lines.Add(InventoryLocalization.Format("inventory-v3.loot.more", "+{0} more", outcome.Rewards.Count - 4));
            lines.AddRange(outcome.Problems);
            manager.Notify(new InventoryNotificationRequest(outcome.Problems.Count > 0 ? InventoryNotificationKind.Warning : InventoryNotificationKind.Success,
                item.DisplayName, string.Join("\n", lines)) { Item = item });
        }

        public void DropSelectedItem()
        {
            GetComponent<InventoryWindowController>()?.ExitItemActions();
            InventorySlotState slot = GetSelectedSlot();
            if (slot == null || slot.IsEmpty || !slot.Definition.Droppable)
            {
                return;
            }

            InventoryItemDefinition droppedItem = slot.Definition;
            InventoryLoadoutController loadout = GetComponent<InventoryLoadoutController>();
            if (actionRunner != null && !actionRunner.TryCanExecute(
                    InventoryItemActionPhase.Drop, droppedItem, slot, container, selectedIndex, out string reason))
            {
                Debug.LogWarning($"[Inventory V3] Cannot drop {droppedItem.DisplayName}: {reason}", this);
                return;
            }
            if (loadout != null && !loadout.CanUnequipForRemoval(droppedItem, slot, selectedIndex, out reason))
            {
                if (loadout.IsLocked(slot.InstanceId)) loadout.NotifyLocked(droppedItem);
                else Debug.LogWarning($"[Inventory V3] Cannot drop {droppedItem.DisplayName}: {reason}", this);
                return;
            }
            InventoryWorldItem spawnedWorldItem = null;
            if (worldDropService != null &&
                (spawnedWorldItem = worldDropService.Spawn(
                    droppedItem, 1, slot.Durability, slot.InstanceId, slot.AcquiredOrder)) == null)
            {
                return;
            }
            spawnedWorldItem?.SetModifications(slot.Modifications);
            actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Drop, droppedItem, slot, container, selectedIndex);
            loadout?.UnequipForRemoval(droppedItem, slot, selectedIndex);
            InventoryOperationResult result;
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Drop))
                result = container.RemoveAt(selectedIndex, 1);
            if (!result.Succeeded && spawnedWorldItem != null)
            {
                Destroy(spawnedWorldItem.gameObject);
            }
            if (result.Succeeded)
            {
                onItemDropped.Invoke(droppedItem);
                KeepSelectionValid();
            }
        }

        public InventoryOperationResult DropAllItems()
        {
            if (container == null || container.OccupiedSlotCount == 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The inventory is empty.");
            if (worldDropService == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "A world-drop service is required.");

            InventoryLoadoutController loadout = GetComponent<InventoryLoadoutController>();
            var entries = new List<DropAllEntry>();
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty) continue;
                if (!slot.Definition.Droppable)
                    return InventoryOperationResult.Failure(InventoryOperationCode.NotDroppable,
                        $"'{slot.Definition.DisplayName}' cannot be dropped.");
                if (actionRunner != null && !actionRunner.TryCanExecute(InventoryItemActionPhase.Drop,
                        slot.Definition, slot, container, i, out string reason))
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, reason);
                if (loadout != null && !loadout.CanUnequipForRemoval(slot.Definition, slot, i, out reason))
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, reason);
                entries.Add(new DropAllEntry(i, slot.Definition, slot.Quantity, slot.Durability,
                    slot.AcquiredOrder, slot.InstanceId, slot.Modifications));
            }

            var spawned = new List<InventoryWorldItem>(entries.Count);
            foreach (DropAllEntry entry in entries)
            {
                InventoryWorldItem worldItem = worldDropService.Spawn(
                    entry.Definition, entry.Quantity, entry.Durability, entry.InstanceId, entry.AcquiredOrder);
                worldItem?.SetModifications(entry.Modifications);
                if (worldItem == null)
                {
                    foreach (InventoryWorldItem created in spawned)
                        if (created != null) Destroy(created.gameObject);
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange,
                        $"Could not spawn '{entry.Definition.DisplayName}'. Inventory was not changed.");
                }
                spawned.Add(worldItem);
            }

            int dropped = 0;
            foreach (DropAllEntry entry in entries)
            {
                InventorySlotState slot = container.GetSlot(entry.SlotIndex);
                actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Drop, entry.Definition, slot, container, entry.SlotIndex);
                loadout?.UnequipForRemoval(entry.Definition, slot, entry.SlotIndex);
                InventoryOperationResult removed;
                using (InventoryChangeReasons.Begin(InventoryChangeReason.Drop))
                    removed = container.RemoveAt(entry.SlotIndex, entry.Quantity);
                dropped += removed.QuantityChanged;
                onItemDropped.Invoke(entry.Definition);
            }
            KeepSelectionValid();
            return InventoryOperationResult.Success(dropped, $"Dropped {dropped} items.");
        }

        public bool DeleteSelectedItem()
        {
            InventorySlotState slot = GetSelectedSlot();
            if (slot == null || slot.IsEmpty || !slot.Definition.Discardable)
            {
                return false;
            }

            InventoryItemDefinition deletedItem = slot.Definition;
            InventoryLoadoutController loadout = GetComponent<InventoryLoadoutController>();
            if (actionRunner != null && !actionRunner.TryCanExecute(
                    InventoryItemActionPhase.Remove, deletedItem, slot, container, selectedIndex, out _))
            {
                return false;
            }
            if (loadout != null && !loadout.CanUnequipForRemoval(deletedItem, slot, selectedIndex, out _)) return false;
            actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Remove, deletedItem, slot, container, selectedIndex);
            loadout?.UnequipForRemoval(deletedItem, slot, selectedIndex);
            InventoryOperationResult result;
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Delete))
                result = container.RemoveAt(selectedIndex, 1);
            if (result.Succeeded)
            {
                onItemDeleted.Invoke(deletedItem);
                KeepSelectionValid();
            }

            return result.Succeeded;
        }

        public InventoryOperationResult SplitSelectedStack(int quantity)
        {
            InventorySlotState selected = GetSelectedSlot();
            if (selected == null || selected.IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "No item is selected.");
            }

            int destination = -1;
            for (int i = 0; i < container.Capacity; i++)
            {
                if (container.GetSlot(i).IsEmpty)
                {
                    destination = i;
                    break;
                }
            }

            if (destination < 0)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.InventoryFull, "No empty slot is available for the split stack.");
            }

            return quantity >= selected.Quantity
                ? container.Move(selectedIndex, destination)
                : container.SplitStack(selectedIndex, destination, quantity);
        }

        public InventoryOperationResult SplitSelectedStackHalf()
        {
            InventorySlotState selected = GetSelectedSlot();
            if (selected == null || selected.IsEmpty || !selected.Definition.Stackable || selected.Quantity < 2)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange,
                    "Select a stack containing at least two items.");
            return SplitSelectedStack((selected.Quantity + 1) / 2);
        }

        private readonly struct DropAllEntry
        {
            public DropAllEntry(int slotIndex, InventoryItemDefinition definition, int quantity, int durability,
                long acquiredOrder, string instanceId, InventoryItemModifications modifications)
            {
                Modifications = modifications;
                SlotIndex = slotIndex;
                Definition = definition;
                Quantity = quantity;
                Durability = durability;
                AcquiredOrder = acquiredOrder;
                InstanceId = instanceId;
            }

            public int SlotIndex { get; }
            public InventoryItemDefinition Definition { get; }
            public int Quantity { get; }
            public int Durability { get; }
            public long AcquiredOrder { get; }
            public string InstanceId { get; }
            public InventoryItemModifications Modifications { get; }
        }

        public InventoryOperationResult DamageSelectedItem(int amount) => DamageAt(selectedIndex, amount);

        /// <summary>Damages one exact item (for example an equipped item worn down by a status effect). It breaks at 0.</summary>
        public InventoryOperationResult DamageInstance(string instanceId, int amount)
        {
            int index = container != null ? container.FindByInstanceId(instanceId) : -1;
            return index >= 0
                ? DamageAt(index, amount)
                : InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "The item is not in the inventory.");
        }

        private InventoryOperationResult DamageAt(int index, int amount)
        {
            InventorySlotState slot = container != null ? container.GetSlot(index) : null;
            if (slot == null || slot.IsEmpty || !slot.Definition.UsesDurability || amount <= 0)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.NoChange, "Select a durable item and provide positive damage.");
            }

            InventoryItemDefinition item = slot.Definition;
            bool willBreak = amount >= slot.Durability;
            InventoryLoadoutController loadout = GetComponent<InventoryLoadoutController>();
            if (willBreak)
            {
                if (actionRunner != null && !actionRunner.TryCanExecute(InventoryItemActionPhase.Break,
                    item, slot, container, index, out string reason))
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, reason);
                if (actionRunner != null && !actionRunner.TryCanExecute(InventoryItemActionPhase.Remove,
                    item, slot, container, index, out reason))
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, reason);
                if (loadout != null && !loadout.CanUnequipForRemoval(item, slot, index, out reason))
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, reason);
            }
            InventoryOperationResult result = container.ChangeDurabilityAt(index, -amount);
            if (result.Succeeded && container.GetSlot(index).Durability <= 0)
            {
                actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Break, item, slot, container, index);
                actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Remove, item, slot, container, index);
                loadout?.UnequipForRemoval(item, slot, index);
                using (InventoryChangeReasons.Begin(InventoryChangeReason.Break))
                    container.RemoveAt(index, 1);
                onItemBroken.Invoke(item);
                ItemBroken?.Invoke(item);
                KeepSelectionValid();
            }

            return result;
        }

        public void SortInventory()
        {
            container?.SortWhereCompact(
                InventorySortMode.CategoryThenName,
                definition => InventoryTabCategoryRules.Contains(activeTab, definition));
            SelectFirstOccupiedSlot();
        }

        public void SortInventory(InventorySortMode mode)
        {
            // The Sort dropdown is the ONE action that compacts the tab (packs items, removes gaps); ordinary moves
            // keep free placement.
            container?.SortWhereCompact(mode, definition => InventoryTabCategoryRules.Contains(activeTab, definition));
            SelectFirstOccupiedSlot();
        }

        private void AttachDragPageFlip(UnityEngine.UI.Button button, int direction)
        {
            if (button == null) return;
            InventoryDragPageFlip flip = button.GetComponent<InventoryDragPageFlip>();
            if (flip == null) flip = button.gameObject.AddComponent<InventoryDragPageFlip>();
            flip.Configure(this, direction);
        }

        public void PreviousPage()
        {
            if (pageModel != null && pageModel.MovePrevious())
            {
                SelectFirstSlotOnCurrentPage();
            }
        }

        public void NextPage()
        {
            if (pageModel != null && pageModel.MoveNext())
            {
                SelectFirstSlotOnCurrentPage();
            }
        }

        private void SelectFirstSlotOnCurrentPage()
        {
            RebuildVisibleSlotMap();
            selectedIndex = visibleSlotIndices.Length > 0 ? visibleSlotIndices[0] : -1;
            SelectionChanged?.Invoke(selectedIndex);
            RefreshAll();
            if (EventSystem.current != null && slotViews.Length > 0)
                EventSystem.current.SetSelectedGameObject(slotViews[0].gameObject);
        }

        public bool SaveNow()
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null) return coordinator.Save().Succeeded;

            if (saveService == null || container == null)
            {
                return false;
            }

            InventoryPersistenceResult result = saveService.Save(container);
            if (!result.Succeeded)
            {
                Debug.LogError($"[Inventory V3] {result.Message}", this);
            }

            return result.Succeeded;
        }

        public bool LoadNow()
        {
            return LoadNow(logFailure: true);
        }

        public void ResetToSeed()
        {
            suppressAutoSave = true;
            SeedInventory();
            suppressAutoSave = false;
            SelectFirstOccupiedSlot();
            RefreshAll();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && autoSave) SaveNow();
        }

        private bool LoadNow(bool logFailure)
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null) return coordinator.Load().Succeeded;

            if (saveService == null || container == null || itemCatalog == null)
            {
                return false;
            }

            suppressAutoSave = true;
            InventoryPersistenceResult result;
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Restore))
                result = saveService.Load(container, itemCatalog);
            suppressAutoSave = false;

            if (!result.Succeeded)
            {
                if (logFailure)
                {
                    Debug.LogWarning($"[Inventory V3] {result.Message}", this);
                }

                return false;
            }

            SelectFirstOccupiedSlot();
            RefreshAll();
            return true;
        }

        private void SeedInventory()
        {
            using InventoryChangeReasons.Scope restore = InventoryChangeReasons.Begin(InventoryChangeReason.Restore);
            container.Clear();
            for (int i = 0; i < initialItems.Count; i++)
            {
                InventorySeedEntry entry = initialItems[i];
                if (entry?.Item != null)
                {
                    container.Add(entry.Item, entry.Quantity);
                }
            }
        }

        /// <summary>Works out what the last change added or removed and reports it (see <see cref="ItemsChanged"/>).</summary>
        private void TrackChanges()
        {
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            var instances = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty) continue;
                string id = slot.Definition.ItemId;
                trackedDefinitions[id] = slot.Definition;
                totals[id] = (totals.TryGetValue(id, out int total) ? total : 0) + slot.Quantity;
                if (!slot.Definition.Stackable && !string.IsNullOrEmpty(slot.InstanceId))
                {
                    if (!instances.TryGetValue(id, out HashSet<string> set)) instances[id] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(slot.InstanceId);
                }
            }

            var changes = new List<InventoryItemChange>();
            InventoryChangeReason reason = InventoryChangeReasons.Current;
            foreach (string id in new HashSet<string>(totals.Keys.Concat(trackedTotals.Keys), StringComparer.Ordinal))
            {
                if (!trackedDefinitions.TryGetValue(id, out InventoryItemDefinition definition)) continue;
                instances.TryGetValue(id, out HashSet<string> now);
                trackedInstances.TryGetValue(id, out HashSet<string> before);
                int handled = 0;
                if (now != null) foreach (string instance in now) if (before == null || !before.Contains(instance)) { changes.Add(new InventoryItemChange(definition, 1, instance, reason)); handled++; }
                if (before != null) foreach (string instance in before) if (now == null || !now.Contains(instance)) { changes.Add(new InventoryItemChange(definition, -1, instance, reason)); handled--; }
                int delta = (totals.TryGetValue(id, out int after) ? after : 0) - (trackedTotals.TryGetValue(id, out int previous) ? previous : 0) - handled;
                if (delta != 0) changes.Add(new InventoryItemChange(definition, delta, string.Empty, reason));
            }

            trackedTotals.Clear();
            foreach (KeyValuePair<string, int> pair in totals) trackedTotals[pair.Key] = pair.Value;
            trackedInstances.Clear();
            foreach (KeyValuePair<string, HashSet<string>> pair in instances) trackedInstances[pair.Key] = pair.Value;

            foreach (InventoryItemChange change in changes)
            {
                RunPhaseActions(change);
                ItemsChanged?.Invoke(change);
            }
        }

        /// <summary>
        /// The phases that follow from a change. Use, Drop, Delete and Break run their actions where they happen; these
        /// cover everything else, including changes made by vendors, chests, crafting and quests.
        /// </summary>
        private void RunPhaseActions(InventoryItemChange change)
        {
            if (actionRunner == null || change.Item == null) return;
            if (change.IsAcquisition)
            {
                int index = SlotIndexOf(change);
                InventorySlotState slot = index >= 0 ? container.GetSlot(index) : null;
                RunPhase(InventoryItemActionPhase.Acquire, change.Item, slot, index);
                if (change.Reason == InventoryChangeReason.Purchase) RunPhase(InventoryItemActionPhase.Buy, change.Item, slot, index);
                if (change.Reason == InventoryChangeReason.Craft) RunPhase(InventoryItemActionPhase.Craft, change.Item, slot, index);
                return;
            }
            if (change.Quantity >= 0) return;
            if (change.Reason == InventoryChangeReason.Sell) RunPhase(InventoryItemActionPhase.Sell, change.Item, null, -1);
            if (change.Reason == InventoryChangeReason.Sell || change.Reason == InventoryChangeReason.ChestDeposit ||
                change.Reason == InventoryChangeReason.QuestRemoval)
                RunPhase(InventoryItemActionPhase.Remove, change.Item, null, -1);
        }

        private void RunPhase(InventoryItemActionPhase phase, InventoryItemDefinition item, InventorySlotState slot, int index)
        {
            if (item.GetActions(phase).Count == 0) return;
            if (!actionRunner.TryExecute(phase, item, slot, container, index, out string reason) && !string.IsNullOrEmpty(reason))
                Debug.LogWarning($"[Inventory V3] {item.DisplayName}: its {phase} actions did not run: {reason}", this);
        }

        private int SlotIndexOf(InventoryItemChange change)
        {
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty || slot.Definition != change.Item) continue;
                if (string.IsNullOrEmpty(change.InstanceId) || slot.InstanceId == change.InstanceId) return i;
            }
            return -1;
        }

        private void HandleContainerChanged()
        {
            RebuildVisibleSlotMap();
            KeepSelectionValid();
            RefreshAll();

            if (GetComponent<InventoryPersistenceCoordinator>() == null && started && autoSave && !suppressAutoSave)
            {
                SaveNow();
            }
        }

        private void KeepSelectionValid()
        {
            if (selectedIndex < 0 || selectedIndex >= container.Capacity)
            {
                SelectFirstOccupiedSlot();
                return;
            }

            InventorySlotState selected = container.GetSlot(selectedIndex);
            if (selected == null || selected.IsEmpty ||
                !InventoryTabCategoryRules.Contains(activeTab, selected.Definition))
            {
                SelectFirstOccupiedSlot();
            }
        }

        private void SelectFirstOccupiedSlot()
        {
            int previousIndex = selectedIndex;
            selectedIndex = -1;
            if (container == null)
            {
                return;
            }

            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && InventoryTabCategoryRules.Contains(activeTab, slot.Definition))
                {
                    selectedIndex = i;
                    break;
                }
            }

            if (selectedIndex < 0 && visibleSlotIndices != null && visibleSlotIndices.Length > 0)
            {
                RebuildVisibleSlotMap();
                selectedIndex = visibleSlotIndices[0];
            }

            if (selectedIndex != previousIndex)
            {
                SelectionChanged?.Invoke(selectedIndex);
            }
        }

        /// <summary>Moves UI focus back onto the main item grid (the currently selected slot, or the first occupied
        /// one). Used when a screen opens or closes so controller focus never lingers on the item-action buttons.</summary>
        public void FocusGrid()
        {
            if (selectedIndex < 0) SelectFirstOccupiedSlot();
            FocusSelectedSlot();
        }

        private void FocusSelectedSlot()
        {
            ShowContainerIndex(selectedIndex);
            int visibleIndex = Array.IndexOf(visibleSlotIndices, selectedIndex);
            if (EventSystem.current != null && visibleIndex >= 0 && visibleIndex < slotViews.Length)
            {
                EventSystem.current.SetSelectedGameObject(slotViews[visibleIndex].gameObject);
            }
        }

        private InventorySlotState GetSelectedSlot()
        {
            return container?.GetSlot(selectedIndex);
        }

        private void RefreshAll()
        {
            if (container == null || slotViews == null)
            {
                return;
            }

            RebuildVisibleSlotMap();

            // Decide which container slots show the equipped indicator. When several stacks hold the same item
            // (e.g. two identical axes), light up only as many as are actually equipped, walking every slot in
            // order so the choice is stable across pages — otherwise a duplicated item looks equipped everywhere.
            System.Collections.Generic.HashSet<int> equippedIndices = null;
            if (equippedCountResolver != null)
            {
                equippedIndices = new System.Collections.Generic.HashSet<int>();
                var remaining = new System.Collections.Generic.Dictionary<string, int>(System.StringComparer.Ordinal);
                for (int ci = 0; ci < container.Capacity; ci++)
                {
                    InventorySlotState s = container.GetSlot(ci);
                    if (s == null || s.IsEmpty) continue;
                    string id = s.Definition.ItemId;
                    if (!remaining.TryGetValue(id, out int rem)) { rem = equippedCountResolver(id); remaining[id] = rem; }
                    if (rem > 0) { equippedIndices.Add(ci); remaining[id] = rem - 1; }
                }
            }

            for (int i = 0; i < slotViews.Length; i++)
            {
                int containerIndex = visibleSlotIndices[i];
                InventorySlotState state = containerIndex >= 0 ? container.GetSlot(containerIndex) : null;
                slotViews[i].Bind(state, containerIndex == selectedIndex, IsSlotEquipped(state, containerIndex, equippedIndices), theme);
                // Pick mode fades what can't be chosen.
                slotViews[i].SetPickable(ActivePick == null || containerIndex >= 0 && IsValidTarget(ActivePick, containerIndex, out _));
            }

            if (legacyDetails) RefreshDetails();
            UpdateCarryGhost();
            GetComponent<InventoryUINavigationCoordinator>()?.RequestRebuild();
            Refreshed?.Invoke();
        }

        // Controller "carry": while an item is picked up with the gamepad, a translucent ghost of it follows the
        // selected slot so the player can see what they are moving and where it will land.
        private void UpdateCarryGhost()
        {
            InventoryDragGhost ghost = ResolveCarryGhost();
            if (ghost == null) return;

            if (gamepadCarrySourceIndex < 0)
            {
                if (ghost.IsVisible) ghost.Hide();
                return;
            }

            InventorySlotState carried = container != null ? container.GetSlot(gamepadCarrySourceIndex) : null;
            int visibleIndex = visibleSlotIndices != null ? Array.IndexOf(visibleSlotIndices, selectedIndex) : -1;
            RectTransform target = visibleIndex >= 0 && visibleIndex < slotViews.Length && slotViews[visibleIndex] != null
                ? slotViews[visibleIndex].transform as RectTransform
                : null;

            if (carried == null || carried.IsEmpty || target == null) { ghost.Hide(); return; }
            ghost.ShowAt(carried.Definition.Icon, target);
        }

        private InventoryDragGhost ResolveCarryGhost()
        {
            if (!carryGhostResolved)
            {
                carryGhost = GetComponentInParent<InventoryDragGhost>();
                carryGhostResolved = true;
            }
            return carryGhost;
        }

        /// <summary>
        /// Decides whether a container slot shows the equipped indicator. Priority: exact per-instance match
        /// (the only correct answer when two identical items exist), then the count-limited approximation, then a
        /// plain type-level boolean. A slot with its own instance id is lit only when THAT copy is equipped.
        /// </summary>
        private bool IsSlotEquipped(InventorySlotState state, int containerIndex,
            System.Collections.Generic.HashSet<int> equippedIndices)
        {
            if (state == null || state.IsEmpty) return false;

            if (equippedInstanceResolver != null && !string.IsNullOrEmpty(state.InstanceId))
            {
                return equippedInstanceResolver(state.InstanceId);
            }

            if (equippedIndices != null)
            {
                return containerIndex >= 0 && equippedIndices.Contains(containerIndex);
            }

            return equippedResolver != null && equippedResolver(state.Definition.ItemId);
        }

        private void RefreshDetails()
        {
            InventorySlotState slot = GetSelectedSlot();
            bool hasItem = slot != null && !slot.IsEmpty;

            previewIcon.enabled = hasItem;
            previewIcon.sprite = hasItem ? slot.Definition.Icon : null;
            previewIcon.preserveAspect = true;

            detailsLabelText.text = hasItem
                ? $"SELECTED ITEM  /  {slot.Definition.Category.ToString().ToUpperInvariant()}"
                : "SELECTED ITEM";
            itemNameText.text = hasItem
                ? InventoryLocalization.Get("inventory-v3.item." + slot.Definition.ItemId + ".name",
                    slot.Definition.DisplayName).ToUpperInvariant()
                : InventoryLocalization.Get("inventory-v3.details.empty-name", "EMPTY SLOT");
            if (subtitleText != null)
            {
                subtitleText.text = hasItem
                    ? InventoryLocalization.Get("inventory-v3.item." + slot.Definition.ItemId + ".subtitle",
                        slot.Definition.Subtitle)
                    : string.Empty;
                subtitleText.gameObject.SetActive(hasItem && !string.IsNullOrWhiteSpace(slot.Definition.Subtitle));
            }
            itemTypeText.text = hasItem
                ? $"{slot.Definition.Category.ToString().ToUpperInvariant()}  |  {slot.Definition.Rarity.ToString().ToUpperInvariant()}"
                : "SELECT AN ITEM";
            descriptionText.text = hasItem
                ? InventoryLocalization.Get("inventory-v3.item." + slot.Definition.ItemId + ".description",
                    slot.Definition.Description)
                : InventoryLocalization.Get("inventory-v3.details.empty-description",
                    "Choose an occupied slot to inspect its item.");
            // The description text and the Item Preview outline carry the selected item's rarity colour (neutral
            // default when empty). The details panel itself keeps its own colour.
            Color rarityAccent = theme != null
                ? (hasItem ? theme.GetRarityColor(slot.Definition.Rarity) : theme.EmptySlotAccentColor)
                : Color.white;
            descriptionText.color = rarityAccent;
            if (itemPreviewOutline != null) itemPreviewOutline.effectColor = rarityAccent;
            if (hasItem)
            {
                statsText.text =
                    $"STACK SIZE                         {slot.Quantity} / {slot.Definition.StackLimit}\n" +
                    $"WEIGHT                              {slot.Definition.Weight * slot.Quantity:0.##} KG";
                if (slot.Definition.UsesDurability)
                {
                    statsText.text += $"\nDURABILITY                         {slot.Durability} / {slot.Definition.MaxDurability}";
                }
            }
            else
            {
                statsText.text = string.Empty;
            }

            int tabCount = CountItemsInActiveTab();
            capacityText.text = $"{tabCount} ITEMS  /  {container.OccupiedSlotCount} OF {container.Capacity} SLOTS";
            carryWeightText.text = $"CARRY WEIGHT\n{CalculateWeight():0.##} KG";
            useButton.interactable = hasItem && slot.Definition.Usable;
            dropButton.interactable = hasItem && slot.Definition.Droppable;
        }

        /// <summary>True when the stack in container slot <paramref name="index"/> is equipped.</summary>
        public bool IsEquippedAt(int index) =>
            container != null && index >= 0 && index < container.Capacity && IsSlotEquipped(container.GetSlot(index), index, null);

        public void SetEquippedResolver(System.Func<string, bool> resolver)
        {
            equippedResolver = resolver;
            RefreshAll();
        }

        /// <summary>
        /// Supplies how many slots hold a given item id so the equipped indicator can light up only that many
        /// stacks (see <see cref="RefreshAll"/>). When set it takes precedence over the boolean resolver.
        /// </summary>
        public void SetEquippedCountResolver(System.Func<string, int> resolver)
        {
            equippedCountResolver = resolver;
            RefreshAll();
        }

        /// <summary>
        /// Supplies an exact per-instance equipped test (does THIS physical copy occupy an equipment slot?). When
        /// set it takes precedence over the count and boolean resolvers for any slot that carries an instance id,
        /// so two identical items are lit independently. See <see cref="IsSlotEquipped"/>.
        /// </summary>
        public void SetEquippedInstanceResolver(System.Func<string, bool> resolver)
        {
            equippedInstanceResolver = resolver;
            RefreshAll();
        }

        public void RefreshPresentation() => RefreshAll();

        /// <summary>Takes a new theme and redraws the slots and details from it.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            if (value == null) return;
            theme = value;
            InventoryMotion.ActiveTheme = value;
            if (container != null) RefreshAll();
        }

        private float CalculateWeight() => container != null ? container.TotalWeight : 0f;

        private int CountItemsInActiveTab()
        {
            int count = 0;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && InventoryTabCategoryRules.Contains(activeTab, slot.Definition))
                {
                    count += slot.Quantity;
                }
            }

            return count;
        }

        private void RebuildVisibleSlotMap()
        {
            if (container == null || visibleSlotIndices == null)
            {
                return;
            }

            for (int i = 0; i < visibleSlotIndices.Length; i++)
            {
                visibleSlotIndices[i] = -1;
            }

            // Free placement: cells map 1:1 to fixed container slots so moving an item leaves its old cell blank
            // instead of the grid re-sorting itself. Every item of this tab's category is always shown at its true
            // container position; empty slots fill the remaining budget in natural order. The final list is sorted by
            // container index so occupied cells are never packed ahead of empties and gaps stay put. (The Sort
            // dropdown still compacts explicitly via InventoryContainer.SortWhere.)
            categorySlotIndices.Clear();
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (!slot.IsEmpty && InventoryTabCategoryRules.Contains(activeTab, slot.Definition))
                    categorySlotIndices.Add(i);
            }

            int categoryLimit = capacityRules.GetCategoryLimit(activeTab);
            int targetCount = categoryLimit > 0
                ? Math.Max(categoryLimit, categorySlotIndices.Count)
                : container.Capacity;
            for (int i = 0; i < container.Capacity && categorySlotIndices.Count < targetCount; i++)
            {
                if (container.GetSlot(i).IsEmpty)
                    categorySlotIndices.Add(i);
            }
            categorySlotIndices.Sort();

            pageModel.SetItemCount(categorySlotIndices.Count);
            for (int i = 0; i < visibleSlotIndices.Length; i++)
            {
                int sourceIndex = pageModel.GetSourceIndex(i);
                visibleSlotIndices[i] = sourceIndex >= 0 ? categorySlotIndices[sourceIndex] : -1;
            }

            if (previousPageButton != null) previousPageButton.interactable = pageModel.CanMovePrevious;
            if (nextPageButton != null) nextPageButton.interactable = pageModel.CanMoveNext;
            if (pageLabelText != null) pageLabelText.text = $"PAGE {pageModel.PageIndex + 1} / {pageModel.PageCount}";
            if (pageLabelText != null && pageLabelText.transform.parent != null)
                pageLabelText.transform.parent.gameObject.SetActive(pageModel.PageCount > 1);
        }

        private void ShowContainerIndex(int containerIndex)
        {
            if (pageModel == null || containerIndex < 0) return;
            int sourceIndex = categorySlotIndices.IndexOf(containerIndex);
            if (sourceIndex >= 0 && pageModel.SetPage(sourceIndex / pageModel.PageSize)) RebuildVisibleSlotMap();
        }

        private bool ValidateConfiguration()
        {
            bool valid = itemCatalog != null && theme != null && slotViews != null && slotViews.Length > 0;
            if (!legacyDetails)
            {
                if (!valid) Debug.LogError("[Inventory V3] Controller configuration is incomplete.", this);
                return valid;
            }

            valid &= previewIcon != null && detailsLabelText != null && itemNameText != null;
            valid &= itemTypeText != null && descriptionText != null;
            valid &= statsText != null && capacityText != null && carryWeightText != null;
            valid &= useButton != null && dropButton != null && sortButton != null;

            if (!valid)
            {
                Debug.LogError("[Inventory V3] Controller configuration is incomplete. Run the V3 demo configurator.", this);
            }

            return valid;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            int configuredCapacity,
            InventoryItemCatalog catalog,
            InventoryUITheme uiTheme,
            InventorySlotView[] views,
            IEnumerable<InventorySeedEntry> seeds,
            Image itemPreview,
            Text detailsLabel,
            Text itemName,
            Text subtitle,
            Text itemType,
            Text description,
            Text stats,
            Text capacityLabel,
            Text weightLabel,
            Button use,
            Button drop,
            Button sort,
            InventoryCapacityProfile profile = null,
            Button previousPage = null,
            Button nextPage = null,
            Text pageLabel = null)
        {
            capacity = configuredCapacity;
            itemCatalog = catalog;
            theme = uiTheme;
            slotViews = views;
            initialItems = new List<InventorySeedEntry>(seeds);
            previewIcon = itemPreview;
            detailsLabelText = detailsLabel;
            itemNameText = itemName;
            subtitleText = subtitle;
            itemTypeText = itemType;
            descriptionText = description;
            statsText = stats;
            capacityText = capacityLabel;
            carryWeightText = weightLabel;
            useButton = use;
            dropButton = drop;
            sortButton = sort;
            capacityProfile = profile;
            previousPageButton = previousPage;
            nextPageButton = nextPage;
            pageLabelText = pageLabel;
        }
#endif
    }
}
