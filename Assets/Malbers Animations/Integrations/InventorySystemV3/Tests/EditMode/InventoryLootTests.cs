using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Loot plan L1 and L4: table rows, currency, nested tables, upgrades, and the roll parity guard.</summary>
    public sealed class InventoryLootTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        // ─── Roll parity: the most important test ───────────────────────────────────────────────────────────────

        [Test]
        public void ExistingTables_RollExactlyAsBefore_ForEverySeed()
        {
            var random = new System.Random(20260929);
            InventoryItemDefinition[] items = Enumerable.Range(0, 6).Select(i => Item("parity-" + i, i % 2 == 0)).ToArray();
            for (int tableIndex = 0; tableIndex < 40; tableIndex++)
            {
                var entries = new List<InventoryLootTableEntry>();
                int rows = random.Next(1, 6);
                for (int r = 0; r < rows; r++)
                {
                    InventoryItemDefinition item = random.Next(8) == 0 ? null : items[random.Next(items.Length)];
                    float weight = random.Next(5) == 0 ? 0f : (float)(random.NextDouble() * 5d);
                    float chance = (float)random.NextDouble();
                    int min = random.Next(1, 4);
                    entries.Add(new InventoryLootTableEntry(item, weight, chance, min, min + random.Next(0, 4)));
                }
                InventoryLootTable table = Table(entries, random.Next(0, 3), random.Next(0, 5), random.Next(2) == 0,
                    random.Next(2) == 0 ? InventoryLootStrategy.WeightedRolls : InventoryLootStrategy.IndependentChance);
                float luck = random.Next(3) == 0 ? 1.5f : 1f;
                int extra = random.Next(3) == 0 ? 1 : 0;

                for (int seed = 0; seed < 60; seed++)
                {
                    List<(InventoryItemDefinition, int)> expected = LegacyRoll(table, entries, seed * 7919 + tableIndex, luck, extra);
                    IReadOnlyList<InventoryLootRoll> actual = table.Roll(seed * 7919 + tableIndex, luck, extra, null);
                    Assert.That(actual.Count, Is.EqualTo(expected.Count), $"table {tableIndex} seed {seed}");
                    for (int i = 0; i < expected.Count; i++)
                    {
                        Assert.That(actual[i].Item, Is.SameAs(expected[i].Item1), $"table {tableIndex} seed {seed} roll {i}");
                        Assert.That(actual[i].Quantity, Is.EqualTo(expected[i].Item2), $"table {tableIndex} seed {seed} roll {i}");
                        Assert.That(actual[i].Modifications.IsEmpty, Is.True);
                    }
                }
            }
        }

        // A copy of the roller as it was before the loot plan (29 September 2026).
        private static List<(InventoryItemDefinition, int)> LegacyRoll(InventoryLootTable table, List<InventoryLootTableEntry> entries,
            int seed, float chanceMultiplier, int extraRolls)
        {
            var random = new System.Random(seed);
            var results = new List<(InventoryItemDefinition, int)>();
            if (table.Strategy == InventoryLootStrategy.IndependentChance)
            {
                foreach (InventoryLootTableEntry entry in entries)
                {
                    if (entry?.Item == null || entry.Chance <= 0f || random.NextDouble() > Mathf.Min(1f, entry.Chance * Mathf.Max(0f, chanceMultiplier))) continue;
                    results.Add((entry.Item, random.Next(entry.MinimumQuantity, entry.MaximumQuantity + 1)));
                }
                return results;
            }

            int extra = table.AllowDuplicates ? Mathf.Max(0, extraRolls) : 0;
            int rolls = random.Next(table.MinimumRolls, table.MaximumRolls + 1) + extra;
            var available = entries.Where(entry => entry?.Item != null && entry.Weight > 0f).ToList();
            for (int roll = 0; roll < rolls && available.Count > 0; roll++)
            {
                double total = available.Sum(entry => (double)entry.Weight);
                double selected = random.NextDouble() * total;
                InventoryLootTableEntry chosen = available[available.Count - 1];
                foreach (InventoryLootTableEntry entry in available)
                {
                    selected -= entry.Weight;
                    if (selected <= 0d) { chosen = entry; break; }
                }
                results.Add((chosen.Item, random.Next(chosen.MinimumQuantity, chosen.MaximumQuantity + 1)));
                if (!table.AllowDuplicates) available.Remove(chosen);
            }
            return results;
        }

        // ─── Row types ─────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void CurrencyRows_RollAnAmountInTheirRange()
        {
            InventoryCurrencyDefinition gold = Currency("test.gold");
            InventoryLootTable table = Table(new[] { InventoryLootTableEntry.ForCurrency(gold, 1f, 20, 50) }, 1, 1, true);
            for (int seed = 0; seed < 50; seed++)
            {
                IReadOnlyList<InventoryLootRoll> rolls = table.Roll(seed);
                Assert.That(rolls.Count, Is.EqualTo(1));
                Assert.That(rolls[0].IsCurrency, Is.True);
                Assert.That(rolls[0].Currency, Is.SameAs(gold));
                Assert.That(rolls[0].Quantity, Is.InRange(20, 50));
            }
        }

        [Test]
        public void AlwaysDropRows_DropEveryTime_OnTopOfTheRolls_AndIgnoreLuck()
        {
            InventoryItemDefinition sword = Item("boss-sword", false);
            InventoryItemDefinition ore = Item("ore", true);
            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(sword, 1f, 0f, 1, 1).Always(),
                new InventoryLootTableEntry(ore, 1f, 1, 1)
            }, 2, 2, true);
            for (int seed = 0; seed < 30; seed++)
            {
                IReadOnlyList<InventoryLootRoll> rolls = table.Roll(seed, 3f, 0, null);
                Assert.That(rolls.Count(roll => roll.Item == sword), Is.EqualTo(1), "Exactly one boss sword every time.");
                Assert.That(rolls.Count(roll => roll.Item == ore), Is.EqualTo(2), "Always rows don't use up a roll.");
            }

            InventoryLootTable independent = Table(new[] { new InventoryLootTableEntry(sword, 1f, 0f, 1, 1).Always() }, 0, 0, true,
                InventoryLootStrategy.IndependentChance);
            Assert.That(independent.Roll(3).Single().Item, Is.SameAs(sword), "An always row with 0% chance still drops.");
        }

        [Test]
        public void NothingRows_TakeTheirShareOfWeightedRolls()
        {
            InventoryItemDefinition ore = Item("ore", true);
            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(ore, 1f, 1, 1),
                InventoryLootTableEntry.ForNothing(3f)
            }, 1, 1, true);
            int empty = Enumerable.Range(0, 2000).Count(seed => table.Roll(seed).Count == 0);
            Assert.That(empty / 2000f, Is.EqualTo(0.75f).Within(0.04f), "Nothing weighs 3 of 4.");

            InventoryLootTable independent = Table(new[] { InventoryLootTableEntry.ForNothing(1f) }, 0, 0, true, InventoryLootStrategy.IndependentChance);
            Assert.That(independent.Roll(1), Is.Empty);
        }

        [Test]
        public void TableRows_RollTheNestedTable_AndLoopsAreSkippedNotHung()
        {
            InventoryItemDefinition ore = Item("ore", true);
            InventoryLootTable common = Table(new[] { new InventoryLootTableEntry(ore, 1f, 2, 2) }, 1, 1, true);
            InventoryLootTable outer = Table(new[] { InventoryLootTableEntry.ForTable(common, 1f) }, 2, 2, true);
            IReadOnlyList<InventoryLootRoll> rolls = outer.Roll(5);
            Assert.That(rolls.Count, Is.EqualTo(2));
            Assert.That(rolls.All(roll => roll.Item == ore && roll.Quantity == 2), Is.True);
            Assert.That(outer.ContainsLoop(), Is.False);

            InventoryLootTable a = Table(new List<InventoryLootTableEntry>(), 1, 1, true);
            InventoryLootTable b = Table(new[] { InventoryLootTableEntry.ForTable(a, 1f), new InventoryLootTableEntry(ore, 1f, 1, 1) }, 2, 2, false);
            a.EditorSetData(new[] { InventoryLootTableEntry.ForTable(b, 1f) }, 1, 1, true);
            Assert.That(a.ContainsLoop(), Is.True);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            try { Assert.That(() => a.Roll(1), Throws.Nothing); }
            finally { UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false; }
        }

        [Test]
        public void IncompleteRows_NeverRoll()
        {
            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(null, 5f, 1, 1),
                InventoryLootTableEntry.ForCurrency(null, 5f, 1, 1),
                InventoryLootTableEntry.ForTable(null, 5f)
            }, 3, 3, true);
            Assert.That(table.Roll(1), Is.Empty);
        }

        // ─── Currency in the collection and saves ──────────────────────────────────────────────────────────────

        [Test]
        public void CurrencyEntries_PayTheLedgerByTheirOwnId()
        {
            InventoryCurrencyDefinition gems = Currency("test.gems");
            var ledger = new InventoryCurrencyLedger(new[] { gems });
            var loot = new InventoryLootCollection();
            loot.SetEntries(new[] { new InventoryLootEntry(gems, 7) });
            InventoryOperationResult result = loot.TakeAll(new InventoryContainer(4), ledger, _ => "wrong");
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(ledger.GetBalance("test.gems"), Is.EqualTo(7));
        }

        [Test]
        public void OldCurrencySnapshots_LoadAsCurrencyIds()
        {
            var saved = new InventoryLootSaveData { kind = (int)InventoryLootEntryKind.Currency, currency = (int)InventoryCurrency.Silver, quantity = 4 };
            InventoryLootSnapshot snapshot = InventoryLootSaveConversion.FromSave(saved);
            Assert.That(snapshot.CurrencyId, Is.EqualTo(InventoryLegacyCurrencyIds.Silver));
            var loot = new InventoryLootCollection();
            Assert.That(loot.TryRestore(new[] { snapshot }, null, out string error), Is.True, error);
            Assert.That(loot.Entries[0].CurrencyId, Is.EqualTo(InventoryLegacyCurrencyIds.Silver));
            Assert.That(loot.Entries[0].Currency, Is.EqualTo(InventoryCurrency.Silver));
        }

        [Test]
        public void UpgradedEntries_SaveAndLoadWithTheirUpgrades_AndGoInAsTheirOwnInstance()
        {
            InventoryItemDefinition sword = Gear("sword");
            var catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            created.Add(catalog);
            catalog.EditorSetItems(new[] { sword });
            var mods = new InventoryItemModifications(2, new[] { "ruby" }, null, "frostbite", 0);
            var loot = new InventoryLootCollection();
            loot.SetEntries(new[] { new InventoryLootEntry(sword, 1, mods) });

            List<InventoryLootSaveData> saved = loot.Capture().Select(InventoryLootSaveConversion.ToSave).ToList();
            string json = JsonUtility.ToJson(new InventoryLootBagSnapshot { persistentId = "x", entries = saved });
            var back = JsonUtility.FromJson<InventoryLootBagSnapshot>(json);
            var restored = new InventoryLootCollection();
            Assert.That(restored.TryRestore(InventoryLootSaveConversion.FromSave(back.entries), catalog, out string error), Is.True, error);
            Assert.That(restored.Entries[0].Modifications, Is.EqualTo(mods));

            var bag = new InventoryContainer(4);
            Assert.That(restored.Take(0, bag, (InventoryCurrencyWallet)null).Succeeded, Is.True);
            InventorySlotState slot = bag.GetSlot(0);
            Assert.That(slot.Modifications, Is.EqualTo(mods));
            Assert.That(slot.InstanceId, Is.Not.Empty);
        }

        // ─── Upgrades ──────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Upgrades_OnlyRollWhatTheItemCanTake_AndAreSeeded()
        {
            InventoryItemDefinition sword = Gear("sword", sockets: 1, enhance: true, maxLevel: 2, enchant: true);
            InventoryItemDefinition plain = Gear("plain", sockets: 0, enhance: false, maxLevel: 0, enchant: false);
            InventoryModificationCatalog catalog = Catalog(out InventorySocketableDefinition ruby, out InventoryEnchantmentDefinition weaponOnly, out InventoryEnchantmentDefinition armourOnly);
            var upgrades = new InventoryLootUpgrades(1f, 1, 5, 1f, 1f);

            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(sword, 1f, 1, 1).WithUpgrades(upgrades).Always(),
                new InventoryLootTableEntry(plain, 1f, 1, 1).WithUpgrades(upgrades).Always()
            }, 0, 0, true);

            for (int seed = 0; seed < 40; seed++)
            {
                IReadOnlyList<InventoryLootRoll> rolls = table.Roll(seed, 1f, 0, catalog);
                InventoryItemModifications swordMods = rolls.Single(roll => roll.Item == sword).Modifications;
                Assert.That(swordMods.EnhancementLevel, Is.InRange(1, 2), "Clamped to the item's maximum level.");
                Assert.That(swordMods.GemIds, Is.EqualTo(new[] { ruby.SocketableId }));
                Assert.That(swordMods.EnchantmentId, Is.EqualTo(weaponOnly.EnchantmentId), "Only enchantments that accept a weapon.");
                Assert.That(rolls.Single(roll => roll.Item == plain).Modifications.IsEmpty, Is.True, "Nothing it can't take.");

                IReadOnlyList<InventoryLootRoll> again = table.Roll(seed, 1f, 0, catalog);
                Assert.That(again.Single(roll => roll.Item == sword).Modifications, Is.EqualTo(swordMods), "Same seed, same upgrades.");
            }
        }

        [Test]
        public void Upgrades_LuckRaisesTheirChance()
        {
            InventoryItemDefinition sword = Gear("sword", sockets: 1, enhance: true, maxLevel: 3, enchant: true);
            InventoryModificationCatalog catalog = Catalog(out _, out _, out _);
            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(sword, 1f, 1, 1).WithUpgrades(new InventoryLootUpgrades(0.2f, 1, 1, 0f, 0f)).Always()
            }, 0, 0, true);
            int plain = Enumerable.Range(0, 2000).Count(seed => table.Roll(seed, 1f, 0, catalog)[0].Modifications.EnhancementLevel > 0);
            int lucky = Enumerable.Range(0, 2000).Count(seed => table.Roll(seed, 2f, 0, catalog)[0].Modifications.EnhancementLevel > 0);
            Assert.That(plain / 2000f, Is.EqualTo(0.2f).Within(0.03f));
            Assert.That(lucky / 2000f, Is.EqualTo(0.4f).Within(0.04f));
        }

        [Test]
        public void UpgradedStackOfGear_SplitsIntoSeparatePieces()
        {
            InventoryItemDefinition sword = Gear("sword", sockets: 0, enhance: true, maxLevel: 3, enchant: false);
            InventoryLootTable table = Table(new[]
            {
                new InventoryLootTableEntry(sword, 1f, 3, 3).WithUpgrades(new InventoryLootUpgrades(1f, 1, 3, 0f, 0f)).Always()
            }, 0, 0, true);
            IReadOnlyList<InventoryLootRoll> rolls = table.Roll(9, 1f, 0, null);
            Assert.That(rolls.Count, Is.EqualTo(3));
            Assert.That(rolls.All(roll => roll.Quantity == 1 && roll.Modifications.EnhancementLevel > 0), Is.True);
        }

        // ─── Helpers ───────────────────────────────────────────────────────────────────────────────────────────

        private InventoryLootTable Table(IEnumerable<InventoryLootTableEntry> entries, int minimum, int maximum, bool duplicates,
            InventoryLootStrategy strategy = InventoryLootStrategy.WeightedRolls)
        {
            InventoryLootTable table = ScriptableObject.CreateInstance<InventoryLootTable>();
            table.EditorSetData(entries, minimum, maximum, duplicates);
            table.EditorSetContract("test.table." + created.Count, strategy);
            created.Add(table);
            return table;
        }

        private InventoryItemDefinition Item(string id, bool stackable)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common, stackable, 20, 1f, true, true, string.Empty);
            created.Add(item);
            return item;
        }

        private InventoryItemDefinition Gear(string id, int sockets = 1, bool enhance = true, int maxLevel = 5, bool enchant = true)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Weapon, InventoryItemRarity.Rare, false, 1, 2f, false, true, string.Empty,
                itemMaxDurability: 100);
            item.EditorSetWorkbenchRules(sockets, 0, enhance, maxLevel, enchant);
            created.Add(item);
            return item;
        }

        private InventoryCurrencyDefinition Currency(string id)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, id, null, 0, 1f);
            created.Add(currency);
            return currency;
        }

        private InventoryModificationCatalog Catalog(out InventorySocketableDefinition ruby, out InventoryEnchantmentDefinition weaponOnly,
            out InventoryEnchantmentDefinition armourOnly)
        {
            ruby = ScriptableObject.CreateInstance<InventorySocketableDefinition>();
            ruby.EditorSetData("test.ruby", InventorySocketableKind.Gem, Item("ruby-item", true), null);
            InventorySocketableDefinition rune = ScriptableObject.CreateInstance<InventorySocketableDefinition>();
            rune.EditorSetData("test.rune", InventorySocketableKind.Rune, Item("rune-item", true), null);
            weaponOnly = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            weaponOnly.EditorSetData("test.frostbite", "Frostbite", string.Empty, null, true, 1, new[] { InventoryItemCategory.Weapon });
            armourOnly = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            armourOnly.EditorSetData("test.stalwart", "Stalwart", string.Empty, null, true, 1, new[] { InventoryItemCategory.Armour });
            var catalog = ScriptableObject.CreateInstance<InventoryModificationCatalog>();
            catalog.EditorSetSockets(new[] { ruby, rune }, null, null, 0);
            catalog.EditorSetEnchantments(new[] { weaponOnly, armourOnly });
            created.AddRange(new Object[] { ruby, rune, weaponOnly, armourOnly, catalog });
            return catalog;
        }
    }
}
