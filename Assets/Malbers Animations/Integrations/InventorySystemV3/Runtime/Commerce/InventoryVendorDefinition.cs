using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryCurrencyRequirementMode
    {
        Any,
        All
    }

    /// <summary>When a stock entry refills.</summary>
    public enum InventoryRestockRule
    {
        /// <summary>Never. Sold out stays sold out.</summary>
        None,
        /// <summary>On a timer (see the vendor's restock clock).</summary>
        Every,
        /// <summary>Only when something calls <see cref="InventoryVendor.Restock"/>, for example when the player sleeps.</summary>
        Manual
    }

    /// <summary>How much a restock adds.</summary>
    public enum InventoryRestockMode
    {
        /// <summary>Back to the entry's initial stock.</summary>
        RefillToInitial,
        /// <summary>A fixed amount, never above the initial stock.</summary>
        AddAmount
    }

    [Serializable]
    public sealed class InventoryCurrencyPrice
    {
        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField, Min(0)] private long amount;

        public InventoryCurrencyDefinition Currency => currency;
        public long Amount => Math.Max(0, amount);

        public InventoryCurrencyPrice(InventoryCurrencyDefinition definition, long value)
        {
            currency = definition;
            amount = Math.Max(0, value);
        }
    }

    [Serializable]
    public sealed class InventoryVendorEntryDefinition
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(-1)] private int initialStock = -1;
        [SerializeField] private InventoryCurrencyRequirementMode requirementMode;
        [SerializeField] private List<InventoryCurrencyPrice> prices = new List<InventoryCurrencyPrice>();
        [Tooltip("Per-vendor sell price (in gold) paid to the player for this item. 0 (or less) means fall back to the item's own SellPriceGold; any value > 0 overrides it. (Kept as 0-means-fallback so it stays correct on vendor assets serialized before this field existed, which Unity fills with 0.)")]
        [SerializeField, Min(0)] private long sellPriceGold = 0;
        [Tooltip("When this entry refills. None keeps today's behaviour: sold out stays sold out.")]
        [SerializeField] private InventoryRestockRule restock = InventoryRestockRule.None;
        [Tooltip("Seconds between restocks when Restock is Every (on the vendor's restock clock). 3600 is one hour.")]
        [InventoryShowIf(nameof(restock), InventoryRestockRule.Every)]
        [SerializeField, Min(1f)] private float restockIntervalSeconds = 3600f;
        [InventoryShowIf(nameof(restock), InventoryRestockRule.None, Not = true)]
        [SerializeField] private InventoryRestockMode restockMode = InventoryRestockMode.RefillToInitial;
        [Tooltip("How many a restock adds when the mode is Add Amount (never above the initial stock).")]
        [InventoryShowIf(nameof(restock), InventoryRestockRule.None, Not = true)]
        [InventoryShowIf(nameof(restockMode), InventoryRestockMode.AddAmount)]
        [SerializeField, Min(1)] private int restockAmount = 1;

        public InventoryItemDefinition Item => item;
        public InventoryRestockRule Restock => restock;
        public float RestockIntervalSeconds => Mathf.Max(1f, restockIntervalSeconds);
        public InventoryRestockMode RestockMode => restockMode;
        public int RestockAmount => Mathf.Max(1, restockAmount);
        /// <summary>True when this entry refills at all (finite stock with a rule other than None).</summary>
        public bool Restocks => initialStock >= 0 && restock != InventoryRestockRule.None;
        public int InitialStock => initialStock;
        public InventoryCurrencyRequirementMode RequirementMode => requirementMode;
        public IReadOnlyList<InventoryCurrencyPrice> Prices => prices;
        /// <summary>Vendor sell-price override in gold, or -1 to use the item's own fallback.</summary>
        public long SellPriceGold => sellPriceGold;

        public InventoryVendorEntryDefinition(
            InventoryItemDefinition definition,
            int stockCount,
            InventoryCurrencyRequirementMode mode,
            IEnumerable<InventoryCurrencyPrice> entryPrices,
            long sellGold = 0)
        {
            item = definition;
            initialStock = Mathf.Max(-1, stockCount);
            requirementMode = mode;
            prices = entryPrices != null
                ? new List<InventoryCurrencyPrice>(entryPrices)
                : new List<InventoryCurrencyPrice>();
            sellPriceGold = Math.Max(0, sellGold);
        }

