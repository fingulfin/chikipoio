using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryLoadoutSaveData
    {
        public int schemaVersion;
        public int hotbarCapacity;
        public int activeHotbarIndex;
        public List<EquipmentSlotSaveData> equipment = new List<EquipmentSlotSaveData>();
        public List<HotbarSlotSaveData> hotbar = new List<HotbarSlotSaveData>();
        /// <summary>Schema 4+. The ammo item the player chose for each kind of ammo (Nock, Next ammo). Empty in older saves.</summary>
        public List<string> activeAmmo = new List<string>();
    }

    [Serializable]
    public sealed class EquipmentSlotSaveData
    {
        public string slotId;
        public int slot;
        public string itemId;

        /// <summary>Schema 3+. Exact physical copy equipped in this slot; empty for legacy (schema 1/2) saves,
        /// which are migrated to an owned instance on load.</summary>
        public string instanceId;
    }

    [Serializable]
    public sealed class HotbarSlotSaveData
    {
        public int slotIndex;
        public string itemId;

        /// <summary>Schema 3+. Exact copy for a unique hotbar binding; empty for aggregate (stackable) bindings
        /// and legacy saves.</summary>
        public string instanceId;
    }
}
