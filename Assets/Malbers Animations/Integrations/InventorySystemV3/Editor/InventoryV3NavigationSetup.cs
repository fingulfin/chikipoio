using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Creates and repairs the explicit controller-navigation graph on the shipped production UI.</summary>
    public static class InventoryV3NavigationSetup
    {
        public static bool Configure(Canvas canvas)
        {
            if (canvas == null) return false;
            GameObject owner = canvas.gameObject;
            if (owner.GetComponent<InventoryUINavigationCoordinator>() == null)
                Undo.AddComponent<InventoryUINavigationCoordinator>(owner);

            Transform root = canvas.transform;

            // Main inventory: categories ↔ five-column bag ↔ actions, with bag ↔ hotbar and Sort above.
            InventoryUINavigationGroup categories = Group(root, "Inventory Window/Category Rail", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup sort = Group(root, "Inventory Window/Inventory Grid Panel", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup grid = Group(root, "Inventory Window/Inventory Grid Panel/Slot Grid", InventoryUINavigationLayout.Grid, 5);
            InventoryUINavigationGroup gridPager = Group(root, "Inventory Window/Inventory Grid Panel/Slot Grid/Inventory Pager", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup sortMenu = Group(root, "Inventory Window/Inventory Grid Panel/Sort Dropdown Menu", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup actions = Group(root, "Inventory Window/Item Details Panel/Primary Action Grid",
                InventoryUINavigationLayout.Grid, 2, true, true);
            InventoryUINavigationGroup hotbar = Group(root, "Hotbar", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup hotbarPager = Group(root, "Hotbar/Hotbar Pager", InventoryUINavigationLayout.HorizontalRow, 1);
            Selectable close = SelectableAt(root, "Inventory Window/Header/Close Button");
            Selectable sortButton = SelectableAt(root, "Inventory Window/Inventory Grid Panel/Sort Button");

            Edges(categories, close, null, null, null, null, null, null, grid);
            Edges(sort, close, null, categories != null ? First(categories) : null, actions != null ? First(actions) : null,
                null, grid, null, null);
            Edges(grid, sortButton, hotbar != null ? First(hotbar) : null, null, null, sort, hotbar, categories, actions);
            Edges(actions, close, hotbar != null ? First(hotbar) : null, null, null, null, hotbar, grid, null);
            Edges(hotbar, grid != null ? First(grid) : null, null, null, null, grid, null, null, null);
            Edges(gridPager, grid != null ? First(grid) : null, hotbar != null ? First(hotbar) : null, null, null);
            Edges(hotbarPager, hotbar != null ? First(hotbar) : null, null, null, null);
            Edges(sortMenu, sortButton, sortButton, null, null);
            ConfigureSingle(close, null, categories != null ? First(categories) : sortButton, null, sortButton);
            owner.GetComponent<InventoryWindowController>()?.EditorConfigureActionFocus(
                owner.GetComponent<InventoryUIFocusController>(), actions);

            // General feature and action screens.
            WindowWithPrimary(root, "V3 Feature Mockups/00 Feature Coverage Index/Window", "", InventoryUINavigationLayout.VerticalList, 1);
            WindowWithPrimary(root, "V3 Feature Mockups/01 Item Actions and States/Window", "Context Actions", InventoryUINavigationLayout.Grid, 2);

            Transform splitWindow = At(root, "V3 Feature Mockups/02 Sorting and Stack Split/Window");
            InventoryUINavigationGroup splitSort = Group(splitWindow, "Sort Options", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup splitControls = Group(splitWindow, "Stack Split", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup splitChrome = Group(splitWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(splitSort, CloseAt(splitWindow), null, null, splitControls != null ? First(splitControls) : null, null, null, null, splitControls);
            Edges(splitControls, CloseAt(splitWindow), null, splitSort != null ? First(splitSort) : null, null, null, null, splitSort, null);
            Edges(splitChrome, null, null, null, null, null, splitControls);

            // Chest: up/down moves through each pane; left/right maps the same visible slot across panes.
            Transform chestWindow = At(root, "V3 Feature Mockups/03 Chest Storage/Window");
            InventoryUINavigationGroup player = Group(chestWindow, "Player Inventory", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup chest = Group(chestWindow, "Chest Inventory", InventoryUINavigationLayout.VerticalList, 1);
            Group(chestWindow, "Player Inventory/Player Inventory Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            Group(chestWindow, "Chest Inventory/Chest Inventory Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup chestChrome = Group(chestWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Selectable transfer = SelectableAt(chestWindow, "Transfer Quantity Slider");
            Edges(player, CloseAt(chestWindow), transfer, null, null, null, null, null, chest);
            Edges(chest, CloseAt(chestWindow), transfer, null, null, null, null, player, null);
            Edges(chestChrome, null, null, null, null, player, null);

            // Shop and dialogue.
            Transform shopWindow = At(root, "V3 Feature Mockups/04 Shop Purchase/Window");
            InventoryUINavigationGroup shopList = Group(shopWindow, "Shop List", InventoryUINavigationLayout.VerticalList, 1);
            Group(shopWindow, "Shop List/Shop Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup purchase = Group(shopWindow, "Purchase Details", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup shopChrome = Group(shopWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(shopList, CloseAt(shopWindow), null, null, null, null, null, null, purchase);
            Edges(purchase, CloseAt(shopWindow), null, null, null, null, null, shopList, null);
            Edges(shopChrome, null, null, null, null, null, shopList);
            // BUY / SELL / LEAVE sit horizontally, so navigate them left/right. The big dialogue-text button is not a
            // navigation target and is excluded (nav = None) so it does not join the row or steal initial focus.
            DisableNavigation(At(root, "V3 Feature Mockups/05 Shop Dialogue/Window/Dialogue Box/Dialogue"));
            WindowWithPrimary(root, "V3 Feature Mockups/05 Shop Dialogue/Window", "Dialogue Box", InventoryUINavigationLayout.HorizontalRow, 1);

            // Cooking.
            Transform cookingWindow = At(root, "V3 Feature Mockups/06 Cooking and Recipes/Window");
            InventoryUINavigationGroup recipes = Group(cookingWindow, "Recipe List", InventoryUINavigationLayout.VerticalList, 1);
            Group(cookingWindow, "Recipe List/Recipe Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            // Recipe Details now holds a vertical run of controls (quantity slider, Cook, Cook Max) after the +/-
            // buttons were replaced by the slider — a vertical list navigates them cleanly.
            InventoryUINavigationGroup recipeDetails = Group(cookingWindow, "Recipe Details", InventoryUINavigationLayout.VerticalList, 1);
            Group(cookingWindow, "Recipe Details/Ingredient Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup progress = Group(cookingWindow, "Cooking Progress", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup cookingChrome = Group(cookingWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(recipes, CloseAt(cookingWindow), progress != null ? First(progress) : null, null, null, null, progress, null, recipeDetails);
            Edges(recipeDetails, CloseAt(cookingWindow), progress != null ? First(progress) : null, null, null, null, progress, recipes, null);
            Edges(progress, recipeDetails != null ? First(recipeDetails) : recipes != null ? First(recipes) : null, null, null, null,
                recipeDetails, null, recipes, null);
            Edges(cookingChrome, null, null, null, null, null, recipes);

            // Loot, wallet, notifications and hotbar management.
            Transform lootWindow = At(root, "V3 Feature Mockups/07 Loot Popup/Window");
            InventoryUINavigationGroup loot = Group(lootWindow, "Loot List", InventoryUINavigationLayout.VerticalList, 1);
            Group(lootWindow, "Loot List/Loot Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup lootActions = Group(lootWindow, "Loot Actions", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup lootChrome = Group(lootWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(loot, CloseAt(lootWindow), lootActions != null ? First(lootActions) : null, null, null, null, lootActions, null, null);
            Edges(lootActions, loot != null ? First(loot) : null, null, null, null, loot, null, null, null);
            Edges(lootChrome, null, null, null, null, null, loot);
            WindowWithPrimary(root, "V3 Feature Mockups/08 Currency Wallet/Window", "Currency Panel", InventoryUINavigationLayout.VerticalList, 1);
            WindowWithPrimary(root, "V3 Feature Mockups/09 Notifications/Window", "", InventoryUINavigationLayout.VerticalList, 1);
            Transform hotbarWindow = At(root, "V3 Feature Mockups/10 Hotbar Item States/Window");
            InventoryUINavigationGroup hotbarManagement = Group(hotbarWindow, "Hotbar", InventoryUINavigationLayout.HorizontalRow, 1);
            Group(hotbarWindow, "Hotbar/Hotbar Management Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup hotbarChrome = Group(hotbarWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(hotbarManagement, CloseAt(hotbarWindow), null, null, null);
            Edges(hotbarChrome, null, null, null, null, null, hotbarManagement);
            WindowWithPrimary(root, "V3 Feature Mockups/11 Developer Save Load/Window", "Developer Tools", InventoryUINavigationLayout.HorizontalRow, 1);

            // Selling: grid ↔ quantity/confirmation. Slider remains horizontal so left/right changes its value;
            // explicit up/down enters and exits it through the vertical confirmation group.
            Transform sellWindow = At(root, "V3 Feature Mockups/12 Sell Mode and Confirmation/Window");
            InventoryUINavigationGroup sellGrid = Group(sellWindow, "Sell Inventory", InventoryUINavigationLayout.Grid, 4);
            Group(sellWindow, "Sell Inventory/Sell Inventory Pages", InventoryUINavigationLayout.HorizontalRow, 1);
            InventoryUINavigationGroup sellConfirm = Group(sellWindow, "Confirm Sale", InventoryUINavigationLayout.VerticalList, 1);
            InventoryUINavigationGroup sellChrome = Group(sellWindow, "", InventoryUINavigationLayout.VerticalList, 1);
            Edges(sellGrid, CloseAt(sellWindow), null, null, null, null, null, null, sellConfirm);
            Edges(sellConfirm, CloseAt(sellWindow), null, null, null, null, null, sellGrid, null);
            Edges(sellChrome, null, null, null, null, null, sellGrid);
            WindowWithPrimary(root, "V3 Feature Mockups/13 Pickup and Locked States/Window", "", InventoryUINavigationLayout.VerticalList, 1);

            owner.GetComponent<InventoryUINavigationCoordinator>()?.RebuildNow();
            EditorUtility.SetDirty(owner);
            return true;
        }

        // Marks a control as non-navigable so navigation groups skip it (their CollectItems ignores Navigation.None).
        private static void DisableNavigation(Transform target)
        {
            Selectable selectable = target != null ? target.GetComponent<Selectable>() : null;
            if (selectable == null) return;
            Navigation navigation = selectable.navigation;
            navigation.mode = Navigation.Mode.None;
            selectable.navigation = navigation;
            EditorUtility.SetDirty(selectable);
        }

        private static void WindowWithPrimary(Transform canvas, string windowPath, string primaryPath,
            InventoryUINavigationLayout layout, int columns)
        {
            Transform window = At(canvas, windowPath);
            if (window == null) return;
            InventoryUINavigationGroup primary = Group(window, primaryPath, layout, columns);
            InventoryUINavigationGroup chrome = primaryPath.Length == 0 ? primary : Group(window, "", InventoryUINavigationLayout.VerticalList, 1);
            Selectable close = CloseAt(window);
            if (primary != null) Edges(primary, close, null, null, null);
            if (chrome != null && chrome != primary) Edges(chrome, null, null, null, null, null, primary);
        }

        private static InventoryUINavigationGroup Group(Transform root, string path,
            InventoryUINavigationLayout layout, int columns, bool wrap = false, bool trap = false)
        {
            Transform target = string.IsNullOrEmpty(path) ? root : At(root, path);
            if (target == null) return null;
            InventoryUINavigationGroup group = target.GetComponent<InventoryUINavigationGroup>();
            if (group == null) group = Undo.AddComponent<InventoryUINavigationGroup>(target.gameObject);
            group.EditorConfigure(layout, columns, target as RectTransform, wrap, trap);
            group.Rebuild();
            EditorUtility.SetDirty(group);
            return group;
        }

        private static void Edges(InventoryUINavigationGroup group, Selectable up, Selectable down,
            Selectable left, Selectable right, InventoryUINavigationGroup upGroup = null,
            InventoryUINavigationGroup downGroup = null, InventoryUINavigationGroup leftGroup = null,
            InventoryUINavigationGroup rightGroup = null)
        {
            if (group == null) return;
            group.EditorConfigureEdges(up, down, left, right, upGroup, downGroup, leftGroup, rightGroup);
            EditorUtility.SetDirty(group);
        }

        private static Selectable First(InventoryUINavigationGroup group)
        {
            if (group == null) return null;
            group.Rebuild();
            return group.Items.Count > 0 ? group.Items[0] : null;
        }

        private static void ConfigureSingle(Selectable selectable, Selectable up, Selectable down,
            Selectable left, Selectable right)
        {
            if (selectable == null) return;
            selectable.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right
            };
            EditorUtility.SetDirty(selectable);
        }

        private static Transform At(Transform root, string path) => root != null ? root.Find(path) : null;
        private static Selectable SelectableAt(Transform root, string path) => At(root, path)?.GetComponent<Selectable>();
        private static Selectable CloseAt(Transform window) => SelectableAt(window, "Close Button");
    }
}
