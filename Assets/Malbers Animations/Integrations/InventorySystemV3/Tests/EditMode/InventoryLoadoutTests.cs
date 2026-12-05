using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryLoadoutTests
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
        public void Equipment_RejectsNonEquippableItem()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore");
            var equipment = new EquipmentLoadout();

            InventoryLoadoutOperationResult result = equipment.Equip(ore);

            Assert.That(result.Code, Is.EqualTo(InventoryLoadoutOperationCode.NotEquippable));
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null);
        }

        [Test]
        public void Equipment_ReplacesItemInTheSameSlot()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            equipment.Equip(sword);

            InventoryLoadoutOperationResult result = equipment.Equip(axe);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.ReplacedItem, Is.SameAs(sword));
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(axe));
        }

        // --- Instance-aware equipment ---

        [Test]
        public void Equip_TwoDistinctCopiesOccupyBothHandsIndependently()
        {
            // Axe X in the main hand and identical axe Y in the off hand: both equipped, each tracked exactly.
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            string mainHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string offHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);

            Assert.That(equipment.Equip(axe, "axe-X", mainHand).Succeeded, Is.True);
            Assert.That(equipment.Equip(axe, "axe-Y", offHand).Succeeded, Is.True);

            Assert.That(equipment.CountEquipped("axe"), Is.EqualTo(2));
            Assert.That(equipment.IsInstanceEquipped("axe-X"), Is.True);
            Assert.That(equipment.IsInstanceEquipped("axe-Y"), Is.True);
            Assert.That(equipment.GetEquippedInstanceId(mainHand), Is.EqualTo("axe-X"));
            Assert.That(equipment.GetEquippedInstanceId(offHand), Is.EqualTo("axe-Y"));
        }

        [Test]
        public void Equip_SameCopyMovesBetweenHandsInsteadOfDuplicating()
        {
            // Re-equipping the SAME physical copy into another slot must vacate the first (one instance, one slot),
            // preventing one owned weapon from appearing in both hands.
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            string mainHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string offHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);

            equipment.Equip(axe, "axe-X", mainHand);
            equipment.Equip(axe, "axe-X", offHand);

            Assert.That(equipment.CountEquipped("axe"), Is.EqualTo(1));
            Assert.That(equipment.GetEquipped(mainHand), Is.Null);
            Assert.That(equipment.GetEquippedInstanceId(offHand), Is.EqualTo("axe-X"));
        }

        [Test]
        public void IsInstanceEquipped_DistinguishesIdenticalCopies()
        {
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            equipment.Equip(axe, "axe-X", equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand));

            Assert.That(equipment.IsInstanceEquipped("axe-X"), Is.True);
            Assert.That(equipment.IsInstanceEquipped("axe-Y"), Is.False);
            Assert.That(equipment.TryGetSlotForInstance("axe-X", out string slot), Is.True);
            Assert.That(slot, Is.EqualTo(equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)));
        }

        [Test]
        public void Capture_RoundTripsInstanceIds()
        {
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var source = new EquipmentLoadout();
            string offHand = source.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            source.Equip(axe, "axe-Y", offHand);

            var restored = new EquipmentLoadout();
            Assert.That(restored.TryRestore(source.Capture(), out _), Is.True);

            Assert.That(restored.GetEquippedInstanceId(offHand), Is.EqualTo("axe-Y"));
        }

        [Test]
        public void TryRestore_RejectsSameInstanceInTwoSlots()
        {
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            var snapshots = new[]
            {
                new EquipmentSlotSnapshot(equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand), axe, "axe-X"),
                new EquipmentSlotSnapshot(equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand), axe, "axe-X")
            };

            bool restored = equipment.TryRestore(snapshots, out string error);

            Assert.That(restored, Is.False);
            Assert.That(error, Does.Contain("more than one equipment slot"));
        }

        [Test]
        public void Equipment_ClearsBindingWhenItemIsNoLongerOwned()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            equipment.Equip(sword);

            bool changed = equipment.ClearUnavailable(itemId => false);

            Assert.That(changed, Is.True);
            Assert.That(equipment.IsEquipped("sword"), Is.False);
        }

        [Test]
        public void Hotbar_AssignsActivatesAndClearsStableBinding()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple");
            var hotbar = new HotbarBindings(4);

            Assert.That(hotbar.Assign(2, apple).Succeeded, Is.True);
            Assert.That(hotbar.Activate(2).Succeeded, Is.True);
            Assert.That(hotbar.ActiveIndex, Is.EqualTo(2));
            Assert.That(hotbar.GetAssignment(2), Is.SameAs(apple));
            Assert.That(hotbar.Clear(2).Succeeded, Is.True);
            Assert.That(hotbar.GetAssignment(2), Is.Null);
        }

        [Test]
        public void Hotbar_MoveOrSwap_ReordersAssignmentsAndActiveSlot()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple");
            InventoryItemDefinition sword = CreateItem("sword", "Sword");
            var hotbar = new HotbarBindings(4);
            hotbar.Assign(0, apple);
            hotbar.Assign(1, sword);
            hotbar.Activate(0);

            InventoryLoadoutOperationResult result = hotbar.MoveOrSwap(0, 1);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(hotbar.GetAssignment(0), Is.SameAs(sword));
            Assert.That(hotbar.GetAssignment(1), Is.SameAs(apple));
            Assert.That(hotbar.ActiveIndex, Is.EqualTo(1));
        }

        [Test]
        public void Hotbar_RejectsItemThatDisallowsHotbarUse()
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                "quest", "Quest Item", "Protected", null, InventoryItemCategory.KeyItem,
                InventoryItemRarity.Common, false, 1, 0f, false, false, string.Empty,
                InventoryEquipmentSlot.None, false, false, 0, 0, 0, false);
            createdObjects.Add(item);
            var hotbar = new HotbarBindings(4);

            InventoryLoadoutOperationResult result = hotbar.Assign(0, item);

            Assert.That(result.Code, Is.EqualTo(InventoryLoadoutOperationCode.NotAllowed));
            Assert.That(hotbar.GetAssignment(0), Is.Null);
        }

        [Test]
        public void LoadoutJson_RoundTripsEquipmentHotbarAndActiveSlot()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple");
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(apple, sword);
            var sourceEquipment = new EquipmentLoadout();
            var sourceHotbar = new HotbarBindings(4);
            sourceEquipment.Equip(sword);
            sourceHotbar.Assign(0, apple);
            sourceHotbar.Assign(1, sword);
            sourceHotbar.Activate(1);
            string json = JsonUtility.ToJson(InventoryLoadoutSaveService.CreateData(sourceEquipment, sourceHotbar));
            var restoredEquipment = new EquipmentLoadout();
            var restoredHotbar = new HotbarBindings(4);

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                json, restoredEquipment, restoredHotbar, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restoredEquipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
            Assert.That(restoredHotbar.GetAssignment(0), Is.SameAs(apple));
            Assert.That(restoredHotbar.GetAssignment(1), Is.SameAs(sword));
            Assert.That(restoredHotbar.ActiveIndex, Is.EqualTo(1));
        }

        [Test]
        public void LoadoutJson_RoundTripsMultipleOccupiedSlots()
        {
            // Dual wield / sword + shield keep several equipment slots occupied at once. All of
            // them must survive a save/load round trip so the Super Item bridge can rebuild every equipped
            // item on load (not just the main hand).
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition shield = CreateItem("shield", "Shield", InventoryEquipmentSlot.OffHand);
            InventoryItemCatalog catalog = CreateCatalog(sword, shield);
            var sourceEquipment = new EquipmentLoadout();
            var sourceHotbar = new HotbarBindings(4);
            sourceEquipment.Equip(sword);
            sourceEquipment.Equip(shield);

            string json = JsonUtility.ToJson(InventoryLoadoutSaveService.CreateData(sourceEquipment, sourceHotbar));
            var restoredEquipment = new EquipmentLoadout();
            var restoredHotbar = new HotbarBindings(4);

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                json, restoredEquipment, restoredHotbar, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restoredEquipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
            Assert.That(restoredEquipment.GetEquipped(InventoryEquipmentSlot.OffHand), Is.SameAs(shield));
        }

        [Test]
        public void Equip_PlacesMainHandWeaponInChosenOffHandSlot()
        {
            // The off-hand equip button routes a main-hand weapon into the off hand for dual wielding.
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            var equipment = new EquipmentLoadout();
            string offHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);

            InventoryLoadoutOperationResult result = equipment.Equip(sword, offHand);

            Assert.That(result.Code, Is.EqualTo(InventoryLoadoutOperationCode.Success), result.Message);
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.OffHand), Is.SameAs(sword));
        }

        [Test]
        public void LoadoutJson_RoundTripsWeaponEquippedInNonDefaultSlot()
        {
            // A main-hand weapon dual-wielded into the off hand must survive save/load (a non-default slot).
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword);
            var sourceEquipment = new EquipmentLoadout();
            var sourceHotbar = new HotbarBindings(4);
            string offHand = sourceEquipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            sourceEquipment.Equip(sword, offHand);

            string json = JsonUtility.ToJson(InventoryLoadoutSaveService.CreateData(sourceEquipment, sourceHotbar));
            var restoredEquipment = new EquipmentLoadout();
            var restoredHotbar = new HotbarBindings(4);

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                json, restoredEquipment, restoredHotbar, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restoredEquipment.GetEquipped(InventoryEquipmentSlot.OffHand), Is.SameAs(sword));
        }

        [Test]
        public void CorruptLoadout_DoesNotMutateExistingBindings()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword);
            var equipment = new EquipmentLoadout();
            var hotbar = new HotbarBindings(4);
            equipment.Equip(sword);
            hotbar.Assign(0, sword);

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                "{not valid json", equipment, hotbar, catalog);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
            Assert.That(hotbar.GetAssignment(0), Is.SameAs(sword));
        }

        [Test]
        public void IncompatibleEquipmentSave_IsRejectedBeforeMutation()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore");
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(ore, sword);
            var equipment = new EquipmentLoadout();
            var hotbar = new HotbarBindings(4);
            equipment.Equip(sword);
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = InventoryLoadoutSaveService.CurrentSchemaVersion,
                hotbarCapacity = 4,
                activeHotbarIndex = 0,
                equipment = new List<EquipmentSlotSaveData>
                {
                    new EquipmentSlotSaveData
                    {
                        slot = (int)InventoryEquipmentSlot.MainHand,
                        itemId = ore.ItemId
                    }
                }
            };

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                JsonUtility.ToJson(data), equipment, hotbar, catalog);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
        }

        [Test]
        public void Hotbar_ExactBindingRoundTripsInstanceId()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            var source = new HotbarBindings(4);
            source.Assign(0, sword, "sword-A");

            var restored = new HotbarBindings(4);
            Assert.That(restored.TryRestore(source.Capture(), 0, out _), Is.True);

            Assert.That(restored.GetAssignment(0), Is.SameAs(sword));
            Assert.That(restored.GetAssignmentInstanceId(0), Is.EqualTo("sword-A"));
        }

        [Test]
        public void Hotbar_SameInstanceCannotOccupyTwoSlots()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            var hotbar = new HotbarBindings(4);
            hotbar.Assign(0, sword, "sword-A");

            hotbar.Assign(1, sword, "sword-A");

            Assert.That(hotbar.GetAssignment(0), Is.Null);
            Assert.That(hotbar.GetAssignmentInstanceId(1), Is.EqualTo("sword-A"));
        }

        [Test]
        public void LoadoutJson_RoundTripsExactBindingsAgainstOwnedContainer()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword);
            var owner = new InventoryContainer(4);
            owner.Add(sword, 1);
            string instanceId = owner.GetSlot(0).InstanceId;
            var sourceEquipment = new EquipmentLoadout();
            var sourceHotbar = new HotbarBindings(4);
            sourceEquipment.Equip(sword, instanceId, sourceEquipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand));
            sourceHotbar.Assign(0, sword, instanceId);

            string json = JsonUtility.ToJson(InventoryLoadoutSaveService.CreateData(sourceEquipment, sourceHotbar));
            var restoredEquipment = new EquipmentLoadout();
            var restoredHotbar = new HotbarBindings(4);
            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                json, restoredEquipment, restoredHotbar, catalog, owner);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restoredEquipment.GetEquippedInstanceId(
                restoredEquipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)), Is.EqualTo(instanceId));
            Assert.That(restoredHotbar.GetAssignmentInstanceId(0), Is.EqualTo(instanceId));
        }

        [Test]
        public void LegacyLoadout_MigratesIdenticalEquipmentCopiesDeterministicallyWithoutReuse()
        {
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(axe);
            var owner = new InventoryContainer(4);
            owner.Add(axe, 2);
            string firstInstance = owner.GetSlot(0).InstanceId;
            string secondInstance = owner.GetSlot(1).InstanceId;
            var equipment = new EquipmentLoadout();
            var hotbar = new HotbarBindings(4);
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = 2,
                hotbarCapacity = 4,
                activeHotbarIndex = 0,
                equipment = new List<EquipmentSlotSaveData>
                {
                    new EquipmentSlotSaveData { slotId = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand), itemId = axe.ItemId },
                    new EquipmentSlotSaveData { slotId = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand), itemId = axe.ItemId }
                }
            };

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                JsonUtility.ToJson(data), equipment, hotbar, catalog, owner);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(equipment.GetEquippedInstanceId(equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)),
                Is.EqualTo(firstInstance));
            Assert.That(equipment.GetEquippedInstanceId(equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand)),
                Is.EqualTo(secondInstance));
        }

        [Test]
        public void ExactBinding_WithMismatchedDefinition_IsRejectedWithoutMutation()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword, axe);
            var owner = new InventoryContainer(4);
            owner.Add(sword, 1);
            var equipment = new EquipmentLoadout();
            equipment.Equip(sword, owner.GetSlot(0).InstanceId,
                equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand));
            var hotbar = new HotbarBindings(4);
            hotbar.Assign(0, sword, owner.GetSlot(0).InstanceId);
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = InventoryLoadoutSaveService.CurrentSchemaVersion,
                hotbarCapacity = 4,
                activeHotbarIndex = 0,
                equipment = new List<EquipmentSlotSaveData>
                {
                    new EquipmentSlotSaveData
                    {
                        slotId = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand),
                        itemId = axe.ItemId,
                        instanceId = owner.GetSlot(0).InstanceId
                    }
                }
            };

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                JsonUtility.ToJson(data), equipment, hotbar, catalog, owner);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
            Assert.That(hotbar.GetAssignment(0), Is.SameAs(sword));
        }

        [Test]
        public void StaleExactBindings_ArePrunedAndReportedWithoutFailingLoad()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword);
            var owner = new InventoryContainer(4);
            var equipment = new EquipmentLoadout();
            var hotbar = new HotbarBindings(4);
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = InventoryLoadoutSaveService.CurrentSchemaVersion,
                hotbarCapacity = 4,
                activeHotbarIndex = 0,
                equipment = new List<EquipmentSlotSaveData>
                {
                    new EquipmentSlotSaveData
                    {
                        slotId = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand),
                        itemId = sword.ItemId,
                        instanceId = "missing-instance"
                    }
                },
                hotbar = new List<HotbarSlotSaveData>
                {
                    new HotbarSlotSaveData { slotIndex = 0, itemId = sword.ItemId, instanceId = "missing-instance" }
                }
            };

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                JsonUtility.ToJson(data), equipment, hotbar, catalog, owner);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(result.Message, Does.Contain("adjustment"));
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null);
            Assert.That(hotbar.GetAssignment(0), Is.Null);
        }

        [Test]
        public void InvalidHotbarData_DoesNotPartiallyRestoreEquipment()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition axe = CreateItem("axe", "Axe", InventoryEquipmentSlot.MainHand);
            InventoryItemCatalog catalog = CreateCatalog(sword, axe);
            var equipment = new EquipmentLoadout();
            equipment.Equip(sword);
            var hotbar = new HotbarBindings(4);
            hotbar.Assign(0, sword);
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = InventoryLoadoutSaveService.CurrentSchemaVersion,
                hotbarCapacity = 4,
                activeHotbarIndex = 0,
                equipment = new List<EquipmentSlotSaveData>
                {
                    new EquipmentSlotSaveData { slotId = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand), itemId = axe.ItemId }
                },
                hotbar = new List<HotbarSlotSaveData>
                {
                    new HotbarSlotSaveData { slotIndex = 0, itemId = sword.ItemId },
                    new HotbarSlotSaveData { slotIndex = 0, itemId = axe.ItemId }
                }
            };

            InventoryPersistenceResult result = InventoryLoadoutSaveService.TryApplyJson(
                JsonUtility.ToJson(data), equipment, hotbar, catalog);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.SameAs(sword));
            Assert.That(hotbar.GetAssignment(0), Is.SameAs(sword));
        }

        private InventoryItemDefinition CreateItem(
            string id,
            string displayName,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                id, displayName, displayName + " description", null, InventoryItemCategory.General,
                InventoryItemRarity.Common, false, 1, 1f, false, true, string.Empty, equipmentSlot);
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
    }
}