#if UNITY_EDITOR
        public void EditorSetRestock(InventoryRestockRule rule, float intervalSeconds = 3600f,
            InventoryRestockMode mode = InventoryRestockMode.RefillToInitial, int amount = 1)
        {
            restock = rule;
            restockIntervalSeconds = Mathf.Max(1f, intervalSeconds);
            restockMode = mode;
            restockAmount = Mathf.Max(1, amount);
        }
#endif
    }

    [CreateAssetMenu(fileName = "Inventory Vendor", menuName = "Malbers/Inventory V3/Vendor")]
    public sealed class InventoryVendorDefinition : ScriptableObject
    {
        [SerializeField] private string vendorId;
        [SerializeField] private string displayName = "Vendor";
        [Tooltip("Optional. Shown in the vendor dialogue's portrait frame. Without it the frame shows the name's initial.")]
        [SerializeField] private Sprite portrait;
        [SerializeField] private List<InventoryVendorEntryDefinition> stock = new List<InventoryVendorEntryDefinition>();

        [Header("Rates")]
        [Tooltip("Percent added to every buy price at this vendor. 10 makes things 10% dearer; −10 makes them 10% cheaper. 0 keeps the listed prices.")]
        [SerializeField, Range(-90f, 500f)] private float buyMarkupPercent;
        [Tooltip("Percent added to what this vendor pays when the player sells. 10 pays 10% more; −25 pays 25% less. 0 keeps the listed prices.")]
        [SerializeField, Range(-100f, 500f)] private float sellRatePercent;

        public string VendorId => vendorId;
        public string DisplayName => displayName;
        public Sprite Portrait => portrait;
        public IReadOnlyList<InventoryVendorEntryDefinition> Stock => stock;
        public float BuyMarkupPercent => buyMarkupPercent;
        public float SellRatePercent => sellRatePercent;

        /// <summary>The listed price of one item of a stock entry in a currency, or 0 when the entry doesn't list that currency.</summary>
        public long ListedPrice(int entryIndex, string currencyId)
        {
            if (entryIndex < 0 || entryIndex >= stock.Count || stock[entryIndex] == null) return 0;
            foreach (InventoryCurrencyPrice price in stock[entryIndex].Prices)
                if (price?.Currency != null && price.Currency.CurrencyId == currencyId) return price.Amount;
            return 0;
        }

        /// <summary>The vendor's stock entry for an item, or null when the vendor does not list it.</summary>
        public InventoryVendorEntryDefinition FindEntry(InventoryItemDefinition item)
        {
            if (item == null) return null;
            foreach (InventoryVendorEntryDefinition entry in stock)
                if (entry != null && entry.Item == item) return entry;
            return null;
        }

        /// <summary>Effective sell price (gold) for an item: the vendor's per-item override when set (>= 0),
        /// otherwise the item's own <see cref="InventoryItemDefinition.SellPriceGold"/> fallback.</summary>
        public long ResolveSellPriceGold(InventoryItemDefinition item)
        {
            if (item == null) return 0;
            InventoryVendorEntryDefinition entry = FindEntry(item);
            return entry != null && entry.SellPriceGold > 0 ? entry.SellPriceGold : item.SellPriceGold;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(vendorId)) vendorId = Guid.NewGuid().ToString("N");
        }

#if UNITY_EDITOR
        public void EditorSetPortrait(Sprite sprite) => portrait = sprite;

        public void EditorSetRates(float buyMarkup, float sellRate)
        {
            buyMarkupPercent = Mathf.Clamp(buyMarkup, -90f, 500f);
            sellRatePercent = Mathf.Clamp(sellRate, -100f, 500f);
        }

        public void EditorSetData(string id, string name, IEnumerable<InventoryVendorEntryDefinition> entries)
        {
            vendorId = id;
            displayName = name;
            stock = entries != null
                ? new List<InventoryVendorEntryDefinition>(entries)
                : new List<InventoryVendorEntryDefinition>();
        }
#endif
    }
}
