using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) buyback screen (feature 14), the vendor window's third tab: the player's recent sales to this
    /// vendor, newest first, each with what they were paid. Buying one back costs exactly that and returns the same item
    /// (durability, enhancement, gems, runes, enchantment). With nothing sold yet it explains what appears here.
    /// </summary>
    [InventoryDescription("Buy back the items sold to this vendor", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryBuybackScreen : InventoryFeatureScreen
    {
        public const int BuybackFeatureIndex = 14;

        [SerializeField] private RectTransform list;
        [SerializeField] private RectTransform content;
        [SerializeField] private InventoryKitDetail detail;
        [SerializeField] private TMP_Text price;
        [SerializeField] private TMP_Text balance;
        [SerializeField] private InventoryKitButton buyBackButton;
        [SerializeField] private InventoryKitCurrencyChip wallet;
        [SerializeField] private GameObject emptyState;
        [InventoryShowIf(nameof(emptyState))]
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private InventoryKitButton goToSellButton;
        [SerializeField] private InventoryModificationCatalog modifications;

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();
        private int selected;
        private bool refreshing;

        public override int FeatureIndex => BuybackFeatureIndex;
        public override Selectable FirstSelectable =>
            rows.Count > 0 && rows[0].gameObject.activeSelf ? rows[0].button
            : goToSellButton != null && goToSellButton.gameObject.activeInHierarchy ? goToSellButton.button : null;
        public IReadOnlyList<InventoryKitRow> Rows => rows;
        public InventoryKitButton BuyBackButton => buyBackButton;
        public int SelectedIndex => selected;
        public bool ShowsEmptyState => emptyState != null && emptyState.activeSelf;
        /// <summary>What the Buy back button says is stopping it, or null when it can go ahead.</summary>
        public string Blocker { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            InventoryShopScreen.WireVendorTabs(window, BuybackFeatureIndex, index => features?.OpenFeature(index));
            if (buyBackButton != null) buyBackButton.button.onClick.AddListener(() => BuyBack());
            if (goToSellButton != null) goToSellButton.button.onClick.AddListener(() => features?.OpenFeature(InventoryShopScreen.SellFeatureIndex));
        }

        public override void Show()
        {
            base.Show();
            window?.SelectTab(2);
            selected = 0;
        }

        public void Select(int index)
        {
            if (features == null) return;
            selected = Mathf.Clamp(index, 0, Mathf.Max(0, features.BuybackCount - 1));
            Refresh();
        }

        public InventoryVendorOperationResult BuyBack()
        {
            if (features == null) return new InventoryVendorOperationResult(InventoryVendorOperationCode.InvalidRequest, 0, 0, "No feature controller.");
            InventoryVendorOperationResult result = features.BuyBack(selected);
            if (features.BuybackCount > 0) selected = Mathf.Clamp(selected, 0, features.BuybackCount - 1);
            Refresh();
            if (features.BuybackCount == 0) Focus?.FocusInto(FocusRoot);
            return result;
        }

        private InventoryUIFocusController Focus
        {
            get
            {
                InventoryUIFocusController focus = GetComponentInParent<InventoryUIFocusController>(true);
                if (focus == null && features != null) focus = features.GetComponent<InventoryUIFocusController>();
                return focus;
            }
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    features?.OpenFeature(InventoryShopScreen.NextVendorTab(BuybackFeatureIndex, command == InventoryInputCommand.NextTab));
                    return true;
                case InventoryInputCommand.FocusActions:
                    if (Blocker == null && features != null && features.BuybackCount > 0) BuyBack();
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
            int count = features.BuybackCount;
            if (window != null)
            {
                window.SetTitle(features.VendorName);
                window.SetSubtitle(count > 0
                    ? InventoryLocalization.Get("inventory-v3.buyback.subtitle", "Your last sales here · up to 10")
                    : InventoryLocalization.Get("inventory-v3.buyback.empty-title", "Nothing to buy back"));
                InventoryShopScreen.SetVendorTabCounts(window, features);
                InventoryShopScreen.BindStanding(window, features, theme);
            }
            bool empty = count == 0;
            if (emptyState != null) emptyState.SetActive(empty);
            if (content != null) content.gameObject.SetActive(!empty);
            if (emptyText != null)
                emptyText.text = InventoryLocalization.Format("inventory-v3.buyback.empty-text",
                    "Items you sell to {0} appear here, up to 10.", features.VendorName);

            EnsureRows(count);
            selected = count > 0 ? Mathf.Clamp(selected, 0, count - 1) : 0;
            for (int i = 0; i < rows.Count; i++)
            {
                InventoryBuybackRecord record = features.BuybackAt(i);
                InventoryKitRow row = rows[i];
                row.gameObject.SetActive(record != null);
                if (record == null) continue;
                InventoryItemDefinition item = record.Item.Definition;
                row.Bind(item.Icon, P.Rarity(theme, item.Rarity), InventoryItemPresentation.DisplayName(item, record.Item.Modifications, modifications),
                    RowLine(record));
                row.SetTrailing($"{record.TotalPaid:N0} {features.CurrencyName(record.CurrencyId)}", P.Text(theme));
                row.SetSelected(i == selected);
            }
            LinkRows();

            InventoryBuybackRecord current = features.BuybackAt(selected);
            if (current == null)
            {
                Blocker = InventoryLocalization.Get("inventory-v3.buyback.none", "Nothing to buy back");
                if (buyBackButton != null) { buyBackButton.Interactable = false; buyBackButton.SetLabel(Blocker); }
                return;
            }

            ShowDetail(current);
            string currency = features.CurrencyName(current.CurrencyId);
            if (price != null) price.text = InventoryLocalization.Format("inventory-v3.buyback.price", "Price {0:N0} {1}", current.TotalPaid, currency);
            if (balance != null)
                balance.text = InventoryLocalization.Format("inventory-v3.shop.balance", "Balance {0}", $"{features.PlayerBalance(current.CurrencyId):N0} {currency}");
            if (wallet != null) wallet.Bind(features.FindCurrency(current.CurrencyId), features.PlayerBalance(current.CurrencyId));

            bool can = features.CanBuyBack(selected, out string reason);
            Blocker = can ? null : reason;
            if (buyBackButton != null)
            {
                buyBackButton.Interactable = can;
                buyBackButton.SetLabel(can
                    ? InventoryLocalization.Format("inventory-v3.buyback.buy", "Buy back · {0:N0} {1}", current.TotalPaid, currency)
                    : reason);
            }
        }

        private string RowLine(InventoryBuybackRecord record)
        {
            var parts = new List<string>();
            InventoryItemState item = record.Item;
            if (item.Definition.Stackable) parts.Add("×" + item.Quantity);
            if (item.Definition.UsesDurability)
                parts.Add(InventoryLocalization.Format("inventory-v3.buyback.durability", "Durability {0:0}%",
                    100f * item.Durability / Mathf.Max(1, item.Definition.MaxDurability)));
            if (item.Modifications.GemCount > 0)
                parts.Add(InventoryLocalization.Format("inventory-v3.buyback.gems", "{0} gems", item.Modifications.GemCount));
            if (item.Modifications.HasEnchantment)
                parts.Add(modifications != null ? modifications.GetDisplayName(item.Modifications.EnchantmentId) : item.Modifications.EnchantmentId);
            parts.Add(SoldAgo(record.SoldAtUtcTicks));
            return string.Join(" · ", parts);
        }

        /// <summary>"sold just now", "sold 2 min ago", "sold 3 h ago", or "sold earlier".</summary>
        public static string SoldAgo(long soldAtUtcTicks)
        {
            if (soldAtUtcTicks <= 0) return InventoryLocalization.Get("inventory-v3.buyback.sold-earlier", "sold earlier");
            TimeSpan age = DateTime.UtcNow - new DateTime(Math.Min(soldAtUtcTicks, DateTime.UtcNow.Ticks), DateTimeKind.Utc);
            if (age.TotalMinutes < 1) return InventoryLocalization.Get("inventory-v3.buyback.sold-now", "sold just now");
            if (age.TotalHours < 1) return InventoryLocalization.Format("inventory-v3.buyback.sold-min", "sold {0} min ago", (int)age.TotalMinutes);
            if (age.TotalDays < 1) return InventoryLocalization.Format("inventory-v3.buyback.sold-hours", "sold {0} h ago", (int)age.TotalHours);
            return InventoryLocalization.Get("inventory-v3.buyback.sold-earlier", "sold earlier");
        }

        private void ShowDetail(InventoryBuybackRecord record)
        {
            if (detail == null) return;
            InventoryItemState state = record.Item;
            InventoryItemDefinition item = state.Definition;
            var slot = new InventorySlotState(item, state.Quantity, state.Durability, state.AcquiredOrder, state.InstanceId, state.Modifications);
            detail.ShowItem(item, InventoryItemPresentation.DisplayName(item, state.Modifications, modifications),
                $"{item.Rarity} · {item.Category}", string.Empty, false);
            if (detail.description != null)
                detail.description.text = InventoryLocalization.Get("inventory-v3.buyback.same-item",
                    "The same item you sold. It comes back exactly as it was.");
            detail.BeginChips();
            if (item.Stackable) detail.AddChip(InventoryLocalization.Get("inventory-v3.details.quantity", "Quantity"), state.Quantity.ToString());
            detail.AddChip(InventoryLocalization.Get("inventory-v3.buyback.paid", "You were paid"),
                $"{record.TotalPaid:N0} {features.CurrencyName(record.CurrencyId)}");
            detail.EndChips();
            float percent = item.UsesDurability ? state.Durability / (float)item.MaxDurability : 1f;
            detail.SetDurability(state.Durability, item.MaxDurability,
                item.UsesDurability ? $"{state.Durability} / {item.MaxDurability} · {Mathf.RoundToInt(percent * 100f)}%" : string.Empty);

            InventoryItemModifications mods = state.Modifications;
            InventoryKitSlotData cell = InventoryKitSlotData.From(slot, false, theme, modifications);
            string socketText = null;
            if (item.SocketCount > 0)
            {
                var names = new List<string>();
                for (int i = 0; i < item.SocketCount; i++)
                {
                    string gem = i < mods.GemIds.Count ? mods.GemIds[i] : null;
                    names.Add(string.IsNullOrEmpty(gem)
                        ? InventoryLocalization.Get("inventory-v3.details.socket-empty", "Empty")
                        : modifications != null ? modifications.GetDisplayName(gem) : gem);
                }
                socketText = string.Join("  ·  ", names);
            }
            string enchantText = mods.HasEnchantment
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(P.Enchant(theme)) + ">" +
                  (modifications != null ? modifications.GetDisplayName(mods.EnchantmentId) : mods.EnchantmentId) + "</color>"
                : null;
            detail.SetModifications(mods.EnhancementLevel, item.MaxEnhancementLevel, socketText, enchantText, cell.sockets);
            detail.SetLock(null);
        }

        private void EnsureRows(int count)
        {
            while (rows.Count < count)
            {
                int index = rows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 84f, false, false, null, null, InventoryUIIds.BuybackRow(index + 1), "Sold " + (index + 1));
                row.button.onClick.AddListener(() => Select(index));
                row.gameObject.AddComponent<InventoryKitSelectRelay>().Selected = () =>
                {
                    if (selected != index) Select(index);
                };
                rows.Add(row);
            }
            while (rows.Count > count)
            {
                Destroy(rows[rows.Count - 1].gameObject);
                rows.RemoveAt(rows.Count - 1);
            }
        }

        private void LinkRows()
        {
            Selectable right = buyBackButton != null ? buyBackButton.button : null;
            for (int i = 0; i < rows.Count; i++)
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1].button : null,
                    selectOnDown = i + 1 < rows.Count ? rows[i + 1].button : null,
                    selectOnRight = right
                };
            if (buyBackButton != null)
                buyBackButton.button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = rows.Count > 0 ? rows[Mathf.Clamp(selected, 0, rows.Count - 1)].button : null
                };
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("select", InventoryLocalization.Get("inventory-v3.prompt.select", "Select"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("buyback", InventoryLocalization.Get("inventory-v3.prompt.buyback", "Buy back"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.vendor-tabs", "Buy · Sell"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("back", InventoryLocalization.Get("inventory-v3.prompt.back", "Back"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

#if UNITY_EDITOR
        public void EditorSetModificationCatalog(InventoryModificationCatalog catalog) => modifications = catalog;
#endif

        /// <summary>Builds the buyback window into a screen layer. Rows are created at runtime.</summary>
        public static InventoryBuybackScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Buyback", layer);
            InventoryKitWindow window = InventoryShopScreen.BuildVendorWindow(root, theme, "inventory-v3.buyback.title", "Vendor",
                InventoryUIIds.BuybackWindow, 2);
            var screen = root.gameObject.AddComponent<InventoryBuybackScreen>();
            screen.window = window;
            screen.wallet = InventoryUIKit.CurrencyChip(window.headerRight, theme, 24f);
            RectTransform body = window.body;

            RectTransform content = InventoryUIKit.Rect("Content", body);
            InventoryUIKit.Stretch(content);
            screen.content = content;

            // Sold items.
            RectTransform left = InventoryUIKit.Rect("Sold", content);
            InventoryUIKit.Anchor(left, Vector2.zero, new Vector2(0f, 1f), new Vector2(34f, 16f), new Vector2(794f, -16f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(left, "Scroll", theme, out RectTransform rowsRoot);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(rowsRoot.gameObject, 8f);
            screen.list = rowsRoot;

            // The selected item as it comes back, its price, and Buy back.
            RectTransform right = InventoryUIKit.Rect("Detail", content);
            InventoryUIKit.Anchor(right, Vector2.zero, Vector2.one, new Vector2(834f, 16f), new Vector2(-40f, -16f));
            RectTransform detailArea = InventoryUIKit.Rect("Detail Area", right);
            InventoryUIKit.Anchor(detailArea, Vector2.zero, Vector2.one, new Vector2(0f, 146f), Vector2.zero);
            screen.detail = InventoryUIKit.Detail(detailArea, theme, 96f, InventoryUIIds.BuybackArtwork);

            RectTransform footer = InventoryUIKit.Rect("Footer", right);
            InventoryUIKit.Anchor(footer, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 136f));
            InventoryUIKit.Rule(footer, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -1f), Vector2.zero);
            screen.price = InventoryUIKit.Truncate(InventoryUIKit.Text(footer, "Price", 22f, P.Text(theme), theme, TextAlignmentOptions.TopLeft, true));
            InventoryUIKit.Anchor(screen.price.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -44f), new Vector2(0f, -12f));
            screen.balance = InventoryUIKit.Truncate(InventoryUIKit.Text(footer, "Balance", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft));
            InventoryUIKit.Anchor(screen.balance.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -72f), new Vector2(0f, -46f));
            screen.buyBackButton = InventoryUIKit.Button(footer, "Buy Back", "inventory-v3.buyback.buy-label", "Buy back", InventoryKitButtonRole.Primary,
                theme, -1f, 60f, InventoryUIIds.BuybackConfirm, 20f);
            InventoryUIKit.Anchor((RectTransform)screen.buyBackButton.transform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 6f), new Vector2(0f, 66f));

            // Nothing sold yet.
            RectTransform empty = InventoryUIKit.Rect("Empty", body);
            InventoryUIKit.Stretch(empty);
            screen.emptyState = empty.gameObject;
            TMP_Text heading = InventoryUIKit.Label(empty, "Heading", "inventory-v3.buyback.empty-title", "Nothing to buy back", 32f, P.Text(theme), theme,
                TextAlignmentOptions.Center);
            InventoryUIKit.Anchor(heading.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 40f), new Vector2(0f, 90f));
            screen.emptyText = InventoryUIKit.Text(empty, "Text", 20f, P.Muted(theme), theme, TextAlignmentOptions.Center);
            InventoryUIKit.Anchor(screen.emptyText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(0f, 36f));
            screen.goToSellButton = InventoryUIKit.Button(empty, "Go To Sell", "inventory-v3.buyback.go-to-sell", "Go to Sell", InventoryKitButtonRole.Secondary,
                theme, 260f, 56f, InventoryUIIds.BuybackWindow + ".go-to-sell", 19f);
            InventoryUIKit.Place((RectTransform)screen.goToSellButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f),
                new Vector2(260f, 56f));
            empty.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
