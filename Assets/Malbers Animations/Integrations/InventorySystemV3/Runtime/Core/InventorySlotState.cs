using System;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventorySlotState
    {
        public InventorySlotState()
        {
        }

        public InventorySlotState(
            InventoryItemDefinition definition,
            int quantity,
            int durability = 0,
            long acquiredOrder = 0,
            string instanceId = null,
            InventoryItemModifications modifications = null)
        {
            Definition = definition;
            Quantity = quantity;
            Durability = durability;
            AcquiredOrder = acquiredOrder;
            Modifications = InventoryItemModifications.OrNone(modifications);
            InstanceId = string.IsNullOrWhiteSpace(instanceId) && definition != null && !definition.Stackable
                ? Guid.NewGuid().ToString("N")
                : instanceId ?? string.Empty;
        }

        public InventoryItemDefinition Definition { get; internal set; }
        public int Quantity { get; internal set; }
        public int Durability { get; internal set; }
        public long AcquiredOrder { get; internal set; }
        public string InstanceId { get; internal set; }
        /// <summary>Enhancement, gems, runes, and enchantment of this instance. Never null; always empty for stackable items.</summary>
        public InventoryItemModifications Modifications { get; internal set; } = InventoryItemModifications.None;
        public bool IsEmpty => Definition == null || Quantity <= 0;

        internal void Clear()
        {
            Definition = null;
            Quantity = 0;
            Durability = 0;
            AcquiredOrder = 0;
            InstanceId = string.Empty;
            Modifications = InventoryItemModifications.None;
        }
    }

    public readonly struct InventorySlotSnapshot
    {
        public InventorySlotSnapshot(
            int slotIndex,
            InventoryItemDefinition definition,
            int quantity,
            int durability = 0,
            long acquiredOrder = 0,
            string instanceId = null,
            InventoryItemModifications modifications = null)
        {
            SlotIndex = slotIndex;
            Modifications = InventoryItemModifications.OrNone(modifications);
            Definition = definition;
            Quantity = quantity;
            Durability = durability;
            AcquiredOrder = acquiredOrder;
            InstanceId = instanceId ?? string.Empty;
        }

        public int SlotIndex { get; }
        public InventoryItemDefinition Definition { get; }
        public int Quantity { get; }
        public int Durability { get; }
        public long AcquiredOrder { get; }
        public string InstanceId { get; }
        public InventoryItemModifications Modifications { get; }
    }
}
