namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One payment option for a shop entry: a currency and the price of one item in it.</summary>
    public readonly struct InventoryShopPrice
    {
        public InventoryShopPrice(string currencyId, string displayName, long amount, InventoryCurrencyDefinition currency)
            : this(currencyId, displayName, amount, currency, amount)
        {
        }

        public InventoryShopPrice(string currencyId, string displayName, long amount, InventoryCurrencyDefinition currency, long baseAmount)
        {
            CurrencyId = currencyId;
            DisplayName = displayName;
            Amount = amount;
            Currency = currency;
            BaseAmount = baseAmount;
        }

        public string CurrencyId { get; }
        public string DisplayName { get; }
        /// <summary>The price of one item as charged, after every adjustment.</summary>
        public long Amount { get; }
        /// <summary>The listed price of one item before adjustments. Equal to <see cref="Amount"/> when nothing changes it.</summary>
        public long BaseAmount { get; }
        public bool IsAdjusted => BaseAmount != Amount;
        /// <summary>The currency asset, when the project defines one (for its icon). May be null.</summary>
        public InventoryCurrencyDefinition Currency { get; }
    }
}
