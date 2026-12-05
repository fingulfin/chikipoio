using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    [System.Serializable]
    public sealed class InventoryWorldPickupEvent : UnityEvent<InventoryItemDefinition, int>
    {
    }

    /// <summary>A dropped item's saved state: what it is and where it lies.</summary>
    [Serializable]
    public sealed class InventoryDroppedItemSaveData
    {
        public InventorySlotSaveData item = new InventorySlotSaveData();
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        /// <summary>Order the item was dropped in; the oldest go first when a scene holds too many.</summary>
        public long droppedOrder;
        /// <summary>Dropped as loot, so it keeps its rarity beacon after a reload.</summary>
        public bool loot;
    }

    [Serializable]
    internal sealed class InventoryPickupSaveData
    {
        public bool collected;
        public int quantity;
    }

    [DisallowMultipleComponent]
    public sealed class InventoryWorldItem : MonoBehaviour, IInventoryWorldState
    {
        public const string DroppedKind = "dropped-item";

        [Tooltip("Unique in its scene. Generated automatically; the scene remembers whether this pickup was collected.")]
        [SerializeField] private string persistentId;
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;
        [SerializeField, Min(0)] private int durability;
        [SerializeField, Min(0)] private long acquiredOrder;
        [SerializeField] private string instanceId;
        [SerializeField] private InventoryV3Controller targetInventory;
        [SerializeField] private bool destroyWhenEmpty = true;
        [Tooltip("Optional: the copy picked up here comes with this enchantment (a Cyclone Sword lying in the world), instead of the item's own starting enchantment. Only for items that can be enchanted with it.")]
        [SerializeField] private InventoryEnchantmentDefinition enchantment;
        [SerializeField] private InventoryWorldPickupEvent onPickedUp = new InventoryWorldPickupEvent();

        // Guards against the same world item being collected twice in one frame (e.g. two overlapping interaction
        // callbacks) before the deferred Destroy has removed the object.
        private bool pickingUp;

        // Created at runtime (dropped by the player or spawned) rather than placed in the scene.
        private bool dropped;
        private long droppedOrder;
        private bool loot;
        private static long nextDroppedOrder;

        public InventoryItemDefinition Item => item;
        public int Quantity => quantity;
        public int Durability => durability;
        public long AcquiredOrder => acquiredOrder;
        public string InstanceId => instanceId;
        /// <summary>True for an item created at runtime; its scene saves it, up to a limit per scene.</summary>
        public bool IsDropped => dropped;
        public long DroppedOrder => droppedOrder;

        /// <summary>Modifications of the dropped instance, restored when it is picked up again.</summary>
        public InventoryItemModifications Modifications => modifications;
        [System.NonSerialized] private InventoryItemModifications modifications = InventoryItemModifications.None;

        public void SetModifications(InventoryItemModifications value) => modifications = InventoryItemModifications.OrNone(value);

        /// <summary>The enchantment a brand-new copy picked up here comes with, or null.</summary>
        public InventoryEnchantmentDefinition Enchantment => enchantment;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => nextDroppedOrder = 0;

        private void OnEnable()
        {
            InventoryWorldItemRegistry.Register(this);
            InventoryWorldStateRegistry.Register(this);
            if (loot && !InventoryLootBurst.IsFlying(this)) InventoryLootBeacon.Track(this, false);
        }

        private void OnDisable()
        {
            InventoryWorldStateRegistry.Unregister(this);
            InventoryWorldItemRegistry.Unregister(this);
            InventoryLootBeacon.Untrack(this);
        }

        /// <summary>True when this was dropped as loot (it shows a rarity beacon).</summary>
        public bool IsLoot => loot;

        /// <summary>Marks this as loot. <paramref name="landed"/> shows its beacon now; <paramref name="playSound"/> plays the Legendary sound.</summary>
        public void MarkLoot(bool landed, bool playSound = true)
        {
            loot = true;
            StateChanged?.Invoke();
            if (landed && isActiveAndEnabled) InventoryLootBeacon.Track(this, playSound);
        }

        public void Initialize(
            InventoryItemDefinition definition,
            int amount,
            int currentDurability = 0,
            string stableInstanceId = null,
            InventoryV3Controller inventory = null,
            long stableAcquiredOrder = 0)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
            durability = definition != null && definition.UsesDurability
                ? Mathf.Clamp(currentDurability > 0 ? currentDurability : definition.MaxDurability, 0, definition.MaxDurability)
                : 0;
            instanceId = stableInstanceId ?? string.Empty;
            acquiredOrder = System.Math.Max(0, stableAcquiredOrder);
            // Assign the receiving inventory for spawned/dropped pickups so the item can be
            // collected again through the interaction path (which routes to PickUp()).
            if (inventory != null) targetInventory = inventory;
            // Initialize is only used for items created at runtime: they are saved as dropped items.
            dropped = true;
            droppedOrder = ++nextDroppedOrder;
            if (string.IsNullOrWhiteSpace(persistentId) || !persistentId.StartsWith("drop-", StringComparison.Ordinal))
                persistentId = "drop-" + InventoryPersistentIds.New();
        }

        public InventoryOperationResult PickUp()
        {
            // A pickup in a scene without the inventory (for example next to a bootstrap scene) finds the player's.
            return PickUpInto(targetInventory != null ? targetInventory : InventoryV3Controller.Player);
        }

        public InventoryOperationResult PickUpInto(InventoryV3Controller inventory)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.WorldPickup);
            if (inventory == null || item == null || quantity <= 0)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.MissingItem, "World item or target inventory is missing.");
            }

            if (pickingUp)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.NoChange, "This item is already being collected.");
            }

            pickingUp = true;
            try
            {
                // A non-stackable item is one physical instance with stored durability and identity: re-pick it
                // exactly so a dropped-and-collected unique item is not silently repaired or given a new identity.
                // A scene-authored pickup that never had an id acquires one now while keeping its authored durability.
                InventoryOperationResult result;
                if (!item.Stackable)
                {
                    if (string.IsNullOrEmpty(instanceId))
                    {
                        instanceId = System.Guid.NewGuid().ToString("N");
                        // A brand-new copy, so it comes with the item's starting enchantment.
                        if (modifications.IsEmpty)
                            modifications = enchantment != null && enchantment.Accepts(item) && !string.IsNullOrEmpty(enchantment.EnchantmentId)
                                ? InventoryItemModifications.None.WithEnchantment(enchantment.EnchantmentId, enchantment.MaxUses)
                                : item.StartingModifications;
                    }

                    result = inventory.AddExistingItem(new InventoryItemState(
                        item, quantity, durability, acquiredOrder, instanceId, modifications));
                }
                else
                {
                    result = inventory.AddItem(item, quantity);
                }

                if (result.Succeeded)
                {
                    quantity -= result.QuantityChanged;
                    StateChanged?.Invoke();
                    InventoryWorldEffects.PickedUp(item, transform.position);
                    onPickedUp.Invoke(item, result.QuantityChanged);
                    if (quantity <= 0 && destroyWhenEmpty)
                    {
                        Destroy(gameObject);
                    }
                }

                return result;
            }
            finally
            {
                pickingUp = false;
            }
        }

        // ─── Saved with its scene by the persistence coordinator ────────────────────────────────────────────────

        public event Action StateChanged;
        public string PersistentId => string.IsNullOrWhiteSpace(persistentId) ? InventoryPersistentIds.FromHierarchy(this) : persistentId;
        public string StateKind => dropped ? DroppedKind : "pickup";
        public Scene StateScene => gameObject.scene;
        // A dropped item that was picked up is gone: its record is removed rather than kept.
        public bool IsPersistent => item != null && (!dropped || quantity > 0);

        string IInventoryWorldState.CaptureState()
        {
            if (!dropped) return JsonUtility.ToJson(new InventoryPickupSaveData { collected = quantity <= 0, quantity = quantity });
            return JsonUtility.ToJson(new InventoryDroppedItemSaveData
            {
                item = new InventorySlotSaveData
                {
                    itemId = item.ItemId,
                    quantity = quantity,
                    durability = durability,
                    acquiredOrder = acquiredOrder,
                    instanceId = instanceId,
                    enhancementLevel = modifications.EnhancementLevel,
                    gemIds = new List<string>(modifications.GemIds),
                    runeIds = new List<string>(modifications.RuneIds),
                    enchantmentId = modifications.EnchantmentId,
                    enchantmentUses = modifications.EnchantmentUsesRemaining
                },
                position = transform.position,
                rotation = transform.rotation,
                droppedOrder = droppedOrder,
                loot = loot
            });
        }

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            error = null;
            // A dropped item is recreated from its record (SpawnDropped), so it is already in its saved state.
            if (dropped) return true;
            InventoryPickupSaveData saved;
            try { saved = JsonUtility.FromJson<InventoryPickupSaveData>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            if (saved == null) { error = $"Pickup '{PersistentId}' state is missing."; return false; }
            if (saved.collected || saved.quantity <= 0)
            {
                quantity = 0;
                if (destroyWhenEmpty) Destroy(gameObject);
                else gameObject.SetActive(false);
                return true;
            }

            quantity = Mathf.Max(1, saved.quantity);
            return true;
        }

        /// <summary>Recreates a saved dropped item in its scene. Null when its item no longer exists.</summary>
        public static InventoryWorldItem SpawnDropped(string id, InventoryDroppedItemSaveData saved, InventoryItemCatalog catalog, Scene scene)
        {
            if (saved?.item == null || catalog == null || !catalog.TryGet(saved.item.itemId, out InventoryItemDefinition definition)) return null;
            InventoryWorldItem worldItem = InventoryWorldDropService.CreateWorldItem(definition, saved.position, saved.rotation);
            if (worldItem == null) return null;
            if (scene.IsValid() && scene.isLoaded && worldItem.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(worldItem.gameObject, scene);
            worldItem.Initialize(definition, saved.item.quantity, saved.item.durability, saved.item.instanceId, null, saved.item.acquiredOrder);
            worldItem.SetModifications(InventorySaveService.ModificationsOf(saved.item));
            worldItem.persistentId = id;
            worldItem.droppedOrder = saved.droppedOrder;
            if (saved.loot) worldItem.MarkLoot(true, false);
            nextDroppedOrder = Math.Max(nextDroppedOrder, saved.droppedOrder);
            return worldItem;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Prefab assets get no ID, or every placed copy would share it; each placed copy gets its own.
            if (string.IsNullOrWhiteSpace(persistentId) && InventoryPersistentIds.CanAssignInEditor(this))
                persistentId = InventoryPersistentIds.New();
        }

        public string EditorPersistentId => persistentId;
        public void EditorSetPersistentId(string id) => persistentId = id;

        public void EditorConfigure(InventoryItemDefinition definition, int amount, InventoryV3Controller inventory)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
            durability = definition != null ? definition.MaxDurability : 0;
            targetInventory = inventory;
        }
#endif
    }
}
