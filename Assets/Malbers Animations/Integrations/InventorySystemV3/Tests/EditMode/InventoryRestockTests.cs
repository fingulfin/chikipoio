using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Vendor restocking (SHOPS_PLAN S4): timed and manual refills, catch-up capped at the initial stock, saved timers.</summary>
    public sealed class InventoryRestockTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void TimedEntries_RefillAfterTheirInterval_AndCatchUpNoHigherThanTheInitialStock()
        {
            var refill = Entry(5, InventoryRestockRule.Every, 60f);
            var trickle = Entry(10, InventoryRestockRule.Every, 60f, InventoryRestockMode.AddAmount, 2);
            var never = Entry(3, InventoryRestockRule.None);
            var unlimited = Entry(-1, InventoryRestockRule.Every, 60f);
            InventoryVendorStock stock = Stock(refill, trickle, never, unlimited);
            int restocks = 0;
            stock.Restocked += () => restocks++;
            stock.StartRestockClock(1000);
            Buy(stock, 0, 5);
            Buy(stock, 1, 9);
            Buy(stock, 2, 3);

            Assert.That(stock.SecondsUntilRestock(0, 1030), Is.EqualTo(30).Within(0.001));
            Assert.That(stock.Tick(1059), Is.False, "Not yet.");
            Assert.That(restocks, Is.EqualTo(0));

            Assert.That(stock.Tick(1060), Is.True);
            Assert.That(stock.GetRemainingStock(0), Is.EqualTo(5), "Refill to initial.");
            Assert.That(stock.GetRemainingStock(1), Is.EqualTo(3), "1 left + 2.");
            Assert.That(stock.GetRemainingStock(2), Is.EqualTo(0), "None never refills.");
            Assert.That(stock.GetRemainingStock(3), Is.EqualTo(-1), "Unlimited stays unlimited.");
            Assert.That(restocks, Is.EqualTo(1), "One event per restock, however many entries changed.");
            Assert.That(stock.SecondsUntilRestock(0, 1060), Is.EqualTo(-1), "A full entry isn't waiting.");

            // A long absence: 100 intervals add at most up to the initial stock.
            Assert.That(stock.Tick(1060 + 60 * 100), Is.True);
            Assert.That(stock.GetRemainingStock(1), Is.EqualTo(10));
            Assert.That(stock.Tick(1060 + 60 * 100 + 1), Is.False, "The timer moved on; nothing is due.");
        }

        [Test]
        public void RestockNow_RefillsManualAndTimedEntries_AndRestartsTheirTimers()
        {
            var manual = Entry(4, InventoryRestockRule.Manual);
            var timed = Entry(4, InventoryRestockRule.Every, 600f);
            var never = Entry(4, InventoryRestockRule.None);
            InventoryVendorStock stock = Stock(manual, timed, never);
            stock.StartRestockClock(0);
            Buy(stock, 0, 4);
            Buy(stock, 1, 4);
            Buy(stock, 2, 4);
            Assert.That(stock.Tick(10_000), Is.True, "The timed entry refills on its own.");
            Assert.That(stock.GetRemainingStock(0), Is.EqualTo(0), "A manual entry doesn't refill on a timer.");
            Buy(stock, 1, 2);

            Assert.That(stock.RestockNow(10_050), Is.True);
            Assert.That(stock.GetRemainingStock(0), Is.EqualTo(4));
            Assert.That(stock.GetRemainingStock(1), Is.EqualTo(4));
            Assert.That(stock.GetRemainingStock(2), Is.EqualTo(0));
            Buy(stock, 1, 1);
            Assert.That(stock.SecondsUntilRestock(1, 10_050), Is.EqualTo(600).Within(0.001), "The timer restarted at the manual restock.");
            Assert.That(stock.RestockNow(10_060), Is.True);
            Assert.That(stock.RestockNow(10_070), Is.False, "Nothing to refill raises nothing.");
        }

        [Test]
        public void RestockTimes_SaveAndRestore_AndAMismatchKeepsTheCurrentTimers()
        {
            var timed = Entry(2, InventoryRestockRule.Every, 100f);
            InventoryVendorStock stock = Stock(timed, Entry(2, InventoryRestockRule.None));
            stock.StartRestockClock(500);
            double[] saved = stock.CaptureRestockTimes();

            InventoryVendorStock loaded = Stock(timed, Entry(2, InventoryRestockRule.None));
            loaded.StartRestockClock(0);
            Assert.That(loaded.RestoreRestockTimes(saved), Is.True);
            Buy(loaded, 0, 2);
            Assert.That(loaded.SecondsUntilRestock(0, 550), Is.EqualTo(50).Within(0.001), "The saved timer carried over.");

            Assert.That(loaded.RestoreRestockTimes(null), Is.False, "An older save has no timers.");
            Assert.That(loaded.RestoreRestockTimes(new double[] { 1 }), Is.False, "A changed vendor keeps its timers.");
            Assert.That(loaded.SecondsUntilRestock(0, 550), Is.EqualTo(50).Within(0.001));

            // A clock that went backwards (for example a load) restarts the timer rather than waiting forever.
            Assert.That(loaded.Tick(100), Is.False);
            Assert.That(loaded.Tick(200), Is.True);
        }

        [Test]
        public void ShopText_RoundsUpToWholeMinutes()
        {
            Assert.That(InventoryShopScreen.FormatRestock(12), Is.EqualTo("Restocks in under a minute"));
            Assert.That(InventoryShopScreen.FormatRestock(61), Is.EqualTo("Restocks in 2 min"));
            Assert.That(InventoryShopScreen.FormatRestock(3600), Is.EqualTo("Restocks in 1 h"));
            Assert.That(InventoryShopScreen.FormatRestock(3600 + 5 * 60), Is.EqualTo("Restocks in 1 h 5 min"));
        }

        private InventoryCurrencyDefinition free;

        private void Buy(InventoryVendorStock stock, int index, int quantity)
        {
            // Every test entry is free, so a purchase just takes stock.
            var wallet = new InventoryCurrencyLedger(new[] { Free() });
            Assert.That(stock.Purchase(index, quantity, "free", wallet, new InventoryContainer(40)).Succeeded, Is.True,
                $"Buying {quantity} of entry {index}.");
        }

        private InventoryCurrencyDefinition Free()
        {
            if (free != null) return free;
            free = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            free.EditorSetData("free", "Free", null, 0, 1f);
            created.Add(free);
            return free;
        }

        [Test]
        public void SavedStock_FollowsItsEntryWhenTheStockListIsReordered()
        {
            var sword = Entry(5, InventoryRestockRule.None);
            var shield = Entry(7, InventoryRestockRule.None);
            InventoryVendorStock before = Stock(sword, shield);
            Buy(before, 0, 4); // 1 sword left, 7 shields
            string[] keys = before.EntryKeys();
            int[] saved = before.CaptureStock();

            InventoryVendorStock after = Stock(shield, sword, Entry(3, InventoryRestockRule.None)); // reordered, plus a new entry
            int[] mapped = after.MapToEntries(keys, saved, after.CaptureStock());
            Assert.That(mapped, Is.EqualTo(new[] { 7, 1, 3 }), "Each entry keeps its own count; the new one starts full.");

            int[] oldSave = after.MapToEntries(null, new[] { 1, 7, 3 }, after.CaptureStock());
            Assert.That(oldSave, Is.EqualTo(new[] { 1, 7, 3 }), "A save without keys still loads by position.");
        }

        private InventoryVendorStock Stock(params InventoryVendorEntryDefinition[] entries)
        {
            InventoryVendorDefinition definition = ScriptableObject.CreateInstance<InventoryVendorDefinition>();
            created.Add(definition);
            definition.EditorSetData("vendor", "Vendor", entries);
            return new InventoryVendorStock(definition);
        }

        private InventoryVendorEntryDefinition Entry(int initial, InventoryRestockRule rule, float interval = 60f,
            InventoryRestockMode mode = InventoryRestockMode.RefillToInitial, int amount = 1)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData("item" + created.Count, "Item", string.Empty, null, InventoryItemCategory.General, InventoryItemRarity.Common,
                true, 99, 0f, false, true, string.Empty);
            created.Add(item);
            var entry = new InventoryVendorEntryDefinition(item, initial, InventoryCurrencyRequirementMode.Any,
                new[] { new InventoryCurrencyPrice(Free(), 0) });
            entry.EditorSetRestock(rule, interval, mode, amount);
            return entry;
        }
    }
}
