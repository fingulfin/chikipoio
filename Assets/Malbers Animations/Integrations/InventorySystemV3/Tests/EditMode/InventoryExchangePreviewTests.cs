using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The wallet's exchange preview: <see cref="InventoryCurrencyLedger.PreviewExchange"/> matches Exchange.</summary>
    public sealed class InventoryExchangePreviewTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Preview_EqualsTheCommittedExchangeAndNamesEachBlocker()
        {
            InventoryCurrencyDefinition gold = Currency("gold", 1f, 0);
            InventoryCurrencyDefinition silver = Currency("silver", 0.1f, 0);
            InventoryCurrencyDefinition token = Currency("token", 10f, 3);
            var ledger = new InventoryCurrencyLedger(new[] { gold, silver, token });
            ledger.Add("gold", 100, "Start");
            ledger.Add("silver", 25, "Start");

            // Rounded down, and equal to what the exchange then gives.
            Assert.That(ledger.PreviewExchange("silver", "gold", 25, out long preview, out InventoryExchangeBlocker none), Is.True);
            Assert.That(none, Is.EqualTo(InventoryExchangeBlocker.None));
            Assert.That(preview, Is.EqualTo(2), "25 silver at 0.1 is 2.5 gold, rounded down.");
            Assert.That(ledger.GetBalance("silver"), Is.EqualTo(25), "A preview changes nothing.");
            Assert.That(ledger.Exchange("silver", "gold", 25), Is.True);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(100 + preview));

            // Blockers.
            Assert.That(ledger.PreviewExchange("gold", "gold", 1, out _, out InventoryExchangeBlocker same), Is.False);
            Assert.That(same, Is.EqualTo(InventoryExchangeBlocker.InvalidCurrency));
            Assert.That(ledger.PreviewExchange("silver", "gold", 1, out _, out InventoryExchangeBlocker short1), Is.False);
            Assert.That(short1, Is.EqualTo(InventoryExchangeBlocker.NotEnough));
            ledger.Add("silver", 5, "Test");
            Assert.That(ledger.PreviewExchange("silver", "gold", 5, out _, out InventoryExchangeBlocker small), Is.False);
            Assert.That(small, Is.EqualTo(InventoryExchangeBlocker.TooSmall));
            Assert.That(ledger.PreviewExchange("gold", "token", 40, out long tokens, out InventoryExchangeBlocker cap), Is.False);
            Assert.That(cap, Is.EqualTo(InventoryExchangeBlocker.OverCap), "4 tokens would pass the cap of 3.");
            Assert.That(ledger.Exchange("gold", "token", 40), Is.False, "Exchange refuses for the same reason.");
            Assert.That(ledger.PreviewExchange("gold", "token", 30, out tokens, out _), Is.True);
            Assert.That(tokens, Is.EqualTo(3));
        }

        [Test]
        public void History_RecordsEachChangeInOrderWithItsReason()
        {
            InventoryCurrencyDefinition gold = Currency("gold", 1f, 0);
            InventoryCurrencyDefinition silver = Currency("silver", 0.1f, 0);
            var ledger = new InventoryCurrencyLedger(new[] { gold, silver });
            ledger.Add("gold", 50, "Quest reward");
            ledger.Spend("gold", 20, "Purchase Iron Sword");
            ledger.Exchange("gold", "silver", 10, "Currency exchange");
            Assert.That(ledger.History.Count, Is.EqualTo(4));
            Assert.That(ledger.History[0].reason, Is.EqualTo("Quest reward"));
            Assert.That(ledger.History[1].delta, Is.EqualTo(-20));
            Assert.That(ledger.History[1].balanceAfter, Is.EqualTo(30));
            Assert.That(ledger.History[2].currencyId, Is.EqualTo("gold"));
            Assert.That(ledger.History[3].currencyId, Is.EqualTo("silver"));
            Assert.That(ledger.History[3].delta, Is.EqualTo(100));
        }

        private InventoryCurrencyDefinition Currency(string id, float rate, long cap)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, id, null, cap, rate);
            created.Add(currency);
            return currency;
        }
    }
}
