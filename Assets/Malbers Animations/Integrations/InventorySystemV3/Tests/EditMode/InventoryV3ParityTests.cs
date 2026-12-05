using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryV3ParityTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void NonStackableItems_GetUniqueStableInstanceIds()
        {
            InventoryItemDefinition sword = Item("sword", false, 1);
            var inventory = new InventoryContainer(3);
            inventory.Add(sword, 2);

            string first = inventory.GetSlot(0).InstanceId;
            string second = inventory.GetSlot(1).InstanceId;
            Assert.That(first, Is.Not.Empty);
            Assert.That(second, Is.Not.Empty.And.Not.EqualTo(first));

            inventory.Move(0, 2);
            Assert.That(inventory.GetSlot(2).InstanceId, Is.EqualTo(first));
        }

        [Test]
        public void SchemaThree_RoundTripsInstanceIdAndLegacyGeneratesOne()
        {
            InventoryItemDefinition sword = Item("sword", false, 1);
            InventoryItemCatalog catalog = Catalog(sword);
            var source = new InventoryContainer(2);
            source.TryRestore(new[] { new InventorySlotSnapshot(0, sword, 1, 0, 1, "stable-instance") }, out _);
            var restored = new InventoryContainer(2);

            InventoryPersistenceResult current = InventorySaveService.TryApplyJson(
                JsonUtility.ToJson(InventorySaveService.CreateData(source, "test")), restored, catalog);
            Assert.That(current.Succeeded, Is.True, current.Message);
            Assert.That(restored.GetSlot(0).InstanceId, Is.EqualTo("stable-instance"));

            var legacy = new InventorySaveData
            {
                schemaVersion = 2,
                capacity = 2,
                slots = new List<InventorySlotSaveData>
                {
                    new InventorySlotSaveData { slotIndex = 0, itemId = sword.ItemId, quantity = 1 }
                }
            };
            var migrated = new InventoryContainer(2);
            Assert.That(InventorySaveService.TryApplyJson(JsonUtility.ToJson(legacy), migrated, catalog).Succeeded, Is.True);
            Assert.That(migrated.GetSlot(0).InstanceId, Is.Not.Empty);
        }

        [Test]
        public void LootTable_IsDeterministicAndHonoursNoDuplicates()
        {
            InventoryItemDefinition apple = Item("apple", true, 20);
            InventoryItemDefinition ore = Item("ore", true, 20);
            InventoryLootTable table = ScriptableObject.CreateInstance<InventoryLootTable>();
            table.EditorSetData(new[]
            {
                new InventoryLootTableEntry(apple, 1f, 1, 3),
                new InventoryLootTableEntry(ore, 1f, 2, 4)
            }, 2, 2, false);
            created.Add(table);

            IReadOnlyList<InventoryLootRoll> a = table.Roll(42);
            IReadOnlyList<InventoryLootRoll> b = table.Roll(42);
            Assert.That(a.Count, Is.EqualTo(2));
            Assert.That(a[0].Item, Is.SameAs(b[0].Item));
            Assert.That(a[0].Quantity, Is.EqualTo(b[0].Quantity));
            Assert.That(a[1].Item, Is.Not.SameAs(a[0].Item));
        }

        [Test]
        public void IndependentLootAndGenericSpawner_AreDeterministicAndUsePerEntryRules()
        {
            InventoryItemDefinition apple = Item("apple", true, 20);
            InventoryItemDefinition ore = Item("ore", true, 50);
            InventoryLootTable table = ScriptableObject.CreateInstance<InventoryLootTable>();
            table.EditorSetData(new[]
            {
                new InventoryLootTableEntry(apple, 1f, 1f, 2, 2),
                new InventoryLootTableEntry(ore, 1f, 0f, 4, 4)
            }, 0, 0, false);
            table.EditorSetContract("test.loot", InventoryLootStrategy.IndependentChance);
            created.Add(table);

            IReadOnlyList<InventoryLootRoll> independent = table.Roll(17);
            Assert.That(table.TableId, Is.EqualTo("test.loot"));
            Assert.That(independent.Count, Is.EqualTo(1));
            Assert.That(independent[0].Item, Is.SameAs(apple));

            var gameObject = new GameObject("Spawner Test");
            created.Add(gameObject);
            InventoryWorldSpawner spawner = gameObject.AddComponent<InventoryWorldSpawner>();
            spawner.EditorConfigure(null, InventoryLootDelivery.ScatteredWorldDrops, new[]
            {
                new InventoryWorldSpawnEntry(ore, 1f, 2, 2, 3, 3),
                new InventoryWorldSpawnEntry(apple, 0f, 1, 1, 1, 1)
            }, null, null, null, gameObject.transform, 2f, false, 12);
            IReadOnlyList<InventoryLootRoll> generic = spawner.RollGenericEntries(12);
            Assert.That(generic.Count, Is.EqualTo(2));
            Assert.That(generic[0].Quantity, Is.EqualTo(3));
        }

        [Test]
        public void ChestTargetedTransfer_SupportsPartialMergeAndWholeStackSwap()
        {
            InventoryItemDefinition apple = Item("apple", true, 20);
            InventoryItemDefinition ore = Item("ore", true, 50);
            var player = new InventoryContainer(4);
            var chest = new InventoryContainer(4);
            player.Add(apple, 8);
            chest.Add(apple, 18);

            InventoryOperationResult merge = InventoryTransferService.TransferToSlot(player, chest, 0, 0, 5);
            Assert.That(merge.Code, Is.EqualTo(InventoryOperationCode.Partial));
            Assert.That(merge.QuantityChanged, Is.EqualTo(2));
            Assert.That(player.GetSlot(0).Quantity, Is.EqualTo(6));
            Assert.That(chest.GetSlot(0).Quantity, Is.EqualTo(20));

            player.Add(ore, 1);
            InventoryOperationResult swap = InventoryTransferService.TransferToSlot(player, chest, 1, 0);
            Assert.That(swap.Succeeded, Is.True, swap.Message);
            Assert.That(player.GetSlot(1).Definition, Is.SameAs(apple));
            Assert.That(chest.GetSlot(0).Definition, Is.SameAs(ore));
        }

        [Test]
        public void DynamicCurrencies_EnforceCapsRecordHistoryAndExchange()
        {
            InventoryCurrencyDefinition gold = Currency("gold", 100, 1f);
            InventoryCurrencyDefinition silver = Currency("silver", 1000, 0.1f);
            var ledger = new InventoryCurrencyLedger(new[] { gold, silver });

            Assert.That(ledger.Add("gold", 120, "seed"), Is.True);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(100));
            Assert.That(ledger.Exchange("gold", "silver", 10), Is.True);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(90));
            Assert.That(ledger.GetBalance("silver"), Is.EqualTo(100));
            Assert.That(ledger.History.Count, Is.EqualTo(3));
        }

        [Test]
        public void VendorAnyAndAllCurrencyModesChargeCorrectly()
        {
            InventoryCurrencyDefinition gold = Currency("gold", 0, 1f);
            InventoryCurrencyDefinition token = Currency("token", 0, 2f);
            InventoryItemDefinition item = Item("potion", true, 10);
            InventoryVendorDefinition vendor = ScriptableObject.CreateInstance<InventoryVendorDefinition>();
            vendor.EditorSetData("vendor", "Vendor", new[]
            {
                new InventoryVendorEntryDefinition(item, 5, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 10), new InventoryCurrencyPrice(token, 2) }),
                new InventoryVendorEntryDefinition(item, 5, InventoryCurrencyRequirementMode.All,
                    new[] { new InventoryCurrencyPrice(gold, 3), new InventoryCurrencyPrice(token, 1) })
            });
            created.Add(vendor);
            var ledger = new InventoryCurrencyLedger(new[] { gold, token });
            ledger.Add("gold", 100);
            ledger.Add("token", 10);
            var inventory = new InventoryContainer(4);
            var stock = new InventoryVendorStock(vendor);

            Assert.That(stock.Purchase(0, 1, "token", ledger, inventory).Succeeded, Is.True);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(100));
            Assert.That(ledger.GetBalance("token"), Is.EqualTo(8));
            Assert.That(stock.Purchase(1, 1, null, ledger, inventory).Succeeded, Is.True);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(97));
            Assert.That(ledger.GetBalance("token"), Is.EqualTo(7));
        }

        [Test]
        public void EncryptedJson_RoundTripsAndRejectsTampering()
        {
            string path = Path.Combine(Path.GetTempPath(), $"inventory-v3-{System.Guid.NewGuid():N}.save");
            try
            {
                InventoryEncryptedJsonFile.WriteAllText(path, "{\"value\":42}", "correct horse battery staple");
                Assert.That(InventoryEncryptedJsonFile.ReadAllText(path, "correct horse battery staple"), Is.EqualTo("{\"value\":42}"));
                Assert.Throws<CryptographicException>(() => InventoryEncryptedJsonFile.ReadAllText(path, "wrong"));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            }
        }

        private InventoryItemDefinition Item(string id, bool stackable, int stackLimit)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common,
                stackable, stackLimit, 1f, true, true, string.Empty);
            created.Add(item);
            return item;
        }

        private InventoryCurrencyDefinition Currency(string id, long cap, float rate)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, id, null, cap, rate);
            created.Add(currency);
            return currency;
        }

        private InventoryItemCatalog Catalog(params InventoryItemDefinition[] items)
        {
            InventoryItemCatalog catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            catalog.EditorSetItems(items);
            created.Add(catalog);
            return catalog;
        }
    }
}
