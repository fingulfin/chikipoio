using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class HotbarBindings
    {
        private readonly InventoryItemDefinition[] assignments;
        // Parallel to assignments. A non-empty entry binds that hotbar slot to one exact physical copy; an empty
        // entry is an aggregate binding by item id (stackable consumables/resources). See the hybrid-binding design.
        private readonly string[] instanceIds;

        public HotbarBindings(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Hotbar capacity must be positive.");
            }

            assignments = new InventoryItemDefinition[capacity];
            instanceIds = new string[capacity];
        }

        public event Action Changed;
        public event Action<int, InventoryItemDefinition> Activated;

        public int Capacity => assignments.Length;
        public int ActiveIndex { get; private set; }

        public InventoryItemDefinition GetAssignment(int index)
        {
            return IsValidIndex(index) ? assignments[index] : null;
        }

        /// <summary>The exact physical copy bound to a hotbar slot, or empty for an aggregate (by-item-id) binding.</summary>
        public string GetAssignmentInstanceId(int index)
        {
            return IsValidIndex(index) ? instanceIds[index] ?? string.Empty : string.Empty;
        }

        public int FindAssignment(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return -1;
            }

            for (int i = 0; i < assignments.Length; i++)
            {
                InventoryItemDefinition item = assignments[i];
                if (item != null && string.Equals(item.ItemId, itemId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        public InventoryLoadoutOperationResult Assign(int index, InventoryItemDefinition definition)
        {
            return Assign(index, definition, string.Empty);
        }

        /// <summary>
        /// Assigns an item to a hotbar slot. Pass a non-empty <paramref name="instanceId"/> to bind one exact
        /// physical copy (unique/equippable/durable items); leave it empty for an aggregate binding (stackables).
        /// One instance occupies at most one hotbar slot: assigning it again elsewhere vacates the earlier slot.
        /// </summary>
        public InventoryLoadoutOperationResult Assign(int index, InventoryItemDefinition definition, string instanceId)
        {
            if (!IsValidIndex(index))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Hotbar slot is invalid.");
            }

            if (definition == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.MissingItem, "An item definition is required.");
            }

            if (!definition.CanUseOnHotbar)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NotAllowed,
                    $"'{definition.DisplayName}' cannot be assigned to the hotbar.");
            }

            instanceId = instanceId ?? string.Empty;
            InventoryItemDefinition current = assignments[index];
            bool hasInstance = !string.IsNullOrEmpty(instanceId);
            bool sameInstance = hasInstance && string.Equals(instanceIds[index], instanceId, StringComparison.Ordinal);
            bool sameAggregate = !hasInstance && current != null &&
                string.Equals(current.ItemId, definition.ItemId, StringComparison.Ordinal);
            if (current == definition && (sameInstance || sameAggregate))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NoChange, $"'{definition.DisplayName}' is already assigned.");
            }

            // One exact copy, one hotbar slot.
            if (hasInstance)
            {
                for (int i = 0; i < assignments.Length; i++)
                {
                    if (i != index && string.Equals(instanceIds[i], instanceId, StringComparison.Ordinal))
                    {
                        assignments[i] = null;
                        instanceIds[i] = string.Empty;
                    }
                }
            }

            assignments[index] = definition;
            instanceIds[index] = instanceId;
            Changed?.Invoke();
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, definition, current, string.Empty);
        }

        public InventoryLoadoutOperationResult MoveOrSwap(int sourceIndex, int destinationIndex)
        {
            if (!IsValidIndex(sourceIndex) || !IsValidIndex(destinationIndex))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Hotbar slot is invalid.");
            }

            if (sourceIndex == destinationIndex)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NoChange, "Source and destination are the same slot.");
            }

            InventoryItemDefinition source = assignments[sourceIndex];
            if (source == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.MissingItem, "The source hotbar slot is empty.");
            }

            InventoryItemDefinition replaced = assignments[destinationIndex];
            assignments[destinationIndex] = source;
            assignments[sourceIndex] = replaced;
            string sourceInstance = instanceIds[sourceIndex];
            instanceIds[sourceIndex] = instanceIds[destinationIndex];
            instanceIds[destinationIndex] = sourceInstance;
            if (ActiveIndex == sourceIndex) ActiveIndex = destinationIndex;
            else if (ActiveIndex == destinationIndex) ActiveIndex = sourceIndex;
            Changed?.Invoke();
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, source, replaced, string.Empty);
        }

        public InventoryLoadoutOperationResult Clear(int index)
        {
            if (!IsValidIndex(index))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Hotbar slot is invalid.");
            }

            InventoryItemDefinition current = assignments[index];
            if (current == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NoChange, "The hotbar slot is already empty.");
            }

            assignments[index] = null;
            instanceIds[index] = string.Empty;
            Changed?.Invoke();
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, current, null, string.Empty);
        }

        public InventoryLoadoutOperationResult Activate(int index)
        {
            if (!IsValidIndex(index))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Hotbar slot is invalid.");
            }

            ActiveIndex = index;
            InventoryItemDefinition item = assignments[index];
            Changed?.Invoke();
            Activated?.Invoke(index, item);
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, item, null, string.Empty);
        }

        public bool ClearUnavailable(Func<string, bool> ownsItem)
        {
            if (ownsItem == null)
            {
                throw new ArgumentNullException(nameof(ownsItem));
            }

            bool changed = false;
            for (int i = 0; i < assignments.Length; i++)
            {
                InventoryItemDefinition item = assignments[i];
                if (item != null && !ownsItem(item.ItemId))
                {
                    assignments[i] = null;
                    instanceIds[i] = string.Empty;
                    changed = true;
                }
            }

            if (changed) Changed?.Invoke();
            return changed;
        }

        /// <summary>
        /// Instance-aware pruning. An exact (instanced) binding is cleared when its specific copy is gone even if
        /// another copy of the same item id remains; an aggregate binding falls back to item-id ownership.
        /// </summary>
        public bool ClearUnavailable(Func<string, bool> ownsItem, Func<string, bool> ownsInstance)
        {
            if (ownsItem == null) throw new ArgumentNullException(nameof(ownsItem));
            if (ownsInstance == null) throw new ArgumentNullException(nameof(ownsInstance));

            bool changed = false;
            for (int i = 0; i < assignments.Length; i++)
            {
                InventoryItemDefinition item = assignments[i];
                if (item == null) continue;
                bool available = !string.IsNullOrEmpty(instanceIds[i])
                    ? ownsInstance(instanceIds[i])
                    : ownsItem(item.ItemId);
                if (!available)
                {
                    assignments[i] = null;
                    instanceIds[i] = string.Empty;
                    changed = true;
                }
            }

            if (changed) Changed?.Invoke();
            return changed;
        }

        public bool TryRestore(IEnumerable<HotbarSlotSnapshot> snapshots, int activeIndex, out string error)
        {
            if (!IsValidIndex(activeIndex))
            {
                error = "Loadout contains an invalid active hotbar slot.";
                return false;
            }

            var restored = new InventoryItemDefinition[assignments.Length];
            var restoredInstances = new string[assignments.Length];
            var usedSlots = new HashSet<int>();
            var usedInstances = new HashSet<string>(StringComparer.Ordinal);
            foreach (HotbarSlotSnapshot snapshot in snapshots ?? Array.Empty<HotbarSlotSnapshot>())
            {
                if (!IsValidIndex(snapshot.SlotIndex) || !usedSlots.Add(snapshot.SlotIndex) ||
                    snapshot.Definition == null || !snapshot.Definition.CanUseOnHotbar)
                {
                    error = "Loadout contains an invalid or duplicate hotbar slot.";
                    return false;
                }

                if (!string.IsNullOrEmpty(snapshot.InstanceId) && !usedInstances.Add(snapshot.InstanceId))
                {
                    error = $"Loadout binds instance '{snapshot.InstanceId}' to more than one hotbar slot.";
                    return false;
                }

                restored[snapshot.SlotIndex] = snapshot.Definition;
                restoredInstances[snapshot.SlotIndex] = snapshot.InstanceId;
            }

            Array.Copy(restored, assignments, assignments.Length);
            Array.Copy(restoredInstances, instanceIds, assignments.Length);
            ActiveIndex = activeIndex;
            error = string.Empty;
            Changed?.Invoke();
            return true;
        }

        public IEnumerable<HotbarSlotSnapshot> Capture()
        {
            for (int i = 0; i < assignments.Length; i++)
            {
                if (assignments[i] != null)
                {
                    yield return new HotbarSlotSnapshot(i, assignments[i], instanceIds[i]);
                }
            }
        }

        private bool IsValidIndex(int index)
        {
            return index >= 0 && index < assignments.Length;
        }
    }

    public readonly struct HotbarSlotSnapshot
    {
        public HotbarSlotSnapshot(int slotIndex, InventoryItemDefinition definition, string instanceId = null)
        {
            SlotIndex = slotIndex;
            Definition = definition;
            InstanceId = instanceId ?? string.Empty;
        }

        public int SlotIndex { get; }
        public InventoryItemDefinition Definition { get; }

        /// <summary>Exact physical copy bound to the hotbar slot, or empty for an aggregate binding.</summary>
        public string InstanceId { get; }
    }
}
