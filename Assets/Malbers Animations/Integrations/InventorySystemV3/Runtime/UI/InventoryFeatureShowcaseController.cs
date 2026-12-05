using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryQuantityEvent : UnityEvent<InventoryItemDefinition, int>
    {
    }

    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class InventoryFeatureShowcaseController : MonoBehaviour
    {
        private const float DemoCarryWeightLimit = 75f;
        private static readonly Color RowSelectedColor = new Color32(22, 111, 105, 255);
        private static readonly Color RowDefaultColor = new Color32(42, 57, 72, 255);
        private static readonly Color CurrencySelectedColor = new Color32(126, 74, 16, 255);
        private static readonly Color CurrencyDefaultColor = new Color32(4, 9, 14, 255);

        [Header("Dependencies")]
        [SerializeField] private InventoryV3Controller inventoryController;
        [SerializeField] private InventoryLoadoutController loadoutController;
        [SerializeField] private InventoryRecipeCatalog recipeCatalog;
        [SerializeField] private InventoryCurrencyAccount currencyAccount;
        [Tooltip("Optional crafting-state owner. When assigned, its recipe book is the one this screen uses.")]
        [SerializeField] private InventoryWorkbench workbench;
        [Tooltip("The campfire's crafting station. When set, the cooking feature opens it instead of the legacy cooking screen.")]
        [SerializeField] private InventoryCraftingStation cookingStation;
        [Tooltip("Notification authority used by commerce, cooking, loot, persistence and demo workflows.")]
        [SerializeField] private InventoryNotificationManager notificationManager;
        [SerializeField] private List<InventoryCurrencyDefinition> dynamicCurrencies =
            new List<InventoryCurrencyDefinition>();

        [Header("Presentation")]
        [Tooltip("On: the original feature windows under the feature mockup root. Off: the production UI's feature screens, " +
                 "which draw this controller's state and call its operations.")]
        [SerializeField] private bool legacyPresentation = true;
        [InventoryShowIf(nameof(legacyPresentation), false)]
        [SerializeField] private List<InventoryFeatureScreen> featureScreens = new List<InventoryFeatureScreen>();

        [Header("Feature Navigation")]
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private Transform featureMockupRoot;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private Button openFeaturesButton;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private GameObject[] featureRoots;

        [Header("Paged Collections")]
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView playerChestPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView chestPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView shopPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView lootPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView walletPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView hotbarPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryPagedCollectionView sellPage;
        [InventoryShowIf(nameof(legacyPresentation))]
        [SerializeField] private InventoryVendorPriceListView vendorPriceList;

        [Header("Demo Commerce")]
        [SerializeField] private List<InventoryItemDefinition> shopItems = new List<InventoryItemDefinition>();


        [Header("Persistence")]
        [SerializeField] private bool loadExistingSaveOnStart = true;
        [SerializeField] private bool autoSave = true;
        [SerializeField] private string saveFileName = "inventory-v3-features.json";

        [Header("Integration Events")]
        [SerializeField] private InventoryQuantityEvent onItemAcquired = new InventoryQuantityEvent();
        [SerializeField] private InventoryQuantityEvent onItemSold = new InventoryQuantityEvent();
        [SerializeField] private InventoryQuantityEvent onItemCrafted = new InventoryQuantityEvent();

        private readonly List<ButtonBinding> buttonBindings = new List<ButtonBinding>();
        private readonly Dictionary<string, Text> textCache = new Dictionary<string, Text>();
        private readonly Dictionary<string, Image> imageCache = new Dictionary<string, Image>();
        private readonly Dictionary<string, Button> buttonCache = new Dictionary<string, Button>();

        private InventoryContainer chest;
        private InventoryCurrencyWallet wallet;
        private InventoryRecipeBook recipeBook;
        private InventoryLootCollection loot;
        private InventoryLootBag activeLootBag;
        private InventoryVendor activeVendor;
        private InventoryNotificationFeed notifications;
        private InventoryInteractionLock interactionLock;
        private InventoryVendorService vendor;
        private InventoryFeatureSaveService saveService;
        private InventoryDialogueController dialogueController;
        private InventoryUIStateCoordinator uiState;
        private InventoryUIFocusController focusController;

        private Slider splitSlider;
        private Slider shopQuantitySlider;
        private Slider sellQuantitySlider;
        private int selectedPlayerChestSlot;
        private int selectedChestSlot;
        private int selectedShopIndex = 1;
        private int selectedSellSlot = 1;
        // Multi-select for the sell screen: every container slot the player has toggled to sell. When exactly one is
        // selected the quantity slider is used; with several, each selected stack is sold in full.
        private readonly System.Collections.Generic.HashSet<int> selectedSellSlots = new System.Collections.Generic.HashSet<int>();
        private InventoryCurrency selectedPurchaseCurrency = InventoryCurrency.Gold;
        private string selectedPurchaseCurrencyId = "malbers.v3.currency.gold";
        private InventoryUIScreenState featureReturnState = InventoryUIScreenState.NothingOpen;
        private int activeFeatureIndex = -1;
        private bool suppressAutoSave;
        private bool started;
        private bool uiBound;
        private UnityAction<float> shopQuantityChanged;
        private UnityAction<float> sellQuantityChanged;

        public InventoryContainer Chest => DisplayChest;
        private InventoryContainer DisplayChest
        {
            get
            {
                InventoryChestCoordinator coordinator = GetComponent<InventoryChestCoordinator>();
                return coordinator != null && coordinator.ActiveChest?.Container != null
                    ? coordinator.ActiveChest.Container
                    : chest;
            }
        }
        public InventoryCurrencyWallet Wallet => wallet;
        public InventoryRecipeBook RecipeBook => recipeBook;
        public InventoryLootCollection Loot => loot;
        private InventoryLootCollection DisplayLoot => activeLootBag != null ? activeLootBag.Collection : loot;
        public InventoryNotificationFeed Notifications => notificationManager != null ? notificationManager.Feed : notifications;
        public InventoryInteractionLock InteractionLock => interactionLock;
        public string SavePath => saveService?.SavePath;
        public InventoryCurrencyAccount CurrencyAccount => currencyAccount;
        public InventoryRecipeCatalog RecipeCatalog => recipeCatalog;
        /// <summary>True while the original feature windows present the features; false for the production UI's screens.</summary>
        public bool LegacyPresentation => legacyPresentation;
        /// <summary>The open feature, or -1.</summary>
        public int ActiveFeatureIndex => activeFeatureIndex;
        public InventoryV3Controller Inventory => inventoryController;
        public InventoryLoadoutController Loadout => loadoutController;

        /// <summary>The production UI screen presenting <paramref name="index"/>, or null.</summary>
        public InventoryFeatureScreen GetScreen(int index)
        {
            if (featureScreens == null) return null;
            foreach (InventoryFeatureScreen screen in featureScreens)
                if (screen != null && screen.FeatureIndex == index) return screen;
            return null;
        }

        /// <summary>Adds a production UI screen for its feature, replacing any earlier one for the same feature.</summary>
        public void RegisterScreen(InventoryFeatureScreen screen)
        {
            if (screen == null) return;
            featureScreens ??= new List<InventoryFeatureScreen>();
            featureScreens.RemoveAll(value => value == null || value.FeatureIndex == screen.FeatureIndex);
            featureScreens.Add(screen);
        }

        private void Awake()
        {
            if (!ValidateConfiguration())
            {
                enabled = false;
                return;
            }

            chest = new InventoryContainer(20);
            wallet = new InventoryCurrencyWallet();
            recipeBook = workbench != null ? workbench.RecipeBook : new InventoryRecipeBook();
            loot = new InventoryLootCollection();
            if (notificationManager == null) notificationManager = GetComponent<InventoryNotificationManager>();
            notifications = notificationManager != null ? notificationManager.Feed : new InventoryNotificationFeed(4);
            interactionLock = new InventoryInteractionLock();
            vendor = new InventoryVendorService();
            saveService = new InventoryFeatureSaveService(
                Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", saveFileName));

            if (legacyPresentation) splitSlider = SliderAt(2, "Window/Stack Split/Slider");
            dialogueController = GetComponent<InventoryDialogueController>();
            uiState = GetComponent<InventoryUIStateCoordinator>();
            focusController = GetComponent<InventoryUIFocusController>();
            shopQuantitySlider = SliderAt(4, "Window/Purchase Details/Quantity Slider");
            sellQuantitySlider = SliderAt(12, "Window/Confirm Sale/Slider");
            InitializePagedCollections();
            CloseFeatures();
        }

        private void InitializePagedCollections()
        {
            playerChestPage?.Initialize(RefreshChest);
            chestPage?.Initialize(RefreshChest);
            shopPage?.Initialize(RefreshShop);
            lootPage?.Initialize(RefreshLoot);
            walletPage?.Initialize(RefreshWallet);
            hotbarPage?.Initialize(RefreshHotbarShowcase);
            sellPage?.Initialize(RefreshSell);
        }

        private void OnEnable()
        {
            if (chest == null)
            {
                return;
            }

            chest.Changed += HandleFeatureStateChanged;
            wallet.Changed += HandleFeatureStateChanged;
            recipeBook.Changed += HandleFeatureStateChanged;
            loot.Changed += HandleFeatureStateChanged;
            notifications.Changed += RefreshNotifications;
            interactionLock.Changed += RefreshPickupAndLock;
            inventoryController.Container.Changed += HandleInventoryChanged;
            inventoryController.SelectionChanged += HandleSelectionChanged;
            loadoutController.Equipment.Changed += RefreshAll;
            loadoutController.Hotbar.Changed += RefreshAll;
            if (currencyAccount?.Ledger != null) currencyAccount.Ledger.Changed += HandleFeatureStateChanged;
            BindUI();
        }

        private void Start()
        {
            bool coordinated = GetComponent<InventoryPersistenceCoordinator>() != null;
            suppressAutoSave = true;
            bool loaded = !coordinated && loadExistingSaveOnStart && LoadFeatureState(logFailure: false);
            if (!loaded)
            {
                SeedFeatureState();
            }

            suppressAutoSave = false;
            started = true;
            RefreshAll();
            if (!coordinated && !loaded && autoSave)
            {
                SaveFeatureState();
            }
        }

        private void Update()
        {
            if (legacyPresentation && featureRoots != null && featureRoots.Length > 9 && featureRoots[9] != null && featureRoots[9].activeInHierarchy)
            {
                RefreshNotifications();
            }
        }

        private void OnDisable()
        {
            if (chest != null) chest.Changed -= HandleFeatureStateChanged;
            if (wallet != null) wallet.Changed -= HandleFeatureStateChanged;
            if (recipeBook != null) recipeBook.Changed -= HandleFeatureStateChanged;
            if (loot != null) loot.Changed -= HandleFeatureStateChanged;
            if (notifications != null) notifications.Changed -= RefreshNotifications;
            if (interactionLock != null) interactionLock.Changed -= RefreshPickupAndLock;
            if (inventoryController?.Container != null)
            {
                inventoryController.Container.Changed -= HandleInventoryChanged;
                inventoryController.SelectionChanged -= HandleSelectionChanged;
            }

            if (loadoutController?.Equipment != null) loadoutController.Equipment.Changed -= RefreshAll;
            if (loadoutController?.Hotbar != null) loadoutController.Hotbar.Changed -= RefreshAll;
            if (currencyAccount?.Ledger != null) currencyAccount.Ledger.Changed -= HandleFeatureStateChanged;
            UnbindUI();
        }

        public void OpenFeature(int index)
        {
            // Cooking moved to crafting stations: the cooking feature opens the campfire's station window instead.
            if (index == CookingFeatureIndex)
            {
                if (cookingStation == null)
                {
                    Debug.LogWarning("[Inventory V3] Cooking happens at a crafting station. Assign the campfire's station to open it.", this);
                    return;
                }
                if (featureMockupRoot != null && featureMockupRoot.gameObject.activeSelf) CloseFeatures();
                cookingStation.Open();
                return;
            }

            if (!legacyPresentation)
            {
                OpenScreen(index);
                return;
            }

            if (featureRoots == null || index < 0 || index >= featureRoots.Length)
            {
                return;
            }

            if (interactionLock.IsLocked && index != 13)
            {
                index = 13;
            }

            bool wasClosed = !featureMockupRoot.gameObject.activeSelf;
            if (wasClosed && uiState != null && uiState.CurrentState == InventoryUIScreenState.NothingOpen &&
                !uiState.CanOpen(InventoryUIScreenState.Inventory))
            {
                return;
            }

            // Capture the selection to restore on close BEFORE the state change below re-homes focus.
            GameObject priorSelection = UnityEngine.EventSystems.EventSystem.current != null
                ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject
                : null;
            if (wasClosed && uiState != null)
            {
                featureReturnState = uiState.CurrentState == InventoryUIScreenState.Inventory
                    ? InventoryUIScreenState.Inventory
                    : InventoryUIScreenState.NothingOpen;
            }

            featureMockupRoot.gameObject.SetActive(true);
            if (uiState != null) uiState.ForceState(StateFor(index));
            for (int i = 0; i < featureRoots.Length; i++)
            {
                featureRoots[i].SetActive(i == index);
            }
            activeFeatureIndex = index;

            if (index == 9 && notifications.Entries.Count == 0)
            {
                SeedNotificationExamples();
            }
            if (index == 5)
            {
                dialogueController?.StartDialogue();
            }
            if (index == 12)
            {
                SeedSellSelectionIfEmpty();
            }

            RefreshAll();

            // Give the controller deterministic focus INSIDE this specific feature root (never the whole mockup
            // root, and never a backdrop). A fresh open remembers the pre-feature selection to restore on close;
            // switching features within the same open overlay just re-focuses without changing stack depth.
            if (focusController != null && index >= 0 && index < featureRoots.Length && featureRoots[index] != null)
            {
                GameObject focusRoot = featureRoots[index];
                Selectable firstSelection = null;
                if (index == 2)
                {
                    Transform stackSplit = featureRoots[index].transform.Find("Window/Stack Split");
                    if (stackSplit != null)
                    {
                        focusRoot = stackSplit.gameObject;
                        firstSelection = stackSplit.GetComponentInChildren<Slider>(true);
                    }
                }
                else if (index == 13 && interactionLock.IsLocked)
                {
                    // The locked panel shares its feature root with the pickup prompt; trap focus on the OK/UNLOCK
                    // button inside the Locked State subtree so B cannot escape and the pickup prompt is unreachable.
                    Transform lockedState = featureRoots[index].transform.Find("Window/Locked State");
                    if (lockedState != null)
                    {
                        focusRoot = lockedState.gameObject;
                        firstSelection = ButtonAt(13, "Window/Locked State/OK");
                    }
                }
                else if (index == 5)
                {
                    // Opening the shop dialogue puts controller focus straight on BUY (not the dialogue text button).
                    firstSelection = ButtonAt(5, "Window/Dialogue Box/Buy");
                }

                if (wasClosed) focusController.PushContext(focusRoot, firstSelection, priorSelection);
                else focusController.FocusInto(focusRoot);
            }
        }

        private InventoryUIScreenState StateFor(int index) =>
            index == 3 ? InventoryUIScreenState.Chest :
            index == 4 || index == 12 || index == InventoryBuybackScreen.BuybackFeatureIndex ? InventoryUIScreenState.Shop :
            index == 5 ? InventoryUIScreenState.Dialogue :
            index == 6 ? InventoryUIScreenState.Cooking :
            index == 7 ? InventoryUIScreenState.Loot :
            index == 13 && interactionLock.IsLocked ? InventoryUIScreenState.Locked :
            InventoryUIScreenState.Inventory;

        // Production UI: the same state and focus rules as the original windows, with each feature drawn by its screen.
        private void OpenScreen(int index)
        {
            if (interactionLock.IsLocked && index != 13) index = 13;
            InventoryFeatureScreen screen = GetScreen(index);
            if (screen == null && index == 1)
            {
                // Item actions live in the production inventory window's detail panel.
                if (activeFeatureIndex >= 0) CloseFeatures();
                GetComponent<InventoryWindowController>()?.Open();
                return;
            }
            if (screen == null)
            {
                Debug.LogWarning($"[Inventory V3] The production UI has no screen for feature {index}.", this);
                return;
            }

            bool wasClosed = activeFeatureIndex < 0;
            if (wasClosed && uiState != null && uiState.CurrentState == InventoryUIScreenState.NothingOpen &&
                !uiState.CanOpen(InventoryUIScreenState.Inventory))
            {
                return;
            }

            GameObject priorSelection = UnityEngine.EventSystems.EventSystem.current != null
                ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject
                : null;
            if (wasClosed && uiState != null)
            {
                featureReturnState = uiState.CurrentState == InventoryUIScreenState.Inventory
                    ? InventoryUIScreenState.Inventory
                    : InventoryUIScreenState.NothingOpen;
            }

            if (featureMockupRoot != null) featureMockupRoot.gameObject.SetActive(true);
            if (uiState != null) uiState.ForceState(StateFor(index));
            foreach (InventoryFeatureScreen other in featureScreens)
                if (other != null && other != screen && other.IsOpen) other.Hide();
            activeFeatureIndex = index;
            if (index == 9 && notifications.Entries.Count == 0) SeedNotificationExamples();
            if (index == 5) dialogueController?.StartDialogue();
            if (index == 12) SeedSellSelectionIfEmpty();
            screen.Show();
            RefreshAll();

            if (focusController != null)
            {
                if (wasClosed) focusController.PushContext(screen.FocusRoot, screen.FirstSelectable, priorSelection);
                else focusController.FocusInto(screen.FocusRoot);
            }
        }

        /// <summary>
        /// Backs out one layer inside a peripheral flow instead of closing the whole overlay. While a merchant is
        /// active, the Purchase (4) and Sell (12) panels step back to the Vendor Dialogue (5) rather than dropping
        /// straight to gameplay, so B/Cancel from a shop or sell screen returns to the conversation as specified by
        /// the controller workflow contract. Returns true when a layered step was consumed; false means the caller
        /// should close the overlay.
        /// </summary>
        /// <summary>Pages the active feature's list when it supports paging. Currently only the Sell screen (12)
        /// responds, so LT/RT page the sell inventory like the main inventory grid. Returns true if handled.</summary>
        public bool PageActiveFeature(int direction)
        {
            if (activeFeatureIndex != 12 || sellPage == null) return false;
            if (sellPage.StepPage(direction)) RefreshSell();
            return true;
        }

        public bool TryStepBack()
        {
            InventoryFeatureScreen openScreen = legacyPresentation ? null : GetScreen(activeFeatureIndex);
            if (openScreen != null && openScreen.IsOpen && openScreen.TryStepBack()) return true;

            if (activeVendor != null && (activeFeatureIndex == 4 || activeFeatureIndex == 12 ||
                                         activeFeatureIndex == InventoryBuybackScreen.BuybackFeatureIndex))
            {
                if (externalConversation != null)
                {
                    InventoryVendor returning = activeVendor;
                    CloseFeatures();
                    returning.Open();
                    return true;
                }
                OpenFeature(5);
                return true;
            }

            // Feature 2 (Sort / Stack Split) intentionally keeps the shared UI state at Inventory so the
            // underlying inventory remains visible. It is still a distinct controller layer, however, and must
            // consume B before the Inventory window is allowed to close. The same rule makes every non-locked
            // showcase layer obey the one-layer-per-press contract regardless of its coarse screen-state value.
            bool featureOpen = legacyPresentation
                ? featureMockupRoot != null && featureMockupRoot.gameObject.activeSelf
                : openScreen != null && openScreen.IsOpen;
            if (activeFeatureIndex >= 0 && featureOpen && !(activeFeatureIndex == 13 && interactionLock.IsLocked))
            {
                CloseFeatures();
                return true;
            }

            return false;
        }

        /// <summary>Backs out one layer, or closes the feature when there is no inner layer.</summary>
        public void BackOrCloseFeature()
        {
            if (!TryStepBack())
            {
                CloseFeatures();
            }
        }

        /// <summary>The legacy cooking feature. It opens <see cref="cookingStation"/> when one is assigned.</summary>
        public const int CookingFeatureIndex = 6;

        public void CloseFeatures()
        {
            activeFeatureIndex = -1;
            // Capture and clear the active vendor before closing so its shop camera and
            // closed event are restored through every close path (Close button, dialogue
            // Leave, Cancel input, backdrop), not only a direct InventoryVendor.Close() call.
            InventoryVendor closingVendor = activeVendor;
            SetActiveVendor(null);
            externalConversation = null;

            if (featureRoots != null)
            {
                foreach (GameObject root in featureRoots)
                {
                    if (root != null) root.SetActive(false);
                }
            }

            if (featureScreens != null)
            {
                foreach (InventoryFeatureScreen screen in featureScreens)
                {
                    if (screen != null && screen.IsOpen) screen.Hide();
                }
            }

            if (featureMockupRoot != null)
            {
                featureMockupRoot.gameObject.SetActive(false);
            }
            if (uiState != null && uiState.CurrentState != InventoryUIScreenState.NothingOpen)
            {
                uiState.ForceState(featureReturnState);
            }

            // Pop AFTER the state change so the exact pre-feature selection (a bag slot) is restored last and the
            // broad Inventory state-restore does not override it with the default first slot.
            focusController?.PopContext();

            closingVendor?.NotifyShopViewClosed();
        }

        public InventoryOperationResult DepositSelected(int quantity = 0)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestDeposit);
            InventoryOperationResult result = InventoryTransferService.Transfer(
                inventoryController.Container, DisplayChest, selectedPlayerChestSlot, quantity);
            NotifyOperation(result, "ITEM STORED", "Item moved to the wooden chest.");
            return result;
        }

        public InventoryOperationResult WithdrawSelected(int quantity = 0)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestWithdraw);
            InventoryOperationResult result = InventoryTransferService.Transfer(
                DisplayChest, inventoryController.Container, selectedChestSlot, quantity);
            NotifyOperation(result, "ITEM WITHDRAWN", "Item moved to player inventory.");
            return result;
        }

        /// <summary>Withdraws every chest stack that fits, merging into existing stacks first.</summary>
        public InventoryOperationResult TakeAllFromChest(out int movedStacks, out int remainingStacks)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestWithdraw);
            InventoryOperationResult result = InventoryTransferService.TransferAll(
                DisplayChest, inventoryController.Container, null, out movedStacks, out remainingStacks);
            NotifyBulk(result, InventoryLocalization.Get("inventory-v3.chest.took-all", "Took all"), remainingStacks);
            return result;
        }

        /// <summary>Deposits every Resource-category stack that fits.</summary>
        public InventoryOperationResult StoreResourcesInChest(out int movedStacks, out int remainingStacks)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestDeposit);
            InventoryOperationResult result = InventoryTransferService.TransferAll(
                inventoryController.Container, DisplayChest, item => item != null && item.Category == InventoryItemCategory.Resource,
                out movedStacks, out remainingStacks);
            NotifyBulk(result, InventoryLocalization.Get("inventory-v3.chest.stored-resources", "Resources stored"), remainingStacks);
            return result;
        }

        private void NotifyBulk(InventoryOperationResult result, string title, int remainingStacks)
        {
            if (!result.Succeeded)
            {
                Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.chest.nothing-moved", "Nothing moved"), result.Message);
                return;
            }
            Notify(remainingStacks > 0 ? InventoryNotificationKind.Warning : InventoryNotificationKind.Success, title,
                remainingStacks > 0
                    ? InventoryLocalization.Format("inventory-v3.chest.moved-partial", "{0} items moved · {1}", result.QuantityChanged, result.Message)
                    : InventoryLocalization.Format("inventory-v3.chest.moved", "{0} items moved", result.QuantityChanged));
        }

        /// <summary>
        /// Moves a stack onto a specific slot, within one side or across the chest boundary. Goes through the chest
        /// coordinator when a world chest is open, so its transfer event still fires.
        /// </summary>
        public InventoryOperationResult MoveChestStack(InventoryChestGrid from, int fromSlot, InventoryChestGrid to, int toSlot, int quantity)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(from == InventoryChestGrid.Player ? InventoryChangeReason.ChestDeposit : InventoryChangeReason.ChestWithdraw);
            InventoryChestCoordinator coordinator = ChestCoordinator;
            InventoryOperationResult result;
            if (coordinator != null && coordinator.ActiveChest != null)
            {
                coordinator.BeginDrag(from, fromSlot);
                result = coordinator.Drop(to, toSlot, quantity);
            }
            else
            {
                InventoryContainer source = from == InventoryChestGrid.Player ? inventoryController.Container : DisplayChest;
                InventoryContainer destination = to == InventoryChestGrid.Player ? inventoryController.Container : DisplayChest;
                result = source == destination
                    ? source.Move(fromSlot, toSlot, quantity)
                    : InventoryTransferService.TransferToSlot(source, destination, fromSlot, toSlot, quantity);
            }
            if (!result.Succeeded) NotifyOperation(result, string.Empty, string.Empty);
            return result;
        }

        /// <summary>Offers a command to the open production UI screen. Returns true when it consumed the command.</summary>
        public bool HandleScreenCommand(InventoryInputCommand command)
        {
            if (legacyPresentation || activeFeatureIndex < 0 || command == InventoryInputCommand.Cancel) return false;
            InventoryFeatureScreen screen = GetScreen(activeFeatureIndex);
            return screen != null && screen.IsOpen && screen.HandleCommand(command);
        }

        public InventoryVendorOperationResult PurchaseSelected(int quantity = 0)
        {
            InventoryItemDefinition item = CurrentShopItem;
            int requested = quantity > 0 ? quantity : Mathf.RoundToInt(shopQuantitySlider?.value ?? 1f);
            InventoryVendorOperationResult result;
            if (activeVendor != null)
            {
                string currencyId = selectedPurchaseCurrencyId;
                long before = activeVendor.Wallet?.GetBalance(currencyId) ?? 0;
                InventoryOperationResult operation = activeVendor.Purchase(selectedShopIndex, Mathf.Max(1, requested), currencyId);
                long after = activeVendor.Wallet?.GetBalance(currencyId) ?? before;
                result = new InventoryVendorOperationResult(
                    operation.Succeeded ? InventoryVendorOperationCode.Success : InventoryVendorOperationCode.InvalidRequest,
                    operation.Succeeded ? operation.QuantityChanged : 0,
                    after - before,
                    operation.Message);
            }
            else
            {
                result = vendor.Purchase(
                    item, Mathf.Max(1, requested), selectedPurchaseCurrency, wallet, inventoryController.Container);
            }
            if (result.Succeeded)
            {
                onItemAcquired.Invoke(item, result.Quantity);
                NotifyItem(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.purchase-complete", "PURCHASE COMPLETE"), item, result.Quantity);
            }
            else
            {
                Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.purchase-failed", "PURCHASE FAILED"), result.Message);
            }

            RefreshAll();
            return result;
        }

        public InventoryVendorOperationResult SellSelected(int quantity = 0)
        {
            System.Collections.Generic.List<int> active = ActiveSellSlots();
            if (active.Count == 0)
                return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No sellable item is selected.");

            // Single selection honours the quantity slider; multiple selections sell each stack in full.
            if (active.Count == 1)
            {
                int only = active[0];
                InventorySlotState slot = inventoryController.Container.GetSlot(only);
                int requested = quantity > 0 ? quantity : Mathf.RoundToInt(sellQuantitySlider?.value ?? 1f);
                InventoryVendorOperationResult result = SellOneSlot(only, slot, Mathf.Max(1, requested));
                if (result.Succeeded)
                {
                    onItemSold.Invoke(slot.Definition, result.Quantity);
                    Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.item-sold", "ITEM SOLD"), InventoryLocalization.Format("inventory-v3.notify.item-sold.body", "+{0} Gold", result.CurrencyChanged));
                    if (inventoryController.Container.GetSlot(only)?.IsEmpty ?? true) selectedSellSlots.Remove(only);
                }
                else Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.sale-failed", "SALE FAILED"), result.Message);
                RefreshAll();
                return result;
            }

            long totalCurrency = 0;
            int totalQuantity = 0;
            int soldStacks = 0;
            string lastMessage = string.Empty;
            foreach (int idx in active)
            {
                InventorySlotState slot = inventoryController.Container.GetSlot(idx);
                if (slot == null || slot.IsEmpty) continue;
                InventoryVendorOperationResult r = SellOneSlot(idx, slot, slot.Quantity);
                if (r.Succeeded)
                {
                    totalCurrency += r.CurrencyChanged;
                    totalQuantity += r.Quantity;
                    soldStacks++;
                    selectedSellSlots.Remove(idx);
                    onItemSold.Invoke(slot.Definition, r.Quantity);
                }
                else lastMessage = r.Message;
            }

            var summary = new InventoryVendorOperationResult(
                soldStacks > 0 ? InventoryVendorOperationCode.Success : InventoryVendorOperationCode.InvalidRequest,
                totalQuantity, totalCurrency, soldStacks > 0 ? string.Empty : lastMessage);
            if (soldStacks > 0)
                Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.items-sold", "ITEMS SOLD"), InventoryLocalization.Format("inventory-v3.notify.items-sold.body", "Sold {0} stacks • +{1:N0} Gold", soldStacks, totalCurrency));
            else
                Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.sale-failed", "SALE FAILED"), lastMessage);

            RefreshAll();
            return summary;
        }

        // Sells one container slot (up to qty) through the active vendor when present, else the legacy demo vendor,
        // returning the currency gained. Shared by single- and multi-select selling.
        private InventoryVendorOperationResult SellOneSlot(int slotIndex, InventorySlotState slot, int qty)
        {
            if (activeVendor != null)
            {
                string currencyId = DynamicCurrencyId(InventoryCurrency.Gold);
                long before = activeVendor.Wallet?.GetBalance(currencyId) ?? 0;
                InventoryOperationResult operation = activeVendor.Sell(slotIndex, Mathf.Max(1, qty));
                long after = activeVendor.Wallet?.GetBalance(currencyId) ?? before;
                return new InventoryVendorOperationResult(
                    operation.Succeeded ? InventoryVendorOperationCode.Success : InventoryVendorOperationCode.InvalidRequest,
                    operation.Succeeded ? operation.QuantityChanged : 0,
                    after - before,
                    operation.Message);
            }
            return vendor.Sell(
                slot?.Definition, Mathf.Max(1, qty), InventoryCurrency.Gold,
                wallet, inventoryController.Container);
        }

        // ─── Vendor presentation (production UI) ──────────────────────────────────────────────────────────────────

        private IInventoryVendorConversation externalConversation;

        public InventoryVendor ActiveVendor => activeVendor;
        public InventoryDialogueController Dialogue => dialogueController;
        public string VendorName => activeVendor?.Stock?.Definition != null ? activeVendor.Stock.Definition.DisplayName : "Field Quartermaster";
        public Sprite VendorPortrait => activeVendor != null ? activeVendor.Portrait : null;
        /// <summary>True while another dialogue system (see <see cref="IInventoryVendorConversation"/>) runs this vendor's conversation.</summary>
        public bool VendorConversationIsExternal => externalConversation != null;

        public int ShopCount => activeVendor?.Stock?.Definition != null ? activeVendor.Stock.Definition.Stock.Count : shopItems.Count;
        public InventoryItemDefinition ShopItemAt(int index) => GetShopItem(index);
        public int SelectedShopIndex => selectedShopIndex;
        public string SelectedPaymentCurrencyId => selectedPurchaseCurrencyId;

        // Row hints (shop and sell).
        /// <summary>How many of an item the player carries.</summary>
        public int OwnedCount(InventoryItemDefinition item) => item != null ? inventoryController.Container.GetTotalQuantity(item.ItemId) : 0;

        /// <summary>True when the player can pay for one of a shop entry (any listed currency for "pay with one", all for "costs all").</summary>
        public bool CanAffordShopEntry(int index)
        {
            System.Collections.Generic.List<InventoryShopPrice> prices = ShopPrices(index);
            if (prices.Count == 0) return true;
            bool all = ShopRequiresAllPrices(index);
            foreach (InventoryShopPrice price in prices)
            {
                bool affordable = PlayerBalance(price.CurrencyId) >= price.Amount;
                if (all && !affordable) return false;
                if (!all && affordable) return true;
            }
            return all;
        }

        /// <summary>True when an equippable item's slot doesn't exist on the player's equipment profile.</summary>
        public bool CannotEquip(InventoryItemDefinition item)
        {
            if (item == null || !item.IsEquippable || loadoutController == null || loadoutController.EquipmentProfile == null) return false;
            foreach (InventoryEquipmentSlotDefinition slot in loadoutController.EquipmentProfile.Slots)
                if (slot != null && slot.SlotId == item.EquipmentSlotId) return false;
            return true;
        }

        /// <summary>True when the player has this item equipped.</summary>
        public bool IsWearing(InventoryItemDefinition item)
        {
            InventorySlotState equipped = InventoryItemComparison.EquippedInSameSlot(loadoutController, inventoryController.Container, item);
            return equipped != null && equipped.Definition == item;
        }

        /// <summary>The name of a learned recipe that uses this item, or null.</summary>
        public string RecipeNeeding(InventoryItemDefinition item)
        {
            InventoryRecipeCatalog catalog = RecipeBookCatalog;
            if (item == null || recipeBook == null || catalog == null) return null;
            foreach (string id in recipeBook.Capture())
            {
                if (!catalog.TryGet(id, out InventoryRecipeDefinition recipe) || recipe == null) continue;
                foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
                    if (ingredient != null && ingredient.Item == item)
                        return recipe.Output != null ? recipe.Output.DisplayName : recipe.name;
            }
            return null;
        }

        /// <summary>Seconds until a shop entry refills on its timer, or -1 when it isn't waiting on one.</summary>
        public double ShopRestockSeconds(int index) => activeVendor != null ? activeVendor.SecondsUntilRestock(index) : -1;

        /// <summary>Remaining stock of a shop entry; -1 is unlimited.</summary>
        public int ShopRemainingStock(int index) => activeVendor?.Stock != null ? activeVendor.Stock.GetRemainingStock(index) : -1;

        /// <summary>Shop entries that can be bought now (an item, and stock left).</summary>
        public int ShopInStockCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ShopCount; i++) if (ShopItemAt(i) != null && ShopRemainingStock(i) != 0) count++;
                return count;
            }
        }

        /// <summary>True when an entry charges every listed currency at once (All), rather than one chosen currency (Any).</summary>
        public bool ShopRequiresAllPrices(int index)
        {
            InventoryVendorEntryDefinition entry = ShopEntry(index);
            return entry != null && entry.RequirementMode == InventoryCurrencyRequirementMode.All;
        }

        /// <summary>The payment options for a shop entry, per item.</summary>
        public System.Collections.Generic.List<InventoryShopPrice> ShopPrices(int index)
        {
            var prices = new System.Collections.Generic.List<InventoryShopPrice>();
            InventoryVendorEntryDefinition entry = ShopEntry(index);
            if (entry != null)
            {
                foreach (InventoryCurrencyPrice price in entry.Prices)
                    if (price?.Currency != null)
                        prices.Add(new InventoryShopPrice(price.Currency.CurrencyId, price.Currency.DisplayName,
                            VendorUnitPrice(index, price), price.Currency, price.Amount));
                return prices;
            }
            InventoryItemDefinition item = ShopItemAt(index);
            if (item == null) return prices;
            foreach (InventoryCurrency currency in new[] { InventoryCurrency.Gold, InventoryCurrency.Silver, InventoryCurrency.Bronze })
            {
                string id = DynamicCurrencyId(currency);
                prices.Add(new InventoryShopPrice(id, CurrencyName(id), InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, currency),
                    dynamicCurrencies.FirstOrDefault(value => value != null && value.CurrencyId == id)));
            }
            return prices;
        }

        public void SelectPaymentCurrency(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId)) return;
            selectedPurchaseCurrencyId = currencyId;
            selectedPurchaseCurrency = LegacyCurrencyFor(currencyId);
            RefreshShop();
        }

        /// <summary>The player's balance in a currency, from the wallet the open shop charges.</summary>
        public long PlayerBalance(string currencyId) => activeVendor?.Wallet != null
            ? activeVendor.Wallet.GetBalance(currencyId)
            : wallet != null ? wallet.GetBalance(LegacyCurrencyFor(currencyId)) : 0;

        public InventoryCurrencyDefinition FindCurrency(string currencyId) =>
            dynamicCurrencies.FirstOrDefault(value => value != null && value.CurrencyId == currencyId);

        public string CurrencyName(string currencyId)
        {
            InventoryCurrencyDefinition definition = FindCurrency(currencyId);
            return definition != null ? definition.DisplayName : LegacyCurrencyFor(currencyId).ToString();
        }

        /// <summary>The most of a shop entry the player can take now: bag space, then stock.</summary>
        public int ShopMaxQuantity(int index)
        {
            InventoryItemDefinition item = ShopItemAt(index);
            if (item == null) return 0;
            int maximum = inventoryController.Container.GetAddableQuantity(item);
            int stock = ShopRemainingStock(index);
            return stock >= 0 ? Mathf.Min(maximum, stock) : maximum;
        }

        /// <summary>
        /// Checks the selected purchase without making it. On failure, <paramref name="reason"/> is the first blocker in
        /// the words the Buy button shows: Out of stock, No bag space, or Not enough {currency}.
        /// </summary>
        public bool CanPurchaseSelected(int quantity, out string reason)
        {
            reason = null;
            InventoryItemDefinition item = CurrentShopItem;
            if (item == null)
            {
                reason = InventoryLocalization.Get("inventory-v3.shop.choose", "Choose an item");
                return false;
            }
            quantity = Mathf.Max(1, quantity);
            if (activeVendor != null)
            {
                if (activeVendor.CanPurchase(selectedShopIndex, quantity, selectedPurchaseCurrencyId, out InventoryOperationResult blocker,
                        out string currencyId)) return true;
                reason = PurchaseBlockerText(blocker, currencyId);
                return false;
            }
            if (inventoryController.Container.GetAddableQuantity(item) < quantity)
            {
                reason = PurchaseBlockerText(InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, string.Empty), null);
                return false;
            }
            long price = InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, selectedPurchaseCurrency) * quantity;
            if (!wallet.CanAfford(selectedPurchaseCurrency, price))
            {
                reason = PurchaseBlockerText(InventoryOperationResult.Failure(InventoryOperationCode.NoChange, string.Empty), selectedPurchaseCurrencyId);
                return false;
            }
            return true;
        }

        private string PurchaseBlockerText(InventoryOperationResult blocker, string currencyId)
        {
            switch (blocker.Code)
            {
                case InventoryOperationCode.MissingItem: return InventoryLocalization.Get("inventory-v3.shop.out-of-stock", "Out of stock");
                case InventoryOperationCode.InventoryFull: return InventoryLocalization.Get("inventory-v3.shop.no-space", "No bag space");
                case InventoryOperationCode.NoChange when !string.IsNullOrEmpty(currencyId):
                    return InventoryLocalization.Format("inventory-v3.shop.not-enough", "Not enough {0}", CurrencyName(currencyId));
                default: return string.IsNullOrEmpty(blocker.Message) ? InventoryLocalization.Get("inventory-v3.shop.unavailable", "Unavailable") : blocker.Message;
            }
        }

        private InventoryVendorEntryDefinition ShopEntry(int index) =>
            activeVendor?.Stock?.Definition != null && index >= 0 && index < activeVendor.Stock.Definition.Stock.Count
                ? activeVendor.Stock.Definition.Stock[index]
                : null;

        // Any-mode entries must pay in one of their own currencies; pick the first when the choice is not offered.
        private void EnsurePaymentCurrency()
        {
            InventoryVendorEntryDefinition entry = ShopEntry(selectedShopIndex);
            if (entry == null || entry.RequirementMode != InventoryCurrencyRequirementMode.Any) return;
            if (entry.Prices.Any(price => price?.Currency != null && price.Currency.CurrencyId == selectedPurchaseCurrencyId)) return;
            InventoryCurrencyPrice first = entry.Prices.FirstOrDefault(price => price?.Currency != null);
            if (first == null) return;
            selectedPurchaseCurrencyId = first.Currency.CurrencyId;
            selectedPurchaseCurrency = LegacyCurrencyFor(selectedPurchaseCurrencyId);
        }

        // Selling.
        public bool IsSellSelected(int slot) => selectedSellSlots.Contains(slot);
        public System.Collections.Generic.List<int> SellSelection => ActiveSellSlots();
        public void ToggleSellSlot(int slot) => SelectSellSlot(slot);
        /// <summary>What the open vendor pays for one of an item in plain condition.</summary>
        public long SellUnitValue(InventoryItemDefinition item) => EffectiveSellGold(item);
        /// <summary>What the open vendor pays for one item from this stack, allowing for its condition and upgrades.</summary>
        public long SellUnitValue(InventorySlotState slot) => EffectiveSellGold(slot);
        /// <summary>What the open vendor pays for <paramref name="quantity"/> items from this stack.</summary>
        public long SellValue(InventorySlotState slot, int quantity) => EffectiveSellGold(slot, quantity);
        /// <summary>The open vendor's full sale quote for a stack (with its breakdown), or null without a vendor.</summary>
        public InventoryPriceQuote SellQuote(InventorySlotState slot, int quantity = 1) =>
            activeVendor != null && slot != null && !slot.IsEmpty ? activeVendor.QuoteSell(slot, quantity) : null;
        /// <summary>The open vendor's full buy quote for an entry in a currency, or null without a vendor.</summary>
        public InventoryPriceQuote BuyQuote(int index, string currencyId, int quantity = 1) =>
            activeVendor != null ? activeVendor.QuoteBuy(index, currencyId, quantity) : null;
        public string SaleCurrencyName => CurrencyName(DynamicCurrencyId(InventoryCurrency.Gold));

        // Buyback.
        /// <summary>How many recent sales the open vendor will sell back.</summary>
        public int BuybackCount => activeVendor != null ? activeVendor.Buyback.Count : 0;
        /// <summary>A sale the open vendor will sell back, newest first, or null.</summary>
        public InventoryBuybackRecord BuybackAt(int index) => activeVendor != null ? activeVendor.Buyback.Get(index) : null;

        /// <summary>Checks a buyback without making it. <paramref name="reason"/> is what the button shows.</summary>
        public bool CanBuyBack(int index, out string reason)
        {
            reason = null;
            if (activeVendor == null)
            {
                reason = InventoryLocalization.Get("inventory-v3.buyback.none", "Nothing to buy back");
                return false;
            }
            if (activeVendor.CanBuyBack(index, out InventoryOperationResult blocker)) return true;
            InventoryBuybackRecord record = activeVendor.Buyback.Get(index);
            reason = record == null ? InventoryLocalization.Get("inventory-v3.buyback.none", "Nothing to buy back")
                : blocker.Code == InventoryOperationCode.InventoryFull ? InventoryLocalization.Get("inventory-v3.shop.no-space", "No bag space")
                : blocker.Code == InventoryOperationCode.NoChange && blocker.Message == "The selected currencies are insufficient."
                    ? InventoryLocalization.Format("inventory-v3.shop.not-enough", "Not enough {0}", CurrencyName(record.CurrencyId))
                : PurchaseBlockerText(blocker, null);
            return false;
        }

        /// <summary>Buys back a sale from the open vendor, for exactly what the player was paid.</summary>
        public InventoryVendorOperationResult BuyBack(int index)
        {
            if (activeVendor == null)
                return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No vendor is open.");
            InventoryBuybackRecord record = activeVendor.Buyback.Get(index);
            InventoryOperationResult operation = activeVendor.BuyBack(index);
            var result = new InventoryVendorOperationResult(
                operation.Succeeded ? InventoryVendorOperationCode.Success : InventoryVendorOperationCode.InvalidRequest,
                operation.Succeeded ? record.Quantity : 0, operation.Succeeded ? -record.TotalPaid : 0, operation.Message);
            if (operation.Succeeded)
            {
                onItemAcquired.Invoke(record.Item.Definition, record.Quantity);
                NotifyItem(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.bought-back", "BOUGHT BACK"), record.Item.Definition, record.Quantity);
            }
            else Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.buyback-failed", "BUYBACK FAILED"), operation.Message);
            RefreshAll();
            return result;
        }

        /// <summary>Why a backpack stack cannot be sold, or null when it can.</summary>
        public string SellBlocker(int slot)
        {
            InventorySlotState state = inventoryController.Container.GetSlot(slot);
            if (state == null || state.IsEmpty) return InventoryLocalization.Get("inventory-v3.sell.empty", "Empty");
            string equipped = EquippedSlotName(slot, state);
            if (equipped != null) return InventoryLocalization.Format("inventory-v3.sell.equipped", "Equipped · {0}", equipped);
            if (!state.Definition.Sellable)
                return state.Definition.Category == InventoryItemCategory.KeyItem
                    ? InventoryLocalization.Get("inventory-v3.sell.key-item", "Protected key item")
                    : InventoryLocalization.Get("inventory-v3.sell.not-sellable", "Can't be sold");
            if (EffectiveSellGold(state) <= 0) return InventoryLocalization.Get("inventory-v3.sell.no-value", "No sale value");
            return null;
        }

        public int SellableCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < inventoryController.Container.Capacity; i++) if (SellBlocker(i) == null) count++;
                return count;
            }
        }

        public long SellSelectionTotal()
        {
            long total = 0;
            foreach (int index in ActiveSellSlots())
            {
                InventorySlotState state = inventoryController.Container.GetSlot(index);
                total += EffectiveSellGold(state, state.Quantity);
            }
            return total;
        }

        // The equipment slot holding this exact stack, or null.
        private string EquippedSlotName(int index, InventorySlotState state)
        {
            if (loadoutController != null && loadoutController.Equipment != null && loadoutController.EquipmentProfile != null &&
                !string.IsNullOrEmpty(state.InstanceId))
            {
                foreach (InventoryEquipmentSlotDefinition slot in loadoutController.EquipmentProfile.Slots)
                    if (slot != null && string.Equals(loadoutController.Equipment.GetEquippedInstanceId(slot.SlotId), state.InstanceId, StringComparison.Ordinal))
                        return slot.DisplayName;
                return null;
            }
            return !state.Definition.Stackable && inventoryController.IsEquippedAt(index)
                ? InventoryLocalization.Get("inventory-v3.sell.equipped-slot", "equipment")
                : null;
        }

        /// <summary>
        /// Carries out a choice made in the vendor conversation: Buy and Sell open their screens, Leave closes the vendor.
        /// Used by the V3 dialogue panel and by <see cref="IInventoryVendorConversation"/> providers.
        /// </summary>
        public void ChooseVendorOption(InventoryVendor inventoryVendor, InventoryVendorChoice choice)
        {
            if (inventoryVendor != null) SetActiveVendor(inventoryVendor);
            switch (choice)
            {
                case InventoryVendorChoice.Buy:
                    OpenFeature(4);
                    break;
                case InventoryVendorChoice.Sell:
                    OpenFeature(12);
                    break;
                default:
                    if (activeFeatureIndex >= 0) CloseFeatures();
                    else
                    {
                        InventoryVendor closing = activeVendor;
                        SetActiveVendor(null);
                        externalConversation = null;
                        closing?.NotifyShopViewClosed();
                    }
                    break;
            }
        }

        public InventoryOperationResult TakeLoot(int index)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Loot);
            InventoryLootCollection source = DisplayLoot;
            InventoryLootEntry entry = index >= 0 && index < source.Entries.Count ? source.Entries[index] : null;
            InventoryOperationResult result = currencyAccount != null && currencyAccount.Ledger != null
                ? source.Take(index, inventoryController.Container, currencyAccount.Ledger, DynamicCurrencyId)
                : source.Take(index, inventoryController.Container, wallet);
            if (result.Succeeded && entry?.Item != null)
            {
                onItemAcquired.Invoke(entry.Item, result.QuantityChanged);
            }

            NotifyOperation(result, "LOOT ACQUIRED", entry?.Item != null ? entry.Item.DisplayName : "Currency collected");
            return result;
        }

        public InventoryOperationResult TakeAllLoot()
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Loot);
            InventoryOperationResult result = currencyAccount != null && currencyAccount.Ledger != null
                ? DisplayLoot.TakeAll(inventoryController.Container, currencyAccount.Ledger, DynamicCurrencyId)
                : DisplayLoot.TakeAll(inventoryController.Container, wallet);
            NotifyOperation(result, "LOOT COLLECTED", $"Collected {result.QuantityChanged} total units.");
            return result;
        }

        /// <summary>The loot the loot screen shows: the open bag's, or the demo loot.</summary>
        public InventoryLootCollection CurrentLoot => DisplayLoot;
        public InventoryLootBag ActiveLootBag => activeLootBag;

        public void DiscardAllLoot()
        {
            DisplayLoot.DiscardAll();
            RefreshAll();
        }

        /// <summary>True while the Loot screen is open.</summary>
        public bool IsLootOpen => activeFeatureIndex == 7;

        /// <summary>
        /// Takes everything that fits from a bag or body without opening the Loot screen (hold to take all), and shows
        /// one notification listing what was taken, or what was left behind and why.
        /// </summary>
        public InventoryOperationResult TakeAllFrom(InventoryLootBag bag)
        {
            if (bag == null || inventoryController == null || inventoryController.Container == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "There is no loot to take.");
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Loot);
            InventoryLootCollection source = bag.Collection;
            int before = source.RemainingCount;
            var taken = new List<string>();
            int total = 0;
            string reason = null;
            for (int i = 0; i < source.Entries.Count; i++)
            {
                InventoryLootEntry entry = source.Entries[i];
                if (entry.IsEmpty) continue;
                InventoryOperationResult result = currencyAccount != null && currencyAccount.Ledger != null
                    ? source.Take(i, inventoryController.Container, currencyAccount.Ledger, DynamicCurrencyId)
                    : source.Take(i, inventoryController.Container, wallet);
                if (result.Succeeded)
                {
                    total += result.QuantityChanged;
                    taken.Add(LootLabel(entry, result.QuantityChanged));
                    if (entry.Item != null) onItemAcquired.Invoke(entry.Item, result.QuantityChanged);
                }
                if (!entry.IsEmpty && reason == null) reason = LeftBehindReason(result);
            }

            int left = source.RemainingCount;
            int tookRows = before - left;
            var body = new List<string>();
            for (int i = 0; i < taken.Count && i < 4; i++) body.Add(taken[i]);
            if (taken.Count > 4) body.Add(InventoryLocalization.Format("inventory-v3.loot.more", "+{0} more", taken.Count - 4));
            if (left > 0)
                body.Add(InventoryLocalization.Format("inventory-v3.loot.left-behind", left == 1 ? "{0} left behind: {1}" : "{0} left behind: {1}", left, reason ?? "no room"));
            string title = left == 0
                ? InventoryLocalization.Format("inventory-v3.loot.took-all", tookRows == 1 ? "Took {0} item" : "Took {0} items", tookRows)
                : InventoryLocalization.Format("inventory-v3.loot.took-some", "Took {0} of {1}", tookRows, before);
            Notify(left == 0 ? InventoryNotificationKind.Success : InventoryNotificationKind.Warning, title, string.Join("\n", body));
            RefreshAll();
            return total > 0
                ? InventoryOperationResult.Success(total)
                : InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, reason ?? "No loot could be collected.");
        }

        private string LootLabel(InventoryLootEntry entry, int quantity)
        {
            if (entry.Kind == InventoryLootEntryKind.Currency)
                return $"{(entry.CurrencyDefinition != null ? entry.CurrencyDefinition.DisplayName : CurrencyName(entry.CurrencyId))} ×{quantity}";
            string label = entry.Item != null ? entry.Item.DisplayName : "Item";
            if (entry.Modifications.EnhancementLevel > 0) label += " +" + entry.Modifications.EnhancementLevel;
            return quantity > 1 ? $"{label} ×{quantity}" : label;
        }

        private static string LeftBehindReason(InventoryOperationResult result)
        {
            switch (result.Code)
            {
                case InventoryOperationCode.TooHeavy: return InventoryLocalization.Get("inventory-v3.loot.reason-heavy", "too heavy to carry");
                case InventoryOperationCode.NoChange when !result.Succeeded && result.Message != null && result.Message.Contains("Currency"):
                    return InventoryLocalization.Get("inventory-v3.loot.reason-wallet", "your wallet is full");
                default: return InventoryLocalization.Get("inventory-v3.loot.reason-full", "no room in your bag");
            }
        }

        /// <summary>The ledger currency ID for a legacy currency (loot currency rows use these).</summary>
        public static string CurrencyIdFor(InventoryCurrency currency) => DynamicCurrencyId(currency);

        public void OpenLootBag(InventoryLootBag bag)
        {
            activeLootBag = bag;
            OpenFeature(7);
        }

        // Follows the open vendor's price changes (for example reputation) so open screens redraw. A different vendor
        // starts with an empty cart.
        private void SetActiveVendor(InventoryVendor value)
        {
            if (activeVendor == value) return;
            if (activeVendor != null) activeVendor.PricesChanged -= RefreshAll;
            cart.Clear();
            activeVendor = value;
            if (activeVendor != null) activeVendor.PricesChanged += RefreshAll;
        }

        // ─── Cart ────────────────────────────────────────────────────────────────────────────────────────────────

        private readonly List<InventoryCartLine> cart = new List<InventoryCartLine>();

        /// <summary>The open vendor's cart. Emptied when the vendor closes or another opens.</summary>
        public IReadOnlyList<InventoryCartLine> Cart => cart;
        public int CartCount => cart.Count;
        /// <summary>How many of a stock entry are in the cart (all lines together).</summary>
        public int CartQuantity(int entry)
        {
            int total = 0;
            foreach (InventoryCartLine line in cart) if (line.EntryIndex == entry) total += line.Quantity;
            return total;
        }

        /// <summary>Adds to the cart: the same entry in the same currency joins its line. Nothing is charged until checkout.</summary>
        public void AddToCart(int entry, int quantity, string currencyId)
        {
            if (activeVendor == null || quantity <= 0 || ShopItemAt(entry) == null) return;
            if (ShopRequiresAllPrices(entry)) currencyId = string.Empty;
            int at = cart.FindIndex(line => line.EntryIndex == entry && line.CurrencyId == (currencyId ?? string.Empty));
            if (at >= 0) cart[at] = cart[at].WithQuantity(cart[at].Quantity + quantity);
            else cart.Add(new InventoryCartLine(entry, quantity, currencyId));
            Notify(InventoryNotificationKind.Information, InventoryLocalization.Get("inventory-v3.notify.added-to-cart", "ADDED TO CART"), $"{ShopItemAt(entry).DisplayName} ×{quantity}");
            RefreshAll();
        }

        public void SetCartQuantity(int line, int quantity)
        {
            if (line < 0 || line >= cart.Count) return;
            if (quantity <= 0) cart.RemoveAt(line);
            else cart[line] = cart[line].WithQuantity(quantity);
            RefreshAll();
        }

        public void RemoveCartLine(int line) => SetCartQuantity(line, 0);

        public void ClearCart()
        {
            if (cart.Count == 0) return;
            cart.Clear();
            RefreshAll();
        }

        /// <summary>A cart line's cost per currency, as it will be charged.</summary>
        public List<KeyValuePair<string, long>> CartLineCost(int line)
        {
            var cost = new List<KeyValuePair<string, long>>();
            if (line < 0 || line >= cart.Count) return cost;
            InventoryCartLine value = cart[line];
            bool all = ShopRequiresAllPrices(value.EntryIndex);
            foreach (InventoryShopPrice price in ShopPrices(value.EntryIndex))
                if (all || price.CurrencyId == value.CurrencyId) cost.Add(new KeyValuePair<string, long>(price.CurrencyId, price.Amount * value.Quantity));
            return cost;
        }

        /// <summary>The cart's total per currency, in the order currencies first appear.</summary>
        public List<KeyValuePair<string, long>> CartTotals()
        {
            var totals = new List<KeyValuePair<string, long>>();
            for (int i = 0; i < cart.Count; i++)
                foreach (KeyValuePair<string, long> cost in CartLineCost(i))
                {
                    int at = totals.FindIndex(total => total.Key == cost.Key);
                    if (at >= 0) totals[at] = new KeyValuePair<string, long>(cost.Key, totals[at].Value + cost.Value);
                    else totals.Add(cost);
                }
            return totals;
        }

        /// <summary>Checks the whole cart. <paramref name="reason"/> is what the button says; <paramref name="line"/> is the line at fault or −1.</summary>
        public bool CanCheckout(out string reason, out int line)
        {
            reason = null;
            line = -1;
            if (activeVendor == null || cart.Count == 0)
            {
                reason = InventoryLocalization.Get("inventory-v3.cart.empty", "The cart is empty");
                return false;
            }
            if (activeVendor.CanPurchaseCart(cart, out line, out InventoryOperationResult blocker, out string currencyId)) return true;
            reason = PurchaseBlockerText(blocker, currencyId);
            return false;
        }

        /// <summary>Buys everything in the cart, or nothing.</summary>
        public InventoryVendorOperationResult Checkout()
        {
            if (activeVendor == null)
                return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No vendor is open.");
            var lines = new List<InventoryCartLine>(cart);
            InventoryOperationResult operation = activeVendor.PurchaseCart(lines, out _);
            if (operation.Succeeded)
            {
                foreach (InventoryCartLine line in lines) onItemAcquired.Invoke(ShopItemAt(line.EntryIndex), line.Quantity);
                Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.purchase-complete", "PURCHASE COMPLETE"), InventoryLocalization.Format("inventory-v3.notify.purchase-complete.body", "Bought {0} lines", lines.Count));
                cart.Clear();
            }
            else Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.purchase-failed", "PURCHASE FAILED"), operation.Message);
            RefreshAll();
            return new InventoryVendorOperationResult(
                operation.Succeeded ? InventoryVendorOperationCode.Success : InventoryVendorOperationCode.InvalidRequest,
                operation.Succeeded ? operation.QuantityChanged : 0, 0, operation.Message);
        }

        // ─── Junk ────────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Bag slots Select junk would pick: junk items that can be sold here, never equipped, on the hotbar, key, or
        /// unsellable items (SH-D7).
        /// </summary>
        public List<int> JunkSlots()
        {
            var slots = new List<int>();
            for (int i = 0; i < inventoryController.Container.Capacity; i++)
            {
                InventorySlotState state = inventoryController.Container.GetSlot(i);
                if (state == null || state.IsEmpty || !state.Definition.Junk || SellBlocker(i) != null) continue;
                if (loadoutController != null && loadoutController.Hotbar != null && loadoutController.Hotbar.FindAssignment(state.Definition.ItemId) >= 0) continue;
                slots.Add(i);
            }
            return slots;
        }

        /// <summary>Adds every junk slot to the sale selection. Returns how many were added.</summary>
        public int SelectJunk()
        {
            int added = 0;
            foreach (int slot in JunkSlots())
                if (!selectedSellSlots.Contains(slot)) { SelectSellSlot(slot); added++; }
            RefreshAll();
            return added;
        }

        /// <summary>Why the open vendor won't trade, or null when it will.</summary>
        public string VendorRefusal => activeVendor != null && !activeVendor.CanTrade(out string reason) ? reason : null;

        /// <summary>Why a shop entry is locked (for example "Requires Friendly"), or null.</summary>
        public string ShopEntryLock(int index) => activeVendor != null && !activeVendor.IsEntryAvailable(index, out string reason) ? reason : null;

        /// <summary>How the player stands with the open vendor, when it reports a standing.</summary>
        public bool TryGetVendorStanding(out InventoryVendorStanding standing)
        {
            standing = default;
            return activeVendor != null && activeVendor.TryGetStanding(out standing);
        }

        public void OpenVendor(InventoryVendor inventoryVendor)
        {
            SetActiveVendor(inventoryVendor);
            selectedShopIndex = 0;
            string vendorName = activeVendor?.Stock?.Definition != null
                ? activeVendor.Stock.Definition.DisplayName
                : "Field Quartermaster";
            dialogueController?.SetSpeaker(vendorName);
            IInventoryVendorConversation conversation = inventoryVendor != null ? inventoryVendor.GetComponent<IInventoryVendorConversation>() : null;
            if (conversation != null && (!(conversation is Behaviour behaviour) || behaviour.isActiveAndEnabled) &&
                conversation.Begin(inventoryVendor, choice => ChooseVendorOption(inventoryVendor, choice)))
            {
                externalConversation = conversation;
                return;
            }
            externalConversation = null;
            OpenFeature(5);
            Text portraitName = TextAt(5, "Window/Merchant Portrait/Name");
            if (portraitName != null) portraitName.text = vendorName.ToUpperInvariant();
            Text portraitInitial = TextAt(5, "Window/Merchant Portrait/Portrait");
            if (portraitInitial != null)
                portraitInitial.text = string.IsNullOrWhiteSpace(vendorName)
                    ? "M"
                    : vendorName.Substring(0, 1).ToUpperInvariant();
        }

        public void ReportCurrencyCollected(InventoryCurrencyDefinition currency, long amount)
        {
            if (currency == null || amount <= 0) return;
            int displayAmount = amount > int.MaxValue ? int.MaxValue : (int)amount;
            Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.currency-collected", "CURRENCY COLLECTED"), currency.DisplayName,
                coalesceKey: $"currency:{currency.CurrencyId}", quantity: displayAmount);
            RefreshWallet();
        }

        private static string DynamicCurrencyId(InventoryCurrency currency) => InventoryLegacyCurrencyIds.For(currency);

        public InventoryOperationResult PickupWorldItem(string itemId = "malbers.v3.demo.iron-sword")
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.WorldPickup);
            if (interactionLock.IsLocked)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, interactionLock.Reason);
            }

            if (!inventoryController.Catalog.TryGet(itemId, out InventoryItemDefinition item))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "World item definition is missing.");
            }

            InventoryOperationResult result = inventoryController.AddItem(item, 1);
            if (result.Succeeded)
            {
                onItemAcquired.Invoke(item, result.QuantityChanged);
            }

            if (!result.Succeeded) NotifyOperation(result, "ITEM ACQUIRED", item.DisplayName);
            return result;
        }

        public void SetInventoryLocked(bool locked, string reason = null)
        {
            if (locked) interactionLock.Lock(reason);
            else interactionLock.Unlock();
            if (locked) OpenFeature(13);
        }

        public bool SaveAll()
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null)
            {
                InventoryPersistenceResult coordinatedResult = coordinator.Save();
                Text coordinatedStatus = TextAt(11, "Window/Developer Tools/Status/Value");
                if (coordinatedStatus != null)
                {
                    coordinatedStatus.text = coordinatedResult.Succeeded
                        ? $"Last save: coordinated JSON • {DateTime.Now:HH:mm:ss} • complete world state"
                        : "Save failed • inspect Console";
                }
                if (!coordinatedResult.Succeeded) Debug.LogError($"[Inventory V3] {coordinatedResult.Message}", this);
                return coordinatedResult.Succeeded;
            }

            bool inventorySaved = inventoryController.SaveNow();
            bool loadoutSaved = loadoutController.SaveNow();
            bool featuresSaved = SaveFeatureState();
            Text status = TextAt(11, "Window/Developer Tools/Status/Value");
            if (status != null)
            {
                status.text = featuresSaved
                    ? $"Last save: JSON • {DateTime.Now:HH:mm:ss} • inventory, loadout, world state"
                    : "Save failed • inspect Console";
            }

            return inventorySaved && loadoutSaved && featuresSaved;
        }

        public bool LoadAll()
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null)
            {
                InventoryPersistenceResult coordinatedResult = coordinator.Load();
                if (!coordinatedResult.Succeeded) Debug.LogWarning($"[Inventory V3] {coordinatedResult.Message}", this);
                RefreshAll();
                return coordinatedResult.Succeeded;
            }

            bool inventoryLoaded = inventoryController.LoadNow();
            bool loadoutLoaded = loadoutController.LoadNow();
            bool featuresLoaded = LoadFeatureState(logFailure: true);
            RefreshAll();
            return inventoryLoaded && loadoutLoaded && featuresLoaded;
        }

        public void ResetAllToDemo()
        {
            suppressAutoSave = true;
            inventoryController.ResetToSeed();
            loadoutController.ResetToDefaults();
            SeedFeatureState();
            suppressAutoSave = false;
            RefreshAll();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && autoSave) SaveAll();
        }

        private InventoryItemDefinition CurrentShopItem => activeVendor?.Stock?.Definition != null &&
                                                           selectedShopIndex >= 0 &&
                                                           selectedShopIndex < activeVendor.Stock.Definition.Stock.Count
            ? activeVendor.Stock.Definition.Stock[selectedShopIndex].Item
            : selectedShopIndex >= 0 && selectedShopIndex < shopItems.Count ? shopItems[selectedShopIndex] : null;

        private InventoryItemDefinition GetShopItem(int index)
        {
            if (index < 0) return null;
            return activeVendor?.Stock?.Definition != null && index < activeVendor.Stock.Definition.Stock.Count
                ? activeVendor.Stock.Definition.Stock[index].Item
                : index < shopItems.Count ? shopItems[index] : null;
        }

        // The recipe book may hold station recipes too, so learned IDs are seeded and validated against the workbench's
        // catalog when one is assigned. This screen still lists only its own cooking catalog.
        private InventoryRecipeCatalog RecipeBookCatalog =>
            workbench != null && workbench.RecipeCatalog != null ? workbench.RecipeCatalog : recipeCatalog;

        // Equipped instances stay in the container while bound to the loadout; crafting must never consume them.
        private Predicate<string> ReservedInstances =>
            loadoutController != null && loadoutController.Equipment != null
                ? loadoutController.Equipment.IsInstanceEquipped
                : (Predicate<string>)null;

        private void BindUI()
        {
            if (uiBound)
            {
                return;
            }

            uiBound = true;
            // Production UI screens bind their own controls.
            if (!legacyPresentation) return;
            Bind(openFeaturesButton, () => OpenFeature(0));
            for (int i = 1; i < featureRoots.Length; i++)
            {
                int captured = i;
                Bind(ButtonAt(0, $"Window/Feature {i:00}"), () => OpenFeature(captured));
            }

            for (int i = 0; i < featureRoots.Length; i++)
            {
                int captured = i;
                Bind(ButtonAt(captured, "Backdrop"), captured == 0 ? (UnityAction)CloseFeatures : BackOrCloseFeature);
                Bind(ButtonAt(captured, "Window/Close Button"), BackOrCloseFeature);
            }

            Bind(ButtonAt(1, "Window/Context Actions/USE Button"), inventoryController.UseSelectedItem);
            Bind(ButtonAt(1, "Window/Context Actions/DROP Button"), inventoryController.DropSelectedItem);
            Bind(ButtonAt(1, "Window/Context Actions/DELETE Button"), () => inventoryController.DeleteSelectedItem());
            Bind(ButtonAt(1, "Window/Context Actions/SPLIT STACK Button"), () => OpenFeature(2));
            Bind(ButtonAt(1, "Window/Context Actions/SELL MODE Button"), () => OpenFeature(12));

            Bind(ButtonAt(2, "Window/Stack Split/Confirm"), ConfirmSplit);
            Bind(ButtonAt(2, "Window/Stack Split/Cancel"), BackOrCloseFeature);
            if (splitSlider != null) splitSlider.onValueChanged.AddListener(HandleSplitSlider);

            int playerChestRows = playerChestPage != null ? playerChestPage.PageSize : 8;
            int chestRows = chestPage != null ? chestPage.PageSize : 8;
            for (int i = 0; i < playerChestRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(playerChestPage, localIndex), () => SelectPlayerChestSlot(playerChestPage.GetSourceIndex(localIndex)));
            }
            for (int i = 0; i < chestRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(chestPage, localIndex), () => SelectChestSlot(chestPage.GetSourceIndex(localIndex)));
            }
            Bind(ButtonAt(3, "Window/Player Inventory/Deposit"), () => DepositSelected());
            Bind(ButtonAt(3, "Window/Chest Inventory/Withdraw"), () => WithdrawSelected());

            int shopRows = shopPage != null ? shopPage.PageSize : 4;
            for (int i = 0; i < shopRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(shopPage, localIndex), () => SelectShopItem(shopPage.GetSourceIndex(localIndex)));
            }
            Bind(ButtonAt(4, "Window/Purchase Details/180 Gold Button"), () => SelectPurchaseCurrencyButton(0));
            Bind(ButtonAt(4, "Window/Purchase Details/1,800 Silver Button"), () => SelectPurchaseCurrencyButton(1));
            Bind(ButtonAt(4, "Window/Purchase Details/7,200 Bronze Button"), () => SelectPurchaseCurrencyButton(2));
            Bind(ButtonAt(4, "Window/Purchase Details/Buy"), () => PurchaseSelected());
            Bind(ButtonAt(4, "Window/Purchase Details/Close"), BackOrCloseFeature);
            shopQuantityChanged ??= _ => RefreshShop();
            if (shopQuantitySlider != null) shopQuantitySlider.onValueChanged.AddListener(shopQuantityChanged);

            Bind(ButtonAt(5, "Window/Dialogue Box/Buy"), () => OpenFeature(4));
            Bind(ButtonAt(5, "Window/Dialogue Box/Sell"), () => OpenFeature(12));
            Bind(ButtonAt(5, "Window/Dialogue Box/Leave"), CloseFeatures);

            int lootRows = lootPage != null ? lootPage.PageSize : 4;
            for (int i = 0; i < lootRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(lootPage, localIndex, "Take"), () => TakeLoot(lootPage.GetSourceIndex(localIndex)));
            }
            Bind(ButtonAt(7, "Window/Loot Actions/TAKE ALL Button"), () => TakeAllLoot());
            Bind(ButtonAt(7, "Window/Loot Actions/DISCARD ALL Button"), () => DisplayLoot.DiscardAll());
            Bind(ButtonAt(7, "Window/Loot Actions/CLOSE Button"), BackOrCloseFeature);

            int hotbarRows = hotbarPage != null ? hotbarPage.PageSize : 8;
            for (int i = 0; i < hotbarRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(hotbarPage, localIndex, "Remove"), () => loadoutController.ClearHotbarSlot(hotbarPage.GetSourceIndex(localIndex)));
            }

            Bind(ButtonAt(11, "Window/Developer Tools/Save"), () => SaveAll());
            Bind(ButtonAt(11, "Window/Developer Tools/Load"), () => LoadAll());

            int sellRows = sellPage != null ? sellPage.PageSize : 8;
            for (int i = 0; i < sellRows; i++)
            {
                int localIndex = i;
                Bind(RowButton(sellPage, localIndex), () => SelectSellSlot(sellPage.GetSourceIndex(localIndex)));
            }
            Bind(ButtonAt(12, "Window/Confirm Sale/Confirm"), () => SellSelected());
            Bind(ButtonAt(12, "Window/Confirm Sale/Cancel"), BackOrCloseFeature);
            sellQuantityChanged ??= _ => RefreshSell();
            if (sellQuantitySlider != null) sellQuantitySlider.onValueChanged.AddListener(sellQuantityChanged);

            Bind(ButtonAt(13, "Window/Pickup Prompt"), () => PickupWorldItem());
            Bind(ButtonAt(13, "Window/Locked State/OK"), () =>
            {
                SetInventoryLocked(false);
                CloseFeatures();
            });
        }

        private void UnbindUI()
        {
            foreach (ButtonBinding binding in buttonBindings)
            {
                if (binding.Button != null) binding.Button.onClick.RemoveListener(binding.Action);
            }
            buttonBindings.Clear();
            if (splitSlider != null) splitSlider.onValueChanged.RemoveListener(HandleSplitSlider);
            if (shopQuantitySlider != null && shopQuantityChanged != null)
                shopQuantitySlider.onValueChanged.RemoveListener(shopQuantityChanged);
            if (sellQuantitySlider != null && sellQuantityChanged != null)
                sellQuantitySlider.onValueChanged.RemoveListener(sellQuantityChanged);
            uiBound = false;
        }

        private void Bind(Button button, UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            button.onClick.AddListener(action);
            buttonBindings.Add(new ButtonBinding(button, action));
        }

        private void ConfirmSplit() => ConfirmSplit(Mathf.RoundToInt(splitSlider?.value ?? 1f));

        /// <summary>Moves <paramref name="amount"/> of the selected stack to a new slot and closes the split on success.</summary>
        public InventoryOperationResult ConfirmSplit(int amount)
        {
            InventoryOperationResult result = inventoryController.SplitSelectedStack(amount);
            NotifyOperation(result, "STACK SPLIT", $"Moved {result.QuantityChanged} items to a new slot.");
            if (result.Succeeded)
            {
                CloseFeatures();
            }
            RefreshAll();
            return result;
        }

        private void HandleSplitSlider(float value)
        {
            RefreshSplit();
        }

        public int SelectedPlayerChestSlot => selectedPlayerChestSlot;
        public int SelectedChestSlot => selectedChestSlot;
        public InventoryChestCoordinator ChestCoordinator => GetComponent<InventoryChestCoordinator>();

        public void SelectPlayerChestSlot(int index)
        {
            selectedPlayerChestSlot = index;
            RefreshChest();
        }

        public void SelectChestSlot(int index)
        {
            selectedChestSlot = index;
            RefreshChest();
        }

        public void SelectShopItem(int index)
        {
            int count = activeVendor?.Stock?.Definition != null
                ? activeVendor.Stock.Definition.Stock.Count
                : shopItems.Count;
            selectedShopIndex = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1));
            RefreshShop();
            // Picking an item to buy jumps controller focus straight to the quantity slider.
            if (legacyPresentation && activeFeatureIndex == 4 && shopQuantitySlider != null && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(shopQuantitySlider.gameObject);
        }

        private void SelectPurchaseCurrency(InventoryCurrency currency)
        {
            selectedPurchaseCurrency = currency;
            selectedPurchaseCurrencyId = DynamicCurrencyId(currency);
            RefreshShop();
        }

        private void SelectPurchaseCurrencyButton(int priceIndex)
        {
            InventoryVendorEntryDefinition entry = activeVendor?.Stock?.Definition != null &&
                                                     selectedShopIndex >= 0 &&
                                                     selectedShopIndex < activeVendor.Stock.Definition.Stock.Count
                ? activeVendor.Stock.Definition.Stock[selectedShopIndex]
                : null;
            if (entry != null && priceIndex >= 0 && priceIndex < entry.Prices.Count &&
                entry.Prices[priceIndex]?.Currency != null)
            {
                selectedPurchaseCurrencyId = entry.Prices[priceIndex].Currency.CurrencyId;
                selectedPurchaseCurrency = LegacyCurrencyFor(selectedPurchaseCurrencyId);
                RefreshShop();
                return;
            }

            SelectPurchaseCurrency((InventoryCurrency)Mathf.Clamp(priceIndex, 0, 2));
        }

        private static InventoryCurrency LegacyCurrencyFor(string currencyId)
        {
            if (currencyId == "malbers.v3.currency.silver") return InventoryCurrency.Silver;
            if (currencyId == "malbers.v3.currency.bronze") return InventoryCurrency.Bronze;
            if (currencyId == "malbers.v3.currency.guild-token") return InventoryCurrency.GuildToken;
            return InventoryCurrency.Gold;
        }

        private void SelectSellSlot(int index)
        {
            // Toggle multi-select: only occupied, sellable stacks can join the selection.
            if (SellBlocker(index) != null)
            {
                selectedSellSlot = index;
                RefreshSell();
                return;
            }

            if (!selectedSellSlots.Remove(index))
            {
                selectedSellSlots.Add(index);
                selectedSellSlot = index; // most-recent becomes the single-select anchor for the quantity slider
            }
            else if (selectedSellSlot == index)
            {
                selectedSellSlot = selectedSellSlots.Count > 0 ? selectedSellSlots.OrderBy(i => i).First() : index;
            }
            RefreshSell();
        }

        // Pre-selects one sellable stack when the sell screen opens with nothing chosen, so the screen is never empty.
        private void SeedSellSelectionIfEmpty()
        {
            if (selectedSellSlots.Count > 0) return;
            if (SellBlocker(selectedSellSlot) == null) { selectedSellSlots.Add(selectedSellSlot); return; }
            for (int i = 0; i < inventoryController.Container.Capacity; i++)
            {
                if (SellBlocker(i) == null) { selectedSellSlots.Add(i); selectedSellSlot = i; return; }
            }
        }

        /// <summary>Container slots currently toggled for sale that still hold a sellable stack, lowest index first.</summary>
        private System.Collections.Generic.List<int> ActiveSellSlots()
        {
            var list = new System.Collections.Generic.List<int>();
            foreach (int idx in selectedSellSlots)
            {
                if (SellBlocker(idx) == null) list.Add(idx);
            }
            list.Sort();
            return list;
        }

        private void SeedFeatureState()
        {
            chest.Clear();
            AddById(chest, "malbers.v3.demo.iron-ore", 18);
            AddById(chest, "malbers.v3.demo.wood-log", 12);
            AddById(chest, "malbers.v3.demo.health-potion", 3);
            AddById(chest, "malbers.v3.demo.raw-meat", 4);

            wallet.TryRestore(new[]
            {
                new InventoryCurrencyBalance(InventoryCurrency.Gold, 1284),
                new InventoryCurrencyBalance(InventoryCurrency.Silver, 8650),
                new InventoryCurrencyBalance(InventoryCurrency.Bronze, 21440),
                new InventoryCurrencyBalance(InventoryCurrency.GuildToken, 7)
            }, out _);

            var learned = new List<string>();
            foreach (InventoryRecipeDefinition recipe in RecipeBookCatalog.Recipes)
            {
                if (recipe != null && recipe.LearnedByDefault)
                {
                    learned.Add(recipe.RecipeId);
                }
            }
            recipeBook.TryRestore(learned, RecipeBookCatalog, out _);

            inventoryController.Catalog.TryGet("malbers.v3.demo.iron-ore", out InventoryItemDefinition ore);
            inventoryController.Catalog.TryGet("malbers.v3.demo.health-potion", out InventoryItemDefinition potion);
            inventoryController.Catalog.TryGet("malbers.v3.demo.hunter-bow", out InventoryItemDefinition bow);
            loot.SetEntries(new InventoryLootEntry[]
            {
                new InventoryLootEntry(InventoryCurrency.Gold, 48),
                new InventoryLootEntry(ore, 12),
                new InventoryLootEntry(potion, 3),
                new InventoryLootEntry(bow, 1)
            });

            interactionLock.Unlock();
            if (notificationManager != null) notificationManager.ClearAll();
            else notifications.Clear();
            selectedPlayerChestSlot = 0;
            selectedChestSlot = 0;
            selectedShopIndex = Mathf.Min(1, shopItems.Count - 1);
            selectedSellSlot = 0;
            selectedPurchaseCurrency = InventoryCurrency.Gold;
            selectedPurchaseCurrencyId = DynamicCurrencyId(selectedPurchaseCurrency);
        }

        private void AddById(InventoryContainer container, string itemId, int quantity)
        {
            if (inventoryController.Catalog.TryGet(itemId, out InventoryItemDefinition item))
            {
                container.Add(item, quantity);
            }
        }

        private bool SaveFeatureState()
        {
            InventoryPersistenceResult result = saveService.Save(chest, wallet, recipeBook, loot);
            if (!result.Succeeded)
            {
                Debug.LogError($"[Inventory V3] {result.Message}", this);
            }
            return result.Succeeded;
        }

        private bool LoadFeatureState(bool logFailure)
        {
            suppressAutoSave = true;
            InventoryPersistenceResult result = saveService.Load(
                chest, wallet, recipeBook, loot, inventoryController.Catalog, RecipeBookCatalog);
            suppressAutoSave = false;
            if (!result.Succeeded && logFailure)
            {
                Debug.LogWarning($"[Inventory V3] {result.Message}", this);
            }
            return result.Succeeded;
        }

        private void HandleFeatureStateChanged()
        {
            RefreshAll();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && started && autoSave && !suppressAutoSave)
            {
                SaveFeatureState();
            }
        }

        private void HandleInventoryChanged()
        {
            RefreshAll();
        }

        private void HandleSelectionChanged(int index)
        {
            selectedPlayerChestSlot = Mathf.Clamp(index, 0, inventoryController.Container.Capacity - 1);
            selectedSellSlot = selectedPlayerChestSlot;
            playerChestPage?.ShowSourceIndex(selectedPlayerChestSlot);
            sellPage?.ShowSourceIndex(selectedSellSlot);
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (inventoryController?.Container == null || chest == null)
            {
                return;
            }
            if (!legacyPresentation)
            {
                if (featureScreens != null)
                    foreach (InventoryFeatureScreen screen in featureScreens)
                        if (screen != null && screen.IsOpen) screen.Refresh();
                GetComponent<InventoryUINavigationCoordinator>()?.RequestRebuild();
                return;
            }

            RefreshActions();
            RefreshSplit();
            RefreshChest();
            RefreshShop();
            RefreshLoot();
            RefreshWallet();
            RefreshNotifications();
            RefreshHotbarShowcase();
            RefreshSell();
            RefreshPickupAndLock();
            GetComponent<InventoryUINavigationCoordinator>()?.RequestRebuild();
        }

        private void RefreshActions()
        {
            if (!legacyPresentation) { RefreshScreen(1); return; }
            InventorySlotState slot = inventoryController.SelectedSlot;
            bool hasItem = slot != null && !slot.IsEmpty;
            TextAt(1, "Window/Selected Item/Preview/Icon").text = hasItem
                ? slot.Definition.DisplayName.Substring(0, 1).ToUpperInvariant()
                : string.Empty;
            TextAt(1, "Window/Selected Item/Rarity").text = hasItem
                ? $"{slot.Definition.Rarity.ToString().ToUpperInvariant()} {slot.Definition.Category.ToString().ToUpperInvariant()}"
                : "EMPTY SLOT";
            TextAt(1, "Window/Selected Item/Name").text = hasItem ? slot.Definition.DisplayName : "No item selected";
            TextAt(1, "Window/Selected Item/Description").text = hasItem ? slot.Definition.Description : string.Empty;
            TextAt(1, "Window/Selected Item/Stack").text = hasItem
                ? $"Stack {slot.Quantity} / {slot.Definition.StackLimit} • Weight {slot.Definition.Weight * slot.Quantity:0.##}"
                : string.Empty;
            Text durability = TextAt(1, "Window/Selected Item/Durability Label");
            Image fill = ImageAt(1, "Window/Selected Item/Durability/Fill");
            float normalized = hasItem && slot.Definition.UsesDurability
                ? slot.Durability / (float)slot.Definition.MaxDurability
                : 0f;
            durability.text = hasItem && slot.Definition.UsesDurability
                ? $"Durability {Mathf.RoundToInt(normalized * 100f)}%"
                : "Durability N/A";
            SetHorizontalFill(fill, normalized);
            SetButtonInteractable(1, "Window/Context Actions/USE Button", hasItem && slot.Definition.Usable);
            SetButtonInteractable(1, "Window/Context Actions/DROP Button", hasItem && slot.Definition.Droppable);
            SetButtonInteractable(1, "Window/Context Actions/DELETE Button", hasItem && slot.Definition.Discardable);
            SetButtonInteractable(1, "Window/Context Actions/SPLIT STACK Button", hasItem && slot.Definition.Stackable && slot.Quantity > 1);
            SetButtonInteractable(1, "Window/Context Actions/SELL MODE Button", hasItem && slot.Definition.Sellable);
        }

        private void RefreshSplit()
        {
            if (!legacyPresentation) { RefreshScreen(2); return; }
            InventorySlotState slot = inventoryController.SelectedSlot;
            bool hasItem = slot != null && !slot.IsEmpty;
            Sprite icon = hasItem ? slot.Definition.Icon : null;
            // Show the real item icon in the before/after frames; the letter stays only as a fallback when an item
            // has no icon assigned.
            string itemInitial = hasItem && icon == null
                ? slot.Definition.DisplayName.Substring(0, 1).ToUpperInvariant()
                : string.Empty;
            SetSplitArtwork("Window/Stack Split/Source", icon, itemInitial);
            SetSplitArtwork("Window/Stack Split/Result", icon, itemInitial);
            int quantity = slot != null && !slot.IsEmpty && slot.Definition.Stackable ? slot.Quantity : 1;
            if (splitSlider != null)
            {
                splitSlider.minValue = 1;
                splitSlider.maxValue = quantity;
                splitSlider.wholeNumbers = true;
                splitSlider.value = Mathf.Clamp(splitSlider.value, 1, quantity);
            }
            int amount = Mathf.RoundToInt(splitSlider?.value ?? 1);
            TextAt(2, "Window/Stack Split/Source/Quantity").text =
                slot != null && !slot.IsEmpty ? $"x{Mathf.Max(0, slot.Quantity - amount)}" : "x0";
            TextAt(2, "Window/Stack Split/Result/Quantity").text = $"x{amount}";
            TextAt(2, "Window/Stack Split/Amount").text = $"{amount} of {quantity}";
        }

        // Drives the item-icon frame for one side (Source/Result) of the stack-split preview: shows the sprite when
        // present, otherwise falls back to the item's initial letter.
        private void SetSplitArtwork(string framePath, Sprite icon, string fallbackLetter)
        {
            Image artwork = ImageAt(2, framePath + "/Artwork");
            if (artwork != null)
            {
                artwork.sprite = icon;
                artwork.enabled = icon != null;
                artwork.preserveAspect = true;
                artwork.raycastTarget = false;
            }
            Text letter = TextAt(2, framePath + "/Icon");
            if (letter != null) letter.text = icon != null ? string.Empty : fallbackLetter;
        }

        private void RefreshChest()
        {
            if (!legacyPresentation) { RefreshScreen(3); return; }
            playerChestPage.SetItemCount(inventoryController.Container.Capacity);
            chestPage.SetItemCount(DisplayChest.Capacity);
            for (int i = 0; i < playerChestPage.PageSize; i++)
            {
                int sourceIndex = playerChestPage.GetSourceIndex(i);
                BindMiniSlot(playerChestPage.GetRow(i), inventoryController.Container.GetSlot(sourceIndex), sourceIndex == selectedPlayerChestSlot);
            }
            for (int i = 0; i < chestPage.PageSize; i++)
            {
                int sourceIndex = chestPage.GetSourceIndex(i);
                BindMiniSlot(chestPage.GetRow(i), DisplayChest.GetSlot(sourceIndex), sourceIndex == selectedChestSlot);
            }
            TextAt(3, "Window/Player Inventory/Title").text = $"PLAYER INVENTORY • {inventoryController.Container.OccupiedSlotCount} / {inventoryController.Container.Capacity}";
            TextAt(3, "Window/Chest Inventory/Title").text = $"WOODEN CHEST - {DisplayChest.OccupiedSlotCount} / {DisplayChest.Capacity}";
            TextAt(3, "Window/Player Inventory/Weight").text =
                $"Carry Weight {CalculateWeight(inventoryController.Container):0.#} / {DemoCarryWeightLimit:0.0}";
        }

        private void RefreshShop()
        {
            if (!legacyPresentation) { EnsurePaymentCurrency(); RefreshScreen(4); return; }
            int shopCount = activeVendor?.Stock?.Definition != null
                ? activeVendor.Stock.Definition.Stock.Count
                : shopItems.Count;
            shopPage.SetItemCount(shopCount);
            InventoryItemDefinition item = CurrentShopItem;
            if (item == null) return;
            InventoryVendorEntryDefinition activeEntry = activeVendor != null
                ? activeVendor.Stock.Definition.Stock[selectedShopIndex]
                : null;
            for (int i = 0; i < shopPage.PageSize; i++)
            {
                int sourceIndex = shopPage.GetSourceIndex(i);
                Transform row = shopPage.GetRow(i);
                InventoryItemDefinition rowItem = GetShopItem(sourceIndex);
                Button button = RowButton(shopPage, i);
                SetButtonColor(button, sourceIndex == selectedShopIndex ? RowSelectedColor : RowDefaultColor);
                if (button != null) button.interactable = rowItem != null;
                SetRowPrimaryText(row, rowItem != null ? $"{rowItem.DisplayName} • {FormatShopRowPrice(sourceIndex, rowItem)}" : string.Empty);
            }
            TextAt(4, "Window/Purchase Details/Rarity").text = $"{item.Rarity.ToString().ToUpperInvariant()} {item.Category.ToString().ToUpperInvariant()}";
            TextAt(4, "Window/Purchase Details/Name").text = item.DisplayName;
            TextAt(4, "Window/Purchase Details/Counts").text = $"Inventory: {inventoryController.Container.GetTotalQuantity(item.ItemId)} - Chests: {InventoryChestRegistry.GetTotalQuantity(item.ItemId)}";
            TextAt(4, "Window/Purchase Details/Desc").text = item.Description;
            Image itemArtwork = ImageAt(4, "Window/Purchase Details/Item Artwork");
            if (itemArtwork != null)
            {
                itemArtwork.sprite = item.Icon;
                itemArtwork.enabled = item.Icon != null;
                itemArtwork.preserveAspect = true;
            }
            if (shopQuantitySlider != null)
            {
                int maximum = inventoryController.Container.GetAddableQuantity(item);
                if (activeVendor != null)
                {
                    int stock = activeVendor.Stock.GetRemainingStock(selectedShopIndex);
                    if (stock >= 0) maximum = Mathf.Min(maximum, stock);
                }
                shopQuantitySlider.minValue = 1;
                shopQuantitySlider.maxValue = Mathf.Max(1, maximum);
                shopQuantitySlider.wholeNumbers = true;
                shopQuantitySlider.value = Mathf.Clamp(shopQuantitySlider.value, 1, shopQuantitySlider.maxValue);
            }
            int quantity = Mathf.RoundToInt(shopQuantitySlider?.value ?? 1f);
            TextAt(4, "Window/Purchase Details/Qty").text = $"x{quantity}";
            string[] paths = { "180 Gold Button", "1,800 Silver Button", "7,200 Bronze Button" };
            if (activeEntry != null)
            {
                if (activeEntry.RequirementMode == InventoryCurrencyRequirementMode.Any &&
                    !activeEntry.Prices.Any(price => price?.Currency != null &&
                                                     price.Currency.CurrencyId == selectedPurchaseCurrencyId))
                {
                    InventoryCurrencyPrice first = activeEntry.Prices.FirstOrDefault(price => price?.Currency != null);
                    if (first != null)
                    {
                        selectedPurchaseCurrencyId = first.Currency.CurrencyId;
                        selectedPurchaseCurrency = LegacyCurrencyFor(selectedPurchaseCurrencyId);
                    }
                }

                vendorPriceList?.Bind(activeEntry, activeVendor.Wallet, selectedPurchaseCurrencyId, currencyId =>
                {
                    selectedPurchaseCurrencyId = currencyId;
                    selectedPurchaseCurrency = LegacyCurrencyFor(currencyId);
                    RefreshShop();
                }, price => VendorUnitPrice(selectedShopIndex, price));

                for (int i = 0; i < paths.Length; i++)
                {
                    InventoryCurrencyPrice dynamicPrice = i < activeEntry.Prices.Count ? activeEntry.Prices[i] : null;
                    TextAt(4, $"Window/Purchase Details/{paths[i]}/Label").text = dynamicPrice?.Currency != null
                        ? $"{VendorUnitPrice(selectedShopIndex, dynamicPrice):N0} {dynamicPrice.Currency.DisplayName.ToUpperInvariant()}"
                        : "N/A";
                    bool selectable = dynamicPrice?.Currency != null &&
                                      activeEntry.RequirementMode == InventoryCurrencyRequirementMode.Any;
                    SetButtonInteractable(4, $"Window/Purchase Details/{paths[i]}", selectable);
                    SetButtonColor(ButtonAt(4, $"Window/Purchase Details/{paths[i]}"),
                        selectable && dynamicPrice.Currency.CurrencyId == selectedPurchaseCurrencyId
                            ? CurrencySelectedColor
                            : CurrencyDefaultColor);
                }
            }
            else
            {
                SetButtonColor(ButtonAt(4, "Window/Purchase Details/180 Gold Button"),
                    selectedPurchaseCurrency == InventoryCurrency.Gold ? CurrencySelectedColor : CurrencyDefaultColor);
                SetButtonColor(ButtonAt(4, "Window/Purchase Details/1,800 Silver Button"),
                    selectedPurchaseCurrency == InventoryCurrency.Silver ? CurrencySelectedColor : CurrencyDefaultColor);
                SetButtonColor(ButtonAt(4, "Window/Purchase Details/7,200 Bronze Button"),
                    selectedPurchaseCurrency == InventoryCurrency.Bronze ? CurrencySelectedColor : CurrencyDefaultColor);
                TextAt(4, "Window/Purchase Details/180 Gold Button/Label").text =
                    $"{InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, InventoryCurrency.Gold):N0} GOLD";
                TextAt(4, "Window/Purchase Details/1,800 Silver Button/Label").text =
                    $"{InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, InventoryCurrency.Silver):N0} SILVER";
                TextAt(4, "Window/Purchase Details/7,200 Bronze Button/Label").text =
                    $"{InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, InventoryCurrency.Bronze):N0} BRONZE";
            }
            long price = activeEntry != null && activeEntry.RequirementMode == InventoryCurrencyRequirementMode.Any
                ? DynamicSelectedPrice(activeEntry, selectedPurchaseCurrencyId) * quantity
                : InventoryCurrencyRules.ConvertGoldPrice(item.BuyPriceGold, selectedPurchaseCurrency) * quantity;
            TextAt(4, "Window/Purchase Details/Buy/Label").text = activeEntry != null &&
                                                                       activeEntry.RequirementMode == InventoryCurrencyRequirementMode.All
                ? "BUY • " + string.Join(" + ", activeEntry.Prices.Where(value => value?.Currency != null)
                    .Select(value => $"{VendorUnitPrice(selectedShopIndex, value) * quantity:N0} {value.Currency.DisplayName.ToUpperInvariant()}"))
                : $"BUY • {price:N0} {CurrencyDisplayName(selectedPurchaseCurrencyId)}";
            bool hasStock = activeVendor == null || activeVendor.Stock.GetRemainingStock(selectedShopIndex) < 0 ||
                            activeVendor.Stock.GetRemainingStock(selectedShopIndex) >= quantity;
            SetButtonInteractable(4, "Window/Purchase Details/Buy", activeVendor != null
                ? hasStock && CanAffordDynamic(activeEntry, activeVendor.Wallet, quantity)
                : wallet.CanAfford(selectedPurchaseCurrency, price));
        }

        private const string GoldCurrencyId = "malbers.v3.currency.gold";

        // Price string shown on a shop-list row. Uses the VENDOR's configured price for the entry (gold preferred,
        // else its first currency) so the list matches what Purchase Details actually charges; falls back to the
        // item's own BuyPriceGold only when there is no vendor entry.
        private string FormatShopRowPrice(int stockIndex, InventoryItemDefinition rowItem)
        {
            if (activeVendor?.Stock?.Definition != null &&
                stockIndex >= 0 && stockIndex < activeVendor.Stock.Definition.Stock.Count)
            {
                InventoryVendorEntryDefinition entry = activeVendor.Stock.Definition.Stock[stockIndex];
                if (entry != null && entry.Prices.Count > 0)
                {
                    InventoryCurrencyPrice chosen =
                        entry.Prices.FirstOrDefault(p => p?.Currency != null && p.Currency.CurrencyId == GoldCurrencyId)
                        ?? entry.Prices.FirstOrDefault(p => p?.Currency != null);
                    if (chosen?.Currency != null) return $"{VendorUnitPrice(stockIndex, chosen):N0} {chosen.Currency.DisplayName}";
                }
            }
            return rowItem != null ? $"{rowItem.BuyPriceGold:N0} Gold" : string.Empty;
        }

        // Sell prices come from the active vendor's quote (its per-item override, the item's condition and upgrades,
        // its rates), else the item's own SellPriceGold. Keeps the sell list, summary and the actual payout consistent.
        private long EffectiveSellGold(InventoryItemDefinition def)
        {
            if (def == null) return 0;
            return activeVendor != null ? activeVendor.QuoteSell(def).UnitPrice : def.SellPriceGold;
        }

        private long EffectiveSellGold(InventorySlotState slot, int quantity = 1)
        {
            if (slot == null || slot.IsEmpty) return 0;
            if (activeVendor != null) return quantity <= 1 ? activeVendor.QuoteSell(slot).UnitPrice : activeVendor.QuoteSell(slot, quantity).Total;
            return slot.Definition.SellPriceGold * (long)Mathf.Max(1, quantity);
        }

        // The price of one item of the open vendor's entry in a currency, as charged.
        private long VendorUnitPrice(int stockIndex, InventoryCurrencyPrice price) =>
            activeVendor?.Stock != null ? activeVendor.Stock.UnitPrice(stockIndex, price) : price?.Amount ?? 0;

        private long DynamicSelectedPrice(InventoryVendorEntryDefinition entry, string currencyId)
        {
            foreach (InventoryCurrencyPrice price in entry.Prices)
                if (price?.Currency != null && price.Currency.CurrencyId == currencyId) return VendorUnitPrice(selectedShopIndex, price);
            return 0;
        }

        private bool CanAffordDynamic(
            InventoryVendorEntryDefinition entry,
            InventoryCurrencyLedger ledger,
            int quantity)
        {
            if (entry == null || ledger == null || quantity <= 0) return false;
            if (entry.RequirementMode == InventoryCurrencyRequirementMode.Any)
            {
                InventoryCurrencyPrice selected = entry.Prices.FirstOrDefault(value =>
                    value?.Currency != null && value.Currency.CurrencyId == selectedPurchaseCurrencyId);
                return selected != null && selected.Amount > 0 &&
                       ledger.CanAfford(selected.Currency.CurrencyId, VendorUnitPrice(selectedShopIndex, selected) * quantity);
            }

            return entry.Prices.Any(value => value?.Currency != null) &&
                   entry.Prices.Where(value => value?.Currency != null).All(value =>
                       value.Amount > 0 && ledger.CanAfford(value.Currency.CurrencyId, VendorUnitPrice(selectedShopIndex, value) * quantity));
        }

        private string CurrencyDisplayName(string currencyId)
        {
            InventoryCurrencyDefinition definition = dynamicCurrencies.FirstOrDefault(value =>
                value != null && value.CurrencyId == currencyId);
            return (definition != null ? definition.DisplayName : selectedPurchaseCurrency.ToString()).ToUpperInvariant();
        }

        private void RefreshLoot()
        {
            if (!legacyPresentation) { RefreshScreen(7); return; }
            lootPage.SetItemCount(DisplayLoot.Entries.Count);
            for (int i = 0; i < lootPage.PageSize; i++)
            {
                int sourceIndex = lootPage.GetSourceIndex(i);
                InventoryLootEntry entry = sourceIndex >= 0 && sourceIndex < DisplayLoot.Entries.Count ? DisplayLoot.Entries[sourceIndex] : null;
                Transform row = lootPage.GetRow(i);
                Text name = RowText(row, "Name");
                if (entry == null || entry.IsEmpty)
                {
                    name.text = "TAKEN";
                    Button take = RowButton(lootPage, i, "Take");
                    if (take != null) take.interactable = false;
                }
                else
                {
                    name.text = entry.Kind == InventoryLootEntryKind.Currency
                        ? $"{CurrencyName(entry.CurrencyId)}  x{entry.Quantity}"
                        : $"{entry.Item.DisplayName}  x{entry.Quantity}";
                    Button take = RowButton(lootPage, i, "Take");
                    if (take != null) take.interactable = true;
                }
            }
            TextAt(7, "Window/Loot Actions/Capacity").text = $"INVENTORY • {inventoryController.Container.OccupiedSlotCount} / {inventoryController.Container.Capacity} slots";
            float currentWeight = CalculateWeight(inventoryController.Container);
            float lootWeight = 0f;
            bool hasLoot = false;
            foreach (InventoryLootEntry entry in DisplayLoot.Entries)
            {
                if (entry == null || entry.IsEmpty) continue;
                hasLoot = true;
                if (entry.Kind == InventoryLootEntryKind.Item && entry.Item != null)
                    lootWeight += entry.Item.Weight * entry.Quantity;
            }
            // Fully-looted popups leave nothing to take or discard, so the bulk actions go inert alongside the per-row
            // Take buttons. That leaves Close as the only usable control, so controller focus falls back onto it
            // instead of stranding on a disabled Take action.
            SetButtonInteractable(7, "Window/Loot Actions/TAKE ALL Button", hasLoot);
            SetButtonInteractable(7, "Window/Loot Actions/DISCARD ALL Button", hasLoot);
            TextAt(7, "Window/Loot Actions/Weight").text =
                $"Taking all adds {lootWeight:0.#} weight\n{currentWeight + lootWeight:0.#} / {DemoCarryWeightLimit:0.0} projected";
        }

        private void RefreshWallet()
        {
            if (!legacyPresentation) { RefreshScreen(8); return; }
            int count = Mathf.Max(dynamicCurrencies.Count, Enum.GetValues(typeof(InventoryCurrency)).Length);
            walletPage.SetItemCount(count);
            for (int i = 0; i < walletPage.PageSize; i++)
            {
                int sourceIndex = walletPage.GetSourceIndex(i);
                InventoryCurrencyDefinition currency = sourceIndex >= 0 && sourceIndex < dynamicCurrencies.Count ? dynamicCurrencies[sourceIndex] : null;
                long balance = currency != null && currencyAccount?.Ledger != null
                    ? currencyAccount.Ledger.GetBalance(currency.CurrencyId)
                    : wallet.GetBalance((InventoryCurrency)sourceIndex);
                Transform row = walletPage.GetRow(i);
                RowText(row, "Value").text = balance.ToString("N0");
                if (currency != null)
                {
                    RowText(row, "Name").text =
                        currency.DisplayName.ToUpperInvariant();
                }
            }
        }

        private void RefreshNotifications()
        {
            if (!legacyPresentation) { RefreshScreen(9); return; }
            for (int i = 0; i < 4; i++)
            {
                Transform root = FindFeature(9, $"Window/Notification Stack/Notification {i + 1}");
                InventoryNotificationEntry entry = i < notifications.Entries.Count ? notifications.Entries[i] : null;
                if (root == null) continue;
                root.gameObject.SetActive(entry != null);
                if (entry == null) continue;
                TextAt(9, $"Window/Notification Stack/Notification {i + 1}/Title").text = entry.Title;
                TextAt(9, $"Window/Notification Stack/Notification {i + 1}/Body").text = entry.Body;
                TextAt(9, $"Window/Notification Stack/Notification {i + 1}/Timer").text = $"{entry.RemainingSeconds:0.0}s";
                TextAt(9, $"Window/Notification Stack/Notification {i + 1}/Icon").text =
                    entry.Kind == InventoryNotificationKind.Warning || entry.Kind == InventoryNotificationKind.Error ? "!" : "✓";
            }
        }

        private void RefreshHotbarShowcase()
        {
            if (!legacyPresentation) { RefreshScreen(10); return; }
            hotbarPage.SetItemCount(loadoutController.Hotbar.Capacity);
            for (int i = 0; i < hotbarPage.PageSize; i++)
            {
                int sourceIndex = hotbarPage.GetSourceIndex(i);
                InventoryItemDefinition item = loadoutController.Hotbar.GetAssignment(sourceIndex);
                int quantity = item != null ? inventoryController.Container.GetTotalQuantity(item.ItemId) : 0;
                Transform row = hotbarPage.GetRow(i);
                Image art = RowImage(row, "Production Item Icon");
                art.enabled = item != null;
                art.sprite = item?.Icon;
                art.preserveAspect = true;
                RowText(row, "Qty").text = item != null
                    ? loadoutController.Equipment.IsEquipped(item.ItemId) ? "E" : $"x{quantity}"
                    : string.Empty;
                Transform durabilityRoot = row?.Find("Durability");
                bool usesDurability = item != null && item.UsesDurability;
                if (durabilityRoot != null) durabilityRoot.gameObject.SetActive(usesDurability);
                if (usesDurability)
                {
                    int slotIndex = inventoryController.Container.FindFirst(item.ItemId);
                    InventorySlotState slot = slotIndex >= 0 ? inventoryController.Container.GetSlot(slotIndex) : null;
                    float normalized = slot != null ? slot.Durability / (float)item.MaxDurability : 0f;
                    SetHorizontalFill(RowImage(row, "Durability/Fill"), normalized);
                }
                Button remove = RowButton(hotbarPage, i, "Remove");
                if (remove != null) remove.interactable = item != null;
            }
        }

        private void RefreshSell()
        {
            if (!legacyPresentation) { RefreshScreen(12); return; }
            sellPage.SetItemCount(inventoryController.Container.Capacity);
            for (int i = 0; i < sellPage.PageSize; i++)
            {
                int sourceIndex = sellPage.GetSourceIndex(i);
                InventorySlotState slot = inventoryController.Container.GetSlot(sourceIndex);
                Transform row = sellPage.GetRow(i);
                BindMiniSlot(row, slot, selectedSellSlots.Contains(sourceIndex));
                Text price = RowText(row, "Price");
                price.text = slot != null && !slot.IsEmpty ? $"{EffectiveSellGold(slot)} g" : "—";
            }

            System.Collections.Generic.List<int> active = ActiveSellSlots();
            bool multi = active.Count > 1;

            // Single-select uses the quantity slider; multi-select sells full stacks, so the slider/question hide.
            InventorySlotState single = active.Count == 1 ? inventoryController.Container.GetSlot(active[0]) : null;
            int maximum = single != null ? single.Quantity : 1;
            if (sellQuantitySlider != null)
            {
                sellQuantitySlider.minValue = 1;
                sellQuantitySlider.maxValue = Mathf.Max(1, maximum);
                sellQuantitySlider.wholeNumbers = true;
                sellQuantitySlider.value = Mathf.Clamp(sellQuantitySlider.value, 1, sellQuantitySlider.maxValue);
                SetActive(12, "Window/Confirm Sale/Slider", !multi);
            }
            SetActive(12, "Window/Confirm Sale/Question", !multi);

            int amount = Mathf.RoundToInt(sellQuantitySlider?.value ?? 1f);
            long total;
            string itemLine;
            string amountLine;
            if (multi)
            {
                total = 0;
                int units = 0;
                foreach (int idx in active)
                {
                    InventorySlotState s = inventoryController.Container.GetSlot(idx);
                    total += EffectiveSellGold(s, s.Quantity);
                    units += s.Quantity;
                }
                itemLine = $"{active.Count} items selected • {units} units";
                amountLine = $"Sell {active.Count} stacks • {total:N0} Gold";
            }
            else if (single != null)
            {
                total = EffectiveSellGold(single, amount);
                itemLine = $"{single.Definition.DisplayName} • Available stack: {single.Quantity}";
                amountLine = $"{amount} items • {total:N0} Gold";
            }
            else
            {
                total = 0;
                itemLine = "No sellable item selected";
                amountLine = "0 items • 0 Gold";
            }

            TextAt(12, "Window/Sell Inventory/Total").text = $"Selected total: {total:N0} Gold";
            TextAt(12, "Window/Confirm Sale/Item").text = itemLine;
            TextAt(12, "Window/Confirm Sale/Amount").text = amountLine;
            SetButtonInteractable(12, "Window/Confirm Sale/Confirm", active.Count > 0);
        }

        private void RefreshPickupAndLock()
        {
            if (!legacyPresentation) { RefreshScreen(13); return; }
            InventoryItemDefinition pickupItem = null;
            inventoryController.Catalog.TryGet("malbers.v3.demo.iron-sword", out pickupItem);
            bool hasCapacity = pickupItem != null && inventoryController.Container.GetAddableQuantity(pickupItem) > 0;
            TextAt(13, "Window/Locked State/Icon").text = interactionLock.IsLocked ? "×" : "✓";
            TextAt(13, "Window/Locked State/Title").text = interactionLock.IsLocked
                ? "INVENTORY UNAVAILABLE"
                : "INVENTORY AVAILABLE";
            TextAt(13, "Window/Locked State/Reason").text = interactionLock.IsLocked
                ? interactionLock.Reason
                : "Inventory access is available.";
            TextAt(13, "Window/Locked State/OK/Label").text = interactionLock.IsLocked ? "UNLOCK" : "CLOSE";
            Text capacityText = TextAt(13, "Window/Capacity Warning/Text");
            capacityText.text =
                !hasCapacity
                    ? $"INVENTORY FULL • {inventoryController.Container.OccupiedSlotCount} / {inventoryController.Container.Capacity} slots"
                    : $"CAPACITY AVAILABLE • {inventoryController.Container.OccupiedSlotCount} / {inventoryController.Container.Capacity} slots";
            capacityText.color = new Color32(232, 224, 199, 255);
            Image capacityPanel = ImageAt(13, "Window/Capacity Warning");
            if (capacityPanel != null)
                capacityPanel.color = hasCapacity ? RowSelectedColor : new Color32(123, 29, 29, 255);
        }

        private void BindMiniSlot(int featureIndex, string path, InventorySlotState slot, bool selected)
        {
            bool occupied = slot != null && !slot.IsEmpty;
            Image art = ImageAt(featureIndex, path + "/Production Item Icon");
            if (art != null)
            {
                art.enabled = occupied;
                art.sprite = occupied ? slot.Definition.Icon : null;
                art.preserveAspect = true;
            }
            Text quantity = TextAt(featureIndex, path + "/Quantity");
            if (quantity != null) quantity.text = occupied ? $"x{slot.Quantity}" : string.Empty;
            Image frame = ImageAt(featureIndex, path + "/Production Selection Frame");
            if (frame != null) frame.gameObject.SetActive(selected);
        }

        private static void BindMiniSlot(Transform root, InventorySlotState slot, bool selected)
        {
            if (root == null) return;
            bool occupied = slot != null && !slot.IsEmpty;
            Image art = RowImage(root, "Production Item Icon");
            if (art != null)
            {
                art.enabled = occupied;
                art.sprite = occupied ? slot.Definition.Icon : null;
                art.preserveAspect = true;
            }
            Text quantity = RowText(root, "Quantity");
            if (quantity != null) quantity.text = occupied ? $"x{slot.Quantity}" : string.Empty;
            Image frame = RowImage(root, "Production Selection Frame");
            if (frame != null) frame.gameObject.SetActive(selected);
        }

        private static Button RowButton(InventoryPagedCollectionView view, int localIndex, string relativePath = null)
        {
            Transform row = view?.GetRow(localIndex);
            Transform target = string.IsNullOrEmpty(relativePath) ? row : row?.Find(relativePath);
            return target != null ? target.GetComponent<Button>() : null;
        }

        private static Text RowText(Transform row, string relativePath)
        {
            return row?.Find(relativePath)?.GetComponent<Text>();
        }

        private static Image RowImage(Transform row, string relativePath)
        {
            return row?.Find(relativePath)?.GetComponent<Image>();
        }

        private static void SetRowPrimaryText(Transform row, string value)
        {
            if (row == null) return;
            Text label = row.GetComponent<Text>() ?? row.GetComponentInChildren<Text>(true);
            if (label != null) label.text = value;
        }

        private void NotifyOperation(InventoryOperationResult result, string successTitle, string successBody)
        {
            Notify(
                result.Succeeded ? InventoryNotificationKind.Success : InventoryNotificationKind.Warning,
                result.Succeeded ? successTitle : "ACTION FAILED",
                result.Succeeded ? successBody : result.Message);
        }

        private void SeedNotificationExamples()
        {
            Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.item-equipped", "ITEM EQUIPPED"), InventoryLocalization.Get("inventory-v3.notify.sample.equipped", "Iron Sword"));
            Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.recipe-learned", "RECIPE LEARNED"), InventoryLocalization.Get("inventory-v3.notify.sample.recipe", "Perfect Roast available"));
            Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.inventory-full", "INVENTORY FULL"), InventoryLocalization.Get("inventory-v3.notify.sample.full", "Store, drop or sell an item"));
            Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.item-acquired", "ITEM ACQUIRED"), InventoryLocalization.Get("inventory-v3.notify.sample.acquired", "Health Potion x3"));
        }

        private InventoryNotificationHandle Notify(InventoryNotificationKind kind, string title, string body,
            Sprite icon = null, float? duration = null, string coalesceKey = null, int quantity = 0)
        {
            return notificationManager != null
                ? notificationManager.Notify(kind, title, body, icon, duration, coalesceKey, quantity)
                : notifications.Push(kind, title, body, duration ?? 4f);
        }

        private InventoryNotificationHandle NotifyItem(InventoryNotificationKind kind, string title,
            InventoryItemDefinition item, int quantity, string body = null)
        {
            return notificationManager != null
                ? notificationManager.NotifyItem(kind, title, item, quantity, body: body)
                : notifications.Push(kind, title, body ?? item?.DisplayName ?? string.Empty, 4f, item);
        }

        private void SetHorizontalFill(Image image, float normalized)
        {
            if (image == null) return;
            RectTransform rect = image.rectTransform;
            Vector2 anchorMax = rect.anchorMax;
            anchorMax.x = Mathf.Clamp01(normalized);
            rect.anchorMax = anchorMax;
        }

        private void SetButtonInteractable(int featureIndex, string path, bool interactable)
        {
            Button button = ButtonAt(featureIndex, path);
            if (button != null) button.interactable = interactable;
        }

        private void SetActive(int featureIndex, string path, bool active)
        {
            Transform t = FindFeature(featureIndex, path);
            if (t != null && t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
        }

        private static void SetButtonColor(Button button, Color color)
        {
            if (button != null && button.targetGraphic != null)
                button.targetGraphic.color = color;
        }

        private static float CalculateWeight(InventoryContainer container)
        {
            float total = 0f;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot != null && !slot.IsEmpty)
                    total += slot.Definition.Weight * slot.Quantity;
            }
            return total;
        }

        private void RefreshScreen(int index)
        {
            InventoryFeatureScreen screen = GetScreen(index);
            if (screen != null && screen.IsOpen) screen.Refresh();
        }

        private Transform FindFeature(int featureIndex, string path)
        {
            if (featureRoots == null || featureIndex < 0 || featureIndex >= featureRoots.Length || featureRoots[featureIndex] == null)
            {
                return null;
            }
            return featureRoots[featureIndex].transform.Find(path);
        }

        private Text TextAt(int featureIndex, string path)
        {
            string key = featureIndex + ":" + path;
            if (!textCache.TryGetValue(key, out Text text))
            {
                text = FindFeature(featureIndex, path)?.GetComponent<Text>();
                textCache[key] = text;
            }
            return text;
        }

        private Image ImageAt(int featureIndex, string path)
        {
            string key = featureIndex + ":" + path;
            if (!imageCache.TryGetValue(key, out Image image))
            {
                image = FindFeature(featureIndex, path)?.GetComponent<Image>();
                imageCache[key] = image;
            }
            return image;
        }

        private Button ButtonAt(int featureIndex, string path)
        {
            string key = featureIndex + ":" + path;
            if (!buttonCache.TryGetValue(key, out Button button))
            {
                button = FindFeature(featureIndex, path)?.GetComponent<Button>();
                buttonCache[key] = button;
            }
            return button;
        }

        private Slider SliderAt(int featureIndex, string path)
        {
            return FindFeature(featureIndex, path)?.GetComponent<Slider>();
        }

        private bool ValidateConfiguration()
        {
            bool valid = inventoryController != null && loadoutController != null && recipeCatalog != null;
            valid &= shopItems != null && currencyAccount != null && dynamicCurrencies != null;
            if (!legacyPresentation)
            {
                if (!valid) Debug.LogError("[Inventory V3] Feature showcase configuration is incomplete.", this);
                return valid;
            }

            valid &= featureMockupRoot != null && openFeaturesButton != null && featureRoots != null && featureRoots.Length == 14;
            valid &= shopItems != null;
            valid &= currencyAccount != null && dynamicCurrencies != null;
            valid &= playerChestPage != null && chestPage != null && shopPage != null;
            valid &= lootPage != null && walletPage != null && hotbarPage != null && sellPage != null;
            if (!valid)
            {
                Debug.LogError("[Inventory V3] Feature showcase configuration is incomplete. Run the V3 demo configurator.", this);
            }
            return valid;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryV3Controller inventory,
            InventoryLoadoutController loadout,
            InventoryRecipeCatalog recipes,
            Transform mockupRoot,
            Button openButton,
            GameObject[] roots,
            IEnumerable<InventoryItemDefinition> vendorItems,
            InventoryCurrencyAccount playerCurrency,
            IEnumerable<InventoryCurrencyDefinition> currencies)
        {
            inventoryController = inventory;
            loadoutController = loadout;
            recipeCatalog = recipes;
            featureMockupRoot = mockupRoot;
            openFeaturesButton = openButton;
            featureRoots = roots;
            shopItems = new List<InventoryItemDefinition>(vendorItems);
            currencyAccount = playerCurrency;
            dynamicCurrencies = currencies != null
                ? new List<InventoryCurrencyDefinition>(currencies)
                : new List<InventoryCurrencyDefinition>();
        }

        public void EditorConfigurePagedCollections(
            InventoryPagedCollectionView playerInventory,
            InventoryPagedCollectionView chestInventory,
            InventoryPagedCollectionView shop,
            InventoryPagedCollectionView recipes,
            InventoryPagedCollectionView ingredients,
            InventoryPagedCollectionView lootRows,
            InventoryPagedCollectionView currencies,
            InventoryPagedCollectionView hotbarRows,
            InventoryPagedCollectionView sellRows)
        {
            playerChestPage = playerInventory;
            chestPage = chestInventory;
            shopPage = shop;
            lootPage = lootRows;
            walletPage = currencies;
            hotbarPage = hotbarRows;
            sellPage = sellRows;
        }

        public void EditorConfigurePeripheralViews(InventoryVendorPriceListView priceList)
        {
            vendorPriceList = priceList;
        }

        /// <summary>Switches to production UI screens (or back to the original windows) and sets the screens.</summary>
        public void EditorConfigurePresentation(bool legacy, IEnumerable<InventoryFeatureScreen> screens)
        {
            legacyPresentation = legacy;
            featureScreens = screens != null ? new List<InventoryFeatureScreen>(screens) : new List<InventoryFeatureScreen>();
            if (!legacy)
            {
                featureMockupRoot = null;
                openFeaturesButton = null;
                featureRoots = new GameObject[14];
            }
        }

        public void EditorConfigureNotifications(InventoryNotificationManager manager)
        {
            notificationManager = manager;
        }
#endif

        private sealed class ButtonBinding
        {
            public ButtonBinding(Button button, UnityAction action)
            {
                Button = button;
                Action = action;
            }
            public Button Button { get; }
            public UnityAction Action { get; }
        }
    }
}
