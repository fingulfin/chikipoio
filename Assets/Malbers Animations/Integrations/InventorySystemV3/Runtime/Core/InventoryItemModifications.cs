using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// What has been done to one physical item: its enhancement level, the gems in its sockets, the runes in its rune
    /// slots, and its enchantment. Immutable: every change returns a new value, so a working copy can never alias live
    /// state. Only non-stackable instances carry modifications; the item definition itself never changes.
    /// </summary>
    public sealed class InventoryItemModifications : IEquatable<InventoryItemModifications>
    {
        /// <summary>No modifications.</summary>
        public static readonly InventoryItemModifications None = new InventoryItemModifications(0, null, null, null, 0);

        private readonly string[] gemIds;
        private readonly string[] runeIds;

        public InventoryItemModifications(int enhancementLevel, IEnumerable<string> gems, IEnumerable<string> runes,
            string enchantmentId, int enchantmentUsesRemaining)
        {
            EnhancementLevel = Math.Max(0, enhancementLevel);
            gemIds = (gems ?? Enumerable.Empty<string>()).Select(value => value ?? string.Empty).ToArray();
            runeIds = (runes ?? Enumerable.Empty<string>()).Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
            EnchantmentId = enchantmentId ?? string.Empty;
            EnchantmentUsesRemaining = string.IsNullOrEmpty(EnchantmentId) ? 0 : Math.Max(0, enchantmentUsesRemaining);
        }

        public int EnhancementLevel { get; }
        /// <summary>One entry per socket; an empty string is an empty socket.</summary>
        public IReadOnlyList<string> GemIds => gemIds;
        /// <summary>Placed runes in order. Rune placement is permanent, so there are no gaps.</summary>
        public IReadOnlyList<string> RuneIds => runeIds;
        public string EnchantmentId { get; }
        /// <summary>Uses left on a limited enchantment; 0 for a permanent one.</summary>
        public int EnchantmentUsesRemaining { get; }

        public bool HasEnchantment => !string.IsNullOrEmpty(EnchantmentId);
        public int GemCount => gemIds.Count(id => !string.IsNullOrEmpty(id));
        public bool IsEmpty => EnhancementLevel == 0 && GemCount == 0 && runeIds.Length == 0 && !HasEnchantment;

        public static InventoryItemModifications OrNone(InventoryItemModifications value) => value ?? None;

        public InventoryItemModifications WithEnhancementLevel(int level) =>
            new InventoryItemModifications(level, gemIds, runeIds, EnchantmentId, EnchantmentUsesRemaining);

        /// <summary>Places or clears (null or empty) the gem in a socket, growing the socket list as needed.</summary>
        public InventoryItemModifications WithGem(int socket, string gemId)
        {
            if (socket < 0) throw new ArgumentOutOfRangeException(nameof(socket));
            var gems = new List<string>(gemIds);
            while (gems.Count <= socket) gems.Add(string.Empty);
            gems[socket] = gemId ?? string.Empty;
            return new InventoryItemModifications(EnhancementLevel, gems, runeIds, EnchantmentId, EnchantmentUsesRemaining);
        }

        public InventoryItemModifications WithRuneAdded(string runeId) =>
            new InventoryItemModifications(EnhancementLevel, gemIds, runeIds.Concat(new[] { runeId }), EnchantmentId, EnchantmentUsesRemaining);

        public InventoryItemModifications WithEnchantment(string enchantmentId, int usesRemaining) =>
            new InventoryItemModifications(EnhancementLevel, gemIds, runeIds, enchantmentId, usesRemaining);

        public InventoryItemModifications WithoutEnchantment() => WithEnchantment(null, 0);

        public bool Equals(InventoryItemModifications other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other is null) return false;
            return EnhancementLevel == other.EnhancementLevel && EnchantmentId == other.EnchantmentId &&
                   EnchantmentUsesRemaining == other.EnchantmentUsesRemaining &&
                   gemIds.SequenceEqual(other.gemIds) && runeIds.SequenceEqual(other.runeIds);
        }

        public override bool Equals(object obj) => obj is InventoryItemModifications other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = EnhancementLevel * 397 ^ EnchantmentId.GetHashCode() ^ EnchantmentUsesRemaining;
                foreach (string gem in gemIds) hash = hash * 31 + gem.GetHashCode();
                foreach (string rune in runeIds) hash = hash * 31 + rune.GetHashCode();
                return hash;
            }
        }

        public override string ToString() =>
            IsEmpty ? "none" : $"+{EnhancementLevel}, gems [{string.Join(",", gemIds)}], runes [{string.Join(",", runeIds)}], enchant '{EnchantmentId}'";
    }
}
