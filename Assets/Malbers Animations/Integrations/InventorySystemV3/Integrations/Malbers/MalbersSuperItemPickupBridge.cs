using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Collects a world Super Item into the Inventory V3 bag
    /// instead of equipping it straight onto the character (pickups are always bag-first — see
    /// SUPER_ITEM_INTEGRATION_DESIGN.md §7). The pickup identifies which item it represents by the
    /// Super Item <b>prefab</b> it is authored with, resolves that to the inventory item ID through the
    /// <see cref="MalbersSuperItemCatalog"/>, and adds it to the container. Equipping it back onto the
    /// character (via Super Item) is a separate, later step.
    ///
    /// If a Malbers <see cref="Pickable"/> is present it drives collection through OnPicked (resolving the
    /// collector's inventory); <see cref="Collect"/> can also be called directly by any interaction path.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MalbersSuperItemPickupBridge : MonoBehaviour
    {
        [InventoryShowIf(nameof(inventoryItemIdOverride), InventoryShowWhen.NotSet)]
        [SerializeField] private MalbersSuperItemCatalog catalog;
        [Tooltip("The Super Item prefab this pickup represents. Used to resolve the inventory item ID from the catalog.")]
        [InventoryShowIf(nameof(inventoryItemIdOverride), InventoryShowWhen.NotSet)]
        [SerializeField] private SuperItem superItemPrefab;
        [Tooltip("Inventory item ID to add. Optional — when empty it is resolved from the catalog using the prefab above.")]
        [SerializeField] private string inventoryItemIdOverride;
        [SerializeField, Min(1)] private int quantity = 1;
        [Tooltip("Inventory this pickup is collected into. Auto-resolved from the collector or the scene when empty.")]
        [SerializeField] private InventoryV3Controller targetInventory;
        [SerializeField] private bool destroyOnCollect = true;

        private int lastCollectFrame = -1;

        /// <summary>Stable Inventory V3 item ID represented by this pickup.</summary>
        public string ResolvedItemId => ResolveItemId();

        /// <summary>Quantity still present on this world pickup.</summary>
        public int RemainingQuantity => quantity;

        private void OnEnable()
        {
            Pickable pickable = GetComponent<Pickable>();
            if (pickable != null) pickable.OnPicked.AddListener(HandlePicked);
        }

        private void OnDisable()
        {
            Pickable pickable = GetComponent<Pickable>();
            if (pickable != null) pickable.OnPicked.RemoveListener(HandlePicked);
        }

        private void HandlePicked(GameObject collector) => Collect(ResolveInventory(collector));

        /// <summary>
        /// Adds the represented Super Item to the given (or resolved) inventory. Returns true when the
        /// item was added; on full success the world object is consumed.
        /// </summary>
        public bool Collect(InventoryV3Controller inventory)
        {
            // Pickable and a custom interaction can both fire during the same frame. Commit at most once.
            if (lastCollectFrame == Time.frameCount || quantity <= 0) return false;
            if (inventory == null) inventory = ResolveInventory(null);
            if (inventory == null) return false;

            string itemId = ResolveItemId();
            if (string.IsNullOrWhiteSpace(itemId)) return false;

            lastCollectFrame = Time.frameCount;
            InventoryOperationResult result = inventory.AddItem(itemId, quantity);
            if (!result.Succeeded || result.QuantityChanged <= 0) return false;

            quantity = Mathf.Max(0, quantity - result.QuantityChanged);
            if (quantity == 0)
            {
                if (destroyOnCollect) Destroy(gameObject);
                else enabled = false;
            }

            return true;
        }

        private string ResolveItemId()
        {
            if (!string.IsNullOrWhiteSpace(inventoryItemIdOverride)) return inventoryItemIdOverride;
            if (catalog != null && superItemPrefab != null &&
                catalog.TryGetBySuperItemPrefab(superItemPrefab, out MalbersSuperItemCatalog.Entry entry))
                return entry.inventoryItemId;
            return null;
        }

        private InventoryV3Controller ResolveInventory(GameObject collector)
        {
            if (targetInventory != null) return targetInventory;
            if (collector != null)
            {
                MalbersInventoryPlayerBridge bridge = collector.GetComponentInParent<MalbersInventoryPlayerBridge>();
                if (bridge != null && bridge.Inventory != null) return bridge.Inventory;
                InventoryV3Controller controller = collector.GetComponentInParent<InventoryV3Controller>();
                if (controller != null) return controller;
            }

            return FindAnyObjectByType<InventoryV3Controller>();
        }

#if UNITY_EDITOR
        public void EditorConfigure(MalbersSuperItemCatalog itemCatalog, SuperItem prefab, int amount,
            InventoryV3Controller inventory = null)
        {
            catalog = itemCatalog;
            superItemPrefab = prefab;
            quantity = Mathf.Max(1, amount);
            targetInventory = inventory;
        }
#endif
    }
}
