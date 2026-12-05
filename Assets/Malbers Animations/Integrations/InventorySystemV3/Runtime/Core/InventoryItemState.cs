using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Immutable, validated snapshot used to carry an <b>existing</b> physical item between authoritative
    /// ownership locations (container ↔ container, world ↔ container) without changing its identity.
    /// This is not a second mutable owner: <see cref="InventoryContainer"/> remains authoritative. It exists so
    /// callers can preserve <see cref="InstanceId"/>, <see cref="Durability"/> and <see cref="AcquiredOrder"/>
    /// across a transfer instead of re-adding by definition (which would mint a fresh identity and full durability).
    /// </summary>
    public readonly struct InventoryItemState
    {
        public InventoryItemState(
            InventoryItemDefinition definition,
            int quantity,
            int durability,
            long acquiredOrder,
            string instanceId,
            InventoryItemModifications modifications = null)
        {
            Modifications = InventoryItemModifications.OrNone(modifications);
            Definition = definition;
            Quantity = quantity;
            Durability = durability;
            AcquiredOrder = acquiredOrder;
            InstanceId = instanceId ?? string.Empty;
        }

        public InventoryItemDefinition Definition { get; }
        public int Quantity { get; }
        public int Durability { get; }
        public long AcquiredOrder { get; }

        /// <summary>Stable per-instance identity. Empty for stackable/aggregate items, non-empty for unique items.</summary>
        public string InstanceId { get; }

        /// <summary>Enhancement, gems, runes, and enchantment carried with the instance. Never null.</summary>
        public InventoryItemModifications Modifications { get; }

        public bool IsEmpty => Definition == null || Quantity <= 0;

        /// <summary>Captures the exact live state of a populated slot for transfer. Returns an empty state for a null/empty slot.</summary>
        public static InventoryItemState FromSlot(InventorySlotState slot)
        {
            return slot == null || slot.IsEmpty
                ? default
                : new InventoryItemState(
                    slot.Definition, slot.Quantity, slot.Durability, slot.AcquiredOrder, slot.InstanceId, slot.Modifications);
        }
    }
}
