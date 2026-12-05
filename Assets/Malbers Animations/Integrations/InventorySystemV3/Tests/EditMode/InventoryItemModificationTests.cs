using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Per-instance modifications: the value type, every container path, saves, and the instance stat layer.</summary>
    public sealed class InventoryItemModificationTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Modifications_AreImmutableValues()
        {
            InventoryItemModifications none = InventoryItemModifications.None;
            InventoryItemModifications enhanced = none.WithEnhancementLevel(3).WithGem(1, "ruby").WithRuneAdded("el").WithEnchantment("frost", 5);

            Assert.That(none.IsEmpty, Is.True, "Changes return new values; None never changes.");
            Assert.That(enhanced.EnhancementLevel, Is.EqualTo(3));
            Assert.That(enhanced.GemIds, Is.EqualTo(new[] { "", "ruby" }), "Sockets before the used one stay empty.");
            Assert.That(enhanced.GemCount, Is.EqualTo(1));
            Assert.That(enhanced.RuneIds, Is.EqualTo(new[] { "el" }));
            Assert.That(enhanced.EnchantmentUsesRemaining, Is.EqualTo(5));
            Assert.That(enhanced.WithoutEnchantment().HasEnchantment, Is.False);
            Assert.That(enhanced, Is.EqualTo(none.WithEnhancementLevel(3).WithGem(1, "ruby").WithRuneAdded("el").WithEnchantment("frost", 5)));
            Assert.That(InventoryItemModifications.OrNone(null), Is.SameAs(none));
        }

        [Test]
        public void ContainerPaths_KeepModificationsWithTheInstance()
        {
            InventoryItemDefinition sword = Weapon("sword"), ore = Resource("ore");
            var bag = new InventoryContainer(6);
            bag.Add(sword, 1);
            bag.Add(ore, 5);
            string id = bag.GetSlot(0).InstanceId;
            InventoryItemModifications mods = InventoryItemModifications.None.WithEnhancementLevel(4).WithGem(0, "ruby");

            Assert.That(bag.SetModifications(id, mods).Succeeded, Is.True);
            Assert.That(bag.GetSlot(0).InstanceId, Is.EqualTo(id), "Modifying never changes the instance ID.");
            Assert.That(bag.SetModifications(bag.GetSlot(1).InstanceId, mods).Succeeded, Is.False, "Stackable items cannot be modified.");

            InventoryContainer copy = bag.CreateWorkingCopy();
            copy.SetModifications(id, InventoryItemModifications.None);
            Assert.That(bag.GetSlot(0).Modifications, Is.EqualTo(mods), "A working copy never aliases live modifications.");

            Assert.That(bag.Move(0, 4).Succeeded, Is.True);
            Assert.That(bag.GetSlot(4).Modifications, Is.EqualTo(mods), "Moving to an empty slot.");
            bag.Add(Weapon("axe"), 1);
            int axe = bag.FindFirst("axe");
            Assert.That(bag.Move(4, axe).Succeeded, Is.True);
            Assert.That(bag.GetSlot(axe).Modifications, Is.EqualTo(mods), "Swapping.");
            bag.Sort(InventorySortMode.NameDescending);
            Assert.That(Slot(bag, id).Modifications, Is.EqualTo(mods), "Sorting.");

            var chest = new InventoryContainer(4);
            Assert.That(InventoryTransferService.Transfer(bag, chest, bag.FindByInstanceId(id), 1).Succeeded, Is.True);
            Assert.That(Slot(chest, id).Modifications, Is.EqualTo(mods), "Storage transfer.");
            Assert.That(InventoryTransferService.Transfer(chest, bag, chest.FindByInstanceId(id), 1).Succeeded, Is.True);
            Assert.That(Slot(bag, id).Modifications, Is.EqualTo(mods), "And back.");

            InventorySlotState slot = Slot(bag, id);
            var carried = InventoryItemState.FromSlot(slot);
            bag.RemoveInstance(id);
            Assert.That(bag.TryInsertExisting(carried, out _).Succeeded, Is.True);
            Assert.That(Slot(bag, id).Modifications, Is.EqualTo(mods), "Drop and pick up carry the item state.");
        }

        [Test]
        public void Restore_RejectsModificationsOnStackableItems()
        {
            InventoryItemDefinition ore = Resource("ore");
            var bag = new InventoryContainer(2);
            var snapshot = new InventorySlotSnapshot(0, ore, 3, modifications: InventoryItemModifications.None.WithEnhancementLevel(1));
            Assert.That(bag.TryRestore(new[] { snapshot }, out string error), Is.False);
            Assert.That(error, Does.Contain("stackable"));
        }

        [Test]
        public void Saves_CarryModificationsAndOlderSchemasLoadClean()
        {
            InventoryItemDefinition sword = Weapon("sword");
            InventoryItemCatalog catalog = Catalog(sword);
            var bag = new InventoryContainer(4);
            bag.Add(sword, 1);
            string id = bag.GetSlot(0).InstanceId;
            InventoryItemModifications mods = InventoryItemModifications.None.WithEnhancementLevel(2).WithGem(1, "ruby")
                .WithRuneAdded("el").WithRuneAdded("ith").WithEnchantment("frost", 3);
            bag.SetModifications(id, mods);

            string json = JsonUtility.ToJson(InventorySaveService.CreateData(bag, "player"));
            StringAssert.Contains("\"schemaVersion\":" + InventorySaveService.CurrentSchemaVersion, json);
            var loaded = new InventoryContainer(4);
            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(json, loaded, catalog);
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(Slot(loaded, id).Modifications, Is.EqualTo(mods));

            string older = json.Replace("\"schemaVersion\":" + InventorySaveService.CurrentSchemaVersion, "\"schemaVersion\":3");
            var legacy = new InventoryContainer(4);
            Assert.That(InventorySaveService.TryApplyJson(older, legacy, catalog).Succeeded, Is.True);
            Assert.That(Slot(legacy, id).Modifications.IsEmpty, Is.True, "Schema 3 saves load with no modifications.");
        }

        [Test]
        public void StatService_ScalesBaseStatsAndAddsEveryModification()
        {
            InventoryItemDefinition sword = Weapon("sword");
            sword.EditorSetWorkbenchRules(sockets: 2, runeSlots: 2, enhance: true, maxLevel: 5, enchant: true,
                stats: InventoryStatBlock.Of("Strength", 10f));
            var rules = new FakeRules();
            var service = new InventoryInstanceStatService(rules);

            Assert.That(service.Compute(sword, 100, null).GetStat("Strength"), Is.EqualTo(10f));
            InventoryItemModifications mods = InventoryItemModifications.None.WithEnhancementLevel(3)
                .WithGem(0, "ruby").WithGem(1, "ruby").WithRuneAdded("el").WithRuneAdded("ith").WithEnchantment("frost", 0);
            InventoryStatTotals totals = service.Compute(sword, 100, mods);

            Assert.That(totals.GetStat("Strength"), Is.EqualTo(10f * 1.3f + 1f).Within(0.001f), "Base × (1 + 3 × 0.1) plus the level bonus.");
            Assert.That(totals.GetStat("Fire"), Is.EqualTo(4f), "Two rubies.");
            Assert.That(totals.GetStat("Rune"), Is.EqualTo(2f));
            Assert.That(totals.GetStat("Word"), Is.EqualTo(7f), "The rune word bonus.");
            Assert.That(totals.GetCombat(InventoryCombatModifier.Damage), Is.EqualTo(0.25f), "The enchantment.");
            Assert.That(service.Compute(sword, 0, mods).IsEmpty, Is.True, "A broken item contributes nothing.");

            sword.EditorSetWorkbenchRules(sockets: 1, runeSlots: 0, enhance: true, maxLevel: 1, stats: InventoryStatBlock.Of("Strength", 10f));
            totals = service.Compute(sword, 100, mods);
            Assert.That(totals.GetStat("Fire"), Is.EqualTo(2f), "Gems beyond the item's sockets are ignored.");
            Assert.That(totals.GetStat("Rune"), Is.Zero);
            Assert.That(totals.GetStat("Strength"), Is.EqualTo(10f * 1.1f + 1f).Within(0.001f), "Levels above the item's maximum are ignored.");
        }

        [Test]
        public void UpgradeRecipes_KeepTheInstancesModifications()
        {
            InventoryItemDefinition sword = Weapon("sword"), greatsword = Weapon("greatsword");
            var recipe = Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>());
            recipe.EditorSetData("upgrade", "upgrade", "upgrade", null, greatsword, greatsword, 1,
                new[] { new InventoryRecipeIngredient(sword, 1) }, 1f, true);
            recipe.EditorSetWorkbench(null, keepInstance: true);
            var recipes = Track(ScriptableObject.CreateInstance<InventoryRecipeCatalog>());
            recipes.EditorSetRecipes(new[] { recipe });
            var book = new InventoryRecipeBook();
            book.LearnDefaults(recipes);
            var bag = new InventoryContainer(4);
            bag.Add(sword, 1);
            string id = bag.GetSlot(0).InstanceId;
            InventoryItemModifications mods = InventoryItemModifications.None.WithEnhancementLevel(3).WithGem(0, "ruby").WithEnchantment("frost", 0);
            bag.SetModifications(id, mods);

            InventoryStationOperationResult result = new InventoryCraftingService().Craft(new InventoryCraftRequest(recipe, book, bag, 1));
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(result.PreservedInstanceId, Is.EqualTo(id));
            InventorySlotState upgraded = Slot(bag, id);
            Assert.That(upgraded.Definition, Is.EqualTo(greatsword));
            Assert.That(upgraded.Modifications, Is.EqualTo(mods), "Enhancement, gems, and enchantment carry over to the upgrade.");
        }

        [Test]
        public void StatTotals_DifferenceRevertsExactly()
        {
            var before = new InventoryStatTotals();
            before.Add(InventoryStatBlock.Of("Strength", 5f));
            var after = new InventoryStatTotals();
            after.Add(InventoryStatBlock.Of("Strength", 8f));
            after.AddCombat(InventoryCombatModifier.CriticalChance, 0.1f);

            InventoryStatTotals delta = InventoryStatTotals.Difference(before, after);
            Assert.That(delta.GetStat("Strength"), Is.EqualTo(3f));
            Assert.That(delta.GetCombat(InventoryCombatModifier.CriticalChance), Is.EqualTo(0.1f));
            Assert.That(InventoryStatTotals.Difference(after, new InventoryStatTotals()).GetStat("Strength"), Is.EqualTo(-8f));
        }

        private static InventorySlotState Slot(InventoryContainer container, string instanceId)
        {
            Assert.That(container.TryGetByInstanceId(instanceId, out _, out InventorySlotState slot), Is.True, "Instance " + instanceId + " is missing.");
            return slot;
        }

        private InventoryItemDefinition Weapon(string id)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, false,
                1, 1f, false, true, string.Empty, InventoryEquipmentSlot.MainHand, true, true, 0, 0, 100);
            return item;
        }

        private InventoryItemDefinition Resource(string id)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true,
                99, 1f, false, true, string.Empty, InventoryEquipmentSlot.None, true, true, 0, 0, 0);
            return item;
        }

        private InventoryItemCatalog Catalog(params InventoryItemDefinition[] items)
        {
            var catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            catalog.EditorSetItems(items);
            return catalog;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private sealed class FakeRules : IInventoryModificationRules
        {
            public float EnhancementMultiplierPerLevel => 0.1f;
            public InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level) => InventoryStatBlock.Of("Strength", 1f);
            public InventoryStatBlock GetGemStats(string gemId) => gemId == "ruby" ? InventoryStatBlock.Of("Fire", 2f) : null;
            public InventoryStatBlock GetRuneStats(string runeId) => InventoryStatBlock.Of("Rune", 1f);
            public InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds) =>
                runeIds.SequenceEqual(new[] { "el", "ith" }) ? InventoryStatBlock.Of("Word", 7f) : null;
            public InventoryStatBlock GetEnchantmentStats(string enchantmentId) =>
                new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, 0.25f) });
            public InventoryItemDefinition GetSocketableItem(string socketableId) => null;
            public string GetDisplayName(string id) => id;
        }
    }
}
