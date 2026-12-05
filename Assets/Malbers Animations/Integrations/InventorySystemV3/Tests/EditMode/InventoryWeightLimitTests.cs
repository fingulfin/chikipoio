using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The carry limit: Encumber never refuses anything; Block refuses what would go over it, everywhere.</summary>
    public sealed class InventoryWeightLimitTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryItemDefinition ore;   // 2 kg, stackable
        private InventoryItemDefinition sword; // 6 kg, unique

        [SetUp]
        public void SetUp()
        {
            ore = Item("ore", "Ore", true, 2f);
            sword = Item("sword", "Sword", false, 6f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Block_AddsOnlyWhatFitsAndSaysWhy()
        {
            var bag = new InventoryContainer(new InventoryCapacityRules(10, null, 10f, true));
            InventoryOperationResult added = bag.Add(ore, 8);
            Assert.That(added.Code, Is.EqualTo(InventoryOperationCode.Partial));
            Assert.That(added.QuantityChanged, Is.EqualTo(5), "5 × 2 kg fills the 10 kg limit.");
            StringAssert.Contains("too heavy", added.Message);
            Assert.That(bag.TotalWeight, Is.EqualTo(10f).Within(0.001f));

            InventoryOperationResult refused = bag.Add(ore, 1);
            Assert.That(refused.Code, Is.EqualTo(InventoryOperationCode.TooHeavy));
            Assert.That(bag.GetAddableQuantity(ore), Is.Zero);
        }

        [Test]
        public void Block_RefusesUniqueItemsAndSlotTransfersThatGoOver()
        {
            var bag = new InventoryContainer(new InventoryCapacityRules(10, null, 10f, true));
            bag.Add(ore, 3); // 6 kg
            var state = new InventoryItemState(sword, 1, 0, 1, "sword-1", InventoryItemModifications.None);
            Assert.That(bag.TryInsertExisting(state, out _).Code, Is.EqualTo(InventoryOperationCode.TooHeavy), "6 + 6 kg is over 10.");

            var chest = new InventoryContainer(10);
            chest.TryInsertExisting(state, out int chestSlot);
            InventoryOperationResult transfer = InventoryTransferService.TransferToSlot(chest, bag, chestSlot, 5);
            Assert.That(transfer.Code, Is.EqualTo(InventoryOperationCode.TooHeavy));
            Assert.That(chest.GetTotalQuantity("sword"), Is.EqualTo(1), "Nothing moved.");
        }

        [Test]
        public void Block_StillAllowsSwapsThatLightenTheBag()
        {
            var bag = new InventoryContainer(new InventoryCapacityRules(4, null, 7f, true));
            bag.TryInsertExisting(new InventoryItemState(sword, 1, 0, 1, "sword-1", InventoryItemModifications.None), out int swordSlot);
            var chest = new InventoryContainer(4);
            chest.Add(ore, 1);
            // Swapping the 6 kg sword for 2 kg of ore makes the bag lighter, so it is allowed.
            Assert.That(InventoryTransferService.TransferToSlot(chest, bag, 0, swordSlot).Succeeded, Is.True);
            Assert.That(bag.TotalWeight, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void Encumber_NeverRefusesAndLoadingASaveIsNeverRefused()
        {
            var encumber = new InventoryContainer(new InventoryCapacityRules(10, null, 10f, false));
            Assert.That(encumber.Add(ore, 9).Code, Is.EqualTo(InventoryOperationCode.Success), "Over the limit, but only slowed down.");

            var blocking = new InventoryContainer(new InventoryCapacityRules(10, null, 10f, true));
            Assert.That(blocking.TryRestore(encumber.Capture(), out string error), Is.True, error);
            Assert.That(blocking.TotalWeight, Is.EqualTo(18f).Within(0.001f), "A save over the limit still loads in full.");
        }

        [Test]
        public void TheCapacityProfile_DefaultsToEncumber()
        {
            InventoryCapacityProfile profile = Track(ScriptableObject.CreateInstance<InventoryCapacityProfile>());
            profile.EditorSetMaxCarryWeight(10f);
            Assert.That(profile.OverLimit, Is.EqualTo(InventoryOverLimitMode.Encumber));
            Assert.That(profile.CreateRules().BlocksOverWeight, Is.False);
            profile.EditorSetOverLimit(InventoryOverLimitMode.Block);
            Assert.That(profile.CreateRules().BlocksOverWeight, Is.True);
        }

        private InventoryItemDefinition Item(string id, string name, bool stackable, float weight)
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, name, string.Empty, null, InventoryItemCategory.General, InventoryItemRarity.Common,
                stackable, 99, weight, false, true, string.Empty);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
