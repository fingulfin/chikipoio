using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One thing salvage can give back: an item, a quantity range, and a chance (1 = always).</summary>
    [Serializable]
    public sealed class InventorySalvageYield
    {
        public InventoryItemDefinition item;
        [Min(0)] public int minimum = 1;
        [Min(0)] public int maximum = 1;
        [Range(0f, 1f)] public float chance = 1f;

        public InventorySalvageYield() { }

        public InventorySalvageYield(InventoryItemDefinition yieldItem, int min, int max, float probability = 1f)
        {
            item = yieldItem;
            minimum = Mathf.Max(0, min);
            maximum = Mathf.Max(minimum, max);
            chance = Mathf.Clamp01(probability);
        }

        public bool IsGuaranteed => chance >= 1f;
    }

    /// <summary>
    /// What salvaging returns, by rarity. An item's own salvage yields replace its rarity row. Enhanced items return
    /// more, and socketed gems come back; runes and enchantments are destroyed.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Salvage Profile", menuName = "Malbers/Inventory V3/Salvage Profile")]
    public sealed class InventorySalvageProfile : ScriptableObject
    {
        [Serializable]
        public sealed class RarityYields
        {
            public InventoryItemRarity rarity;
            public List<InventorySalvageYield> yields = new List<InventorySalvageYield>();
        }

        [SerializeField] private List<RarityYields> byRarity = new List<RarityYields>();
        [Tooltip("Each enhancement level adds this fraction to every quantity (0.1 = +10% per level, rounded down).")]
        [SerializeField, Min(0f)] private float bonusPerEnhancementLevel = 0.1f;
        [Tooltip("Socketed gems return to the inventory.")]
        [SerializeField] private bool returnGems = true;
        [Tooltip("Salvage All includes items up to and including this rarity.")]
        [SerializeField] private InventoryItemRarity bulkMaximumRarity = InventoryItemRarity.Uncommon;

        public float BonusPerEnhancementLevel => bonusPerEnhancementLevel;
        public bool ReturnGems => returnGems;
        public InventoryItemRarity BulkMaximumRarity => bulkMaximumRarity;

        /// <summary>The item's own yields if it has any, otherwise its rarity's.</summary>
        public IReadOnlyList<InventorySalvageYield> YieldsFor(InventoryItemDefinition item)
        {
            if (item == null) return Array.Empty<InventorySalvageYield>();
            if (item.SalvageYields.Count > 0) return item.SalvageYields;
            RarityYields row = byRarity.FirstOrDefault(value => value != null && value.rarity == item.Rarity);
            return row != null ? row.yields : (IReadOnlyList<InventorySalvageYield>)Array.Empty<InventorySalvageYield>();
        }

        public int Scale(int quantity, int enhancementLevel) =>
            Mathf.FloorToInt(quantity * (1f + Mathf.Max(0, enhancementLevel) * bonusPerEnhancementLevel) + 0.0001f);

#if UNITY_EDITOR
        public void EditorSetData(IEnumerable<RarityYields> rows, float bonusPerLevel = 0.1f, bool gems = true,
            InventoryItemRarity bulkMaximum = InventoryItemRarity.Uncommon)
        {
            byRarity = new List<RarityYields>(rows ?? Enumerable.Empty<RarityYields>());
            bonusPerEnhancementLevel = Mathf.Max(0f, bonusPerLevel);
            returnGems = gems;
            bulkMaximumRarity = bulkMaximum;
        }
#endif
    }
}
