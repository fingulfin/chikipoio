using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) loot popup (feature 7): a right-side panel listing what is left, each row with a Take button,
    /// and Take all (Y), Discard all (X), and Close (B). Focus is explicit: after a take it moves to the next row's Take
    /// (or the one before at the end), and when nothing is left it moves to Close.
    /// </summary>
    [InventoryDescription("Loot window: take or discard what a bag holds", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryLootScreen : InventoryFeatureScreen
    {
        public const int LootFeatureIndex = 7;

        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private RectTransform list;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private TMP_Text projection;
        [SerializeField] private InventoryKitButton takeAll;
        [SerializeField] private InventoryKitButton discardAll;
        [SerializeField] private InventoryKitButton close;
        [SerializeField] private InventoryPromptBar prompts;

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();
        private InventoryLootCollection watched;
        private bool dirty;

        public override int FeatureIndex => LootFeatureIndex;
        public override GameObject FocusRoot => panel != null ? panel.gameObject : gameObject;
        public override Selectable FirstSelectable => Or(FirstTake(0), close != null ? close.button : null);
        public IReadOnlyList<InventoryKitRow> Rows => rows;
        public InventoryKitButton CloseButton => close;
        public InventoryKitButton TakeAllButton => takeAll;

        protected override void Awake()
        {
            base.Awake();
            if (takeAll != null) takeAll.button.onClick.AddListener(() => TakeAll());
            if (discardAll != null) discardAll.button.onClick.AddListener(DiscardAll);
            if (close != null) close.button.onClick.AddListener(() => features?.BackOrCloseFeature());
        }

        public override void Show()
        {
            base.Show();
            if (prompts != null)
            {
                prompts.Configure(theme, input);
                prompts.SetEntries(Prompts());
            }
            Watch();
        }

        public override void Hide()
        {
            Unwatch();
            base.Hide();
        }

        private void OnDisable() => Unwatch();

        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            Refresh();
        }

        private void Watch()
        {
            Unwatch();
            watched = features != null ? features.CurrentLoot : null;
            if (watched != null) watched.Changed += MarkDirty;
        }

        private void Unwatch()
        {
            if (watched != null) watched.Changed -= MarkDirty;
            watched = null;
        }

        private void MarkDirty() => dirty = true;

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.FocusActions:
                    TakeAll();
                    return true;
                case InventoryInputCommand.QuickTransfer:
                    DiscardAll();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Takes one entry, then moves focus to the next Take, or to Close when the loot is empty.</summary>
        public InventoryOperationResult Take(int index)
        {
            if (features == null) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No feature controller.");
            InventoryOperationResult result = features.TakeLoot(index);
            Refresh();
            FocusAfterTake(index);
            return result;
        }

        public InventoryOperationResult TakeAll()
        {
            if (features == null) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No feature controller.");
            InventoryOperationResult result = features.TakeAllLoot();
            Refresh();
            FocusAfterTake(0);
            return result;
        }

        public void DiscardAll()
        {
            features?.DiscardAllLoot();
            Refresh();
            FocusAfterTake(0);
        }

        private void FocusAfterTake(int index)
        {
            if (EventSystem.current == null) return;
            Selectable next = Or(Or(FirstTake(index), LastTakeBefore(index)), close != null ? close.button : null);
            if (next != null) EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        // Unity objects compare to null through their own operator, so avoid ?? on them.
        private static Selectable Or(Selectable first, Selectable second) => first != null ? first : second;

        private Selectable FirstTake(int from)
        {
            InventoryLootCollection loot = features != null ? features.CurrentLoot : null;
            if (loot == null) return null;
            for (int i = Mathf.Max(0, from); i < loot.Entries.Count && i < rows.Count; i++)
                if (!loot.Entries[i].IsEmpty && rows[i].action != null) return rows[i].action.button;
            return null;
        }

        private Selectable LastTakeBefore(int index)
        {
            InventoryLootCollection loot = features != null ? features.CurrentLoot : null;
            if (loot == null) return null;
            for (int i = Mathf.Min(index, rows.Count) - 1; i >= 0; i--)
                if (i < loot.Entries.Count && !loot.Entries[i].IsEmpty && rows[i].action != null) return rows[i].action.button;
            return null;
        }

        public override void Refresh()
        {
            if (features == null) return;
            InventoryLootCollection loot = features.CurrentLoot;
            if (loot != watched && IsOpen) Watch();
            EnsureRows(loot.Entries.Count);
            float weight = 0f;
            int left = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                InventoryLootEntry entry = loot.Entries[i];
                InventoryKitRow row = rows[i];
                row.gameObject.SetActive(!entry.IsEmpty);
                if (entry.IsEmpty) continue;
                left++;
                if (entry.Kind == InventoryLootEntryKind.Currency)
                {
                    string id = !string.IsNullOrEmpty(entry.CurrencyId) ? entry.CurrencyId : InventoryFeatureShowcaseController.CurrencyIdFor(entry.Currency);
                    InventoryCurrencyDefinition currency = entry.CurrencyDefinition != null ? entry.CurrencyDefinition : features.FindCurrency(id);
                    row.Bind(currency != null ? currency.Icon : null, P.Accent(theme),
                        $"{(currency != null ? currency.DisplayName : features.CurrencyName(id))} ×{entry.Quantity}",
                        InventoryLocalization.Get("inventory-v3.loot.currency", "Currency · no weight"));
                    if (row.icon != null && (currency == null || currency.Icon == null))
                    {
                        row.icon.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled);
                        InventoryUIKit.SetColor(row.icon, P.Accent(theme));
                        row.icon.enabled = true;
                    }
                    else if (row.icon != null) row.icon.color = Color.white;
                }
                else
                {
                    InventoryItemDefinition item = entry.Item;
                    float rowWeight = item.Weight * entry.Quantity;
                    weight += rowWeight;
                    row.Bind(item.Icon, P.Rarity(theme, item.Rarity), $"{item.DisplayName} ×{entry.Quantity}",
                        // Upgraded gear lists its upgrades instead of its weight, so they fit (the total weight is in the subtitle).
                        entry.Modifications.IsEmpty ? $"{item.Rarity} · {rowWeight:0.#} kg" : item.Rarity + UpgradeText(entry.Modifications));
                }
            }

            InventoryLootBag bag = features.ActiveLootBag;
            string name = bag != null ? bag.DisplayName : InventoryLocalization.Get("inventory-v3.loot.default-title", "Loot");
            if (title != null) title.text = name;
            if (subtitle != null)
            {
                string body = bag != null && bag.IsBody
                    ? $"<mspace=0.6em><b>{InventoryLocalization.Get("inventory-v3.loot.body-tag", "BODY")}</b></mspace>   "
                    : string.Empty;
                subtitle.text = body + (left == 0
                    ? InventoryLocalization.Get("inventory-v3.loot.empty-subtitle", "Empty")
                    : InventoryLocalization.Format("inventory-v3.loot.subtitle", left == 1 ? "{0} item left · {1:0.#} kg" : "{0} items left · {1:0.#} kg", left, weight));
            }
            if (emptyText != null) emptyText.gameObject.SetActive(left == 0);
            if (projection != null)
            {
                InventoryV3Controller inventory = features.Inventory;
                float max = inventory.MaxCarryWeight;
                float after = inventory.CarryWeight + weight;
                projection.text = max > 0f
                    ? InventoryLocalization.Format("inventory-v3.loot.projection", "Taking all: carry {0:0.#} / {1:0.#} kg", after, max)
                    : InventoryLocalization.Format("inventory-v3.loot.projection-unlimited", "Taking all: carry {0:0.#} kg", after);
                InventoryUIKit.SetColor(projection, max > 0f && after > max ? P.Loss(theme) : P.Muted(theme));
            }
            if (takeAll != null) takeAll.Interactable = left > 0;
            if (discardAll != null) discardAll.Interactable = left > 0;
            Wire();
        }

        // Rolled upgrades as small coloured tags after the rarity: "+2", the gem, the enchantment.
        private string UpgradeText(InventoryItemModifications mods)
        {
            if (mods == null || mods.IsEmpty) return string.Empty;
            InventoryModificationCatalog catalog = InventoryLootRuntime.ModificationCatalog;
            var parts = new List<string>();
            if (mods.EnhancementLevel > 0) parts.Add(Tag(P.Accent(theme), "+" + mods.EnhancementLevel));
            foreach (string gem in mods.GemIds)
                if (!string.IsNullOrEmpty(gem))
                {
                    InventorySocketableDefinition socketable = catalog != null ? catalog.GetSocketable(gem) : null;
                    parts.Add(Tag(socketable != null ? (InventoryPaletteColor)socketable.Color : P.Loss(theme), socketable != null ? socketable.DisplayName : gem));
                }
            if (mods.HasEnchantment)
            {
                InventoryEnchantmentDefinition enchantment = catalog != null ? catalog.GetEnchantment(mods.EnchantmentId) : null;
                parts.Add(Tag(P.Info(theme), enchantment != null ? enchantment.DisplayName : mods.EnchantmentId));
            }
            return " · " + string.Join(" · ", parts);
        }

        private static string Tag(InventoryPaletteColor color, string text) =>
            $"<b><color=#{ColorUtility.ToHtmlStringRGB((Color)color)}>{text}</color></b>";

        private void EnsureRows(int count)
        {
            while (rows.Count < count)
            {
                int index = rows.Count;
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 76f, false, false, "inventory-v3.loot.take", "Take",
                    "loot.row." + (index + 1), "Loot " + (index + 1));
                row.button.navigation = new Navigation { mode = Navigation.Mode.None };
                InventoryUIKit.Id(row.action, InventoryUIIds.LootTake(index + 1));
                row.button.onClick.AddListener(() => Take(index));
                row.action.button.onClick.AddListener(() => Take(index));
                // An item in the loot shows its tooltip (currency rows say what they are already).
                InventoryTooltipTrigger.Attach(row.gameObject, InventoryTooltipKind.Item, () =>
                {
                    InventoryLootCollection loot = features != null ? features.CurrentLoot : null;
                    InventoryLootEntry entry = loot != null && index < loot.Entries.Count ? loot.Entries[index] : null;
                    return entry != null && entry.Item != null && !entry.IsEmpty
                        ? new InventorySlotState(entry.Item, entry.Quantity, entry.Item.MaxDurability, 0, null, entry.Modifications)
                        : null;
                });
                rows.Add(row);
            }
            while (rows.Count > count)
            {
                Destroy(rows[rows.Count - 1].gameObject);
                rows.RemoveAt(rows.Count - 1);
            }
        }

        // Take buttons form one column over the footer: Take all, Discard all, Close.
        private void Wire()
        {
            var takes = new List<Selectable>();
            foreach (InventoryKitRow row in rows)
                if (row.gameObject.activeSelf && row.action != null) takes.Add(row.action.button);
            Selectable footer = takeAll != null && takeAll.Interactable ? takeAll.button : close != null ? close.button : null;
            for (int i = 0; i < takes.Count; i++)
                takes[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? takes[i - 1] : null,
                    selectOnDown = i + 1 < takes.Count ? takes[i + 1] : footer
                };
            Selectable lastTake = takes.Count > 0 ? takes[takes.Count - 1] : null;
            var footerButtons = new List<Selectable>();
            foreach (InventoryKitButton button in new[] { takeAll, discardAll, close })
                if (button != null && button.Interactable) footerButtons.Add(button.button);
            for (int i = 0; i < footerButtons.Count; i++)
                footerButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = lastTake,
                    selectOnLeft = i > 0 ? footerButtons[i - 1] : null,
                    selectOnRight = i + 1 < footerButtons.Count ? footerButtons[i + 1] : null
                };
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("take", InventoryLocalization.Get("inventory-v3.prompt.take", "Take"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("take-all", InventoryLocalization.Get("inventory-v3.prompt.take-all", "Take all"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("discard", InventoryLocalization.Get("inventory-v3.prompt.discard-all", "Discard all"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.prompt.close", "Close"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        /// <summary>Builds the loot popup into a screen layer.</summary>
        public static InventoryLootScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Loot", layer);
            InventoryUIKit.Stretch(root);
            var screen = root.gameObject.AddComponent<InventoryLootScreen>();
            screen.panel = InventoryUIKit.Rect("Popup", root);
            InventoryUIKit.Anchor(screen.panel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-760f, -400f), new Vector2(-120f, 400f));
            InventoryUIKit.Panel(screen.panel.gameObject, P.WithAlpha(P.Ink(theme), 0.97f), theme, true);
            InventoryUIKit.Id(screen.panel, InventoryUIIds.LootPopup);
            RectTransform rule = InventoryUIKit.Rect("Top Rule", screen.panel);
            InventoryUIKit.Anchor(rule, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            InventoryUIKit.Img(rule.gameObject, P.Accent(theme));

            screen.title = InventoryUIKit.Truncate(InventoryUIKit.Text(screen.panel, "Title", 34f, P.Accent(theme), theme, TextAlignmentOptions.BottomLeft, true));
            screen.title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            InventoryUIKit.Anchor(screen.title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -74f), new Vector2(-32f, -20f));
            screen.subtitle = InventoryUIKit.Text(screen.panel, "Subtitle", 18f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            InventoryUIKit.Anchor(screen.subtitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -104f), new Vector2(-32f, -76f));
            InventoryUIKit.Rule(screen.panel, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -117f), new Vector2(-32f, -116f));

            RectTransform listArea = InventoryUIKit.Rect("List", screen.panel);
            InventoryUIKit.Anchor(listArea, Vector2.zero, Vector2.one, new Vector2(32f, 196f), new Vector2(-32f, -130f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(listArea, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(content.gameObject, 8f);
            screen.list = content;
            screen.emptyText = InventoryUIKit.Label(listArea, "Empty", "inventory-v3.loot.empty", "Nothing left to take.", 22f, P.Muted(theme), theme,
                TextAlignmentOptions.Center);
            InventoryUIKit.Stretch(screen.emptyText.rectTransform);

            screen.projection = InventoryUIKit.Text(screen.panel, "Projection", 17f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(screen.projection.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(32f, 150f), new Vector2(-32f, 184f));
            RectTransform footer = InventoryUIKit.Rect("Footer", screen.panel);
            InventoryUIKit.Anchor(footer, Vector2.zero, new Vector2(1f, 0f), new Vector2(32f, 82f), new Vector2(-32f, 140f));
            HorizontalLayoutGroup row = InventoryUIKit.Row(footer.gameObject, 10f);
            row.childControlWidth = true;
            row.childForceExpandWidth = true;
            screen.takeAll = InventoryUIKit.Button(footer, "Take All", "inventory-v3.loot.take-all", "Take all", InventoryKitButtonRole.Primary, theme,
                -1f, 56f, InventoryUIIds.LootTakeAll, 19f);
            screen.discardAll = InventoryUIKit.Button(footer, "Discard All", "inventory-v3.loot.discard-all", "Discard all", InventoryKitButtonRole.Destructive,
                theme, -1f, 56f, InventoryUIIds.LootDiscardAll, 19f);
            screen.close = InventoryUIKit.Button(footer, "Close", "inventory-v3.loot.close", "Close", InventoryKitButtonRole.Ghost, theme,
                -1f, 56f, InventoryUIIds.LootClose, 19f);
            foreach (InventoryKitButton button in new[] { screen.takeAll, screen.discardAll, screen.close })
                button.GetComponent<LayoutElement>().flexibleWidth = 1f;

            RectTransform promptRoot = InventoryUIKit.Rect("Prompt Bar", screen.panel);
            InventoryUIKit.Place(promptRoot, Vector2.zero, Vector2.zero, new Vector2(32f, 22f), new Vector2(560f, 40f));
            promptRoot.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            screen.prompts = promptRoot.gameObject.AddComponent<InventoryPromptBar>();
            screen.prompts.Configure(theme, null);

            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
