using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryLootStrategy
    {
        WeightedRolls,
        IndependentChance
    }

    /// <summary>What a loot table row gives. Never reorder: values are serialized, and Item must stay 0.</summary>
    public enum InventoryLootRowKind
    {
        Item,
        Currency,
        Table,
        Nothing
    }

    [Serializable]
    public sealed class InventoryLootTableEntry
    {
        [Tooltip("Item, Currency, another Table, or Nothing (a chance that no loot comes from this roll).")]
        [SerializeField] private InventoryLootRowKind kind;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Item)]
        [SerializeField] private InventoryItemDefinition item;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Currency)]
        [SerializeField] private InventoryCurrencyDefinition currency;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Table)]
        [SerializeField] private InventoryLootTable table;
        [InventoryShowIf(nameof(alwaysDrops), InventoryShowWhen.NotSet)]
        [SerializeField, Min(0f)] private float weight = 1f;
        [InventoryShowIf(nameof(alwaysDrops), InventoryShowWhen.NotSet)]
        [SerializeField, Range(0f, 1f)] private float chance = 1f;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Item, InventoryLootRowKind.Currency)]
        [SerializeField, Min(1)] private int minimumQuantity = 1;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Item, InventoryLootRowKind.Currency)]
        [SerializeField, Min(1)] private int maximumQuantity = 1;
        [Tooltip("Drops every time, on top of the normal rolls. Luck doesn't change it.")]
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Nothing, Not = true)]
        [SerializeField] private bool alwaysDrops;
        [InventoryShowIf(nameof(kind), InventoryLootRowKind.Item)]
        [SerializeField] private InventoryLootUpgrades upgrades = new InventoryLootUpgrades();

        public InventoryLootRowKind Kind => kind;
        public InventoryItemDefinition Item => kind == InventoryLootRowKind.Item ? item : null;
        public InventoryCurrencyDefinition Currency => kind == InventoryLootRowKind.Currency ? currency : null;
        public InventoryLootTable Table => kind == InventoryLootRowKind.Table ? table : null;
        public float Weight => Mathf.Max(0f, weight);
        public float Chance => Mathf.Clamp01(chance);
        public int MinimumQuantity => Mathf.Max(1, minimumQuantity);
        public int MaximumQuantity => Mathf.Max(MinimumQuantity, maximumQuantity);
        public bool AlwaysDrops => alwaysDrops && kind != InventoryLootRowKind.Nothing;
        public InventoryLootUpgrades Upgrades => upgrades ?? (upgrades = new InventoryLootUpgrades());

        /// <summary>True when the row has what its type needs (an item, a currency, a table). Nothing is always complete.</summary>
        public bool IsComplete
        {
            get
            {
                switch (kind)
                {
                    case InventoryLootRowKind.Item: return item != null;
                    case InventoryLootRowKind.Currency: return currency != null && !string.IsNullOrWhiteSpace(currency.CurrencyId);
                    case InventoryLootRowKind.Table: return table != null;
                    default: return true;
                }
            }
        }

        public InventoryLootTableEntry(InventoryItemDefinition definition, float entryWeight, int minimum, int maximum)
        {
            kind = InventoryLootRowKind.Item;
            item = definition;
            weight = Mathf.Max(0f, entryWeight);
            minimumQuantity = Mathf.Max(1, minimum);
            maximumQuantity = Mathf.Max(minimumQuantity, maximum);
            chance = 1f;
        }

        public InventoryLootTableEntry(
            InventoryItemDefinition definition,
            float entryWeight,
            float entryChance,
            int minimum,
            int maximum)
            : this(definition, entryWeight, minimum, maximum)
        {
            chance = Mathf.Clamp01(entryChance);
        }

        public static InventoryLootTableEntry ForCurrency(InventoryCurrencyDefinition value, float entryWeight, int minimum, int maximum, bool always = false)
        {
            var entry = new InventoryLootTableEntry(null, entryWeight, minimum, maximum) { kind = InventoryLootRowKind.Currency, currency = value, alwaysDrops = always };
            return entry;
        }

        public static InventoryLootTableEntry ForTable(InventoryLootTable value, float entryWeight, float entryChance = 1f)
        {
            var entry = new InventoryLootTableEntry(null, entryWeight, entryChance, 1, 1) { kind = InventoryLootRowKind.Table, table = value };
            return entry;
        }

        public static InventoryLootTableEntry ForNothing(float entryWeight) =>
            new InventoryLootTableEntry(null, entryWeight, 1, 1) { kind = InventoryLootRowKind.Nothing };

        /// <summary>This row, with its independent chance set (Independent Chance tables).</summary>
        public InventoryLootTableEntry WithChance(float value)
        {
            chance = Mathf.Clamp01(value);
            return this;
        }

        /// <summary>This row, set to always drop.</summary>
        public InventoryLootTableEntry Always()
        {
            alwaysDrops = true;
            return this;
        }

        /// <summary>This row, with random upgrades.</summary>
        public InventoryLootTableEntry WithUpgrades(InventoryLootUpgrades value)
        {
            upgrades = value ?? new InventoryLootUpgrades();
            return this;
        }
    }

    public readonly struct InventoryLootRoll
    {
        public InventoryLootRoll(InventoryItemDefinition item, int quantity)
            : this(item, quantity, null)
        {
        }

        public InventoryLootRoll(InventoryItemDefinition item, int quantity, InventoryItemModifications modifications)
        {
            Kind = InventoryLootEntryKind.Item;
            Item = item;
            Currency = null;
            Quantity = quantity;
            Modifications = InventoryItemModifications.OrNone(modifications);
        }

        public InventoryLootRoll(InventoryCurrencyDefinition currency, int amount)
        {
            Kind = InventoryLootEntryKind.Currency;
            Item = null;
            Currency = currency;
            Quantity = amount;
            Modifications = InventoryItemModifications.None;
        }

        public InventoryLootEntryKind Kind { get; }
        /// <summary>The item, for item rolls. Null for currency.</summary>
        public InventoryItemDefinition Item { get; }
        /// <summary>The currency, for currency rolls. Null for items.</summary>
        public InventoryCurrencyDefinition Currency { get; }
        public int Quantity { get; }
        /// <summary>Rolled upgrades on an item. Never null.</summary>
        public InventoryItemModifications Modifications { get; }
        public bool IsCurrency => Kind == InventoryLootEntryKind.Currency;
        public bool IsValid => Quantity > 0 && (IsCurrency ? Currency != null : Item != null);

        public InventoryLootEntry ToEntry() => IsCurrency
            ? new InventoryLootEntry(Currency, Quantity)
            : new InventoryLootEntry(Item, Quantity, Modifications);
    }

    [CreateAssetMenu(fileName = "Inventory Loot Table", menuName = "Malbers/Inventory V3/Loot Table")]
    public sealed class InventoryLootTable : ScriptableObject
    {
        /// <summary>How deep tables inside tables may go.</summary>
        public const int MaximumDepth = 4;

        [SerializeField] private string tableId;
        [SerializeField] private InventoryLootStrategy strategy = InventoryLootStrategy.WeightedRolls;
        [SerializeField] private List<InventoryLootTableEntry> entries = new List<InventoryLootTableEntry>();
        [InventoryShowIf(nameof(strategy), InventoryLootStrategy.WeightedRolls)]
        [SerializeField, Min(0)] private int minimumRolls = 1;
        [InventoryShowIf(nameof(strategy), InventoryLootStrategy.WeightedRolls)]
        [SerializeField, Min(0)] private int maximumRolls = 3;
        [InventoryShowIf(nameof(strategy), InventoryLootStrategy.WeightedRolls)]
        [SerializeField] private bool allowDuplicates = true;

        public string TableId => tableId ?? string.Empty;
        public InventoryLootStrategy Strategy => strategy;
        public IReadOnlyList<InventoryLootTableEntry> Entries => entries;
        public int MinimumRolls => Mathf.Max(0, minimumRolls);
        public int MaximumRolls => Mathf.Max(MinimumRolls, maximumRolls);
        public bool AllowDuplicates => allowDuplicates;

        public IReadOnlyList<InventoryLootRoll> Roll(int seed) => Roll(seed, 1f, 0);

        /// <summary>
        /// Rolls with luck: each independent chance is multiplied by <paramref name="chanceMultiplier"/> (never above
        /// certain), and tables that allow duplicates roll <paramref name="extraRolls"/> more times.
        /// </summary>
        public IReadOnlyList<InventoryLootRoll> Roll(int seed, float chanceMultiplier, int extraRolls) =>
            Roll(seed, chanceMultiplier, extraRolls, InventoryLootRuntime.ModificationCatalog);

        /// <summary>Rolls with luck, using <paramref name="catalog"/> for upgrades that pick "any valid" gem or enchantment.</summary>
        public IReadOnlyList<InventoryLootRoll> Roll(int seed, float chanceMultiplier, int extraRolls, InventoryModificationCatalog catalog)
        {
            var results = new List<InventoryLootRoll>();
            var context = new RollContext(catalog);
            RollInto(new System.Random(seed), results, Mathf.Max(0f, chanceMultiplier), Mathf.Max(0, extraRolls), 0, context);
            return results;
        }

        /// <summary>Rolls with the player's luck (Lucky and similar status effects).</summary>
        public IReadOnlyList<InventoryLootRoll> RollForPlayer(int seed)
        {
            InventoryStatusReceiver player = InventoryStatusReceiver.Player;
            return player != null
                ? Roll(seed, player.Totals.LootChanceMultiplier, player.Totals.LootExtraRolls)
                : Roll(seed);
        }

        /// <summary>True when this table contains itself through a Table row, which would never end.</summary>
        public bool ContainsLoop() => ContainsLoop(this, new HashSet<InventoryLootTable>());

        private static bool ContainsLoop(InventoryLootTable table, HashSet<InventoryLootTable> path)
        {
            if (!path.Add(table)) return true;
            foreach (InventoryLootTableEntry entry in table.entries)
                if (entry?.Table != null && ContainsLoop(entry.Table, path)) return true;
            path.Remove(table);
            return false;
        }

        private sealed class RollContext
        {
            public readonly InventoryModificationCatalog Catalog;
            public readonly HashSet<InventoryLootTable> Path = new HashSet<InventoryLootTable>();

            public RollContext(InventoryModificationCatalog catalog) => Catalog = catalog;
        }

        private void RollInto(System.Random random, List<InventoryLootRoll> results, float chanceMultiplier, int extraRolls, int depth, RollContext context)
        {
            if (depth >= MaximumDepth || !context.Path.Add(this))
            {
                Debug.LogWarning($"[Inventory V3] Loot table '{name}' contains itself or is nested more than {MaximumDepth} deep; that row was skipped.", this);
                return;
            }

            try
            {
                if (strategy == InventoryLootStrategy.IndependentChance) RollIndependent(random, results, chanceMultiplier, depth, context);
                else RollWeighted(random, results, allowDuplicates ? extraRolls : 0, chanceMultiplier, depth, context);

                // Always-drop rows come after the normal rolls, so tables without them roll exactly as before. They have
                // no chance to drop for luck to change; luck still raises the chance of their upgrades.
                foreach (InventoryLootTableEntry entry in entries)
                    if (entry != null && entry.AlwaysDrops && entry.IsComplete) Emit(entry, random, results, chanceMultiplier, depth, context);
            }
            finally
            {
                context.Path.Remove(this);
            }
        }

        private void RollIndependent(System.Random random, List<InventoryLootRoll> results, float chanceMultiplier, int depth, RollContext context)
        {
            foreach (InventoryLootTableEntry entry in entries)
            {
                if (entry == null || entry.AlwaysDrops || entry.Kind == InventoryLootRowKind.Nothing || !entry.IsComplete ||
                    entry.Chance <= 0f || random.NextDouble() > Mathf.Min(1f, entry.Chance * chanceMultiplier))
                {
                    continue;
                }

                Emit(entry, random, results, chanceMultiplier, depth, context);
            }
        }

        private void RollWeighted(System.Random random, List<InventoryLootRoll> results, int extraRolls, float chanceMultiplier, int depth, RollContext context)
        {
            int rolls = random.Next(Mathf.Max(0, minimumRolls), Mathf.Max(minimumRolls, maximumRolls) + 1) + extraRolls;
            var available = new List<InventoryLootTableEntry>();
            foreach (InventoryLootTableEntry entry in entries)
            {
                if (entry != null && !entry.AlwaysDrops && entry.IsComplete && entry.Weight > 0f) available.Add(entry);
            }

            for (int roll = 0; roll < rolls && available.Count > 0; roll++)
            {
                double total = 0d;
                foreach (InventoryLootTableEntry entry in available) total += entry.Weight;
                double selected = random.NextDouble() * total;
                InventoryLootTableEntry chosen = available[available.Count - 1];
                foreach (InventoryLootTableEntry entry in available)
                {
                    selected -= entry.Weight;
                    if (selected <= 0d)
                    {
                        chosen = entry;
                        break;
                    }
                }

                Emit(chosen, random, results, chanceMultiplier, depth, context);
                if (!allowDuplicates) available.Remove(chosen);
            }
        }

        // Adds what one row gives. Item and currency rows draw exactly one number for the amount, as they always have,
        // so existing tables keep their results; upgrades and nested tables only draw more when they are used.
        private static void Emit(InventoryLootTableEntry entry, System.Random random, List<InventoryLootRoll> results, float chanceMultiplier,
            int depth, RollContext context)
        {
            switch (entry.Kind)
            {
                case InventoryLootRowKind.Item:
                {
                    int quantity = random.Next(entry.MinimumQuantity, entry.MaximumQuantity + 1);
                    InventoryItemDefinition item = entry.Item;
                    if (!entry.Upgrades.IsActive || !InventoryLootUpgrades.CanUpgrade(item))
                    {
                        results.Add(new InventoryLootRoll(item, quantity));
                        return;
                    }

                    // Each upgraded piece of gear is its own instance with its own roll.
                    for (int i = 0; i < quantity; i++)
                        results.Add(new InventoryLootRoll(item, 1, entry.Upgrades.Roll(item, random, chanceMultiplier, context.Catalog)));
                    return;
                }
                case InventoryLootRowKind.Currency:
                    results.Add(new InventoryLootRoll(entry.Currency, random.Next(entry.MinimumQuantity, entry.MaximumQuantity + 1)));
                    return;
                case InventoryLootRowKind.Table:
                    entry.Table.RollInto(new System.Random(random.Next()), results, chanceMultiplier, 0, depth + 1, context);
                    return;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(tableId))
            {
                tableId = Guid.NewGuid().ToString("N");
            }
        }
#endif

#if UNITY_EDITOR
        public void EditorSetData(IEnumerable<InventoryLootTableEntry> lootEntries, int minimum, int maximum, bool duplicates)
        {
            entries = lootEntries != null ? new List<InventoryLootTableEntry>(lootEntries) : new List<InventoryLootTableEntry>();
            minimumRolls = Mathf.Max(0, minimum);
            maximumRolls = Mathf.Max(minimumRolls, maximum);
            allowDuplicates = duplicates;
        }

        public void EditorSetContract(string stableId, InventoryLootStrategy rollStrategy)
        {
            tableId = string.IsNullOrWhiteSpace(stableId) ? tableId : stableId.Trim();
            strategy = rollStrategy;
        }
#endif
    }
}
