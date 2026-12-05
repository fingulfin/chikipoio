using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName = "Inventory Item Catalog", menuName = "Malbers/Inventory V3/Item Catalog")]
    public sealed class InventoryItemCatalog : ScriptableObject
    {
        [SerializeField] private List<InventoryItemDefinition> items = new List<InventoryItemDefinition>();

        private readonly Dictionary<string, InventoryItemDefinition> byId =
            new Dictionary<string, InventoryItemDefinition>(StringComparer.Ordinal);

        public IReadOnlyList<InventoryItemDefinition> Items => items;

        private void OnEnable()
        {
            RebuildIndex();
        }

        public bool TryGet(string itemId, out InventoryItemDefinition definition)
        {
            if (byId.Count != items.Count)
            {
                RebuildIndex();
            }

            return byId.TryGetValue(itemId ?? string.Empty, out definition);
        }

        public void RebuildIndex()
        {
            byId.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                InventoryItemDefinition item = items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId))
                {
                    continue;
                }

                if (byId.ContainsKey(item.ItemId))
                {
                    Debug.LogError($"[Inventory V3] Duplicate item ID '{item.ItemId}' in catalog '{name}'.", this);
                    continue;
                }

                byId.Add(item.ItemId, item);
            }
        }

#if UNITY_EDITOR
        public void EditorSetItems(IEnumerable<InventoryItemDefinition> definitions)
        {
            items.Clear();
            if (definitions != null)
            {
                items.AddRange(definitions);
            }

            RebuildIndex();
        }
#endif
    }
}
