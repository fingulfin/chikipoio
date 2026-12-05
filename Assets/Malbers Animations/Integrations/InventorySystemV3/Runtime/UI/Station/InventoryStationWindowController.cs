using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryStationRecipeFilter
    {
        All,
        Craftable,
        Pinned
    }

    /// <summary>
    /// Runs the crafting station window: opening and closing through the screen-state coordinator and focus stack,
    /// the recipe list (grouped by output category, filterable, pinnable), the details pane (ingredients, costs,
    /// outputs, block reasons), quantity, and crafting for every presentation — instant, hold-to-confirm, and the
    /// timing minigame. Crafting state lives on <see cref="InventoryWorkbench"/>; this component keeps only view state.
    /// </summary>
    [InventoryDescription("Runs the station window: recipes, queue, tabs and hold-to-craft")]
    [DisallowMultipleComponent]
    public sealed class InventoryStationWindowController : MonoBehaviour, IInventoryThemeScreen
    {
        [SerializeField] private InventoryStationWindowView view;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryWorkbench workbench;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private InventoryUIFocusController focus;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryNotificationManager notifications;
        [Tooltip("Character that receives crafted actions (for example the player). Empty skips crafted actions.")]
        [SerializeField] private GameObject actor;
        [SerializeField, Min(0f)] private float holdSeconds = 0.9f;
        [SerializeField] private InventoryQuantityEvent onItemCrafted = new InventoryQuantityEvent();
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        private readonly List<InventoryStationRecipeRow> rows = new List<InventoryStationRecipeRow>();
        private readonly List<GameObject> headers = new List<GameObject>();
        private readonly List<InventoryStationLineRow> ingredientLines = new List<InventoryStationLineRow>();
        private readonly List<InventoryStationLineRow> outputLines = new List<InventoryStationLineRow>();
        private readonly List<InventoryRecipeDefinition> visible = new List<InventoryRecipeDefinition>();
        private readonly List<InventoryStationQueueRow> queueRows = new List<InventoryStationQueueRow>();
        private readonly List<InventoryStationItemTab> itemTabs = new List<InventoryStationItemTab>
        {
            new InventoryStationEnhanceTab(),
            new InventoryStationSocketTab(),
            new InventoryStationEnchantTab(),
            new InventoryStationSalvageTab(),
            new InventoryStationRepairTab()
        };
        private readonly List<Button> tabButtons = new List<Button>();
        private readonly List<InventoryStationTabs> tabOrder = new List<InventoryStationTabs>();
        private readonly List<int> visibleSlots = new List<int>();
        private readonly System.Random random = new System.Random();
        private int selectedSlot = -1;
        private string selectedInstance;
        private int optionIndex;
        private bool confirmArmed;
        private bool bulkArmed;
        private int linkedQueueRows = -1;
        private float nextQueueRedraw;
        private readonly InventoryCookingMinigame minigame = new InventoryCookingMinigame();
        private InventoryUIScreenState returnState;
        private InventoryRecipeDefinition selected;
        private int quantity = 1;
        private bool subscribed;
        private bool wired;

        public event Action<InventoryStationOperationResult> Crafted;

        public bool IsOpen { get; private set; }
        public InventoryCraftingStation CurrentStation { get; private set; }
        public InventoryRecipeDefinition SelectedRecipe => selected;
        public int Quantity => quantity;
        public InventoryStationRecipeFilter Filter { get; private set; }
        public IReadOnlyList<InventoryRecipeDefinition> VisibleRecipes => visible;
        public InventoryCookingMinigame Minigame => minigame;
        public InventoryStationWindowView View => view;
        public InventoryCraftPreview CurrentPreview { get; private set; }
        /// <summary>The open tab. Craft lists recipes; the other tabs list backpack items.</summary>
        public InventoryStationTabs ActiveTab { get; private set; } = InventoryStationTabs.Craft;
        /// <summary>Tabs the open station offers, in display order.</summary>
        public IReadOnlyList<InventoryStationTabs> Tabs => tabOrder;
        /// <summary>Backpack slots listed by the open item tab.</summary>
        public IReadOnlyList<int> VisibleSlots => visibleSlots;
        public int SelectedSlot => selectedSlot;
        public int OptionIndex => optionIndex;
        public InventoryItemOperationPreview CurrentItemPreview { get; private set; }
        /// <summary>True while an irreversible operation waits for a second press to confirm.</summary>
        public bool AwaitingConfirmation => confirmArmed || bulkArmed;
        /// <summary>Raised after an item tab runs an operation (success or failure).</summary>
        public event Action<InventoryStationOperationResult> ItemOperated;
        /// <summary>True when the open station runs timed recipes through a queue.</summary>
        public bool StationHasQueue => CurrentStation != null && CurrentStation.StationType != null && CurrentStation.StationType.SupportsQueue;
        /// <summary>The open station's queue, or null when it has none.</summary>
        public InventoryCraftQueue Queue => StationHasQueue && workbench != null ? workbench.GetQueue(CurrentStation.StationId) : null;
        /// <summary>True when confirming the selected recipe queues it instead of crafting it now.</summary>
        public bool SelectedQueues => StationHasQueue && selected != null && selected.Presentation == InventoryCraftPresentation.Timed;

        public void Configure(InventoryStationWindowView windowView, InventoryUITheme windowTheme, InventoryWorkbench owner,
            InventoryLoadoutController loadoutController, InventoryUIStateCoordinator coordinator, InventoryUIFocusController focusController,
            InventoryInputRouter router, InventoryNotificationManager notificationManager, GameObject craftingActor)
        {
            view = windowView;
            theme = windowTheme;
            workbench = owner;
            loadout = loadoutController;
            uiState = coordinator;
            focus = focusController;
            input = router;
            notifications = notificationManager;
            actor = craftingActor;
            wired = false;
        }

        // ─── Session ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Opens the station on a tab, such as Repair, when the station offers it.</summary>
        public bool Open(InventoryCraftingStation station, InventoryStationTabs tab)
        {
            if (!Open(station)) return false;
            SetTab(tab);
            return true;
        }

        /// <summary>Opens the station on a tab with one item selected (for item actions such as Repair).</summary>
        public bool OpenForItem(InventoryCraftingStation station, InventoryStationTabs tab, string instanceId)
        {
            if (!Open(station, tab) || ActiveTab != tab) return false;
            int slot = Inventory != null ? Inventory.FindByInstanceId(instanceId) : -1;
            if (slot >= 0 && visibleSlots.Contains(slot)) SelectItem(slot);
            return true;
        }

        /// <summary>Adds a custom item tab. Stations show it when their type offers its tab.</summary>
        public void RegisterItemTab(InventoryStationItemTab tab)
        {
            if (tab == null) return;
            itemTabs.RemoveAll(value => value.Tab == tab.Tab);
            itemTabs.Add(tab);
        }

        public bool Open(InventoryCraftingStation station)
        {
            if (station == null || workbench == null) return false;
            if (uiState != null && !uiState.CanOpen(InventoryUIScreenState.Station)) return false;
            if (IsOpen)
            {
                if (CurrentStation == station) return true;
                Close();
            }

            EnsureView();
            returnState = uiState != null && uiState.CurrentState == InventoryUIScreenState.Inventory
                ? InventoryUIScreenState.Inventory
                : InventoryUIScreenState.NothingOpen;
            CurrentStation = station;
            Filter = InventoryStationRecipeFilter.All;
            quantity = 1;
            selected = null;
            ActiveTab = InventoryStationTabs.Craft;
            selectedSlot = -1;
            selectedInstance = null;
            optionIndex = 0;
            Disarm();
            BuildTabs();
            if (!tabOrder.Contains(ActiveTab)) ActiveTab = tabOrder[0];
            minigame.Cancel();
            IsOpen = true;
            gameObject.SetActive(true);
            uiState?.ForceState(InventoryUIScreenState.Station);
            Subscribe();
            RebuildList();
            if (focus != null) focus.PushContext(view.window.gameObject, FirstSelectable(), true);
            else if (EventSystem.current != null && FirstSelectable() != null) EventSystem.current.SetSelectedGameObject(FirstSelectable().gameObject);
            onOpened.Invoke();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            minigame.Cancel();
            view.craftButton.CancelHold();
            Unsubscribe();
            IsOpen = false;
            if (focus != null) focus.PopContext();
            gameObject.SetActive(false);
            if (uiState != null && uiState.CurrentState == InventoryUIScreenState.Station)
            {
                if (returnState == InventoryUIScreenState.Inventory) uiState.ForceState(InventoryUIScreenState.Inventory);
                else uiState.CloseCurrent();
            }

            InventoryCraftingStation station = CurrentStation;
            CurrentStation = null;
            station?.NotifyClosed();
            onClosed.Invoke();
        }

        /// <summary>Backs out exactly one layer: a running minigame, then the window.</summary>
        public void StepBack()
        {
            if (!IsOpen) return;
            if (AwaitingConfirmation)
            {
                Disarm();
                Refresh();
                return;
            }

            if (minigame.IsRunning)
            {
                minigame.Cancel();
                Refresh();
                return;
            }

            Close();
        }

        // ─── Commands ───────────────────────────────────────────────────────────────────────────────────────────

        public void SelectRecipe(InventoryRecipeDefinition recipe)
        {
            if (recipe == null || recipe == selected) return;
            if (minigame.IsRunning) minigame.Cancel();
            selected = recipe;
            quantity = 1;
            workbench.RecipeBook.MarkSeen(recipe);
            Refresh();
        }

        public void SetFilter(InventoryStationRecipeFilter value)
        {
            Filter = value;
            RebuildList();
        }

        public void CycleFilter() =>
            SetFilter((InventoryStationRecipeFilter)(((int)Filter + 1) % (ActiveTab == InventoryStationTabs.Craft ? 3 : 2)));

        public void ChangeQuantity(int delta)
        {
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                CycleOption(delta);
                return;
            }

            if (selected == null || minigame.IsRunning) return;
            quantity = Mathf.Clamp(quantity + delta, 1, Mathf.Max(1, MaximumQuantity()));
            Refresh();
        }

        public void SetMaximumQuantity()
        {
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                ActivateBulk();
                return;
            }

            if (selected == null || minigame.IsRunning) return;
            quantity = Mathf.Max(1, MaximumQuantity());
            Refresh();
        }

        public void TogglePin()
        {
            if (selected == null) return;
            workbench.RecipeBook.SetPinned(selected, !workbench.RecipeBook.IsPinned(selected.RecipeId));
            if (Filter == InventoryStationRecipeFilter.Pinned) RebuildList();
            else Refresh();
        }

        /// <summary>
        /// Confirms the craft button: crafts (instant, hold), starts the minigame, or stops a running minigame.
        /// Called by the hold button when its hold completes (instant recipes use a zero-length hold).
        /// </summary>
        public void Activate()
        {
            if (!IsOpen) return;
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                ActivateItem();
                return;
            }

            if (selected == null) return;
            if (minigame.IsRunning)
            {
                Craft(minigame.Finish());
                return;
            }

            InventoryCraftPreview preview = Preview(quantity);
            if (SelectedQueues)
            {
                Enqueue();
                return;
            }

            if (!preview.CanCraft)
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.cannot-craft", "Cannot craft"), preview.ReasonText);
                Refresh();
                return;
            }

            if (selected.Presentation == InventoryCraftPresentation.Minigame)
            {
                if (selected.CookingPolicy == InventoryCookingPolicy.InstantChance)
                {
                    Craft(UnityEngine.Random.value < selected.InstantPerfectChance);
                    return;
                }

                minigame.Start(selected, UnityEngine.Random.value);
                Refresh();
                return;
            }

            Craft(false);
        }

        /// <summary>Queues the selected quantity of the selected timed recipe at the open station.</summary>
        public InventoryStationOperationResult Enqueue()
        {
            if (!IsOpen || selected == null || !StationHasQueue)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NotQueueable, "This station has no queue.");

            InventoryStationOperationResult result = workbench.Enqueue(CurrentStation, selected, quantity, Reserved);
            if (result.Succeeded)
            {
                notifications?.NotifyItem(InventoryNotificationKind.Information, InventoryLocalization.Get("inventory-v3.notify.order-queued", "Order queued"), selected.Output, quantity * Mathf.Max(1, selected.OutputQuantity));
                quantity = 1;
            }
            else
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.cannot-queue", "Cannot queue"), result.Message);
            }

            Crafted?.Invoke(result);
            Refresh();
            return result;
        }

        /// <summary>Moves the open station's finished outputs into the inventory.</summary>
        public int CollectAll()
        {
            InventoryCraftQueue queue = Queue;
            if (!IsOpen || queue == null) return 0;
            int waiting = queue.TrayItemCount;
            int moved = workbench.CollectAll(CurrentStation.StationId);
            if (moved > 0) notifications?.Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.collected", "Collected"), (moved == 1 ? InventoryLocalization.Get("inventory-v3.station.collected-one", "1 item from the tray") : InventoryLocalization.Format("inventory-v3.station.collected-many", "{0} items from the tray", moved)));
            else if (waiting > 0) notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.cannot-collect", "Cannot collect"), InventoryLocalization.Get("inventory-v3.station.no-room", "There is no room in the inventory."));
            Refresh();
            return moved;
        }

        /// <summary>Cancels a queued order, returning its unfinished ingredients and currency.</summary>
        public InventoryStationOperationResult CancelOrder(string jobId)
        {
            if (!IsOpen || !StationHasQueue)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NotQueueable, "This station has no queue.");
            InventoryStationOperationResult result = workbench.Cancel(CurrentStation.StationId, jobId);
            if (!result.Succeeded) notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.cannot-cancel", "Cannot cancel"), result.Message);
            Refresh();
            return result;
        }

        /// <summary>Crafts the selected recipe now. Public so tests and custom flows can bypass presentation.</summary>
        public InventoryStationOperationResult Craft(bool perfect)
        {
            if (!IsOpen || selected == null)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "No recipe is selected.");

            InventoryCraftPreview craftPreview = CurrentPreview;
            InventoryRecipeDefinition recipe = selected;
            InventoryStationOperationResult result = workbench.Crafting.Craft(Request(quantity, perfect));
            InventoryUpgradeReport crafted = null;
            if (result.Succeeded)
            {
                InventoryProducedItem main = result.Produced.FirstOrDefault(value => !value.IsByproduct);
                int extras = result.Produced.Where(value => value.IsByproduct).Sum(value => value.Quantity);
                string body = main.Item != null ? $"{main.Item.DisplayName} ×{main.Quantity}" : selected.DisplayName;
                if (extras > 0) body += $" · +{extras} byproduct{(extras == 1 ? string.Empty : "s")}";
                // The popup tells the player once the list is redrawn (below); the toast is only for when it won't show.
                crafted = InventoryUpgradeReportBuilder.ForCraft(result, recipe, craftPreview, perfect);
                if (crafted != null) crafted.Source = InventoryUpgradeSource.Station;
                InventoryUpgradeFeed feed = InventoryUpgradeFeed.For(workbench != null ? workbench.Controller : null);
                if (crafted == null || !feed.WillShow(crafted))
                    notifications?.NotifyItem(InventoryNotificationKind.Success, perfect ? InventoryLocalization.Get("inventory-v3.notify.perfect-craft", "Perfect craft") : InventoryLocalization.Get("inventory-v3.notify.item-crafted", "Item crafted"),
                    main.Item, main.Quantity, null, body);
                RunCraftedActions(main.Item);
                if (main.Item != null) onItemCrafted.Invoke(main.Item, main.Quantity);
                quantity = Mathf.Clamp(quantity, 1, Mathf.Max(1, MaximumQuantity()));
            }
            else
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.cannot-craft", "Cannot craft"), result.Message);
            }

            Crafted?.Invoke(result);
            if (Filter == InventoryStationRecipeFilter.Craftable) RebuildList();
            else Refresh();
            if (crafted != null) InventoryUpgradeFeed.For(workbench != null ? workbench.Controller : null).Publish(crafted);
            return result;
        }

        // ─── Unity ──────────────────────────────────────────────────────────────────────────────────────────────

        private void Update()
        {
            if (!IsOpen) return;
            if (StationHasQueue && Time.unscaledTime >= nextQueueRedraw)
            {
                nextQueueRedraw = Time.unscaledTime + 0.2f;
                RefreshQueue();
            }

            if (!minigame.IsRunning) return;
            minigame.Tick(Time.unscaledDeltaTime);
            LayoutMinigame();
        }

        private void OnDisable()
        {
            if (IsOpen) view.craftButton?.CancelHold();
        }

        private void OnDestroy() => Unsubscribe();

        private void EnsureView()
        {
            if (view == null) view = GetComponent<InventoryStationWindowView>();
            if (view == null || !view.IsBuilt) view = InventoryStationWindowBuilder.Build((RectTransform)transform, theme);
            if (wired) return;
            wired = true;
            // Windows baked before the list kept the controller selection in view.
            if (view.listScroll != null && view.listScroll.GetComponent<InventoryKitScrollFollow>() == null)
                view.listScroll.gameObject.AddComponent<InventoryKitScrollFollow>().scroll = view.listScroll;
            view.promptBar.Configure(theme, input);
            view.focusFrame.Configure(theme, input);
            view.closeButton.onClick.AddListener(Close);
            view.pinChip.onClick.AddListener(TogglePin);
            view.quantityMinus.onClick.AddListener(() => ChangeQuantity(-1));
            view.quantityPlus.onClick.AddListener(() => ChangeQuantity(1));
            view.quantityMax.onClick.AddListener(SetMaximumQuantity);
            view.craftButton.HoldCompleted += Activate;
            // A craft or work button that can't be used lists what is missing.
            InventoryTooltipTrigger.Attach(view.craftButton.gameObject, InventoryTooltipKind.Action, CraftTooltip);
            if (view.collectButton != null) view.collectButton.onClick.AddListener(() => CollectAll());
            for (int i = 0; i < view.filterChips.Length; i++)
            {
                var value = (InventoryStationRecipeFilter)i;
                view.filterChips[i].onClick.AddListener(() => SetFilter(value));
            }

            view.promptBar.SetEntries(new[]
            {
                new InventoryPromptEntry("craft", "Craft", "Enter", "A", InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit),
                new InventoryPromptEntry("pin", "Pin", "T", "Y", InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.Pin),
                new InventoryPromptEntry("filter", "Filter", "R", "X", InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.Secondary),
                new InventoryPromptEntry("quantity", "Quantity", "[ ]", "LT RT", InventoryPromptGlyphStyle.Shoulder)
                    .WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage),
                new InventoryPromptEntry("close", "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel)
            });
        }

        private void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            if (input != null)
            {
                input.CommandPerformed += HandleCommand;
                input.CommandStarted += HandleCommandStarted;
                input.CommandReleased += HandleCommandReleased;
            }

            if (Inventory != null) Inventory.Changed += HandleStateChanged;
            if (workbench.Ledger != null) workbench.Ledger.Changed += HandleStateChanged;
            workbench.RecipeBook.Changed += HandleStateChanged;
            workbench.QueuesChanged += HandleStateChanged;
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed += HandleStateChanged;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (input != null)
            {
                input.CommandPerformed -= HandleCommand;
                input.CommandStarted -= HandleCommandStarted;
                input.CommandReleased -= HandleCommandReleased;
            }

            if (Inventory != null) Inventory.Changed -= HandleStateChanged;
            if (workbench != null && workbench.Ledger != null) workbench.Ledger.Changed -= HandleStateChanged;
            if (workbench != null) workbench.RecipeBook.Changed -= HandleStateChanged;
            if (workbench != null) workbench.QueuesChanged -= HandleStateChanged;
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed -= HandleStateChanged;
        }

        private bool refreshing;

        private void HandleStateChanged()
        {
            if (!IsOpen || refreshing) return;
            Refresh();
        }

        private void HandleCommand(InventoryInputCommand command)
        {
            if (!IsOpen || uiState != null && uiState.CurrentState != InventoryUIScreenState.Station) return;
            switch (command)
            {
                case InventoryInputCommand.PreviousPage: ChangeQuantity(-1); break;
                case InventoryInputCommand.NextPage: ChangeQuantity(1); break;
                case InventoryInputCommand.Pin: TogglePin(); break;
                case InventoryInputCommand.Secondary: CycleFilter(); break;
                case InventoryInputCommand.PreviousTab: CycleTab(-1); break;
                case InventoryInputCommand.NextTab: CycleTab(1); break;
            }
        }

        private void HandleCommandStarted(InventoryInputCommand command)
        {
            if (!IsOpen || command != InventoryInputCommand.Submit) return;
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused == view.craftButton.gameObject) view.craftButton.BeginHold();
        }

        private void HandleCommandReleased(InventoryInputCommand command)
        {
            if (IsOpen && command == InventoryInputCommand.Submit && view.craftButton.IsHolding) view.craftButton.CancelHold();
        }

        // ─── Presentation ───────────────────────────────────────────────────────────────────────────────────────

        private InventoryContainer Inventory => workbench != null ? workbench.Inventory : null;

        private Predicate<string> Reserved =>
            loadout != null && loadout.Equipment != null ? loadout.Equipment.IsInstanceEquipped : (Predicate<string>)null;

        private InventoryCraftRequest Request(int amount, bool perfect = false) =>
            workbench.CreateRequest(selected, amount, CurrentStation != null ? CurrentStation.StationType : null,
                CurrentStation != null ? CurrentStation.CurrentTier : 1, perfect, Reserved);

        private InventoryCraftPreview Preview(int amount) => workbench.Crafting.Preview(Request(amount));

        private int MaximumQuantity() => selected == null ? 0 : workbench.Crafting.GetMaximumCraftable(Request(1));

        private void RebuildList()
        {
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                RebuildItemList();
                return;
            }

            visibleSlots.Clear();
            InventoryStationType type = CurrentStation != null ? CurrentStation.StationType : null;
            InventoryRecipeBook book = workbench.RecipeBook;
            visible.Clear();
            IEnumerable<InventoryRecipeDefinition> candidates = workbench.RecipeCatalog != null
                ? workbench.RecipeCatalog.Recipes.Where(recipe => recipe != null && recipe.IsAvailableAt(type, int.MaxValue))
                : Enumerable.Empty<InventoryRecipeDefinition>();
            foreach (InventoryRecipeDefinition recipe in candidates
                         .OrderBy(recipe => recipe.Output != null ? (int)recipe.Output.Category : int.MaxValue)
                         .ThenBy(recipe => recipe.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                if (Filter == InventoryStationRecipeFilter.Pinned && !book.IsPinned(recipe.RecipeId)) continue;
                if (Filter == InventoryStationRecipeFilter.Craftable && workbench.Crafting.GetMaximumCraftable(RequestFor(recipe)) <= 0) continue;
                visible.Add(recipe);
            }

            ClearHeaders();
            int rowIndex = 0;
            InventoryItemCategory? category = null;
            foreach (InventoryRecipeDefinition recipe in visible)
            {
                InventoryItemCategory next = recipe.Output != null ? recipe.Output.Category : InventoryItemCategory.General;
                if (category != next)
                {
                    category = next;
                    RectTransform header = InventoryStationWindowBuilder.CreateCategoryHeader(view, CategoryLabel(next));
                    header.SetSiblingIndex(rowIndex + headers.Count);
                    headers.Add(header.gameObject);
                }

                InventoryStationRecipeRow row = RowAt(rowIndex++);
                row.transform.SetSiblingIndex(rowIndex - 1 + headers.Count);
                row.recipe = recipe;
                row.slotIndex = -1;
                row.gameObject.SetActive(true);
            }

            for (int i = rowIndex; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
            if (selected == null || !visible.Contains(selected))
            {
                // Open on something the player can make now, then on anything learned.
                selected = visible.FirstOrDefault(recipe => book.IsLearned(recipe.RecipeId) &&
                                                            workbench.Crafting.GetMaximumCraftable(RequestFor(recipe)) > 0)
                           ?? visible.FirstOrDefault(recipe => book.IsLearned(recipe.RecipeId)) ?? visible.FirstOrDefault();
                if (selected != null) book.MarkSeen(selected);
                quantity = 1;
            }

            view.listEmpty.gameObject.SetActive(visible.Count == 0);
            view.listEmpty.text = Filter == InventoryStationRecipeFilter.Pinned
                ? "No pinned recipes. Press Pin on a recipe to track it."
                : Filter == InventoryStationRecipeFilter.Craftable
                    ? "Nothing can be crafted with what you are carrying."
                    : "This station has no recipes.";
            Refresh();
            LinkNavigation();
        }

        private InventoryCraftRequest RequestFor(InventoryRecipeDefinition recipe) =>
            workbench.CreateRequest(recipe, 1, CurrentStation != null ? CurrentStation.StationType : null,
                CurrentStation != null ? CurrentStation.CurrentTier : 1, false, Reserved);

        private InventoryStationRecipeRow RowAt(int index)
        {
            while (rows.Count <= index)
            {
                InventoryStationRecipeRow row = InventoryStationWindowBuilder.CreateRecipeRow(view);
                row.button.onClick.AddListener(() => SelectRow(row));
                row.Focused += SelectRow;
                rows.Add(row);
            }

            return rows[index];
        }

        /// <summary>Redraws header, rows, details, and footer from current state.</summary>
        /// <summary>Takes a new theme. The window is rebuilt from it the next time it opens, or now when it is open.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (view != null) view.theme = value;
            if (view != null && view.promptBar != null) view.promptBar.ApplyTheme(value);
            if (Application.isPlaying && IsOpen) Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen || view == null) return;
            refreshing = true;
            try
            {
                RefreshHeader();
                RefreshRows();
                RefreshDetails();
                RefreshQueue();
            }
            finally
            {
                refreshing = false;
            }
        }

        private void RefreshHeader()
        {
            InventoryCraftingStation station = CurrentStation;
            view.title.text = station != null ? station.DisplayName : "Station";
            string tier = station != null ? $"Tier {Roman(station.CurrentTier)}" : string.Empty;
            view.subtitle.text = station != null && !string.IsNullOrWhiteSpace(station.Subtitle) ? $"{tier}  ·  {station.Subtitle}" : tier;
            bool crafting = ActiveTab == InventoryStationTabs.Craft;
            string[] chipLabels = crafting ? new[] { "All", "Craftable", "Pinned" } : new[] { "All", "Ready", string.Empty };
            for (int i = 0; i < view.filterChips.Length; i++)
            {
                view.filterChips[i].gameObject.SetActive(i < chipLabels.Length && chipLabels[i].Length > 0);
                view.filterChips[i].GetComponentInChildren<TMPro.TMP_Text>().text = i < chipLabels.Length ? chipLabels[i] : string.Empty;
                bool on = (int)Filter == i;
                InventoryUIKit.SetColor(view.filterChips[i].GetComponent<Image>(), on ? WithAlpha(Accent, 0.14f) : Surface);
                InventoryUIKit.SetColor(view.filterChips[i].GetComponentInChildren<TMPro.TMP_Text>(), on ? Accent : Muted);
            }

            InventoryCurrencyDefinition currency = crafting
                ? selected?.CurrencyCosts.FirstOrDefault(value => value?.Currency != null)?.Currency
                : CurrentItemPreview?.Costs.Select(value => value.Currency).FirstOrDefault();
            InventoryCurrencyLedger ledger = workbench.Ledger;
            view.balance.text = currency != null && ledger != null
                ? $"{ledger.GetBalance(currency.CurrencyId):N0} {currency.DisplayName}"
                : string.Empty;
        }

        private void RefreshRows()
        {
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                RefreshItemRows();
                return;
            }

            InventoryRecipeBook book = workbench.RecipeBook;
            int tier = CurrentStation != null ? CurrentStation.CurrentTier : 1;
            foreach (InventoryStationRecipeRow row in rows)
            {
                if (!row.gameObject.activeSelf || row.recipe == null) continue;
                InventoryRecipeDefinition recipe = row.recipe;
                bool learned = book.IsLearned(recipe.RecipeId);
                bool tierLocked = tier < recipe.MinimumStationTier;
                InventoryCraftPreview preview = workbench.Crafting.Preview(RequestFor(recipe));
                row.title.text = learned ? recipe.DisplayName : "Unknown recipe";
                row.icon.sprite = recipe.Icon != null ? recipe.Icon : recipe.Output != null ? recipe.Output.Icon : null;
                row.icon.enabled = learned && row.icon.sprite != null;
                InventoryUIKit.SetColor(row.stripe, WithAlpha(Rarity(recipe.Rarity), learned && !tierLocked ? 1f : 0.35f));
                if (!learned) SetDetail(row, "Recipe not learned", Muted);
                else if (tierLocked) SetDetail(row, $"Needs a tier {Roman(recipe.MinimumStationTier)} station", Muted);
                else if (preview.MaximumCraftable > 0) SetDetail(row, $"Craft ×{preview.MaximumCraftable}", Gain);
                else SetDetail(row, preview.ReasonText, Loss);
                bool pinned = book.IsPinned(recipe.RecipeId);
                row.pin.gameObject.SetActive(true);
                row.pin.sprite = theme != null ? (pinned ? theme.DiamondFilled : theme.DiamondOutline) : null;
                InventoryUIKit.SetColor(row.pin, pinned ? Accent : Muted);
                row.newMarker.gameObject.SetActive(book.IsNew(recipe.RecipeId));
                InventoryUIKit.SetColor(row.title, learned && !tierLocked ? Primary : Muted);
            }
        }

        private void RefreshDetails()
        {
            if (ActiveTab != InventoryStationTabs.Craft)
            {
                RefreshItemDetails();
                return;
            }

            CurrentItemPreview = null;
            view.pinChip.gameObject.SetActive(true);
            view.quantityMinus.gameObject.SetActive(true);
            view.quantityPlus.gameObject.SetActive(true);
            view.quantityValue.gameObject.SetActive(true);
            view.quantityMax.gameObject.SetActive(true);
            SizeValueLabel(false);
            view.ingredientsLabel.text = "Ingredients";
            view.outputsLabel.text = "Output";
            bool has = selected != null;
            view.window.Find("Details").gameObject.SetActive(has);
            if (!has) return;

            InventoryRecipeBook book = workbench.RecipeBook;
            InventoryCraftPreview preview = Preview(quantity);
            CurrentPreview = preview;
            if (!book.IsLearned(selected.RecipeId))
            {
                RefreshUnknownRecipe();
                return;
            }

            view.ingredientsLabel.gameObject.SetActive(true);
            view.outputsLabel.gameObject.SetActive(true);
            InventoryPaletteColor rarity = Rarity(selected.Rarity);
            InventoryItemDefinition output = selected.Output;
            string category = output != null ? CategoryLabel(output.Category, false) : "Recipe";
            view.meta.text = $"{category}  ·  <color=#{ColorUtility.ToHtmlStringRGB(rarity)}>{selected.Rarity}</color>";
            view.meta.richText = true;
            bool pinned = book.IsPinned(selected.RecipeId);
            view.pinChipLabel.text = pinned ? "Pinned to HUD" : "Pin to HUD";
            InventoryUIKit.SetColor(view.pinChipLabel, pinned ? Accent : Muted);
            view.pinChipDiamond.sprite = theme != null ? (pinned ? theme.DiamondFilled : theme.DiamondOutline) : null;
            InventoryUIKit.SetColor(view.pinChipDiamond, pinned ? Accent : Muted);
            InventoryUIKit.SetColor(view.accentBar, rarity);
            view.icon.sprite = selected.Icon != null ? selected.Icon : output != null ? output.Icon : null;
            view.icon.enabled = view.icon.sprite != null;
            view.detailTitle.text = selected.DisplayName;
            view.description.text = selected.Description;

            int line = 0;
            foreach (InventoryIngredientStatus ingredient in preview.Ingredients)
            {
                InventoryStationLineRow row = Line(ingredientLines, view.ingredientsRoot, true, line++);
                row.icon.sprite = ingredient.Item.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = ingredient.Item.DisplayName;
                row.detail.text = $"You have {ingredient.Have}";
                row.tally.SetTally(ingredient.Have, ingredient.Need);
                row.Ingredient.Item = ingredient.Item;
                row.Ingredient.Have = ingredient.Have;
                row.Ingredient.Need = ingredient.Need;
            }

            foreach (InventoryCurrencyCostStatus cost in preview.CurrencyCosts)
            {
                InventoryStationLineRow row = Line(ingredientLines, view.ingredientsRoot, true, line++);
                row.icon.sprite = cost.Currency.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = cost.Currency.DisplayName;
                row.detail.text = $"Balance {cost.Balance:N0}";
                row.tally.SetTally((int)Math.Min(int.MaxValue, cost.Balance), (int)Math.Min(int.MaxValue, cost.Amount));
            }

            Trim(ingredientLines, line);

            line = 0;
            foreach (InventoryOutputPreview entry in preview.Outputs)
            {
                InventoryStationLineRow row = Line(outputLines, view.outputsRoot, false, line++);
                row.Output = entry.Item;
                row.icon.sprite = entry.Item.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = entry.Item.DisplayName;
                row.detail.text = entry.IsByproduct ? "Byproduct" : "Result";
                row.value.text = entry.IsByproduct
                    ? $"{entry.Chance:P0} · {entry.MinimumQuantity}{(entry.MaximumQuantity > entry.MinimumQuantity ? "–" + entry.MaximumQuantity : string.Empty)}"
                    : $"×{entry.MaximumQuantity}";
                InventoryUIKit.SetColor(row.value, entry.IsByproduct ? Info : Accent);
            }

            Trim(outputLines, line);

            var facts = new List<string>
            {
                $"{PresentationLabel(selected)}  ·  {preview.Duration:0.#} s",
                $"{(CurrentStation != null ? CurrentStation.DisplayName : "Station")}  ·  tier {Roman(CurrentStation != null ? CurrentStation.CurrentTier : 1)}"
            };
            if (preview.Xp > 0) facts.Add($"+{preview.Xp} XP");
            view.facts.text = string.Join("\n", facts);

            bool queues = SelectedQueues;
            InventoryCraftQueue queue = queues ? Queue : null;
            bool queueFull = queue != null && queue.Jobs.Count >= CurrentStation.StationType.QueueSlots;
            // Queued outputs go to the station tray, so backpack space does not limit them.
            bool canStart = preview.CanCraft || queues && preview.BlockReason == InventoryStationBlockReason.InventoryFull;

            bool running = minigame.IsRunning;
            view.minigameRoot.SetActive(running);
            view.reasonBox.SetActive(!running && !canStart);
            view.reasonText.text = preview.ReasonText;
            if (running) LayoutMinigame();

            int maximum = queues ? QueueMaximum(preview) : preview.MaximumCraftable;
            view.quantityValue.text = quantity.ToString();
            view.quantityMinus.interactable = !running && quantity > 1;
            view.quantityPlus.interactable = !running && quantity < maximum;
            view.quantityMax.interactable = !running && maximum > 1;
            view.quantityMax.GetComponentInChildren<TMPro.TMP_Text>().text = $"Max {Mathf.Max(0, maximum)}";
            SizeBulkButton(null);
            view.costText.text = preview.CurrencyCosts.Count == 0
                ? "No currency cost"
                : "Cost " + string.Join("  ", preview.CurrencyCosts.Select(cost =>
                    $"<color=#{ColorUtility.ToHtmlStringRGB(cost.IsShort ? Loss : Accent)}>{cost.Amount:N0} {cost.Currency.DisplayName}</color>"));

            bool holds = selected.Presentation == InventoryCraftPresentation.Hold || selected.Presentation == InventoryCraftPresentation.Timed;
            view.craftButton.Duration = running || !holds ? 0f : holdSeconds;
            view.craftButton.interactable = running || canStart && !queueFull;
            view.craftLabel.text = running ? "Stop"
                : !canStart ? ShortReason(preview.BlockReason)
                : queueFull ? ShortReason(InventoryStationBlockReason.QueueFull)
                : queues ? (quantity > 1 ? $"Hold to queue ×{quantity}" : "Hold to queue")
                : selected.Presentation == InventoryCraftPresentation.Minigame && selected.CookingPolicy != InventoryCookingPolicy.InstantChance
                    ? (quantity > 1 ? $"Start ×{quantity}" : "Start")
                    : holds ? (quantity > 1 ? $"Hold to craft ×{quantity}" : "Hold to craft")
                    : quantity > 1 ? $"Craft ×{quantity}" : "Craft";
            view.promptBar.SetEntries(PromptEntries(running, holds, queues));
        }

        /// <summary>An unlearned recipe keeps its secrets: no name, ingredients, output, or cost until it is learned.</summary>
        private void RefreshUnknownRecipe()
        {
            view.meta.text = "Unknown recipe";
            view.pinChip.gameObject.SetActive(false);
            InventoryUIKit.SetColor(view.accentBar, Muted);
            view.icon.enabled = false;
            view.detailTitle.text = "Unknown recipe";
            view.description.text = "You have not learned this recipe yet. Find or buy its recipe to learn it; then its ingredients and result appear here.";
            view.ingredientsLabel.gameObject.SetActive(false);
            view.outputsLabel.gameObject.SetActive(false);
            Trim(ingredientLines, 0);
            Trim(outputLines, 0);
            view.facts.text = string.Empty;
            view.minigameRoot.SetActive(false);
            view.reasonBox.SetActive(true);
            view.reasonText.text = "Recipe not learned.";
            view.quantityMinus.gameObject.SetActive(false);
            view.quantityPlus.gameObject.SetActive(false);
            view.quantityValue.gameObject.SetActive(false);
            view.quantityMax.gameObject.SetActive(false);
            view.costText.text = string.Empty;
            view.craftButton.Duration = 0f;
            view.craftButton.interactable = false;
            view.craftLabel.text = ShortReason(InventoryStationBlockReason.NotLearned);
            view.promptBar.SetEntries(PromptEntries(false, false).Where(entry => entry.id == "filter" || entry.id == "tabs" || entry.id == "close"));
        }

        private static int QueueMaximum(InventoryCraftPreview preview)
        {
            if (preview.Recipe == null || preview.Recipe.PreserveInstance) return 0;
            long maximum = 99;
            foreach (InventoryIngredientStatus ingredient in preview.Ingredients)
                if (preview.Quantity > 0 && ingredient.Need > 0) maximum = Math.Min(maximum, ingredient.Have / (ingredient.Need / preview.Quantity));
            foreach (InventoryCurrencyCostStatus cost in preview.CurrencyCosts)
                if (preview.Quantity > 0 && cost.Amount > 0) maximum = Math.Min(maximum, cost.Balance / (cost.Amount / preview.Quantity));
            return (int)Math.Max(0, maximum);
        }

        private void RefreshQueue()
        {
            if (view.queueRoot == null) return;
            bool show = StationHasQueue && ActiveTab == InventoryStationTabs.Craft;
            if (view.queueRoot.gameObject.activeSelf != show)
            {
                view.queueRoot.gameObject.SetActive(show);
                var scroll = (RectTransform)view.listScroll.transform;
                scroll.offsetMin = new Vector2(scroll.offsetMin.x, show ? InventoryStationWindowBuilder.QueueHeight + 12f : 0f);
            }

            int shown = 0;
            if (show)
            {
                InventoryCraftQueue queue = Queue;
                int slots = CurrentStation.StationType.QueueSlots;
                view.queueTitle.text = $"Queue  {queue.Jobs.Count} / {slots}";
                int tray = queue.TrayItemCount;
                view.collectLabel.text = tray > 0 ? $"Collect {tray}" : "Collect all";
                view.collectButton.interactable = tray > 0;
                shown = Mathf.Min(queue.Jobs.Count, MaxQueueRows);
                for (int i = 0; i < shown; i++)
                {
                    InventoryCraftJob job = queue.Jobs[i];
                    InventoryStationQueueRow row = QueueRowAt(i);
                    row.gameObject.SetActive(true);
                    row.jobId = job.JobId;
                    row.title.text = $"{job.Recipe.DisplayName}  {job.UnitsDone} / {job.UnitsTotal}";
                    row.detail.text = i == 0 && queue.IsPaused ? "Tray full" : (i == 0 ? string.Empty : "Waiting · ") + Clock(job.SecondsRemaining);
                    InventoryUIKit.SetColor(row.detail, i == 0 && queue.IsPaused ? Loss : Muted);
                    row.fill.anchorMax = new Vector2(i == 0 ? job.UnitFraction : 0f, 1f);
                }

                view.queueEmpty.text = queue.Jobs.Count > 0 ? string.Empty
                    : tray > 0 ? "Finished items are waiting in the tray."
                    : "Timed recipes queue here and keep working while you are away.";
            }

            for (int i = shown; i < queueRows.Count; i++) queueRows[i].gameObject.SetActive(false);
            if (shown != linkedQueueRows) LinkNavigation();
        }

        private const int MaxQueueRows = 3;

        private InventoryStationQueueRow QueueRowAt(int index)
        {
            while (queueRows.Count <= index)
            {
                InventoryStationQueueRow row = InventoryStationWindowBuilder.CreateQueueRow(view);
                row.cancelButton.onClick.AddListener(() => CancelOrder(row.jobId));
                queueRows.Add(row);
            }

            return queueRows[index];
        }

        /// <summary>Remaining time as "12 s" or "3:05".</summary>
        public static string Clock(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0.0, seconds));
            return total < 60 ? $"{total} s" : $"{total / 60}:{total % 60:00}";
        }

        private IEnumerable<InventoryPromptEntry> PromptEntries(bool running, bool holds, bool queues = false)
        {
            yield return new InventoryPromptEntry("craft", running ? "Stop" : queues ? "Hold to queue" : holds ? "Hold to craft" : "Craft", "Enter", "A")
                .WithCommands(InventoryInputCommand.Submit);
            if (!running)
            {
                yield return new InventoryPromptEntry("pin", "Pin", "T", "Y", InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.Pin);
                yield return new InventoryPromptEntry("filter", "Filter", "R", "X", InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.Secondary);
                yield return new InventoryPromptEntry("quantity", "Quantity", "[ ]", "LT RT", InventoryPromptGlyphStyle.Shoulder)
                    .WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            }

            if (!running && tabOrder.Count > 1)
                yield return new InventoryPromptEntry("tabs", "Tabs", "Q E", "LB RB", InventoryPromptGlyphStyle.Shoulder)
                    .WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("close", running ? "Cancel" : "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
                .WithCommands(InventoryInputCommand.Cancel);
        }

        private void LayoutMinigame()
        {
            view.perfectZone.anchorMin = new Vector2(minigame.WindowStart, 0f);
            view.perfectZone.anchorMax = new Vector2(minigame.WindowEnd, 1f);
            view.perfectZone.offsetMin = view.perfectZone.offsetMax = Vector2.zero;
            view.marker.anchorMin = view.marker.anchorMax = new Vector2(minigame.Normalized, 0.5f);
            view.marker.anchoredPosition = Vector2.zero;
            view.minigameHint.text = minigame.IsInsideWindow
                ? "Now — stop inside the gold zone for a perfect result."
                : "Stop the marker inside the gold zone for a perfect result.";
        }

        private void LinkNavigation()
        {
            bool queue = view.queueGroup != null && view.queueRoot.gameObject.activeSelf;
            linkedQueueRows = queueRows.Count(row => row.gameObject.activeSelf);
            view.chipsGroup.SetExternalGroups(null, view.listGroup, null, null);
            view.listGroup.SetExternalGroups(view.chipsGroup, queue ? view.queueGroup : null, null, view.footerGroup);
            view.footerGroup.SetExternalGroups(null, null, view.listGroup, null);
            if (view.queueGroup != null) view.queueGroup.SetExternalGroups(view.listGroup, null, null, view.footerGroup);
            InventoryUINavigationCoordinator coordinator = view.GetComponentInParent<InventoryUINavigationCoordinator>();
            if (coordinator != null) coordinator.RebuildNow();
            else
            {
                view.chipsGroup.Rebuild();
                view.listGroup.Rebuild();
                view.footerGroup.Rebuild();
                view.queueGroup?.Rebuild();
            }
        }

        private Selectable FirstSelectable()
        {
            InventoryStationRecipeRow row = rows.FirstOrDefault(value => value.gameObject.activeSelf && value.recipe == selected)
                                            ?? rows.FirstOrDefault(value => value.gameObject.activeSelf);
            return row != null ? row.button : (Selectable)view.craftButton;
        }

        // ─── Item tabs ──────────────────────────────────────────────────────────────────────────────────────────

        private InventoryStationItemTab CurrentItemTab => itemTabs.FirstOrDefault(value => value.Tab == ActiveTab);

        private InventoryStationTabContext TabContext => new InventoryStationTabContext
        {
            Workbench = workbench,
            Station = CurrentStation,
            IsReserved = Reserved,
            Random = random
        };

        public void SetTab(InventoryStationTabs tab)
        {
            if (!IsOpen || !tabOrder.Contains(tab) || tab == ActiveTab) return;
            minigame.Cancel();
            view.craftButton.CancelHold();
            Disarm();
            ActiveTab = tab;
            Filter = InventoryStationRecipeFilter.All;
            optionIndex = 0;
            selectedSlot = -1;
            selectedInstance = null;
            UpdateTabVisuals();
            RebuildList();
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (EventSystem.current != null && (focused == null || !focused.activeInHierarchy) && FirstSelectable() != null)
                EventSystem.current.SetSelectedGameObject(FirstSelectable().gameObject);
        }

        public void CycleTab(int direction)
        {
            if (tabOrder.Count < 2) return;
            int index = tabOrder.IndexOf(ActiveTab);
            SetTab(tabOrder[(index + (direction < 0 ? -1 : 1) + tabOrder.Count) % tabOrder.Count]);
        }

        public void SelectItem(int slotIndex)
        {
            if (slotIndex == selectedSlot || Inventory == null) return;
            selectedSlot = slotIndex;
            selectedInstance = slotIndex >= 0 ? Inventory.GetSlot(slotIndex)?.InstanceId : null;
            optionIndex = 0;
            Disarm();
            Refresh();
        }

        public void CycleOption(int delta)
        {
            InventoryStationItemTab tab = CurrentItemTab;
            if (tab == null || selectedSlot < 0) return;
            IReadOnlyList<string> options = tab.Options(TabContext, selectedSlot);
            if (options.Count < 2) return;
            optionIndex = (optionIndex + (delta < 0 ? -1 : 1) + options.Count) % options.Count;
            Disarm();
            Refresh();
        }

        /// <summary>Runs the open tab's operation on the selected item. Irreversible operations need a second press.</summary>
        public InventoryStationOperationResult ActivateItem()
        {
            InventoryStationItemTab tab = CurrentItemTab;
            if (!IsOpen || tab == null || selectedSlot < 0)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "Select an item first.");
            InventoryStationTabContext context = TabContext;
            InventoryItemOperationPreview preview = tab.Preview(context, selectedSlot, optionIndex);
            if (!preview.CanExecute)
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Format("inventory-v3.station.cannot-verb", "Cannot {0}", tab.Verb.ToLowerInvariant()), preview.ReasonText);
                Refresh();
                return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            }

            if (preview.RequiresConfirmation && !confirmArmed)
            {
                bulkArmed = false;
                confirmArmed = true;
                Refresh();
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NeedsConfirmation, "Press again to confirm.");
            }

            InventoryUpgradeReportBuilder capture = BeginUpgradeReport(tab, context, preview);
            return Report(tab, tab.Execute(context, selectedSlot, optionIndex), capture);
        }

        /// <summary>The kind of upgrade popup an item tab produces, or null for tabs without one (salvage, repair, custom).</summary>
        private static InventoryUpgradeKind? UpgradeKindOf(InventoryStationItemTab tab)
        {
            if (tab is InventoryStationEnhanceTab) return InventoryUpgradeKind.Enhance;
            if (tab is InventoryStationEnchantTab) return InventoryUpgradeKind.Enchant;
            if (tab is InventoryStationSocketTab) return InventoryUpgradeKind.Socket;
            return null;
        }

        private InventoryUpgradeReportBuilder BeginUpgradeReport(InventoryStationItemTab tab, InventoryStationTabContext context,
            InventoryItemOperationPreview preview)
        {
            InventoryUpgradeKind? kind = UpgradeKindOf(tab);
            return kind.HasValue
                ? InventoryUpgradeReportBuilder.Begin(kind.Value, context.Inventory, selectedSlot, context.Rules, preview, workbench?.EnhancementProfile)
                : null;
        }

        /// <summary>Runs the open tab's bulk action (Salvage all, Repair all), confirming first when it asks to.</summary>
        public InventoryStationOperationResult ActivateBulk()
        {
            InventoryStationItemTab tab = CurrentItemTab;
            InventoryStationTabContext context = TabContext;
            if (!IsOpen || tab == null || tab.BulkLabel(context) == null)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "This tab has no bulk action.");
            InventoryItemOperationPreview preview = tab.PreviewBulk(context);
            if (preview == null || !preview.CanExecute)
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Format("inventory-v3.station.cannot-verb", "Cannot {0}", tab.Verb.ToLowerInvariant()), preview?.ReasonText);
                return InventoryStationOperationResult.Failure(preview?.BlockReason ?? InventoryStationBlockReason.InvalidRequest, preview?.ReasonText);
            }

            if (preview.RequiresConfirmation && !bulkArmed)
            {
                confirmArmed = false;
                bulkArmed = true;
                Refresh();
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NeedsConfirmation, "Press again to confirm.");
            }

            return Report(tab, tab.ExecuteBulk(context));
        }

        private InventoryStationOperationResult Report(InventoryStationItemTab tab, InventoryStationOperationResult result,
            InventoryUpgradeReportBuilder capture = null)
        {
            Disarm();
            InventoryUpgradeReport upgrade = result.Succeeded ? capture?.Complete(Inventory, result) : null;
            if (upgrade != null)
            {
                // Told after the list is rebuilt (below), so the popup returns focus to the right row when it closes.
            }
            else if (result.Succeeded)
            {
                string body = result.Produced.Count > 0
                    ? string.Join(", ", result.Produced.GroupBy(value => value.Item).Select(group => $"{group.Key.DisplayName} ×{group.Sum(value => value.Quantity)}"))
                    : result.Message;
                notifications?.Notify(InventoryNotificationKind.Success, result.Message, body);
            }
            else
            {
                notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Format("inventory-v3.station.cannot-verb", "Cannot {0}", tab.Verb.ToLowerInvariant()), result.Message);
            }

            ItemOperated?.Invoke(result);
            RebuildList();
            KeepFocusOnTheSelectedItem();
            if (upgrade != null)
            {
                upgrade.Source = InventoryUpgradeSource.Station;
                // The popup shows it; without one (switched off, or no popup on this canvas) a toast tells the player.
                if (!InventoryUpgradeFeed.For(workbench != null ? workbench.Controller : null).Publish(upgrade))
                    notifications?.Notify(new InventoryNotificationRequest(UpgradeToastKind(upgrade), result.Message, result.Message)
                    {
                        Category = InventoryNotificationCategory.Upgrades,
                        Item = upgrade.Item
                    });
            }
            return result;
        }

        /// <summary>
        /// After an operation the action button can become unusable (the item now has that enchantment, or is at its
        /// highest level), or nothing has focus. Focus then moves to the item's own row instead of falling back to the
        /// first row, which would select a different item.
        /// </summary>
        private void KeepFocusOnTheSelectedItem()
        {
            if (EventSystem.current == null || view == null || view.craftButton == null) return;
            GameObject focused = EventSystem.current.currentSelectedGameObject;
            bool lost = focused == null || !focused.activeInHierarchy;
            bool stuck = focused == view.craftButton.gameObject && (CurrentItemPreview == null || !CurrentItemPreview.CanExecute);
            if (!lost && !stuck) return;
            InventoryStationRecipeRow row = rows.FirstOrDefault(value => value != null && value.gameObject.activeInHierarchy &&
                                                                         value.recipe == null && value.slotIndex == selectedSlot);
            if (row != null && row.button != null) EventSystem.current.SetSelectedGameObject(row.button.gameObject);
        }

        /// <summary>A failed roll is reported as a warning (an error when the item was destroyed), never as a success.</summary>
        public static InventoryNotificationKind UpgradeToastKind(InventoryUpgradeReport report) =>
            report == null ? InventoryNotificationKind.Success
            : report.IsDestroyed ? InventoryNotificationKind.Error
            : report.IsFailure ? InventoryNotificationKind.Warning
            : InventoryNotificationKind.Success;

        private void Disarm()
        {
            confirmArmed = false;
            bulkArmed = false;
        }

        private void SelectRow(InventoryStationRecipeRow row)
        {
            if (row == null) return;
            if (row.recipe != null) SelectRecipe(row.recipe);
            else if (row.slotIndex >= 0) SelectItem(row.slotIndex);
        }

        private void BuildTabs()
        {
            tabOrder.Clear();
            InventoryStationType type = CurrentStation != null ? CurrentStation.StationType : null;
            if (type == null || type.Offers(InventoryStationTabs.Craft)) tabOrder.Add(InventoryStationTabs.Craft);
            foreach (InventoryStationItemTab tab in itemTabs.OrderBy(value => (int)value.Tab))
                if (type != null && type.Offers(tab.Tab)) tabOrder.Add(tab.Tab);
            if (tabOrder.Count == 0) tabOrder.Add(InventoryStationTabs.Craft);

            // Remove tabs baked before tabs were managed here.
            foreach (Transform child in view.tabsRoot.Cast<Transform>().ToList())
                if (!tabButtons.Any(button => button != null && button.transform == child)) Destroy(child.gameObject);
            while (tabButtons.Count < tabOrder.Count)
            {
                int index = tabButtons.Count;
                Button button = InventoryStationWindowBuilder.CreateTab(view, "Tab");
                button.onClick.AddListener(() => { if (index < tabOrder.Count) SetTab(tabOrder[index]); });
                tabButtons.Add(button);
            }

            for (int i = 0; i < tabButtons.Count; i++)
            {
                bool show = i < tabOrder.Count;
                tabButtons[i].gameObject.SetActive(show);
                if (!show) continue;
                string label = TabLabel(tabOrder[i]);
                tabButtons[i].GetComponentInChildren<TMPro.TMP_Text>().text = label;
                LayoutElement element = tabButtons[i].GetComponent<LayoutElement>();
                if (element != null) element.preferredWidth = 36f + label.Length * 13f;
            }

            UpdateTabVisuals();
        }

        private string TabLabel(InventoryStationTabs tab) =>
            tab == InventoryStationTabs.Craft ? "Craft" : itemTabs.FirstOrDefault(value => value.Tab == tab)?.Label ?? tab.ToString();

        private void UpdateTabVisuals()
        {
            for (int i = 0; i < tabButtons.Count && i < tabOrder.Count; i++)
            {
                bool on = tabOrder[i] == ActiveTab;
                Transform underline = tabButtons[i].transform.Find("Underline");
                if (underline != null) underline.gameObject.SetActive(on);
                InventoryUIKit.SetColor(tabButtons[i].GetComponentInChildren<TMPro.TMP_Text>(), on ? Accent : Muted);
            }
        }

        private void ClearHeaders()
        {
            foreach (GameObject header in headers)
            {
                if (header == null) continue;
                header.transform.SetParent(null, false);
                Destroy(header);
            }

            headers.Clear();
        }

        private void RebuildItemList()
        {
            InventoryStationItemTab tab = CurrentItemTab;
            InventoryStationTabContext context = TabContext;
            InventoryContainer inventory = Inventory;
            visible.Clear();
            visibleSlots.Clear();
            var candidates = new List<int>();
            for (int i = 0; inventory != null && tab != null && i < inventory.Capacity; i++)
            {
                InventorySlotState slot = inventory.GetSlot(i);
                if (!tab.Lists(slot, context)) continue;
                if (Filter == InventoryStationRecipeFilter.Craftable && !tab.Preview(context, i, 0).CanExecute) continue;
                candidates.Add(i);
            }

            visibleSlots.AddRange(candidates
                .OrderBy(index => (int)inventory.GetSlot(index).Definition.Category)
                .ThenBy(index => inventory.GetSlot(index).Definition.DisplayName, StringComparer.CurrentCultureIgnoreCase));
            ClearHeaders();
            int rowIndex = 0;
            InventoryItemCategory? category = null;
            foreach (int index in visibleSlots)
            {
                InventoryItemCategory next = inventory.GetSlot(index).Definition.Category;
                if (category != next)
                {
                    category = next;
                    RectTransform header = InventoryStationWindowBuilder.CreateCategoryHeader(view, CategoryLabel(next));
                    header.SetSiblingIndex(rowIndex + headers.Count);
                    headers.Add(header.gameObject);
                }

                InventoryStationRecipeRow row = RowAt(rowIndex++);
                row.transform.SetSiblingIndex(rowIndex - 1 + headers.Count);
                row.recipe = null;
                row.slotIndex = index;
                row.gameObject.SetActive(true);
            }

            for (int i = rowIndex; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
            int kept = !string.IsNullOrEmpty(selectedInstance) && inventory != null ? inventory.FindByInstanceId(selectedInstance) : selectedSlot;
            selectedSlot = visibleSlots.Contains(kept) ? kept : visibleSlots.Count > 0 ? visibleSlots[0] : -1;
            selectedInstance = selectedSlot >= 0 ? inventory.GetSlot(selectedSlot).InstanceId : null;
            view.listEmpty.gameObject.SetActive(visibleSlots.Count == 0);
            view.listEmpty.text = Filter == InventoryStationRecipeFilter.Craftable && tab != null
                ? $"Nothing is ready to {tab.Verb.ToLowerInvariant()}."
                : tab?.EmptyText ?? string.Empty;
            Refresh();
            LinkNavigation();
        }

        private void RefreshItemRows()
        {
            InventoryStationItemTab tab = CurrentItemTab;
            InventoryStationTabContext context = TabContext;
            foreach (InventoryStationRecipeRow row in rows)
            {
                if (!row.gameObject.activeSelf || row.slotIndex < 0 || tab == null) continue;
                InventorySlotState slot = Inventory.GetSlot(row.slotIndex);
                if (slot == null || slot.IsEmpty) continue;
                InventoryItemOperationPreview preview = tab.Preview(context, row.slotIndex, 0);
                row.title.text = InventoryItemPresentation.DisplayName(slot, context.Rules);
                InventoryUIKit.SetColor(row.title, Primary);
                row.icon.sprite = slot.Definition.Icon;
                row.icon.enabled = row.icon.sprite != null;
                InventoryUIKit.SetColor(row.stripe, Rarity(slot.Definition.Rarity));
                SetDetail(row, preview.CanExecute ? tab.ReadyText(preview) : preview.ReasonText, preview.CanExecute ? Gain : Muted);
                row.pin.gameObject.SetActive(false);
                row.newMarker.gameObject.SetActive(false);
            }
        }

        private void RefreshItemDetails()
        {
            InventoryStationItemTab tab = CurrentItemTab;
            InventorySlotState slot = selectedSlot >= 0 && Inventory != null ? Inventory.GetSlot(selectedSlot) : null;
            bool has = tab != null && slot != null && !slot.IsEmpty;
            view.window.Find("Details").gameObject.SetActive(has);
            if (!has)
            {
                CurrentItemPreview = null;
                return;
            }

            InventoryStationTabContext context = TabContext;
            IReadOnlyList<string> options = tab.Options(context, selectedSlot);
            optionIndex = options.Count == 0 ? 0 : Mathf.Clamp(optionIndex, 0, options.Count - 1);
            InventoryItemOperationPreview single = tab.Preview(context, selectedSlot, optionIndex);
            InventoryItemOperationPreview preview = bulkArmed ? tab.PreviewBulk(context) ?? single : single;
            CurrentItemPreview = single;
            InventoryItemDefinition item = slot.Definition;
            InventoryPaletteColor rarity = Rarity(item.Rarity);
            view.meta.text = $"{CategoryLabel(item.Category, false)}  ·  <color=#{ColorUtility.ToHtmlStringRGB(rarity)}>{item.Rarity}</color>";
            view.meta.richText = true;
            view.pinChip.gameObject.SetActive(false);
            InventoryUIKit.SetColor(view.accentBar, rarity);
            view.icon.sprite = item.Icon;
            view.icon.enabled = view.icon.sprite != null;
            view.detailTitle.text = InventoryItemPresentation.DisplayName(slot, context.Rules);
            view.description.text = tab.Describe(single);
            view.ingredientsLabel.gameObject.SetActive(true);
            view.outputsLabel.gameObject.SetActive(true);
            view.ingredientsLabel.text = bulkArmed ? "Total cost" : "Cost";
            view.outputsLabel.text = bulkArmed ? "Total " + tab.ResultLabel.ToLowerInvariant() : tab.ResultLabel;

            int line = 0;
            foreach (InventoryIngredientStatus material in preview.Materials)
            {
                InventoryStationLineRow row = Line(ingredientLines, view.ingredientsRoot, true, line++);
                row.icon.sprite = material.Item.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = material.Item.DisplayName;
                row.detail.text = $"You have {material.Have}";
                row.tally.SetTally(material.Have, material.Need);
                row.Ingredient.Item = material.Item;
                row.Ingredient.Have = material.Have;
                row.Ingredient.Need = material.Need;
            }

            foreach (InventoryCurrencyCostStatus cost in preview.Costs)
            {
                InventoryStationLineRow row = Line(ingredientLines, view.ingredientsRoot, true, line++);
                row.icon.sprite = cost.Currency.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = cost.Currency.DisplayName;
                row.detail.text = $"Balance {cost.Balance:N0}";
                row.tally.SetTally((int)Math.Min(int.MaxValue, cost.Balance), (int)Math.Min(int.MaxValue, cost.Amount));
            }

            Trim(ingredientLines, line);
            line = 0;
            foreach (InventoryOutputPreview entry in preview.Outputs)
            {
                InventoryStationLineRow row = Line(outputLines, view.outputsRoot, false, line++);
                row.Output = entry.Item;
                row.icon.sprite = entry.Item.Icon;
                row.icon.enabled = row.icon.sprite != null;
                row.title.text = entry.Item.DisplayName;
                row.detail.text = entry.Chance < 1f ? $"{entry.Chance:P0} chance" : "Guaranteed";
                row.value.text = entry.MaximumQuantity > entry.MinimumQuantity
                    ? $"×{entry.MinimumQuantity}–{entry.MaximumQuantity}" : $"×{entry.MaximumQuantity}";
                InventoryUIKit.SetColor(row.value, entry.IsByproduct ? Info : Accent);
            }

            Trim(outputLines, line);
            var facts = new List<string>(preview.Facts);
            if (preview.SuccessChance < 1f) facts.Add($"Success chance {preview.SuccessChance:P0}");
            foreach (string warning in preview.Warnings.Distinct())
                facts.Add($"<color=#{ColorUtility.ToHtmlStringRGB(Loss)}>{warning}</color>");
            view.facts.text = string.Join("\n", facts);
            view.minigameRoot.SetActive(false);

            bool armed = AwaitingConfirmation;
            view.reasonBox.SetActive(armed || !preview.CanExecute);
            view.reasonText.text = armed
                ? "Press again to confirm. " + (preview.Warnings.Count > 0 ? string.Join(" ", preview.Warnings.Distinct()) : "This cannot be undone.")
                : preview.ReasonText;

            bool choosing = options.Count > 0;
            view.quantityMinus.gameObject.SetActive(choosing);
            view.quantityPlus.gameObject.SetActive(choosing);
            view.quantityValue.gameObject.SetActive(choosing);
            SizeValueLabel(choosing);
            if (choosing)
            {
                view.quantityValue.text = options[optionIndex];
                view.quantityMinus.interactable = view.quantityPlus.interactable = options.Count > 1;
            }

            string bulk = tab.BulkLabel(context);
            view.quantityMax.gameObject.SetActive(bulk != null);
            if (bulk != null)
            {
                InventoryItemOperationPreview bulkPreview = tab.PreviewBulk(context);
                view.quantityMax.interactable = bulkPreview != null && bulkPreview.CanExecute;
                view.quantityMax.GetComponentInChildren<TMPro.TMP_Text>().text = bulkArmed ? "Confirm" : bulk;
                SizeBulkButton(bulk);
            }

            view.costText.text = single.Costs.Count == 0
                ? string.Empty
                : "Cost " + string.Join("  ", single.Costs.Select(cost =>
                    $"<color=#{ColorUtility.ToHtmlStringRGB(cost.IsShort ? Loss : Accent)}>{cost.Amount:N0} {cost.Currency.DisplayName}</color>"));
            view.craftButton.Duration = confirmArmed ? 0f : tab.HoldSeconds;
            view.craftButton.interactable = single.CanExecute;
            view.craftLabel.text = !single.CanExecute ? ShortReason(single.BlockReason)
                : confirmArmed ? $"Confirm {tab.Verb.ToLowerInvariant()}"
                : tab.HoldSeconds > 0f ? $"Hold to {tab.Verb.ToLowerInvariant()}" : tab.ActionLabel(context, selectedSlot, optionIndex);
            view.promptBar.SetEntries(ItemPromptEntries(tab, choosing));
        }

        /// <summary>The Max button doubles as the bulk action in item tabs ("Salvage all up to Uncommon"); it fits its label.</summary>
        private void SizeBulkButton(string label)
        {
            var element = view.quantityMax.GetComponent<LayoutElement>();
            if (element == null) return;
            element.preferredWidth = element.minWidth = string.IsNullOrEmpty(label) ? 90f : Mathf.Max(90f, 36f + label.Length * 10.5f);
        }

        /// <summary>The quantity label doubles as the choice label in item tabs, which needs room for names.</summary>
        private void SizeValueLabel(bool choosing)
        {
            var element = view.quantityValue.GetComponent<LayoutElement>();
            if (element != null) element.preferredWidth = element.minWidth = choosing ? 320f : 64f;
            view.quantityValue.fontSize = choosing ? 19f : 28f;
        }

        private IEnumerable<InventoryPromptEntry> ItemPromptEntries(InventoryStationItemTab tab, bool choosing)
        {
            yield return new InventoryPromptEntry("craft", confirmArmed ? "Confirm" : tab.Verb, "Enter", "A")
                .WithCommands(InventoryInputCommand.Submit);
            if (choosing)
                yield return new InventoryPromptEntry("option", "Choose", "[ ]", "LT RT", InventoryPromptGlyphStyle.Shoulder)
                    .WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            yield return new InventoryPromptEntry("filter", "Filter", "R", "X", InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.Secondary);
            if (tabOrder.Count > 1)
                yield return new InventoryPromptEntry("tabs", "Tabs", "Q E", "LB RB", InventoryPromptGlyphStyle.Shoulder)
                    .WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("close", AwaitingConfirmation ? "Back" : "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
                .WithCommands(InventoryInputCommand.Cancel);
        }

        private void RunCraftedActions(InventoryItemDefinition output)
        {
            if (actor == null || selected == null) return;
            var context = new InventoryItemActionContext(output, null, Inventory, -1, actor, workbench.RecipeBook);
            foreach (InventoryItemAction action in selected.CraftedActions)
            {
                if (action != null && action.CanExecute(context, out _)) action.Execute(context);
            }
        }

        private InventoryStationLineRow Line(List<InventoryStationLineRow> pool, RectTransform parent, bool tally, int index)
        {
            while (pool.Count <= index)
            {
                InventoryStationLineRow created = InventoryStationWindowBuilder.CreateLineRow(view, parent, tally);
                if (tally)
                    InventoryTooltipTrigger.Attach(created.gameObject, InventoryTooltipKind.Ingredient,
                        () => created.Ingredient.Item != null ? created.Ingredient : null);
                else
                    InventoryTooltipTrigger.Attach(created.gameObject, InventoryTooltipKind.Item,
                        () => created.Output != null ? new InventorySlotState(created.Output, 1, created.Output.MaxDurability) : null);
                pool.Add(created);
            }
            InventoryStationLineRow row = pool[index];
            row.gameObject.SetActive(true);
            row.Ingredient.Item = null;
            row.Output = null;
            return row;
        }

        private readonly InventoryTooltipAction craftTooltip = new InventoryTooltipAction();

        // What stands between the player and the station's main button: each ingredient and cost, then any other reason.
        private object CraftTooltip()
        {
            craftTooltip.Clear();
            craftTooltip.Title = view != null && view.craftLabel != null && !string.IsNullOrEmpty(view.craftLabel.text)
                ? InventoryLocalization.Format("inventory-v3.tooltip.cant", "Can't {0}", view.craftLabel.text.ToLower(System.Globalization.CultureInfo.CurrentCulture))
                : InventoryLocalization.Get("inventory-v3.tooltip.cant-yet", "Can't do this yet");
            if (CurrentItemTab != null)
            {
                InventoryItemOperationPreview item = CurrentItemPreview;
                if (item == null) return null;
                craftTooltip.Subtitle = item.Item != null ? item.Item.DisplayName : null;
                InventoryTooltipBuilders.FillChecklist(craftTooltip, item.Materials, item.Costs, item.BlockReason, item.ReasonText);
            }
            else
            {
                InventoryCraftPreview recipe = CurrentPreview;
                if (recipe == null) return null;
                craftTooltip.Subtitle = recipe.Recipe != null ? recipe.Recipe.DisplayName : null;
                InventoryTooltipBuilders.FillChecklist(craftTooltip, recipe.Ingredients, recipe.CurrencyCosts, recipe.BlockReason, recipe.ReasonText);
            }
            return craftTooltip.Blocked ? craftTooltip : null;
        }

        private static void Trim(List<InventoryStationLineRow> pool, int used)
        {
            for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }

        private static void SetDetail(InventoryStationRecipeRow row, string text, InventoryPaletteColor color)
        {
            row.detail.text = text;
            InventoryUIKit.SetColor(row.detail, color);
        }

        private static string PresentationLabel(InventoryRecipeDefinition recipe)
        {
            switch (recipe.Presentation)
            {
                case InventoryCraftPresentation.Instant: return "Instant";
                case InventoryCraftPresentation.Hold: return "Hold to craft";
                case InventoryCraftPresentation.Timed: return "Timed";
                default: return recipe.CookingPolicy == InventoryCookingPolicy.InstantChance ? "Instant with a perfect chance" : "Timing minigame";
            }
        }

        private static string ShortReason(InventoryStationBlockReason reason)
        {
            switch (reason)
            {
                case InventoryStationBlockReason.NotLearned: return "Not learned";
                case InventoryStationBlockReason.StationTier: return "Station tier too low";
                case InventoryStationBlockReason.WrongStation: return "Not available here";
                case InventoryStationBlockReason.MissingItems: return "Missing ingredients";
                case InventoryStationBlockReason.Currency: return "Cannot afford";
                case InventoryStationBlockReason.InventoryFull: return "No room";
                case InventoryStationBlockReason.QueueFull: return "Queue full";
                case InventoryStationBlockReason.NotQueueable: return "Cannot queue";
                case InventoryStationBlockReason.NotEligible: return "Not possible";
                case InventoryStationBlockReason.Equipped: return "Equipped";
                default: return "Cannot craft";
            }
        }

        private static string CategoryLabel(InventoryItemCategory category, bool plural = true)
        {
            switch (category)
            {
                case InventoryItemCategory.Consumable: return plural ? "Consumables" : "Consumable";
                case InventoryItemCategory.Weapon: return plural ? "Weapons" : "Weapon";
                case InventoryItemCategory.Armour: return "Armour";
                case InventoryItemCategory.Resource: return plural ? "Resources" : "Resource";
                case InventoryItemCategory.KeyItem: return plural ? "Key items" : "Key item";
                case InventoryItemCategory.Recipe: return plural ? "Recipes" : "Recipe";
                default: return "General";
            }
        }

        public static string Roman(int value)
        {
            string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
            return value >= 1 && value <= numerals.Length ? numerals[value - 1] : value.ToString();
        }

        private InventoryPaletteColor Rarity(InventoryItemRarity rarity) => InventoryUIKitPalette.Rarity(theme, rarity);
        private InventoryPaletteColor Accent => InventoryUIKitPalette.Accent(theme);
        private InventoryPaletteColor Muted => InventoryUIKitPalette.Muted(theme);
        private InventoryPaletteColor Primary => InventoryUIKitPalette.Text(theme);
        private InventoryPaletteColor Gain => InventoryUIKitPalette.Gain(theme);
        private InventoryPaletteColor Loss => InventoryUIKitPalette.Loss(theme);
        private InventoryPaletteColor Info => InventoryUIKitPalette.Info(theme);
        private InventoryPaletteColor Surface => InventoryUIKitPalette.Slate(theme);
        private static InventoryPaletteColor WithAlpha(InventoryPaletteColor color, float alpha) => color.WithAlpha(alpha);
    }
}
