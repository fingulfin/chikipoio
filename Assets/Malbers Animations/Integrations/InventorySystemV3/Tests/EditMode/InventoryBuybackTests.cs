using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The buyback list (SHOPS_PLAN S3): newest first, capped, and saved with the exact item.</summary>
    public sealed class InventoryBuybackTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Buyback_KeepsTheNewestFirst_AndDropsTheOldestPastItsCap()
        {
            InventoryItemDefinition ore = Item("ore", true);
            var buyback = new InventoryVendorBuyback(3);
            int changes = 0;
            buyback.Changed += () => changes++;
            for (int i = 1; i <= 4; i++) buyback.Add(new InventoryBuybackRecord(new InventoryItemState(ore, i, 0, 0, null), "gold", 5, i));
            Assert.That(buyback.Count, Is.EqualTo(3));
            Assert.That(buyback.Get(0).Quantity, Is.EqualTo(4), "Newest first.");
            Assert.That(buyback.Get(2).Quantity, Is.EqualTo(2), "The first sale dropped off.");
            Assert.That(buyback.Get(0).TotalPaid, Is.EqualTo(20));
            Assert.That(changes, Is.EqualTo(4));
            Assert.That(new InventoryVendorBuyback().Capacity, Is.EqualTo(10), "Ten by default (SH-D1).");
        }

        [Test]
        public void Buyback_SavesAndRestoresTheExactItem()
        {
            InventoryItemDefinition sword = Item("sword", false, 100);
            InventoryItemDefinition ore = Item("ore", true);
            InventoryItemCatalog catalog = Catalog(sword, ore);
            var mods = new InventoryItemModifications(3, new[] { "gem.ruby", "" }, new[] { "rune.el" }, "ench.flame", 4);
            var buyback = new InventoryVendorBuyback();
            buyback.Add(new InventoryBuybackRecord(new InventoryItemState(ore, 12, 0, 7, null), "gold", 2, 111));
            buyback.Add(new InventoryBuybackRecord(new InventoryItemState(sword, 1, 30, 9, "sword-instance", mods), "gold", 40, 222));

            List<InventoryBuybackSaveData> saved = buyback.Capture();
            string json = JsonUtility.ToJson(new InventoryVendorSnapshot { vendorId = "v", buyback = saved });
            var restored = new InventoryVendorBuyback();
            var loaded = JsonUtility.FromJson<InventoryVendorSnapshot>(json);
            Assert.That(restored.CanRestore(loaded.buyback, catalog, out string error), Is.True, error);
            Assert.That(restored.Restore(loaded.buyback, catalog), Is.True);

            Assert.That(restored.Count, Is.EqualTo(2));
            InventoryBuybackRecord blade = restored.Get(0);
            Assert.That(blade.Item.Definition, Is.EqualTo(sword));
            Assert.That(blade.Item.InstanceId, Is.EqualTo("sword-instance"));
            Assert.That(blade.Item.Durability, Is.EqualTo(30));
            Assert.That(blade.Item.AcquiredOrder, Is.EqualTo(9));
            Assert.That(blade.Item.Modifications, Is.EqualTo(mods));
            Assert.That(blade.UnitPaid, Is.EqualTo(40));
            Assert.That(blade.SoldAtUtcTicks, Is.EqualTo(222));
            Assert.That(restored.Get(1).Quantity, Is.EqualTo(12));
        }

        [Test]
        public void Buyback_RefusesRecordsItCannotRebuild_AndOlderSavesHaveNone()
        {
            InventoryItemDefinition sword = Item("sword", false, 100);
            InventoryItemCatalog catalog = Catalog(sword);
            var buyback = new InventoryVendorBuyback();

            var unknown = new List<InventoryBuybackSaveData> { Saved("missing", 1, "x") };
            Assert.That(buyback.CanRestore(unknown, catalog, out string error), Is.False);
            StringAssert.Contains("missing", error);
            var noInstance = new List<InventoryBuybackSaveData> { Saved("sword", 1, "") };
            Assert.That(buyback.CanRestore(noInstance, catalog, out _), Is.False, "A unique item needs its instance.");
            var twoSwords = new List<InventoryBuybackSaveData> { Saved("sword", 2, "a") };
            Assert.That(buyback.CanRestore(twoSwords, catalog, out _), Is.False);

            // A world save from before buyback existed has no buyback field.
            var old = JsonUtility.FromJson<InventoryVendorSnapshot>("{\"vendorId\":\"v\",\"stock\":[1,2],\"balances\":[]}");
            Assert.That(buyback.CanRestore(old.buyback, catalog, out _), Is.True);
            Assert.That(buyback.Restore(old.buyback, catalog), Is.True);
            Assert.That(buyback.Count, Is.EqualTo(0));
        }

        private static InventoryBuybackSaveData Saved(string id, int quantity, string instance) => new InventoryBuybackSaveData
        {
            item = new InventorySlotSaveData { itemId = id, quantity = quantity, instanceId = instance },
            currencyId = "gold",
            unitPaid = 5
        };

        private InventoryItemCatalog Catalog(params InventoryItemDefinition[] items)
        {
            InventoryItemCatalog catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            created.Add(catalog);
            catalog.EditorSetItems(items);
            return catalog;
        }

        private InventoryItemDefinition Item(string id, bool stackable, int durability = 0)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common, stackable, stackable ? 99 : 1, 1f,
                false, true, string.Empty, itemSellPriceGold: 5, itemMaxDurability: durability);
            created.Add(item);
            return item;
        }
    }
}
