using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) loadout screen, layered over the inventory window: fourteen primary equipment slots around a
    /// figure (every profile slot under Show all), the selected slot's item, summary facts, durability lowest first, and
    /// Change item, Unequip, and Swap hands. A pair (boots, gloves) shows on every card it covers, with a link mark,
    /// and counts once in the summary.
    /// </summary>
    [InventoryDescription("Equipment layer: slot cards, figure, details and item picker", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryLoadoutScreen : MonoBehaviour, IInventoryWindowLayer, IInventoryThemeScreen
    {
        /// <summary>Slots placed around the figure: the left column, then the right column, top to bottom.</summary>
        public static readonly string[] PrimarySlots =
        {
            "head", "neck", "left-shoulder", "off-hand", "left-hand", "groin", "left-foot",
            "cape", "chest", "right-shoulder", "main-hand", "right-hand", "accessory", "right-foot"
        };

        private static int RowsPerColumn => PrimarySlots.Length / 2;

        public const float CardWidth = 300f;
        public const float CardHeight = 68f;

        [SerializeField] private InventoryKitWindow window;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryUIFocusController focus;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryModificationCatalog modifications;
        [SerializeField] private RectTransform cardsRoot;
        [SerializeField] private RectTransform figure;
        [SerializeField] private TMP_Text moreLine;
        [SerializeField] private InventoryKitButton showAllButton;
        [SerializeField] private InventoryKitDetail detail;
        [SerializeField] private InventoryKitFacts summary;
        [SerializeField] private InventoryKitFacts durability;
        [SerializeField] private TMP_Text warning;
        [SerializeField] private InventoryKitButton changeButton;
        [SerializeField] private InventoryKitButton unequipButton;
        [SerializeField] private InventoryKitButton swapButton;
        [SerializeField] private InventoryKitModal picker;
        [InventoryShowIf(nameof(picker))]
        [SerializeField] private RectTransform pickerList;

        private readonly List<InventoryKitRow> cards = new List<InventoryKitRow>();
        private readonly List<Image> cardMarks = new List<Image>();
        private readonly List<Image> cardLinks = new List<Image>();
        private readonly List<Image> cardPartners = new List<Image>();
        private readonly List<InventoryEquipmentSlotDefinition> slots = new List<InventoryEquipmentSlotDefinition>();
        private readonly List<InventoryKitRow> pickerRows = new List<InventoryKitRow>();
        private readonly List<string> pickerInstances = new List<string>();
        private InventoryInstanceStatService stats;
        private readonly InventoryTooltipAction swapTooltip = new InventoryTooltipAction();
        private int selected;
        private bool showAll;
        private bool built;

        public bool IsOpen => gameObject.activeSelf;
        public bool ShowingAll => showAll;
        public bool PickerOpen => picker != null && picker.IsOpen;
        public InventoryKitWindow Window => window;
        public InventoryEquipmentSlotDefinition SelectedSlot => selected >= 0 && selected < slots.Count ? slots[selected] : null;
        public IReadOnlyList<InventoryKitRow> Cards => cards;
        /// <summary>The slot each card shows, in the same order as <see cref="Cards"/>.</summary>
        public IReadOnlyList<InventoryEquipmentSlotDefinition> CardSlots => slots;
        /// <summary>True when card <paramref name="index"/> shows the link mark of a pair.</summary>
        public bool CardShowsLink(int index) => index >= 0 && index < cardLinks.Count && cardLinks[index].enabled;
        /// <summary>True when card <paramref name="index"/> is outlined as the other side of the selected pair.</summary>
        public bool CardIsPartner(int index) => index >= 0 && index < cardPartners.Count && cardPartners[index].enabled;
        /// <summary>The picker rows' text as shown (title, subtitle), for checks and tests.</summary>
        public IEnumerable<(string Title, string Subtitle)> PickerRowTexts =>
            pickerRows.Where(row => row.gameObject.activeSelf).Select(row => (row.title != null ? row.title.text : string.Empty,
                row.subtitle != null ? row.subtitle.text : string.Empty));
        public InventoryKitFacts Durability => durability;
        public InventoryKitDetail Detail => detail;

        public void Configure(InventoryKitWindow shell, InventoryUITheme uiTheme, RectTransform cardArea, RectTransform figureArea,
            TMP_Text more, InventoryKitButton showAll, InventoryKitDetail details, InventoryKitFacts summaryFacts,
            InventoryKitFacts durabilityFacts, TMP_Text lowWarning, InventoryKitButton change, InventoryKitButton unequip,
            InventoryKitButton swap, InventoryKitModal pickerModal, RectTransform pickerRowsRoot)
        {
            window = shell;
            theme = uiTheme;
            cardsRoot = cardArea;
            figure = figureArea;
            moreLine = more;
            showAllButton = showAll;
            detail = details;
            summary = summaryFacts;
            durability = durabilityFacts;
            warning = lowWarning;
            changeButton = change;
            unequipButton = unequip;
            swapButton = swap;
            picker = pickerModal;
            pickerList = pickerRowsRoot;
        }

        public void ConfigureServices(InventoryLoadoutController loadoutController, InventoryV3Controller inventoryController,
            InventoryUIFocusController focusController, InventoryInputRouter router, InventoryModificationCatalog forgeRules)
        {
            loadout = loadoutController;
            inventory = inventoryController;
            focus = focusController;
            input = router;
            modifications = forgeRules;
        }

        private void Awake()
        {
            if (window != null)
            {
                if (window.closeButton != null) window.closeButton.button.onClick.AddListener(Close);
                if (window.tabs.Count > 0) window.tabs[0].button.onClick.AddListener(Close);
            }
            if (showAllButton != null) showAllButton.button.onClick.AddListener(ToggleShowAll);
            if (changeButton != null) changeButton.button.onClick.AddListener(OpenPicker);
            if (unequipButton != null) unequipButton.button.onClick.AddListener(() => UnequipSelected());
            if (swapButton != null)
            {
                swapButton.button.onClick.AddListener(() => SwapHands());
                // A greyed-out Swap hands says why.
                InventoryTooltipTrigger.Attach(swapButton.gameObject, InventoryTooltipKind.Action, () =>
                {
                    swapTooltip.Clear();
                    swapTooltip.Title = InventoryLocalization.Get("inventory-v3.tooltip.cant-swap", "Can't swap hands");
                    if (loadout != null && !loadout.CanSwapHands(out string why)) swapTooltip.Reason = why;
                    return swapTooltip;
                });
            }
            if (picker != null) picker.cancel.button.onClick.AddListener(ClosePicker);
        }

        private void OnEnable()
        {
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed += Refresh;
            if (inventory != null && inventory.Container != null) inventory.Container.Changed += Refresh;
        }

        private void OnDisable()
        {
            if (loadout != null && loadout.Equipment != null) loadout.Equipment.Changed -= Refresh;
            if (inventory != null && inventory.Container != null) inventory.Container.Changed -= Refresh;
        }

        public void Open()
        {
            if (IsOpen) return;
            EnsureCards();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (window != null)
            {
                window.SelectTab(1);
                window.promptBar.Configure(theme, input);
                window.promptBar.SetEntries(Prompts());
            }
            showAll = false;
            selected = Mathf.Max(0, slots.FindIndex(slot => slot != null && slot.SlotId == "main-hand"));
            Layout();
            Refresh();
            GameObject first = selected >= 0 && selected < cards.Count ? cards[selected].gameObject : null;
            if (focus != null) focus.PushContext(window.window.gameObject, first != null ? first.GetComponent<Selectable>() : null, true);
            else if (EventSystem.current != null && first != null) EventSystem.current.SetSelectedGameObject(first);
        }

        public void Close()
        {
            if (!IsOpen) return;
            ClosePicker();
            gameObject.SetActive(false);
            focus?.PopContext();
        }

        public bool HandleCommand(InventoryInputCommand command)
        {
            if (!IsOpen) return false;
            switch (command)
            {
                case InventoryInputCommand.Cancel:
                    if (PickerOpen) ClosePicker();
                    else Close();
                    return true;
                case InventoryInputCommand.Secondary:
                case InventoryInputCommand.QuickTransfer:
                    if (!PickerOpen) UnequipSelected();
                    return true;
                case InventoryInputCommand.FocusActions:
                    if (!PickerOpen) SwapHands();
                    return true;
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    if (!PickerOpen) Close();
                    return true;
                case InventoryInputCommand.ToggleInventory:
                    return false;
                default:
                    return command != InventoryInputCommand.Submit;
            }
        }

        public void SelectSlot(int index)
        {
            if (index < 0 || index >= slots.Count) return;
            selected = index;
            Refresh();
        }

        /// <summary>Selects a slot by its profile ID, such as main-hand.</summary>
        public bool SelectSlot(string slotId)
        {
            int index = slots.FindIndex(slot => slot != null && slot.SlotId == slotId);
            if (index < 0) return false;
            SelectSlot(index);
            return true;
        }

        public void ToggleShowAll()
        {
            showAll = !showAll;
            Layout();
            Refresh();
        }

        public bool UnequipSelected()
        {
            InventoryEquipmentSlotDefinition slot = SelectedSlot;
            if (slot == null || loadout == null || inventory == null) return false;
            string instance = loadout.Equipment.GetEquippedInstanceId(slot.SlotId);
            InventoryItemDefinition item = loadout.Equipment.GetEquipped(slot.SlotId);
            if (item == null) return false;
            bool selectedCopy = !string.IsNullOrEmpty(instance) ? inventory.TrySelectInstance(instance) : inventory.TrySelectItem(item.ItemId);
            return selectedCopy && loadout.TryUnequipSelectedItem();
        }

        public InventoryLoadoutOperationResult SwapHands()
        {
            InventoryLoadoutOperationResult result = loadout != null
                ? loadout.SwapHands()
                : InventoryLoadoutOperationResult.Failure(InventoryLoadoutOperationCode.MissingItem, "No loadout.");
            Refresh();
            return result;
        }

        // ─── Picker ─────────────────────────────────────────────────────────────────────────────────────────────

        public void OpenPicker()
        {
            InventoryEquipmentSlotDefinition slot = SelectedSlot;
            if (slot == null || picker == null || inventory == null) return;
            pickerInstances.Clear();
            int row = 0;
            InventoryContainer container = inventory.Container;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState candidate = container.GetSlot(i);
                if (candidate.IsEmpty || !Fits(candidate.Definition, slot)) continue;
                InventoryKitRow view = PickerRow(row++);
                bool equippedHere = string.Equals(loadout.Equipment.GetEquippedInstanceId(slot.SlotId), candidate.InstanceId, System.StringComparison.Ordinal);
                string facts = candidate.Definition.UsesDurability ? $"{candidate.Durability} / {candidate.Definition.MaxDurability}" : RarityName(candidate.Definition);
                if (candidate.Definition.IsMultiSlot)
                    facts = InventoryEquipmentCoverage.Describe(candidate.Definition, loadout.EquipmentProfile) + " · " + facts;
                // Say before choosing what else comes off: the other side of a pair, or a pair under a single piece.
                string takesOff = equippedHere ? null : TakesOffLine(candidate, slot);
                view.Bind(candidate.Definition.Icon, P.Rarity(theme, candidate.Definition.Rarity),
                    InventoryItemPresentation.DisplayName(candidate, modifications), takesOff ?? facts);
                view.SetSubtitleColor(takesOff != null ? P.Accent(theme) : P.Muted(theme));
                view.SetTrailing(equippedHere ? InventoryLocalization.Get("inventory-v3.loadout.equipped-here", "Equipped") : null, P.Accent(theme));
                pickerInstances.Add(candidate.InstanceId);
            }
            for (int i = row; i < pickerRows.Count; i++) pickerRows[i].gameObject.SetActive(false);
            picker.Show(InventoryLocalization.Format("inventory-v3.loadout.picker", "Change {0}", slot.DisplayName),
                row == 0 ? InventoryLocalization.Get("inventory-v3.loadout.picker-empty", "Nothing you carry fits this slot.") : null);
            if (focus != null)
                focus.PushContext(picker.panel.gameObject, row > 0 ? pickerRows[0].button : picker.cancel.button, true);
        }

        public void ClosePicker()
        {
            if (!PickerOpen) return;
            picker.Hide();
            focus?.PopContext();
        }

        /// <summary>Equips picker row <paramref name="row"/> into the selected slot.</summary>
        public bool ChoosePickerRow(int row)
        {
            InventoryEquipmentSlotDefinition slot = SelectedSlot;
            if (slot == null || row < 0 || row >= pickerInstances.Count) return false;
            bool ok = inventory.TrySelectInstance(pickerInstances[row]) &&
                      (slot.LegacySlot == InventoryEquipmentSlot.OffHand ? loadout.TryEquipSelectedToOffHand() : loadout.TryEquipSelectedItem());
            ClosePicker();
            Refresh();
            return ok;
        }

        private InventoryKitRow PickerRow(int index)
        {
            while (pickerRows.Count <= index)
            {
                InventoryKitRow row = InventoryUIKit.ListRow(pickerList, theme, 72f, false, false, null, null, null, "Choice");
                int captured = pickerRows.Count;
                row.button.onClick.AddListener(() => ChoosePickerRow(captured));
                InventoryTooltipTrigger.Attach(row.gameObject, InventoryTooltipKind.Item, () =>
                {
                    if (inventory == null || captured >= pickerInstances.Count) return null;
                    int found = inventory.Container.FindByInstanceId(pickerInstances[captured]);
                    return found >= 0 ? inventory.Container.GetSlot(found) : null;
                });
                pickerRows.Add(row);
            }
            pickerRows[index].gameObject.SetActive(true);
            return pickerRows[index];
        }

        // "Takes off Leather Boots (both feet)" when choosing this copy would take off more than what is in the chosen
        // slot alone; null otherwise (an ordinary swap needs no warning).
        private string TakesOffLine(InventorySlotState candidate, InventoryEquipmentSlotDefinition slot)
        {
            InventoryItemDefinition item = candidate.Definition;
            string target = slot.LegacySlot == InventoryEquipmentSlot.OffHand && item.EquipmentSlotId != slot.SlotId
                ? slot.SlotId : item.EquipmentSlotId;
            IReadOnlyList<EquippedItemReference> displaced = loadout.Equipment.PreviewDisplaced(item, candidate.InstanceId, target);
            if (displaced.Count == 0) return null;
            bool plainSwap = displaced.Count == 1 && !item.IsMultiSlot && !displaced[0].Definition.IsMultiSlot;
            if (plainSwap) return null;
            var names = displaced.Select(reference => InventoryEquipmentCoverage.NameWithCoverage(reference.Definition, loadout.EquipmentProfile)).ToList();
            string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " " +
                InventoryLocalization.Get("inventory-v3.loadout.and", "and") + " " + names[names.Count - 1];
            return InventoryLocalization.Format("inventory-v3.loadout.takes-off", "Takes off {0}", list);
        }

        private static bool Fits(InventoryItemDefinition item, InventoryEquipmentSlotDefinition slot)
        {
            if (item == null || !item.IsEquippable || slot == null) return false;
            if (item.EquipmentSlotId == slot.SlotId) return true;
            // A pair fits every slot it covers: picking it on the Right Foot card wears it on both feet.
            if (item.AlsoCoversSlot(slot.SlotId)) return true;
            // One-handed weapons also go in the off hand.
            return slot.LegacySlot == InventoryEquipmentSlot.OffHand && item.EquipmentSlot == InventoryEquipmentSlot.MainHand;
        }

        // ─── Presentation ───────────────────────────────────────────────────────────────────────────────────────

        private void EnsureCards()
        {
            if (built || loadout == null || loadout.EquipmentProfile == null) return;
            built = true;
            slots.Clear();
            slots.AddRange(loadout.EquipmentProfile.Slots.Where(slot => slot != null));
            // Primary slots first, in figure order, then every other slot.
            slots.Sort((a, b) => Order(a).CompareTo(Order(b)));
            foreach (InventoryEquipmentSlotDefinition slot in slots)
            {
                InventoryKitRow card = InventoryUIKit.ListRow(cardsRoot, theme, CardHeight, false, false, null, null,
                    "loadout.slot." + slot.SlotId, slot.DisplayName);
                var rect = (RectTransform)card.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(CardWidth, CardHeight);
                LayoutElement element = card.GetComponent<LayoutElement>();
                if (element != null) element.ignoreLayout = true;
                Image mark = InventoryUIKit.DiamondImage(card.transform, "Mark", InventoryThemeShape.DiamondOutline, P.Muted(theme), theme, 14f);
                InventoryUIKit.Place(mark.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(14f, 14f));
                // A pair's cards carry a small link mark, and the other side of the selected pair is outlined.
                Image link = InventoryUIKit.DiamondImage(card.transform, "Pair Link", InventoryThemeShape.Link, P.Accent(theme), theme, 18f);
                InventoryUIKit.Place(link.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 6f), new Vector2(18f, 18f));
                link.raycastTarget = false;
                link.enabled = false;
                Image partner = InventoryUIKit.DiamondImage(card.transform, "Pair Partner", InventoryThemeShape.FocusFrame, P.Accent(theme).WithAlpha(0.6f), theme, 16f);
                InventoryUIKit.Stretch(partner.rectTransform);
                partner.type = Image.Type.Sliced;
                partner.preserveAspect = false;
                partner.raycastTarget = false;
                partner.enabled = false;
                cardLinks.Add(link);
                cardPartners.Add(partner);
                int index = cards.Count;
                var tooltipSlot = new InventoryTooltipEquipmentSlot { Slot = slot };
                InventoryTooltipTrigger.Attach(card.gameObject, InventoryTooltipKind.EquipmentSlot, () => tooltipSlot);
                card.button.onClick.AddListener(() =>
                {
                    if (selected == index) OpenPicker();
                    else SelectSlot(index);
                });
                cards.Add(card);
                cardMarks.Add(mark);
            }
            var group = cardsRoot.gameObject.GetComponent<InventoryUINavigationGroup>();
            if (group == null) group = cardsRoot.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.Grid, 2);
        }

        private static int Order(InventoryEquipmentSlotDefinition slot)
        {
            int index = System.Array.IndexOf(PrimarySlots, slot.SlotId);
            if (index < 0) return 100;
            // Interleave left and right columns so the navigation grid reads row by row.
            return index < RowsPerColumn ? index * 2 : (index - RowsPerColumn) * 2 + 1;
        }

        private void Layout()
        {
            int primary = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                bool isPrimary = System.Array.IndexOf(PrimarySlots, slots[i].SlotId) >= 0;
                var rect = (RectTransform)cards[i].transform;
                if (showAll)
                {
                    cards[i].gameObject.SetActive(true);
                    int column = i % 3, row = i / 3;
                    rect.anchoredPosition = new Vector2(24f + column * (CardWidth + 22f), -16f - row * (CardHeight + 10f));
                }
                else
                {
                    cards[i].gameObject.SetActive(isPrimary);
                    if (!isPrimary) continue;
                    int column = primary % 2, row = primary / 2;
                    rect.anchoredPosition = new Vector2(column == 0 ? 24f : 656f, -40f - row * (CardHeight + 16f));
                    primary++;
                }
            }
            if (figure != null) figure.gameObject.SetActive(!showAll);
            var group = cardsRoot.GetComponent<InventoryUINavigationGroup>();
            if (group != null) group.Configure(InventoryUINavigationLayout.Grid, showAll ? 3 : 2);
            if (showAllButton != null)
                showAllButton.SetLabel(showAll
                    ? InventoryLocalization.Get("inventory-v3.loadout.show-figure", "Show figure")
                    : InventoryLocalization.Get("inventory-v3.loadout.show-all", "Show all"));
            if (moreLine != null)
            {
                int hidden = slots.Count - PrimarySlots.Count(id => slots.Any(slot => slot.SlotId == id));
                moreLine.gameObject.SetActive(!showAll && hidden > 0);
                moreLine.text = InventoryLocalization.Format("inventory-v3.loadout.more", "{0} more anchor slots: {1}", hidden,
                    string.Join(", ", slots.Where(slot => System.Array.IndexOf(PrimarySlots, slot.SlotId) < 0).Select(slot => slot.DisplayName)));
            }
        }

        /// <summary>Takes a new theme. An open screen redraws so its state colours follow at once.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (Application.isPlaying && isActiveAndEnabled) Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen || loadout == null || loadout.Equipment == null) return;
            EnsureCards();
            stats ??= new InventoryInstanceStatService(modifications);
            int equippedCount = 0;
            float equippedWeight = 0f;
            var totals = new InventoryStatTotals();
            var worn = new List<InventorySlotState>();
            // A pair shows on every card it covers but is one item: count it, weigh it and total it once.
            var counted = new HashSet<string>(System.StringComparer.Ordinal);
            int filledSlots = 0;
            IReadOnlyList<string> selectedTaken = SelectedSlot != null
                ? loadout.Equipment.GetSlotsTaken(SelectedSlot.SlotId)
                : System.Array.Empty<string>();
            for (int i = 0; i < cards.Count; i++)
            {
                InventoryEquipmentSlotDefinition slot = slots[i];
                InventorySlotState state = EquippedState(slot.SlotId);
                InventoryKitRow card = cards[i];
                bool pair = state != null && loadout.Equipment.GetSlotsTaken(slot.SlotId).Count > 1;
                if (state != null)
                {
                    filledSlots++;
                    if (counted.Add(loadout.Equipment.ResolveBindingSlot(slot.SlotId)))
                    {
                        equippedCount++;
                        equippedWeight += state.Definition.Weight;
                        totals.Add(stats.Compute(state));
                        if (state.Definition.UsesDurability) worn.Add(state);
                    }
                    string where = pair
                        ? InventoryEquipmentCoverage.Describe(loadout.Equipment.GetSlotsTaken(slot.SlotId), loadout.EquipmentProfile)
                        : slot.DisplayName;
                    card.Bind(state.Definition.Icon, P.Rarity(theme, state.Definition.Rarity),
                        InventoryItemPresentation.DisplayName(state, modifications),
                        where + (state.Definition.UsesDurability ? $" · {state.Durability} / {state.Definition.MaxDurability}" : string.Empty));
                }
                else
                {
                    card.Bind(null, new Color(0f, 0f, 0f, 0f), slot.DisplayName,
                        InventoryLocalization.Get("inventory-v3.loadout.empty", "Empty"));
                }
                card.SetDimmed(state == null);
                card.SetSelected(i == selected);
                cardMarks[i].sprite = InventoryUIKit.Diamond(theme, state != null ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(cardMarks[i], state != null ? P.Accent(theme) : P.Muted(theme));
                cardLinks[i].enabled = pair;
                InventoryUIKit.SetColor(cardLinks[i], P.Accent(theme));
                cardPartners[i].enabled = i != selected && selectedTaken.Count > 1 && selectedTaken.Contains(slot.SlotId);
                InventoryUIKit.SetColor(cardPartners[i], P.Accent(theme).WithAlpha(0.6f));
            }
            HighlightFigure(selectedTaken.Count > 0 ? selectedTaken
                : SelectedSlot != null ? new[] { SelectedSlot.SlotId } : System.Array.Empty<string>());

            InventoryEquipmentSlotDefinition current = SelectedSlot;
            InventorySlotState chosen = current != null ? EquippedState(current.SlotId) : null;
            InventoryItemDefinition mainHand = loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand);
            if (window != null)
            {
                window.SetSubtitle(InventoryLocalization.Format("inventory-v3.loadout.subtitle", "{0} · <color=#{1}>{2} slots</color>",
                    loadout.EquipmentProfile != null ? loadout.EquipmentProfile.name : string.Empty,
                    ColorUtility.ToHtmlStringRGB(P.Text(theme)), slots.Count));
                window.SetTabCount(1, equippedCount);
            }

            if (detail != null)
            {
                if (chosen == null)
                    detail.ShowEmpty(current != null ? current.DisplayName : string.Empty,
                        InventoryLocalization.Get("inventory-v3.loadout.slot-empty", "Nothing equipped. Change item to choose one you carry."));
                else
                {
                    InventoryItemDefinition item = chosen.Definition;
                    IReadOnlyList<string> chosenTaken = loadout.Equipment.GetSlotsTaken(current.SlotId);
                    string where = chosenTaken.Count > 1
                        ? InventoryLocalization.Format("inventory-v3.loadout.pair-covers", "Pair · {0}",
                            InventoryEquipmentCoverage.Describe(chosenTaken, loadout.EquipmentProfile))
                        : current.DisplayName;
                    detail.ShowItem(item, InventoryItemPresentation.DisplayName(chosen, modifications),
                        where + "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(P.Rarity(theme, item.Rarity)) + ">" + RarityName(item) + "</color>",
                        InventoryLocalization.Get("inventory-v3.details.equipped", "Equipped"), true);
                    detail.BeginChips();
                    if (chosenTaken.Count > 1)
                        detail.AddChip(InventoryLocalization.Get("inventory-v3.loadout.covers", "Covers"),
                            string.Join(" + ", chosenTaken.Select(id => InventoryEquipmentCoverage.SlotName(id, loadout.EquipmentProfile))));
                    InventoryStatTotals chosenTotals = stats.Compute(chosen);
                    if (InventoryWeaponDamage.HasDamage(item, chosenTotals))
                        detail.AddChip(InventoryLocalization.Get("inventory-v3.details.damage", "Damage"),
                            InventoryInstanceStatService.IsBroken(item, chosen.Durability)
                                ? "0"
                                : InventoryWeaponDamage.Total(item, chosenTotals, out _, out _).ToString("0.##"));
                    detail.EndChips();
                    detail.SetDurability(chosen.Durability, item.MaxDurability,
                        item.UsesDurability ? $"{chosen.Durability} / {item.MaxDurability}" : string.Empty);
                    detail.SetModifications(0, 0, null, null);
                    if (detail.breakdown != null) detail.breakdown.gameObject.SetActive(false);
                    detail.SetLock(null);
                }
            }

            if (summary != null)
            {
                summary.Begin();
                foreach (KeyValuePair<string, float> stat in totals.Stats)
                    if (!Mathf.Approximately(stat.Value, 0f)) summary.Add(StatName(stat.Key), (stat.Value > 0f ? "+" : string.Empty) + stat.Value.ToString("0.##"), P.Gain(theme));
                foreach (KeyValuePair<InventoryCombatModifier, float> stat in totals.Combat)
                    if (!Mathf.Approximately(stat.Value, 0f)) summary.Add(StatName(stat.Key.ToString()), (stat.Value > 0f ? "+" : string.Empty) + stat.Value.ToString("0.##"), P.Gain(theme));
                // With a pair worn, items and slots differ: "4 items · 6 of 22 slots". Otherwise as before: "4 / 22".
                summary.Add(InventoryLocalization.Get("inventory-v3.loadout.equipped-count", "Equipped"), filledSlots == equippedCount
                    ? $"{equippedCount} / {slots.Count}"
                    : InventoryLocalization.Format("inventory-v3.loadout.equipped-items", "{0} items · {1} of {2} slots",
                        equippedCount, filledSlots, slots.Count));
                summary.Add(InventoryLocalization.Get("inventory-v3.loadout.weight", "Equipped weight"), $"{equippedWeight:0.#} kg");
                InventoryItemDefinition offHand = loadout.Equipment.GetEquipped(InventoryEquipmentSlot.OffHand);
                summary.Add(InventoryLocalization.Get("inventory-v3.loadout.dual", "Off hand"), offHand != null ? offHand.DisplayName : "—");
                // What the equipped bow or gun fires, and how many are left.
                InventoryItemDefinition ranged = loadout.EquippedRangedWeapon;
                if (ranged != null && loadout.Ammo != null)
                {
                    InventoryItemDefinition active = loadout.Ammo.GetActive(ranged.FiresAmmo);
                    summary.Add(InventoryLocalization.Get("inventory-v3.loadout.ammo", "Ammo"),
                        active != null ? $"{active.DisplayName} · {loadout.Ammo.CountActive(ranged.FiresAmmo)}"
                                       : InventoryLocalization.Format("inventory-v3.loadout.ammo-none", "No {0}", ranged.FiresAmmo.PluralName.ToLowerInvariant()),
                        active != null ? P.Text(theme) : P.Loss(theme));
                }
                // The player's status effects, readable here with a controller as well as a mouse.
                InventoryStatusReceiver status = null;
                foreach (InventoryStatusReceiver candidate in InventoryStatusReceiver.All) if (candidate != null && candidate.IsPlayer) { status = candidate; break; }
                IReadOnlyList<InventoryActiveStatusEffect> activeEffects = status != null ? status.ActiveEffects : null;
                int effectIndex = 0;
                foreach ((string effectName, string detail, bool buff) in InventoryStatusHud.Describe(status))
                {
                    summary.Add(effectName, detail, buff ? P.Gain(theme) : P.Loss(theme));
                    // Rest the mouse on an effect for what it does, its stacks and how to cure it.
                    if (activeEffects != null && effectIndex < activeEffects.Count) summary.SetTooltip(InventoryTooltipKind.StatusEffect, activeEffects[effectIndex]);
                    effectIndex++;
                }
                summary.End();
            }

            if (durability != null)
            {
                durability.Begin();
                foreach (InventorySlotState state in worn.OrderBy(value => value.Durability / (float)value.Definition.MaxDurability))
                {
                    float fraction = state.Durability / (float)state.Definition.MaxDurability;
                    durability.Add(state.Definition.DisplayName, $"{state.Durability} / {state.Definition.MaxDurability}", P.Durability(theme, fraction));
                }
                durability.End();
            }

            if (warning != null)
            {
                InventorySlotState lowest = worn.OrderBy(value => value.Durability / (float)value.Definition.MaxDurability).FirstOrDefault();
                bool low = lowest != null && lowest.Durability / (float)lowest.Definition.MaxDurability <= 0.25f;
                warning.gameObject.SetActive(low);
                if (low)
                    warning.text = InventoryLocalization.Format("inventory-v3.loadout.low", "{0} is at {1}% durability. At zero it breaks.",
                        lowest.Definition.DisplayName, Mathf.RoundToInt(lowest.Durability * 100f / lowest.Definition.MaxDurability));
            }

            if (changeButton != null) changeButton.Interactable = current != null;
            if (unequipButton != null)
            {
                unequipButton.Interactable = chosen != null;
                bool pairChosen = chosen != null && current != null && loadout.Equipment.GetSlotsTaken(current.SlotId).Count > 1;
                unequipButton.SetLabel(pairChosen
                    ? InventoryLocalization.Get("inventory-v3.loadout.unequip-both", "Unequip both")
                    : InventoryLocalization.Get("inventory-v3.loadout.unequip", "Unequip"));
            }
            if (swapButton != null)
                swapButton.Interactable = loadout.CanSwapHands(out _);
            if (window != null && window.headerRight != null && mainHand != null) { }
        }

        // Lights the figure's body parts for the selected slot, or for every slot the selected pair covers.
        private void HighlightFigure(IReadOnlyList<string> slotIds)
        {
            if (figure == null) return;
            var lit = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (string id in slotIds) { string part = FigurePart(id); if (part != null) lit.Add(part); }
            foreach (Image image in figure.GetComponentsInChildren<Image>(true))
            {
                if (image.transform.parent == null || image.transform.parent.name != "Silhouette") continue;
                InventoryUIKit.SetColor(image, lit.Contains(image.gameObject.name) ? P.Accent(theme).WithAlpha(0.28f) : P.Slate(theme));
            }
        }

        /// <summary>The figure shape a slot sits on: "Left Leg" for left-foot, "Right Arm" for main-hand, and so on.</summary>
        public static string FigurePart(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return null;
            switch (slotId)
            {
                case "head": case "neck": return "Head";
                case "chest": case "groin": case "cape": case "accessory": return "Torso";
                case "main-hand": return "Right Arm";
                case "off-hand": return "Left Arm";
            }
            string side = slotId.StartsWith("left-") ? "Left" : slotId.StartsWith("right-") ? "Right" : null;
            if (side == null) return null;
            bool leg = slotId.EndsWith("foot") || slotId.EndsWith("leg");
            return side + (leg ? " Leg" : " Arm");
        }

        private InventorySlotState EquippedState(string slotId)
        {
            InventoryItemDefinition item = loadout.Equipment.GetEquipped(slotId);
            if (item == null) return null;
            string instance = loadout.Equipment.GetEquippedInstanceId(slotId);
            int index = !string.IsNullOrEmpty(instance) ? inventory.Container.FindByInstanceId(instance) : inventory.Container.FindFirst(item.ItemId);
            InventorySlotState state = index >= 0 ? inventory.Container.GetSlot(index) : null;
            return state != null && !state.IsEmpty ? state : new InventorySlotState(item, 1, item.MaxDurability, 0, instance);
        }

        private static string RarityName(InventoryItemDefinition item) =>
            InventoryLocalization.Get("inventory-v3.rarity." + item.Rarity.ToString().ToLowerInvariant(), item.Rarity.ToString());

        private static string StatName(string id) =>
            InventoryLocalization.Get("inventory-v3.stat." + id.ToLowerInvariant(),
                System.Text.RegularExpressions.Regex.Replace(id, "(\\B[A-Z])", " $1"));

        private IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("change", InventoryLocalization.Get("inventory-v3.prompt.change", "Change item"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("unequip", InventoryLocalization.Get("inventory-v3.prompt.unequip", "Unequip"), "R", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.Secondary);
            yield return new InventoryPromptEntry("swap", InventoryLocalization.Get("inventory-v3.prompt.swap", "Swap hands"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("inventory", InventoryLocalization.Get("inventory-v3.prompt.inventory", "Inventory"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("back", InventoryLocalization.Get("inventory-v3.prompt.back", "Back"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        // ─── Builder ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Builds the loadout screen into <paramref name="layer"/>. It draws over the inventory window without its own dim.</summary>
        public static InventoryLoadoutScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Loadout Window", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.loadout.title", "Loadout",
                new Vector2(1560f, 860f), "loadout.window", false);
            InventoryUIKit.Tab(window, "inventory-v3.tab.inventory", "Inventory", "loadout.tab.inventory");
            InventoryUIKit.Tab(window, "inventory-v3.tab.loadout", "Loadout", "loadout.tab.loadout");
            RectTransform body = window.body;

            RectTransform figureArea = InventoryUIKit.Rect("Figure", body);
            InventoryUIKit.Anchor(figureArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1000f, 0f));
            RectTransform silhouette = InventoryUIKit.Rect("Silhouette", figureArea);
            InventoryUIKit.Place(silhouette, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(260f, 520f));
            InventoryPaletteColor body1 = P.Slate(theme);
            Shape(silhouette, "Head", new Vector2(0f, -40f), new Vector2(70f, 70f), body1, theme, InventoryThemeShape.Pill);
            Shape(silhouette, "Torso", new Vector2(0f, -170f), new Vector2(140f, 200f), body1, theme, InventoryThemeShape.FocusFrame, true);
            Shape(silhouette, "Left Arm", new Vector2(-95f, -180f), new Vector2(40f, 190f), body1, theme, InventoryThemeShape.Pill);
            Shape(silhouette, "Right Arm", new Vector2(95f, -180f), new Vector2(40f, 190f), body1, theme, InventoryThemeShape.Pill);
            Shape(silhouette, "Left Leg", new Vector2(-36f, -390f), new Vector2(54f, 230f), body1, theme, InventoryThemeShape.Pill);
            Shape(silhouette, "Right Leg", new Vector2(36f, -390f), new Vector2(54f, 230f), body1, theme, InventoryThemeShape.Pill);

            RectTransform cards = InventoryUIKit.Rect("Cards", body);
            InventoryUIKit.Anchor(cards, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 60f), new Vector2(1000f, 0f));

            RectTransform more = InventoryUIKit.Rect("More", body);
            InventoryUIKit.Anchor(more, Vector2.zero, Vector2.zero, new Vector2(24f, 12f), new Vector2(976f, 56f));
            InventoryUIKit.Rule(more, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -1f), Vector2.zero);
            TMP_Text moreLine = InventoryUIKit.Text(more, "Text", 17f, P.Muted(theme), theme);
            InventoryUIKit.Anchor(moreLine.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-170f, 0f));
            InventoryUIKit.Truncate(moreLine);
            InventoryKitButton showAll = InventoryUIKit.Button(more, "Show All", null, "Show all", InventoryKitButtonRole.Ghost, theme, 150f, 38f,
                "loadout.show-all", 16f);
            InventoryUIKit.Place((RectTransform)showAll.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(150f, 38f));

            InventoryUIKit.VerticalRule(body, theme, 1020f, 20f, 16f);
            RectTransform side = InventoryUIKit.Rect("Side", body);
            InventoryUIKit.Anchor(side, Vector2.zero, Vector2.one, new Vector2(1050f, 16f), new Vector2(-36f, -20f));

            RectTransform detailArea = InventoryUIKit.Rect("Detail Area", side);
            InventoryUIKit.Anchor(detailArea, new Vector2(0f, 0.62f), Vector2.one, Vector2.zero, Vector2.zero);
            // Details and the summary lists clip and scroll, so a full loadout never spills over the buttons.
            ScrollRect detailScroll = InventoryUIKit.ScrollArea(detailArea, "Detail Scroll", theme, out RectTransform detailContent);
            InventoryUIKit.Stretch((RectTransform)detailScroll.transform);
            VerticalLayoutGroup detailColumn = InventoryUIKit.Column(detailContent.gameObject, 0f);
            detailColumn.padding = new RectOffset(0, 10, 0, 4);
            InventoryKitDetail detail = InventoryUIKit.Detail(detailContent, theme, 64f, "loadout.details");

            ScrollRect listsScroll = InventoryUIKit.ScrollArea(side, "Lists Scroll", theme, out RectTransform lists);
            InventoryUIKit.Anchor((RectTransform)listsScroll.transform, Vector2.zero, new Vector2(1f, 0.62f), new Vector2(0f, 70f), new Vector2(0f, -8f));
            listsScroll.gameObject.AddComponent<InventoryKitStickScroll>().scroll = listsScroll;
            lists.name = "Lists";
            InventoryUIKit.Column(lists.gameObject, 6f).padding = new RectOffset(0, 10, 0, 4);
            InventoryUIKit.SectionLabel(lists, "inventory-v3.loadout.summary", "Summary", theme, out _);
            InventoryKitFacts summary = InventoryUIKit.Facts(lists, theme, 34f, 17f, "Summary");
            InventoryUIKit.SectionLabel(lists, "inventory-v3.loadout.durability", "Durability", theme, out TMP_Text durabilityNote);
            durabilityNote.text = InventoryLocalization.Get("inventory-v3.loadout.lowest-first", "Lowest first");
            InventoryKitFacts durability = InventoryUIKit.Facts(lists, theme, 34f, 17f, "Durability");
            TMP_Text warning = InventoryUIKit.Text(lists, "Warning", 16f, P.Loss(theme), theme, TextAlignmentOptions.TopLeft);
            warning.textWrappingMode = TextWrappingModes.Normal;
            InventoryUIKit.Fixed(warning.gameObject, -1f, 44f);

            RectTransform buttons = InventoryUIKit.Rect("Buttons", side);
            InventoryUIKit.Anchor(buttons, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 54f));
            HorizontalLayoutGroup row = InventoryUIKit.Row(buttons.gameObject, 8f);
            row.childForceExpandWidth = true;
            InventoryKitButton change = InventoryUIKit.Button(buttons, "Change", "inventory-v3.loadout.change", "Change item", InventoryKitButtonRole.Primary, theme, -1f, 54f, "loadout.change", 18f);
            InventoryKitButton unequip = InventoryUIKit.Button(buttons, "Unequip", "inventory-v3.loadout.unequip", "Unequip", InventoryKitButtonRole.Secondary, theme, -1f, 54f, "loadout.unequip", 18f);
            InventoryKitButton swap = InventoryUIKit.Button(buttons, "Swap", "inventory-v3.loadout.swap", "Swap hands", InventoryKitButtonRole.Secondary, theme, -1f, 54f, "loadout.swap", 18f);

            InventoryKitModal picker = InventoryUIKit.Modal(root, "Picker", theme, 760f, 680f, "inventory-v3.loadout.picker-eyebrow", "Loadout",
                null, "Choose", "inventory-v3.loadout.cancel", "Cancel", "loadout.picker");
            picker.confirm.gameObject.SetActive(false);
            // A long bag scrolls inside the picker and keeps the focused row in view.
            ScrollRect pickerScroll = InventoryUIKit.ScrollArea(picker.body, "Rows Scroll", theme, out RectTransform pickerRows);
            InventoryUIKit.Stretch((RectTransform)pickerScroll.transform);
            pickerRows.name = "Rows";
            InventoryUIKit.Column(pickerRows.gameObject, 6f).padding = new RectOffset(0, 10, 0, 4);
            var pickerGroup = pickerRows.gameObject.AddComponent<InventoryUINavigationGroup>();
            pickerGroup.Configure(InventoryUINavigationLayout.VerticalList, 1, null, false, true);

            var screen = root.gameObject.AddComponent<InventoryLoadoutScreen>();
            screen.Configure(window, theme, cards, figureArea, moreLine, showAll, detail, summary, durability, warning,
                change, unequip, swap, picker, pickerRows);
            root.gameObject.SetActive(false);
            return screen;
        }

        private static void Shape(RectTransform parent, string name, Vector2 position, Vector2 size, InventoryPaletteColor color,
            InventoryUITheme theme, InventoryThemeShape shape, bool outline = false)
        {
            RectTransform rect = InventoryUIKit.Rect(name, parent);
            InventoryUIKit.Place(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), position, size);
            Image image = InventoryUIKit.Panel(rect.gameObject, color, theme);
            if (shape == InventoryThemeShape.Pill)
            {
                image.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.Pill);
                image.type = Image.Type.Sliced;
            }
            InventoryUIKit.Outline(rect, "Edge", P.Lift(theme), theme);
        }
    }
}
