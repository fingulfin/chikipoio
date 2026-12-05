using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>An additive bonus to a named stat, sent through <see cref="IInventoryStatReceiver"/>.</summary>
    [Serializable]
    public sealed class InventoryStatBonus
    {
        public string statId;
        public float value;

        public InventoryStatBonus() { }
        public InventoryStatBonus(string stat, float amount) { statId = stat; value = amount; }
    }

    /// <summary>An additive bonus to a combat value, sent through <see cref="IInventoryCombatModifierReceiver"/>.</summary>
    [Serializable]
    public sealed class InventoryCombatBonus
    {
        public InventoryCombatModifier modifier;
        public float value;

        public InventoryCombatBonus() { }
        public InventoryCombatBonus(InventoryCombatModifier combat, float amount) { modifier = combat; value = amount; }
    }

    /// <summary>
    /// A set of additive stat and combat bonuses, such as an item's base stats or a gem's bonus. Bonuses are always
    /// additive so the instance stat layer can revert exactly what it applied.
    /// </summary>
    [Serializable]
    public sealed class InventoryStatBlock
    {
        public List<InventoryStatBonus> stats = new List<InventoryStatBonus>();
        public List<InventoryCombatBonus> combat = new List<InventoryCombatBonus>();

        public InventoryStatBlock() { }

        public InventoryStatBlock(IEnumerable<InventoryStatBonus> statBonuses, IEnumerable<InventoryCombatBonus> combatBonuses = null)
        {
            stats = new List<InventoryStatBonus>(statBonuses ?? Enumerable.Empty<InventoryStatBonus>());
            combat = new List<InventoryCombatBonus>(combatBonuses ?? Enumerable.Empty<InventoryCombatBonus>());
        }

        public static InventoryStatBlock Of(string statId, float value) =>
            new InventoryStatBlock(new[] { new InventoryStatBonus(statId, value) });

        /// <summary>A copy with every value multiplied by <paramref name="factor"/>.</summary>
        public InventoryStatBlock Scaled(float factor) => new InventoryStatBlock(
            (stats ?? new List<InventoryStatBonus>()).Where(bonus => bonus != null).Select(bonus => new InventoryStatBonus(bonus.statId, bonus.value * factor)),
            (combat ?? new List<InventoryCombatBonus>()).Where(bonus => bonus != null).Select(bonus => new InventoryCombatBonus(bonus.modifier, bonus.value * factor)));

        /// <summary>Readable bonuses, such as "+3 Strength, +5 damage, +4% critical chance".</summary>
        public string Summary()
        {
            var parts = new List<string>();
            foreach (InventoryStatBonus bonus in stats ?? new List<InventoryStatBonus>())
                if (bonus != null && !string.IsNullOrWhiteSpace(bonus.statId) && bonus.value != 0f) parts.Add($"{bonus.value:+0.##;-0.##} {bonus.statId}");
            foreach (InventoryCombatBonus bonus in combat ?? new List<InventoryCombatBonus>())
                if (bonus != null && bonus.value != 0f)
                    // Damage is in damage points (added to the character's damagers); critical chance is a 0–1 probability.
                    parts.Add(bonus.modifier == InventoryCombatModifier.CriticalMultiplier
                        ? $"{bonus.value:+0.##;-0.##}× critical damage"
                        : bonus.modifier == InventoryCombatModifier.CriticalChance
                            ? $"{bonus.value:+0%;-0%} critical chance"
                            : $"{bonus.value:+0.##;-0.##} damage");
            return parts.Count == 0 ? "no bonus" : string.Join(", ", parts);
        }

        public bool IsEmpty => (stats == null || stats.All(bonus => bonus == null || string.IsNullOrWhiteSpace(bonus.statId) || bonus.value == 0f)) &&
                               (combat == null || combat.All(bonus => bonus == null || bonus.value == 0f));
    }

    /// <summary>Summed bonuses, keyed by stat ID and combat modifier. Used to compute and diff contributions.</summary>
    public sealed class InventoryStatTotals
    {
        private readonly Dictionary<string, float> stats = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<InventoryCombatModifier, float> combat = new Dictionary<InventoryCombatModifier, float>();

        public IReadOnlyDictionary<string, float> Stats => stats;
        public IReadOnlyDictionary<InventoryCombatModifier, float> Combat => combat;
        public bool IsEmpty => stats.Values.All(value => Mathf.Approximately(value, 0f)) && combat.Values.All(value => Mathf.Approximately(value, 0f));

        public float GetStat(string statId) => statId != null && stats.TryGetValue(statId, out float value) ? value : 0f;
        public float GetCombat(InventoryCombatModifier modifier) => combat.TryGetValue(modifier, out float value) ? value : 0f;

        public void Add(InventoryStatBlock block, float scale = 1f)
        {
            if (block == null) return;
            foreach (InventoryStatBonus bonus in block.stats ?? new List<InventoryStatBonus>())
                if (bonus != null && !string.IsNullOrWhiteSpace(bonus.statId)) AddStat(bonus.statId, bonus.value * scale);
            foreach (InventoryCombatBonus bonus in block.combat ?? new List<InventoryCombatBonus>())
                if (bonus != null) AddCombat(bonus.modifier, bonus.value * scale);
        }

        public void Add(InventoryStatTotals other, float scale = 1f)
        {
            if (other == null) return;
            foreach (KeyValuePair<string, float> pair in other.stats) AddStat(pair.Key, pair.Value * scale);
            foreach (KeyValuePair<InventoryCombatModifier, float> pair in other.combat) AddCombat(pair.Key, pair.Value * scale);
        }

        public void AddStat(string statId, float value)
        {
            stats.TryGetValue(statId, out float current);
            stats[statId] = current + value;
        }

        public void AddCombat(InventoryCombatModifier modifier, float value)
        {
            combat.TryGetValue(modifier, out float current);
            combat[modifier] = current + value;
        }

        /// <summary>What must be added to <paramref name="from"/> to reach <paramref name="to"/>.</summary>
        public static InventoryStatTotals Difference(InventoryStatTotals from, InventoryStatTotals to)
        {
            var delta = new InventoryStatTotals();
            delta.Add(to);
            delta.Add(from, -1f);
            return delta;
        }
    }

    /// <summary>
    /// Supplies the bonuses behind modification IDs: gems, runes, rune words, enchantments, and enhancement. The
    /// workbench's modification catalog implements it; tests and custom games can supply their own.
    /// </summary>
    public interface IInventoryModificationRules
    {
        /// <summary>Base stats are scaled by 1 + level × this.</summary>
        float EnhancementMultiplierPerLevel { get; }
        /// <summary>Extra bonus at an enhancement level: a flat bonus for items without base stats, plus milestones.</summary>
        InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level);
        InventoryStatBlock GetGemStats(string gemId);
        InventoryStatBlock GetRuneStats(string runeId);
        /// <summary>The bonus of the rune word the runes spell on this item, or null.</summary>
        InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds);
        InventoryStatBlock GetEnchantmentStats(string enchantmentId);
        /// <summary>The backpack item a gem or rune ID stands for (returned by unsocketing and salvage), or null.</summary>
        InventoryItemDefinition GetSocketableItem(string socketableId);
        /// <summary>A readable name for a gem, rune, rune word, or enchantment ID, or null when unknown.</summary>
        string GetDisplayName(string id);
    }
}
