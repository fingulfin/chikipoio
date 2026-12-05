namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryVendorOperationCode
    {
        Success,
        InvalidRequest,
        InsufficientFunds,
        InventoryFull,
        ItemUnavailable,
        NotSellable
    }

    public readonly struct InventoryVendorOperationResult
    {
        public InventoryVendorOperationResult(
            InventoryVendorOperationCode code,
            int quantity,
            long currencyChanged,
            string message)
        {
            Code = code;
            Quantity = quantity;
            CurrencyChanged = currencyChanged;
            Message = message ?? string.Empty;
        }

        public InventoryVendorOperationCode Code { get; }
        public int Quantity { get; }
        public long CurrencyChanged { get; }
        public string Message { get; }
        public bool Succeeded => Code == InventoryVendorOperationCode.Success;
    }

    public sealed class InventoryVendorService
    {
        public InventoryVendorOperationResult Purchase(
            InventoryItemDefinition definition,
            int quantity,
            InventoryCurrency currency,
            InventoryCurrencyWallet wallet,
            InventoryContainer inventory)
        {
            if (definition == null || quantity <= 0 || wallet == null || inventory == null)
            {
                return Failure(InventoryVendorOperationCode.InvalidRequest, "A valid purchase request is required.");
            }

            long price = InventoryCurrencyRules.ConvertGoldPrice(definition.BuyPriceGold, currency) * quantity;
            if (!wallet.CanAfford(currency, price))
            {
                return Failure(InventoryVendorOperationCode.InsufficientFunds, "The wallet cannot afford this purchase.");
            }

            if (inventory.GetAddableQuantity(definition) < quantity)
            {
                return Failure(InventoryVendorOperationCode.InventoryFull, "The inventory cannot hold the full purchase.");
            }

            if (price > 0 && !wallet.TrySpend(currency, price))
            {
                return Failure(InventoryVendorOperationCode.InsufficientFunds, "The wallet balance changed before purchase.");
            }

            InventoryOperationResult add = inventory.Add(definition, quantity);
            if (!add.Succeeded || add.QuantityChanged != quantity)
            {
                if (price > 0) wallet.Add(currency, price);
                if (add.QuantityChanged > 0)
                {
                    inventory.Remove(definition.ItemId, add.QuantityChanged);
                }

                return Failure(InventoryVendorOperationCode.InventoryFull, "Purchase was rolled back because inventory changed.");
            }

            return new InventoryVendorOperationResult(
                InventoryVendorOperationCode.Success, quantity, -price, string.Empty);
        }

        public InventoryVendorOperationResult Sell(
            InventoryItemDefinition definition,
            int quantity,
            InventoryCurrency currency,
            InventoryCurrencyWallet wallet,
            InventoryContainer inventory)
        {
            if (definition == null || quantity <= 0 || wallet == null || inventory == null)
            {
                return Failure(InventoryVendorOperationCode.InvalidRequest, "A valid sale request is required.");
            }

            if (!definition.Sellable)
            {
                return Failure(InventoryVendorOperationCode.NotSellable, "This item cannot be sold.");
            }

            if (inventory.GetTotalQuantity(definition.ItemId) < quantity)
            {
                return Failure(InventoryVendorOperationCode.ItemUnavailable, "The requested sale quantity is unavailable.");
            }

            long proceeds = InventoryCurrencyRules.ConvertGoldPrice(definition.SellPriceGold, currency) * quantity;
            InventoryOperationResult remove = inventory.Remove(definition.ItemId, quantity);
            if (!remove.Succeeded || !wallet.Add(currency, proceeds))
            {
                if (remove.Succeeded)
                {
                    inventory.Add(definition, quantity);
                }

                return Failure(InventoryVendorOperationCode.InvalidRequest, "Sale could not be completed safely.");
            }

            return new InventoryVendorOperationResult(
                InventoryVendorOperationCode.Success, quantity, proceeds, string.Empty);
        }

        private static InventoryVendorOperationResult Failure(InventoryVendorOperationCode code, string message)
        {
            return new InventoryVendorOperationResult(code, 0, 0, message);
        }
    }
}
