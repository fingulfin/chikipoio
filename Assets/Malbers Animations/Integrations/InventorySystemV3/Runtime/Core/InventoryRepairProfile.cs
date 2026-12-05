using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What repairing costs: currency per missing durability point by rarity, plus optional materials per item.</summary>
    [CreateAssetMenu(fileName = "Inventory Repair Profile", menuName = "Malbers/Inventory V3/Repair Profile")]
    public sealed class InventoryRepairProfile : ScriptableObject
    {
        [Serializable]
        public sealed class RarityRate
        {
            public InventoryItemRarity rarity;
            [Min(0f)] public float costPerPoint = 1f;
        }

        [SerializeField] private InventoryCurrencyDefinition currency;
        [InventoryShowIf(nameof(currency))]
        [SerializeField] private List<RarityRate> rates = new List<RarityRate>();
        [Tooltip("Used when a rarity has no rate.")]
        [InventoryShowIf(nameof(currency))]
        [SerializeField, Min(0f)] private float defaultCostPerPoint = 1f;
        [Tooltip("Materials used for each item repaired, whatever its damage.")]
        [SerializeField] private List<InventoryRecipeIngredient> materials = new List<InventoryRecipeIngredient>();

        public InventoryCurrencyDefinition Currency => currency;
        public IReadOnlyList<InventoryRecipeIngredient> Materials => materials;

        public float CostPerPoint(InventoryItemRarity rarity)
        {
            RarityRate rate = rates.FirstOrDefault(value => value != null && value.rarity == rarity);
            return rate != null ? rate.costPerPoint : defaultCostPerPoint;
        }

        /// <summary>Currency to restore <paramref name="points"/> durability, rounded up.</summary>
        public long CostFor(InventoryItemDefinition item, int points) =>
            item == null || points <= 0 || currency == null ? 0 : (long)Math.Ceiling(points * (double)CostPerPoint(item.Rarity) - 0.000001);

#if UNITY_EDITOR
        public void EditorSetData(InventoryCurrencyDefinition cost, IEnumerable<RarityRate> perRarity, float fallback = 1f,
            IEnumerable<InventoryRecipeIngredient> perItemMaterials = null)
        {
            currency = cost;
            rates = new List<RarityRate>(perRarity ?? Enumerable.Empty<RarityRate>());
            defaultCostPerPoint = Mathf.Max(0f, fallback);
            materials = new List<InventoryRecipeIngredient>(perItemMaterials ?? Enumerable.Empty<InventoryRecipeIngredient>());
        }
#endif
    }
}
