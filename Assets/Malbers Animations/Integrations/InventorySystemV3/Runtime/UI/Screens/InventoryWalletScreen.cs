using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) wallet (feature 8). Balances: one card per currency with its balance, cap bar, cap, and gold
    /// rate, and an exchange panel (pay, get, swap, amount) whose preview uses <see cref="InventoryCurrencyLedger.PreviewExchange"/>,
    /// the same maths as the exchange itself. History: the ledger's transactions, newest first.
    /// </summary>
    [InventoryDescription("Wallet: balances, currency exchange and history", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryWalletScreen : InventoryFeatureScreen
    {
        public const int WalletFeatureIndex = 8;
        public const int CardCount = 4;
        public const float HistoryRowHeight = 46f;

        [SerializeField] private RectTransform balancesPanel;
        [SerializeField] private RectTransform historyPanel;
        [SerializeField] private List<RectTransform> cards = new List<RectTransform>();
        [SerializeField] private List<Image> cardStripes = new List<Image>();
        [SerializeField] private List<TMP_Text> cardNames = new List<TMP_Text>();
        [SerializeField] private List<TMP_Text> cardBalances = new List<TMP_Text>();
        [SerializeField] private List<Image> cardFills = new List<Image>();
        [SerializeField] private List<TMP_Text> cardCaps = new List<TMP_Text>();
        [SerializeField] private InventoryKitButton payCurrency;
        [SerializeField] private InventoryKitButton getCurrency;
        [SerializeField] private InventoryKitButton swap;
        [SerializeField] private InventoryKitStepper amount;
        [SerializeField] private TMP_Text receive;
        [SerializeField] private TMP_Text payAfter;
        [SerializeField] private TMP_Text getAfter;
        [SerializeField] private TMP_Text note;
        [SerializeField] private InventoryKitButton exchange;
        [SerializeField] private ScrollRect historyScroll;
        [SerializeField] private RectTransform historyList;
        [SerializeField] private TMP_Text historyEmpty;

        private readonly List<TMP_Text[]> historyRows = new List<TMP_Text[]>();
        private int payIndex;
        private int getIndex = 1;
        private bool refreshing;

        public override int FeatureIndex => WalletFeatureIndex;
        public override Selectable FirstSelectable => ShowingHistory ? null : amount != null ? amount.plus.button : exchange != null ? exchange.button : null;
        public bool ShowingHistory => historyPanel != null && historyPanel.gameObject.activeSelf;
        public string PayCurrencyId => CurrencyAt(payIndex)?.CurrencyId;
        public string GetCurrencyId => CurrencyAt(getIndex)?.CurrencyId;
        public InventoryKitStepper Amount => amount;
        public InventoryKitButton ExchangeButton => exchange;
        /// <summary>What stops the exchange, or null when it can go ahead.</summary>
        public string Blocker { get; private set; }
        /// <summary>The previewed amount received.</summary>
        public long Preview { get; private set; }
        public int HistoryRowCount { get; private set; }
        public IReadOnlyList<TMP_Text[]> HistoryRows => historyRows;
        public IReadOnlyList<TMP_Text> CardCaps => cardCaps;

        private InventoryCurrencyAccount Account => features != null ? features.CurrencyAccount : null;
        private InventoryCurrencyLedger Ledger => Account != null ? Account.Ledger : null;

        protected override void Awake()
        {
            base.Awake();
            if (window != null)
                for (int i = 0; i < window.tabs.Count; i++)
                {
                    int index = i;
                    window.tabs[i].button.onClick.AddListener(() => ShowTab(index));
                }
            if (payCurrency != null) payCurrency.button.onClick.AddListener(() => CyclePay(1));
            if (getCurrency != null) getCurrency.button.onClick.AddListener(() => CycleGet(1));
            if (swap != null) swap.button.onClick.AddListener(Swap);
            if (exchange != null) exchange.button.onClick.AddListener(() => Exchange());
            if (amount != null) amount.Changed += _ => { if (!refreshing) Refresh(); };
        }

        public override void Show()
        {
            base.Show();
            ShowTab(0);
        }

        public void ShowTab(int index)
        {
            if (balancesPanel != null) balancesPanel.gameObject.SetActive(index == 0);
            if (historyPanel != null) historyPanel.gameObject.SetActive(index == 1);
            window?.SelectTab(index);
            Refresh();
        }

        /// <summary>Pay and get currencies by ID. Unknown IDs are ignored.</summary>
        public void SetPair(string payId, string getId)
        {
            int pay = IndexOf(payId), get = IndexOf(getId);
            if (pay >= 0) payIndex = pay;
            if (get >= 0) getIndex = get;
            Refresh();
        }

        public void CyclePay(int step)
        {
            int count = CurrencyCount();
            if (count < 2) return;
            do payIndex = (payIndex + step + count) % count; while (payIndex == getIndex);
            Refresh();
        }

        public void CycleGet(int step)
        {
            int count = CurrencyCount();
            if (count < 2) return;
            do getIndex = (getIndex + step + count) % count; while (getIndex == payIndex);
            Refresh();
        }

        public void Swap()
        {
            (payIndex, getIndex) = (getIndex, payIndex);
            Refresh();
        }

        public bool Exchange()
        {
            InventoryCurrencyLedger ledger = Ledger;
            if (ledger == null || Blocker != null || amount == null) return false;
            bool done = ledger.Exchange(PayCurrencyId, GetCurrencyId, amount.Value,
                InventoryLocalization.Get("inventory-v3.wallet.exchange-reason", "Currency exchange"));
            amount.Set(1, false);
            Refresh();
            return done;
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    ShowTab(ShowingHistory ? 0 : 1);
                    return true;
                case InventoryInputCommand.PreviousPage:
                case InventoryInputCommand.NextPage:
                    int step = command == InventoryInputCommand.PreviousPage ? -1 : 1;
                    if (ShowingHistory)
                    {
                        if (historyScroll != null) historyScroll.verticalNormalizedPosition = Mathf.Clamp01(historyScroll.verticalNormalizedPosition - step * 0.25f);
                    }
                    else amount?.Set(amount.Value + step);
                    return true;
                case InventoryInputCommand.QuickTransfer:
                    if (!ShowingHistory) Swap();
                    return true;
                case InventoryInputCommand.FocusActions:
                    if (!ShowingHistory) Exchange();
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
            InventoryCurrencyLedger ledger = Ledger;
            if (window != null && window.tabs.Count > 1) window.tabs[1].SetCount(ledger != null ? ledger.History.Count : 0);
            if (window != null) window.SetSubtitle(InventoryLocalization.Get("inventory-v3.wallet.subtitle", "Balances, exchange, and history"));
            if (ledger == null) return;

            // Cards.
            InventoryPaletteColor[] stripes = { P.Accent(theme), P.Info(theme), P.Gain(theme), P.Enchant(theme) };
            for (int i = 0; i < cards.Count; i++)
            {
                InventoryCurrencyDefinition currency = CurrencyAt(i);
                cards[i].gameObject.SetActive(currency != null);
                if (currency == null) continue;
                long balance = ledger.GetBalance(currency.CurrencyId);
                InventoryUIKit.SetColor(cardStripes[i], stripes[i % stripes.Length]);
                cardNames[i].text = currency.DisplayName;
                cardBalances[i].text = balance.ToString("N0");
                long cap = currency.MaximumBalance;
                RectTransform fillRect = cardFills[i].rectTransform;
                fillRect.anchorMax = new Vector2(cap > 0 ? Mathf.Clamp01(balance / (float)cap) : 0f, 1f);
                InventoryUIKit.SetColor(cardFills[i], cap > 0 && balance >= cap ? P.Loss(theme) : stripes[i % stripes.Length]);
                cardCaps[i].text = (cap > 0
                        ? InventoryLocalization.Format("inventory-v3.wallet.cap", "Cap {0:N0}", cap)
                        : InventoryLocalization.Get("inventory-v3.wallet.no-cap", "No cap"))
                    + "   " + InventoryLocalization.Format("inventory-v3.wallet.rate", "1 = {0:0.####} Gold", currency.GoldExchangeRate);
            }

            // Exchange.
            int count = CurrencyCount();
            if (count >= 2)
            {
                payIndex = Mathf.Clamp(payIndex, 0, count - 1);
                getIndex = Mathf.Clamp(getIndex, 0, count - 1);
                if (getIndex == payIndex) getIndex = (payIndex + 1) % count;
            }
            InventoryCurrencyDefinition pay = CurrencyAt(payIndex);
            InventoryCurrencyDefinition get = CurrencyAt(getIndex);
            if (payCurrency != null) payCurrency.SetLabel(pay != null ? pay.DisplayName : "—");
            if (getCurrency != null) getCurrency.SetLabel(get != null ? get.DisplayName : "—");
            long payBalance = pay != null ? ledger.GetBalance(pay.CurrencyId) : 0;
            if (amount != null)
            {
                int maximum = (int)Math.Max(1, Math.Min(int.MaxValue, payBalance));
                amount.SetRange(1, maximum);
                amount.Set(Mathf.Clamp(amount.Value, 1, maximum), false);
            }
            int paying = amount != null ? amount.Value : 1;
            bool can = ledger.PreviewExchange(pay?.CurrencyId, get?.CurrencyId, paying, out long received, out InventoryExchangeBlocker blocker);
            Preview = received;
            Blocker = can ? null : BlockerText(blocker, pay, get);
            if (receive != null) receive.text = get != null ? $"{received:N0} {get.DisplayName}" : "—";
            if (payAfter != null && pay != null)
                payAfter.text = InventoryLocalization.Format("inventory-v3.wallet.after", "After: {0:N0}", can ? payBalance - paying : payBalance);
            if (getAfter != null && get != null)
                getAfter.text = InventoryLocalization.Format("inventory-v3.wallet.after", "After: {0:N0}", ledger.GetBalance(get.CurrencyId) + (can ? received : 0));
            if (note != null)
            {
                note.text = Blocker ?? (pay != null && get != null
                    ? InventoryLocalization.Format("inventory-v3.wallet.rate-pair", "1 {0} = {1:0.####} {2} · rounded down",
                        pay.DisplayName, pay.GoldExchangeRate / get.GoldExchangeRate, get.DisplayName)
                    : string.Empty);
                InventoryUIKit.SetColor(note, Blocker != null ? P.Loss(theme) : P.Muted(theme));
            }
            if (exchange != null) exchange.Interactable = can;

            DrawHistory(ledger);
        }

        private void DrawHistory(InventoryCurrencyLedger ledger)
        {
            IReadOnlyList<InventoryCurrencyTransaction> history = ledger.History;
            HistoryRowCount = history.Count;
            if (historyEmpty != null) historyEmpty.gameObject.SetActive(history.Count == 0);
            if (!ShowingHistory) return;
            while (historyRows.Count < history.Count) historyRows.Add(BuildHistoryRow(historyList, theme, historyRows.Count));
            for (int i = 0; i < historyRows.Count; i++)
            {
                bool shown = i < history.Count;
                historyRows[i][0].transform.parent.gameObject.SetActive(shown);
                if (!shown) continue;
                InventoryCurrencyTransaction entry = history[history.Count - 1 - i];
                InventoryCurrencyDefinition currency = ledger.FindDefinition(entry.currencyId);
                string name = currency != null ? currency.DisplayName : entry.currencyId;
                historyRows[i][0].text = new DateTime(entry.utcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss");
                historyRows[i][1].text = string.IsNullOrEmpty(entry.reason) ? "—" : entry.reason;
                historyRows[i][2].text = (entry.delta > 0 ? "+" : "-") + Math.Abs(entry.delta).ToString("N0") + " " + name;
                InventoryUIKit.SetColor(historyRows[i][2], entry.delta > 0 ? P.Gain(theme) : P.Loss(theme));
                historyRows[i][3].text = entry.balanceAfter.ToString("N0");
            }
        }

        private string BlockerText(InventoryExchangeBlocker blocker, InventoryCurrencyDefinition pay, InventoryCurrencyDefinition get)
        {
            switch (blocker)
            {
                case InventoryExchangeBlocker.NotEnough:
                    return InventoryLocalization.Format("inventory-v3.wallet.not-enough", "Not enough {0}", pay != null ? pay.DisplayName : string.Empty);
                case InventoryExchangeBlocker.TooSmall:
                    return InventoryLocalization.Format("inventory-v3.wallet.too-small", "Too little to get any {0}", get != null ? get.DisplayName : string.Empty);
                case InventoryExchangeBlocker.OverCap:
                    return InventoryLocalization.Format("inventory-v3.wallet.over-cap", "{0} would pass its cap of {1:N0}",
                        get != null ? get.DisplayName : string.Empty, get != null ? get.MaximumBalance : 0);
                default:
                    return InventoryLocalization.Get("inventory-v3.wallet.choose", "Choose two different currencies");
            }
        }

        private int CurrencyCount()
        {
            int count = 0;
            if (Account == null) return 0;
            foreach (InventoryCurrencyDefinition currency in Account.Currencies) if (currency != null) count++;
            return count;
        }

        private InventoryCurrencyDefinition CurrencyAt(int index)
        {
            if (Account == null || index < 0) return null;
            int seen = 0;
            foreach (InventoryCurrencyDefinition currency in Account.Currencies)
            {
                if (currency == null) continue;
                if (seen++ == index) return currency;
            }
            return null;
        }

        private int IndexOf(string currencyId)
        {
            for (int i = 0; i < CurrencyCount(); i++) if (CurrencyAt(i).CurrencyId == currencyId) return i;
            return -1;
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("select", InventoryLocalization.Get("inventory-v3.prompt.select", "Select"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("exchange", InventoryLocalization.Get("inventory-v3.prompt.exchange", "Exchange"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("swap", InventoryLocalization.Get("inventory-v3.prompt.swap-currencies", "Swap"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("amount", InventoryLocalization.Get("inventory-v3.prompt.amount", "Amount"), "[ ]", "LT RT",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.tabs", "Tabs"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.prompt.close", "Close"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        // ─── Builder ──────────────────────────────────────────────────────────────────────────────────────────────

        public static InventoryWalletScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Wallet", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.wallet.title", "Wallet", new Vector2(1560f, 860f), InventoryUIIds.WalletWindow);
            InventoryUIKit.Tab(window, "inventory-v3.wallet.balances", "Balances", InventoryUIIds.WalletWindow + ".tab.balances");
            InventoryUIKit.Tab(window, "inventory-v3.wallet.history", "History", InventoryUIIds.WalletWindow + ".tab.history");
            window.SelectTab(0);
            var screen = root.gameObject.AddComponent<InventoryWalletScreen>();
            screen.window = window;

            screen.balancesPanel = InventoryUIKit.Rect("Balances", window.body);
            InventoryUIKit.Stretch(screen.balancesPanel);
            screen.historyPanel = InventoryUIKit.Rect("History", window.body);
            InventoryUIKit.Stretch(screen.historyPanel);
            screen.historyPanel.gameObject.SetActive(false);

            // Cards.
            const float cardWidth = 356f, cardGap = 16f;
            for (int i = 0; i < CardCount; i++)
            {
                RectTransform card = InventoryUIKit.Rect("Card " + (i + 1), screen.balancesPanel);
                InventoryUIKit.Place(card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f + i * (cardWidth + cardGap), -20f), new Vector2(cardWidth, 180f));
                InventoryUIKit.Panel(card.gameObject, P.Slate(theme), theme);
                InventoryUIKit.Id(card, InventoryUIIds.WalletCard(i + 1));
                RectTransform stripe = InventoryUIKit.Rect("Stripe", card);
                InventoryUIKit.Anchor(stripe, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 16f), new Vector2(5f, -16f));
                screen.cardStripes.Add(InventoryUIKit.Img(stripe.gameObject, P.Accent(theme)));
                TMP_Text name = InventoryUIKit.Text(card, "Name", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft, true);
                name.characterSpacing = 6f;
                InventoryUIKit.Anchor(name.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(26f, -46f), new Vector2(-20f, -16f));
                screen.cardNames.Add(name);
                TMP_Text balance = InventoryUIKit.Text(card, "Balance", 44f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
                InventoryUIKit.Anchor(balance.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(26f, -106f), new Vector2(-20f, -48f));
                screen.cardBalances.Add(balance);
                RectTransform track = InventoryUIKit.Rect("Cap Track", card);
                InventoryUIKit.Anchor(track, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(26f, 52f), new Vector2(-20f, 58f));
                InventoryUIKit.Img(track.gameObject, P.Lift(theme));
                RectTransform fillRect = InventoryUIKit.Rect("Fill", track);
                InventoryUIKit.Stretch(fillRect);
                screen.cardFills.Add(InventoryUIKit.Img(fillRect.gameObject, P.Accent(theme)));
                TMP_Text cap = InventoryUIKit.Text(card, "Cap", 16f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
                InventoryUIKit.Anchor(cap.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(26f, 14f), new Vector2(-20f, 44f));
                screen.cardCaps.Add(cap);
                screen.cards.Add(card);
            }

            // Exchange panel.
            RectTransform panel = InventoryUIKit.Rect("Exchange", screen.balancesPanel);
            InventoryUIKit.Anchor(panel, Vector2.zero, Vector2.one, new Vector2(34f, 20f), new Vector2(-34f, -226f));
            InventoryUIKit.Outline(panel, "Outline", P.Rule(theme), theme);
            TMP_Text eyebrow = InventoryUIKit.Eyebrow(panel, "Eyebrow", "inventory-v3.wallet.exchange", "Exchange", theme);
            InventoryUIKit.Anchor(eyebrow.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -50f), new Vector2(-28f, -18f));

            BuildSide(panel, theme, "Pay", "inventory-v3.wallet.pay", "Pay", 0f, 0.44f, InventoryUIIds.WalletPay, out screen.payCurrency, out screen.payAfter);
            BuildSide(panel, theme, "Get", "inventory-v3.wallet.get", "Get", 0.56f, 1f, InventoryUIIds.WalletGet, out screen.getCurrency, out screen.getAfter);
            screen.amount = InventoryUIKit.Stepper(panel, theme, InventoryUIIds.WalletAmount);
            InventoryUIKit.Place((RectTransform)screen.amount.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -196f), new Vector2(270f, 50f));
            screen.swap = InventoryUIKit.Button(panel, "Swap", "inventory-v3.wallet.swap", "Swap", InventoryKitButtonRole.Secondary, theme, 120f, 56f, InventoryUIIds.WalletSwap);
            InventoryUIKit.Place((RectTransform)screen.swap.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(120f, 56f));
            screen.receive = InventoryUIKit.Text(panel, "Receive", 34f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(screen.receive.rectTransform, new Vector2(0.56f, 1f), Vector2.one, new Vector2(28f, -250f), new Vector2(-28f, -190f));

            InventoryUIKit.Rule(panel, theme, Vector2.zero, new Vector2(1f, 0f), new Vector2(28f, 96f), new Vector2(-28f, 97f));
            screen.note = InventoryUIKit.Truncate(InventoryUIKit.Text(panel, "Note", 19f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft));
            InventoryUIKit.Anchor(screen.note.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(28f, 20f), new Vector2(-300f, 80f));
            screen.exchange = InventoryUIKit.Button(panel, "Exchange", "inventory-v3.wallet.exchange-button", "Exchange", InventoryKitButtonRole.Primary,
                theme, 250f, 58f, InventoryUIIds.WalletExchange, 20f);
            InventoryUIKit.Place((RectTransform)screen.exchange.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 22f), new Vector2(250f, 58f));

            // History.
            RectTransform head = InventoryUIKit.Rect("Head", screen.historyPanel);
            InventoryUIKit.Anchor(head, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -56f), new Vector2(-34f, -20f));
            string[] headings = { "Time", "Reason", "Change", "Balance" };
            for (int i = 0; i < headings.Length; i++)
            {
                TMP_Text label = InventoryUIKit.Eyebrow(head, headings[i], "inventory-v3.wallet.col-" + headings[i].ToLowerInvariant(), headings[i], theme);
                PlaceColumn(label.rectTransform, i);
            }
            RectTransform listArea = InventoryUIKit.Rect("List", screen.historyPanel);
            InventoryUIKit.Anchor(listArea, Vector2.zero, Vector2.one, new Vector2(34f, 20f), new Vector2(-34f, -64f));
            screen.historyScroll = InventoryUIKit.ScrollArea(listArea, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)screen.historyScroll.transform);
            InventoryUIKit.Column(content.gameObject, 2f);
            InventoryUIKit.Id(content, InventoryUIIds.WalletHistory);
            screen.historyList = content;
            screen.historyEmpty = InventoryUIKit.Label(listArea, "Empty", "inventory-v3.wallet.history-empty", "No transactions yet.", 22f, P.Muted(theme), theme,
                TextAlignmentOptions.Center);
            InventoryUIKit.Stretch(screen.historyEmpty.rectTransform);

            root.gameObject.SetActive(false);
            return screen;
        }

        private static readonly float[] ColumnStarts = { 0f, 0.14f, 0.62f, 0.84f };

        private static void PlaceColumn(RectTransform rect, int column)
        {
            float start = ColumnStarts[column];
            float end = column + 1 < ColumnStarts.Length ? ColumnStarts[column + 1] : 1f;
            InventoryUIKit.Anchor(rect, new Vector2(start, 0f), new Vector2(end, 1f), new Vector2(12f, 0f), new Vector2(-12f, 0f));
        }

        private static TMP_Text[] BuildHistoryRow(RectTransform parent, InventoryUITheme theme, int index)
        {
            RectTransform row = InventoryUIKit.Rect("Entry " + (index + 1), parent);
            InventoryUIKit.Fixed(row.gameObject, -1f, HistoryRowHeight);
            InventoryUIKit.Img(row.gameObject, index % 2 == 0 ? P.Slate(theme) : P.WithAlpha(P.Slate(theme), 0.5f));
            var texts = new TMP_Text[4];
            for (int c = 0; c < texts.Length; c++)
            {
                texts[c] = InventoryUIKit.Truncate(InventoryUIKit.Text(row, "Column " + (c + 1), 18f, c == 1 ? P.Text(theme) : P.Muted(theme), theme,
                    c >= 2 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, c == 2));
                PlaceColumn(texts[c].rectTransform, c);
            }
            return texts;
        }

        private static void BuildSide(RectTransform panel, InventoryUITheme theme, string name, string key, string fallback, float from, float to,
            string id, out InventoryKitButton currency, out TMP_Text afterText)
        {
            TMP_Text label = InventoryUIKit.Label(panel, name + " Label", key, fallback, 18f, P.Muted(theme), theme, TextAlignmentOptions.BottomLeft);
            InventoryUIKit.Anchor(label.rectTransform, new Vector2(from, 1f), new Vector2(to, 1f), new Vector2(28f, -86f), new Vector2(-28f, -58f));
            currency = InventoryUIKit.Button(panel, name + " Currency", null, "Gold", InventoryKitButtonRole.Secondary, theme, -1f, 56f, id, 21f,
                InventoryUIKit.Diamond(theme, InventoryThemeShape.Chevron));
            InventoryUIKit.Anchor((RectTransform)currency.transform, new Vector2(from, 1f), new Vector2(to, 1f), new Vector2(28f, -150f), new Vector2(-28f, -94f));
            afterText = InventoryUIKit.Text(panel, name + " After", 17f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Anchor(afterText.rectTransform, new Vector2(from, 1f), new Vector2(to, 1f), new Vector2(28f, -196f), new Vector2(-28f, -156f));
        }
    }
}
