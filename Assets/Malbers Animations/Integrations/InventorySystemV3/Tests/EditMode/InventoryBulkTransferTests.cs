using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Take all and Store resources: <see cref="InventoryTransferService.TransferAll"/>.</summary>
    public sealed class InventoryBulkTransferTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in createdObjects) if (value != null) Object.DestroyImmediate(value);
            createdObjects.Clear();
        }

        [Test]
        public void TransferAll_MovesWhatFitsMergingFirstAndReportsWhatStayed()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 20, InventoryItemCategory.Resource);
            InventoryItemDefinition sword = CreateItem("sword", "Sword", false, 1, InventoryItemCategory.Weapon);
            InventoryItemDefinition shield = CreateItem("shield", "Shield", false, 1, InventoryItemCategory.Armour);
            var chest = new InventoryContainer(6);
            var player = new InventoryContainer(3);
            chest.Add(sword, 1);
            chest.Add(shield, 1);
            chest.Add(ore, 6);
            player.Add(ore, 4);
            player.Add(sword, 1);

            InventoryOperationResult result = InventoryTransferService.TransferAll(chest, player, null, out int moved, out int remaining);

            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.Partial), result.Message);
            Assert.That(player.GetTotalQuantity("ore"), Is.EqualTo(10), "Ore merged into the existing stack first, so it used no free slot.");
            Assert.That(moved, Is.EqualTo(2), "Ore and one unstackable fit.");
            Assert.That(remaining, Is.EqualTo(1));
            Assert.That(chest.OccupiedSlotCount, Is.EqualTo(1), "The stack that did not fit stayed in the chest.");
            Assert.That(chest.GetTotalQuantity("sword") + player.GetTotalQuantity("sword"), Is.EqualTo(2), "Nothing was lost.");
            Assert.That(chest.GetTotalQuantity("shield") + player.GetTotalQuantity("shield"), Is.EqualTo(1), "Nothing was lost.");
        }

        [Test]
        public void TransferAll_WithAFilterMovesOnlyMatchingStacks()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 20, InventoryItemCategory.Resource);
            InventoryItemDefinition wood = CreateItem("wood", "Wood", true, 20, InventoryItemCategory.Resource);
            InventoryItemDefinition potion = CreateItem("potion", "Potion", true, 10, InventoryItemCategory.Consumable);
            var player = new InventoryContainer(6);
            var chest = new InventoryContainer(6);
            player.Add(ore, 5);
            player.Add(wood, 3);
            player.Add(potion, 2);

            InventoryOperationResult result = InventoryTransferService.TransferAll(player, chest,
                item => item.Category == InventoryItemCategory.Resource, out int moved, out int remaining);

            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.Success));
            Assert.That(result.QuantityChanged, Is.EqualTo(8));
            Assert.That(moved, Is.EqualTo(2));
            Assert.That(remaining, Is.EqualTo(0));
            Assert.That(chest.GetTotalQuantity("ore"), Is.EqualTo(5));
            Assert.That(chest.GetTotalQuantity("wood"), Is.EqualTo(3));
            Assert.That(player.GetTotalQuantity("potion"), Is.EqualTo(2), "Consumables stay.");
            Assert.That(chest.GetTotalQuantity("potion"), Is.EqualTo(0));
        }

        [Test]
        public void TransferAll_ReportsNothingToMoveAndAFullDestination()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", false, 1, InventoryItemCategory.Weapon);
            var source = new InventoryContainer(2);
            var destination = new InventoryContainer(1);
            Assert.That(InventoryTransferService.TransferAll(source, destination, null, out _, out _).Code,
                Is.EqualTo(InventoryOperationCode.MissingItem));

            source.Add(sword, 1);
            destination.Add(sword, 1);
            InventoryOperationResult full = InventoryTransferService.TransferAll(source, destination, null, out int moved, out int remaining);
            Assert.That(full.Code, Is.EqualTo(InventoryOperationCode.InventoryFull));
            Assert.That(moved, Is.EqualTo(0));
            Assert.That(remaining, Is.EqualTo(1));
            Assert.That(source.GetTotalQuantity("sword"), Is.EqualTo(1), "A failed move leaves the source unchanged.");
        }

        private InventoryItemDefinition CreateItem(string id, string displayName, bool stackable, int stackLimit, InventoryItemCategory category)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, displayName, displayName + " description", null, category, InventoryItemRarity.Common,
                stackable, stackLimit, 1f, false, true, string.Empty);
            createdObjects.Add(item);
            return item;
        }
    }
}
