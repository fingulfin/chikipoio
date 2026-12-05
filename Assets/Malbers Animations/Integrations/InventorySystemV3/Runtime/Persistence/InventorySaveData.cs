using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventorySaveData
    {
        public int schemaVersion;
        public string containerId;
        public int capacity;
        public List<InventorySlotSaveData> slots = new List<InventorySlotSaveData>();
        // Schema 5: a backpack upgrade's extra carry limit (extra slots are in capacity). Older saves leave it 0.
        public float bonusCarryWeight;
    }

    [Serializable]
    public sealed class InventorySlotSaveData
    {
        public int slotIndex;
        public string itemId;
        public int quantity;
        public int durability;
        public long acquiredOrder;
        public string instanceId;
        // Schema 4: per-instance modifications. Older saves leave these empty.
        public int enhancementLevel;
        public List<string> gemIds = new List<string>();
        public List<string> runeIds = new List<string>();
        public string enchantmentId;
        public int enchantmentUses;
    }

    public readonly struct InventoryPersistenceResult
    {
        public InventoryPersistenceResult(bool succeeded, string message)
        {
            Succeeded = succeeded;
            Message = message;
        }

        public bool Succeeded { get; }
        public string Message { get; }
    }
}
