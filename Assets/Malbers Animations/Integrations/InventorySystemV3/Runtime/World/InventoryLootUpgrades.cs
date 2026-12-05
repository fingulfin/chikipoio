using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Random upgrades a dropped piece of gear can come with: an enhancement level, a gem in its first socket, and an
    /// enchantment. Only upgrades the item could have been given at a station are rolled (it must be enhanceable, have a
    /// socket, or accept the enchantment). Leave a list empty for "any valid one" from the modification catalog.
    /// </summary>
    [Serializable]
    public sealed class InventoryLootUpgrades
    {
        [Tooltip("Chance the item comes enhanced.")]
        [SerializeField, Range(0f, 1f)] private float enhancementChance;
        [InventoryShowIf(nameof(enhancementChance))]
        [SerializeField, Min(1)] private int minimumLevel = 1;
        [InventoryShowIf(nameof(enhancementChance))]
        [SerializeField, Min(1)] private int maximumLevel = 3;
        [Tooltip("Chance the item comes with a gem in its first socket.")]
        [SerializeField, Range(0f, 1f)] private float gemChance;
        [Tooltip("Gems it can come with. Empty: any gem in the modification catalog.")]
        [InventoryShowIf(nameof(gemChance))]
        [SerializeField] private List<InventorySocketableDefinition> gems = new List<InventorySocketableDefinition>();
        [Tooltip("Chance the item comes enchanted.")]
        [SerializeField, Range(0f, 1f)] private float enchantmentChance;
        [Tooltip("Enchantments it can come with. Empty: any enchantment in the modification catalog that suits the item.")]
        [InventoryShowIf(nameof(enchantmentChance))]
        [SerializeField] private List<InventoryEnchantmentDefinition> enchantments = new List<InventoryEnchantmentDefinition>();

        public float EnhancementChance => Mathf.Clamp01(enhancementChance);
        public int MinimumLevel => Mathf.Max(1, minimumLevel);
        public int MaximumLevel => Mathf.Max(MinimumLevel, maximumLevel);
        public float GemChance => Mathf.Clamp01(gemChance);
        public IReadOnlyList<InventorySocketableDefinition> Gems => gems ?? (gems = new List<InventorySocketableDefinition>());
        public float EnchantmentChance => Mathf.Clamp01(enchantmentChance);
        public IReadOnlyList<InventoryEnchantmentDefinition> Enchantments => enchantments ?? (enchantments = new List<InventoryEnchantmentDefinition>());

        /// <summary>True when any upgrade can happen.</summary>
        public bool IsActive => EnhancementChance > 0f || GemChance > 0f || EnchantmentChance > 0f;

        public InventoryLootUpgrades()
        {
        }

        public InventoryLootUpgrades(float enhancement, int minimum, int maximum, float gem, float enchantment,
            IEnumerable<InventorySocketableDefinition> gemChoices = null, IEnumerable<InventoryEnchantmentDefinition> enchantmentChoices = null)
        {
            enhancementChance = Mathf.Clamp01(enhancement);
            minimumLevel = Mathf.Max(1, minimum);
            maximumLevel = Mathf.Max(minimumLevel, maximum);
            gemChance = Mathf.Clamp01(gem);
            enchantmentChance = Mathf.Clamp01(enchantment);
            gems = gemChoices != null ? gemChoices.ToList() : new List<InventorySocketableDefinition>();
            enchantments = enchantmentChoices != null ? enchantmentChoices.ToList() : new List<InventoryEnchantmentDefinition>();
        }

        /// <summary>True when the item is gear that can take at least one kind of upgrade.</summary>
        public static bool CanUpgrade(InventoryItemDefinition item) =>
            item != null && !item.Stackable && (item.CanEnhance || item.SocketCount > 0 || item.CanEnchant);

        public InventoryLootUpgrades Clone() => new InventoryLootUpgrades(enhancementChance, minimumLevel, maximumLevel, gemChance,
            enchantmentChance, Gems, Enchantments);

        /// <summary>
        /// Rolls the upgrades for one item. Always draws three chances (then a pick for each that hits), so the result
        /// for a seed doesn't depend on which upgrades the item accepts. Luck multiplies the chances.
        /// </summary>
        public InventoryItemModifications Roll(InventoryItemDefinition item, System.Random random, float chanceMultiplier,
            InventoryModificationCatalog catalog)
        {
            if (item == null || random == null) return InventoryItemModifications.None;
            float luck = Mathf.Max(0f, chanceMultiplier);
            // Starts from what every new copy has, so a rolled enchantment replaces the starting one and nothing else drops it.
            InventoryItemModifications result = item.StartingModifications;

            bool enhance = random.NextDouble() < Mathf.Min(1f, EnhancementChance * luck);
            if (enhance && item.CanEnhance && item.MaxEnhancementLevel > 0)
            {
                int level = Mathf.Clamp(random.Next(MinimumLevel, MaximumLevel + 1), 1, item.MaxEnhancementLevel);
                result = result.WithEnhancementLevel(level);
            }

            bool socket = random.NextDouble() < Mathf.Min(1f, GemChance * luck);
            if (socket && item.SocketCount > 0)
            {
                List<InventorySocketableDefinition> pool = GemPool(catalog);
                if (pool.Count > 0) result = result.WithGem(0, pool[random.Next(pool.Count)].SocketableId);
            }

            bool enchant = random.NextDouble() < Mathf.Min(1f, EnchantmentChance * luck);
            if (enchant && item.CanEnchant)
            {
                List<InventoryEnchantmentDefinition> pool = EnchantmentPool(item, catalog);
                if (pool.Count > 0)
                {
                    InventoryEnchantmentDefinition chosen = pool[random.Next(pool.Count)];
                    result = result.WithEnchantment(chosen.EnchantmentId, chosen.MaxUses);
                }
            }

            return result.IsEmpty ? InventoryItemModifications.None : result;
        }

        /// <summary>The gems this can roll: the list, or every gem in the catalog.</summary>
        public List<InventorySocketableDefinition> GemPool(InventoryModificationCatalog catalog)
        {
            IEnumerable<InventorySocketableDefinition> source = Gems.Count > 0 ? Gems : catalog != null ? catalog.Socketables : Enumerable.Empty<InventorySocketableDefinition>();
            return source.Where(gem => gem != null && gem.Kind == InventorySocketableKind.Gem && !string.IsNullOrWhiteSpace(gem.SocketableId))
                .Distinct().ToList();
        }

        /// <summary>The enchantments this can roll onto <paramref name="item"/>: the list, or every one in the catalog that suits it.</summary>
        public List<InventoryEnchantmentDefinition> EnchantmentPool(InventoryItemDefinition item, InventoryModificationCatalog catalog)
        {
            IEnumerable<InventoryEnchantmentDefinition> source = Enchantments.Count > 0 ? Enchantments : catalog != null ? catalog.Enchantments : Enumerable.Empty<InventoryEnchantmentDefinition>();
            return source.Where(value => value != null && !string.IsNullOrWhiteSpace(value.EnchantmentId) && value.Accepts(item))
                .Distinct().ToList();
        }
    }
}
