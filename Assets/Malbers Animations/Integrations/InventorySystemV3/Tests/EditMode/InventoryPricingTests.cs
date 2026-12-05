using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The shop price pipeline (SHOPS_PLAN S1): one quote for showing and charging, default settings keep today's prices.</summary>
    public sealed class InventoryPricingTests
    {
        private const string Root = "Assets/Malbers Animations/Integrations/InventorySystemV3";
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        // ─── Parity: the most important test ─────────────────────────────────────────────────────────────────────

        [Test]
        public void DefaultSettings_KeepEveryDemoVendorsBuyAndSellPrices()
        {
            string[] vendorGuids = AssetDatabase.FindAssets("t:InventoryVendorDefinition", new[] { Root + "/Data/Vendors" });
            Assert.That(vendorGuids.Length, Is.GreaterThanOrEqualTo(3), "The demo ships three vendors.");
            var items = new List<InventoryItemDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:InventoryItemDefinition", new[] { Root }))
                items.Add(AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            Assert.That(items.Count, Is.GreaterThan(0));

            int checkedPrices = 0;
            foreach (string guid in vendorGuids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                InventoryVendor vendor = Vendor(definition);
                for (int i = 0; i < definition.Stock.Count; i++)
                    foreach (InventoryCurrencyPrice price in definition.Stock[i].Prices)
                    {
                        if (price?.Currency == null) continue;
                        InventoryPriceQuote quote = vendor.QuoteBuy(i, price.Currency.CurrencyId, 3);
                        // The demo Weapon Smith has a markup on purpose; every other vendor keeps its listed prices exactly.
                        long expected = Mathf.Approximately(definition.BuyMarkupPercent, 0f)
                            ? price.Amount
                            : (long)System.Math.Ceiling(price.Amount * (1m + (decimal)definition.BuyMarkupPercent / 100m));
                        Assert.That(quote.UnitPrice, Is.EqualTo(expected), $"{definition.name} entry {i} in {price.Currency.CurrencyId}");
                        Assert.That(quote.Total, Is.EqualTo(expected * 3));
                        Assert.That(quote.HasAdjustments, Is.EqualTo(!Mathf.Approximately(definition.BuyMarkupPercent, 0f)));
                        checkedPrices++;
                    }
                foreach (InventoryItemDefinition item in items)
                {
                    Assert.That(vendor.QuoteSell(item, 2).Total, Is.EqualTo(definition.ResolveSellPriceGold(item) * 2), $"{definition.name} sells {item.name}");
                    // A full-condition instance with no upgrades sells for the same.
                    if (!item.Sellable) continue;
                    var bag = new InventoryContainer(2);
                    if (!bag.Add(item, 1).Succeeded) continue;
                    Assert.That(vendor.QuoteSell(bag.GetSlot(bag.FindFirst(item.ItemId))).UnitPrice, Is.EqualTo(definition.ResolveSellPriceGold(item)),
                        $"{definition.name} sells a new {item.name}");
                    checkedPrices++;
                }
            }
            Assert.That(checkedPrices, Is.GreaterThan(10));
        }

        [Test]
        public void TheStockChargesExactlyTheQuotedPrice()
        {
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryCurrencyDefinition token = Currency("token");
            InventoryItemDefinition ore = Item("ore", stackable: true, sell: 4);
            InventoryVendorDefinition definition = VendorDefinition(
                new InventoryVendorEntryDefinition(ore, -1, InventoryCurrencyRequirementMode.All,
                    new[] { new InventoryCurrencyPrice(gold, 10), new InventoryCurrencyPrice(token, 3) }));
            definition.EditorSetRates(15f, 0f);
            InventoryVendor vendor = Vendor(definition);
            var stock = new InventoryVendorStock(definition) { UnitPriceResolver = (index, id) => vendor.QuoteBuy(index, id).UnitPrice };
            var wallet = new InventoryCurrencyLedger(new[] { gold, token });
            wallet.Add("gold", 1000, "Test");
            wallet.Add("token", 1000, "Test");

            long goldShown = vendor.QuoteBuy(0, "gold").UnitPrice;
            long tokenShown = vendor.QuoteBuy(0, "token").UnitPrice;
            Assert.That(goldShown, Is.EqualTo(12), "10 + 15% = 11.5, and buys round up.");
            Assert.That(tokenShown, Is.EqualTo(4), "3 + 15% = 3.45, and buys round up.");
            Assert.That(stock.UnitPrice(0, definition.Stock[0].Prices[0]), Is.EqualTo(goldShown));

            Assert.That(stock.Purchase(0, 5, "gold", wallet, new InventoryContainer(4)).Succeeded, Is.True);
            Assert.That(wallet.GetBalance("gold"), Is.EqualTo(1000 - goldShown * 5));
            Assert.That(wallet.GetBalance("token"), Is.EqualTo(1000 - tokenShown * 5));

            // The affordability check uses the quoted price too.
            var poor = new InventoryCurrencyLedger(new[] { gold, token });
            poor.Add("gold", 11, "Test");
            poor.Add("token", 100, "Test");
            Assert.That(stock.CanPurchase(0, 1, "gold", poor, new InventoryContainer(4), out _, out string shortOf), Is.False,
                "11 Gold covers the listed 10 but not the quoted 12.");
            Assert.That(shortOf, Is.EqualTo("gold"));
        }

        // ─── Item condition and upgrades ────────────────────────────────────────────────────────────────────────

        [Test]
        public void SaleValue_FollowsDurabilityEnhancementGemsAndEnchantment()
        {
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryItemDefinition axe = Item("axe", stackable: false, sell: 100, durability: 100, currency: gold);
            InventoryItemDefinition ruby = Item("ruby", stackable: true, sell: 30, currency: gold);
            InventorySocketableDefinition rubyGem = ScriptableObject.CreateInstance<InventorySocketableDefinition>();
            created.Add(rubyGem);
            rubyGem.EditorSetData("gem.ruby", InventorySocketableKind.Gem, ruby, null);
            InventoryEnchantmentDefinition flame = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            created.Add(flame);
            flame.EditorSetData("ench.flame", "Flame", string.Empty, null, true, 0, costs: new[] { new InventoryCurrencyPrice(gold, 50) });
            InventoryModificationCatalog catalog = ScriptableObject.CreateInstance<InventoryModificationCatalog>();
            created.Add(catalog);
            catalog.EditorSetSockets(new[] { rubyGem }, null, null, 0);
            catalog.EditorSetEnchantments(new[] { flame });
            InventorySellValueProfile profile = ScriptableObject.CreateInstance<InventorySellValueProfile>();
            created.Add(profile);
            profile.EditorSetData(0.25f, 8f, 0.5f, 0.5f, catalog);

            InventoryVendor vendor = Vendor(VendorDefinition(), gold);
            vendor.EditorSetSellValueProfile(profile);
            var bag = new InventoryContainer(2);
            Assert.That(bag.Add(axe, 1).Succeeded, Is.True);
            InventorySlotState slot = bag.GetSlot(bag.FindFirst("axe"));

            // Full condition, no upgrades: the plain price, no breakdown.
            InventoryPriceQuote plain = vendor.QuoteSell(slot);
            Assert.That(plain.UnitPrice, Is.EqualTo(100));
            Assert.That(plain.HasAdjustments, Is.False);

            // 40% durability: Lerp(0.25, 1, 0.4) = 0.55, so −45%.
            Assert.That(bag.SetDurability(slot.InstanceId, 40).Succeeded, Is.True);
            InventoryPriceQuote worn = vendor.QuoteSell(bag.GetSlot(bag.FindFirst("axe")));
            Assert.That(worn.UnitPrice, Is.EqualTo(55));
            Assert.That(worn.Adjustments[0].Percent, Is.EqualTo(-45f).Within(0.001f));
            Assert.That(worn.Adjustments[0].Amount, Is.EqualTo(-45));

            // +2 enhancement (+16%), a ruby (half of 30 = 15), and Flame (half of its 50 Gold cost = 25).
            Assert.That(bag.SetModifications(slot.InstanceId, new InventoryItemModifications(2, new[] { "gem.ruby" }, null, "ench.flame", 0)).Succeeded, Is.True);
            InventoryPriceQuote upgraded = vendor.QuoteSell(bag.GetSlot(bag.FindFirst("axe")));
            // 100 × (1 − 0.45 + 0.16) + 15 + 25 = 111.
            Assert.That(upgraded.UnitPrice, Is.EqualTo(111));
            Assert.That(upgraded.Adjustments.Count, Is.EqualTo(4));

            // Broken sells for 25%.
            Assert.That(bag.SetModifications(slot.InstanceId, InventoryItemModifications.None).Succeeded, Is.True);
            Assert.That(bag.SetDurability(slot.InstanceId, 0).Succeeded, Is.True);
            Assert.That(vendor.QuoteSell(bag.GetSlot(bag.FindFirst("axe"))).UnitPrice, Is.EqualTo(25));

            // Condition never changes buy prices (vendor stock is new).
            Assert.That(new InventoryItemConditionPriceModifier(() => profile).Order, Is.LessThan(new InventoryVendorRatesPriceModifier(() => null).Order));
        }

        [Test]
        public void WithoutAProfile_ConditionAndEnhancementStillCount_ButSocketsNeedACatalog()
        {
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryItemDefinition axe = Item("axe", stackable: false, sell: 100, durability: 100, currency: gold);
            InventoryVendor vendor = Vendor(VendorDefinition(), gold);
            var bag = new InventoryContainer(1);
            bag.Add(axe, 1);
            InventorySlotState slot = bag.GetSlot(0);
            bag.SetDurability(slot.InstanceId, 50);
            bag.SetModifications(slot.InstanceId, new InventoryItemModifications(1, new[] { "gem.unknown" }, null, null, 0));
            // 100 × (1 − 0.375 + 0.08) = 70.5, sells round down.
            Assert.That(vendor.QuoteSell(bag.GetSlot(0)).UnitPrice, Is.EqualTo(70));
        }

        // ─── Rounding, rates, order, blocking ───────────────────────────────────────────────────────────────────

        [Test]
        public void Rounding_BuysUpSellsDown_AndABuyPriceNeverDropsToZero()
        {
            var buy = new InventoryPriceQuote(InventoryPriceDirection.Buy, "gold", 4, 3);
            buy.AddPercent("Friendly", -10f);
            Assert.That(buy.UnitPrice, Is.EqualTo(4), "3.6 rounds up.");
            Assert.That(buy.Total, Is.EqualTo(12));
            Assert.That(buy.IsAdjusted, Is.False);

            var sell = new InventoryPriceQuote(InventoryPriceDirection.Sell, "gold", 4, 3);
            sell.AddPercent("Friendly", 10f);
            Assert.That(sell.UnitPrice, Is.EqualTo(4), "4.4 rounds down.");

            var cheap = new InventoryPriceQuote(InventoryPriceDirection.Buy, "gold", 1);
            cheap.AddPercent("Huge discount", -90f);
            Assert.That(cheap.UnitPrice, Is.EqualTo(1));

            var free = new InventoryPriceQuote(InventoryPriceDirection.Sell, "gold", 1);
            free.AddPercent("Broken", -99f);
            Assert.That(free.UnitPrice, Is.EqualTo(0), "A sale can be worth nothing.");

            var huge = new InventoryPriceQuote(InventoryPriceDirection.Buy, "gold", long.MaxValue / 2, 3);
            Assert.That(huge.Overflowed, Is.True);
            Assert.That(huge.Total, Is.EqualTo(0));
        }

        [Test]
        public void Breakdown_LinesAlwaysAddUpToThePrice()
        {
            // The case from the play-test: a 35 Gold axe at 40% durability, +2: 35 × (1 − 0.45 + 0.16) = 24.85, paid 24.
            var axe = new InventoryPriceQuote(InventoryPriceDirection.Sell, "gold", 35);
            axe.AddPercent("Durability 40%", -45f);
            axe.AddPercent("Enhancement +2", 16f);
            Assert.That(axe.UnitPrice, Is.EqualTo(24));
            Assert.That(axe.Adjustments[0].Amount + axe.Adjustments[1].Amount, Is.EqualTo(24 - 35));
            Assert.That(axe.Adjustments[0].Amount, Is.EqualTo(-16), "−15.75 shows as −16…");
            Assert.That(axe.Adjustments[1].Amount, Is.EqualTo(5), "…so +5.6 shows as +5, and 35 − 16 + 5 = 24.");

            var random = new System.Random(7);
            for (int run = 0; run < 500; run++)
            {
                var direction = random.Next(2) == 0 ? InventoryPriceDirection.Buy : InventoryPriceDirection.Sell;
                var quote = new InventoryPriceQuote(direction, "gold", random.Next(0, 5000), random.Next(1, 20));
                int lines = random.Next(1, 5);
                for (int i = 0; i < lines; i++)
                {
                    if (random.Next(3) == 0) quote.AddFlat("Flat", random.Next(-50, 200));
                    else quote.AddPercent("Percent", (float)(random.NextDouble() * 120 - 60));
                }
                long sum = 0;
                foreach (InventoryPriceAdjustment adjustment in quote.Adjustments) sum += adjustment.Amount;
                Assert.That(quote.UnitBase + sum, Is.EqualTo(quote.UnitPrice), $"Run {run}: base + lines = price.");
            }
        }

        [Test]
        public void VendorRates_ApplyToTheirOwnDirectionOnly()
        {
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryItemDefinition ore = Item("ore", stackable: true, sell: 20, currency: gold);
            InventoryVendorDefinition definition = VendorDefinition(
                new InventoryVendorEntryDefinition(ore, -1, InventoryCurrencyRequirementMode.Any, new[] { new InventoryCurrencyPrice(gold, 40) }));
            definition.EditorSetRates(25f, -50f);
            InventoryVendor vendor = Vendor(definition, gold);
            Assert.That(vendor.QuoteBuy(0, "gold").UnitPrice, Is.EqualTo(50));
            Assert.That(vendor.QuoteSell(ore).UnitPrice, Is.EqualTo(10));
            Assert.That(vendor.QuoteBuy(0, "gold").Adjustments[0].Source, Is.EqualTo(InventoryVendorRatesPriceModifier.SourceKey));
        }

        [Test]
        public void Modifiers_RunInOrder_AroundTheBuiltIns_AndCanBlock()
        {
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryItemDefinition ore = Item("ore", stackable: true, sell: 20, currency: gold);
            InventoryVendorDefinition definition = VendorDefinition(
                new InventoryVendorEntryDefinition(ore, -1, InventoryCurrencyRequirementMode.Any, new[] { new InventoryCurrencyPrice(gold, 100) }));
            definition.EditorSetRates(10f, 0f);
            InventoryVendor vendor = Vendor(definition, gold);
            var late = new TestGlobalModifier { OrderValue = 150, Percent = -20f, Source = "late" };
            var early = new TestGlobalModifier { OrderValue = 10, Flat = 5, Source = "early" };
            InventoryVendorPricing.RegisterGlobal(late);
            InventoryVendorPricing.RegisterGlobal(early);
            InventoryVendorPricing.RegisterGlobal(early);
            try
            {
                InventoryPriceQuote quote = vendor.QuoteBuy(0, "gold");
                Assert.That(quote.Adjustments.Count, Is.EqualTo(3), "Registering twice adds once.");
                Assert.That(quote.Adjustments[0].Source, Is.EqualTo("early"), "Order 10 runs first.");
                Assert.That(quote.Adjustments[1].Source, Is.EqualTo(InventoryVendorRatesPriceModifier.SourceKey));
                Assert.That(quote.Adjustments[2].Source, Is.EqualTo("late"));
                // 100 × (1 + 0.10 − 0.20) + 5 = 95.
                Assert.That(quote.UnitPrice, Is.EqualTo(95));

                late.BlockReason = "Requires Friendly";
                Assert.That(vendor.QuoteBuy(0, "gold").BlockReason, Is.EqualTo("Requires Friendly"));
            }
            finally
            {
                InventoryVendorPricing.UnregisterGlobal(late);
                InventoryVendorPricing.UnregisterGlobal(early);
            }
            Assert.That(vendor.QuoteBuy(0, "gold").Adjustments.Count, Is.EqualTo(1), "Unregistered globals stop applying.");
        }

        [Test]
        public void Buyback_NeverGoesThroughModifiers()
        {
            var global = new TestGlobalModifier { OrderValue = 0, Flat = 999 };
            InventoryVendorPricing.RegisterGlobal(global);
            try
            {
                var query = new InventoryPriceQuery(null, null, InventoryPriceDirection.Buyback, "gold");
                InventoryPriceQuote quote = InventoryVendorPricing.Quote(in query, 40, null);
                Assert.That(quote.UnitPrice, Is.EqualTo(40));
                Assert.That(quote.HasAdjustments, Is.False);
            }
            finally
            {
                InventoryVendorPricing.UnregisterGlobal(global);
            }
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private sealed class TestGlobalModifier : IInventoryPriceModifier
        {
            public int OrderValue;
            public long Flat;
            public float Percent;
            public string Source = "global";
            public string BlockReason;
            public int Order => OrderValue;

            public void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote)
            {
                quote.AddFlat("Global", Flat, Source);
                quote.AddPercent("Global", Percent, Source);
                if (BlockReason != null) quote.Block(BlockReason);
            }
        }

        private InventoryVendor Vendor(InventoryVendorDefinition definition, InventoryCurrencyDefinition sellCurrency = null)
        {
            var go = new GameObject("Test Vendor");
            created.Add(go);
            InventoryVendor vendor = go.AddComponent<InventoryVendor>();
            vendor.EditorConfigure(definition, null, sellCurrency ?? Currency("sale"), null, null, null);
            return vendor;
        }

        private InventoryVendorDefinition VendorDefinition(params InventoryVendorEntryDefinition[] entries)
        {
            InventoryVendorDefinition definition = ScriptableObject.CreateInstance<InventoryVendorDefinition>();
            created.Add(definition);
            definition.EditorSetData("vendor", "Vendor", entries);
            return definition;
        }

        private InventoryCurrencyDefinition Currency(string id)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, id, null, 0, 1f);
            created.Add(currency);
            return currency;
        }

        private InventoryItemDefinition Item(string id, bool stackable, int sell, int durability = 0, InventoryCurrencyDefinition currency = null)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common, stackable, stackable ? 99 : 1, 1f,
                false, true, string.Empty, itemSellPriceGold: sell, itemMaxDurability: durability, itemSellCurrency: currency);
            created.Add(item);
            return item;
        }
    }
}
