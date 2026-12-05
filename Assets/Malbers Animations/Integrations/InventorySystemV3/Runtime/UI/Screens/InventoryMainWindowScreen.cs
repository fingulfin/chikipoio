using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>The eight item actions of the main inventory window, in display order.</summary>
    public enum InventoryItemActionKind
    {
        Use,
        Equip,
        OffHand,
        Hotbar,
        Split,
        Drop,
        Sell,
        Delete
    }

    /// <summary>
    /// The production UI (v2) main inventory window. <see cref="InventoryV3Controller"/> still drives the grid (selection,
    /// paging, drag, carry, sort); this screen draws the header tabs with live counts, the toolbar, carry weight, wallet,
    /// item details with forge work, and all eight item actions, which stay visible and explain why they are unavailable.
    /// </summary>
    [InventoryDescription("Main inventory window: grid, toolbar, carry, wallet, details and actions")]
    [DefaultExecutionOrder(310)]
    [DisallowMultipleComponent]
    public sealed class InventoryMainWindowScreen : MonoBehaviour, IInventoryThemeScreen
    {
        [SerializeField] private InventoryKitWindow view;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryFeatureShowcaseController features;
        [SerializeField] private InventoryWindowController windowController;
        [SerializeField] private InventoryCurrencyAccount account;
        [SerializeField] private InventoryModificationCatalog modifications;
        [SerializeField] private InventoryInputRouter input;
        [Tooltip("Display-only carry limit in kilograms. Zero shows the total without a limit.")]
        [SerializeField, Min(0f)] private float carryLimit;

        [Header("Views")]
        [SerializeField] private InventoryKitSlot[] slots;
        [SerializeField] private TMP_Text gridLabel;
        [SerializeField] private InventoryKitButton sortButton;
        [SerializeField] private TMP_Text sortValue;
        [SerializeField] private RectTransform carryFill;
        [SerializeField] private TMP_Text carryValue;
        [SerializeField] private RectTransform walletRoot;
        [InventoryShowIf(nameof(walletRoot))]
        [SerializeField] private List<InventoryKitCurrencyChip> walletChips = new List<InventoryKitCurrencyChip>();
        [SerializeField] private InventoryKitDetail detail;
        [SerializeField] private InventoryKitButton[] actions = new InventoryKitButton[8];
        [SerializeField] private TMP_Text reason;
        [SerializeField] private InventorySortDropdownController sort;
        [SerializeField] private InventoryLoadoutScreen loadoutScreen;
        [InventoryShowIf(nameof(loadoutScreen))]
        [SerializeField] private InventoryKitButton loadoutButton;
        [SerializeField] private InventoryControlsScreen controlsScreen;
        [InventoryShowIf(nameof(controlsScreen))]
        [SerializeField] private InventoryKitButton controlsButton;
        [Tooltip("Demo only: opens the feature coverage index. Hide it in a shipping game.")]
        [SerializeField] private InventoryKitButton featuresButton;
        [SerializeField] private RectTransform shortcutsRoot;
        [InventoryShowIf(nameof(shortcutsRoot))]
        [SerializeField] private InventoryKitButton[] shortcuts = new InventoryKitButton[0];
        [Tooltip("A station this close to the player offers its tabs as shortcuts in item details.")]
        [InventoryShowIf(nameof(shortcutsRoot))]
        [SerializeField, Min(0f)] private float stationRange = 4f;

        /// <summary>Station tabs offered as shortcuts, in button order.</summary>
        public static readonly InventoryStationTabs[] ShortcutTabs =
        {
            InventoryStationTabs.Enhance, InventoryStationTabs.Socket, InventoryStationTabs.Enchant,
            InventoryStationTabs.Repair, InventoryStationTabs.Salvage
        };

        private readonly InventoryCraftingStation[] shortcutStations = new InventoryCraftingStation[5];
        private InventoryInstanceStatService statService;

        private readonly string[] reasons = new string[8];
        private readonly InventoryTooltipAction[] actionTooltips = new InventoryTooltipAction[8];
        private readonly List<InventoryTooltipStat> statTooltips = new List<InventoryTooltipStat>();
        private readonly List<InventoryTooltipSocket> socketTooltips = new List<InventoryTooltipSocket>();
        private readonly InventoryTooltipSimple sortTooltip = new InventoryTooltipSimple();
        private bool tooltipsAttached;
        private InventoryActionRunner runner;
        private bool subscribed;

        public InventoryKitWindow View => view;
        public InventoryKitDetail Detail => detail;
        public IReadOnlyList<InventoryKitButton> Actions => actions;
        public string ReasonText => reason != null ? reason.text : string.Empty;
        public float CarryLimit => carryLimit;
        public IReadOnlyList<InventoryKitButton> Shortcuts => shortcuts;

        /// <summary>Wires the header's Loadout button to the loadout screen.</summary>
        public void ConfigureLoadout(InventoryLoadoutScreen screen, InventoryKitButton button)
        {
            loadoutScreen = screen;
            loadoutButton = button;
        }

        public InventoryLoadoutScreen LoadoutScreen => loadoutScreen;
        public InventoryControlsScreen ControlsScreen => controlsScreen;

        /// <summary>Wires the prompt strip's Controls button to the controls screen.</summary>
        public void ConfigureControls(InventoryControlsScreen screen, InventoryKitButton button)
        {
            controlsScreen = screen;
            controlsButton = button;
        }

        /// <summary>Wires the demo-only Features button, which opens the feature coverage index.</summary>
        public void ConfigureFeatureIndex(InventoryKitButton button) => featuresButton = button;

        /// <summary>Wires the station shortcut row. Builders call this.</summary>
        public void ConfigureShortcuts(RectTransform root, InventoryKitButton[] buttons)
        {
            shortcutsRoot = root;
            shortcuts = buttons;
        }

        /// <summary>The reason an action is unavailable for the selected item, or empty when it is available.</summary>
        public string GetReason(InventoryItemActionKind kind) => reasons[(int)kind] ?? string.Empty;

        public void Configure(InventoryKitWindow window, InventoryUITheme uiTheme, InventoryKitSlot[] cells, TMP_Text label,
            InventoryKitButton sortToggle, TMP_Text sortLabel, RectTransform weightFill, TMP_Text weightLabel, RectTransform wallet,
            InventoryKitDetail details, InventoryKitButton[] itemActions, TMP_Text reasonLine)
        {
            view = window;
            theme = uiTheme;
            slots = cells;
            gridLabel = label;
            sortButton = sortToggle;
            sortValue = sortLabel;
            carryFill = weightFill;
            carryValue = weightLabel;
            walletRoot = wallet;
            detail = details;
            actions = itemActions;
            reason = reasonLine;
        }

        public void ConfigureServices(InventoryV3Controller inventoryController, InventoryLoadoutController loadoutController,
            InventoryFeatureShowcaseController showcase, InventoryWindowController window, InventoryCurrencyAccount currencies,
            InventoryModificationCatalog forgeRules, InventoryInputRouter router, InventorySortDropdownController sortDropdown, float limit)
        {
            inventory = inventoryController;
            loadout = loadoutController;
            features = showcase;
            windowController = window;
            account = currencies;
            modifications = forgeRules;
            input = router;
            sort = sortDropdown;
            carryLimit = limit;
        }

        private void Awake()
        {
            // Screens built before damage had a headline put the stat breakdown last, below the fold: bring it up under
            // the chips, and give the details a scrollbar so a long item shows there is more below.
            if (detail != null)
            {
                detail.PlaceBreakdownUnderChips();
                ScrollRect detailScroll = detail.GetComponentInParent<ScrollRect>();
                if (detailScroll != null && detailScroll.verticalScrollbar == null) InventoryUIKit.VerticalScrollbar(detailScroll, theme);
            }
            for (int i = 0; i < actions.Length; i++)
            {
                InventoryItemActionKind kind = (InventoryItemActionKind)i;
                if (actions[i] != null && actions[i].button != null) actions[i].button.onClick.AddListener(() => Run(kind));
            }

            if (slots != null)
                foreach (InventoryKitSlot slot in slots)
                    if (slot != null) slot.modifications = modifications;
            if (loadoutButton != null && loadoutButton.button != null)
                loadoutButton.button.onClick.AddListener(() => { windowController?.ExitItemActions(); loadoutScreen?.Open(); });
            if (featuresButton != null && featuresButton.button != null)
                featuresButton.button.onClick.AddListener(() => { windowController?.ExitItemActions(); features?.OpenFeature(InventoryFeatureIndexScreen.IndexFeatureIndex); });
            if (controlsButton != null && controlsButton.button != null)
                controlsButton.button.onClick.AddListener(() => { windowController?.ExitItemActions(); controlsScreen?.Open(); });
            for (int i = 0; i < shortcuts.Length && i < ShortcutTabs.Length; i++)
            {
                int index = i;
                if (shortcuts[i] != null && shortcuts[i].button != null) shortcuts[i].button.onClick.AddListener(() => OpenStation(index));
            }
        }

        /// <summary>Opens the nearest station for shortcut <paramref name="index"/> on its tab, with the selected item chosen.</summary>
        public bool OpenStation(int index)
        {
            InventorySlotState slot = inventory != null ? inventory.SelectedSlot : null;
            InventoryCraftingStation station = index >= 0 && index < shortcutStations.Length ? shortcutStations[index] : null;
            if (station == null || slot == null || slot.IsEmpty || station.Window == null) return false;
            windowController?.ExitItemActions();
            return station.Window.OpenForItem(station, ShortcutTabs[index], slot.InstanceId);
        }

        private void OnEnable()
        {
            Subscribe();
            AttachTooltips();
            if (view != null && view.promptBar != null)
            {
                view.promptBar.Configure(theme, input);
                view.promptBar.SetEntries(Prompts());
            }
            Refresh();
        }

        private void OnDisable() => Unsubscribe();

        // Mouse and keyboard tooltips: the carry bar, sort, greyed-out actions, and the details panel's enchantment.
        // Sockets, stat rows and wallet chips get theirs as they are drawn.
        private void AttachTooltips()
        {
            if (tooltipsAttached || !Application.isPlaying) return;
            tooltipsAttached = true;
            if (carryFill != null && carryFill.parent != null)
                InventoryTooltipTrigger.Attach(carryFill.parent.gameObject, InventoryTooltipKind.Capacity, () => inventory);
            if (carryValue != null) InventoryTooltipTrigger.Attach(carryValue.gameObject, InventoryTooltipKind.Capacity, () => inventory);
            if (sortButton != null)
                InventoryTooltipTrigger.Attach(sortButton.gameObject, InventoryTooltipKind.Simple, () =>
                {
                    sortTooltip.Title = InventoryLocalization.Get("inventory-v3.tooltip.sort", "Sort");
                    sortTooltip.Value = sort != null ? SortLabel(sort.LastMode) : null;
                    sortTooltip.Body = InventoryLocalization.Get("inventory-v3.tooltip.sort-body", "Choose the order of the items in your bag.");
                    return sortTooltip;
                });
            if (actions != null)
                for (int i = 0; i < actions.Length && i < actionTooltips.Length; i++)
                {
                    if (actions[i] == null) continue;
                    int kind = i;
                    actionTooltips[kind] = new InventoryTooltipAction();
                    InventoryTooltipTrigger.Attach(actions[i].gameObject, InventoryTooltipKind.Action, () => ActionTooltip(kind));
                }
            if (detail != null && detail.enchantmentRow != null)
                InventoryTooltipTrigger.Attach(detail.enchantmentRow, InventoryTooltipKind.Enchantment, () =>
                {
                    InventorySlotState slot = inventory != null ? inventory.SelectedSlot : null;
                    return slot != null && !slot.IsEmpty ? slot : null;
                });
        }

        // Why a greyed-out action can't be used, from the same reason the action check gave.
        private InventoryTooltipAction ActionTooltip(int kind)
        {
            InventoryTooltipAction tooltip = actionTooltips[kind];
            tooltip.Clear();
            string label = actions[kind] != null && actions[kind].label != null ? actions[kind].label.text : string.Empty;
            tooltip.Title = InventoryLocalization.Format("inventory-v3.tooltip.cant", "Can't {0}", label.ToLower(System.Globalization.CultureInfo.CurrentCulture));
            InventorySlotState slot = inventory != null ? inventory.SelectedSlot : null;
            tooltip.Subtitle = slot != null && !slot.IsEmpty ? InventoryItemPresentation.DisplayName(slot, modifications) : null;
            tooltip.Reason = reasons[kind];
            return tooltip;
        }

        private void AttachSocketTooltips()
        {
            if (!Application.isPlaying || detail == null) return;
            for (int i = socketTooltips.Count; i < detail.socketDiamonds.Count; i++)
            {
                var subject = new InventoryTooltipSocket { Index = i };
                socketTooltips.Add(subject);
                InventoryTooltipTrigger.Attach(detail.socketDiamonds[i].gameObject, InventoryTooltipKind.Socket, () =>
                {
                    subject.Slot = inventory != null ? inventory.SelectedSlot : null;
                    return subject.Slot != null && !subject.Slot.IsEmpty ? subject : null;
                });
            }
        }

        private InventoryTooltipStat StatTooltip(int index, InventorySlotState slot, string key)
        {
            while (statTooltips.Count <= index) statTooltips.Add(new InventoryTooltipStat());
            statTooltips[index].Slot = slot;
            statTooltips[index].StatKey = key;
            return statTooltips[index];
        }

        private void Subscribe()
        {
            if (subscribed || inventory == null) return;
            subscribed = true;
            inventory.Refreshed += Refresh;
            inventory.PickChanged += Refresh;
            inventory.ActiveTabChanged += HandleTabChanged;
            if (sort != null) sort.Sorted += HandleSorted;
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed += Refresh;
            if (account != null && account.Ledger != null) account.Ledger.Changed += RefreshWallet;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (inventory != null)
            {
                inventory.Refreshed -= Refresh;
                inventory.PickChanged -= Refresh;
                inventory.ActiveTabChanged -= HandleTabChanged;
            }
            if (sort != null) sort.Sorted -= HandleSorted;
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed -= Refresh;
            if (account != null && account.Ledger != null) account.Ledger.Changed -= RefreshWallet;
        }

        private void HandleTabChanged(InventoryTabCategory _) => Refresh();
        private void HandleSorted(InventorySortMode mode) => RefreshSortLabel(mode);

        /// <summary>Redraws everything except the grid cells, which the inventory controller binds.</summary>
        /// <summary>Takes a new theme. An open screen redraws so its state colours follow at once.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (Application.isPlaying && isActiveAndEnabled) Refresh();
        }

        public void Refresh()
        {
            if (inventory == null || inventory.Container == null || view == null) return;
            InventoryContainer container = inventory.Container;
            InventoryTargetRequest pick = inventory.ActivePick;
            // In pick mode each tab counts what can be chosen in it.
            for (int i = 0; i < 5; i++)
                view.SetTabCount(i, pick != null ? inventory.CountPickTargetsInTab((InventoryTabCategory)i) : inventory.CountStacksInTab((InventoryTabCategory)i));
            view.SelectTab((int)inventory.ActiveTab);
            if (pick != null) ShowPickHeader(pick);
            else
            {
                if (pickShown) LeavePickMode();
                view.SetSubtitle(InventoryLocalization.Format("inventory-v3.window.subtitle", "Field inventory · <color=#{0}>{1} / {2}</color> slots",
                    ColorUtility.ToHtmlStringRGB(P.Text(theme)), container.OccupiedSlotCount, container.Capacity));
            }
            if (gridLabel != null)
                gridLabel.text = InventoryLocalization.Format("inventory-v3.window.grid", "Backpack · {0} · page {1} / {2}",
                    InventoryTabCategoryRules.DisplayName(inventory.ActiveTab), inventory.PageIndex + 1, inventory.PageCount);
            RefreshCarry();
            RefreshWallet();
            RefreshDetail();
            if (pick != null) RefreshPick(pick);
            else RefreshActions();
            if (sort != null) RefreshSortLabel(sort.LastMode);
        }

        // ----- Pick mode ("Choose an item" for a scroll, whetstone, repair kit or gem) -----

        private bool pickShown;
        private string normalTitle;

        private void ShowPickHeader(InventoryTargetRequest pick)
        {
            if (!pickShown)
            {
                pickShown = true;
                normalTitle = view.title != null ? view.title.text : null;
                if (view.promptBar != null) view.promptBar.SetEntries(PickPrompts(pick));
            }
            view.SetTitle(InventoryLocalization.Get("inventory-v3.pick.title", "Choose an item"));
            int left = inventory.Container.GetTotalQuantity(pick.Item.ItemId);
            string from = pick.Source == InventoryUseSource.Hotbar
                ? "  ·  " + InventoryLocalization.Get("inventory-v3.pick.from-hotbar", "from the hotbar")
                : string.Empty;
            view.SetSubtitle(InventoryLocalization.Format("inventory-v3.pick.subtitle", "for <color=#{0}>{1}</color> · {2} left{3}",
                ColorUtility.ToHtmlStringRGB(P.Text(theme)), pick.Item.DisplayName, left, from));
        }

        private void LeavePickMode()
        {
            pickShown = false;
            if (normalTitle != null) view.SetTitle(normalTitle);
            for (int i = 0; i < actions.Length; i++)
                if (actions[i] != null) actions[i].gameObject.SetActive(true);
            if (view.promptBar != null) view.promptBar.SetEntries(Prompts());
        }

        private void RefreshPick(InventoryTargetRequest pick)
        {
            int target = inventory.SelectedIndex;
            bool valid = inventory.IsValidTarget(pick, target, out string why);
            InventorySlotState chosen = inventory.Container.GetSlot(target);

            // WILL CHANGE: each value now → after, where the stat breakdown usually is.
            InventoryKitFacts facts = detail != null ? detail.breakdown : null;
            if (facts != null)
            {
                facts.Begin();
                if (valid)
                {
                    facts.Add(InventoryLocalization.Format("inventory-v3.pick.will-change", "{0} will change", pick.Item.DisplayName), string.Empty, null, true);
                    string gain = "#" + ColorUtility.ToHtmlStringRGB(P.Gain(theme));
                    string loss = "#" + ColorUtility.ToHtmlStringRGB(P.Loss(theme));
                    foreach (InventoryTargetChange change in inventory.PreviewTarget(pick, target))
                        facts.Add(change.Label, change.Lost
                            ? $"<color={loss}><s>{change.Before}</s></color>  →  {change.After}"
                            : $"{change.Before}  →  <color={gain}><b>{change.After}</b></color>");
                }
                facts.End();
                facts.gameObject.SetActive(facts.Count > 0);
                // The change list is what matters here, and it sits just under the chips: keep the details at the top.
                ScrollRect detailScroll = detail.GetComponentInParent<ScrollRect>();
                if (detailScroll != null)
                {
                    Canvas.ForceUpdateCanvases();
                    detailScroll.verticalNormalizedPosition = 1f;
                }
            }

            // Two buttons: the verb on the chosen item (gold), and Cancel. The other actions step aside.
            string itemName = chosen != null && !chosen.IsEmpty ? chosen.Definition.DisplayName : string.Empty;
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null) continue;
                bool shown = i == (int)InventoryItemActionKind.Use || i == (int)InventoryItemActionKind.Equip;
                actions[i].gameObject.SetActive(shown);
            }
            InventoryKitButton confirm = actions[(int)InventoryItemActionKind.Use];
            if (confirm != null)
            {
                confirm.SetLabel(inventory.PickArmed
                    ? InventoryLocalization.Get("inventory-v3.pick.confirm-replace", "Confirm: replace it")
                    : (pick.Action.Verb + " " + itemName).Trim());
                confirm.button.interactable = valid;
                confirm.ApplyRole(inventory.PickArmed ? InventoryKitButtonRole.Destructive : InventoryKitButtonRole.Primary);
            }
            InventoryKitButton cancel = actions[(int)InventoryItemActionKind.Equip];
            if (cancel != null)
            {
                cancel.SetLabel(InventoryLocalization.Get("inventory-v3.pick.cancel", "Cancel"));
                cancel.button.interactable = true;
                cancel.ApplyRole(InventoryKitButtonRole.Secondary);
            }

            if (reason == null) return;
            // The pointer over a faded item says why it can't be chosen.
            int hovered = inventory.HoveredSlotIndex;
            string lossHex = ColorUtility.ToHtmlStringRGB(P.Loss(theme));
            if (hovered >= 0 && hovered != target && !inventory.IsValidTarget(pick, hovered, out string hoverWhy))
            {
                InventorySlotState over = inventory.Container.GetSlot(hovered);
                reason.text = InventoryLocalization.Format("inventory-v3.pick.cant", "<color=#{0}>{1}: {2}</color>", lossHex,
                    over != null && !over.IsEmpty ? over.Definition.DisplayName : string.Empty, hoverWhy);
                return;
            }
            int left = inventory.Container.GetTotalQuantity(pick.Item.ItemId);
            string question = valid && inventory.PickArmed ? inventory.TargetConfirmation(pick, target) : null;
            reason.text = !valid
                ? InventoryLocalization.Format("inventory-v3.pick.cant", "<color=#{0}>{1}: {2}</color>", lossHex, itemName, why)
                : question != null
                    ? InventoryLocalization.Format("inventory-v3.pick.confirm-question", "<color=#{0}>{1}</color> Press again to confirm.", lossHex, question)
                    : InventoryLocalization.Format("inventory-v3.pick.uses", "Uses 1 {0} ({1} → {2} left). {3}", pick.Item.DisplayName, left, left - 1,
                        pick.Source == InventoryUseSource.Hotbar
                            ? InventoryLocalization.Get("inventory-v3.pick.cancel-game", "Cancel goes back to the game.")
                            : InventoryLocalization.Get("inventory-v3.pick.cancel-keeps", "Cancel keeps it."));
        }

        private IEnumerable<InventoryPromptEntry> PickPrompts(InventoryTargetRequest pick)
        {
            yield return new InventoryPromptEntry("pick", pick.Action.Verb, "Enter", "A", InventoryPromptGlyphStyle.FaceSouth)
                .WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("cancel", InventoryLocalization.Get("inventory-v3.pick.cancel", "Cancel"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.tabs", "Tabs"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("pages", InventoryLocalization.Get("inventory-v3.prompt.pages", "Pages"), "[ ]", "LT RT",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
        }

        private void RefreshCarry()
        {
            float weight = inventory.CarryWeight;
            if (carryValue != null)
                carryValue.text = carryLimit > 0f
                    ? $"<b>{weight:0.0}</b> / {carryLimit:0.0} kg"
                    : $"<b>{weight:0.0}</b> kg";
            if (carryFill != null)
            {
                float fill = carryLimit > 0f ? Mathf.Clamp01(weight / carryLimit) : 0f;
                carryFill.anchorMax = new Vector2(fill, 1f);
                // Green while comfortable, warning from 90% of the limit, loss over it.
                InventoryUIKit.SetColor(carryFill.GetComponent<Image>(), carryLimit > 0f && weight > carryLimit ? P.Loss(theme)
                    : carryLimit > 0f && weight >= carryLimit * 0.9f ? P.Kind(theme, InventoryNotificationKind.Warning) : P.Gain(theme));
            }
        }

        private void RefreshWallet()
        {
            if (walletRoot == null || account == null || account.Ledger == null) return;
            int index = 0;
            foreach (InventoryCurrencyDefinition currency in account.Currencies)
            {
                if (currency == null) continue;
                while (walletChips.Count <= index)
                {
                    InventoryKitCurrencyChip chip = InventoryUIKit.CurrencyChip(walletRoot, theme, 20f);
                    walletChips.Add(chip);
                    var tooltip = new InventoryTooltipSimple();
                    int chipIndex = walletChips.Count - 1;
                    if (Application.isPlaying)
                        InventoryTooltipTrigger.Attach(chip.gameObject, InventoryTooltipKind.Simple, () => WalletTooltip(chipIndex, tooltip));
                }
                walletChips[index].gameObject.SetActive(true);
                walletChips[index].Bind(currency, account.Ledger.GetBalance(currency.CurrencyId));
                index++;
            }
            for (int i = index; i < walletChips.Count; i++) walletChips[i].gameObject.SetActive(false);
        }

        private InventoryTooltipSimple WalletTooltip(int chipIndex, InventoryTooltipSimple tooltip)
        {
            if (account == null || account.Ledger == null) return null;
            int index = 0;
            foreach (InventoryCurrencyDefinition currency in account.Currencies)
            {
                if (currency == null) continue;
                if (index++ != chipIndex) continue;
                tooltip.Title = currency.DisplayName;
                tooltip.Value = account.Ledger.GetBalance(currency.CurrencyId).ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
                tooltip.Body = currency.MaximumBalance > 0
                    ? InventoryLocalization.Format("inventory-v3.tooltip.max-balance", "You can carry up to {0}.",
                        currency.MaximumBalance.ToString("N0", System.Globalization.CultureInfo.CurrentCulture))
                    : null;
                return tooltip;
            }
            return null;
        }

        private void RefreshSortLabel(InventorySortMode mode)
        {
            if (sortValue != null) sortValue.text = SortLabel(mode);
        }

        /// <summary>The player-facing name of a sort mode.</summary>
        public static string SortLabel(InventorySortMode mode)
        {
            switch (mode)
            {
                case InventorySortMode.NameAscending: return InventoryLocalization.Get("inventory-v3.sort.name", "Name A–Z");
                case InventorySortMode.NameDescending: return InventoryLocalization.Get("inventory-v3.sort.name-descending", "Name Z–A");
                case InventorySortMode.CategoryThenName: return InventoryLocalization.Get("inventory-v3.sort.category", "Category");
                case InventorySortMode.ItemType: return InventoryLocalization.Get("inventory-v3.sort.type", "Item type");
                case InventorySortMode.RarityDescending: return InventoryLocalization.Get("inventory-v3.sort.rarity", "Rarity, highest first");
                case InventorySortMode.QuantityDescending: return InventoryLocalization.Get("inventory-v3.sort.quantity", "Quantity");
                case InventorySortMode.WeightDescending: return InventoryLocalization.Get("inventory-v3.sort.weight", "Weight");
                case InventorySortMode.NewestFirst: return InventoryLocalization.Get("inventory-v3.sort.newest", "Newest");
                default: return InventoryLocalization.Get("inventory-v3.sort.manual", "Manual");
            }
        }

        private string detailInstance;
        private InventoryItemDefinition detailItem;

        private void RefreshDetail()
        {
            if (detail == null) return;
            InventorySlotState slot = inventory.SelectedSlot;
            if (slot == null || slot.IsEmpty)
            {
                bool tabEmpty = inventory.CountStacksInTab(inventory.ActiveTab) == 0;
                detail.ShowEmpty(InventoryLocalization.Get("inventory-v3.details.select-item", "Select an item"),
                    tabEmpty
                        ? InventoryLocalization.Get("inventory-v3.details.empty-tab", "This category is empty.")
                        : InventoryLocalization.Get("inventory-v3.details.empty-description", "Choose an occupied slot to inspect its item."));
                return;
            }

            InventoryItemDefinition item = slot.Definition;
            if (slot.InstanceId != detailInstance || item != detailItem)
            {
                // A new item reads from the top.
                detailInstance = slot.InstanceId;
                detailItem = item;
                ScrollRect detailScroll = detail.GetComponentInParent<ScrollRect>();
                if (detailScroll != null && detailScroll.content != null)
                    detailScroll.content.anchoredPosition = new Vector2(detailScroll.content.anchoredPosition.x, 0f);
            }
            bool equipped = IsEquipped(slot);
            string slotName = equipped ? EquippedSlotName(slot) : null;
            string meta = CategoryName(item) + "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(P.Rarity(theme, item.Rarity)) + ">" +
                          RarityName(item.Rarity) + "</color>";
            string mark = equipped
                ? InventoryLocalization.Get("inventory-v3.details.equipped", "Equipped") + (string.IsNullOrEmpty(slotName) ? string.Empty : " · " + slotName)
                : item.IsEquippable ? InventoryLocalization.Get("inventory-v3.details.not-equipped", "Not equipped") : null;
            detail.ShowItem(item, InventoryItemPresentation.DisplayName(slot, modifications), meta, mark, equipped);
            // The item's status effects (what hits apply, what it grants and resists) under its description.
            string effects = string.Join("\n", item.StatusEffectLines);
            if (effects.Length > 0 && detail.description != null)
                detail.description.text += "\n<size=85%><color=#" + ColorUtility.ToHtmlStringRGB(P.Info(theme)) + ">" + effects + "</color></size>";
            // What a ranged weapon fires, and which weapons an ammo item fits.
            string ammoLine = AmmoLine(item);
            if (!string.IsNullOrEmpty(ammoLine) && detail.description != null)
                detail.description.text += "\n<size=85%><color=#" + ColorUtility.ToHtmlStringRGB(P.Accent(theme)) + ">" + ammoLine + "</color></size>";

            detail.BeginChips();
            detail.AddChip(InventoryLocalization.Get("inventory-v3.details.quantity", item.Stackable ? "Quantity" : "Stack"),
                item.Stackable ? slot.Quantity.ToString() : "1 / 1");
            detail.AddChip(InventoryLocalization.Get("inventory-v3.details.weight", "Weight"), $"{item.Weight * slot.Quantity:0.##} kg");
            if (item.UsesDurability)
                detail.AddChip(InventoryLocalization.Get("inventory-v3.details.durability", "Durability"), $"{slot.Durability} / {item.MaxDurability}");
            int hotbar = loadout != null && loadout.Hotbar != null ? loadout.Hotbar.FindAssignment(item.ItemId) : -1;
            if (hotbar >= 0) detail.AddChip(InventoryLocalization.Get("inventory-v3.details.hotbar", "Hotbar"), (hotbar + 1).ToString());
            detail.EndChips();

            float percent = item.UsesDurability ? slot.Durability / (float)item.MaxDurability : 1f;
            detail.SetDurability(slot.Durability, item.MaxDurability, item.UsesDurability
                ? Mathf.RoundToInt(percent * 100f) + "%" + (percent <= 0.25f ? " · " + InventoryLocalization.Get("inventory-v3.details.repair-soon", "repair soon") : string.Empty)
                : string.Empty);

            InventoryItemModifications mods = InventoryItemModifications.OrNone(slot.Modifications);
            InventoryKitSlotData cell = InventoryKitSlotData.From(slot, equipped, theme, modifications);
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
            string enchantText = null;
            if (mods.HasEnchantment)
            {
                string name = modifications != null ? modifications.GetDisplayName(mods.EnchantmentId) : mods.EnchantmentId;
                enchantText = "<color=#" + ColorUtility.ToHtmlStringRGB(P.Enchant(theme)) + ">" + name + "</color>" +
                              (mods.EnchantmentUsesRemaining > 0 ? "  " + mods.EnchantmentUsesRemaining + " " +
                                  InventoryLocalization.Get("inventory-v3.details.uses", "uses") : string.Empty);
                string effect = modifications != null ? modifications.GetEnchantment(mods.EnchantmentId)?.EffectSummary : null;
                if (!string.IsNullOrEmpty(effect))
                    enchantText += "  <size=80%><color=#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme)) + ">" + effect + "</color></size>";
            }
            detail.SetModifications(mods.EnhancementLevel, item.MaxEnhancementLevel, socketText, enchantText, cell.sockets);
            AttachSocketTooltips();
            RefreshBreakdown(slot, equipped);
            RefreshShortcuts(slot);
            detail.SetLock(InventoryKitSlotData.IsProtected(item)
                ? InventoryLocalization.Get("inventory-v3.details.protected", "Protected. It can’t be dropped, sold or deleted.")
                : null);
        }

        private void RefreshBreakdown(InventorySlotState slot, bool equipped)
        {
            InventoryKitFacts facts = detail.breakdown;
            if (facts == null) return;
            statService ??= new InventoryInstanceStatService(modifications);
            InventoryStatBreakdown parts = statService.Breakdown(slot.Definition, slot.Durability, slot.Modifications);
            InventoryStatTotals total = parts.Total;
            facts.Begin();
            string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
            // A weapon's own damage (its Super Item's Attack) is part of its Damage row, even with no inventory bonus.
            bool broken = InventoryInstanceStatService.IsBroken(slot.Definition, slot.Durability);
            float own = !broken && InventoryWeaponDamage.TryGetBaseDamage(slot.Definition, out float weaponDamage) ? weaponDamage : 0f;
            int statRow = 0;

            // With something equipped in the same slot, the comparison replaces the plain stat rows: one Damage row
            // ("10 → 35 +25"), not two. Both sides count the weapon's own damage, like the plain row does.
            // A pair compares against everything it would take off, added together (both single boots).
            List<InventorySlotState> replaced = equipped || inventory == null ? null
                : InventoryItemComparison.EquippedReplacedBy(loadout, inventory.Container, slot.Definition, slot.InstanceId);
            if (replaced != null && replaced.Count > 0)
            {
                facts.Add(InventoryLocalization.Format("inventory-v3.stats.compare", "Compared with {0}",
                    InventoryItemComparison.ReplacedName(replaced, modifications, loadout != null ? loadout.EquipmentProfile : null)), string.Empty, null, true);
                foreach (InventoryItemComparison.Line line in InventoryItemComparison.Compare(total, slot.Definition, slot.Durability,
                             replaced, statService))
                {
                    facts.Add(line.Name, InventoryItemComparison.Format(line, theme));
                    if (Application.isPlaying) facts.SetTooltip(InventoryTooltipKind.Stat, StatTooltip(statRow++, slot, line.Key));
                }
                string bare = InventoryItemComparison.BareSideNote(loadout, slot.Definition, replaced);
                if (bare != null) facts.Add(bare, string.Empty, P.Accent(theme));
                facts.End();
                facts.gameObject.SetActive(facts.Count > 0);
                return;
            }

            var keys = new List<string>(StatKeys(total));
            if (own > 0f && !keys.Contains(DamageKey)) keys.Insert(0, DamageKey);
            foreach (string stat in keys)
            {
                var sources = new List<string>();
                bool damage = stat == DamageKey && own > 0f;
                if (damage) sources.Add(Number(own) + " " + InventoryLocalization.Get("inventory-v3.stats.weapon", "weapon"));
                AddSource(sources, Value(parts.Base, stat), InventoryLocalization.Get("inventory-v3.stats.base", "base"), !damage);
                AddSource(sources, Value(parts.Enhancement, stat), InventoryLocalization.Get("inventory-v3.stats.enhancement", "enhancement"), false);
                AddSource(sources, Value(parts.Sockets, stat), InventoryLocalization.Get("inventory-v3.stats.sockets", "gems and runes"), false);
                AddSource(sources, Value(parts.Enchantment, stat), InventoryLocalization.Get("inventory-v3.stats.enchantment", "enchantment"), false);
                string sourceText = sources.Count > 1 ? "  <size=80%><color=" + muted + ">" + string.Join(" · ", sources) + "</color></size>" : string.Empty;
                facts.Add(StatName(stat), Number(Value(total, stat) + (damage ? own : 0f)) + sourceText);
                if (Application.isPlaying) facts.SetTooltip(InventoryTooltipKind.Stat, StatTooltip(statRow++, slot, stat));
            }

            facts.End();
            facts.gameObject.SetActive(facts.Count > 0);
        }

        private void RefreshShortcuts(InventorySlotState slot)
        {
            if (shortcutsRoot == null) return;
            if (runner == null && inventory != null) runner = inventory.GetComponent<InventoryActionRunner>();
            GameObject actor = runner != null ? runner.Actor : null;
            bool any = false;
            for (int i = 0; i < shortcuts.Length && i < ShortcutTabs.Length; i++)
            {
                InventoryCraftingStation station = actor != null
                    ? InventoryCraftingStation.FindNearest(actor.transform.position, ShortcutTabs[i], stationRange)
                    : null;
                shortcutStations[i] = station;
                if (shortcuts[i] == null) continue;
                shortcuts[i].gameObject.SetActive(station != null);
                shortcuts[i].Interactable = station != null && Eligible(slot, ShortcutTabs[i]);
                any |= station != null;
            }
            shortcutsRoot.gameObject.SetActive(any);
        }

        private static bool Eligible(InventorySlotState slot, InventoryStationTabs tab)
        {
            InventoryItemDefinition item = slot.Definition;
            switch (tab)
            {
                case InventoryStationTabs.Enhance: return item.CanEnhance;
                case InventoryStationTabs.Socket: return item.SocketCount > 0 || item.RuneSlotCount > 0;
                case InventoryStationTabs.Enchant: return item.CanEnchant;
                case InventoryStationTabs.Repair: return item.UsesDurability && slot.Durability < item.MaxDurability;
                case InventoryStationTabs.Salvage: return item.Salvageable;
                default: return false;
            }
        }

        private const string DamageKey = "combat:Damage";

        // "Fires Arrows · Hunting Arrows (24)" on a ranged weapon; "Arrow · fits Hunter Bow · Nocked" on ammo.
        private string AmmoLine(InventoryItemDefinition item)
        {
            InventoryAmmoSelection ammo = loadout != null ? loadout.Ammo : null;
            if (item.IsRangedWeapon)
            {
                InventoryItemDefinition active = ammo?.GetActive(item.FiresAmmo);
                return active != null
                    ? InventoryLocalization.Format("inventory-v3.details.fires", "Fires {0} · {1} ({2})", item.FiresAmmo.PluralName,
                        active.DisplayName, inventory.Container.GetTotalQuantity(active.ItemId))
                    : InventoryLocalization.Format("inventory-v3.details.fires-none", "Fires {0} · none in your bag", item.FiresAmmo.PluralName);
            }
            if (!item.IsAmmo) return null;
            var fits = new List<string>();
            for (int i = 0; i < inventory.Container.Capacity; i++)
            {
                InventorySlotState other = inventory.Container.GetSlot(i);
                if (other != null && !other.IsEmpty && other.Definition.FiresAmmo == item.AmmoType && !fits.Contains(other.Definition.DisplayName))
                    fits.Add(other.Definition.DisplayName);
            }
            string line = fits.Count > 0
                ? InventoryLocalization.Format("inventory-v3.details.fits", "{0} · fits {1}", item.AmmoType.DisplayName, string.Join(", ", fits))
                : InventoryLocalization.Format("inventory-v3.details.fits-none", "{0} · nothing you carry fires it", item.AmmoType.DisplayName);
            if (ammo != null && ammo.IsActive(item)) line += " · " + InventoryLocalization.Get("inventory-v3.details.nocked", "Nocked");
            return line;
        }

        private static IEnumerable<string> StatKeys(InventoryStatTotals totals)
        {
            foreach (KeyValuePair<string, float> pair in totals.Stats) if (!Mathf.Approximately(pair.Value, 0f)) yield return pair.Key;
            foreach (KeyValuePair<InventoryCombatModifier, float> pair in totals.Combat)
                if (!Mathf.Approximately(pair.Value, 0f)) yield return "combat:" + pair.Key;
        }

        private static float Value(InventoryStatTotals totals, string key) =>
            key.StartsWith("combat:") && System.Enum.TryParse(key.Substring(7), out InventoryCombatModifier modifier)
                ? totals.GetCombat(modifier)
                : totals.GetStat(key);

        private static string StatName(string key)
        {
            string id = key.StartsWith("combat:") ? key.Substring(7) : key;
            return InventoryLocalization.Get("inventory-v3.stat." + id.ToLowerInvariant(),
                System.Text.RegularExpressions.Regex.Replace(id, "(\\B[A-Z])", " $1"));
        }

        private static void AddSource(List<string> sources, float value, string label, bool always)
        {
            if (!always && Mathf.Approximately(value, 0f)) return;
            sources.Add((always ? string.Empty : "+") + Number(value) + " " + label);
        }

        private static string Number(float value) => value.ToString("0.##");

        private void RefreshActions()
        {
            InventorySlotState slot = inventory.SelectedSlot;
            InventoryItemDefinition item = slot != null && !slot.IsEmpty ? slot.Definition : null;
            bool equipped = item != null && IsEquipped(slot);
            bool nock = IsNockable(item);
            Evaluate(InventoryItemActionKind.Use, item == null ? "empty" : nock ? (loadout.Ammo.IsActive(item) ? "nocked" : null) : item.Usable ? null : "use",
                nock ? "already nocked" : "no use action");
            if (item != null && item.Usable && !nock) Precondition(InventoryItemActionKind.Use, InventoryItemActionPhase.Use, item, slot);
            InventoryKitButton use = actions[(int)InventoryItemActionKind.Use];
            if (use != null)
                use.SetLabel(nock
                    ? InventoryLocalization.Get("inventory-v3.action.nock", "Nock")
                    : InventoryLocalization.Get("inventory-v3.action.use", "Use"));
            Evaluate(InventoryItemActionKind.Equip, item == null ? "empty" : item.IsEquippable ? null : "equip", "not equippable");
            if (item != null && item.IsEquippable && !equipped) Precondition(InventoryItemActionKind.Equip, InventoryItemActionPhase.Equip, item, slot);
            bool offHand = loadout != null && loadout.CanEquipSelectedToOffHand();
            Evaluate(InventoryItemActionKind.OffHand, item == null ? "empty" : offHand ? null : "off-hand",
                item != null && item.IsEquippable ? "can’t go in the off hand" : "weapons only");
            Evaluate(InventoryItemActionKind.Hotbar, item == null ? "empty" : item.CanUseOnHotbar ? null : "hotbar", "not hotbar-eligible");
            Evaluate(InventoryItemActionKind.Split, item == null ? "empty" : slot.Quantity > 1 ? null : "split",
                item != null && item.Stackable ? "needs 2 or more" : "not stackable");
            Evaluate(InventoryItemActionKind.Drop, item == null ? "empty" : item.Droppable ? null : "drop", "can’t be dropped");
            Evaluate(InventoryItemActionKind.Sell, item == null ? "empty" : !item.Sellable ? "sell" : equipped ? "sell-equipped" : null,
                item != null && item.Sellable ? "unequip first" : "can’t be sold");
            Evaluate(InventoryItemActionKind.Delete, item == null ? "empty" : item.Discardable ? null : "delete", "can’t be deleted");

            InventoryKitButton equip = actions[(int)InventoryItemActionKind.Equip];
            if (equip != null)
                equip.SetLabel(equipped
                    ? InventoryLocalization.Get("inventory-v3.action.unequip", "Unequip")
                    : InventoryLocalization.Get("inventory-v3.action.equip", "Equip"));

            // One gold primary: Use when available, else Equip or Unequip when available, else none.
            int primary = string.IsNullOrEmpty(reasons[(int)InventoryItemActionKind.Use]) ? (int)InventoryItemActionKind.Use
                : string.IsNullOrEmpty(reasons[(int)InventoryItemActionKind.Equip]) ? (int)InventoryItemActionKind.Equip : -1;
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null) continue;
                InventoryKitButtonRole role = i == (int)InventoryItemActionKind.Delete ? InventoryKitButtonRole.Destructive
                    : i == primary ? InventoryKitButtonRole.Primary : InventoryKitButtonRole.Secondary;
                actions[i].button.interactable = string.IsNullOrEmpty(reasons[i]);
                actions[i].ApplyRole(role);
            }

            if (reason == null) return;
            if (item == null)
            {
                reason.text = string.Empty;
                return;
            }
            var parts = new List<string>();
            for (int i = 0; i < actions.Length; i++)
                if (!string.IsNullOrEmpty(reasons[i]) && actions[i] != null)
                    parts.Add("<b>" + actions[i].label.text + "</b> " + reasons[i]);
            reason.text = parts.Count == 0
                ? InventoryLocalization.Get("inventory-v3.action.reason.none", "All actions available.")
                : InventoryLocalization.Get("inventory-v3.action.reason.prefix", "Unavailable:") + " " + string.Join("  ·  ", parts);
        }

        // Item actions (for example a Malbers equip reaction) can refuse; their own reason is shown.
        private void Precondition(InventoryItemActionKind kind, InventoryItemActionPhase phase, InventoryItemDefinition item, InventorySlotState slot)
        {
            if (runner == null && inventory != null) runner = inventory.GetComponent<InventoryActionRunner>();
            if (runner == null) return;
            if (!runner.TryCanExecute(phase, item, slot, inventory.Container, inventory.SelectedIndex, out string refusal))
                reasons[(int)kind] = string.IsNullOrEmpty(refusal)
                    ? InventoryLocalization.Get("inventory-v3.action.reason.refused", "not possible right now")
                    : refusal.TrimEnd('.');
        }

        // A null key means available. Otherwise the reason is localised under inventory-v3.action.reason.<key>.
        private void Evaluate(InventoryItemActionKind kind, string key, string fallback)
        {
            reasons[(int)kind] = key == null ? null
                : key == "empty" ? InventoryLocalization.Get("inventory-v3.action.reason.empty", "no item selected")
                : InventoryLocalization.Get("inventory-v3.action.reason." + key, fallback);
        }

        /// <summary>Runs an item action on the selected item, as the matching button does.</summary>
        public void Run(InventoryItemActionKind kind)
        {
            // Pick mode: the first button confirms the chosen item, the second cancels.
            if (inventory != null && inventory.ActivePick != null)
            {
                if (kind == InventoryItemActionKind.Use) inventory.ConfirmPick();
                else if (kind == InventoryItemActionKind.Equip) inventory.CancelPick();
                return;
            }
            if (inventory == null || !string.IsNullOrEmpty(reasons[(int)kind])) return;
            windowController?.ExitItemActions();
            InventorySlotState slot = inventory.SelectedSlot;
            switch (kind)
            {
                case InventoryItemActionKind.Use:
                    if (IsNockable(slot?.Definition)) loadout.Ammo.SetActive(slot.Definition);
                    else inventory.UseSelectedItem();
                    break;
                case InventoryItemActionKind.Equip:
                    if (slot != null && IsEquipped(slot)) loadout?.TryUnequipSelectedItem();
                    else loadout?.TryEquipSelectedItem();
                    break;
                case InventoryItemActionKind.OffHand: loadout?.TryEquipSelectedToOffHand(); break;
                case InventoryItemActionKind.Hotbar: loadout?.TryAssignSelectedToHotbar(); break;
                case InventoryItemActionKind.Split: features?.OpenFeature(2); break;
                case InventoryItemActionKind.Drop: inventory.DropSelectedItem(); break;
                case InventoryItemActionKind.Sell: features?.OpenFeature(12); break;
                case InventoryItemActionKind.Delete: inventory.DeleteSelectedItem(); break;
            }
            Refresh();
        }

        // Ammo is "used" by choosing it for its weapon (Nock). It has no use actions of its own.
        private bool IsNockable(InventoryItemDefinition item) => item != null && item.IsAmmo && !item.Usable && loadout != null && loadout.Ammo != null;

        private bool IsEquipped(InventorySlotState slot)
        {
            if (slot == null || slot.IsEmpty || loadout == null || loadout.Equipment == null || !slot.Definition.IsEquippable) return false;
            return !string.IsNullOrEmpty(slot.InstanceId)
                ? loadout.Equipment.IsInstanceEquipped(slot.InstanceId)
                : loadout.Equipment.IsEquipped(slot.Definition.ItemId);
        }

        private string EquippedSlotName(InventorySlotState slot)
        {
            if (loadout == null || loadout.Equipment == null || string.IsNullOrEmpty(slot.InstanceId)) return null;
            if (!loadout.Equipment.TryGetSlotForInstance(slot.InstanceId, out string slotId)) return null;
            // A pair names everything it covers: "Both feet", or "Cape + Head".
            return InventoryEquipmentCoverage.Describe(loadout.Equipment.GetSlotsTaken(slotId), loadout.EquipmentProfile);
        }

        private static string CategoryName(InventoryItemDefinition item) =>
            InventoryLocalization.Get("inventory-v3.category." + item.Category.ToString().ToLowerInvariant(),
                System.Text.RegularExpressions.Regex.Replace(item.Category.ToString(), "(\\B[A-Z])", " $1"));

        private static string RarityName(InventoryItemRarity rarity) =>
            InventoryLocalization.Get("inventory-v3.rarity." + rarity.ToString().ToLowerInvariant(), rarity.ToString());

        private IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("select", InventoryLocalization.Get("inventory-v3.prompt.select-carry", "Select / carry"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("actions", InventoryLocalization.Get("inventory-v3.prompt.actions", "Actions"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("transfer", InventoryLocalization.Get("inventory-v3.prompt.transfer", "Quick transfer"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("tabs", InventoryLocalization.Get("inventory-v3.prompt.categories", "Categories"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("pages", InventoryLocalization.Get("inventory-v3.prompt.pages", "Pages"), "[ ]", "LT RT",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            yield return new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.prompt.close", "Close"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }
    }
}
