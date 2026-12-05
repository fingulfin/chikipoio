using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The shop's pre-press blocker: <see cref="InventoryVendorStock.CanPurchase"/> fails exactly as Purchase would.</summary>
    public sealed class InventoryVendorCanPurchaseTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void CanPurchase_NamesTheSameBlockerPurchaseFailsWith()
        {
            InventoryCurrencyDefinition gold = Currency("gold", "Gold");
            InventoryCurrencyDefinition silver = Currency("silver", "Silver");
            InventoryItemDefinition ore = Item("ore", true, 10);
            InventoryItemDefinition sword = Item("sword", false, 1);
            InventoryVendorDefinition vendor = ScriptableObject.CreateInstance<InventoryVendorDefinition>();
            created.Add(vendor);
            vendor.EditorSetData("vendor", "Vendor", new[]
            {
                new InventoryVendorEntryDefinition(ore, 3, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 10), new InventoryCurrencyPrice(silver, 100) }),
                new InventoryVendorEntryDefinition(sword, -1, InventoryCurrencyRequirementMode.All,
                    new[] { new InventoryCurrencyPrice(gold, 5), new InventoryCurrencyPrice(silver, 50) })
            });
            var stock = new InventoryVendorStock(vendor);
            var wallet = new InventoryCurrencyLedger(new[] { gold, silver });
            wallet.Add("gold", 25, "Test");
            var bag = new InventoryContainer(1);

            // Stock.
            AssertSameBlocker(stock, 0, 4, "gold", wallet, bag, InventoryOperationCode.MissingItem, null);
            // Currency (Any): only the chosen one is charged.
            AssertSameBlocker(stock, 0, 3, "gold", wallet, bag, InventoryOperationCode.NoChange, "gold");
            AssertSameBlocker(stock, 0, 1, "silver", wallet, bag, InventoryOperationCode.NoChange, "silver");
            // Currency (All): the first short currency is named.
            AssertSameBlocker(stock, 1, 1, "gold", wallet, bag, InventoryOperationCode.NoChange, "silver");
            // Bag space.
            bag.Add(sword, 1);
            AssertSameBlocker(stock, 0, 1, "gold", wallet, bag, InventoryOperationCode.InventoryFull, null);

            // Nothing blocks: the check changes nothing, and the purchase then succeeds.
            var roomy = new InventoryContainer(4);
            Assert.That(stock.CanPurchase(0, 2, "gold", wallet, roomy, out _, out _), Is.True);
            Assert.That(wallet.GetBalance("gold"), Is.EqualTo(25), "A check spends nothing.");
            Assert.That(stock.GetRemainingStock(0), Is.EqualTo(3));
            Assert.That(stock.Purchase(0, 2, "gold", wallet, roomy).Succeeded, Is.True);
            Assert.That(wallet.GetBalance("gold"), Is.EqualTo(5));
            Assert.That(stock.GetRemainingStock(0), Is.EqualTo(1));
        }

        private static void AssertSameBlocker(InventoryVendorStock stock, int index, int quantity, string currency, InventoryCurrencyLedger wallet,
            InventoryContainer bag, InventoryOperationCode code, string shortCurrency)
        {
            Assert.That(stock.CanPurchase(index, quantity, currency, wallet, bag, out InventoryOperationResult blocker, out string blocking), Is.False);
            Assert.That(blocker.Code, Is.EqualTo(code));
            Assert.That(blocking, Is.EqualTo(shortCurrency));
            InventoryOperationResult purchase = stock.Purchase(index, quantity, currency, wallet, bag);
            Assert.That(purchase.Code, Is.EqualTo(blocker.Code));
            Assert.That(purchase.Message, Is.EqualTo(blocker.Message));
        }

        private InventoryCurrencyDefinition Currency(string id, string name)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, name, null, 0, 1f);
            created.Add(currency);
            return currency;
        }

        private InventoryItemDefinition Item(string id, bool stackable, int limit)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common, stackable, limit, 1f, false, true, string.Empty);
            created.Add(item);
            return item;
        }
    }
}
