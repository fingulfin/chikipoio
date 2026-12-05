using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryFeatureSaveData
    {
        public int schemaVersion;
        public InventorySaveData chest;
        public List<InventoryCurrencySaveData> wallet = new List<InventoryCurrencySaveData>();
        public List<string> learnedRecipeIds = new List<string>();
        public List<InventoryLootSaveData> loot = new List<InventoryLootSaveData>();
    }

    [Serializable]
    public sealed class InventoryCurrencySaveData
    {
        public int currency;
        public long amount;
    }

    [Serializable]
    public sealed class InventoryLootSaveData
    {
        public int kind;
        public string itemId;
        public int currency;
        public int quantity;
        // Loot schema 2: currencies by ID, and rolled upgrades. Older saves leave these empty and use the enum above.
        public string currencyId;
        public int enhancementLevel;
        public List<string> gemIds = new List<string>();
        public List<string> runeIds = new List<string>();
        public string enchantmentId;
        public int enchantmentUses;
    }
}
