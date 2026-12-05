using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventorySaveService
    {
        public const int CurrentSchemaVersion = 5;

        private readonly string savePath;
        private readonly string containerId;

        public InventorySaveService(string savePath, string containerId)
        {
            this.savePath = savePath ?? throw new ArgumentNullException(nameof(savePath));
            this.containerId = string.IsNullOrWhiteSpace(containerId) ? "inventory" : containerId;
        }

        public string SavePath => savePath;

        public InventoryPersistenceResult Save(InventoryContainer container)
        {
            if (container == null)
            {
                return new InventoryPersistenceResult(false, "Inventory container is required.");
            }

            try
            {
                InventorySaveData data = CreateData(container, containerId);
                string json = JsonUtility.ToJson(data, true);
                AtomicJsonFile.WriteAllText(savePath, json);
                return new InventoryPersistenceResult(true, savePath);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not save inventory: {exception.Message}");
            }
        }

        public InventoryPersistenceResult Load(InventoryContainer container, InventoryItemCatalog catalog)
        {
            if (container == null || catalog == null)
            {
                return new InventoryPersistenceResult(false, "Inventory container and item catalog are required.");
            }

            if (!File.Exists(savePath))
            {
                return new InventoryPersistenceResult(false, "No V3 save exists yet.");
            }

            try
            {
                string json = File.ReadAllText(savePath);
                return TryApplyJson(json, container, catalog);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not load inventory: {exception.Message}");
            }
        }

        internal static InventoryItemModifications ModificationsOf(InventorySlotSaveData saved)
        {
            var modifications = new InventoryItemModifications(saved.enhancementLevel, saved.gemIds, saved.runeIds,
                saved.enchantmentId, saved.enchantmentUses);
            return modifications.IsEmpty ? InventoryItemModifications.None : modifications;
        }

        public static InventorySaveData CreateData(InventoryContainer container, string containerId)
        {
            var data = new InventorySaveData
            {
                schemaVersion = CurrentSchemaVersion,
                containerId = containerId,
                capacity = container.Capacity,
                bonusCarryWeight = container.CarryWeightBonus
            };

            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty)
                {
                    continue;
                }

                data.slots.Add(new InventorySlotSaveData
                {
                    slotIndex = i,
                    itemId = slot.Definition.ItemId,
                    quantity = slot.Quantity,
                    durability = slot.Durability,
                    acquiredOrder = slot.AcquiredOrder,
                    instanceId = slot.InstanceId,
                    enhancementLevel = slot.Modifications.EnhancementLevel,
                    gemIds = new List<string>(slot.Modifications.GemIds),
                    runeIds = new List<string>(slot.Modifications.RuneIds),
                    enchantmentId = slot.Modifications.EnchantmentId,
                    enchantmentUses = slot.Modifications.EnchantmentUsesRemaining
                });
            }

            return data;
        }

        public static InventoryPersistenceResult TryApplyJson(
            string json,
            InventoryContainer container,
            InventoryItemCatalog catalog)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new InventoryPersistenceResult(false, "Save data is empty.");
            }

            InventorySaveData data;
            try
            {
                data = JsonUtility.FromJson<InventorySaveData>(json);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Save data is not valid JSON: {exception.Message}");
            }

            if (data == null || data.schemaVersion < 1 || data.schemaVersion > CurrentSchemaVersion)
            {
                return new InventoryPersistenceResult(false, "Save schema is missing or unsupported.");
            }

            // A backpack upgrade saved a bigger bag: its slots are valid up to the saved size.
            int capacity = Math.Max(container.Capacity, data.capacity);
            var snapshots = new List<InventorySlotSnapshot>();
            var usedSlots = new HashSet<int>();
            foreach (InventorySlotSaveData savedSlot in data.slots ?? new List<InventorySlotSaveData>())
            {
                if (savedSlot == null || savedSlot.slotIndex < 0 || savedSlot.slotIndex >= capacity ||
                    !usedSlots.Add(savedSlot.slotIndex))
                {
                    return new InventoryPersistenceResult(false, "Save contains an invalid or duplicate slot.");
                }

                if (!catalog.TryGet(savedSlot.itemId, out InventoryItemDefinition definition))
                {
                    return new InventoryPersistenceResult(false, $"Save references unknown item ID '{savedSlot.itemId}'.");
                }

                if (savedSlot.quantity <= 0 || savedSlot.quantity > definition.StackLimit)
                {
                    return new InventoryPersistenceResult(false, $"Save contains an invalid quantity for '{definition.DisplayName}'.");
                }

                int durability = definition.UsesDurability
                    ? data.schemaVersion == 1 || savedSlot.durability <= 0
                        ? definition.MaxDurability
                        : savedSlot.durability
                    : 0;
                if (durability < 0 || durability > definition.MaxDurability)
                {
                    return new InventoryPersistenceResult(false, $"Save contains invalid durability for '{definition.DisplayName}'.");
                }

                long acquiredOrder = savedSlot.acquiredOrder > 0
                    ? savedSlot.acquiredOrder
                    : savedSlot.slotIndex + 1L;
                snapshots.Add(new InventorySlotSnapshot(
                    savedSlot.slotIndex, definition, savedSlot.quantity, durability, acquiredOrder,
                    data.schemaVersion >= 3 ? savedSlot.instanceId : null,
                    data.schemaVersion >= 4 ? ModificationsOf(savedSlot) : null));
            }

            // Everything checked: grow to the saved size first so every slot has somewhere to go.
            if (capacity > container.Capacity) container.Grow(capacity - container.Capacity);
            container.CarryWeightBonus = Mathf.Max(0f, data.bonusCarryWeight);
            if (!container.TryRestore(snapshots, out string error))
            {
                return new InventoryPersistenceResult(false, error);
            }

            return new InventoryPersistenceResult(true, "Inventory loaded.");
        }

    }
}
