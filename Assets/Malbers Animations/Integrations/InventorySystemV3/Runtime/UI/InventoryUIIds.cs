namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Stable <see cref="InventoryUIAnchor"/> IDs. Both production prefabs carry the same IDs for the same controls, so code
    /// and tests written against them work with either layout. Indexed IDs are one-based to match the visible labels.
    /// </summary>
    public static class InventoryUIIds
    {
        // Main inventory window
        public const string InventoryWindow = "inventory.window";
        public const string InventoryGrid = "inventory.grid";
        public const string InventoryDetails = "inventory.details";
        public const string InventoryActions = "inventory.actions";
        public const string InventoryActionHint = "inventory.action-hint";
        public const string InventorySort = "inventory.sort";
        public const string InventorySortMenu = "inventory.sort.menu";
        public const string InventoryTabs = "inventory.tabs";
        public const string ActionUse = "inventory.action.use";
        public const string ActionEquip = "inventory.action.equip";
        public const string ActionOffHand = "inventory.action.off-hand";
        public const string ActionUnequip = "inventory.action.unequip";
        public const string ActionHotbar = "inventory.action.hotbar";
        public const string ActionSplit = "inventory.action.split";
        public const string ActionDrop = "inventory.action.drop";
        public const string ActionSell = "inventory.action.sell";
        public const string ActionDelete = "inventory.action.delete";
        public static string InventoryTab(int number) => "inventory.tab." + number;
        public static string InventorySlot(int number) => "inventory.slot." + number;
        public static string SortOption(string mode) => "inventory.sort.option." + mode;

        // HUD
        public const string Hotbar = "hud.hotbar";
        public const string InteractionPrompt = "hud.interaction-prompt";
        public const string InteractionPromptTitle = "hud.interaction-prompt.title";
        public const string InteractionPromptDescription = "hud.interaction-prompt.description";
        public const string Notifications = "hud.notifications";
        public const string FirstTimeItem = "hud.first-time-item";
        public const string SafeArea = "hud.safe-area";
        public static string HotbarSlot(int number) => "hud.hotbar.slot." + number;

        // Feature screens (demo index numbers)
        public const string FeatureRoot = "feature.root";
        public const string PrototypeLauncher = "feature.launcher";
        public static string Feature(int index) => "feature." + index.ToString("00");
        public static string FeatureWindow(int index) => Feature(index) + ".window";
        public static string FeatureClose(int index) => Feature(index) + ".close";

        // Stack split and sort options
        public const string SplitPanel = "split.panel";
        public const string SplitSlider = "split.slider";
        public const string SplitConfirm = "split.confirm";
        public const string SplitCancel = "split.cancel";
        public const string SplitAmount = "split.amount";
        public const string SplitSourceQuantity = "split.source.quantity";
        public const string SplitResultQuantity = "split.result.quantity";
        public const string SplitSortOptions = "split.sort-options";

        // Chest
        public const string ChestQuantity = "chest.quantity";
        public static string ChestPlayerSlot(int number) => "chest.player.slot." + number;
        public static string ChestSlot(int number) => "chest.chest.slot." + number;
        public const string ChestWindow = "chest.window";
        public const string ChestPlayerGrid = "chest.player.grid";
        public const string ChestGrid = "chest.chest.grid";
        public const string ChestAmount = "chest.amount";
        public const string ChestTakeAll = "chest.take-all";
        public const string ChestStoreResources = "chest.store-resources";
        public const string ChestLastMove = "chest.last-move";

        // Vendor
        public const string DialogueBox = "vendor.dialogue";
        public const string DialogueBuy = "vendor.dialogue.buy";
        public const string DialogueSell = "vendor.dialogue.sell";
        public const string DialogueLeave = "vendor.dialogue.leave";
        public const string ShopQuantity = "vendor.buy.quantity";
        public const string ShopBuy = "vendor.buy.confirm";
        public const string ShopClose = "vendor.buy.close";
        public const string ShopArtwork = "vendor.buy.artwork";
        public static string ShopRow(int number) => "vendor.buy.row." + number;
        public static string ShopPayment(int number) => "vendor.buy.payment." + number;
        public const string SellConfirmSlider = "vendor.sell.confirm.slider";
        public const string SellConfirm = "vendor.sell.confirm";
        public const string SellCancel = "vendor.sell.cancel";
        public static string SellSlot(int number) => "vendor.sell.slot." + number;
        public const string DialogueAdvance = "vendor.dialogue.advance";
        public const string DialoguePortrait = "vendor.dialogue.portrait";
        public const string ShopWindow = "vendor.buy.window";
        public const string SellWindow = "vendor.sell.window";
        public const string SellSubmit = "vendor.sell.submit";
        public const string SellModal = "vendor.sell.modal";
        public const string BuybackWindow = "vendor.buyback.window";
        public const string BuybackConfirm = "vendor.buyback.confirm";
        public const string BuybackArtwork = "vendor.buyback.artwork";
        public static string BuybackRow(int number) => "vendor.buyback.row." + number;
        // Loot and wallet (production UI)
        public const string LootPopup = "loot.popup";
        public const string WalletWindow = "wallet.window";
        public static string WalletCard(int number) => "wallet.card." + number;
        public const string WalletPay = "wallet.exchange.pay";
        public const string WalletGet = "wallet.exchange.get";
        public const string WalletSwap = "wallet.exchange.swap";
        public const string WalletAmount = "wallet.exchange.amount";
        public const string WalletExchange = "wallet.exchange.confirm";
        public const string WalletHistory = "wallet.history";

        // Loot
        public const string LootTakeAll = "loot.take-all";
        public const string LootDiscardAll = "loot.discard-all";
        public const string LootClose = "loot.close";
        public static string LootTake(int number) => "loot.row." + number + ".take";

        // Upgrade popup
        public const string UpgradePopup = "modal.upgrade-popup";
    }
}
