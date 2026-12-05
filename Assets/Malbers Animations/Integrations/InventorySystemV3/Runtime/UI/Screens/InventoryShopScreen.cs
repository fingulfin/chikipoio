using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) shop purchase screen (feature 4): Buy / Sell header tabs, the stock list with prices and stock
    /// left, and the selected item's detail, payment options, quantity, total, and balance. The Buy button names the
    /// first thing stopping the purchase (Out of stock, No bag space, Not enough Gold) before it is pressed.
    /// </summary>
    [InventoryDescription("Shop: list, details, payment, compare, cart and hold-to-buy", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryShopScreen : InventoryFeatureScreen
    {
        public const int ShopFeatureIndex = 4;
        public const int SellFeatureIndex = 12;
        public const int MaxPaymentOptions = 4;

        [SerializeField] private RectTransform list;
        [SerializeField] private InventoryKitDetail detail;
        [SerializeField] private TMP_Text paymentNote;
        [SerializeField] private List<InventoryKitButton> payments = new List<InventoryKitButton>();
        [SerializeField] private InventoryKitStepper quantity;
        [SerializeField] private TMP_Text total;
        [SerializeField] private TMP_Text balance;
        [SerializeField] private InventoryKitButton buyButton;
        [SerializeField] private InventoryKitCurrencyChip wallet;
        [SerializeField] private InventoryKitFilterBar filterBar;
        [SerializeField] private GridLayoutGroup paymentGrid;
        [SerializeField] private RectTransform compareCard;
        [InventoryShowIf(nameof(compareCard))]
        [SerializeField] private InventoryKitFacts compareFacts;
        [SerializeField] private RectTransform breakdownCard;
        [InventoryShowIf(nameof(breakdownCard))]
        [SerializeField] private InventoryKitFacts breakdownFacts;
        [SerializeField] private InventoryModificationCatalog modifications;
        [SerializeField] private InventoryKitButton addToCartButton;
        [SerializeField] private InventoryKitButton cartButton;
        [SerializeField] private Image buyFill;
        [SerializeField] private RectTransform cartPanel;
        [InventoryShowIf(nameof(cartPanel))]
        [SerializeField] private RectTransform cartList;
        [InventoryShowIf(nameof(cartPanel))]
        [SerializeField] private TMP_Text cartTitle;
        [InventoryShowIf(nameof(cartPanel))]
        [SerializeField] private InventoryKitFacts cartTotals;

        /// <summary>How long Y (F) or the Buy button is held to buy (SH-D15). A shorter press adds to the cart.</summary>
        public const float BuyHoldSeconds = 0.5f;
        private enum HoldSource { None, Pointer, Action, Submit }
        private readonly InventoryHoldProgress hold = new InventoryHoldProgress(BuyHoldSeconds);
        private HoldSource holdSource;
        private bool actionDown;
        private bool subscribed;
        private readonly List<CartRowView> cartRows = new List<CartRowView>();

        private sealed class CartRowView
        {
            public InventoryKitRow row;
            public InventoryKitButton minus;
            public InventoryKitButton plus;
            public InventoryKitButton remove;
        }

        /// <summary>Filter and sort for the Buy list, kept for the session.</summary>
        private static InventoryShopListState listState = new InventoryShopListState(3);

        // The chosen filter and sort survive between shops, but not between play sessions.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => listState = new InventoryShopListState(3);
        private const float FactRowHeight = 32f;

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();
        private readonly List<int> visible = new List<int>();
        private InventoryInstanceStatService statService;
        private List<InventoryShopPrice> prices = new List<InventoryShopPrice>();
        private bool refreshing;
        private bool showsRestockTimer;
        private float timerRefresh;

        public override int FeatureIndex => ShopFeatureIndex;
        public override Selectable FirstSelectable => rows.Count > 0 ? rows[0].button : buyButton != null ? buyButton.button : null;
        public IReadOnlyList<InventoryKitRow> Rows => rows;
        public IReadOnlyList<InventoryKitButton> Payments => payments;
        public InventoryKitButton BuyButton => buyButton;
        public InventoryKitStepper Quantity => quantity;
        public InventoryKitFilterBar FilterBar => filterBar;
        /// <summary>The stock entry each visible row shows, in order.</summary>
        public IReadOnlyList<int> VisibleEntries => visible;
        public static InventoryShopListState ListState => listState;
        /// <summary>True while the comparison with equipped gear shows.</summary>
        public bool ShowsComparison => compareCard != null && compareCard.gameObject.activeSelf;
        /// <summary>True while the price breakdown shows.</summary>
        public bool ShowsBreakdown => breakdownCard != null && breakdownCard.gameObject.activeSelf;
        public InventoryKitFacts CompareFacts => compareFacts;
        public InventoryKitFacts BreakdownFacts => breakdownFacts;
        public InventoryKitButton AddToCartButton => addToCartButton;
        public InventoryKitButton CartButton => cartButton;
        /// <summary>True while the cart shows in place of the item details.</summary>
        public bool CartOpen { get; private set; }
        public int CartRowCount => cartRows.FindAll(view => view.row.gameObject.activeSelf).Count;
        public InventoryKitRow CartRow(int line) => line >= 0 && line < cartRows.Count ? cartRows[line].row : null;
        public InventoryKitFacts CartTotals => cartTotals;
        /// <summary>Hold progress 0–1 while Buy (or Check out) is held.</summary>
        public float HoldProgress => hold.Progress;
        public bool Holding => hold.IsHolding;
        /// <summary>What the Buy button says is stopping the purchase, or null when it can go ahead.</summary>
        public string Blocker { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            WireVendorTabs(window, ShopFeatureIndex, index => features?.OpenFeature(index));
            for (int i = 0; i < payments.Count; i++)
            {
                int index = i;
                payments[i].button.onClick.AddListener(() => SelectPayment(index));
            }
            if (quantity != null) quantity.Changed += _ => { if (!refreshing) Refresh(); };
            if (buyButton != null)
            {
                InventoryPointerHoldRelay relay = buyButton.GetComponent<InventoryPointerHoldRelay>();
                if (relay != null)
                {
                    relay.Pressed += () => BeginHold(HoldSource.Pointer);
                    relay.Released += () => EndHold(HoldSource.Pointer);
                }
            }
            if (addToCartButton != null) addToCartButton.button.onClick.AddListener(() =>
            {
                if (CartOpen) SetCartOpen(false);
                else AddSelectedToCart();
            });
            if (cartButton != null) cartButton.button.onClick.AddListener(() =>
            {
                if (CartOpen) features?.ClearCart();
                else SetCartOpen(true);
            });
            if (filterBar != null)
            {
                filterBar.ChipPressed += chip =>
                {
                    if (chip.IsOverflow) listState.CycleOverflow();
                    else listState.Choose(chip.Key);
                    Refresh();
                };
                filterBar.SortPressed += CycleSort;
            }
        }

        /// <summary>Default → Price → Rarity → Name. Right-stick click, R, or the Sort button.</summary>
        public void CycleSort()
        {
            listState.NextSort();
            Refresh();
        }

        public override void Show()
        {
            CartOpen = false;
            base.Show();
            window?.SelectTab(0);
            if (quantity != null) quantity.Set(1, false);
            if (!subscribed && input != null)
            {
                input.CommandStarted += HandleStarted;
                input.CommandReleased += HandleReleased;
                subscribed = true;
            }
        }

        public override void Hide()
        {
            CancelHold();
            actionDown = false;
            if (subscribed && input != null)
            {
                input.CommandStarted -= HandleStarted;
                input.CommandReleased -= HandleReleased;
            }
            subscribed = false;
            CartOpen = false;
            base.Hide();
        }

        public override bool TryStepBack()
        {
            if (!CartOpen) return false;
            SetCartOpen(false);
            return true;
        }

        /// <summary>Shows the cart in place of the item details, or goes back to browsing.</summary>
        public void SetCartOpen(bool open)
        {
            if (open && (features == null || features.CartCount == 0)) open = false;
            if (CartOpen == open) return;
            CancelHold();
            CartOpen = open;
            if (window != null && window.promptBar != null) window.promptBar.SetEntries(Prompts());
            Refresh();
            if (open && cartRows.Count > 0 && cartRows[0].row.gameObject.activeSelf) cartRows[0].row.button.Select();
            else if (!open && rows.Count > 0) rows[0].button.Select();
        }

        /// <summary>A tap of Y (F), or the Add to cart button: the selected item and quantity go into the cart.</summary>
        public void AddSelectedToCart()
        {
            if (features == null) return;
            int entry = features.SelectedShopIndex;
            if (features.ShopItemAt(entry) == null || features.ShopEntryLock(entry) != null || features.ShopRemainingStock(entry) == 0) return;
            features.AddToCart(entry, quantity != null ? quantity.Value : 1, features.SelectedPaymentCurrencyId);
            if (quantity != null) quantity.Set(1, false);
            Refresh();
        }

        /// <summary>What completing a hold does: buy the selected item, or check out the cart.</summary>
        public InventoryVendorOperationResult Commit()
        {
            if (CartOpen)
            {
                InventoryVendorOperationResult result = features.Checkout();
                if (features.CartCount == 0) SetCartOpen(false);
                else Refresh();
                return result;
            }
            return Blocker == null ? Buy() : new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, Blocker);
        }

        private void HandleStarted(InventoryInputCommand command)
        {
            if (!IsOpen || features == null) return;
            if (command == InventoryInputCommand.FocusActions)
            {
                actionDown = true;
                BeginHold(HoldSource.Action);
            }
            else if (command == InventoryInputCommand.Submit && buyButton != null && UnityEngine.EventSystems.EventSystem.current != null &&
                     UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == buyButton.gameObject)
                BeginHold(HoldSource.Submit);
        }

        private void HandleReleased(InventoryInputCommand command)
        {
            if (command == InventoryInputCommand.FocusActions)
            {
                bool tapped = actionDown && (holdSource != HoldSource.Action || hold.IsHolding);
                actionDown = false;
                EndHold(HoldSource.Action);
                if (tapped && IsOpen && !CartOpen) AddSelectedToCart();
            }
            else if (command == InventoryInputCommand.Submit) EndHold(HoldSource.Submit);
        }

        /// <summary>Starts a hold (when there's something to buy or check out).</summary>
        private void BeginHold(HoldSource source)
        {
            bool available = CartOpen ? features.CanCheckout(out _, out _) : Blocker == null;
            if (!available) return;
            hold.Begin(Time.unscaledTime);
            holdSource = source;
            ShowFill(0f);
        }

        private void EndHold(HoldSource source)
        {
            if (holdSource != source) return;
            CancelHold();
        }

        private void CancelHold()
        {
            hold.Cancel();
            holdSource = HoldSource.None;
            ShowFill(0f);
        }

        private void ShowFill(float value)
        {
            if (buyFill == null) return;
            buyFill.type = Image.Type.Filled;
            buyFill.fillMethod = Image.FillMethod.Horizontal;
            buyFill.fillAmount = value;
            buyFill.enabled = value > 0f;
        }

        public void SelectPayment(int index)
        {
            if (features == null || index < 0 || index >= prices.Count || features.ShopRequiresAllPrices(features.SelectedShopIndex)) return;
            features.SelectPaymentCurrency(prices[index].CurrencyId);
        }

        public InventoryVendorOperationResult Buy()
        {
            if (features == null) return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No feature controller.");
            int amount = quantity != null ? quantity.Value : 1;
            InventoryVendorOperationResult result = features.PurchaseSelected(amount);
            if (quantity != null) quantity.Set(1, false);
            Refresh();
            return result;
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.PreviousPage:
                case InventoryInputCommand.NextPage:
                    if (CartOpen) { ChangeFocusedCartLine(command == InventoryInputCommand.PreviousPage ? -1 : 1); return true; }
                    if (quantity != null) quantity.Set(quantity.Value + (command == InventoryInputCommand.PreviousPage ? -1 : 1));
                    return true;
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    features?.OpenFeature(NextVendorTab(ShopFeatureIndex, command == InventoryInputCommand.NextTab));
                    return true;
                case InventoryInputCommand.QuickTransfer:
                    if (CartOpen) { ChangeFocusedCartLine(int.MinValue); return true; }
                    if (prices.Count > 1) SelectPayment((SelectedPayment() + 1) % prices.Count);
                    return true;
                case InventoryInputCommand.FocusActions:
                    // Tap adds to the cart and hold buys, timed from the press and release (see HandleStarted). Without an
                    // input router the command is a tap.
                    if (input == null && !CartOpen) AddSelectedToCart();
                    return true;
                case InventoryInputCommand.Sort:
                    CycleSort();
                    return true;
                default:
                    return false;
            }
        }

        public override void Refresh()
        {
            if (features == null || refreshing) return;
            refreshing = true;
            try { Draw(); }
            finally { refreshing = false; }
        }

        private void Draw()
        {
            // Filter and sort the stock; rows show the visible entries in order.
            int count = features.ShopCount;
            var entries = new List<int>();
            var keys = new List<string>();
            for (int i = 0; i < count; i++)
            {
                InventoryItemDefinition item = features.ShopItemAt(i);
                if (item == null) continue;
                entries.Add(i);
                keys.Add(InventoryShopListState.KeyOf(item.Category));
            }
            listState.Count(entries.Count, keys);
            visible.Clear();
            visible.AddRange(listState.Apply(entries, i => new[] { InventoryShopListState.KeyOf(features.ShopItemAt(i).Category) },
                FirstUnitPrice, features.ShopItemAt));
            if (filterBar != null) filterBar.Draw(listState.Chips(), listState.Sort);

            EnsureRows(visible.Count);
            int selected = features.SelectedShopIndex;
            if (visible.Count > 0 && !visible.Contains(selected))
            {
                features.SelectShopItem(visible[0]);
                selected = features.SelectedShopIndex;
            }
            bool anyTimer = false;
            for (int r = 0; r < rows.Count; r++)
            {
                int i = visible[r];
                InventoryItemDefinition item = features.ShopItemAt(i);
                InventoryKitRow row = rows[r];
                bool affordable = features.CanAffordShopEntry(i);
                row.Bind(item.Icon, P.Rarity(theme, item.Rarity), item.DisplayName, PriceLine(features.ShopPrices(i), features.ShopRequiresAllPrices(i), theme));
                row.SetSubtitleColor(affordable ? P.Muted(theme) : P.Loss(theme));
                int stock = features.ShopRemainingStock(i);
                row.SetTrailing(stock < 0 ? string.Empty
                    : stock == 0 ? InventoryLocalization.Get("inventory-v3.shop.sold-out", "Sold out")
                    : InventoryLocalization.Format("inventory-v3.shop.left", "{0} left", stock),
                    stock == 0 ? P.Loss(theme) : P.Muted(theme));
                string locked = features.ShopEntryLock(i);
                row.SetDimmed(stock == 0 || locked != null);
                row.SetSelected(i == selected);
                double restockIn = stock >= 0 ? features.ShopRestockSeconds(i) : -1;
                bool timed = stock == 0 && restockIn >= 0 && locked == null;
                ShowRowHint(row, i, item, locked, timed, restockIn, affordable);
                if (timed) anyTimer = true;
            }
            LinkRows();
            showsRestockTimer = anyTimer;

            InventoryItemDefinition current = features.ShopItemAt(selected);
            if (window != null)
            {
                window.SetTitle(features.VendorName);
                window.SetSubtitle(InventoryLocalization.Format("inventory-v3.shop.subtitle", "{0} items in stock", features.ShopInStockCount));
                SetVendorTabCounts(window, features);
                BindStanding(window, features, theme);
            }
            if (current == null)
            {
                detail?.ShowEmpty(InventoryLocalization.Get("inventory-v3.shop.empty-title", "Nothing for sale"),
                    InventoryLocalization.Get("inventory-v3.shop.empty-text", "This vendor has nothing in stock."));
                Blocker = InventoryLocalization.Get("inventory-v3.shop.choose", "Choose an item");
                if (buyButton != null) { buyButton.SetLabel(Blocker); buyButton.Interactable = false; }
                return;
            }

            if (detail != null)
            {
                detail.ShowItem(current, current.DisplayName, $"{current.Rarity} · {current.Category}", string.Empty, false);
                detail.SetDurability(0, 0, null);
                detail.SetModifications(0, 0, null, null);
                detail.SetLock(null);
                detail.BeginChips();
                detail.AddChip(InventoryLocalization.Get("inventory-v3.shop.owned", "Owned"), features.Inventory.Container.GetTotalQuantity(current.ItemId).ToString());
                detail.AddChip(InventoryLocalization.Get("inventory-v3.shop.weight", "Weight"), $"{current.Weight:0.#} kg");
                detail.EndChips();
            }

            // Payment: Any lets the player pick one currency; All charges every listed one, so its rows are fixed.
            prices = features.ShopPrices(selected);
            bool all = features.ShopRequiresAllPrices(selected);
            int chosen = SelectedPayment();
            if (paymentGrid != null)
            {
                bool wide = prices.Count <= 2;
                paymentGrid.constraintCount = wide ? 2 : 4;
                float width = ((RectTransform)paymentGrid.transform).rect.width;
                if (width <= 0f) width = 586f;
                paymentGrid.cellSize = new Vector2((width - paymentGrid.spacing.x * (paymentGrid.constraintCount - 1)) / paymentGrid.constraintCount, 52f);
            }
            DrawCards(current, selected, chosen >= 0 && chosen < prices.Count ? prices[chosen].CurrencyId : null, prices.Count);
            int amount = Mathf.Max(1, quantity != null ? quantity.Value : 1);
            for (int i = 0; i < payments.Count; i++)
            {
                InventoryKitButton option = payments[i];
                bool shown = i < prices.Count;
                option.gameObject.SetActive(shown);
                if (!shown) continue;
                InventoryShopPrice price = prices[i];
                bool on = all || i == chosen;
                option.SetLabel(PriceText(price, theme));
                option.Interactable = !all;
                if (option.icon != null)
                {
                    option.icon.sprite = InventoryUIKit.Diamond(theme, on ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                    InventoryUIKit.SetColor(option.icon, on ? P.Accent(theme) : P.Muted(theme));
                }
                if (option.label != null) InventoryUIKit.SetColor(option.label, on ? P.Text(theme) : P.Muted(theme));
            }
            if (paymentNote != null)
                paymentNote.text = all
                    ? InventoryLocalization.Get("inventory-v3.shop.pay-all", "Costs all of these")
                    : InventoryLocalization.Get("inventory-v3.shop.pay-any", "Pay with one");

            if (quantity != null)
            {
                int maximum = Mathf.Max(1, features.ShopMaxQuantity(selected));
                quantity.SetRange(1, maximum);
                quantity.Set(Mathf.Clamp(quantity.Value, 1, maximum), false);
                amount = quantity.Value;
            }

            // Total and balance in the currency (or currencies) charged.
            if (all)
            {
                var parts = new List<string>();
                foreach (InventoryShopPrice price in prices) parts.Add($"{price.Amount * amount:N0} {price.DisplayName}");
                if (total != null) total.text = InventoryLocalization.Format("inventory-v3.shop.total", "Total {0}", string.Join(" + ", parts));
                var owned = new List<string>();
                foreach (InventoryShopPrice price in prices) owned.Add($"{features.PlayerBalance(price.CurrencyId):N0} {price.DisplayName}");
                if (balance != null) balance.text = InventoryLocalization.Format("inventory-v3.shop.balance", "Balance {0}", string.Join(" · ", owned));
            }
            else if (chosen >= 0)
            {
                InventoryShopPrice price = prices[chosen];
                if (total != null) total.text = InventoryLocalization.Format("inventory-v3.shop.total", "Total {0}", $"{price.Amount * amount:N0} {price.DisplayName}");
                if (balance != null)
                    balance.text = InventoryLocalization.Format("inventory-v3.shop.balance", "Balance {0}", $"{features.PlayerBalance(price.CurrencyId):N0} {price.DisplayName}");
            }
            if (wallet != null && prices.Count > 0)
            {
                InventoryShopPrice shown = prices[Mathf.Max(0, chosen)];
                wallet.Bind(shown.Currency, features.PlayerBalance(shown.CurrencyId));
            }

            bool can = features.CanPurchaseSelected(amount, out string reason);
            Blocker = can ? null : reason;
            DrawFooter(can, reason, amount, current);
            DrawCart();
        }

        // Browsing: Cart · N, Add to cart, Hold to buy. Cart open: Clear cart, Keep shopping, Hold to check out.
        private void DrawFooter(bool canBuy, string reason, int amount, InventoryItemDefinition current)
        {
            int lines = features.CartCount;
            if (CartOpen && lines == 0) CartOpen = false;
            if (cartButton != null)
            {
                cartButton.gameObject.SetActive(lines > 0);
                cartButton.SetLabel(CartOpen ? InventoryLocalization.Get("inventory-v3.cart.clear", "Clear cart")
                    : InventoryLocalization.Format("inventory-v3.cart.view", "Cart \u00B7 {0}", lines));
            }
            if (addToCartButton != null)
            {
                int entry = features.SelectedShopIndex;
                bool addable = current != null && features.ShopEntryLock(entry) == null && features.ShopRemainingStock(entry) != 0;
                addToCartButton.Interactable = CartOpen || addable;
                addToCartButton.SetLabel(CartOpen ? InventoryLocalization.Get("inventory-v3.cart.keep-shopping", "Keep shopping")
                    : InventoryLocalization.Get("inventory-v3.cart.add", "Add to cart"));
            }
            if (buyButton == null) return;
            if (CartOpen)
            {
                bool ready = features.CanCheckout(out string blocker, out _);
                buyButton.Interactable = ready;
                buyButton.SetLabel(ready ? InventoryLocalization.Format("inventory-v3.cart.checkout", "Hold to check out \u00B7 {0}", lines) : blocker);
                return;
            }
            buyButton.Interactable = canBuy;
            buyButton.SetLabel(canBuy ? InventoryLocalization.Format("inventory-v3.shop.hold-buy", "Hold to buy \u00D7{0}", amount) : reason);
        }

        // The cart in place of the item details: its lines, the total per currency, and the balance after.
        private void DrawCart()
        {
            if (cartPanel == null) return;
            cartPanel.gameObject.SetActive(CartOpen);
            if (!CartOpen) return;
            // The totals card replaces the item's total and balance while the cart is open.
            if (total != null) total.text = string.Empty;
            if (balance != null) balance.text = string.Empty;
            IReadOnlyList<InventoryCartLine> cart = features.Cart;
            features.CanCheckout(out string blocker, out int badLine);
            if (cartTitle != null)
                cartTitle.text = InventoryLocalization.Format("inventory-v3.cart.title", "Cart \u00B7 {0} lines", cart.Count).ToUpperInvariant();
            EnsureCartRows(cart.Count);
            for (int i = 0; i < cartRows.Count; i++)
            {
                CartRowView view = cartRows[i];
                bool show = i < cart.Count;
                view.row.gameObject.SetActive(show);
                if (!show) continue;
                InventoryCartLine line = cart[i];
                InventoryItemDefinition item = features.ShopItemAt(line.EntryIndex);
                bool all = features.ShopRequiresAllPrices(line.EntryIndex);
                string paying = all ? InventoryLocalization.Get("inventory-v3.cart.costs-all", "costs all")
                    : InventoryLocalization.Format("inventory-v3.cart.paying", "paying {0}", features.CurrencyName(line.CurrencyId));
                view.row.Bind(item != null ? item.Icon : null, P.Rarity(theme, item != null ? item.Rarity : InventoryItemRarity.Common),
                    item != null ? item.DisplayName : "?", i == badLine ? blocker : $"\u00D7{line.Quantity} \u00B7 {paying}");
                view.row.SetSubtitleColor(i == badLine ? P.Loss(theme) : P.Muted(theme));
                var parts = new List<string>();
                foreach (KeyValuePair<string, long> cost in features.CartLineCost(i)) parts.Add($"{cost.Value:N0} {features.CurrencyName(cost.Key)}");
                view.row.SetTrailing(string.Join(" + ", parts), P.Text(theme));
            }
            if (cartTotals != null)
            {
                cartTotals.Begin();
                var totals = new List<string>();
                var after = new List<string>();
                foreach (KeyValuePair<string, long> total in features.CartTotals())
                {
                    string name = features.CurrencyName(total.Key);
                    totals.Add($"{total.Value:N0} {name}");
                    long left = features.PlayerBalance(total.Key) - total.Value;
                    after.Add($"{left:N0} {name}");
                }
                cartTotals.Add(InventoryLocalization.Get("inventory-v3.cart.total", "Total"), string.Join(" + ", totals), null, true);
                cartTotals.Add(InventoryLocalization.Get("inventory-v3.cart.balance-after", "Balance after"), string.Join(" \u00B7 ", after));
                cartTotals.End();
            }
            LinkCartRows();
        }

        private void EnsureCartRows(int count)
        {
            while (cartRows.Count < count)
            {
                int line = cartRows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(cartList, theme, 72f, false, false, null, null, InventoryUIIds.ShopWindow + ".cart." + (line + 1),
                    "Cart Line " + (line + 1));
                RectTransform trailing = row.trailing.rectTransform;
                trailing.offsetMin = new Vector2(trailing.offsetMin.x - 150f, trailing.offsetMin.y);
                trailing.offsetMax = new Vector2(trailing.offsetMax.x - 150f, trailing.offsetMax.y);
                var view = new CartRowView
                {
                    row = row,
                    remove = MiniButton(row, "Remove", "\u00D7", -16f, line),
                    plus = MiniButton(row, "Plus", "+", -64f, line),
                    minus = MiniButton(row, "Minus", "\u2212", -112f, line)
                };
                view.minus.button.onClick.AddListener(() => ChangeCartLine(line, -1));
                view.plus.button.onClick.AddListener(() => ChangeCartLine(line, 1));
                view.remove.button.onClick.AddListener(() => features?.RemoveCartLine(line));
                cartRows.Add(view);
            }
        }

        private InventoryKitButton MiniButton(InventoryKitRow row, string name, string text, float x, int line)
        {
            InventoryKitButton button = InventoryUIKit.Button(row.transform, name, null, text, InventoryKitButtonRole.Secondary, theme, 40f, 40f,
                InventoryUIIds.ShopWindow + ".cart." + (line + 1) + "." + name.ToLowerInvariant(), 20f);
            InventoryUIKit.Place((RectTransform)button.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(40f, 40f));
            button.button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        private void ChangeCartLine(int line, int delta)
        {
            if (features == null || line < 0 || line >= features.CartCount) return;
            features.SetCartQuantity(line, features.Cart[line].Quantity + delta);
        }

        // LT/RT change the focused cart line; X removes it (delta int.MinValue).
        private void ChangeFocusedCartLine(int delta)
        {
            GameObject focused = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            int line = cartRows.FindIndex(view => view.row.gameObject == focused);
            if (line < 0) line = 0;
            if (line >= features.CartCount) return;
            if (delta == int.MinValue) features.RemoveCartLine(line);
            else ChangeCartLine(line, delta);
        }

        private void LinkCartRows()
        {
            Selectable down = cartButton != null && cartButton.gameObject.activeSelf ? cartButton.button : buyButton != null ? buyButton.button : null;
            var active = cartRows.FindAll(view => view.row.gameObject.activeSelf);
            for (int i = 0; i < active.Count; i++)
                active[i].row.button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? active[i - 1].row.button : null,
                    selectOnDown = i + 1 < active.Count ? active[i + 1].row.button : down
                };
        }

        // Keeps "Restocks in …" counting down while a sold-out entry waits on a timer.
        private void Update()
        {
            if (hold.IsHolding)
            {
                bool done = hold.Tick(Time.unscaledTime);
                ShowFill(done ? 0f : hold.Progress);
                if (done)
                {
                    holdSource = HoldSource.None;
                    actionDown = false;
                    Commit();
                }
            }
            if (!showsRestockTimer || !IsOpen) return;
            timerRefresh += Time.unscaledDeltaTime;
            if (timerRefresh < 1f) return;
            timerRefresh = 0f;
            Refresh();
        }

        /// <summary>"Restocks in under a minute", "Restocks in 12 min", "Restocks in 2 h 5 min".</summary>
        public static string FormatRestock(double seconds)
        {
            if (seconds < 60) return InventoryLocalization.Get("inventory-v3.shop.restock-soon", "Restocks in under a minute");
            long minutes = (long)System.Math.Ceiling(seconds / 60.0);
            if (minutes < 60) return InventoryLocalization.Format("inventory-v3.shop.restock-min", "Restocks in {0} min", minutes);
            long hours = minutes / 60;
            long rest = minutes % 60;
            return rest == 0
                ? InventoryLocalization.Format("inventory-v3.shop.restock-hours", "Restocks in {0} h", hours)
                : InventoryLocalization.Format("inventory-v3.shop.restock-hours-min", "Restocks in {0} h {1} min", hours, rest);
        }

        // The hint chip under a row's stock, most important first.
        private void ShowRowHint(InventoryKitRow row, int entry, InventoryItemDefinition item, string locked, bool timed, double restockIn,
            bool affordable)
        {
            if (locked != null) { row.SetHint(locked, P.Loss(theme)); return; }
            if (timed) { row.SetHint(FormatRestock(restockIn)); return; }
            if (features.ShopRemainingStock(entry) == 0) { row.SetHint(null); return; }
            if (!affordable) { row.SetHint(InventoryLocalization.Get("inventory-v3.shop.cant-afford", "Can't afford"), P.Loss(theme)); return; }
            if (features.Inventory.Container.GetAddableQuantity(item) <= 0)
            {
                row.SetHint(InventoryLocalization.Get("inventory-v3.shop.no-space-hint", "No space"), P.Loss(theme));
                return;
            }
            if (features.CannotEquip(item)) { row.SetHint(InventoryLocalization.Get("inventory-v3.shop.cant-equip", "Can't equip"), P.Loss(theme)); return; }
            if (features.IsWearing(item)) { row.SetHint("=  " + InventoryLocalization.Get("inventory-v3.shop.equipped", "Equipped")); return; }
            int verdict = CompareVerdict(item);
            if (verdict > 0) { row.SetHint("\u25B2  " + InventoryLocalization.Get("inventory-v3.shop.upgrade", "Upgrade"), P.Gain(theme)); return; }
            if (verdict < 0) { row.SetHint("\u25BC  " + InventoryLocalization.Get("inventory-v3.shop.downgrade", "Downgrade"), P.Loss(theme)); return; }
            string recipe = features.RecipeNeeding(item);
            if (recipe != null)
            {
                row.SetHint(InventoryLocalization.Format("inventory-v3.shop.needed-for", "Needed for {0}", recipe), P.Info(theme));
                return;
            }
            int owned = features.OwnedCount(item);
            row.SetHint(owned > 0 ? InventoryLocalization.Format("inventory-v3.shop.owned-count", "Owned \u00D7{0}", owned) : null);
        }

        // 1 better than what's equipped in its slot, −1 worse, 0 same or nothing to compare.
        private int CompareVerdict(InventoryItemDefinition item)
        {
            List<InventoryItemComparison.Line> lines = Comparison(item, out _);
            return lines != null ? InventoryItemComparison.Verdict(lines) : 0;
        }

        // Against everything buying and wearing it would take off: a pair against both single boots, added together.
        private List<InventoryItemComparison.Line> Comparison(InventoryItemDefinition item, out List<InventorySlotState> replaced)
        {
            replaced = InventoryItemComparison.EquippedReplacedBy(features.Loadout, features.Inventory.Container, item);
            if (replaced.Count == 0 || replaced.Count == 1 && replaced[0].Definition == item) return null;
            statService ??= new InventoryInstanceStatService(modifications);
            InventoryStatTotals candidate = statService.Compute(item, item.MaxDurability, item.StartingModifications);
            return InventoryItemComparison.Compare(candidate, item, item.MaxDurability, replaced, statService);
        }

        // The comparison with equipped gear and the price breakdown, under the item details.
        private void DrawCards(InventoryItemDefinition item, int entry, string currencyId, int paymentCount)
        {
            List<InventorySlotState> replaced = null;
            List<InventoryItemComparison.Line> lines = item != null ? Comparison(item, out replaced) : null;
            InventoryPriceQuote quote = item != null && currencyId != null ? features.BuyQuote(entry, currencyId) : null;
            bool breakdown = quote != null && quote.HasAdjustments;
            bool compare = lines != null && lines.Count > 0;
            // Room for both only with a single row of payment options.
            if (paymentCount > 2 && breakdown) compare = false;
            int compareRows = compare ? Mathf.Min(lines.Count, breakdown ? 2 : 4) : 0;
            if (compareCard != null) compareCard.gameObject.SetActive(compare);
            if (compare && compareFacts != null)
            {
                compareFacts.Begin();
                compareFacts.Add(InventoryLocalization.Format("inventory-v3.stats.compare", "Compared with {0}",
                    InventoryItemComparison.ReplacedName(replaced, modifications, features.Loadout != null ? features.Loadout.EquipmentProfile : null)),
                    string.Empty, null, true);
                for (int i = 0; i < compareRows; i++) compareFacts.Add(lines[i].Name, InventoryItemComparison.Format(lines[i], theme));
                compareFacts.End();
                SetCardHeight(compareCard, compareFacts.Count);
            }
            if (breakdownCard != null) breakdownCard.gameObject.SetActive(breakdown);
            if (breakdown && breakdownFacts != null) DrawBreakdown(breakdownFacts, quote, features.CurrencyName(currencyId), theme, 2,
                InventoryLocalization.Get("inventory-v3.price.you-pay", "You pay"));
            if (breakdown) SetCardHeight(breakdownCard, breakdownFacts.Count);
        }

        private static void SetCardHeight(RectTransform card, int rows)
        {
            if (card == null) return;
            LayoutElement layout = card.GetComponent<LayoutElement>();
            if (layout != null) layout.preferredHeight = rows * FactRowHeight + 12f;
        }

        /// <summary>
        /// A price breakdown: the base price, each adjustment (at most <paramref name="maxAdjustments"/>, the rest summed),
        /// and the total per item. Sell and Buy screens share it.
        /// </summary>
        public static void DrawBreakdown(InventoryKitFacts facts, InventoryPriceQuote quote, string currency, InventoryUITheme theme,
            int maxAdjustments, string totalLabel)
        {
            facts.Begin();
            facts.Add(InventoryLocalization.Get("inventory-v3.price.base", "Base price"), $"{quote.UnitBase:N0} {currency}");
            long rest = 0;
            for (int i = 0; i < quote.Adjustments.Count; i++)
            {
                InventoryPriceAdjustment adjustment = quote.Adjustments[i];
                if (i >= maxAdjustments) { rest += adjustment.Amount; continue; }
                string label = adjustment.IsPercent
                    ? $"{adjustment.Label} {(adjustment.Percent > 0 ? "+" : "\u2212")}{Mathf.Abs(adjustment.Percent):0.#}%"
                    : adjustment.Label;
                facts.Add(label, Signed(adjustment.Amount, currency), adjustment.Amount >= 0 ? P.Gain(theme) : P.Loss(theme));
            }
            if (quote.Adjustments.Count > maxAdjustments)
                facts.Add(InventoryLocalization.Format("inventory-v3.price.more", "{0} more", quote.Adjustments.Count - maxAdjustments),
                    Signed(rest, currency), rest >= 0 ? P.Gain(theme) : P.Loss(theme));
            facts.Add(totalLabel, $"{quote.UnitPrice:N0} {currency}", null, true);
            facts.End();
        }

        private static string Signed(long amount, string currency) =>
            (amount >= 0 ? "+" : "\u2212") + $"{System.Math.Abs(amount):N0} {currency}";

        // The chosen (or first) currency's price of one, for sorting by price.
        private long FirstUnitPrice(int entry)
        {
            List<InventoryShopPrice> options = features.ShopPrices(entry);
            if (options.Count == 0) return 0;
            string chosen = features.SelectedPaymentCurrencyId;
            foreach (InventoryShopPrice price in options) if (price.CurrencyId == chosen) return price.Amount;
            return options[0].Amount;
        }

        /// <summary>"150 Gold", or with the listed price struck through when something changed it: "<s>150</s> 135 Gold".</summary>
        public static string PriceText(InventoryShopPrice price, InventoryUITheme theme)
        {
            if (!price.IsAdjusted) return $"{price.Amount:N0} {price.DisplayName}";
            string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
            return $"<color={muted}><s>{price.BaseAmount:N0}</s></color> {price.Amount:N0} {price.DisplayName}";
        }

        private int SelectedPayment()
        {
            string id = features != null ? features.SelectedPaymentCurrencyId : null;
            for (int i = 0; i < prices.Count; i++) if (prices[i].CurrencyId == id) return i;
            return prices.Count > 0 ? 0 : -1;
        }

        private static string PriceLine(List<InventoryShopPrice> options, bool all, InventoryUITheme theme)
        {
            if (options.Count == 0) return string.Empty;
            var parts = new List<string>();
            foreach (InventoryShopPrice price in options) parts.Add(PriceText(price, theme));
            return string.Join(all ? " + " : " or ", parts);
        }

        private void EnsureRows(int count)
        {
            while (rows.Count < count)
            {
                int index = rows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 84f, false, false, null, null, InventoryUIIds.ShopRow(index + 1), "Stock " + (index + 1));
                row.button.onClick.AddListener(() => SelectRow(index));
                row.gameObject.AddComponent<InventoryKitSelectRelay>().Selected = () => SelectRow(index);
                // A price that differs from the item's value explains itself on hover.
                var priceTooltip = new InventoryTooltipPrice();
                InventoryTooltipTrigger.Attach(row.gameObject, InventoryTooltipKind.Price, () => PriceTooltip(index, priceTooltip));
                rows.Add(row);
            }
            while (rows.Count > count)
            {
                Destroy(rows[rows.Count - 1].gameObject);
                rows.RemoveAt(rows.Count - 1);
            }
        }

        private InventoryTooltipPrice PriceTooltip(int row, InventoryTooltipPrice tooltip)
        {
            if (features == null || row < 0 || row >= visible.Count) return null;
            int entry = visible[row];
            List<InventoryShopPrice> prices = features.ShopPrices(entry);
            if (prices == null || prices.Count == 0) return null;
            InventoryShopPrice price = prices[0];
            tooltip.Item = features.ShopItemAt(entry);
            tooltip.Quote = features.BuyQuote(entry, price.CurrencyId);
            tooltip.Selling = false;
            tooltip.Currency = price.Currency != null ? price.Currency : features.FindCurrency(price.CurrencyId);
            InventoryCurrencyAccount account = features.CurrencyAccount;
            tooltip.Balance = account != null && account.Ledger != null ? account.Ledger.GetBalance(price.CurrencyId) : -1;
            tooltip.SellBack = -1;
            return tooltip.Item != null && tooltip.Quote != null ? tooltip : null;
        }

        private void SelectRow(int row)
        {
            if (features == null || row < 0 || row >= visible.Count) return;
            if (features.SelectedShopIndex != visible[row]) features.SelectShopItem(visible[row]);
        }

        // Rows go up and down, up from the first reaches the filters; right leads to the quantity.
        private void LinkRows()
        {
            Selectable right = quantity != null ? quantity.plus.button : buyButton != null ? buyButton.button : null;
            Selectable top = filterBar != null ? filterBar.FirstChip : null;
            for (int i = 0; i < rows.Count; i++)
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1].button : top,
                    selectOnDown = i + 1 < rows.Count ? rows[i + 1].button : null,
                    selectOnRight = right
                };
            if (filterBar != null) filterBar.Link(rows.Count > 0 ? rows[0].button : null);
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("select", InventoryLocalization.Get("inventory-v3.prompt.select", "Select"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            if (CartOpen)
            {
                yield return new InventoryPromptEntry("checkout", InventoryLocalization.Get("inventory-v3.prompt.hold-checkout", "Hold: Check out"), "F", "Y",
                    InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
                yield return new InventoryPromptEntry("remove", InventoryLocalization.Get("inventory-v3.prompt.remove-line", "Remove line"), "L Shift", "X",
                    InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
                yield return new InventoryPromptEntry("quantity", InventoryLocalization.Get("inventory-v3.prompt.quantity", "Quantity"), "[ ]", "LT RT",
                    InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
                yield return new InventoryPromptEntry("back", InventoryLocalization.Get("inventory-v3.prompt.close-cart", "Close cart"), "Esc", "B",
                    InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
                yield break;
            }
            yield return new InventoryPromptEntry("buy", InventoryLocalization.Get("inventory-v3.prompt.add-to-cart", "Add to cart"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("hold-buy", InventoryLocalization.Get("inventory-v3.prompt.hold-buy", "Hold: Buy"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth);
            yield return new InventoryPromptEntry("payment", InventoryLocalization.Get("inventory-v3.prompt.payment", "Payment"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("quantity", InventoryLocalization.Get("inventory-v3.prompt.quantity", "Quantity"), "[ ]", "LT RT",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            yield return new InventoryPromptEntry("sort", InventoryLocalization.Get("inventory-v3.prompt.sort", "Sort"), "R", "RS",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.Sort);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.sell-buyback-tabs", "Sell · Buyback"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("back", InventoryLocalization.Get("inventory-v3.prompt.back", "Back"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        /// <summary>Builds the shop window into a screen layer. Stock rows are created at runtime.</summary>
        public static InventoryShopScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Shop", layer);
            InventoryKitWindow window = BuildVendorWindow(root, theme, "inventory-v3.shop.title", "Vendor", InventoryUIIds.ShopWindow, 0);
            var screen = root.gameObject.AddComponent<InventoryShopScreen>();
            screen.window = window;
            screen.wallet = InventoryUIKit.CurrencyChip(window.headerRight, theme, 24f);
            RectTransform body = window.body;

            // Filters and sort over the stock list.
            RectTransform filters = InventoryUIKit.Rect("Filters", body);
            InventoryUIKit.Anchor(filters, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -60f), new Vector2(594f, -16f));
            screen.filterBar = InventoryKitFilterBar.Build(filters, theme, InventoryUIIds.ShopWindow + ".filters", 3, 160f);
            RectTransform left = InventoryUIKit.Rect("Stock", body);
            InventoryUIKit.Anchor(left, Vector2.zero, new Vector2(0f, 1f), new Vector2(34f, 16f), new Vector2(594f, -70f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(left, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(content.gameObject, 8f);
            screen.list = content;

            // Detail, the comparison and price cards, payment and quantity, footer.
            RectTransform right = InventoryUIKit.Rect("Purchase", body);
            InventoryUIKit.Anchor(right, Vector2.zero, Vector2.one, new Vector2(634f, 16f), new Vector2(-40f, -16f));
            RectTransform detailArea = InventoryUIKit.Rect("Detail Area", right);
            InventoryUIKit.Anchor(detailArea, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -226f), Vector2.zero);
            screen.detail = InventoryUIKit.Detail(detailArea, theme, 96f, InventoryUIIds.ShopArtwork);

            RectTransform cards = InventoryUIKit.Rect("Cards", right);
            InventoryUIKit.Anchor(cards, Vector2.zero, Vector2.one, new Vector2(0f, 192f), new Vector2(0f, -234f));
            VerticalLayoutGroup stack = InventoryUIKit.Column(cards.gameObject, 8f);
            stack.childControlHeight = true;
            stack.childForceExpandHeight = false;
            stack.childAlignment = TextAnchor.UpperLeft;
            screen.compareCard = Card(cards, theme, "Compare", out screen.compareFacts);
            screen.breakdownCard = Card(cards, theme, "Price", out screen.breakdownFacts);

            // Payment options on the left, quantity on the right, in one row above the footer.
            TMP_Text paymentLabel = InventoryUIKit.Eyebrow(right, "Payment Label", "inventory-v3.shop.payment", "Payment", theme);
            InventoryUIKit.Anchor(paymentLabel.rectTransform, Vector2.zero, new Vector2(0f, 0f), new Vector2(0f, 150f), new Vector2(200f, 182f));
            screen.paymentNote = InventoryUIKit.Text(right, "Payment Note", 16f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(screen.paymentNote.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(150f, 150f), new Vector2(-300f, 182f));
            RectTransform paymentGrid = InventoryUIKit.Rect("Payments", right);
            InventoryUIKit.Anchor(paymentGrid, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 90f), new Vector2(-300f, 142f));
            GridLayoutGroup grid = paymentGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(288f, 52f);
            grid.spacing = new Vector2(10f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.startCorner = GridLayoutGroup.Corner.LowerLeft;
            grid.childAlignment = TextAnchor.LowerLeft;
            screen.paymentGrid = grid;
            for (int i = 0; i < MaxPaymentOptions; i++)
            {
                InventoryKitButton option = InventoryUIKit.Button(paymentGrid, "Payment " + (i + 1), null, "Price", InventoryKitButtonRole.Secondary, theme,
                    288f, 52f, InventoryUIIds.ShopPayment(i + 1), 18f, InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondOutline));
                if (option.label != null) option.label.richText = true;
                screen.payments.Add(option);
            }

            TMP_Text quantityLabel = InventoryUIKit.Eyebrow(right, "Quantity Label", "inventory-v3.shop.quantity", "Quantity", theme);
            InventoryUIKit.Anchor(quantityLabel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-270f, 150f), new Vector2(0f, 182f));
            screen.quantity = InventoryUIKit.Stepper(right, theme, InventoryUIIds.ShopQuantity);
            InventoryUIKit.Place((RectTransform)screen.quantity.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 92f), new Vector2(270f, 50f));

            RectTransform footer = InventoryUIKit.Rect("Footer", right);
            InventoryUIKit.Anchor(footer, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 76f));
            InventoryUIKit.Rule(footer, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 0f), new Vector2(0f, 1f));
            screen.total = InventoryUIKit.Truncate(InventoryUIKit.Text(footer, "Total", 22f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true));
            InventoryUIKit.Anchor(screen.total.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(0f, 0f), new Vector2(-620f, -6f));
            screen.balance = InventoryUIKit.Truncate(InventoryUIKit.Text(footer, "Balance", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft));
            InventoryUIKit.Anchor(screen.balance.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(0f, 4f), new Vector2(-620f, 0f));
            screen.cartButton = InventoryUIKit.Button(footer, "Cart", null, "Cart", InventoryKitButtonRole.Ghost, theme, 170f, 58f,
                InventoryUIIds.ShopWindow + ".cart", 18f);
            InventoryUIKit.Place((RectTransform)screen.cartButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-440f, -4f), new Vector2(170f, 58f));
            screen.cartButton.gameObject.SetActive(false);
            screen.addToCartButton = InventoryUIKit.Button(footer, "Add To Cart", "inventory-v3.cart.add", "Add to cart", InventoryKitButtonRole.Secondary, theme,
                180f, 58f, InventoryUIIds.ShopWindow + ".add-to-cart", 18f);
            InventoryUIKit.Place((RectTransform)screen.addToCartButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-250f, -4f), new Vector2(180f, 58f));
            screen.buyButton = InventoryUIKit.Button(footer, "Buy", "inventory-v3.shop.buy", "Buy", InventoryKitButtonRole.Primary, theme,
                240f, 58f, InventoryUIIds.ShopBuy, 19f);
            InventoryUIKit.Place((RectTransform)screen.buyButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -4f), new Vector2(240f, 58f));
            RectTransform fill = InventoryUIKit.Rect("Hold Fill", screen.buyButton.transform);
            InventoryUIKit.Stretch(fill);
            fill.SetSiblingIndex(1);
            screen.buyFill = InventoryUIKit.Img(fill.gameObject, P.WithAlpha(P.OnAccent(theme), 0.25f));
            screen.buyFill.enabled = false;
            screen.buyButton.gameObject.AddComponent<InventoryPointerHoldRelay>();

            // The cart, drawn over the item details while open.
            screen.cartPanel = InventoryUIKit.Rect("Cart", right);
            InventoryUIKit.Anchor(screen.cartPanel, Vector2.zero, Vector2.one, new Vector2(0f, 84f), Vector2.zero);
            InventoryUIKit.Panel(screen.cartPanel.gameObject, P.Ink(theme), theme, true);
            screen.cartTitle = InventoryUIKit.Eyebrow(screen.cartPanel, "Title", "inventory-v3.cart.eyebrow", "Cart", theme);
            InventoryUIKit.Anchor(screen.cartTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), Vector2.zero);
            TMP_Text cartNote = InventoryUIKit.Label(screen.cartPanel, "Note", "inventory-v3.cart.note", "Nothing is charged until you check out", 16f,
                P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Anchor(cartNote.rectTransform, new Vector2(0.5f, 1f), Vector2.one, new Vector2(0f, -32f), Vector2.zero);
            RectTransform cartScroll = InventoryUIKit.Rect("Lines", screen.cartPanel);
            InventoryUIKit.Anchor(cartScroll, Vector2.zero, Vector2.one, new Vector2(0f, 110f), new Vector2(0f, -44f));
            ScrollRect cartScrollRect = InventoryUIKit.ScrollArea(cartScroll, "Scroll", theme, out RectTransform cartContent);
            InventoryUIKit.Stretch((RectTransform)cartScrollRect.transform);
            InventoryUIKit.Column(cartContent.gameObject, 8f);
            screen.cartList = cartContent;
            RectTransform totalsCard = InventoryUIKit.Rect("Totals", screen.cartPanel);
            InventoryUIKit.Anchor(totalsCard, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 12f), new Vector2(0f, 96f));
            InventoryUIKit.Panel(totalsCard.gameObject, P.Slate(theme), theme);
            RectTransform totalsInner = InventoryUIKit.Rect("Inner", totalsCard);
            InventoryUIKit.Inset(totalsInner, 16f, 6f, 16f, 6f);
            screen.cartTotals = InventoryUIKit.Facts(totalsInner, theme, 36f, 18f, "Cart Totals");
            RectTransform totalsRect = (RectTransform)screen.cartTotals.transform;
            totalsRect.anchorMin = new Vector2(0f, 1f);
            totalsRect.anchorMax = Vector2.one;
            totalsRect.pivot = new Vector2(0.5f, 1f);
            totalsRect.anchoredPosition = Vector2.zero;
            totalsRect.sizeDelta = Vector2.zero;
            screen.cartPanel.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>A slate card holding a fact list, sized by its rows (see SetCardHeight). Hidden until used.</summary>
        public static RectTransform Card(RectTransform parent, InventoryUITheme theme, string name, out InventoryKitFacts facts)
        {
            RectTransform card = InventoryUIKit.Rect(name + " Card", parent);
            InventoryUIKit.Panel(card.gameObject, P.Slate(theme), theme);
            LayoutElement layout = card.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 120f;
            layout.flexibleHeight = 0f;
            RectTransform inner = InventoryUIKit.Rect("Inner", card);
            InventoryUIKit.Inset(inner, 16f, 6f, 16f, 6f);
            facts = InventoryUIKit.Facts(inner, theme, FactRowHeight, 17f, name + " Facts");
            RectTransform factsRect = (RectTransform)facts.transform;
            factsRect.anchorMin = new Vector2(0f, 1f);
            factsRect.anchorMax = Vector2.one;
            factsRect.pivot = new Vector2(0.5f, 1f);
            factsRect.anchoredPosition = Vector2.zero;
            factsRect.sizeDelta = Vector2.zero;
            card.gameObject.SetActive(false);
            return card;
        }

        public void EditorSetModificationCatalog(InventoryModificationCatalog catalog) => modifications = catalog;

        /// <summary>The shared vendor window: Buy and Sell header tabs, with <paramref name="selectedTab"/> lit.</summary>
        public static InventoryKitWindow BuildVendorWindow(RectTransform root, InventoryUITheme theme, string titleKey, string titleFallback,
            string id, int selectedTab)
        {
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, titleKey, titleFallback, new Vector2(1560f, 860f), id);
            window.title.enableAutoSizing = true;
            window.title.fontSizeMax = window.title.fontSize;
            window.title.fontSizeMin = 20f;
            InventoryUIKit.Tab(window, "inventory-v3.vendor.buy", "Buy", id + ".tab.buy");
            InventoryUIKit.Tab(window, "inventory-v3.vendor.sell", "Sell", id + ".tab.sell");
            InventoryUIKit.Tab(window, "inventory-v3.vendor.buyback", "Buyback", id + ".tab.buyback");
            window.SelectTab(selectedTab);
            BuildStandingChip(window, theme, id);
            return window;
        }

        // The standing chip ("◆ Friendly · Merchants") sits left of the wallet; it shows only for a vendor that reports a standing.
        private const string StandingChipName = "Standing";

        private static void BuildStandingChip(InventoryKitWindow window, InventoryUITheme theme, string id)
        {
            if (window?.headerRight == null) return;
            RectTransform chip = InventoryUIKit.Rect(StandingChipName, window.headerRight);
            chip.SetAsFirstSibling();
            InventoryUIKit.Fixed(chip.gameObject, -1f, 46f);
            InventoryUIKit.Panel(chip.gameObject, P.Slate(theme), theme);
            HorizontalLayoutGroup row = InventoryUIKit.Row(chip.gameObject, 10f, TextAnchor.MiddleLeft);
            row.padding = new RectOffset(16, 16, 0, 0);
            row.childControlWidth = true;
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            RectTransform mark = InventoryUIKit.Rect("Mark", chip);
            InventoryUIKit.Fixed(mark.gameObject, 13f, 13f);
            Image diamond = InventoryUIKit.Img(mark.gameObject, P.Gain(theme));
            diamond.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled);
            diamond.preserveAspect = true;
            TMP_Text label = InventoryUIKit.Text(chip, "Label", 19f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            label.overflowMode = TextOverflowModes.Overflow;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = true;
            if (!string.IsNullOrEmpty(id)) InventoryUIKit.Id(chip, id + ".standing");
            chip.gameObject.SetActive(false);
        }

        /// <summary>Shows or hides the standing chip for the open vendor. Returns the chip's text, or null when hidden.</summary>
        public static string BindStanding(InventoryKitWindow window, InventoryFeatureShowcaseController features, InventoryUITheme theme)
        {
            Transform chip = window?.headerRight != null ? window.headerRight.Find(StandingChipName) : null;
            if (chip == null) return null;
            bool show = features != null && features.TryGetVendorStanding(out InventoryVendorStanding standing) && !string.IsNullOrEmpty(standing.Name);
            chip.gameObject.SetActive(show);
            if (!show) return null;
            features.TryGetVendorStanding(out standing);
            Image mark = chip.Find("Mark")?.GetComponent<Image>();
            if (mark != null) InventoryUIKit.SetColor(mark, (InventoryPaletteColor)standing.Color);
            TMP_Text label = chip.Find("Label")?.GetComponent<TMP_Text>();
            string text = string.IsNullOrEmpty(standing.Towards)
                ? standing.Name
                : standing.Name + "  <color=#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme)) + ">· " + standing.Towards + "</color>";
            if (label != null) label.text = text;
            return text;
        }

        /// <summary>The vendor window's tabs, in order: Buy, Sell, Buyback.</summary>
        public static readonly int[] VendorTabs = { ShopFeatureIndex, SellFeatureIndex, InventoryBuybackScreen.BuybackFeatureIndex };

        /// <summary>The tab after (or before) <paramref name="current"/>, wrapping round. LB/RB and Q/E use it.</summary>
        public static int NextVendorTab(int current, bool forward)
        {
            int at = System.Array.IndexOf(VendorTabs, current);
            if (at < 0) return VendorTabs[0];
            return VendorTabs[(at + (forward ? 1 : VendorTabs.Length - 1)) % VendorTabs.Length];
        }

        /// <summary>Makes every other vendor tab open its screen when clicked.</summary>
        public static void WireVendorTabs(InventoryKitWindow window, int current, System.Action<int> open)
        {
            if (window == null) return;
            for (int i = 0; i < window.tabs.Count && i < VendorTabs.Length; i++)
            {
                int feature = VendorTabs[i];
                if (feature != current) window.tabs[i].button.onClick.AddListener(() => open(feature));
            }
        }

        /// <summary>Counts on the Sell and Buyback tabs (hidden at zero).</summary>
        public static void SetVendorTabCounts(InventoryKitWindow window, InventoryFeatureShowcaseController features)
        {
            if (window == null || features == null) return;
            if (window.tabs.Count > 1) window.tabs[1].SetCount(features.SellableCount);
            if (window.tabs.Count > 2) window.tabs[2].SetCount(features.BuybackCount);
        }
    }
}
