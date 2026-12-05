using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryCategoryCapacity
    {
        [SerializeField] private InventoryTabCategory category;
        [SerializeField, Min(0)] private int slotLimit;

        public InventoryTabCategory Category => category;
        public int SlotLimit => Mathf.Max(0, slotLimit);

        public InventoryCategoryCapacity(InventoryTabCategory category, int slotLimit)
        {
            this.category = category;
            this.slotLimit = Mathf.Max(0, slotLimit);
        }
    }

    /// <summary>What happens at the carry limit.</summary>
    public enum InventoryOverLimitMode
    {
        /// <summary>The player can go over it and is slowed down (Malbers Encumbrance). Nothing is refused.</summary>
        Encumber,
        /// <summary>New items that would go over it are refused, with the reason. Slowing down still applies.</summary>
        Block
    }

    [CreateAssetMenu(fileName = "Inventory Capacity Profile", menuName = "Malbers/Inventory V3/Capacity Profile")]
    public sealed class InventoryCapacityProfile : ScriptableObject
    {
        [SerializeField, Min(1)] private int globalCapacity = 20;
        [SerializeField, Min(1)] private int inventoryPageSize = 20;
        [SerializeField, Min(1)] private int hotbarCapacity = 8;
        [SerializeField] private List<InventoryCategoryCapacity> categoryLimits = new List<InventoryCategoryCapacity>();
        [Tooltip("The carry limit in kilograms. Zero means no limit (the total is still shown). Over it, a Malbers character " +
                 "slows to a walk (Malbers Encumbrance); see Over Limit for refusing new items too.")]
        [SerializeField, Min(0f)] private float maxCarryWeight;
        [Tooltip("Encumber: the player can go over the limit and is slowed down. Block: pickups, purchases, loot, crafting " +
                 "and rewards that would go over the limit are refused, and the player is told why.")]
        [InventoryShowIf(nameof(maxCarryWeight))]
        [SerializeField] private InventoryOverLimitMode overLimit = InventoryOverLimitMode.Encumber;
        [Tooltip("The most slots backpack upgrades (the Bigger Bag item action) may add. 0 means no cap.")]
        [SerializeField, Min(0)] private int maxExtraSlots;

        public int GlobalCapacity => Mathf.Max(1, globalCapacity);
        public int MaxExtraSlots => Mathf.Max(0, maxExtraSlots);
        public int InventoryPageSize => Mathf.Max(1, inventoryPageSize);
        public int HotbarCapacity => Mathf.Max(1, hotbarCapacity);
        public float MaxCarryWeight => Mathf.Max(0f, maxCarryWeight);
        public InventoryOverLimitMode OverLimit => overLimit;

        public InventoryCapacityRules CreateRules()
        {
            var limits = new Dictionary<InventoryTabCategory, int>();
            foreach (InventoryCategoryCapacity entry in categoryLimits)
            {
                if (entry != null && entry.SlotLimit > 0) limits[entry.Category] = entry.SlotLimit;
            }
            return new InventoryCapacityRules(GlobalCapacity, limits, MaxCarryWeight, overLimit == InventoryOverLimitMode.Block);
        }

#if UNITY_EDITOR
        public void EditorSetMaxCarryWeight(float kilograms) => maxCarryWeight = Mathf.Max(0f, kilograms);
        public void EditorSetOverLimit(InventoryOverLimitMode mode) => overLimit = mode;

        public void EditorSetData(
            int totalSlots,
            int visibleInventorySlots,
            int hotbarSlots,
            IEnumerable<InventoryCategoryCapacity> limits)
        {
            globalCapacity = Mathf.Max(1, totalSlots);
            inventoryPageSize = Mathf.Max(1, visibleInventorySlots);
            hotbarCapacity = Mathf.Max(1, hotbarSlots);
            categoryLimits = limits != null
                ? new List<InventoryCategoryCapacity>(limits)
                : new List<InventoryCategoryCapacity>();
        }
#endif
    }
}
