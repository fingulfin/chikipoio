using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Vendor list filters and sorting (SHOPS_PLAN S6), and the shared comparison with equipped gear.</summary>
    public sealed class InventoryShopListStateTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Filters_ShowOnlyPresentCategoriesWithCounts_AndFallBackToAll()
        {
            var state = new InventoryShopListState(4);
            state.Count(5, new[] { "Weapon", "Consumable", "Weapon", "Resource", "Armour" });
            CollectionAssert.AreEqual(new[] { "all", "Consumable", "Weapon", "Armour", "Resource" }, Keys(state), "All first, then the enum's order.");
            Assert.That(state.Options[2].Value, Is.EqualTo(2));

            state.Choose("Weapon");
            Assert.That(state.Filter, Is.EqualTo("Weapon"));
            state.Count(1, new[] { "Resource" });
            Assert.That(state.Filter, Is.EqualTo(InventoryShopListState.All), "A filter with nothing left in it falls back to All.");
            state.Choose("Nonsense");
            Assert.That(state.Filter, Is.EqualTo(InventoryShopListState.All));
        }

        [Test]
        public void Chips_PutExtraFiltersBehindMore_WhichCyclesAndShowsTheActiveOne()
        {
            var state = new InventoryShopListState(3);
            state.Count(4, new[] { "Consumable", "Weapon", "Armour", "Resource" });
            List<InventoryShopListState.Chip> chips = state.Chips();
            Assert.That(chips.Count, Is.EqualTo(3));
            Assert.That(chips[0].Label, Is.EqualTo("All"));
            Assert.That(chips[1].Label, Is.EqualTo("Consumables"));
            Assert.That(chips[2].IsOverflow, Is.True);
            Assert.That(chips[2].Label, Is.EqualTo("More"));
            Assert.That(chips[2].Active, Is.False);

            state.CycleOverflow();
            Assert.That(state.Filter, Is.EqualTo("Weapon"));
            Assert.That(state.Chips()[2].Label, Is.EqualTo("Weapons"), "More shows the active hidden filter.");
            Assert.That(state.Chips()[2].Active, Is.True);
            state.CycleOverflow();
            state.CycleOverflow();
            Assert.That(state.Filter, Is.EqualTo("Resource"));
            state.CycleOverflow();
            Assert.That(state.Filter, Is.EqualTo("Weapon"), "Wraps round the hidden filters.");
        }

        [Test]
        public void Apply_FiltersAndSorts_StablyByPriceRarityAndName()
        {
            InventoryItemDefinition potion = Item("Potion", InventoryItemRarity.Common, InventoryItemCategory.Consumable);
            InventoryItemDefinition blade = Item("Blade", InventoryItemRarity.Legendary, InventoryItemCategory.Weapon);
            InventoryItemDefinition axe = Item("Axe", InventoryItemRarity.Rare, InventoryItemCategory.Weapon);
            InventoryItemDefinition elixir = Item("Elixir", InventoryItemRarity.Rare, InventoryItemCategory.Consumable);
            var items = new[] { potion, blade, axe, elixir };
            var prices = new long[] { 25, 900, 150, 150 };
            var source = new[] { 0, 1, 2, 3 };
            var state = new InventoryShopListState();
            state.Count(4, new[] { "Consumable", "Weapon", "Weapon", "Consumable" });

            List<int> Run(bool highFirst = false) => state.Apply(source, i => new[] { InventoryShopListState.KeyOf(items[i].Category) },
                i => prices[i], i => items[i], highFirst);

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, Run(), "Default keeps the vendor's order.");
            state.NextSort();
            Assert.That(state.Sort, Is.EqualTo(InventoryShopSort.Price));
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 1 }, Run(), "Cheapest first; equal prices keep their order.");
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, Run(true), "Most valuable first (the Sell list).");
            state.NextSort();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, Run(), "Rarest first; equal rarity keeps its order.");
            state.NextSort();
            CollectionAssert.AreEqual(new[] { 2, 1, 3, 0 }, Run(), "A to Z.");
            state.Choose("Weapon");
            CollectionAssert.AreEqual(new[] { 2, 1 }, Run());
            state.NextSort();
            Assert.That(state.Sort, Is.EqualTo(InventoryShopSort.Default), "Sort wraps round.");
            Assert.That(InventoryShopListState.SortLabel(InventoryShopSort.Price), Is.EqualTo("Price"));
        }

        [Test]
        public void Comparison_ListsEveryStatEitherSideHas_AndJudgesTheTotal()
        {
            var candidate = new InventoryStatTotals();
            candidate.AddStat("Armour", 20f);
            candidate.AddStat("MoveSpeed", -5f);
            var worn = new InventoryStatTotals();
            worn.AddStat("Armour", 8f);
            worn.AddStat("Stamina", 3f);
            List<InventoryItemComparison.Line> lines = InventoryItemComparison.Compare(candidate, worn);
            Assert.That(lines.Count, Is.EqualTo(3));
            Assert.That(lines[0].Key, Is.EqualTo("Armour"));
            Assert.That(lines[0].From, Is.EqualTo(8f));
            Assert.That(lines[0].To, Is.EqualTo(20f));
            Assert.That(lines[2].Key, Is.EqualTo("Stamina"));
            Assert.That(lines[2].To, Is.EqualTo(0f));
            Assert.That(InventoryItemComparison.Verdict(lines), Is.EqualTo(1), "+12 − 5 − 3 = +4.");
            Assert.That(lines[0].Name, Is.EqualTo("Armour"));
            Assert.That(InventoryItemComparison.StatName("MoveSpeed"), Is.EqualTo("Move Speed"));
            Assert.That(InventoryItemComparison.Verdict(new List<InventoryItemComparison.Line>()), Is.EqualTo(0));
        }

        private static string[] Keys(InventoryShopListState state)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, int> option in state.Options) keys.Add(option.Key);
            return keys.ToArray();
        }

        private InventoryItemDefinition Item(string name, InventoryItemRarity rarity, InventoryItemCategory category)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(name.ToLowerInvariant(), name, name, null, category, rarity, true, 10, 1f, false, true, string.Empty);
            created.Add(item);
            return item;
        }
    }
}
