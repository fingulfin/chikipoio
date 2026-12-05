using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// How an item's condition and upgrades change what a vendor pays for it. Only sales use it: vendor stock is
    /// always new. An item with no durability and no upgrades sells for exactly its plain price.
    /// </summary>
    [CreateAssetMenu(fileName = "Sell Value Profile", menuName = "Malbers/Inventory V3/Sell Value Profile")]
    public sealed class InventorySellValueProfile : ScriptableObject
    {
        [Header("Condition")]
        [Tooltip("Share of the price paid for a fully broken item. Between broken and full durability the price scales in a straight line.")]
        [SerializeField, Range(0f, 1f)] private float brokenFactor = DefaultBrokenFactor;

        [Header("Upgrades")]
        [Tooltip("Percent of the price added per enhancement level (+2 adds twice this).")]
        [SerializeField, Min(0f)] private float percentPerEnhancementLevel = DefaultPercentPerEnhancementLevel;
        [Tooltip("Share of each socketed gem's or rune's own sell price that is added.")]
        [InventoryShowIf(nameof(modificationCatalog))]
        [SerializeField, Range(0f, 1f)] private float socketShare = DefaultSocketShare;
        [Tooltip("Share of what the enchantment cost to apply (its currency costs) that is added.")]
        [InventoryShowIf(nameof(modificationCatalog))]
        [SerializeField, Range(0f, 1f)] private float enchantmentShare = DefaultEnchantmentShare;
        [Tooltip("Looks up gems, runes, and enchantments. Usually the workbench's modification catalog. Without it, gems, runes, and enchantments add nothing.")]
        [SerializeField] private InventoryModificationCatalog modificationCatalog;

        public const float DefaultBrokenFactor = 0.25f;
        public const float DefaultPercentPerEnhancementLevel = 8f;
        public const float DefaultSocketShare = 0.5f;
        public const float DefaultEnchantmentShare = 0.5f;

        public float BrokenFactor => Mathf.Clamp01(brokenFactor);
        public float PercentPerEnhancementLevel => Mathf.Max(0f, percentPerEnhancementLevel);
        public float SocketShare => Mathf.Clamp01(socketShare);
        public float EnchantmentShare => Mathf.Clamp01(enchantmentShare);
        public InventoryModificationCatalog ModificationCatalog => modificationCatalog;

#if UNITY_EDITOR
        public void EditorSetData(float broken, float perLevel, float socket, float enchantment, InventoryModificationCatalog catalog)
        {
            brokenFactor = Mathf.Clamp01(broken);
            percentPerEnhancementLevel = Mathf.Max(0f, perLevel);
            socketShare = Mathf.Clamp01(socket);
            enchantmentShare = Mathf.Clamp01(enchantment);
            modificationCatalog = catalog;
        }
#endif
    }

    /// <summary>Built-in modifier: a sold item's condition and upgrades (order 50, sales only).</summary>
    public sealed class InventoryItemConditionPriceModifier : IInventoryPriceModifier
    {
        public const string SourceKey = "item-condition";
        private readonly Func<InventorySellValueProfile> profile;

        public InventoryItemConditionPriceModifier(Func<InventorySellValueProfile> profileSource) => profile = profileSource;

        public int Order => 50;

        public void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote)
        {
            if (query.Direction != InventoryPriceDirection.Sell || !query.HasInstance || query.Item == null) return;
            InventorySellValueProfile settings = profile?.Invoke();
            float broken = settings != null ? settings.BrokenFactor : InventorySellValueProfile.DefaultBrokenFactor;
            float perLevel = settings != null ? settings.PercentPerEnhancementLevel : InventorySellValueProfile.DefaultPercentPerEnhancementLevel;
            float socketShare = settings != null ? settings.SocketShare : InventorySellValueProfile.DefaultSocketShare;
            float enchantShare = settings != null ? settings.EnchantmentShare : InventorySellValueProfile.DefaultEnchantmentShare;
            InventoryModificationCatalog catalog = settings != null ? settings.ModificationCatalog : null;

            InventoryItemState item = query.Instance;
            if (query.Item.UsesDurability && item.Durability < query.Item.MaxDurability)
            {
                float condition = Mathf.Clamp01(item.Durability / (float)query.Item.MaxDurability);
                float factor = Mathf.Lerp(broken, 1f, condition);
                quote.AddPercent(InventoryLocalization.Format("inventory-v3.price.durability", "Durability {0:0}%", condition * 100f),
                    (factor - 1f) * 100f, SourceKey);
            }

            InventoryItemModifications mods = item.Modifications;
            if (mods == null || mods.IsEmpty) return;
            if (mods.EnhancementLevel > 0 && perLevel > 0f)
                quote.AddPercent(InventoryLocalization.Format("inventory-v3.price.enhancement", "Enhancement +{0}", mods.EnhancementLevel),
                    mods.EnhancementLevel * perLevel, SourceKey);
            if (catalog == null) return;

            if (socketShare > 0f)
            {
                foreach (string id in mods.GemIds) AddSocketable(quote, catalog, id, socketShare);
                foreach (string id in mods.RuneIds) AddSocketable(quote, catalog, id, socketShare);
            }
            if (mods.HasEnchantment && enchantShare > 0f)
            {
                InventoryEnchantmentDefinition enchantment = catalog.GetEnchantment(mods.EnchantmentId);
                if (enchantment == null) return;
                long cost = 0;
                foreach (InventoryCurrencyPrice price in enchantment.CurrencyCosts)
                    if (price?.Currency != null && price.Currency.CurrencyId == query.CurrencyId) cost += price.Amount;
                long value = (long)Math.Floor(cost * (double)enchantShare);
                if (value > 0)
                    quote.AddFlat(InventoryLocalization.Format("inventory-v3.price.enchantment", "{0} enchantment", enchantment.DisplayName), value, SourceKey);
            }
        }

        private static void AddSocketable(InventoryPriceQuote quote, InventoryModificationCatalog catalog, string id, float share)
        {
            if (string.IsNullOrEmpty(id)) return;
            InventoryItemDefinition socketed = catalog.GetSocketableItem(id);
            if (socketed == null) return;
            long value = (long)Math.Floor(socketed.SellPriceGold * (double)share);
            if (value > 0)
                quote.AddFlat(InventoryLocalization.Format("inventory-v3.price.socketed", "{0} socketed", socketed.DisplayName), value, SourceKey);
        }
    }

    /// <summary>Built-in modifier: the vendor's own buy markup and sell rate (order 100).</summary>
    public sealed class InventoryVendorRatesPriceModifier : IInventoryPriceModifier
    {
        public const string SourceKey = "vendor-rates";
        private readonly Func<InventoryVendorDefinition> definition;

        public InventoryVendorRatesPriceModifier(Func<InventoryVendorDefinition> definitionSource) => definition = definitionSource;

        public int Order => 100;

        public void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote)
        {
            InventoryVendorDefinition vendor = definition?.Invoke();
            if (vendor == null) return;
            if (query.Direction == InventoryPriceDirection.Buy && Math.Abs(vendor.BuyMarkupPercent) > 0.0001f)
                quote.AddPercent(InventoryLocalization.Format("inventory-v3.price.vendor-buy", "{0} prices", vendor.DisplayName),
                    vendor.BuyMarkupPercent, SourceKey);
            else if (query.Direction == InventoryPriceDirection.Sell && Math.Abs(vendor.SellRatePercent) > 0.0001f)
                quote.AddPercent(InventoryLocalization.Format("inventory-v3.price.vendor-sell", "{0} pays", vendor.DisplayName),
                    vendor.SellRatePercent, SourceKey);
        }
    }
}
