using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryContainerTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object createdObject in createdObjects)
            {
                Object.DestroyImmediate(createdObject);
            }

            createdObjects.Clear();
        }

        [Test]
        public void Add_FillsExistingStacksBeforeEmptySlots()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            var inventory = new InventoryContainer(3);

            inventory.Add(apple, 7);
            InventoryOperationResult result = inventory.Add(apple, 8);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(inventory.GetSlot(0).Quantity, Is.EqualTo(10));
            Assert.That(inventory.GetSlot(1).Quantity, Is.EqualTo(5));
            Assert.That(inventory.OccupiedSlotCount, Is.EqualTo(2));
        }

        [Test]
        public void Add_ReturnsPartialWhenCapacityIsInsufficient()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 5);
            var inventory = new InventoryContainer(1);

            InventoryOperationResult result = inventory.Add(ore, 8);

            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.Partial));
            Assert.That(result.QuantityChanged, Is.EqualTo(5));
            Assert.That(inventory.GetTotalQuantity("ore"), Is.EqualTo(5));
        }

        [Test]
        public void Move_MergesStacksWithoutExceedingLimit()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            var inventory = new InventoryContainer(3);
            inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, apple, 7),
                new InventorySlotSnapshot(1, apple, 8)
            }, out _);

            InventoryOperationResult result = inventory.Move(0, 1);

            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.Partial));
            Assert.That(inventory.GetSlot(0).Quantity, Is.EqualTo(5));
            Assert.That(inventory.GetSlot(1).Quantity, Is.EqualTo(10));
        }

        [Test]
        public void Move_SwapsDifferentItems()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            InventoryItemDefinition sword = CreateItem("sword", "Sword", false, 1);
            var inventory = new InventoryContainer(2);
            inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, apple, 4),
                new InventorySlotSnapshot(1, sword, 1)
            }, out _);

            InventoryOperationResult result = inventory.Move(0, 1);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(inventory.GetSlot(0).Definition, Is.SameAs(sword));
            Assert.That(inventory.GetSlot(1).Definition, Is.SameAs(apple));
            Assert.That(inventory.GetSlot(1).Quantity, Is.EqualTo(4));
        }

        [Test]
        public void SortWhere_ReordersOnlyMatchingCategory()
        {
            InventoryItemDefinition zulu = CreateItem("zulu", "Zulu", false, 1, InventoryItemCategory.Weapon);
            InventoryItemDefinition anchor = CreateItem("anchor", "Anchor", false, 1, InventoryItemCategory.Resource);
            InventoryItemDefinition alpha = CreateItem("alpha", "Alpha", false, 1, InventoryItemCategory.Weapon);
            var inventory = new InventoryContainer(3);
            inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, zulu, 1),
                new InventorySlotSnapshot(1, anchor, 1),
                new InventorySlotSnapshot(2, alpha, 1)
            }, out _);

            inventory.SortWhere(InventorySortMode.NameAscending,
                item => item.Category == InventoryItemCategory.Weapon);

            Assert.That(inventory.GetSlot(0).Definition, Is.SameAs(alpha));
            Assert.That(inventory.GetSlot(1).Definition, Is.SameAs(anchor));
            Assert.That(inventory.GetSlot(2).Definition, Is.SameAs(zulu));
        }

        [Test]
        public void RemoveAt_ClearsSlotWhenLastItemIsRemoved()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            var inventory = new InventoryContainer(2);
            inventory.Add(apple, 2);

            InventoryOperationResult result = inventory.RemoveAt(0, 2);

            Assert.That(result.QuantityChanged, Is.EqualTo(2));
            Assert.That(inventory.GetSlot(0).IsEmpty, Is.True);
        }

        [Test]
        public void Sort_OrdersByCategoryThenNameAndCompacts()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", false, 1, InventoryItemCategory.Weapon);
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10, InventoryItemCategory.Consumable);
            var inventory = new InventoryContainer(4);
            inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(2, sword, 1),
                new InventorySlotSnapshot(3, apple, 3)
            }, out _);

            inventory.Sort();

            Assert.That(inventory.GetSlot(0).Definition, Is.SameAs(apple));
            Assert.That(inventory.GetSlot(1).Definition, Is.SameAs(sword));
            Assert.That(inventory.GetSlot(2).IsEmpty, Is.True);
        }

        [Test]
        public void SaveJson_RoundTripsStableItemIds()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            InventoryItemCatalog catalog = CreateCatalog(apple);
            var source = new InventoryContainer(3);
            source.Add(apple, 7);
            string json = JsonUtility.ToJson(InventorySaveService.CreateData(source, "test"));
            var restored = new InventoryContainer(3);

            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(json, restored, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restored.GetTotalQuantity("apple"), Is.EqualTo(7));
        }

        [Test]
        public void SaveJson_RoundTripsDurabilityAndInstanceIdForEquippableItem()
        {
            // An equipped weapon stays in the bag, so its current durability and per-instance id must
            // survive a save/load round trip. Otherwise a damaged weapon would come back at full durability (or
            // change identity) after the Super Item bridge rebuilds an instance for it on load.
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 80);
            InventoryItemCatalog catalog = CreateCatalog(axe);
            var source = new InventoryContainer(3);
            source.Add(axe, 1);
            int index = source.FindFirst("axe");
            source.ChangeDurabilityAt(index, -30);
            InventorySlotState damaged = source.GetSlot(index);
            int expectedDurability = damaged.Durability;
            string expectedInstanceId = damaged.InstanceId;
            Assert.That(expectedDurability, Is.EqualTo(50), "Precondition: 80 max durability, damaged by 30.");
            Assert.That(expectedInstanceId, Is.Not.Empty, "Precondition: a non-stackable item gets an instance id.");

            string json = JsonUtility.ToJson(InventorySaveService.CreateData(source, "test"));
            var restored = new InventoryContainer(3);
            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(json, restored, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            int restoredIndex = restored.FindFirst("axe");
            InventorySlotState restoredSlot = restored.GetSlot(restoredIndex);
            Assert.That(restoredSlot.Durability, Is.EqualTo(expectedDurability));
            Assert.That(restoredSlot.InstanceId, Is.EqualTo(expectedInstanceId));
        }

        [Test]
        public void CorruptSave_DoesNotMutateExistingInventory()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 10);
            InventoryItemCatalog catalog = CreateCatalog(apple);
            var inventory = new InventoryContainer(2);
            inventory.Add(apple, 5);

            InventoryPersistenceResult result = InventorySaveService.TryApplyJson("{not valid json", inventory, catalog);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(5));
        }

        // --- Instance identity ---

        [Test]
        public void Add_GeneratesDistinctInstanceIdsForIdenticalNonStackables()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);

            inventory.Add(axe, 2);

            string first = inventory.GetSlot(0).InstanceId;
            string second = inventory.GetSlot(1).InstanceId;
            Assert.That(first, Is.Not.Empty);
            Assert.That(second, Is.Not.Empty);
            Assert.That(first, Is.Not.EqualTo(second));
        }

        [Test]
        public void FindByInstanceId_LocatesExactCopyAndIgnoresEmptyIds()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);
            inventory.Add(axe, 2);
            string target = inventory.GetSlot(1).InstanceId;

            Assert.That(inventory.FindByInstanceId(target), Is.EqualTo(1));
            Assert.That(inventory.ContainsInstance(target), Is.True);
            Assert.That(inventory.FindByInstanceId(string.Empty), Is.EqualTo(-1));
            Assert.That(inventory.FindByInstanceId("does-not-exist"), Is.EqualTo(-1));
        }

        [Test]
        public void TryInsertExisting_PreservesInstanceIdDurabilityAndOrder()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);
            var state = new InventoryItemState(axe, 1, 37, 12, "instance-A");

            InventoryOperationResult result = inventory.TryInsertExisting(state, out int slotIndex);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(slotIndex, Is.EqualTo(0));
            InventorySlotState slot = inventory.GetSlot(0);
            Assert.That(slot.InstanceId, Is.EqualTo("instance-A"));
            Assert.That(slot.Durability, Is.EqualTo(37));
            Assert.That(slot.AcquiredOrder, Is.EqualTo(12));
        }

        [Test]
        public void TryInsertExisting_RejectsAnInstanceIdAlreadyPresent()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);
            inventory.TryInsertExisting(new InventoryItemState(axe, 1, 50, 1, "instance-A"), out _);

            InventoryOperationResult result =
                inventory.TryInsertExisting(new InventoryItemState(axe, 1, 90, 2, "instance-A"), out _);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(inventory.OccupiedSlotCount, Is.EqualTo(1));
            Assert.That(inventory.GetSlot(0).Durability, Is.EqualTo(50));
        }

        [Test]
        public void RemoveInstance_RemovesOnlyTheTargetedCopy()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);
            inventory.Add(axe, 2);
            string keep = inventory.GetSlot(0).InstanceId;
            string drop = inventory.GetSlot(1).InstanceId;

            InventoryOperationResult result = inventory.RemoveInstance(drop);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(inventory.ContainsInstance(drop), Is.False);
            Assert.That(inventory.ContainsInstance(keep), Is.True);
            Assert.That(inventory.OccupiedSlotCount, Is.EqualTo(1));
        }

        [Test]
        public void TryRestore_RejectsDuplicateInstanceIds()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);

            bool restored = inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, axe, 1, 100, 1, "dup"),
                new InventorySlotSnapshot(1, axe, 1, 100, 2, "dup")
            }, out string error);

            Assert.That(restored, Is.False);
            Assert.That(error, Does.Contain("duplicate instance id"));
        }

        [Test]
        public void TryRestore_RejectsNonStackableQuantityGreaterThanOne()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);

            bool restored = inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, axe, 2, 100, 1, "instance-A")
            }, out _);

            Assert.That(restored, Is.False);
        }

        [Test]
        public void TryRestore_MintsInstanceIdForLegacyNonStackableEntry()
        {
            InventoryItemDefinition axe = CreateDurableEquippable("axe", "Axe", 100);
            var inventory = new InventoryContainer(4);

            bool restored = inventory.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, axe, 1, 100, 1, null)
            }, out _);

            Assert.That(restored, Is.True);
            Assert.That(inventory.GetSlot(0).InstanceId, Is.Not.Empty);
        }

        private InventoryItemDefinition CreateItem(
            string id,
            string displayName,
            bool stackable,
            int stackLimit,
            InventoryItemCategory category = InventoryItemCategory.General)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                id, displayName, displayName + " description", null, category, InventoryItemRarity.Common,
                stackable, stackLimit, 1f, false, true, string.Empty);
            createdObjects.Add(item);
            return item;
        }

        private InventoryItemCatalog CreateCatalog(params InventoryItemDefinition[] items)
        {
            InventoryItemCatalog catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            catalog.EditorSetItems(items);
            createdObjects.Add(catalog);
            return catalog;
        }

        private InventoryItemDefinition CreateDurableEquippable(string id, string displayName, int maxDurability)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                id, displayName, displayName + " description", null, InventoryItemCategory.Weapon,
                InventoryItemRarity.Common, false, 1, 1f, false, true, string.Empty,
                InventoryEquipmentSlot.MainHand, true, true, 0, 0, maxDurability);
            createdObjects.Add(item);
            return item;
        }
    }
}
