using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) sell screen (feature 12): the backpack as check rows with each stack's value, unsellable rows
    /// dimmed with the reason, a sale summary with the selected total, and "Sell N items", which opens a confirmation
    /// modal (how many, what the player receives, and the balance after the sale).
    /// </summary>
    [InventoryDescription("Sells one or many stacks, with a confirm step", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventorySellScreen : InventoryFeatureScreen
    {
        [SerializeField] private RectTransform list;
        [SerializeField] private InventoryKitFacts summary;
        [SerializeField] private TMP_Text selectedTotal;
        [SerializeField] private InventoryKitButton sellButton;
        [Tooltip("Always available, so controller focus has somewhere to rest when nothing is left to sell.")]
        [SerializeField] private InventoryKitButton backButton;
        [SerializeField] private InventoryKitCurrencyChip wallet;
        [SerializeField] private InventoryKitModal confirm;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private TMP_Text howMany;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private Slider amount;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private TMP_Text amountValue;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private TMP_Text receive;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private TMP_Text after;
        [SerializeField] private InventoryKitFilterBar filterBar;
        [SerializeField] private RectTransform breakdownCard;
        [InventoryShowIf(nameof(breakdownCard))]
        [SerializeField] private InventoryKitFacts breakdownFacts;
        [SerializeField] private RectTransform factsArea;
        [SerializeField] private InventoryKitButton selectJunkButton;
        [InventoryShowIf(nameof(confirm))]
        [SerializeField] private InventoryKitFacts confirmList;
        [SerializeField] private TMP_Text buybackNote;
        private const int ConfirmListRows = 6;
        private const float ConfirmRowHeight = 30f;

        /// <summary>Filter and sort for the Sell list, kept for the session.</summary>
        private static InventoryShopListState listState = new InventoryShopListState(5);

        // The chosen filter and sort survive between shops, but not between play sessions.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => listState = new InventoryShopListState(5);
        private int focusedSlot = -1;

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();
        private readonly List<int> rowSlots = new List<int>();
        private bool confirmFocusPushed;
        private bool refreshing;

        public override int FeatureIndex => InventoryShopScreen.SellFeatureIndex;
        public override Selectable FirstSelectable
        {
            get
            {
                foreach (InventoryKitRow row in rows) if (row.button.interactable) return row.button;
                return sellButton != null && sellButton.Interactable ? sellButton.button : backButton != null ? backButton.button : null;
            }
        }
        public IReadOnlyList<InventoryKitRow> Rows => rows;
        /// <summary>The backpack slot each visible row shows.</summary>
        public IReadOnlyList<int> RowSlots => rowSlots;
        public InventoryKitButton SellButton => sellButton;
        public InventoryKitModal Confirm => confirm;
        public bool ConfirmOpen => confirm != null && confirm.IsOpen;
        public Slider Amount => amount;
        public InventoryKitFilterBar FilterBar => filterBar;
        public static InventoryShopListState ListState => listState;
        /// <summary>True while the focused row's price breakdown shows.</summary>
        public bool ShowsBreakdown => breakdownCard != null && breakdownCard.gameObject.activeSelf;
        public InventoryKitFacts BreakdownFacts => breakdownFacts;
        /// <summary>The bag slot whose price breakdown shows (the last row focused or clicked), or −1.</summary>
        public int FocusedSlot => focusedSlot;
        public InventoryKitButton SelectJunkButton => selectJunkButton;
        /// <summary>The itemised list in the confirmation for several items.</summary>
        public InventoryKitFacts ConfirmList => confirmList;

        private InventoryUIFocusController Focus
        {
            get
            {
                InventoryUIFocusController focus = GetComponentInParent<InventoryUIFocusController>(true);
                if (focus == null && features != null) focus = features.GetComponent<InventoryUIFocusController>();
                return focus;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            InventoryShopScreen.WireVendorTabs(window, InventoryShopScreen.SellFeatureIndex, index => features?.OpenFeature(index));
            if (sellButton != null) sellButton.button.onClick.AddListener(OpenConfirm);
            if (backButton != null) backButton.button.onClick.AddListener(() => features?.BackOrCloseFeature());
            if (selectJunkButton != null) selectJunkButton.button.onClick.AddListener(() => features?.SelectJunk());
            if (confirm != null)
            {
                confirm.confirm.button.onClick.AddListener(() => ConfirmSale());
                confirm.cancel.button.onClick.AddListener(CloseConfirm);
            }
            if (amount != null) amount.onValueChanged.AddListener(_ => { if (!refreshing) RefreshConfirm(); });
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

        /// <summary>Shows a bag slot's price breakdown (a focused or clicked row).</summary>
        public void FocusRow(int slot)
        {
            if (focusedSlot == slot) return;
            focusedSlot = slot;
            Refresh();
        }

        public override void Show()
        {
            base.Show();
            window?.SelectTab(1);
            if (confirm != null) confirm.Hide();
        }

        public override void Hide()
        {
            CloseConfirm();
            base.Hide();
        }

        public override bool TryStepBack()
        {
            if (!ConfirmOpen) return false;
            CloseConfirm();
            return true;
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            if (ConfirmOpen)
            {
                if (command != InventoryInputCommand.PreviousPage && command != InventoryInputCommand.NextPage) return command != InventoryInputCommand.Submit;
                if (amount != null) amount.value += command == InventoryInputCommand.PreviousPage ? -1 : 1;
                return true;
            }
            switch (command)
            {
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    features?.OpenFeature(InventoryShopScreen.NextVendorTab(InventoryShopScreen.SellFeatureIndex, command == InventoryInputCommand.NextTab));
                    return true;
                case InventoryInputCommand.FocusActions:
                    OpenConfirm();
                    return true;
                case InventoryInputCommand.Sort:
                    CycleSort();
                    return true;
                default:
                    return false;
            }
        }

        public void OpenConfirm()
        {
            if (features == null || confirm == null || features.SellSelection.Count == 0) return;
            List<int> selection = features.SellSelection;
            bool single = selection.Count == 1;
            InventorySlotState first = features.Inventory.Container.GetSlot(selection[0]);
            confirm.Show(single
                    ? InventoryLocalization.Format("inventory-v3.sell.confirm-one", "Sell {0}?", first.Definition.DisplayName)
                    : InventoryLocalization.Format("inventory-v3.sell.confirm-many-to", "Sell {0} items to {1}?", selection.Count, features.VendorName),
                null);
            LayoutConfirm(single, selection);
            refreshing = true;
            if (amount != null)
            {
                amount.minValue = 1;
                amount.maxValue = single ? Mathf.Max(1, first.Quantity) : 1;
                amount.value = amount.maxValue;
                amount.gameObject.SetActive(single);
            }
            if (howMany != null) howMany.gameObject.SetActive(single);
            if (amountValue != null) amountValue.gameObject.SetActive(single);
            refreshing = false;
            RefreshConfirm();
            InventoryUIFocusController focus = Focus;
            if (focus != null)
            {
                focus.PushContext(confirm.panel.gameObject, single && amount != null ? (Selectable)amount : confirm.confirm.button);
                confirmFocusPushed = true;
            }
        }

        public void CloseConfirm()
        {
            if (confirm == null || !confirm.IsOpen) return;
            confirm.Hide();
            if (confirmFocusPushed) Focus?.PopContext();
            confirmFocusPushed = false;
        }

        public InventoryVendorOperationResult ConfirmSale()
        {
            if (features == null) return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No feature controller.");
            int quantity = amount != null && amount.gameObject.activeSelf ? Mathf.RoundToInt(amount.value) : 0;
            CloseConfirm();
            InventoryVendorOperationResult result = features.SellSelected(quantity);
            Refresh();
            return result;
        }

        // One item: how many (slider). Several: the itemised list. Both: what you receive, the balance after, and the buyback note.
        private void LayoutConfirm(bool single, List<int> selection)
        {
            float top = single ? -112f : -8f;
            if (confirmList != null)
            {
                confirmList.gameObject.SetActive(!single);
                if (!single)
                {
                    InventoryContainer container = features.Inventory.Container;
                    string currency = features.SaleCurrencyName;
                    confirmList.Begin();
                    for (int i = 0; i < selection.Count && i < ConfirmListRows; i++)
                    {
                        InventorySlotState state = container.GetSlot(selection[i]);
                        string name = InventoryItemPresentation.DisplayName(state.Definition, state.Modifications) + (state.Quantity > 1 ? $" \u00D7{state.Quantity}" : string.Empty);
                        confirmList.Add(name, $"{features.SellValue(state, state.Quantity):N0} {currency}");
                    }
                    if (selection.Count > ConfirmListRows)
                        confirmList.Add(InventoryLocalization.Format("inventory-v3.sell.more", "and {0} more", selection.Count - ConfirmListRows), string.Empty);
                    confirmList.End();
                    top = -8f - confirmList.Count * ConfirmRowHeight - 16f;
                }
            }
            Place(receive, top, 38f);
            Place(after, top - 42f, 34f);
            Place(buybackNote, top - 86f, 32f);
            if (buybackNote != null && confirm != null)
            {
                buybackNote.text = InventoryLocalization.Get("inventory-v3.sell.buyback-note", "Changed your mind? Buy them back from the Buyback tab.");
                confirm.confirm.SetLabel(single
                    ? InventoryLocalization.Get("inventory-v3.sell.confirm", "Confirm")
                    : InventoryLocalization.Format("inventory-v3.sell.sell-many", "Sell {0} items", selection.Count));
            }
        }

        private static void Place(TMP_Text text, float top, float height)
        {
            if (text == null) return;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, top - height);
            rect.offsetMax = new Vector2(0f, top);
        }

        private void RefreshConfirm()
        {
            if (features == null || confirm == null || !confirm.IsOpen) return;
            List<int> selection = features.SellSelection;
            long value = 0;
            if (selection.Count == 1 && amount != null)
            {
                InventorySlotState slot = features.Inventory.Container.GetSlot(selection[0]);
                int count = Mathf.RoundToInt(amount.value);
                value = features.SellValue(slot, count);
                if (amountValue != null) amountValue.text = InventoryLocalization.Format("inventory-v3.sell.of", "{0} of {1}", count, slot.Quantity);
            }
            else value = features.SellSelectionTotal();
            string currency = features.SaleCurrencyName;
            if (receive != null) receive.text = InventoryLocalization.Format("inventory-v3.sell.receive", "You receive  {0:N0} {1}", value, currency);
            long balance = features.PlayerBalance("malbers.v3.currency.gold");
            if (after != null) after.text = InventoryLocalization.Format("inventory-v3.sell.after", "Balance after sale  {0:N0} {1}", balance + value, currency);
        }

        public override void Refresh()
        {
            if (features == null || refreshing) return;
            refreshing = true;
            try { Draw(); }
            finally { refreshing = false; }
            RefreshConfirm();
        }

        private void Draw()
        {
            InventoryShopScreen.BindStanding(window, features, theme);
            InventoryContainer container = features.Inventory.Container;
            var filled = new List<int>();
            var keys = new List<string>();
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState state = container.GetSlot(i);
                if (state.IsEmpty) continue;
                filled.Add(i);
                keys.AddRange(KeysOf(state.Definition));
            }
            listState.Count(filled.Count, keys);
            rowSlots.Clear();
            rowSlots.AddRange(listState.Apply(filled, i => KeysOf(container.GetSlot(i).Definition),
                i => features.SellValue(container.GetSlot(i), container.GetSlot(i).Quantity), i => container.GetSlot(i).Definition, true));
            if (filterBar != null) filterBar.Draw(listState.Chips(), listState.Sort);
            EnsureRows(rowSlots.Count);
            string currency = features.SaleCurrencyName;
            for (int r = 0; r < rows.Count; r++)
            {
                int slot = rowSlots[r];
                InventorySlotState state = container.GetSlot(slot);
                InventoryKitRow row = rows[r];
                string blocker = features.SellBlocker(slot);
                long unit = features.SellUnitValue(state);
                InventoryPriceQuote quote = features.SellQuote(state, state.Quantity);
                bool adjusted = quote != null && quote.IsAdjusted;
                string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
                string detailLine = state.Definition.UsesDurability && state.Durability < state.Definition.MaxDurability
                    ? InventoryLocalization.Format("inventory-v3.sell.each-worn", "×{0} · Durability {1:0}%", state.Quantity,
                        100f * state.Durability / Mathf.Max(1, state.Definition.MaxDurability))
                    : InventoryLocalization.Format("inventory-v3.sell.each", "×{0} · {1:N0} {2} each", state.Quantity, unit, currency);
                row.Bind(state.Definition.Icon, P.Rarity(theme, state.Definition.Rarity),
                    InventoryItemPresentation.DisplayName(state.Definition, state.Modifications), blocker ?? detailLine);
                row.SetSubtitleColor(blocker != null ? P.Loss(theme) : P.Muted(theme));
                row.SetDimmed(blocker != null);
                row.SetChecked(features.IsSellSelected(slot) && blocker == null);
                row.SetTrailing(blocker != null ? string.Empty
                    : adjusted ? $"<color={muted}><s>{quote.UnitBase * state.Quantity:N0}</s></color> {unit * state.Quantity:N0} {currency}"
                    : $"{unit * state.Quantity:N0} {currency}");
                row.SetHint(blocker == null ? RowHint(state) : null);
                row.button.interactable = blocker == null;
                if (row.check != null) row.check.enabled = blocker == null;
            }
            LinkRows();
            DrawBreakdown(container, currency);

            List<int> selection = features.SellSelection;
            if (summary != null)
            {
                summary.Begin();
                const int shown = 8;
                for (int i = 0; i < selection.Count && i < shown; i++)
                {
                    InventorySlotState state = container.GetSlot(selection[i]);
                    summary.Add($"{state.Definition.DisplayName} ×{state.Quantity}", $"{features.SellValue(state, state.Quantity):N0} {currency}");
                }
                if (selection.Count > shown)
                    summary.Add(InventoryLocalization.Format("inventory-v3.sell.more", "and {0} more", selection.Count - shown), string.Empty);
                if (selection.Count == 0)
                    summary.Add(InventoryLocalization.Get("inventory-v3.sell.none", "Nothing selected"), string.Empty);
                summary.End();
            }
            if (selectJunkButton != null)
            {
                int junk = features.JunkSlots().Count;
                selectJunkButton.Interactable = junk > 0;
                selectJunkButton.SetLabel(InventoryLocalization.Format("inventory-v3.sell.select-junk", "Select junk \u00B7 {0}", junk));
            }
            if (selectedTotal != null)
                selectedTotal.text = InventoryLocalization.Format("inventory-v3.sell.total", "Selected total  {0:N0} {1}", features.SellSelectionTotal(), currency);
            if (sellButton != null)
            {
                sellButton.Interactable = selection.Count > 0;
                sellButton.SetLabel(selection.Count == 1
                    ? InventoryLocalization.Get("inventory-v3.sell.sell-one", "Sell 1 item")
                    : InventoryLocalization.Format("inventory-v3.sell.sell-many", "Sell {0} items", selection.Count));
            }
            if (window != null)
            {
                window.SetTitle(features.VendorName);
                window.SetSubtitle(InventoryLocalization.Format("inventory-v3.sell.subtitle", "{0} sellable", features.SellableCount));
                InventoryShopScreen.SetVendorTabCounts(window, features);
            }
            if (wallet != null) wallet.Bind(features.FindCurrency("malbers.v3.currency.gold"), features.PlayerBalance("malbers.v3.currency.gold"));
        }

        // Filter keys for a bag item: its category (and Junk, when it's marked junk).
        private static IEnumerable<string> KeysOf(InventoryItemDefinition item)
        {
            if (item == null) yield break;
            yield return InventoryShopListState.KeyOf(item.Category);
            if (item.Junk) yield return InventoryShopListState.Junk;
        }

        // "Worn" when condition lowers the price.
        private string RowHint(InventorySlotState state)
        {
            if (state.Definition.Junk) return InventoryLocalization.Get("inventory-v3.sell.junk", "Junk");
            if (state.Definition.UsesDurability && state.Durability < state.Definition.MaxDurability)
                return InventoryLocalization.Get("inventory-v3.sell.worn", "Worn");
            return null;
        }

        // The focused row's price breakdown, when something changes its price.
        private void DrawBreakdown(InventoryContainer container, string currency)
        {
            InventorySlotState state = focusedSlot >= 0 && focusedSlot < container.Capacity ? container.GetSlot(focusedSlot) : null;
            InventoryPriceQuote quote = state != null && !state.IsEmpty && features.SellBlocker(focusedSlot) == null ? features.SellQuote(state) : null;
            bool show = quote != null && quote.HasAdjustments;
            if (breakdownCard != null) breakdownCard.gameObject.SetActive(show);
            if (factsArea != null) factsArea.offsetMin = new Vector2(factsArea.offsetMin.x, show ? 150f + BreakdownHeight(quote) + 12f : 150f);
            if (!show || breakdownFacts == null) return;
            InventoryShopScreen.DrawBreakdown(breakdownFacts, quote, currency, theme, 3,
                InventoryLocalization.Get("inventory-v3.price.you-receive", "You receive"));
            RectTransform card = breakdownCard;
            card.offsetMax = new Vector2(card.offsetMax.x, card.offsetMin.y + BreakdownHeight(quote));
            TMP_Text eyebrow = card.Find("Eyebrow")?.GetComponent<TMP_Text>();
            if (eyebrow != null)
                eyebrow.text = InventoryLocalization.Format("inventory-v3.sell.price-of", "{0} · price",
                    InventoryItemPresentation.DisplayName(state.Definition, state.Modifications)).ToUpperInvariant();
        }

        private static float BreakdownHeight(InventoryPriceQuote quote)
        {
            int lines = 2 + System.Math.Min(quote.Adjustments.Count, 4);
            return 40f + lines * 32f;
        }

        private InventoryTooltipPrice PriceTooltip(int row, InventoryTooltipPrice tooltip)
        {
            if (features == null || features.Inventory == null || row < 0 || row >= rowSlots.Count) return null;
            InventorySlotState state = features.Inventory.Container.GetSlot(rowSlots[row]);
            if (state == null || state.IsEmpty) return null;
            InventoryPriceQuote quote = features.SellQuote(state, state.Quantity);
            if (quote == null) return null;
            tooltip.Item = state.Definition;
            tooltip.Quote = quote;
            tooltip.Selling = true;
            tooltip.Currency = features.FindCurrency(quote.CurrencyId);
            InventoryCurrencyAccount account = features.CurrencyAccount;
            tooltip.Balance = account != null && account.Ledger != null ? account.Ledger.GetBalance(quote.CurrencyId) : -1;
            tooltip.SellBack = -1;
            return tooltip;
        }

        private void EnsureRows(int count)
        {
            while (rows.Count < count)
            {
                int index = rows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 80f, true, false, null, null, InventoryUIIds.SellSlot(index + 1), "Sell " + (index + 1));
                row.button.onClick.AddListener(() =>
                {
                    if (features == null || index >= rowSlots.Count) return;
                    focusedSlot = rowSlots[index];
                    features.ToggleSellSlot(rowSlots[index]);
                });
                row.gameObject.AddComponent<InventoryKitSelectRelay>().Selected = () =>
                {
                    if (index < rowSlots.Count) FocusRow(rowSlots[index]);
                };
                // A sell price that differs from the item's value explains itself on hover.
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

        // Up and down skip rows that cannot be sold. Landing on one would have the focus guard push the selection off it
        // again, so the controller could never move back past it.
        private void LinkRows()
        {
            Selectable right = sellButton != null ? sellButton.button : null;
            Selectable firstRow = null;
            foreach (InventoryKitRow row in rows) if (row.button.interactable) { firstRow = row.button; break; }
            if (filterBar != null) filterBar.Link(firstRow);
            for (int i = 0; i < rows.Count; i++)
            {
                Selectable up = null, down = null;
                for (int j = i - 1; j >= 0 && up == null; j--) if (rows[j].button.interactable) up = rows[j].button;
                if (up == null && filterBar != null) up = filterBar.FirstChip;
                for (int j = i + 1; j < rows.Count && down == null; j++) if (rows[j].button.interactable) down = rows[j].button;
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = up,
                    selectOnDown = down,
                    selectOnRight = right
                };
            }
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("toggle", InventoryLocalization.Get("inventory-v3.prompt.toggle", "Select"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("sell", InventoryLocalization.Get("inventory-v3.prompt.sell", "Sell"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("sort", InventoryLocalization.Get("inventory-v3.prompt.sort", "Sort"), "R", "RS",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.Sort);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.buy-buyback-tabs", "Buy · Buyback"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("back", InventoryLocalization.Get("inventory-v3.prompt.back", "Back"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        /// <summary>Builds the sell window and its confirmation modal into a screen layer.</summary>
        public static InventorySellScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Sell", layer);
            InventoryKitWindow window = InventoryShopScreen.BuildVendorWindow(root, theme, "inventory-v3.sell.title", "Vendor", InventoryUIIds.SellWindow, 1);
            var screen = root.gameObject.AddComponent<InventorySellScreen>();
            screen.window = window;
            screen.wallet = InventoryUIKit.CurrencyChip(window.headerRight, theme, 24f);
            RectTransform body = window.body;

            RectTransform filters = InventoryUIKit.Rect("Filters", body);
            InventoryUIKit.Anchor(filters, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -60f), new Vector2(794f, -16f));
            screen.filterBar = InventoryKitFilterBar.Build(filters, theme, InventoryUIIds.SellWindow + ".filters", 5);
            RectTransform left = InventoryUIKit.Rect("Backpack", body);
            InventoryUIKit.Anchor(left, Vector2.zero, new Vector2(0f, 1f), new Vector2(34f, 16f), new Vector2(794f, -70f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(left, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(content.gameObject, 8f);
            screen.list = content;

            RectTransform right = InventoryUIKit.Rect("Summary", body);
            InventoryUIKit.Anchor(right, Vector2.zero, Vector2.one, new Vector2(834f, 16f), new Vector2(-40f, -16f));
            TMP_Text summaryLabel = InventoryUIKit.Eyebrow(right, "Summary Label", "inventory-v3.sell.summary", "Sale summary", theme);
            InventoryUIKit.Anchor(summaryLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -32f), Vector2.zero);
            screen.selectJunkButton = InventoryUIKit.Button(right, "Select Junk", null, "Select junk", InventoryKitButtonRole.Secondary, theme,
                210f, 40f, InventoryUIIds.SellWindow + ".select-junk", 16f);
            InventoryUIKit.Place((RectTransform)screen.selectJunkButton.transform, Vector2.one, Vector2.one, new Vector2(0f, 4f), new Vector2(210f, 40f));
            RectTransform facts = InventoryUIKit.Rect("Facts Area", right);
            InventoryUIKit.Anchor(facts, Vector2.zero, Vector2.one, new Vector2(0f, 150f), new Vector2(0f, -44f));
            screen.factsArea = facts;

            // The focused row's price breakdown, above the total (shown only when something changes its price).
            RectTransform card = InventoryUIKit.Rect("Price Card", right);
            InventoryUIKit.Anchor(card, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 150f), new Vector2(0f, 330f));
            InventoryUIKit.Panel(card.gameObject, P.Slate(theme), theme);
            TMP_Text cardEyebrow = InventoryUIKit.Eyebrow(card, "Eyebrow", "inventory-v3.sell.price-eyebrow", "Price", theme);
            InventoryUIKit.Anchor(cardEyebrow.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -34f), new Vector2(-16f, -8f));
            RectTransform cardInner = InventoryUIKit.Rect("Inner", card);
            InventoryUIKit.Anchor(cardInner, Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -36f));
            screen.breakdownFacts = InventoryUIKit.Facts(cardInner, theme, 32f, 17f, "Price Facts");
            RectTransform cardFacts = (RectTransform)screen.breakdownFacts.transform;
            cardFacts.anchorMin = new Vector2(0f, 1f);
            cardFacts.anchorMax = Vector2.one;
            cardFacts.pivot = new Vector2(0.5f, 1f);
            cardFacts.anchoredPosition = Vector2.zero;
            cardFacts.sizeDelta = Vector2.zero;
            screen.breakdownCard = card;
            card.gameObject.SetActive(false);
            screen.summary = InventoryUIKit.Facts(facts, theme, 40f, 19f);
            RectTransform factsRect = (RectTransform)screen.summary.transform;
            factsRect.anchorMin = new Vector2(0f, 1f);
            factsRect.anchorMax = Vector2.one;
            factsRect.pivot = new Vector2(0.5f, 1f);
            factsRect.anchoredPosition = Vector2.zero;
            factsRect.sizeDelta = new Vector2(-8f, 0f);

            InventoryUIKit.Rule(right, theme, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 136f), new Vector2(0f, 137f));
            screen.selectedTotal = InventoryUIKit.Text(right, "Selected Total", 24f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(screen.selectedTotal.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 80f), new Vector2(0f, 128f));
            screen.sellButton = InventoryUIKit.Button(right, "Sell", "inventory-v3.sell.sell", "Sell", InventoryKitButtonRole.Primary, theme,
                -1f, 60f, InventoryUIIds.SellSubmit, 20f);
            InventoryUIKit.Anchor((RectTransform)screen.sellButton.transform, Vector2.zero, new Vector2(0.66f, 0f), new Vector2(0f, 6f), new Vector2(-6f, 66f));
            screen.backButton = InventoryUIKit.Button(right, "Back", "inventory-v3.sell.back", "Back", InventoryKitButtonRole.Ghost, theme,
                -1f, 60f, InventoryUIIds.SellWindow + ".back", 20f);
            InventoryUIKit.Anchor((RectTransform)screen.backButton.transform, new Vector2(0.66f, 0f), new Vector2(1f, 0f), new Vector2(6f, 6f), new Vector2(0f, 66f));
            screen.sellButton.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = screen.backButton.button };
            screen.backButton.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = screen.sellButton.button };

            // Confirmation modal.
            screen.confirm = InventoryUIKit.Modal(root, "Confirm Sale", theme, 760f, 560f, "inventory-v3.sell.confirm-eyebrow", "Confirm sale",
                "inventory-v3.sell.confirm", "Confirm", "inventory-v3.sell.cancel", "Cancel", InventoryUIIds.SellModal);
            InventoryUIKit.Id(screen.confirm.confirm, InventoryUIIds.SellConfirm);
            InventoryUIKit.Id(screen.confirm.cancel, InventoryUIIds.SellCancel);
            RectTransform modalBody = screen.confirm.body;
            screen.howMany = InventoryUIKit.Label(modalBody, "How Many", "inventory-v3.sell.how-many", "How many?", 20f, P.Muted(theme), theme,
                TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(screen.howMany.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -36f), Vector2.zero);
            screen.amountValue = InventoryUIKit.Text(modalBody, "Amount Value", 20f, P.Text(theme), theme, TextAlignmentOptions.MidlineRight, true);
            InventoryUIKit.Anchor(screen.amountValue.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -36f), Vector2.zero);
            screen.amount = InventoryUIKit.Slider(modalBody, "Slider", theme, InventoryUIIds.SellConfirmSlider);
            InventoryUIKit.Anchor((RectTransform)screen.amount.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -86f), new Vector2(0f, -52f));
            screen.amount.wholeNumbers = true;
            screen.receive = InventoryUIKit.Text(modalBody, "Receive", 22f, P.Gain(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(screen.receive.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -150f), new Vector2(0f, -112f));
            screen.after = InventoryUIKit.Text(modalBody, "After", 19f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(screen.after.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -190f), new Vector2(0f, -156f));
            screen.confirmList = InventoryUIKit.Facts(modalBody, theme, ConfirmRowHeight, 18f, "Sale Items");
            RectTransform listRect = (RectTransform)screen.confirmList.transform;
            listRect.anchorMin = new Vector2(0f, 1f);
            listRect.anchorMax = Vector2.one;
            listRect.pivot = new Vector2(0.5f, 1f);
            listRect.anchoredPosition = new Vector2(0f, -8f);
            listRect.sizeDelta = Vector2.zero;
            screen.confirmList.gameObject.SetActive(false);
            screen.buybackNote = InventoryUIKit.Text(modalBody, "Buyback Note", 18f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(screen.buybackNote.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -276f), new Vector2(0f, -244f));
            Navigation sliderNav = screen.amount.navigation;
            sliderNav.mode = Navigation.Mode.Explicit;
            sliderNav.selectOnDown = screen.confirm.confirm.button;
            screen.amount.navigation = sliderNav;

            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
