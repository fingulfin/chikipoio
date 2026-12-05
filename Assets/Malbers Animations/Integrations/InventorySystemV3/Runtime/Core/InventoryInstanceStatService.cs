using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Computes what one physical item contributes while equipped: its base stats scaled by enhancement, the
    /// enhancement bonus, socketed gems, runes, the rune word they spell, and its enchantment. A broken item
    /// (durability 0) contributes nothing. Pure calculation; <see cref="InventoryInstanceStats"/> applies the results.
    /// </summary>
    /// <summary>An item instance's stats split by source. <see cref="Total"/> is their sum.</summary>
    public sealed class InventoryStatBreakdown
    {
        public InventoryStatTotals Base { get; } = new InventoryStatTotals();
        public InventoryStatTotals Enhancement { get; } = new InventoryStatTotals();
        public InventoryStatTotals Sockets { get; } = new InventoryStatTotals();
        public InventoryStatTotals Enchantment { get; } = new InventoryStatTotals();

        public InventoryStatTotals Total
        {
            get
            {
                var total = new InventoryStatTotals();
                total.Add(Base);
                total.Add(Enhancement);
                total.Add(Sockets);
                total.Add(Enchantment);
                return total;
            }
        }
    }

    public sealed class InventoryInstanceStatService
    {
        public InventoryInstanceStatService(IInventoryModificationRules rules = null)
        {
            Rules = rules;
        }

        public IInventoryModificationRules Rules { get; set; }

        public InventoryStatTotals Compute(InventorySlotState slot) =>
            slot == null || slot.IsEmpty ? new InventoryStatTotals() : Compute(slot.Definition, slot.Durability, slot.Modifications);

        public InventoryStatTotals Compute(InventoryItemDefinition item, int durability, InventoryItemModifications modifications)
        {
            var totals = new InventoryStatTotals();
            if (item == null || IsBroken(item, durability)) return totals;
            modifications = InventoryItemModifications.OrNone(modifications);

            int level = Math.Min(modifications.EnhancementLevel, item.MaxEnhancementLevel);
            float multiplier = Rules != null ? Rules.EnhancementMultiplierPerLevel : 0f;
            totals.Add(item.BaseStats, 1f + level * multiplier);
            if (Rules == null) return totals;
            if (level > 0) totals.Add(Rules.GetEnhancementBonus(item, level));

            for (int socket = 0; socket < Math.Min(item.SocketCount, modifications.GemIds.Count); socket++)
            {
                string gem = modifications.GemIds[socket];
                if (!string.IsNullOrEmpty(gem)) totals.Add(Rules.GetGemStats(gem));
            }

            List<string> runes = modifications.RuneIds.Take(item.RuneSlotCount).ToList();
            foreach (string rune in runes) totals.Add(Rules.GetRuneStats(rune));
            if (runes.Count > 0) totals.Add(Rules.GetRuneWordBonus(item, runes));
            if (modifications.HasEnchantment) totals.Add(Rules.GetEnchantmentStats(modifications.EnchantmentId));
            return totals;
        }

        /// <summary>
        /// What each source contributes, adding up to <see cref="Compute(InventoryItemDefinition, int, InventoryItemModifications)"/>:
        /// base stats, enhancement (the scaling and its bonus), gems and runes (with any rune word), and enchantment.
        /// </summary>
        public InventoryStatBreakdown Breakdown(InventoryItemDefinition item, int durability, InventoryItemModifications modifications)
        {
            var result = new InventoryStatBreakdown();
            if (item == null || IsBroken(item, durability)) return result;
            modifications = InventoryItemModifications.OrNone(modifications);
            result.Base.Add(item.BaseStats);
            int level = Math.Min(modifications.EnhancementLevel, item.MaxEnhancementLevel);
            float multiplier = Rules != null ? Rules.EnhancementMultiplierPerLevel : 0f;
            result.Enhancement.Add(item.BaseStats, level * multiplier);
            if (Rules == null) return result;
            if (level > 0) result.Enhancement.Add(Rules.GetEnhancementBonus(item, level));
            for (int socket = 0; socket < Math.Min(item.SocketCount, modifications.GemIds.Count); socket++)
            {
                string gem = modifications.GemIds[socket];
                if (!string.IsNullOrEmpty(gem)) result.Sockets.Add(Rules.GetGemStats(gem));
            }
            List<string> runes = modifications.RuneIds.Take(item.RuneSlotCount).ToList();
            foreach (string rune in runes) result.Sockets.Add(Rules.GetRuneStats(rune));
            if (runes.Count > 0) result.Sockets.Add(Rules.GetRuneWordBonus(item, runes));
            if (modifications.HasEnchantment) result.Enchantment.Add(Rules.GetEnchantmentStats(modifications.EnchantmentId));
            return result;
        }

        public static bool IsBroken(InventoryItemDefinition item, int durability) => item != null && item.UsesDurability && durability <= 0;
    }
}
