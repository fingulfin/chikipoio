using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryScalabilityTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) Object.DestroyImmediate(value);
            created.Clear();
        }

        [TestCase(0, 1, 0, 1)]
        [TestCase(1, 1, 1, 1)]
        [TestCase(20, 20, 20, 1)]
        [TestCase(21, 20, 20, 2)]
        [TestCase(125, 20, 20, 7)]
        public void PageModel_HandlesBoundarySizes(int count, int pageSize, int firstVisible, int pages)
        {
            var page = new InventoryPageModel(pageSize);
            page.SetItemCount(count);
            Assert.That(page.VisibleCount, Is.EqualTo(firstVisible));
            Assert.That(page.PageCount, Is.EqualTo(pages));
            while (page.MoveNext()) { }
            Assert.That(page.GetSourceIndex(page.VisibleCount - 1), Is.EqualTo(count > 0 ? count - 1 : -1));
        }

        [Test]
        public void CategoryLimits_AllowTwentyFiveStacksAndRejectTheTwentySixth()
        {
            var rules = new InventoryCapacityRules(125, new Dictionary<InventoryTabCategory, int>
            {
                { InventoryTabCategory.Resources, 25 }
            });
            var inventory = new InventoryContainer(rules);
            for (int i = 0; i < 25; i++)
            {
                Assert.That(inventory.Add(CreateItem($"resource-{i}", InventoryItemCategory.Resource), 1).Succeeded, Is.True);
            }

            InventoryOperationResult overflow = inventory.Add(CreateItem("resource-overflow", InventoryItemCategory.Resource), 1);
            Assert.That(overflow.Code, Is.EqualTo(InventoryOperationCode.InventoryFull));
            Assert.That(inventory.OccupiedSlotCount, Is.EqualTo(25));
        }

        [Test]
        public void CategoryLimits_DoNotPreventOtherCategoriesUsingGlobalCapacity()
        {
            var rules = new InventoryCapacityRules(4, new Dictionary<InventoryTabCategory, int>
            {
                { InventoryTabCategory.Resources, 1 },
                { InventoryTabCategory.Weapons, 1 }
            });
            var inventory = new InventoryContainer(rules);

            Assert.That(inventory.Add(CreateItem("ore", InventoryItemCategory.Resource), 1).Succeeded, Is.True);
            Assert.That(inventory.Add(CreateItem("ore-2", InventoryItemCategory.Resource), 1).Succeeded, Is.False);
            Assert.That(inventory.Add(CreateItem("sword", InventoryItemCategory.Weapon), 1).Succeeded, Is.True);
            Assert.That(inventory.Add(CreateItem("apple", InventoryItemCategory.Consumable), 1).Succeeded, Is.True);
        }

        private InventoryItemDefinition CreateItem(string id, InventoryItemCategory category)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, category, InventoryItemRarity.Common, false, 1, 0f, false, true, string.Empty);
            created.Add(item);
            return item;
        }
    }
}
