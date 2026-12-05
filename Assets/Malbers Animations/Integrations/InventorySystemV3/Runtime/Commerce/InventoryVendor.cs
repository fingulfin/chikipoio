using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    internal sealed class InventoryVendorSaveData
    {
        public int schemaVersion = InventoryVendor.SaveSchemaVersion;
        public string vendorId;
        public int[] stock;
        public string[] stockKeys;
        public List<InventoryVendorCurrencySaveData> balances = new List<InventoryVendorCurrencySaveData>();
        // Schema 2: buyback and restock timers. Schema 1 files load with none (timers start from the load).
        public List<InventoryBuybackSaveData> buyback = new List<InventoryBuybackSaveData>();
        public double[] restockTimes;
        public double playSeconds;
        // Add-on state (IInventoryVendorExtensionState), for example a reputation counter.
        public List<InventoryVendorExtensionSaveData> extensions = new List<InventoryVendorExtensionSaveData>();
    }

    [Serializable]
    public sealed class InventoryVendorExtensionSaveData
    {
        public string key;
        public string json;
    }

    [Serializable]
    internal sealed class InventoryVendorCurrencySaveData
    {
        public string currencyId;
        public long balance;
    }

    [DisallowMultipleComponent]
    public sealed class InventoryVendor : MonoBehaviour, IInventoryWorldState, IInventoryPlayTimeAware
    {
        [SerializeField] private InventoryVendorDefinition definition;
        [InventoryShowIf(nameof(playerCurrencyAccount), InventoryShowWhen.NotSet)]
        [SerializeField] private List<InventoryCurrencyDefinition> currencies = new List<InventoryCurrencyDefinition>();
        [SerializeField] private InventoryCurrencyDefinition defaultSellCurrency;
        [SerializeField] private InventoryCurrencyAccount playerCurrencyAccount;
        [SerializeField] private InventoryV3Controller playerInventory;
        [SerializeField] private InventoryFeatureShowcaseController featureShowcase;
        [SerializeField] private InventoryShopCameraHook cameraHook;
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();
        [Tooltip("After the player buys something here: the item, how many, and what it cost (all currencies added together).")]
        [SerializeField] private InventoryVendorTradeEvent onPurchased = new InventoryVendorTradeEvent();
        [Tooltip("After the player sells something here: the item, how many, and what they received.")]
        [SerializeField] private InventoryVendorTradeEvent onSold = new InventoryVendorTradeEvent();
        [Tooltip("After the player buys back something they sold here: the item, how many, and what it cost.")]
        [SerializeField] private InventoryVendorTradeEvent onBoughtBack = new InventoryVendorTradeEvent();
        [Tooltip("After this vendor's stock refills.")]
        [SerializeField] private UnityEvent onRestocked = new UnityEvent();
        [SerializeField] private bool useCoordinatedPersistence = true;
        [Tooltip("How an item's condition and upgrades change what this vendor pays. Empty uses the defaults: a broken item sells for 25%, +8% per enhancement level; gems, runes, and enchantments need a profile with a modification catalog.")]
        [SerializeField] private InventorySellValueProfile sellValueProfile;
        [Tooltip("How many recent sales the player can buy back here. The oldest drops off first.")]
        [SerializeField, Range(1, 30)] private int buybackCapacity = InventoryVendorBuyback.DefaultCapacity;
        [Tooltip("The time restock timers run on. Play Time counts only while playing and is saved with the vendor; Real Time keeps counting while the game is closed.")]
        [SerializeField] private InventoryCraftClockMode restockClock = InventoryCraftClockMode.PlayTime;
        [Tooltip("Empty the buyback list whenever this vendor restocks.")]
        [SerializeField] private bool clearBuybackOnRestock;

        public const int SaveSchemaVersion = 2;

        private InventoryVendorStock stock;
        private InventoryVendorBuyback buyback;
        private readonly InventoryPlayTimeClock playClock = new InventoryPlayTimeClock();
        private readonly InventoryRealTimeClock realClock = new InventoryRealTimeClock();
        private IInventoryGameClock clockOverride;
        private float restockCheckTimer;
        private const float RestockCheckSeconds = 1f;
        private IInventoryPriceModifier[] builtInModifiers;
        private readonly List<IInventoryPriceModifier> componentModifiers = new List<IInventoryPriceModifier>();
        private readonly List<IInventoryPriceModifier> quoteModifiers = new List<IInventoryPriceModifier>();
        private readonly List<IInventoryVendorAccessGate> accessGates = new List<IInventoryVendorAccessGate>();
        private readonly List<IInventoryVendorEntryGate> entryGates = new List<IInventoryVendorEntryGate>();
        private readonly List<IInventoryVendorStandingSource> standingSources = new List<IInventoryVendorStandingSource>();
        private readonly List<IInventoryVendorExtensionState> extensionStates = new List<IInventoryVendorExtensionState>();
        private InventoryCurrencyLedger wallet;
        private string savePath;
        private bool suppressSave;
        private bool shopViewOpen;

        public InventoryVendorStock Stock => stock;
        /// <summary>Recent sales the player can buy back, newest first.</summary>
        public InventoryVendorBuyback Buyback => buyback ?? (buyback = new InventoryVendorBuyback(buybackCapacity));
        public string VendorId => definition != null ? definition.VendorId : string.Empty;
        public InventoryCurrencyLedger Wallet => playerCurrencyAccount != null && playerCurrencyAccount.Ledger != null
            ? playerCurrencyAccount.Ledger
            : wallet;

        private void Awake()
        {
            if (definition == null)
            {
                enabled = false;
                return;
            }

            stock = new InventoryVendorStock(definition);
            stock.UnitPriceResolver = (index, currencyId) => QuoteBuy(index, currencyId).UnitPrice;
            wallet = new InventoryCurrencyLedger(currencies);
            stock.StartRestockClock(RestockClock.Now);
            stock.Restocked += HandleRestocked;
            savePath = Path.Combine(
                InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", $"vendor-{definition.VendorId}.json");
            stock.Changed += Save;
            wallet.Changed += Save;
            Buyback.Changed += Save;
            if (!useCoordinatedPersistence) Load();
        }

        private void OnEnable() => InventoryWorldStateRegistry.Register(this);

        private void OnDisable() => InventoryWorldStateRegistry.Unregister(this);

        private void OnDestroy()
        {
            if (stock != null) stock.Changed -= Save;
            if (wallet != null) wallet.Changed -= Save;
            if (buyback != null) buyback.Changed -= Save;
            if (stock != null) stock.Restocked -= HandleRestocked;
        }

        // ─── Restock ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The clock restock timers run on (see <see cref="restockClock"/>).</summary>
        public IInventoryGameClock RestockClock =>
            clockOverride ?? (restockClock == InventoryCraftClockMode.PlayTime ? playClock : (IInventoryGameClock)realClock);

        /// <summary>Replaces the restock clock (for a day/night system or tests). Null goes back to the setting.</summary>
        public void SetRestockClock(IInventoryGameClock clock) => clockOverride = clock;

        private void Update()
        {
            if (stock == null) return;
            playClock.Advance(Time.deltaTime);
            restockCheckTimer += Time.unscaledDeltaTime;
            if (restockCheckTimer < RestockCheckSeconds) return;
            restockCheckTimer = 0f;
            stock.Tick(RestockClock.Now);
        }

        /// <summary>Refills timed entries whose interval has passed. Runs once a second, when the shop opens, and after a load.</summary>
        public bool CheckRestock() => stock != null && stock.Tick(RestockClock.Now);

        /// <summary>
        /// Refills every entry that restocks (Manual and Every) now. Hook it to a UnityEvent, for example when the
        /// player sleeps or a new day starts.
        /// </summary>
        public void Restock()
        {
            if (stock != null) stock.RestockNow(RestockClock.Now);
        }

        /// <summary>Seconds until a sold-out or low timed entry refills, or -1 when it isn't waiting on a timer.</summary>
        public double SecondsUntilRestock(int entryIndex) => stock != null ? stock.SecondsUntilRestock(entryIndex, RestockClock.Now) : -1;

        private void HandleRestocked()
        {
            if (clearBuybackOnRestock) Buyback.Clear();
            Invoke(() => onRestocked?.Invoke());
        }

        public void Open()
        {
            shopViewOpen = true;
            CheckRestock();
            featureShowcase?.OpenVendor(this);
            cameraHook?.Open();
            onOpened.Invoke();
        }

        public void Close()
        {
            // Route through the shared feature window when present so a single close path
            // is used; CloseFeatures calls back into NotifyShopViewClosed, which is
            // idempotent, so the trailing call here is a no-op in that case and the
            // fallback when no showcase is wired.
            if (featureShowcase != null) featureShowcase.CloseFeatures();
            NotifyShopViewClosed();
        }

        /// <summary>
        /// Restores the shop camera and raises the closed event without re-closing the
        /// shared feature window. The feature showcase calls this when the shop UI closes
        /// through its own controls (Close button, dialogue Leave, Cancel input). Idempotent
        /// so it is safe to call from both the showcase and a direct <see cref="Close"/>.
        /// </summary>
        public void NotifyShopViewClosed()
        {
            if (!shopViewOpen) return;
            shopViewOpen = false;
            cameraHook?.Close();
            onClosed.Invoke();
        }

        public InventoryVendorDefinition Definition => definition;
        public Sprite Portrait => definition != null ? definition.Portrait : null;

        /// <summary>Checks a purchase without making it. See <see cref="InventoryVendorStock.CanPurchase"/>.</summary>
        public bool CanPurchase(int stockIndex, int quantity, string currencyId, out InventoryOperationResult blocker,
            out string blockingCurrencyId)
        {
            blockingCurrencyId = null;
            if (playerInventory == null || stock == null)
            {
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Player inventory is unavailable.");
                return false;
            }
            if (!CheckGates(stockIndex, out blocker)) return false;
            return stock.CanPurchase(stockIndex, quantity, currencyId, Wallet, playerInventory.Container, out blocker, out blockingCurrencyId);
        }

        public InventoryOperationResult Purchase(int stockIndex, int quantity, string currencyId)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Purchase);
            if (playerInventory == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Player inventory is unavailable.");
            if (!CheckGates(stockIndex, out InventoryOperationResult gate)) return gate;
            InventoryOperationResult result = stock.Purchase(stockIndex, quantity, currencyId, Wallet, playerInventory.Container,
                out IReadOnlyList<KeyValuePair<string, long>> charged);
            if (result.Succeeded)
                RaiseTransaction(new InventoryVendorTransaction(this, InventoryVendorTransactionKind.Purchase,
                    definition.Stock[stockIndex].Item, quantity, charged));
            return result;
        }

        // ─── Cart ────────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Checks a cart without buying anything: gates, stock (lines for the same entry add up), bag space for every
        /// line together, and the money for every line together. On failure, <paramref name="failedLine"/> is the line at
        /// fault (−1 when it's the whole cart, such as a refusal) and <paramref name="blockingCurrencyId"/> names a short currency.
        /// </summary>
        public bool CanPurchaseCart(IReadOnlyList<InventoryCartLine> lines, out int failedLine, out InventoryOperationResult blocker,
            out string blockingCurrencyId)
        {
            failedLine = -1;
            blockingCurrencyId = null;
            blocker = InventoryOperationResult.Success(0);
            if (lines == null || lines.Count == 0)
            {
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "The cart is empty.");
                return false;
            }
            if (playerInventory == null || stock == null)
            {
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Player inventory is unavailable.");
                return false;
            }
            if (!CheckGates(-1, out blocker)) return false;
            InventoryContainer bag = playerInventory.Container.CreateWorkingCopy();
            var taken = new Dictionary<int, int>();
            var totals = new Dictionary<string, long>();
            var lastLineFor = new Dictionary<string, int>();
            for (int i = 0; i < lines.Count; i++)
            {
                InventoryCartLine line = lines[i];
                failedLine = i;
                if (line.EntryIndex < 0 || line.EntryIndex >= definition.Stock.Count || line.Quantity <= 0 || definition.Stock[line.EntryIndex]?.Item == null)
                {
                    blocker = InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Purchase request is invalid.");
                    return false;
                }
                if (!CheckGates(line.EntryIndex, out blocker)) return false;
                InventoryVendorEntryDefinition entry = definition.Stock[line.EntryIndex];
                taken.TryGetValue(line.EntryIndex, out int already);
                int remaining = stock.GetRemainingStock(line.EntryIndex);
                if (remaining >= 0 && remaining < already + line.Quantity)
                {
                    blocker = InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Vendor stock is insufficient.");
                    return false;
                }
                taken[line.EntryIndex] = already + line.Quantity;
                InventoryOperationResult fits = bag.Add(entry.Item, line.Quantity);
                if (!fits.Succeeded || fits.QuantityChanged != line.Quantity)
                {
                    blocker = InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "Inventory capacity is insufficient.");
                    return false;
                }
                bool charged = false;
                foreach (InventoryCurrencyPrice price in entry.Prices)
                {
                    if (price?.Currency == null) continue;
                    string id = price.Currency.CurrencyId;
                    if (entry.RequirementMode == InventoryCurrencyRequirementMode.Any && id != line.CurrencyId) continue;
                    long amount;
                    try { amount = checked(stock.UnitPrice(line.EntryIndex, price) * line.Quantity); }
                    catch (OverflowException)
                    {
                        blocker = InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Purchase price overflowed.");
                        return false;
                    }
                    totals.TryGetValue(id, out long sum);
                    totals[id] = sum + amount;
                    lastLineFor[id] = i;
                    charged = true;
                }
                if (!charged)
                {
                    blockingCurrencyId = line.CurrencyId;
                    blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The selected currencies are insufficient.");
                    return false;
                }
            }
            InventoryCurrencyLedger playerWallet = Wallet;
            foreach (KeyValuePair<string, long> total in totals)
            {
                if (playerWallet != null && playerWallet.CanAfford(total.Key, total.Value)) continue;
                failedLine = lastLineFor[total.Key];
                blockingCurrencyId = total.Key;
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The selected currencies are insufficient.");
                return false;
            }
            failedLine = -1;
            return true;
        }

        /// <summary>
        /// Buys a whole cart, or nothing: everything is checked first, and if any line still fails, the lines already
        /// bought are undone. Each bought line raises its own purchase event once the whole cart has gone through.
        /// </summary>
        public InventoryOperationResult PurchaseCart(IReadOnlyList<InventoryCartLine> lines, out int failedLine)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Purchase);
            if (!CanPurchaseCart(lines, out failedLine, out InventoryOperationResult blocker, out _)) return blocker;
            InventoryCurrencyLedger playerWallet = Wallet;
            var done = new List<KeyValuePair<int, IReadOnlyList<KeyValuePair<string, long>>>>();
            int quantity = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                InventoryCartLine line = lines[i];
                InventoryOperationResult bought = stock.Purchase(line.EntryIndex, line.Quantity, line.CurrencyId, playerWallet, playerInventory.Container,
                    out IReadOnlyList<KeyValuePair<string, long>> charged);
                if (!bought.Succeeded)
                {
                    for (int j = done.Count - 1; j >= 0; j--)
                    {
                        InventoryCartLine undo = lines[done[j].Key];
                        foreach (KeyValuePair<string, long> refund in done[j].Value) playerWallet.Add(refund.Key, refund.Value, "Cart rollback");
                        playerInventory.Container.Remove(definition.Stock[undo.EntryIndex].Item, undo.Quantity);
                        stock.ReturnStock(undo.EntryIndex, undo.Quantity);
                    }
                    failedLine = i;
                    return bought;
                }
                done.Add(new KeyValuePair<int, IReadOnlyList<KeyValuePair<string, long>>>(i, charged));
                quantity += line.Quantity;
            }
            foreach (KeyValuePair<int, IReadOnlyList<KeyValuePair<string, long>>> line in done)
                RaiseTransaction(new InventoryVendorTransaction(this, InventoryVendorTransactionKind.Purchase,
                    definition.Stock[lines[line.Key].EntryIndex].Item, lines[line.Key].Quantity, line.Value));
            failedLine = -1;
            return InventoryOperationResult.Success(quantity);
        }

        // ─── Events ──────────────────────────────────────────────────────────────────────────────────────────────

        // ─── Gates and standing ──────────────────────────────────────────────────────────────────────────────────

        /// <summary>Raised when something that affects prices or locks changed (for example the player's reputation), so open screens redraw.</summary>
        public event Action PricesChanged;

        /// <summary>Tells open shop screens to redraw their prices and locks.</summary>
        public void NotifyPricesChanged() => Invoke(() => PricesChanged?.Invoke());

        /// <summary>False, with the reason, while an <see cref="IInventoryVendorAccessGate"/> on this vendor refuses service.</summary>
        public bool CanTrade(out string reason)
        {
            reason = null;
            GetComponents(accessGates);
            foreach (IInventoryVendorAccessGate gate in accessGates)
                if (gate != null && !gate.CanTrade(this, out reason))
                {
                    if (string.IsNullOrEmpty(reason)) reason = "This vendor won't trade with you.";
                    return false;
                }
            return true;
        }

        /// <summary>False, with the reason (for example "Requires Friendly"), while an entry gate locks a stock entry.</summary>
        public bool IsEntryAvailable(int entryIndex, out string reason)
        {
            reason = null;
            GetComponents(entryGates);
            foreach (IInventoryVendorEntryGate gate in entryGates)
                if (gate != null && !gate.IsAvailable(this, entryIndex, out reason))
                {
                    if (string.IsNullOrEmpty(reason)) reason = "Locked";
                    return false;
                }
            return true;
        }

        /// <summary>How the player stands with this vendor, when something on it reports a standing.</summary>
        public bool TryGetStanding(out InventoryVendorStanding standing)
        {
            standing = default;
            GetComponents(standingSources);
            foreach (IInventoryVendorStandingSource source in standingSources)
                if (source != null && source.TryGetStanding(this, out standing)) return true;
            return false;
        }

        private bool CheckGates(int entryIndex, out InventoryOperationResult blocker)
        {
            blocker = InventoryOperationResult.Success(0);
            if (!CanTrade(out string refusal))
            {
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, refusal);
                return false;
            }
            if (entryIndex >= 0 && !IsEntryAvailable(entryIndex, out string locked))
            {
                blocker = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, locked);
                return false;
            }
            return true;
        }

        /// <summary>Raised after every trade at this vendor commits (never for a failed or rolled-back trade).</summary>
        public event Action<InventoryVendorTransaction> Transaction;

        /// <summary>Raised after every trade at any vendor commits. For quests, achievements, and analytics.</summary>
        public static event Action<InventoryVendorTransaction> AnyTransaction;

        // Play mode without a domain reload keeps statics: drop listeners left from the last run.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AnyTransaction = null;

        public UnityEvent OnRestocked => onRestocked;

        private void RaiseTransaction(InventoryVendorTransaction transaction)
        {
            // A listener that throws must not undo or break a trade that has already happened.
            Invoke(() => Transaction?.Invoke(transaction));
            Invoke(() => AnyTransaction?.Invoke(transaction));
            InventoryVendorTradeEvent unityEvent = transaction.Kind == InventoryVendorTransactionKind.Purchase ? onPurchased
                : transaction.Kind == InventoryVendorTransactionKind.Sale ? onSold : onBoughtBack;
            Invoke(() => unityEvent?.Invoke(transaction.Item, transaction.Quantity, transaction.TotalAmount));
        }

        private void Invoke(Action action)
        {
            try { action(); }
            catch (Exception exception) { Debug.LogException(exception, this); }
        }

        // ─── Prices ──────────────────────────────────────────────────────────────────────────────────────────────

        public InventorySellValueProfile SellValueProfile => sellValueProfile;

        /// <summary>The currency this vendor pays in for an item: the item's own sell currency, else the vendor default.</summary>
        public InventoryCurrencyDefinition SaleCurrencyFor(InventoryItemDefinition item) =>
            item != null && item.SellCurrency != null ? item.SellCurrency : defaultSellCurrency;

        /// <summary>
        /// Works out a price through the pipeline: the listed price, then the built-in modifiers (item condition,
        /// vendor rates), any <see cref="IInventoryPriceModifier"/> on this GameObject, and global ones. Everything
        /// that shows or charges a price at this vendor uses this.
        /// </summary>
        public InventoryPriceQuote Quote(in InventoryPriceQuery query)
        {
            long unitBase;
            switch (query.Direction)
            {
                case InventoryPriceDirection.Buy:
                    unitBase = definition != null ? definition.ListedPrice(query.EntryIndex, query.CurrencyId) : 0;
                    break;
                case InventoryPriceDirection.Sell:
                    // Per-vendor sell price overrides the item's fallback SellPriceGold.
                    unitBase = query.Item == null ? 0 : definition != null ? definition.ResolveSellPriceGold(query.Item) : query.Item.SellPriceGold;
                    break;
                default:
                    unitBase = 0;
                    break;
            }
            return InventoryVendorPricing.Quote(in query, unitBase, CollectModifiers());
        }

        /// <summary>The price of an entry in a currency, as charged.</summary>
        public InventoryPriceQuote QuoteBuy(int entryIndex, string currencyId, int quantity = 1)
        {
            InventoryItemDefinition item = definition != null && entryIndex >= 0 && entryIndex < definition.Stock.Count
                ? definition.Stock[entryIndex]?.Item : null;
            InventoryPriceQuote quote = Quote(new InventoryPriceQuery(this, item, InventoryPriceDirection.Buy, currencyId, quantity, entryIndex));
            if (!CanTrade(out string refusal)) quote.Block(refusal);
            else if (!IsEntryAvailable(entryIndex, out string locked)) quote.Block(locked);
            return quote;
        }

        /// <summary>What this vendor pays for items from a slot, in the item's sale currency, allowing for its condition and upgrades.</summary>
        public InventoryPriceQuote QuoteSell(InventorySlotState slot, int quantity = 1)
        {
            InventoryItemDefinition item = slot != null && !slot.IsEmpty ? slot.Definition : null;
            string currencyId = SaleCurrencyFor(item)?.CurrencyId;
            return Quote(new InventoryPriceQuery(this, item, InventoryPriceDirection.Sell, currencyId, quantity, -1,
                InventoryItemState.FromSlot(slot)));
        }

        /// <summary>What this vendor pays for an item in plain condition (no instance), for lists that show a price per item type.</summary>
        public InventoryPriceQuote QuoteSell(InventoryItemDefinition item, int quantity = 1) =>
            Quote(new InventoryPriceQuery(this, item, InventoryPriceDirection.Sell, SaleCurrencyFor(item)?.CurrencyId, quantity));

        private List<IInventoryPriceModifier> CollectModifiers()
        {
            if (builtInModifiers == null)
                builtInModifiers = new IInventoryPriceModifier[]
                {
                    new InventoryItemConditionPriceModifier(() => sellValueProfile),
                    new InventoryVendorRatesPriceModifier(() => definition)
                };
            quoteModifiers.Clear();
            quoteModifiers.AddRange(builtInModifiers);
            GetComponents(componentModifiers);
            quoteModifiers.AddRange(componentModifiers);
            return quoteModifiers;
        }

        public InventoryOperationResult Sell(int playerSlot, int quantity)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Sell);
            InventorySlotState slot = playerInventory?.Container.GetSlot(playerSlot);
            if (slot == null || slot.IsEmpty || !slot.Definition.Sellable || quantity <= 0 || quantity > slot.Quantity ||
                SaleCurrencyFor(slot.Definition) == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Item cannot be sold.");
            }

            if (!CanTrade(out string refusal)) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, refusal);
            InventoryCurrencyDefinition saleCurrency = SaleCurrencyFor(slot.Definition);
            InventoryPriceQuote quote = QuoteSell(slot, quantity);
            if (quote.IsBlocked) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, quote.BlockReason);
            if (quote.Overflowed) return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Sale price overflowed.");
            long value = quote.Total;
            InventoryCurrencyLedger playerWallet = Wallet;
            if (value <= 0 || playerWallet == null || !playerWallet.Add(saleCurrency.CurrencyId, value, $"Sale {slot.Definition.DisplayName}"))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Sale currency could not be added.");
            }

            // The slot may be cleared by the removal, so note exactly what is being sold first.
            InventoryItemDefinition soldItem = slot.Definition;
            string soldInstance = slot.InstanceId;
            var soldState = new InventoryItemState(slot.Definition, quantity, slot.Durability, slot.AcquiredOrder, slot.InstanceId, slot.Modifications);
            InventoryOperationResult removed = playerInventory.Container.RemoveAt(playerSlot, quantity);
            if (!removed.Succeeded)
            {
                playerWallet.Spend(saleCurrency.CurrencyId, value, "Sale rollback");
                return removed;
            }

            Buyback.Add(new InventoryBuybackRecord(soldState, saleCurrency.CurrencyId, quote.UnitPrice, DateTime.UtcNow.Ticks));
            RaiseTransaction(new InventoryVendorTransaction(this, InventoryVendorTransactionKind.Sale, soldItem, quantity,
                new[] { new KeyValuePair<string, long>(saleCurrency.CurrencyId, value) }, soldInstance));
            return removed;
        }

        // ─── Buyback ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Checks a buyback without making it. On failure, <paramref name="blocker"/> is what BuyBack would return.</summary>
        public bool CanBuyBack(int recordIndex, out InventoryOperationResult blocker)
        {
            blocker = CheckBuyBack(recordIndex, out _);
            return blocker.Succeeded;
        }

        /// <summary>
        /// Buys back a sold item for exactly what the player was paid, restoring the same instance (durability,
        /// enhancement, gems, runes, enchantment). Nothing changes unless it all succeeds.
        /// </summary>
        public InventoryOperationResult BuyBack(int recordIndex)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Purchase);
            InventoryOperationResult check = CheckBuyBack(recordIndex, out InventoryBuybackRecord record);
            if (!check.Succeeded) return check;
            InventoryCurrencyLedger playerWallet = Wallet;
            long cost = record.TotalPaid;
            if (cost > 0 && !playerWallet.Spend(record.CurrencyId, cost, $"Buyback {record.Item.Definition.DisplayName}"))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The buyback could not be charged.");
            InventoryOperationResult inserted = playerInventory.Container.TryInsertExisting(record.Item, out _);
            if (!inserted.Succeeded)
            {
                if (cost > 0) playerWallet.Add(record.CurrencyId, cost, "Buyback rollback");
                return inserted;
            }
            Buyback.RemoveAt(recordIndex);
            RaiseTransaction(new InventoryVendorTransaction(this, InventoryVendorTransactionKind.Buyback, record.Item.Definition,
                record.Quantity, new[] { new KeyValuePair<string, long>(record.CurrencyId, cost) }, record.Item.InstanceId));
            return inserted;
        }

        private InventoryOperationResult CheckBuyBack(int recordIndex, out InventoryBuybackRecord record)
        {
            record = Buyback.Get(recordIndex);
            if (record == null || record.Item.IsEmpty)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Nothing to buy back.");
            if (playerInventory == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Player inventory is unavailable.");
            if (!CanTrade(out string refusal)) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, refusal);
            if (record.UnitPaid > 0 && record.TotalPaid == 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Buyback price overflowed.");
            InventoryCurrencyLedger playerWallet = Wallet;
            if (record.TotalPaid > 0 && (playerWallet == null || !playerWallet.CanAfford(record.CurrencyId, record.TotalPaid)))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The selected currencies are insufficient.");
            // Try the insert on a copy first, so a full bag never costs anything.
            InventoryOperationResult fits = playerInventory.Container.CreateWorkingCopy().TryInsertExisting(record.Item, out _);
            if (!fits.Succeeded)
                return fits.Code == InventoryOperationCode.NoChange
                    ? fits
                    : InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "Inventory capacity is insufficient.");
            return InventoryOperationResult.Success(record.Quantity);
        }

        // Saved with its scene by the persistence coordinator.
        public event Action StateChanged;
        public string PersistentId => VendorId;
        public string StateKind => "vendor";
        public Scene StateScene => gameObject.scene;
        public bool IsPersistent => useCoordinatedPersistence && stock != null && wallet != null && !string.IsNullOrWhiteSpace(VendorId);

        public InventoryVendorSnapshot CaptureSnapshot()
        {
            var snapshot = new InventoryVendorSnapshot
            {
                vendorId = VendorId,
                stock = CaptureStock(),
                stockKeys = stock?.EntryKeys(),
                buyback = CaptureBuyback(),
                restockTimes = CaptureRestockTimes(),
                playSeconds = CapturePlaySeconds(),
                extensions = CaptureExtensions()
            };
            IReadOnlyDictionary<string, long> balances = CaptureVendorBalances();
            if (balances != null)
                foreach (KeyValuePair<string, long> balance in balances)
                    snapshot.balances.Add(new InventoryNamedBalanceSaveData { id = balance.Key, amount = balance.Value });
            snapshot.balances.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return snapshot;
        }

        /// <summary>Checks a snapshot, then applies it. Nothing changes when it is invalid.</summary>
        public bool TryRestoreSnapshot(InventoryVendorSnapshot saved, InventoryItemCatalog catalog, out string error)
        {
            var balances = new List<KeyValuePair<string, long>>();
            if (saved?.balances != null)
                foreach (InventoryNamedBalanceSaveData balance in saved.balances)
                    if (balance != null) balances.Add(new KeyValuePair<string, long>(balance.id, balance.amount));
            // Match saved stock to entries by key, so a shop whose stock list was reordered still loads correctly.
            int[] savedStock = saved != null && stock != null ? stock.MapToEntries(saved.stockKeys, saved.stock, stock.CaptureStock()) : saved?.stock;
            double[] savedTimes = saved != null && stock != null && saved.restockTimes != null && saved.stockKeys != null && saved.restockTimes.Length == saved.stockKeys.Length
                ? stock.MapToEntries(saved.stockKeys, saved.restockTimes, stock.CaptureRestockTimes()) : saved?.restockTimes;
            if (saved == null || !CanRestoreState(savedStock, balances)) { error = $"Vendor '{VendorId}' state is invalid."; return false; }
            if (!CanRestoreBuyback(saved.buyback, catalog, out string buybackError)) { error = $"Vendor '{VendorId}': {buybackError}"; return false; }
            if (!RestoreState(savedStock, balances) || !RestoreBuyback(saved.buyback, catalog)) { error = $"Vendor '{VendorId}' restore failed."; return false; }
            RestoreRestock(savedTimes, saved.playSeconds);
            RestoreExtensions(saved.extensions);
            error = null;
            return true;
        }

        string IInventoryWorldState.CaptureState() => JsonUtility.ToJson(CaptureSnapshot());

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            InventoryVendorSnapshot saved;
            try { saved = JsonUtility.FromJson<InventoryVendorSnapshot>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            return TryRestoreSnapshot(saved, catalog ?? (playerInventory != null ? playerInventory.Catalog : null), out error);
        }

        /// <summary>Play time that passed while the vendor's scene was not loaded; restock timers catch up.</summary>
        public void AdvancePlayTime(double seconds)
        {
            if (seconds > 0d) playClock.Advance(seconds);
        }

        public void Save()
        {
            StateChanged?.Invoke();
            if (useCoordinatedPersistence || suppressSave || stock == null || wallet == null) return;
            var data = new InventoryVendorSaveData
            {
                vendorId = definition.VendorId,
                stock = stock.CaptureStock(),
                stockKeys = stock.EntryKeys(),
                buyback = Buyback.Capture(),
                restockTimes = stock.CaptureRestockTimes(),
                playSeconds = playClock.Now,
                extensions = CaptureExtensions()
            };
            foreach (KeyValuePair<string, long> balance in wallet.CaptureBalances())
            {
                data.balances.Add(new InventoryVendorCurrencySaveData
                {
                    currencyId = balance.Key,
                    balance = balance.Value
                });
            }
            AtomicJsonFile.WriteAllText(savePath, JsonUtility.ToJson(data, true));
        }

        public bool Load()
        {
            if (useCoordinatedPersistence) return false;
            if (!File.Exists(savePath)) return false;
            try
            {
                InventoryVendorSaveData data = JsonUtility.FromJson<InventoryVendorSaveData>(File.ReadAllText(savePath));
                if (data == null || data.schemaVersion < 1 || data.schemaVersion > SaveSchemaVersion || data.vendorId != definition.VendorId) return false;
                var balances = new List<KeyValuePair<string, long>>();
                if (data.balances != null)
                {
                    foreach (InventoryVendorCurrencySaveData balance in data.balances)
                        if (balance != null) balances.Add(new KeyValuePair<string, long>(balance.currencyId, balance.balance));
                }
                suppressSave = true;
                int[] savedStock = stock.MapToEntries(data.stockKeys, data.stock, stock.CaptureStock());
                bool valid = stock.RestoreStock(savedStock) && wallet.RestoreBalances(balances) &&
                             Buyback.Restore(data.buyback, playerInventory != null ? playerInventory.Catalog : null);
                RestoreRestock(data.restockTimes, data.playSeconds);
                RestoreExtensions(data.extensions);
                suppressSave = false;
                return valid;
            }
            catch (Exception exception)
            {
                suppressSave = false;
                Debug.LogWarning($"[Inventory V3] Could not load vendor '{name}': {exception.Message}", this);
                return false;
            }
        }

        public int[] CaptureStock() => stock?.CaptureStock();

        public IReadOnlyDictionary<string, long> CaptureVendorBalances() => wallet?.CaptureBalances();

        public List<InventoryBuybackSaveData> CaptureBuyback() => Buyback.Capture();

        public double[] CaptureRestockTimes() => stock?.CaptureRestockTimes();

        /// <summary>Saved state of every <see cref="IInventoryVendorExtensionState"/> on this vendor.</summary>
        public List<InventoryVendorExtensionSaveData> CaptureExtensions()
        {
            var data = new List<InventoryVendorExtensionSaveData>();
            GetComponents(extensionStates);
            foreach (IInventoryVendorExtensionState state in extensionStates)
            {
                if (state == null || string.IsNullOrEmpty(state.StateKey)) continue;
                string json;
                try { json = state.CaptureState(); }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                    continue;
                }
                data.Add(new InventoryVendorExtensionSaveData { key = state.StateKey, json = json ?? string.Empty });
            }
            return data;
        }

        /// <summary>Gives each add-on its saved state. Keys with no matching add-on, and add-ons with no saved state, are skipped.</summary>
        public void RestoreExtensions(IReadOnlyList<InventoryVendorExtensionSaveData> saved)
        {
            if (saved == null) return;
            GetComponents(extensionStates);
            foreach (InventoryVendorExtensionSaveData entry in saved)
            {
                if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
                foreach (IInventoryVendorExtensionState state in extensionStates)
                    if (state != null && state.StateKey == entry.key)
                        Invoke(() => state.RestoreState(entry.json));
            }
        }
        public double CapturePlaySeconds() => playClock.Now;

        /// <summary>
        /// Restores restock timers and the vendor's play time, then catches up (a Real Time vendor restocks for time
        /// spent away). Missing times, from an older save, restart the timers from now.
        /// </summary>
        public void RestoreRestock(IReadOnlyList<double> times, double playSeconds)
        {
            if (stock == null) return;
            if (playSeconds > 0 && !double.IsNaN(playSeconds) && !double.IsInfinity(playSeconds)) playClock.Now = playSeconds;
            if (!stock.RestoreRestockTimes(times)) stock.StartRestockClock(RestockClock.Now);
            stock.Tick(RestockClock.Now);
        }

        public bool CanRestoreBuyback(IReadOnlyList<InventoryBuybackSaveData> saved, InventoryItemCatalog catalog, out string error) =>
            Buyback.CanRestore(saved, catalog, out error);

        public bool RestoreBuyback(IReadOnlyList<InventoryBuybackSaveData> saved, InventoryItemCatalog catalog)
        {
            suppressSave = true;
            bool result = Buyback.Restore(saved, catalog);
            suppressSave = false;
            return result;
        }

        public bool RestoreState(IReadOnlyList<int> restoredStock, IEnumerable<KeyValuePair<string, long>> balances)
        {
            if (stock == null || wallet == null) return false;
            suppressSave = true;
            bool result = stock.RestoreStock(restoredStock) && wallet.RestoreBalances(balances);
            suppressSave = false;
            return result;
        }

        public bool CanRestoreState(IReadOnlyList<int> restoredStock, IEnumerable<KeyValuePair<string, long>> balances)
        {
            return stock != null && wallet != null && stock.CanRestoreStock(restoredStock) && wallet.CanRestoreBalances(balances);
        }


#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryVendorDefinition vendorDefinition,
            IEnumerable<InventoryCurrencyDefinition> currencyDefinitions,
            InventoryCurrencyDefinition sellCurrency,
            InventoryCurrencyAccount playerAccount,
            InventoryV3Controller inventory,
            InventoryFeatureShowcaseController showcase,
            InventoryShopCameraHook shopCamera = null)
        {
            definition = vendorDefinition;
            currencies = currencyDefinitions != null
                ? new List<InventoryCurrencyDefinition>(currencyDefinitions)
                : new List<InventoryCurrencyDefinition>();
            defaultSellCurrency = sellCurrency;
            playerCurrencyAccount = playerAccount;
            playerInventory = inventory;
            featureShowcase = showcase;
            cameraHook = shopCamera;
        }

        public void EditorSetSellValueProfile(InventorySellValueProfile profile) => sellValueProfile = profile;
#endif
    }
}
