namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One line of a shopping cart: a vendor stock entry, how many, and the currency chosen for it.</summary>
    public readonly struct InventoryCartLine
    {
        public InventoryCartLine(int entryIndex, int quantity, string currencyId)
        {
            EntryIndex = entryIndex;
            Quantity = quantity;
            CurrencyId = currencyId ?? string.Empty;
        }

        public int EntryIndex { get; }
        public int Quantity { get; }
        /// <summary>The currency chosen when the line was added ("pay with one" entries); "costs all" entries pay every currency.</summary>
        public string CurrencyId { get; }

        public InventoryCartLine WithQuantity(int quantity) => new InventoryCartLine(EntryIndex, quantity, CurrencyId);
    }
}
