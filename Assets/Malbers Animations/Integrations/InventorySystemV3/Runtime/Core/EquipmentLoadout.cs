using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// An exact equipment binding: which item definition is equipped and, for a physical non-stackable item,
    /// which specific copy (<see cref="InstanceId"/>). An empty instance id means a legacy/type-level binding that
    /// has not yet been resolved to a physical instance.
    /// </summary>
    public readonly struct EquippedItemReference
    {
        public EquippedItemReference(InventoryItemDefinition definition, string instanceId)
        {
            Definition = definition;
            InstanceId = instanceId ?? string.Empty;
        }

        public InventoryItemDefinition Definition { get; }
        public string InstanceId { get; }
        public bool IsEmpty => Definition == null;
        public bool HasInstance => !string.IsNullOrEmpty(InstanceId);
    }

    public sealed class EquipmentLoadout
    {
        private readonly Dictionary<string, EquippedItemReference> equippedItems =
            new Dictionary<string, EquippedItemReference>(StringComparer.Ordinal);
        // A pair (boots, gloves) is bound once, at its own slot. The other slots it covers are worked out from the
        // item and kept here, covered slot -> the slot the pair is bound at. Everything that walks the bindings
        // (Capture, saves, stats, effects) therefore sees one entry per copy and counts a pair once.
        private readonly Dictionary<string, string> coveredBy = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly InventoryEquipmentProfile profile;

        public EquipmentLoadout(InventoryEquipmentProfile profile = null)
        {
            this.profile = profile;
        }

        public event Action Changed;

        /// <summary>The slot profile used to validate this loadout, if one was supplied.</summary>
        public InventoryEquipmentProfile Profile => profile;

        public InventoryItemDefinition GetEquipped(InventoryEquipmentSlot slot)
        {
            return GetEquipped(ResolveLegacySlotId(slot));
        }

        /// <summary>What is in a slot, including a pair that covers it from its own slot.</summary>
        public InventoryItemDefinition GetEquipped(string slotId)
        {
            string key = ResolveBindingSlot(slotId);
            return key != null ? equippedItems[key].Definition : null;
        }

        /// <summary>The exact binding at a slot, including its physical instance id. A covered slot returns the pair.</summary>
        public EquippedItemReference GetEquippedReference(string slotId)
        {
            string key = ResolveBindingSlot(slotId);
            return key != null ? equippedItems[key] : default;
        }

        /// <summary>
        /// The slot the binding that fills <paramref name="slotId"/> is stored at: the slot itself, the pair's own
        /// slot when a pair covers it, or null when it is empty.
        /// </summary>
        public string ResolveBindingSlot(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return null;
            if (equippedItems.ContainsKey(slotId)) return slotId;
            return coveredBy.TryGetValue(slotId, out string owner) ? owner : null;
        }

        /// <summary>True when a pair worn in another slot covers this one.</summary>
        public bool IsCovered(string slotId) => !string.IsNullOrWhiteSpace(slotId) && coveredBy.ContainsKey(slotId);

        /// <summary>
        /// Every slot the item in <paramref name="slotId"/> takes, its own slot first: one slot for an ordinary item,
        /// both feet for a pair of boots. Empty when the slot is empty.
        /// </summary>
        public IReadOnlyList<string> GetSlotsTaken(string slotId)
        {
            string key = ResolveBindingSlot(slotId);
            if (key == null) return Array.Empty<string>();
            var result = new List<string> { key };
            foreach (KeyValuePair<string, string> pair in coveredBy)
                if (pair.Value == key) result.Add(pair.Key);
            return result;
        }

        /// <summary>
        /// The slots an item would take if equipped into <paramref name="slotId"/>: for a pair worn in its own slot,
        /// that slot and every valid slot it covers; otherwise just the slot.
        /// </summary>
        public IReadOnlyList<string> SlotsTakenBy(InventoryItemDefinition definition, string slotId)
        {
            if (definition == null || string.IsNullOrWhiteSpace(slotId)) return Array.Empty<string>();
            if (slotId != definition.EquipmentSlotId || !definition.IsMultiSlot) return new[] { slotId };
            var result = new List<string>(2);
            foreach (string id in definition.CoveredSlotIds)
                if (id == slotId || IsValidSlot(id)) result.Add(id);
            return result;
        }

        /// <summary>
        /// The distinct copies equipping <paramref name="definition"/> into <paramref name="slotId"/> would take off,
        /// without changing anything. The copy itself (when already worn) is never listed.
        /// </summary>
        public IReadOnlyList<EquippedItemReference> PreviewDisplaced(InventoryItemDefinition definition, string instanceId, string slotId)
        {
            var result = new List<EquippedItemReference>();
            foreach (string key in PreviewDisplacedSlots(definition, instanceId, slotId)) result.Add(equippedItems[key]);
            return result;
        }

        /// <summary>
        /// The slots the copies <see cref="PreviewDisplaced"/> lists are bound at, in the same order. A pair is listed
        /// once, at its own slot.
        /// </summary>
        public IReadOnlyList<string> PreviewDisplacedSlots(InventoryItemDefinition definition, string instanceId, string slotId)
        {
            var result = new List<string>();
            foreach (string taken in SlotsTakenBy(definition, slotId))
            {
                string key = ResolveBindingSlot(taken);
                if (key == null || result.Contains(key)) continue;
                EquippedItemReference reference = equippedItems[key];
                if (!string.IsNullOrEmpty(instanceId) && reference.InstanceId == instanceId) continue;
                if (string.IsNullOrEmpty(instanceId) && key == slotId && reference.Definition == definition) continue;
                result.Add(key);
            }
            return result;
        }

        public string GetEquippedInstanceId(string slotId)
        {
            return GetEquippedReference(slotId).InstanceId;
        }

        public bool IsEquipped(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            foreach (EquippedItemReference reference in equippedItems.Values)
            {
                if (reference.Definition != null && string.Equals(reference.Definition.ItemId, itemId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when this exact physical instance occupies any equipment slot.</summary>
        public bool IsInstanceEquipped(string instanceId)
        {
            return TryGetSlotForInstance(instanceId, out _);
        }

        public bool TryGetSlotForInstance(string instanceId, out string slotId)
        {
            slotId = null;
            if (string.IsNullOrEmpty(instanceId))
            {
                return false;
            }

            foreach (KeyValuePair<string, EquippedItemReference> pair in equippedItems)
            {
                if (string.Equals(pair.Value.InstanceId, instanceId, StringComparison.Ordinal))
                {
                    slotId = pair.Key;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Number of equipment slots currently holding this item id (0, 1, or more when the same item is
        /// dual-wielded). Lets the UI light up only as many stacks as are actually equipped, instead of every
        /// stack of a duplicated non-stackable item.
        /// </summary>
        public int CountEquipped(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return 0;
            int count = 0;
            foreach (EquippedItemReference reference in equippedItems.Values)
                if (reference.Definition != null && string.Equals(reference.Definition.ItemId, itemId, StringComparison.Ordinal)) count++;
            return count;
        }

        public InventoryLoadoutOperationResult Equip(InventoryItemDefinition definition)
        {
            if (definition == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.MissingItem, "An item definition is required.");
            }

            string slotId = definition.EquipmentSlotId;
            if (!IsValidSlot(slotId))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NotEquippable, $"'{definition.DisplayName}' is not equippable.");
            }

            return Equip(definition, string.Empty, slotId);
        }

        /// <summary>
        /// Equips an item into an explicit slot rather than its default one. This is what lets a one-handed
        /// weapon (whose default slot is the main hand) be placed in the off hand for dual wielding. The item
        /// must be equippable and the slot must exist in the profile; any other slot rules are the caller's.
        /// </summary>
        public InventoryLoadoutOperationResult Equip(InventoryItemDefinition definition, string slotId)
        {
            return Equip(definition, string.Empty, slotId);
        }

        /// <summary>
        /// Exact equip: binds a specific physical instance to a slot. Enforces one-instance/one-slot — if the same
        /// instance already occupies another slot it is <b>moved</b>, never duplicated (which is what let one owned
        /// weapon appear in two hands). An empty <paramref name="instanceId"/> preserves the legacy definition-only
        /// behaviour for tests and migration.
        /// </summary>
        public InventoryLoadoutOperationResult Equip(InventoryItemDefinition definition, string instanceId, string slotId)
        {
            if (definition == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.MissingItem, "An item definition is required.");
            }

            if (!definition.IsEquippable)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NotEquippable, $"'{definition.DisplayName}' is not equippable.");
            }

            if (!IsValidSlot(slotId))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Equipment slot is invalid.");
            }

            InventoryItemDefinition current = GetEquipped(slotId);

            // Already in this exact slot? For an instanced binding compare the instance; otherwise compare the type.
            if (current != null && equippedItems.ContainsKey(slotId))
            {
                bool sameInstance = !string.IsNullOrEmpty(instanceId) &&
                    string.Equals(GetEquippedInstanceId(slotId), instanceId, StringComparison.Ordinal);
                bool sameTypeNoInstance = string.IsNullOrEmpty(instanceId) &&
                    string.Equals(current.ItemId, definition.ItemId, StringComparison.Ordinal);
                if (current == definition && (sameInstance || sameTypeNoInstance))
                {
                    return InventoryLoadoutOperationResult.Failure(
                        InventoryLoadoutOperationCode.NoChange, $"'{definition.DisplayName}' is already equipped.");
                }
            }

            // One instance, one slot: if this physical instance is already equipped elsewhere, vacate that slot.
            if (!string.IsNullOrEmpty(instanceId) &&
                TryGetSlotForInstance(instanceId, out string existingSlot) &&
                !string.Equals(existingSlot, slotId, StringComparison.Ordinal))
            {
                equippedItems.Remove(existingSlot);
                RebuildCoverage();
            }

            // Take off whatever is in the way, once per copy: the item in this slot, the pair covering it, and for a
            // pair, whatever is in the slots it covers.
            IReadOnlyList<EquippedItemReference> displaced = PreviewDisplaced(definition, instanceId, slotId);
            foreach (string taken in SlotsTakenBy(definition, slotId))
            {
                string key = ResolveBindingSlot(taken);
                if (key != null) equippedItems.Remove(key);
            }

            equippedItems[slotId] = new EquippedItemReference(definition, instanceId);
            RebuildCoverage();
            Changed?.Invoke();
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, definition, current, string.Empty, displaced);
        }

        public InventoryLoadoutOperationResult Unequip(InventoryEquipmentSlot slot)
        {
            return Unequip(ResolveLegacySlotId(slot));
        }

        public InventoryLoadoutOperationResult Unequip(string slotId)
        {
            if (!IsValidSlot(slotId))
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.InvalidSlot, "Equipment slot is invalid.");
            }

            // A covered slot unequips the whole pair, from wherever it is bound.
            string key = ResolveBindingSlot(slotId);
            InventoryItemDefinition current = key != null ? equippedItems[key].Definition : null;
            if (current == null)
            {
                return InventoryLoadoutOperationResult.Failure(
                    InventoryLoadoutOperationCode.NoChange, "The equipment slot is already empty.");
            }

            equippedItems.Remove(key);
            RebuildCoverage();
            Changed?.Invoke();
            return new InventoryLoadoutOperationResult(
                InventoryLoadoutOperationCode.Success, current, null, string.Empty);
        }

        public bool ClearUnavailable(Func<string, bool> ownsItem)
        {
            if (ownsItem == null)
            {
                throw new ArgumentNullException(nameof(ownsItem));
            }

            return PruneUnavailable(reference =>
                reference.Definition != null && ownsItem(reference.Definition.ItemId));
        }

        /// <summary>
        /// Instance-aware pruning. The predicate decides whether each exact binding is still backed by an owned
        /// item; a binding that fails is removed. Lets the controller drop a binding whose specific instance was
        /// removed even when another copy of the same item id is still owned.
        /// </summary>
        public bool PruneUnavailable(Func<EquippedItemReference, bool> isAvailable)
        {
            if (isAvailable == null)
            {
                throw new ArgumentNullException(nameof(isAvailable));
            }

            var remove = new List<string>();
            foreach (KeyValuePair<string, EquippedItemReference> pair in equippedItems)
            {
                if (!isAvailable(pair.Value)) remove.Add(pair.Key);
            }
            foreach (string slotId in remove) equippedItems.Remove(slotId);

            bool changed = remove.Count > 0;
            if (changed) RebuildCoverage();
            if (changed)
            {
                Changed?.Invoke();
            }

            return changed;
        }

        public bool TryRestore(IEnumerable<EquipmentSlotSnapshot> snapshots, out string error)
        {
            var restored = new Dictionary<string, EquippedItemReference>(StringComparer.Ordinal);
            var usedSlots = new HashSet<string>(StringComparer.Ordinal);
            var usedInstances = new HashSet<string>(StringComparer.Ordinal);
            foreach (EquipmentSlotSnapshot snapshot in snapshots ?? Array.Empty<EquipmentSlotSnapshot>())
            {
                string slotId = snapshot.SlotId;
                if (!IsValidSlot(slotId) || !usedSlots.Add(slotId))
                {
                    error = $"Loadout contains invalid or duplicate equipment slot '{snapshot.Slot}'.";
                    return false;
                }

                // The item must be equippable, but it need not be in its DEFAULT slot: a one-handed weapon may be
                // restored into the off hand (dual wielding). Slot validity is already checked above.
                if (snapshot.Definition == null || !snapshot.Definition.IsEquippable)
                {
                    error = $"Loadout contains an incompatible item for equipment slot '{snapshot.Slot}'.";
                    return false;
                }

                // The same physical instance cannot occupy two equipment slots at once.
                if (!string.IsNullOrEmpty(snapshot.InstanceId) && !usedInstances.Add(snapshot.InstanceId))
                {
                    error = $"Loadout binds instance '{snapshot.InstanceId}' to more than one equipment slot.";
                    return false;
                }

                restored[slotId] = new EquippedItemReference(snapshot.Definition, snapshot.InstanceId);
            }

            // A pair must not cover a slot that another restored item is in, or that another pair covers.
            if (!TryFindCoverageOverlap(restored, out error)) return false;

            equippedItems.Clear();
            foreach (var pair in restored) equippedItems.Add(pair.Key, pair.Value);
            RebuildCoverage();
            error = string.Empty;
            Changed?.Invoke();
            return true;
        }

        public IEnumerable<EquipmentSlotSnapshot> Capture()
        {
            foreach (var pair in equippedItems)
            {
                if (pair.Value.Definition != null)
                    yield return new EquipmentSlotSnapshot(pair.Key, pair.Value.Definition, pair.Value.InstanceId);
            }
        }

        /// <summary>
        /// Checks a proposed set of bindings for a pair covering a slot that is already taken. Returns false with a
        /// reason when one does. The save service uses <see cref="FindCoverageConflicts"/> to resolve these first.
        /// </summary>
        private bool TryFindCoverageOverlap(IReadOnlyDictionary<string, EquippedItemReference> bindings, out string error)
        {
            List<string> conflicts = FindCoverageConflicts(bindings);
            if (conflicts.Count > 0)
            {
                error = $"Loadout puts a pair over equipment slot '{conflicts[0]}', which is already taken.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        /// <summary>
        /// The slots (bound items) a set of bindings would have to give up so no pair covers a taken slot. Bindings
        /// are visited in order: a later single in a slot an earlier pair covers is listed, and so is a later pair
        /// that would cover a slot already taken.
        /// </summary>
        public List<string> FindCoverageConflicts(IReadOnlyDictionary<string, EquippedItemReference> bindings)
        {
            var conflicts = new List<string>();
            if (bindings == null) return conflicts;
            var taken = new HashSet<string>(bindings.Keys, StringComparer.Ordinal);
            var covered = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, EquippedItemReference> pair in bindings)
            {
                InventoryItemDefinition definition = pair.Value.Definition;
                if (definition == null || pair.Key != definition.EquipmentSlotId || !definition.IsMultiSlot) continue;
                foreach (string slot in SlotsTakenBy(definition, pair.Key))
                {
                    if (slot == pair.Key) continue;
                    if (taken.Contains(slot) || !covered.Add(slot))
                    {
                        // The single in the covered slot (or the second pair) gives way to the first pair.
                        if (taken.Contains(slot) && !conflicts.Contains(slot)) conflicts.Add(slot);
                        else if (!taken.Contains(slot) && !conflicts.Contains(pair.Key)) conflicts.Add(pair.Key);
                    }
                }
            }
            return conflicts;
        }

        private void RebuildCoverage()
        {
            coveredBy.Clear();
            foreach (KeyValuePair<string, EquippedItemReference> pair in equippedItems)
            {
                InventoryItemDefinition definition = pair.Value.Definition;
                if (definition == null || pair.Key != definition.EquipmentSlotId || !definition.IsMultiSlot) continue;
                foreach (string slot in SlotsTakenBy(definition, pair.Key))
                {
                    if (slot == pair.Key || equippedItems.ContainsKey(slot) || coveredBy.ContainsKey(slot)) continue;
                    coveredBy[slot] = pair.Key;
                }
            }
        }

        private bool IsValidSlot(string slotId)
        {
            return !string.IsNullOrWhiteSpace(slotId) && (profile == null || profile.Find(slotId) != null);
        }

        public string ResolveLegacySlotId(InventoryEquipmentSlot slot)
        {
            if (slot == InventoryEquipmentSlot.None) return string.Empty;
            InventoryEquipmentSlotDefinition definition = profile != null ? profile.Find(slot) : null;
            return definition != null ? definition.SlotId : InventoryEquipmentSlotIds.FromLegacy(slot);
        }
    }

    public readonly struct EquipmentSlotSnapshot
    {
        public EquipmentSlotSnapshot(InventoryEquipmentSlot slot, InventoryItemDefinition definition, string instanceId = null)
        {
            Slot = slot;
            SlotId = definition != null && !string.IsNullOrWhiteSpace(definition.EquipmentSlotId)
                ? definition.EquipmentSlotId
                : InventoryEquipmentSlotIds.FromLegacy(slot);
            Definition = definition;
            InstanceId = instanceId ?? string.Empty;
        }

        public EquipmentSlotSnapshot(string slotId, InventoryItemDefinition definition, string instanceId = null)
        {
            SlotId = slotId;
            Slot = definition != null ? definition.EquipmentSlot : InventoryEquipmentSlot.None;
            Definition = definition;
            InstanceId = instanceId ?? string.Empty;
        }

        public InventoryEquipmentSlot Slot { get; }
        public string SlotId { get; }
        public InventoryItemDefinition Definition { get; }

        /// <summary>Exact physical instance bound to the slot, or empty for a legacy/type-level binding.</summary>
        public string InstanceId { get; }
    }
}
