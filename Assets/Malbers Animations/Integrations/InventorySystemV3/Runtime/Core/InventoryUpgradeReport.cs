using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What kind of change an upgrade report describes.</summary>
    public enum InventoryUpgradeKind
    {
        Enhance,
        Enchant,
        Socket,
        // Appended: never reorder.
        Craft
    }

    /// <summary>How an upgrade ended. A failed enhancement roll is still a report: the player paid and must see the outcome.</summary>
    public enum InventoryUpgradeOutcome
    {
        Upgraded,
        Kept,
        Dropped,
        ProtectedByCharm,
        Destroyed,
        Enchanted,
        ReplacedEnchantment,
        GemSocketed,
        RuneSocketed,
        RuneWordCompleted,
        // Appended: never reorder.
        Crafted,
        PerfectCraft
    }

    /// <summary>Where a report came from.</summary>
    public enum InventoryUpgradeSource
    {
        Station,
        ItemAction,
        Custom
    }

    /// <summary>Something used up by an upgrade: an item (materials, a scroll, a charm) or an amount of currency.</summary>
    public readonly struct InventoryUpgradeCost
    {
        public InventoryUpgradeCost(InventoryItemDefinition item, long amount)
        {
            Item = item;
            Currency = null;
            Amount = amount;
        }

        public InventoryUpgradeCost(InventoryCurrencyDefinition currency, long amount)
        {
            Item = null;
            Currency = currency;
            Amount = amount;
        }

        public InventoryItemDefinition Item { get; }
        public InventoryCurrencyDefinition Currency { get; }
        public long Amount { get; }
        public bool IsCurrency => Currency != null;
        public string Name => Item != null ? Item.DisplayName : Currency != null ? Currency.DisplayName : string.Empty;
    }

    /// <summary>
    /// Everything the upgrade popup shows about one enhance, enchant or socket: the item as it was and as it is, the
    /// outcome, what changed in its stats and what was used up. Built by <see cref="InventoryUpgradeReportBuilder"/> from
    /// the same data the operation used, so it can't disagree with the rules. Published through an
    /// <see cref="InventoryUpgradeFeed"/>.
    /// </summary>
    public sealed class InventoryUpgradeReport
    {
        private readonly List<InventoryItemComparison.Line> statLines = new List<InventoryItemComparison.Line>();
        private readonly List<InventoryUpgradeCost> consumed = new List<InventoryUpgradeCost>();

        public InventoryUpgradeKind Kind { get; internal set; }
        public InventoryUpgradeOutcome Outcome { get; internal set; }
        public InventoryUpgradeSource Source { get; set; } = InventoryUpgradeSource.Custom;

        /// <summary>The item, captured before the change (so it is still known when the item was destroyed).</summary>
        public InventoryItemDefinition Item { get; internal set; }
        public string InstanceId { get; internal set; } = string.Empty;
        public int Durability { get; internal set; }
        public Sprite Icon => Item != null ? Item.Icon : null;
        public InventoryItemRarity Rarity => Item != null ? Item.Rarity : default;

        public InventoryItemModifications ModificationsBefore { get; internal set; } = InventoryItemModifications.None;
        public InventoryItemModifications ModificationsAfter { get; internal set; } = InventoryItemModifications.None;
        public string DisplayNameBefore { get; internal set; } = string.Empty;
        public string DisplayNameAfter { get; internal set; } = string.Empty;

        // Enhance
        public int PreviousLevel { get; internal set; }
        public int ResultingLevel { get; internal set; }
        public int MaxLevel { get; internal set; }
        /// <summary>Chance the roll had to succeed (1 when there was no roll).</summary>
        public float SuccessChance { get; internal set; } = 1f;
        /// <summary>The first level whose failure can drop or destroy the item, or −1 when none can.</summary>
        public int FirstRiskyLevel { get; internal set; } = -1;
        public InventoryItemDefinition ProtectionItem { get; internal set; }
        public bool ProtectionUsed { get; internal set; }

        // Enchant
        public InventoryEnchantmentDefinition Enchantment { get; internal set; }
        public InventoryEnchantmentDefinition ReplacedEnchantment { get; internal set; }
        public string ReplacedEnchantmentName { get; internal set; } = string.Empty;

        // Socket
        public InventorySocketableDefinition Socketable { get; internal set; }
        /// <summary>The gem socket that was filled, or −1 for a rune (runes fill rune slots in order).</summary>
        public int SocketIndex { get; internal set; } = -1;
        public int SocketsFilled { get; internal set; }
        public int SocketsTotal { get; internal set; }
        public InventoryRuneWordDefinition RuneWord { get; internal set; }
        // Craft
        public InventoryRecipeDefinition Recipe { get; internal set; }
        /// <summary>How many of <see cref="Item"/> were made.</summary>
        public int Quantity { get; internal set; } = 1;
        /// <summary>Byproducts that were made alongside it.</summary>
        public IReadOnlyList<InventoryProducedItem> Byproducts => byproducts;
        private readonly List<InventoryProducedItem> byproducts = new List<InventoryProducedItem>();
        internal void AddByproduct(InventoryProducedItem value) => byproducts.Add(value);

        /// <summary>The catalog the report was built with (names the gems and runes in the other sockets).</summary>
        public InventoryModificationCatalog Catalog { get; internal set; }

        /// <summary>The stats that changed, old → new, with the weapon's own damage counted in Damage.</summary>
        public IReadOnlyList<InventoryItemComparison.Line> StatLines => statLines;
        public IReadOnlyList<InventoryUpgradeCost> Consumed => consumed;

        public bool IsRune => Socketable != null && Socketable.Kind == InventorySocketableKind.Rune;
        public bool IsDestroyed => Outcome == InventoryUpgradeOutcome.Destroyed;
        /// <summary>True when the roll failed, including a failure a protection item saved.</summary>
        public bool IsFailure => Outcome == InventoryUpgradeOutcome.Kept || Outcome == InventoryUpgradeOutcome.Dropped ||
                                 Outcome == InventoryUpgradeOutcome.Destroyed || Outcome == InventoryUpgradeOutcome.ProtectedByCharm;
        /// <summary>True when the player lost something (a level or the item) to the roll.</summary>
        public bool IsLoss => Outcome == InventoryUpgradeOutcome.Dropped || Outcome == InventoryUpgradeOutcome.Destroyed;

        public void AddConsumed(InventoryItemDefinition item, long amount)
        {
            if (item == null || amount <= 0) return;
            for (int i = 0; i < consumed.Count; i++)
                if (consumed[i].Item == item)
                {
                    consumed[i] = new InventoryUpgradeCost(item, consumed[i].Amount + amount);
                    return;
                }
            consumed.Add(new InventoryUpgradeCost(item, amount));
        }

        public void AddConsumed(InventoryCurrencyDefinition currency, long amount)
        {
            if (currency == null || amount <= 0) return;
            consumed.Add(new InventoryUpgradeCost(currency, amount));
        }

        internal void SetStatLines(IEnumerable<InventoryItemComparison.Line> lines)
        {
            statLines.Clear();
            if (lines != null) statLines.AddRange(lines.Where(line => !Mathf.Approximately(line.Delta, 0f)));
        }

        public override string ToString() => $"{Kind}/{Outcome}: {DisplayNameBefore} → {DisplayNameAfter}";
    }
}
