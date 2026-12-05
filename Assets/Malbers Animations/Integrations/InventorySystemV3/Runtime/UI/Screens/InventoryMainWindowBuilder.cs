using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Builds the production UI (v2) main inventory window: header tabs with counts, a 6 × 5 slot grid with a sort menu,
    /// carry weight and wallet, the item detail panel, and the eight item actions with their reason line.
    /// </summary>
    public static class InventoryMainWindowBuilder
    {
        public const float CellSize = 100f;
        public const float CellGap = 10f;
        public const int Columns = 6;
        public const int Rows = 5;
        public const float GridLeft = 34f;
        public const float DetailLeft = 752f;

        public static readonly InventorySortMode[] SortModes =
        {
            InventorySortMode.NameAscending, InventorySortMode.NameDescending, InventorySortMode.CategoryThenName,
            InventorySortMode.RarityDescending, InventorySortMode.QuantityDescending, InventorySortMode.WeightDescending,
            InventorySortMode.NewestFirst
        };

        private static readonly string[] SortIds = { "name", "name-descending", "type", "rarity", "quantity", "weight", "newest" };

        private static readonly (string key, string fallback, string id)[] Tabs =
        {
            ("inventory-v3.tab.general", "General", InventoryUIIds.InventoryTab(1)),
            ("inventory-v3.tab.weapons", "Weapons", InventoryUIIds.InventoryTab(2)),
            ("inventory-v3.tab.armour", "Armour", InventoryUIIds.InventoryTab(3)),
            ("inventory-v3.tab.resources", "Resources", InventoryUIIds.InventoryTab(4)),
            ("inventory-v3.tab.key-items", "Key Items", InventoryUIIds.InventoryTab(5))
        };

        private static readonly (string key, string fallback, string id)[] ActionLabels =
        {
            ("inventory-v3.action.use", "Use", InventoryUIIds.ActionUse),
            ("inventory-v3.action.equip", "Equip", InventoryUIIds.ActionEquip),
            ("inventory-v3.action.off-hand", "Off Hand", InventoryUIIds.ActionOffHand),
            ("inventory-v3.action.hotbar", "Add to Hotbar", InventoryUIIds.ActionHotbar),
            ("inventory-v3.action.split", "Split Stack", InventoryUIIds.ActionSplit),
            ("inventory-v3.action.drop", "Drop", InventoryUIIds.ActionDrop),
            ("inventory-v3.action.sell", "Sell", InventoryUIIds.ActionSell),
            ("inventory-v3.action.delete", "Delete", InventoryUIIds.ActionDelete)
        };

        /// <summary>Builds the window into <paramref name="root"/> and returns its screen, with slot views ready for the inventory controller.</summary>
        public static InventoryMainWindowScreen Build(RectTransform root, InventoryUITheme theme, out InventorySlotView[] slotViews,
            out InventorySortDropdownController sort, out InventoryUINavigationGroup actionGroup)
        {
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.window.title", "Inventory",
                new Vector2(1560f, 860f), InventoryUIIds.InventoryWindow);
            InventoryUIKit.Id(window.window, InventoryUIIds.InventoryWindow + ".panel");
            foreach ((string key, string fallback, string id) in Tabs) InventoryUIKit.Tab(window, key, fallback, id);
            InventoryUIKit.Id(window.tabsRoot, InventoryUIIds.InventoryTabs);
            RectTransform body = window.body;

            // Toolbar: grid label and the sort button.
            float gridWidth = Columns * CellSize + (Columns - 1) * CellGap;
            RectTransform toolbar = InventoryUIKit.Rect("Toolbar", body);
            InventoryUIKit.Anchor(toolbar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(GridLeft, -62f), new Vector2(GridLeft + gridWidth, -16f));
            TMP_Text gridLabel = InventoryUIKit.Eyebrow(toolbar, "Grid Label", null, "Backpack · General · page 1 / 1", theme);
            InventoryUIKit.Anchor(gridLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-300f, 0f));
            InventoryUIKit.Truncate(gridLabel);
            gridLabel.fontStyle = FontStyles.Bold;
            InventoryKitButton sortButton = InventoryUIKit.Button(toolbar, "Sort Button", "inventory-v3.sort.button", "Sort",
                InventoryKitButtonRole.Secondary, theme, 290f, 46f, InventoryUIIds.InventorySort, 18f);
            InventoryUIKit.Place((RectTransform)sortButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(290f, 46f));
            sortButton.label.alignment = TextAlignmentOptions.MidlineLeft;
            TMP_Text sortValue = InventoryUIKit.Text(sortButton.transform, "Value", 18f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Inset(sortValue.rectTransform, 70f, 0f, 16f, 0f);

            // Grid.
            RectTransform grid = InventoryUIKit.Rect("Slot Grid", body);
            InventoryUIKit.Anchor(grid, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(GridLeft, -76f - Rows * CellSize - (Rows - 1) * CellGap), new Vector2(GridLeft + gridWidth, -76f));
            InventoryUIKit.Grid(grid.gameObject, CellSize, CellGap, Columns);
            InventoryUIKit.Id(grid, InventoryUIIds.InventoryGrid);
            int count = Columns * Rows;
            var cells = new InventoryKitSlot[count];
            slotViews = new InventorySlotView[count];
            for (int i = 0; i < count; i++)
            {
                cells[i] = InventoryUIKit.Slot(grid, theme, CellSize, "Slot " + (i + 1).ToString("00"), InventoryUIIds.InventorySlot(i + 1));
                slotViews[i] = cells[i].gameObject.AddComponent<InventorySlotView>();
                slotViews[i].ConfigureKit(i, cells[i].GetComponent<Button>(), cells[i]);
            }
            var gridGroup = grid.gameObject.AddComponent<InventoryUINavigationGroup>();
            gridGroup.Configure(InventoryUINavigationLayout.Grid, Columns);

            // Footer: carry weight and wallet.
            RectTransform footer = InventoryUIKit.Rect("Footer", body);
            InventoryUIKit.Anchor(footer, Vector2.zero, Vector2.zero, new Vector2(GridLeft, 16f), new Vector2(GridLeft + gridWidth, 100f));
            TMP_Text carryLabel = InventoryUIKit.Label(footer, "Carry Label", "inventory-v3.window.carry", "Carry weight", 18f, P.Muted(theme), theme);
            InventoryUIKit.Anchor(carryLabel.rectTransform, new Vector2(0f, 0.55f), new Vector2(0f, 1f), Vector2.zero, new Vector2(150f, 0f));
            RectTransform track = InventoryUIKit.Rect("Carry Bar", footer);
            InventoryUIKit.Anchor(track, new Vector2(0f, 0.7f), new Vector2(1f, 0.7f), new Vector2(160f, -4f), new Vector2(-200f, 4f));
            InventoryUIKit.Panel(track.gameObject, P.Lift(theme), theme);
            RectTransform fill = InventoryUIKit.Rect("Fill", track);
            InventoryUIKit.Anchor(fill, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            InventoryUIKit.Img(fill.gameObject, P.Gain(theme));
            TMP_Text carryValue = InventoryUIKit.Text(footer, "Carry Value", 18f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Anchor(carryValue.rectTransform, new Vector2(1f, 0.55f), Vector2.one, new Vector2(-190f, 0f), Vector2.zero);
            carryValue.richText = true;
            RectTransform wallet = InventoryUIKit.Rect("Wallet", footer);
            InventoryUIKit.Anchor(wallet, Vector2.zero, new Vector2(1f, 0.45f), Vector2.zero, Vector2.zero);
            InventoryUIKit.Row(wallet.gameObject, 22f);

            InventoryUIKit.VerticalRule(body, theme, DetailLeft - 34f, 22f, 16f);

            // Details and actions.
            RectTransform detailArea = InventoryUIKit.Rect("Detail Area", body);
            InventoryUIKit.Anchor(detailArea, Vector2.zero, Vector2.one, new Vector2(DetailLeft, 262f), new Vector2(-40f, -22f));
            // The details scroll (mouse wheel, right stick) and clip, so a long item never runs into the actions below.
            ScrollRect detailScroll = InventoryUIKit.ScrollArea(detailArea, "Detail Scroll", theme, out RectTransform detailContent);
            InventoryUIKit.Stretch((RectTransform)detailScroll.transform);
            VerticalLayoutGroup detailColumn = detailContent.gameObject.AddComponent<VerticalLayoutGroup>();
            detailColumn.childControlWidth = detailColumn.childControlHeight = true;
            detailColumn.childForceExpandWidth = true;
            detailColumn.childForceExpandHeight = false;
            detailColumn.padding = new RectOffset(0, 12, 0, 8);
            detailScroll.gameObject.AddComponent<InventoryKitStickScroll>().scroll = detailScroll;
            InventoryKitDetail detail = InventoryUIKit.Detail(detailContent, theme, 96f, InventoryUIIds.InventoryDetails);
            InventoryUIKit.VerticalScrollbar(detailScroll, theme);

            // Station shortcuts: shown only while a station offering the tab is in range.
            RectTransform shortcutRow = InventoryUIKit.Rect("Station Shortcuts", detail.transform);
            InventoryUIKit.Fixed(shortcutRow.gameObject, -1f, 40f);
            InventoryUIKit.Row(shortcutRow.gameObject, 8f);
            TMP_Text atStation = InventoryUIKit.Eyebrow(shortcutRow, "Label", "inventory-v3.window.at-station", "At a station", theme);
            InventoryUIKit.Fixed(atStation.gameObject, 170f, 40f);
            string[] shortcutLabels = { "Enhance", "Socket", "Enchant", "Repair", "Salvage" };
            var shortcuts = new InventoryKitButton[shortcutLabels.Length];
            for (int i = 0; i < shortcuts.Length; i++)
                shortcuts[i] = InventoryUIKit.Button(shortcutRow, shortcutLabels[i], "inventory-v3.station.tab." + shortcutLabels[i].ToLowerInvariant(),
                    shortcutLabels[i], InventoryKitButtonRole.Ghost, theme, 110f, 38f, "inventory.station." + shortcutLabels[i].ToLowerInvariant(), 16f);
            shortcutRow.gameObject.SetActive(false);

            RectTransform actionsArea = InventoryUIKit.Rect("Actions", body);
            InventoryUIKit.Anchor(actionsArea, Vector2.zero, new Vector2(1f, 0f), new Vector2(DetailLeft, 16f), new Vector2(-40f, 250f));
            InventoryUIKit.Rule(actionsArea, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -1f), Vector2.zero);
            TMP_Text actionsLabel = InventoryUIKit.Eyebrow(actionsArea, "Label", "inventory-v3.window.actions", "Actions", theme);
            InventoryUIKit.Anchor(actionsLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -54f), new Vector2(0f, -16f));
            RectTransform actionGrid = InventoryUIKit.Rect("Action Grid", actionsArea);
            InventoryUIKit.Anchor(actionGrid, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -176f), new Vector2(0f, -60f));
            GridLayoutGroup actionLayout = actionGrid.gameObject.AddComponent<GridLayoutGroup>();
            actionLayout.cellSize = new Vector2((1560f - DetailLeft - 40f - 3 * 8f) / 4f, 54f);
            actionLayout.spacing = new Vector2(8f, 8f);
            actionLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            actionLayout.constraintCount = 4;
            InventoryUIKit.Id(actionGrid, InventoryUIIds.InventoryActions);
            var actions = new InventoryKitButton[ActionLabels.Length];
            for (int i = 0; i < ActionLabels.Length; i++)
            {
                (string key, string fallback, string id) = ActionLabels[i];
                actions[i] = InventoryUIKit.Button(actionGrid, fallback + " Button", key, fallback,
                    i == (int)InventoryItemActionKind.Delete ? InventoryKitButtonRole.Destructive : InventoryKitButtonRole.Secondary,
                    theme, -1f, 54f, id, 19f);
            }
            actionGroup = actionGrid.gameObject.AddComponent<InventoryUINavigationGroup>();
            actionGroup.Configure(InventoryUINavigationLayout.Grid, 4, null, true, true);
            TMP_Text reason = InventoryUIKit.Text(actionsArea, "Reason", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            InventoryUIKit.Anchor(reason.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 56f));
            reason.textWrappingMode = TextWrappingModes.Normal;
            reason.richText = true;
            gridGroup.SetExternalGroups(null, null, null, actionGroup);
            actionGroup.SetExternalGroups(null, null, gridGroup, null);

            // Sort menu, drawn over the grid.
            RectTransform menu = InventoryUIKit.Rect("Sort Menu", body);
            InventoryUIKit.Place(menu, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(GridLeft + gridWidth, -66f),
                new Vector2(290f, SortModes.Length * 46f + 12f));
            InventoryUIKit.Panel(menu.gameObject, P.Ink(theme), theme, true);
            InventoryUIKit.Outline(menu, "Border", P.Rule(theme), theme);
            VerticalLayoutGroup menuLayout = InventoryUIKit.Column(menu.gameObject, 2f);
            menuLayout.padding = new RectOffset(6, 6, 6, 6);
            InventoryUIKit.Id(menu, InventoryUIIds.InventorySortMenu);
            var options = new Button[SortModes.Length];
            for (int i = 0; i < SortModes.Length; i++)
            {
                InventoryKitButton option = InventoryUIKit.Button(menu, "Sort " + SortIds[i], "inventory-v3.sort." + SortIds[i],
                    InventoryMainWindowScreen.SortLabel(SortModes[i]), InventoryKitButtonRole.Quiet, theme, -1f, 44f,
                    InventoryUIIds.SortOption(SortIds[i]), 18f);
                option.label.alignment = TextAlignmentOptions.MidlineLeft;
                options[i] = option.button;
            }
            var menuGroup = menu.gameObject.AddComponent<InventoryUINavigationGroup>();
            menuGroup.Configure(InventoryUINavigationLayout.VerticalList, 1, null, false, true);
            sort = root.gameObject.AddComponent<InventorySortDropdownController>();
            sort.Configure(null, sortButton.button, menu.gameObject, options, SortModes);
            menu.gameObject.SetActive(false);

            var screen = root.gameObject.AddComponent<InventoryMainWindowScreen>();
            screen.Configure(window, theme, cells, gridLabel, sortButton, sortValue, fill, carryValue, wallet, detail, actions, reason);
            screen.ConfigureShortcuts(shortcutRow, shortcuts);
            InventoryKitButton loadoutButton = InventoryUIKit.Button(window.headerRight, "Loadout Button", "inventory-v3.window.loadout",
                "Loadout", InventoryKitButtonRole.Ghost, theme, 150f, 46f, "inventory.open-loadout", 18f);
            loadoutButton.button.navigation = new Navigation { mode = Navigation.Mode.None };
            screen.ConfigureLoadout(null, loadoutButton);
            // Controls sits at the right end of the prompt strip.
            Transform strip = window.window.Find("Prompt Strip");
            InventoryKitButton controlsButton = InventoryUIKit.Button(strip != null ? strip : window.window, "Controls Button",
                "inventory-v3.window.controls", "Controls", InventoryKitButtonRole.Ghost, theme, 150f, 40f, "inventory.open-controls", 17f);
            InventoryUIKit.Place((RectTransform)controlsButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(150f, 40f));
            controlsButton.button.navigation = new Navigation { mode = Navigation.Mode.None };
            screen.ConfigureControls(null, controlsButton);
            InventoryKitButton featuresButton = InventoryUIKit.Button(strip != null ? strip : window.window, "Features Button",
                "inventory-v3.window.features", "Features", InventoryKitButtonRole.Quiet, theme, 130f, 40f, "inventory.open-features", 17f);
            InventoryUIKit.Place((RectTransform)featuresButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-194f, 0f), new Vector2(130f, 40f));
            featuresButton.button.navigation = new Navigation { mode = Navigation.Mode.None };
            screen.ConfigureFeatureIndex(featuresButton);
            return screen;
        }
    }
}
