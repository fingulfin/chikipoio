using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Immutable runtime capacity policy. A zero category limit means that category shares
    /// only the global container limit; a positive limit caps the number of occupied stacks
    /// routed to that inventory tab.
    /// </summary>
    public sealed class InventoryCapacityRules
    {
        private readonly Dictionary<InventoryTabCategory, int> categoryLimits;

        public InventoryCapacityRules(int globalCapacity, IDictionary<InventoryTabCategory, int> limits = null,
            float maxCarryWeight = 0f, bool blockOverWeight = false)
        {
            MaxCarryWeight = Math.Max(0f, maxCarryWeight);
            BlocksOverWeight = blockOverWeight && MaxCarryWeight > 0f;
            if (globalCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(globalCapacity));
            }

            GlobalCapacity = globalCapacity;
            categoryLimits = new Dictionary<InventoryTabCategory, int>();
            if (limits == null) return;
            foreach (KeyValuePair<InventoryTabCategory, int> pair in limits)
            {
                if (pair.Value > 0) categoryLimits[pair.Key] = pair.Value;
            }
        }

        public int GlobalCapacity { get; }
        /// <summary>The carry limit in kilograms; zero means none.</summary>
        public float MaxCarryWeight { get; }
        /// <summary>True when additions that would go over <see cref="MaxCarryWeight"/> are refused.</summary>
        public bool BlocksOverWeight { get; }

        public int GetCategoryLimit(InventoryTabCategory category)
        {
            return categoryLimits.TryGetValue(category, out int limit) ? limit : 0;
        }

        public bool HasCategoryLimit(InventoryTabCategory category)
        {
            return GetCategoryLimit(category) > 0;
        }
    }
}
