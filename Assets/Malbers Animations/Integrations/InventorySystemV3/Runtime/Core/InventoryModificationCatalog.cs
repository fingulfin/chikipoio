using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The workbench's modification rules in one asset: enhancement, and the gems, runes, rune words, and enchantments
    /// items can carry. The instance stat layer and every item operation read bonuses and names from here.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Modification Catalog", menuName = "Malbers/Inventory V3/Modification Catalog")]
    public sealed class InventoryModificationCatalog : ScriptableObject, IInventoryModificationRules, IInventoryRuneWordNaming
    {
        [SerializeField] private InventoryEnhancementProfile enhancement;
        [SerializeField] private List<InventorySocketableDefinition> socketables = new List<InventorySocketableDefinition>();
        [SerializeField] private List<InventoryRuneWordDefinition> runeWords = new List<InventoryRuneWordDefinition>();
        [SerializeField] private List<InventoryEnchantmentDefinition> enchantments = new List<InventoryEnchantmentDefinition>();
        [Tooltip("Removing a gem costs this much of the Unsocket Currency. Placing gems is free; runes are permanent.")]
        [InventoryShowIf(nameof(unsocketCurrency))]
        [SerializeField, Min(0)] private long unsocketCost = 25;
        [Header("Sockets")]
        [SerializeField] private InventoryCurrencyDefinition unsocketCurrency;

        public InventoryEnhancementProfile Enhancement => enhancement;
        public IReadOnlyList<InventorySocketableDefinition> Socketables => socketables;
        public IReadOnlyList<InventoryRuneWordDefinition> RuneWords => runeWords;
        public IReadOnlyList<InventoryEnchantmentDefinition> Enchantments => enchantments;
        public long UnsocketCost => unsocketCost;
        public InventoryCurrencyDefinition UnsocketCurrency => unsocketCurrency;

        public float EnhancementMultiplierPerLevel => enhancement != null ? enhancement.StatMultiplierPerLevel : 0f;

        public InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level) =>
            enhancement != null ? enhancement.BonusFor(item, level) : null;

        public InventorySocketableDefinition GetSocketable(string id) =>
            string.IsNullOrEmpty(id) ? null : socketables.FirstOrDefault(value => value != null && value.SocketableId == id);

        /// <summary>The gem or rune a backpack item is, or null.</summary>
        public InventorySocketableDefinition GetSocketableFor(InventoryItemDefinition item) =>
            item == null ? null : socketables.FirstOrDefault(value => value != null && value.Item == item);

        public InventoryStatBlock GetGemStats(string gemId) => GetSocketable(gemId)?.Stats;
        public InventoryStatBlock GetRuneStats(string runeId) => GetSocketable(runeId)?.Stats;
        public InventoryItemDefinition GetSocketableItem(string socketableId) => GetSocketable(socketableId)?.Item;

        /// <summary>The rune word these runes spell on this item, or null.</summary>
        public InventoryRuneWordDefinition GetRuneWord(InventoryItemDefinition item, IReadOnlyList<string> runeIds) =>
            runeIds == null || runeIds.Count == 0
                ? null
                : runeWords.FirstOrDefault(word => word != null && word.IsValidFor(item) && word.IsSpelledBy(runeIds));

        /// <summary>Rune words these runes could still become on this item.</summary>
        public IEnumerable<InventoryRuneWordDefinition> PossibleRuneWords(InventoryItemDefinition item, IReadOnlyList<string> runeIds) =>
            runeWords.Where(word => word != null && word.IsValidFor(item) && word.IsStartedBy(runeIds ?? new string[0]));

        public InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds) => GetRuneWord(item, runeIds)?.WordBonus;
        public string GetRuneWordName(InventoryItemDefinition item, IReadOnlyList<string> runeIds) => GetRuneWord(item, runeIds)?.DisplayName;
        public InventoryStatBlock GetEnchantmentStats(string enchantmentId) => EnchantmentStats(enchantmentId);

        public string GetDisplayName(string id)
        {
            InventorySocketableDefinition socketable = GetSocketable(id);
            if (socketable != null) return socketable.DisplayName;
            InventoryRuneWordDefinition word = runeWords.FirstOrDefault(value => value != null && value.RuneWordId == id);
            return word != null ? word.DisplayName : EnchantmentName(id);
        }

        public InventoryEnchantmentDefinition GetEnchantment(string id) =>
            string.IsNullOrEmpty(id) ? null : enchantments.FirstOrDefault(value => value != null && value.EnchantmentId == id);

        private InventoryStatBlock EnchantmentStats(string id) => GetEnchantment(id)?.Stats;
        private string EnchantmentName(string id) => GetEnchantment(id)?.DisplayName;

#if UNITY_EDITOR
        public void EditorSetEnchantments(IEnumerable<InventoryEnchantmentDefinition> values) =>
            enchantments = new List<InventoryEnchantmentDefinition>(values ?? Enumerable.Empty<InventoryEnchantmentDefinition>());

        public void EditorSetEnhancement(InventoryEnhancementProfile profile) => enhancement = profile;

        public void EditorSetSockets(IEnumerable<InventorySocketableDefinition> gemsAndRunes, IEnumerable<InventoryRuneWordDefinition> words,
            InventoryCurrencyDefinition removalCurrency, long removalCost)
        {
            socketables = new List<InventorySocketableDefinition>(gemsAndRunes ?? Enumerable.Empty<InventorySocketableDefinition>());
            runeWords = new List<InventoryRuneWordDefinition>(words ?? Enumerable.Empty<InventoryRuneWordDefinition>());
            unsocketCurrency = removalCurrency;
            unsocketCost = System.Math.Max(0, removalCost);
        }
#endif
    }
}
