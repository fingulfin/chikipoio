using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryContainer
    {
        private InventorySlotState[] slots;
        private readonly InventoryCapacityRules capacityRules;
        private long nextAcquiredOrder;
        private bool slotRearrangementLocked;

        public InventoryContainer(int capacity)
            : this(new InventoryCapacityRules(capacity))
        {
        }

        public InventoryContainer(InventoryCapacityRules rules)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            capacityRules = rules;
            slots = new InventorySlotState[rules.GlobalCapacity];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new InventorySlotState();
            }
        }

        public event Action Changed;
        public event Action<int> SlotChanged;

        public int Capacity => slots.Length;
        public IReadOnlyList<InventorySlotState> Slots => slots;
        public int OccupiedSlotCount => slots.Count(slot => !slot.IsEmpty);
        public bool SlotRearrangementLocked => slotRearrangementLocked;

        public void SetSlotRearrangementLocked(bool locked)
        {
            slotRearrangementLocked = locked;
        }

        public InventorySlotState GetSlot(int index)
        {
            return IsValidIndex(index) ? slots[index] : null;
        }

        public int GetTotalQuantity(string itemId)
        {
            return GetTotalQuantity(itemId, null);
        }

        /// <summary>
        /// Counts an item while skipping physical instances the caller has reserved (for example equipped
        /// instances, which stay in the container while bound to the loadout). Stackables have no instance ID
        /// and are never reserved.
        /// </summary>
        public int GetTotalQuantity(string itemId, Predicate<string> isInstanceReserved)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                InventorySlotState slot = slots[i];
                if (!slot.IsEmpty && string.Equals(slot.Definition.ItemId, itemId, StringComparison.Ordinal) &&
                    !IsReserved(slot, isInstanceReserved))
                {
                    total += slot.Quantity;
                }
            }

            return total;
        }

        private static bool IsReserved(InventorySlotState slot, Predicate<string> isInstanceReserved)
        {
            return isInstanceReserved != null && !string.IsNullOrEmpty(slot.InstanceId) &&
                   isInstanceReserved(slot.InstanceId);
        }

        public int FindFirst(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return -1;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty && string.Equals(slots[i].Definition.ItemId, itemId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Index of the slot holding the exact physical instance, or -1. Empty ids never match.</summary>
        public int FindByInstanceId(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId))
            {
                return -1;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty && string.Equals(slots[i].InstanceId, instanceId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        public bool ContainsInstance(string instanceId) => FindByInstanceId(instanceId) >= 0;

        public bool TryGetByInstanceId(string instanceId, out int slotIndex, out InventorySlotState slot)
        {
            slotIndex = FindByInstanceId(instanceId);
            slot = slotIndex >= 0 ? slots[slotIndex] : null;
            return slotIndex >= 0;
        }

        public int GetAddableQuantity(InventoryItemDefinition definition) => WeightAllowance(definition, GetAddableQuantityBySpace(definition));

        private int GetAddableQuantityBySpace(InventoryItemDefinition definition)
        {
            if (definition == null)
            {
                return 0;
            }

            int capacity = 0;
            int remainingCategorySlots = GetRemainingCategorySlots(definition);
            for (int i = 0; i < slots.Length; i++)
            {
                InventorySlotState slot = slots[i];
                if (slot.IsEmpty)
                {
                    if (remainingCategorySlots > 0)
                    {
                        capacity += definition.StackLimit;
                        remainingCategorySlots--;
                    }
                }
                else if (definition.Stackable && IsSameItem(slot.Definition, definition))
                {
                    capacity += Math.Max(0, definition.StackLimit - slot.Quantity);
                }
            }

            return capacity;
        }

        public InventoryOperationResult Add(InventoryItemDefinition definition, int quantity)
        {
            if (definition == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item definition is required.");
            }

            if (quantity <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Quantity must be positive.");
            }

            int requested = quantity;
            quantity = WeightAllowance(definition, quantity);
            if (quantity <= 0) return TooHeavy(definition);

            int remaining = quantity;
            var touched = new HashSet<int>();
            int remainingCategorySlots = GetRemainingCategorySlots(definition);

            if (definition.Stackable)
            {
                for (int i = 0; i < slots.Length && remaining > 0; i++)
                {
                    InventorySlotState slot = slots[i];
                    if (slot.IsEmpty || !IsSameItem(slot.Definition, definition) || slot.Quantity >= definition.StackLimit)
                    {
                        continue;
                    }

                    int moved = Math.Min(remaining, definition.StackLimit - slot.Quantity);
                    slot.Quantity += moved;
                    remaining -= moved;
                    touched.Add(i);
                }
            }

            for (int i = 0; i < slots.Length && remaining > 0; i++)
            {
                if (!slots[i].IsEmpty || remainingCategorySlots <= 0)
                {
                    continue;
                }

                int moved = Math.Min(remaining, definition.StackLimit);
                slots[i].Definition = definition;
                slots[i].Quantity = moved;
                slots[i].Durability = definition.MaxDurability;
                slots[i].AcquiredOrder = ++nextAcquiredOrder;
                slots[i].InstanceId = definition.Stackable ? string.Empty : Guid.NewGuid().ToString("N");
                slots[i].Modifications = definition.StartingModifications;
                remaining -= moved;
                remainingCategorySlots--;
                touched.Add(i);
            }

            int added = quantity - remaining;
            if (added == 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "No inventory space is available.");
            }

            Notify(touched);
            int leftOver = requested - added;
            return new InventoryOperationResult(
                leftOver == 0 ? InventoryOperationCode.Success : InventoryOperationCode.Partial,
                added,
                leftOver == 0 ? string.Empty
                    : added < quantity ? $"Added {added}; {leftOver} did not fit."
                    : $"Added {added}; {leftOver} would be too heavy to carry.");
        }

        /// <summary>The weight of everything in this container, in kilograms.</summary>
        public float TotalWeight
        {
            get
            {
                float total = 0f;
                foreach (InventorySlotState slot in slots)
                    if (!slot.IsEmpty) total += slot.Definition.Weight * slot.Quantity;
                return total;
            }
        }

        /// <summary>How many of <paramref name="requested"/> can be added without going over the carry limit.</summary>
        public int WeightAllowance(InventoryItemDefinition definition, int requested)
        {
            if (definition == null || requested <= 0 || !capacityRules.BlocksOverWeight || definition.Weight <= 0f) return Math.Max(0, requested);
            float free = MaxCarryWeight - TotalWeight;
            int units = (int)Math.Floor((free + 0.0001f) / definition.Weight);
            return Math.Max(0, Math.Min(requested, units));
        }

        /// <summary>True when going from <paramref name="before"/> to <paramref name="after"/> kilograms breaks the carry limit.</summary>
        public bool ExceedsWeightLimit(float after, float before) =>
            capacityRules.BlocksOverWeight && after > MaxCarryWeight + 0.0001f && after > before + 0.0001f;

        private InventoryOperationResult TooHeavy(InventoryItemDefinition definition)
        {
            float free = Math.Max(0f, MaxCarryWeight - TotalWeight);
            return InventoryOperationResult.Failure(InventoryOperationCode.TooHeavy,
                InventoryLocalization.Format("inventory-v3.weight.too-heavy", "Too heavy: {0} weighs {1:0.#} kg and you can carry {2:0.#} kg more.",
                    definition.DisplayName, definition.Weight, free));
        }

        /// <summary>
        /// Inserts an <b>existing</b> item, preserving its identity, durability and acquisition order — unlike
        /// <see cref="Add"/>, which mints a new instance and full durability. Used by storage transfer and world
        /// re-pickup. A non-stackable instance is rejected if its <see cref="InventoryItemState.InstanceId"/> is
        /// already present in this container (no duplication, no replacement). Stackable state merges/fills as usual.
        /// </summary>
        public InventoryOperationResult TryInsertExisting(InventoryItemState state, out int slotIndex)
        {
            slotIndex = -1;
            InventoryItemDefinition definition = state.Definition;
            if (definition == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item definition is required.");
            }

            if (state.Quantity <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Quantity must be positive.");
            }

            bool nonStackable = !definition.Stackable;
            if (nonStackable)
            {
                if (state.Quantity != 1)
                {
                    return InventoryOperationResult.Failure(
                        InventoryOperationCode.InvalidQuantity, "A non-stackable item must carry a quantity of one.");
                }

                if (string.IsNullOrEmpty(state.InstanceId))
                {
                    return InventoryOperationResult.Failure(
                        InventoryOperationCode.MissingItem, "A non-stackable item must carry a stable instance id.");
                }

                if (ContainsInstance(state.InstanceId))
                {
                    return InventoryOperationResult.Failure(
                        InventoryOperationCode.NoChange, "That exact item instance is already present in this container.");
                }
            }

            int durability = definition.UsesDurability
                ? Math.Max(0, Math.Min(definition.MaxDurability, state.Durability))
                : 0;

            int allowed = WeightAllowance(definition, state.Quantity);
            if (allowed <= 0) return TooHeavy(definition);

            // Stackable state can top up existing matching stacks first.
            int remaining = allowed;
            var touched = new HashSet<int>();
            if (definition.Stackable)
            {
                for (int i = 0; i < slots.Length && remaining > 0; i++)
                {
                    InventorySlotState slot = slots[i];
                    if (slot.IsEmpty || !IsSameItem(slot.Definition, definition) || slot.Quantity >= definition.StackLimit)
                    {
                        continue;
                    }

                    int moved = Math.Min(remaining, definition.StackLimit - slot.Quantity);
                    slot.Quantity += moved;
                    remaining -= moved;
                    touched.Add(i);
                }
            }

            int remainingCategorySlots = GetRemainingCategorySlots(definition);
            for (int i = 0; i < slots.Length && remaining > 0; i++)
            {
                if (!slots[i].IsEmpty || remainingCategorySlots <= 0)
                {
                    continue;
                }

                int moved = Math.Min(remaining, definition.StackLimit);
                slots[i].Definition = definition;
                slots[i].Quantity = moved;
                slots[i].Durability = durability;
                // Preserve the original acquisition order where supplied, so provenance/sorting survive a transfer.
                slots[i].AcquiredOrder = state.AcquiredOrder > 0 ? state.AcquiredOrder : ++nextAcquiredOrder;
                slots[i].InstanceId = nonStackable ? state.InstanceId : string.Empty;
                slots[i].Modifications = nonStackable ? state.Modifications : InventoryItemModifications.None;
                if (slots[i].AcquiredOrder > nextAcquiredOrder)
                {
                    nextAcquiredOrder = slots[i].AcquiredOrder;
                }

                remaining -= moved;
                remainingCategorySlots--;
                if (slotIndex < 0)
                {
                    slotIndex = i;
                }

                touched.Add(i);
            }

            int inserted = state.Quantity - remaining;
            if (inserted == 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "No inventory space is available.");
            }

            Notify(touched);
            return new InventoryOperationResult(
                remaining == 0 ? InventoryOperationCode.Success : InventoryOperationCode.Partial,
                inserted,
                remaining == 0 ? string.Empty : $"Inserted {inserted}; {remaining} did not fit.");
        }

        /// <summary>Removes the exact physical instance (a non-stackable slot) if present. Safe rollback target: it can
        /// never remove a different same-type copy the way removal by item id could.</summary>
        public InventoryOperationResult RemoveInstance(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Instance id is required.");
            }

            int index = FindByInstanceId(instanceId);
            if (index < 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "That item instance is not present.");
            }

            int removed = slots[index].Quantity;
            slots[index].Clear();
            Notify(index);
            return InventoryOperationResult.Success(removed);
        }

        /// <summary>
        /// Replaces the modifications of one non-stackable instance. Its identity, durability, and slot are unchanged.
        /// Services call this on a working copy and commit the whole operation atomically.
        /// </summary>
        public InventoryOperationResult SetModifications(string instanceId, InventoryItemModifications modifications)
        {
            int index = FindByInstanceId(instanceId);
            if (index < 0) return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "That item instance is not present.");
            InventorySlotState slot = slots[index];
            if (slot.Definition.Stackable)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Stackable items cannot be modified.");
            slot.Modifications = InventoryItemModifications.OrNone(modifications);
            Notify(index);
            return InventoryOperationResult.Success(1);
        }

        /// <summary>Sets one instance's durability (clamped to its maximum). Used by repair.</summary>
        public InventoryOperationResult SetDurability(string instanceId, int durability)
        {
            int index = FindByInstanceId(instanceId);
            if (index < 0) return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "That item instance is not present.");
            InventorySlotState slot = slots[index];
            if (!slot.Definition.UsesDurability)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "That item has no durability.");
            slot.Durability = Math.Max(0, Math.Min(slot.Definition.MaxDurability, durability));
            Notify(index);
            return InventoryOperationResult.Success(1);
        }

        public InventoryOperationResult RemoveAt(int slotIndex, int quantity)
        {
            if (!IsValidIndex(slotIndex))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Slot index is outside the inventory.");
            }

            if (quantity <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Quantity must be positive.");
            }

            InventorySlotState slot = slots[slotIndex];
            if (slot.IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The slot is empty.");
            }

            int removed = Math.Min(quantity, slot.Quantity);
            slot.Quantity -= removed;
            if (slot.Quantity <= 0)
            {
                slot.Clear();
            }

            Notify(slotIndex);
            return InventoryOperationResult.Success(removed);
        }

        public InventoryOperationResult Remove(string itemId, int quantity)
        {
            return Remove(itemId, quantity, null);
        }

        /// <summary>
        /// All-or-nothing removal that never touches instances reserved by <paramref name="isInstanceReserved"/>.
        /// Passing null keeps the original behaviour (highest slot index first, any instance).
        /// </summary>
        public InventoryOperationResult Remove(string itemId, int quantity, Predicate<string> isInstanceReserved)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item ID is required.");
            }

            if (quantity <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Quantity must be positive.");
            }

            int available = GetTotalQuantity(itemId, isInstanceReserved);
            if (available < quantity)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.MissingItem, $"Only {available} of the requested {quantity} items are available.");
            }

            int remaining = quantity;
            var touched = new HashSet<int>();
            for (int i = slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                InventorySlotState slot = slots[i];
                if (slot.IsEmpty || !string.Equals(slot.Definition.ItemId, itemId, StringComparison.Ordinal) ||
                    IsReserved(slot, isInstanceReserved))
                {
                    continue;
                }

                int removed = Math.Min(remaining, slot.Quantity);
                slot.Quantity -= removed;
                remaining -= removed;
                if (slot.Quantity <= 0)
                {
                    slot.Clear();
                }

                touched.Add(i);
            }

            Notify(touched);
            return InventoryOperationResult.Success(quantity);
        }

        public InventoryOperationResult Remove(InventoryItemDefinition definition, int quantity) => definition == null
            ? InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item definition is required.")
            : Remove(definition.ItemId, quantity);

        public InventoryOperationResult RemoveByDisplayName(string displayName, int quantity)
        {
            if (string.IsNullOrWhiteSpace(displayName))
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item display name is required.");

            string[] matchingIds = slots.Where(slot => !slot.IsEmpty &&
                    string.Equals(slot.Definition.DisplayName, displayName, StringComparison.OrdinalIgnoreCase))
                .Select(slot => slot.Definition.ItemId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (matchingIds.Length == 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, $"No item named '{displayName}' is available.");
            if (matchingIds.Length > 1)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange,
                    $"Display name '{displayName}' is ambiguous; remove by stable item ID instead.");
            return Remove(matchingIds[0], quantity);
        }

        public InventoryOperationResult Move(int sourceIndex, int destinationIndex, int quantity = 0)
        {
            if (slotRearrangementLocked)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Slot rearrangement is locked.");

            if (!IsValidIndex(sourceIndex) || !IsValidIndex(destinationIndex))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Source or destination slot is invalid.");
            }

            if (sourceIndex == destinationIndex)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Source and destination are the same slot.");
            }

            InventorySlotState source = slots[sourceIndex];
            InventorySlotState destination = slots[destinationIndex];
            if (source.IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The source slot is empty.");
            }

            int requested = quantity <= 0 ? source.Quantity : Math.Min(quantity, source.Quantity);
            if (requested <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Quantity must be positive.");
            }

            if (destination.IsEmpty)
            {
                int moved = Math.Min(requested, source.Definition.StackLimit);
                destination.Definition = source.Definition;
                destination.Quantity = moved;
                destination.Durability = source.Durability;
                destination.AcquiredOrder = source.AcquiredOrder;
                destination.InstanceId = source.InstanceId;
                destination.Modifications = source.Modifications;
                source.Quantity -= moved;
                if (source.Quantity <= 0)
                {
                    source.Clear();
                }

                Notify(sourceIndex, destinationIndex);
                return InventoryOperationResult.Success(moved);
            }

            if (IsSameItem(source.Definition, destination.Definition) && source.Definition.Stackable)
            {
                int available = destination.Definition.StackLimit - destination.Quantity;
                if (available <= 0)
                {
                    return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "The destination stack is full.");
                }

                int moved = Math.Min(requested, available);
                destination.Quantity += moved;
                source.Quantity -= moved;
                if (source.Quantity <= 0)
                {
                    source.Clear();
                }

                Notify(sourceIndex, destinationIndex);
                return new InventoryOperationResult(
                    moved == requested ? InventoryOperationCode.Success : InventoryOperationCode.Partial,
                    moved,
                    moved == requested ? string.Empty : "Only part of the stack could be moved.");
            }

            if (requested != source.Quantity)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.NoChange,
                    "A partial stack cannot be swapped with a different item.");
            }

            InventoryItemDefinition sourceDefinition = source.Definition;
            int sourceQuantity = source.Quantity;
            int sourceDurability = source.Durability;
            long sourceAcquiredOrder = source.AcquiredOrder;
            string sourceInstanceId = source.InstanceId;
            InventoryItemModifications sourceModifications = source.Modifications;
            source.Definition = destination.Definition;
            source.Quantity = destination.Quantity;
            source.Durability = destination.Durability;
            source.AcquiredOrder = destination.AcquiredOrder;
            source.InstanceId = destination.InstanceId;
            source.Modifications = destination.Modifications;
            destination.Definition = sourceDefinition;
            destination.Quantity = sourceQuantity;
            destination.Durability = sourceDurability;
            destination.AcquiredOrder = sourceAcquiredOrder;
            destination.InstanceId = sourceInstanceId;
            destination.Modifications = sourceModifications;
            Notify(sourceIndex, destinationIndex);
            return InventoryOperationResult.Success(sourceQuantity);
        }

        public InventoryOperationResult SplitStack(int sourceIndex, int destinationIndex, int quantity)
        {
            if (!IsValidIndex(sourceIndex) || !IsValidIndex(destinationIndex))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Source or destination slot is invalid.");
            }

            InventorySlotState source = slots[sourceIndex];
            if (source.IsEmpty || !source.Definition.Stackable)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Only stackable items can be split.");
            }

            if (!slots[destinationIndex].IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The split destination must be empty.");
            }

            if (quantity <= 0 || quantity >= source.Quantity)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.InvalidQuantity, "Split quantity must be smaller than the source stack.");
            }

            return Move(sourceIndex, destinationIndex, quantity);
        }

        /// <summary>Scales the carry limit (1 is normal), for example while the player is Overburdened.</summary>
        public float CarryWeightScale { get; set; } = 1f;

        /// <summary>Extra kilograms on top of the profile's carry limit (a backpack upgrade). Ignored when there is no limit.</summary>
        public float CarryWeightBonus { get; set; }

        /// <summary>The carry limit, with <see cref="CarryWeightBonus"/> and after <see cref="CarryWeightScale"/>; zero means none.</summary>
        public float MaxCarryWeight => capacityRules.MaxCarryWeight > 0f
            ? (capacityRules.MaxCarryWeight + Math.Max(0f, CarryWeightBonus)) * Math.Max(0f, CarryWeightScale)
            : 0f;

        /// <summary>Slots beyond the rules' capacity (a backpack upgrade).</summary>
        public int ExtraSlots => slots.Length - capacityRules.GlobalCapacity;

        /// <summary>
        /// Adds empty slots at the end (a bigger backpack). Every item keeps its place. Returns the new capacity.
        /// </summary>
        public int Grow(int extraSlots)
        {
            if (extraSlots <= 0) return slots.Length;
            int before = slots.Length;
            var grown = new InventorySlotState[before + extraSlots];
            Array.Copy(slots, grown, before);
            for (int i = before; i < grown.Length; i++) grown[i] = new InventorySlotState();
            slots = grown;
            Notify(Enumerable.Range(before, extraSlots));
            return slots.Length;
        }

        public InventoryOperationResult ChangeDurabilityAt(int slotIndex, int delta)
        {
            if (!IsValidIndex(slotIndex) || slots[slotIndex].IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "A populated slot is required.");
            }

            InventorySlotState slot = slots[slotIndex];
            if (!slot.Definition.UsesDurability || delta == 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The item has no durability change.");
            }

            int previous = slot.Durability;
            slot.Durability = Math.Max(0, Math.Min(slot.Definition.MaxDurability, slot.Durability + delta));
            if (slot.Durability == previous)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Durability is already at its limit.");
            }

            Notify(slotIndex);
            return InventoryOperationResult.Success(Math.Abs(slot.Durability - previous));
        }

        public void Sort()
        {
            Sort(InventorySortMode.CategoryThenName);
        }

        public void Sort(InventorySortMode mode)
        {
            if (slotRearrangementLocked || mode == InventorySortMode.Manual) return;

            List<InventorySlotState> ordered = OrderPopulated(slots.Where(slot => !slot.IsEmpty), mode)
                .Select(CloneState)
                .ToList();

            for (int i = 0; i < slots.Length; i++)
            {
                if (i < ordered.Count)
                {
                    CopyState(ordered[i], slots[i]);
                }
                else
                {
                    slots[i].Clear();
                }
            }

            Notify(Enumerable.Range(0, slots.Length));
        }

        /// <summary>
        /// Sorts only slots matching a definition predicate. Non-matching slots remain in
        /// their exact positions, which allows category tabs to behave independently while
        /// retaining one authoritative inventory container.
        /// </summary>
        public void SortWhere(InventorySortMode mode, Func<InventoryItemDefinition, bool> include)
        {
            if (slotRearrangementLocked || mode == InventorySortMode.Manual) return;

            if (include == null)
            {
                Sort(mode);
                return;
            }

            int[] indices = Enumerable.Range(0, slots.Length)
                .Where(i => !slots[i].IsEmpty && include(slots[i].Definition))
                .ToArray();
            List<InventorySlotState> ordered = OrderPopulated(indices.Select(i => slots[i]), mode)
                .Select(CloneState)
                .ToList();

            for (int i = 0; i < indices.Length; i++)
            {
                CopyState(ordered[i], slots[indices[i]]);
            }

            Notify(indices);
        }

        /// <summary>
        /// Like <see cref="SortWhere"/> but also COMPACTS: the matching items are packed into the lowest
        /// matching-or-empty slots (no gaps) and the trailing slots in that set are cleared. Non-matching occupied
        /// slots keep their positions. Used by the on-demand Sort dropdown, which is the only action that compacts
        /// while normal moves preserve gaps.
        /// </summary>
        public void SortWhereCompact(InventorySortMode mode, Func<InventoryItemDefinition, bool> include)
        {
            if (slotRearrangementLocked || mode == InventorySortMode.Manual) return;

            if (include == null)
            {
                Sort(mode);
                return;
            }

            // Target slots this category may occupy: its own items plus every empty slot, in natural order.
            int[] targets = Enumerable.Range(0, slots.Length)
                .Where(i => slots[i].IsEmpty || include(slots[i].Definition))
                .ToArray();
            List<InventorySlotState> ordered = OrderPopulated(
                    slots.Where(slot => !slot.IsEmpty && include(slot.Definition)), mode)
                .Select(CloneState)
                .ToList();

            for (int i = 0; i < targets.Length; i++)
            {
                if (i < ordered.Count) CopyState(ordered[i], slots[targets[i]]);
                else slots[targets[i]].Clear();
            }

            Notify(targets);
        }

        private static IEnumerable<InventorySlotState> OrderPopulated(
            IEnumerable<InventorySlotState> populated,
            InventorySortMode mode)
        {
            IEnumerable<InventorySlotState> sorted;
            switch (mode)
            {
                case InventorySortMode.NameAscending:
                    sorted = populated.OrderBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.NameDescending:
                    sorted = populated.OrderByDescending(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.ItemType:
                    sorted = populated.OrderBy(slot => slot.Definition.Category)
                        .ThenBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.RarityDescending:
                    sorted = populated.OrderByDescending(slot => slot.Definition.Rarity)
                        .ThenBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.QuantityDescending:
                    sorted = populated.OrderByDescending(slot => slot.Quantity)
                        .ThenBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.WeightDescending:
                    sorted = populated.OrderByDescending(slot => slot.Definition.Weight * slot.Quantity)
                        .ThenBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase);
                    break;
                case InventorySortMode.NewestFirst:
                    sorted = populated.OrderByDescending(slot => slot.AcquiredOrder);
                    break;
                default:
                    sorted = populated.OrderBy(slot => slot.Definition.Category)
                        .ThenBy(slot => slot.Definition.DisplayName, StringComparer.OrdinalIgnoreCase)
                        .ThenByDescending(slot => slot.Definition.Rarity);
                    break;
            }

            return sorted;
        }

        private static InventorySlotState CloneState(InventorySlotState source)
        {
            return new InventorySlotState(
                source.Definition, source.Quantity, source.Durability, source.AcquiredOrder, source.InstanceId, source.Modifications);
        }

        private static void CopyState(InventorySlotState source, InventorySlotState destination)
        {
            destination.Definition = source.Definition;
            destination.Quantity = source.Quantity;
            destination.Durability = source.Durability;
            destination.AcquiredOrder = source.AcquiredOrder;
            destination.InstanceId = source.InstanceId;
            destination.Modifications = source.Modifications;
        }

        public void Clear()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Clear();
            }

            Notify(Enumerable.Range(0, slots.Length));
        }

        public int ClearWhere(Func<InventoryItemDefinition, bool> include)
        {
            if (include == null) return 0;
            var touched = new List<int>();
            int removed = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                InventorySlotState slot = slots[i];
                if (slot.IsEmpty || !include(slot.Definition)) continue;
                removed += slot.Quantity;
                slot.Clear();
                touched.Add(i);
            }
            if (touched.Count > 0) Notify(touched);
            return removed;
        }

        public bool TryRestore(IEnumerable<InventorySlotSnapshot> snapshots, out string error)
        {
            var restored = new InventorySlotState[slots.Length];
            for (int i = 0; i < restored.Length; i++)
            {
                restored[i] = new InventorySlotState();
            }

            var usedIndices = new HashSet<int>();
            var usedInstanceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (InventorySlotSnapshot snapshot in snapshots ?? Enumerable.Empty<InventorySlotSnapshot>())
            {
                if (!IsValidIndex(snapshot.SlotIndex) || !usedIndices.Add(snapshot.SlotIndex))
                {
                    error = $"Save data contains invalid or duplicate slot index {snapshot.SlotIndex}.";
                    return false;
                }

                if (snapshot.Definition == null || snapshot.Quantity <= 0 || snapshot.Quantity > snapshot.Definition.StackLimit ||
                    snapshot.Durability < 0 || snapshot.Durability > snapshot.Definition.MaxDurability)
                {
                    error = $"Save data contains an invalid item stack at slot {snapshot.SlotIndex}.";
                    return false;
                }

                bool nonStackable = !snapshot.Definition.Stackable;

                // Equippable items are physical, per-instance objects and must be non-stackable (identity invariant).
                if (snapshot.Definition.IsEquippable && snapshot.Definition.Stackable)
                {
                    error = $"Save data marks equippable item '{snapshot.Definition.DisplayName}' as stackable at slot {snapshot.SlotIndex}.";
                    return false;
                }

                if (!nonStackable && !snapshot.Modifications.IsEmpty)
                {
                    error = $"Save data gives stackable item '{snapshot.Definition.DisplayName}' modifications at slot {snapshot.SlotIndex}.";
                    return false;
                }

                // A non-stackable item is exactly one physical copy per slot.
                if (nonStackable && snapshot.Quantity != 1)
                {
                    error = $"Save data contains a non-stackable item with quantity {snapshot.Quantity} at slot {snapshot.SlotIndex}.";
                    return false;
                }

                // Missing ids on legacy non-stackable entries are migrated by minting a fresh one; a supplied id must be unique.
                string resolvedInstanceId = string.IsNullOrWhiteSpace(snapshot.InstanceId) && nonStackable
                    ? Guid.NewGuid().ToString("N")
                    : snapshot.InstanceId;

                if (!string.IsNullOrEmpty(resolvedInstanceId) && !usedInstanceIds.Add(resolvedInstanceId))
                {
                    error = $"Save data contains duplicate instance id '{resolvedInstanceId}'.";
                    return false;
                }

                restored[snapshot.SlotIndex].Definition = snapshot.Definition;
                restored[snapshot.SlotIndex].Quantity = snapshot.Quantity;
                restored[snapshot.SlotIndex].Durability = snapshot.Definition.UsesDurability
                    ? snapshot.Durability
                    : 0;
                restored[snapshot.SlotIndex].AcquiredOrder = snapshot.AcquiredOrder;
                restored[snapshot.SlotIndex].InstanceId = resolvedInstanceId;
                restored[snapshot.SlotIndex].Modifications = snapshot.Modifications;
            }

            foreach (InventoryTabCategory category in Enum.GetValues(typeof(InventoryTabCategory)))
            {
                int limit = capacityRules.GetCategoryLimit(category);
                if (limit <= 0) continue;
                int occupied = restored.Count(slot =>
                    !slot.IsEmpty && InventoryTabCategoryRules.Contains(category, slot.Definition));
                if (occupied > limit)
                {
                    error = $"Save data contains {occupied} {category} stacks but the configured limit is {limit}.";
                    return false;
                }
            }

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Definition = restored[i].Definition;
                slots[i].Quantity = restored[i].Quantity;
                slots[i].Durability = restored[i].Durability;
                slots[i].AcquiredOrder = restored[i].AcquiredOrder;
                slots[i].InstanceId = restored[i].InstanceId;
                slots[i].Modifications = restored[i].Modifications;
            }

            nextAcquiredOrder = slots.Max(slot => slot.AcquiredOrder);

            error = string.Empty;
            Notify(Enumerable.Range(0, slots.Length));
            return true;
        }

        public IReadOnlyList<InventorySlotSnapshot> Capture()
        {
            var snapshots = new List<InventorySlotSnapshot>();
            for (int i = 0; i < slots.Length; i++)
            {
                InventorySlotState slot = slots[i];
                if (!slot.IsEmpty)
                {
                    snapshots.Add(new InventorySlotSnapshot(
                        i, slot.Definition, slot.Quantity, slot.Durability, slot.AcquiredOrder, slot.InstanceId, slot.Modifications));
                }
            }

            return snapshots;
        }

        public InventoryContainer CreateWorkingCopy()
        {
            InventoryContainer copy = CreateEmptyWithSameRules();
            copy.TryRestore(Capture(), out _);
            return copy;
        }

        internal InventoryContainer CreateEmptyWithSameRules()
        {
            var copy = new InventoryContainer(capacityRules) { CarryWeightScale = CarryWeightScale, CarryWeightBonus = CarryWeightBonus };
            copy.Grow(ExtraSlots);
            return copy;
        }

        public int GetOccupiedSlotCount(InventoryTabCategory category)
        {
            return slots.Count(slot => !slot.IsEmpty && InventoryTabCategoryRules.Contains(category, slot.Definition));
        }

        /// <summary>
        /// Turns the last item in a slot into another in place (a drunk potion becomes an empty bottle in the same slot).
        /// The slot must hold exactly one. Category and carry limits count the space the old item frees.
        /// </summary>
        public InventoryOperationResult ReplaceAt(int slotIndex, InventoryItemState state)
        {
            if (!IsValidIndex(slotIndex) || slots[slotIndex].IsEmpty)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "That slot is empty.");
            InventorySlotState slot = slots[slotIndex];
            if (slot.Quantity != 1)
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Only the last item in a slot can be replaced in place.");
            InventoryItemDefinition definition = state.Definition;
            if (definition == null) return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Item definition is required.");
            if (state.Quantity <= 0 || state.Quantity > definition.StackLimit)
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "The new item doesn't fit in one slot.");
            bool nonStackable = !definition.Stackable;
            if (nonStackable && (string.IsNullOrEmpty(state.InstanceId) || state.InstanceId != slot.InstanceId && ContainsInstance(state.InstanceId)))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "A non-stackable item needs its own instance id.");

            bool sameCategory = InventoryTabCategoryRules.FromItem(slot.Definition) == InventoryTabCategoryRules.FromItem(definition);
            if (!sameCategory && GetRemainingCategorySlots(definition) <= 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "No room in that category.");
            float before = TotalWeight;
            float after = before - slot.Definition.Weight + definition.Weight * state.Quantity;
            if (ExceedsWeightLimit(after, before)) return TooHeavy(definition);

            slot.Definition = definition;
            slot.Quantity = state.Quantity;
            slot.Durability = definition.UsesDurability ? Math.Max(0, Math.Min(definition.MaxDurability, state.Durability)) : 0;
            slot.AcquiredOrder = ++nextAcquiredOrder;
            slot.InstanceId = nonStackable ? state.InstanceId : string.Empty;
            slot.Modifications = nonStackable ? InventoryItemModifications.OrNone(state.Modifications) : InventoryItemModifications.None;
            Notify(slotIndex);
            return InventoryOperationResult.Success(state.Quantity);
        }

        private int GetRemainingCategorySlots(InventoryItemDefinition definition)
        {
            InventoryTabCategory category = InventoryTabCategoryRules.FromItem(definition);
            int limit = capacityRules.GetCategoryLimit(category);
            return limit > 0 ? Math.Max(0, limit - GetOccupiedSlotCount(category)) : slots.Length;
        }

        private bool IsValidIndex(int index)
        {
            return index >= 0 && index < slots.Length;
        }

        private static bool IsSameItem(InventoryItemDefinition a, InventoryItemDefinition b)
        {
            return a != null && b != null && string.Equals(a.ItemId, b.ItemId, StringComparison.Ordinal);
        }

        private void Notify(params int[] indices)
        {
            Notify((IEnumerable<int>)indices);
        }

        private void Notify(IEnumerable<int> indices)
        {
            foreach (int index in indices.Distinct())
            {
                SlotChanged?.Invoke(index);
            }

            Changed?.Invoke();
        }
    }
}
