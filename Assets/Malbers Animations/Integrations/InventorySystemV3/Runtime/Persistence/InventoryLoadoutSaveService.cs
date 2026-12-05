using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryLoadoutSaveService
    {
        // Schema 3 adds per-instance ids to equipment and unique hotbar bindings. Schema 1/2 saves load via
        // deterministic migration (see TryApplyJson's container-aware overload).
        public const int CurrentSchemaVersion = 4;

        private readonly string savePath;

        public InventoryLoadoutSaveService(string savePath)
        {
            this.savePath = savePath ?? throw new ArgumentNullException(nameof(savePath));
        }

        public string SavePath => savePath;

        public InventoryPersistenceResult Save(EquipmentLoadout equipment, HotbarBindings hotbar) => Save(equipment, hotbar, null);

        /// <summary>Saves the loadout with the chosen ammo item IDs (<see cref="InventoryAmmoSelection.Capture"/>).</summary>
        public InventoryPersistenceResult Save(EquipmentLoadout equipment, HotbarBindings hotbar, IEnumerable<string> activeAmmo)
        {
            if (equipment == null || hotbar == null)
            {
                return new InventoryPersistenceResult(false, "Equipment and hotbar state are required.");
            }

            try
            {
                string json = JsonUtility.ToJson(CreateData(equipment, hotbar, activeAmmo), true);
                AtomicJsonFile.WriteAllText(savePath, json);
                return new InventoryPersistenceResult(true, savePath);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not save loadout: {exception.Message}");
            }
        }

        public InventoryPersistenceResult Load(
            EquipmentLoadout equipment,
            HotbarBindings hotbar,
            InventoryItemCatalog catalog)
        {
            return Load(equipment, hotbar, catalog, null);
        }

        /// <summary>
        /// Loads the loadout, resolving equipment/hotbar bindings against <paramref name="ownerContainer"/> — the
        /// already-restored bag. Passing the container enables ownership validation and deterministic migration of
        /// legacy (schema 1/2) bindings to owned instances; pass null to skip that (catalogue-only).
        /// </summary>
        public InventoryPersistenceResult Load(
            EquipmentLoadout equipment,
            HotbarBindings hotbar,
            InventoryItemCatalog catalog,
            InventoryContainer ownerContainer)
        {
            if (equipment == null || hotbar == null || catalog == null)
            {
                return new InventoryPersistenceResult(false, "Equipment, hotbar, and item catalog are required.");
            }

            if (!File.Exists(savePath))
            {
                return new InventoryPersistenceResult(false, "No V3 loadout save exists yet.");
            }

            try
            {
                return TryApplyJson(File.ReadAllText(savePath), equipment, hotbar, catalog, ownerContainer);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not load loadout: {exception.Message}");
            }
        }

        /// <summary>The chosen ammo item IDs in a loadout save file, or none when it has no such list (schema 3 and older).</summary>
        public static List<string> ReadActiveAmmo(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new List<string>();
                InventoryLoadoutSaveData data = JsonUtility.FromJson<InventoryLoadoutSaveData>(File.ReadAllText(path));
                return data?.activeAmmo ?? new List<string>();
            }
            catch (Exception)
            {
                return new List<string>();
            }
        }

        public static InventoryLoadoutSaveData CreateData(EquipmentLoadout equipment, HotbarBindings hotbar) => CreateData(equipment, hotbar, null);

        public static InventoryLoadoutSaveData CreateData(EquipmentLoadout equipment, HotbarBindings hotbar, IEnumerable<string> activeAmmo)
        {
            var data = new InventoryLoadoutSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                hotbarCapacity = hotbar.Capacity,
                activeHotbarIndex = hotbar.ActiveIndex
            };
            if (activeAmmo != null) data.activeAmmo.AddRange(activeAmmo);

            foreach (EquipmentSlotSnapshot snapshot in equipment.Capture())
            {
                data.equipment.Add(new EquipmentSlotSaveData
                {
                    slotId = snapshot.SlotId,
                    slot = (int)snapshot.Slot,
                    itemId = snapshot.Definition.ItemId,
                    instanceId = snapshot.InstanceId
                });
            }

            foreach (HotbarSlotSnapshot snapshot in hotbar.Capture())
            {
                data.hotbar.Add(new HotbarSlotSaveData
                {
                    slotIndex = snapshot.SlotIndex,
                    itemId = snapshot.Definition.ItemId,
                    instanceId = snapshot.InstanceId
                });
            }

            return data;
        }

        public static InventoryPersistenceResult TryApplyJson(
            string json,
            EquipmentLoadout equipment,
            HotbarBindings hotbar,
            InventoryItemCatalog catalog)
        {
            return TryApplyJson(json, equipment, hotbar, catalog, null);
        }

        /// <summary>
        /// Applies a loadout save. When <paramref name="ownerContainer"/> is supplied, equipment and unique hotbar
        /// bindings are validated against the owned bag and legacy (schema 1/2) bindings are migrated deterministically
        /// to owned instances (lowest acquisition order, then lowest slot index). A binding whose exact instance is no
        /// longer owned is dropped with a warning rather than failing the whole load; structural corruption (duplicate
        /// slots, an instance bound to two slots, unknown definitions) still fails.
        /// </summary>
        public static InventoryPersistenceResult TryApplyJson(
            string json,
            EquipmentLoadout equipment,
            HotbarBindings hotbar,
            InventoryItemCatalog catalog,
            InventoryContainer ownerContainer)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new InventoryPersistenceResult(false, "Loadout save data is empty.");
            }

            InventoryLoadoutSaveData data;
            try
            {
                data = JsonUtility.FromJson<InventoryLoadoutSaveData>(json);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Loadout save data is not valid JSON: {exception.Message}");
            }

            if (data == null || data.schemaVersion < 1 || data.schemaVersion > CurrentSchemaVersion)
            {
                return new InventoryPersistenceResult(false, "Loadout save schema is missing or unsupported.");
            }

            if (data.hotbarCapacity != hotbar.Capacity ||
                data.activeHotbarIndex < 0 || data.activeHotbarIndex >= hotbar.Capacity)
            {
                return new InventoryPersistenceResult(false, "Loadout save has an incompatible hotbar configuration.");
            }

            var warnings = new List<string>();
            var equipmentSnapshots = new List<EquipmentSlotSnapshot>();
            var usedEquipmentSlots = new HashSet<string>(StringComparer.Ordinal);
            var migratedEquipmentInstances = new HashSet<string>(StringComparer.Ordinal);
            foreach (EquipmentSlotSaveData saved in data.equipment ?? new List<EquipmentSlotSaveData>())
            {
                InventoryEquipmentSlot legacySlot = (InventoryEquipmentSlot)(saved?.slot ?? -1);
                string slotId = saved != null && !string.IsNullOrWhiteSpace(saved.slotId)
                    ? saved.slotId
                    : Enum.IsDefined(typeof(InventoryEquipmentSlot), legacySlot)
                        ? equipment.ResolveLegacySlotId(legacySlot)
                        : string.Empty;
                // Item must resolve and be equippable, but may sit in a non-default slot (a main-hand weapon
                // dual-wielded into the off hand). The slot itself is validated against the profile in TryRestore.
                if (saved == null || string.IsNullOrWhiteSpace(slotId) ||
                    !usedEquipmentSlots.Add(slotId) || !catalog.TryGet(saved.itemId, out InventoryItemDefinition definition) ||
                    !definition.IsEquippable)
                {
                    return new InventoryPersistenceResult(false, "Loadout save contains invalid equipment data.");
                }

                string instanceId = saved.instanceId ?? string.Empty;
                if (ownerContainer != null)
                {
                    InventoryPersistenceResult resolution = ResolveOwnedInstance(
                        ownerContainer, definition, instanceId, data.schemaVersion < 3,
                        migratedEquipmentInstances, "equipment", slotId, warnings, out instanceId);
                    if (!resolution.Succeeded) return resolution;
                    if (string.IsNullOrEmpty(instanceId)) continue;
                    migratedEquipmentInstances.Add(instanceId);
                }

                equipmentSnapshots.Add(new EquipmentSlotSnapshot(slotId, definition, instanceId));
            }

            var hotbarSnapshots = new List<HotbarSlotSnapshot>();
            var usedHotbarSlots = new HashSet<int>();
            var migratedHotbarInstances = new HashSet<string>(StringComparer.Ordinal);
            foreach (HotbarSlotSaveData saved in data.hotbar ?? new List<HotbarSlotSaveData>())
            {
                if (saved == null || saved.slotIndex < 0 || saved.slotIndex >= hotbar.Capacity ||
                    !usedHotbarSlots.Add(saved.slotIndex) || !catalog.TryGet(saved.itemId, out InventoryItemDefinition definition) ||
                    !definition.CanUseOnHotbar)
                {
                    return new InventoryPersistenceResult(false, "Loadout save contains invalid hotbar data.");
                }

                string instanceId = saved.instanceId ?? string.Empty;
                if (definition.Stackable)
                {
                    if (!string.IsNullOrEmpty(instanceId))
                        warnings.Add($"Hotbar slot {saved.slotIndex + 1} was converted to an aggregate stack binding.");
                    instanceId = string.Empty;
                    if (ownerContainer != null && ownerContainer.GetTotalQuantity(definition.ItemId) <= 0)
                    {
                        warnings.Add($"Hotbar slot {saved.slotIndex + 1} was cleared because '{definition.DisplayName}' is no longer owned.");
                        continue;
                    }
                }
                else if (ownerContainer != null)
                {
                    InventoryPersistenceResult resolution = ResolveOwnedInstance(
                        ownerContainer, definition, instanceId, data.schemaVersion < 3,
                        migratedHotbarInstances, "hotbar", (saved.slotIndex + 1).ToString(), warnings, out instanceId);
                    if (!resolution.Succeeded) return resolution;
                    if (string.IsNullOrEmpty(instanceId)) continue;
                    migratedHotbarInstances.Add(instanceId);
                }

                hotbarSnapshots.Add(new HotbarSlotSnapshot(saved.slotIndex, definition, instanceId));
            }

            // A pair covers more than its own slot. If an older or edited save also has something in a slot the pair
            // covers (or the item's covered slots changed since), that binding gives way: the item simply stays in
            // the bag, unequipped, so the load never fails and nothing is lost.
            var equipmentBindings = new Dictionary<string, EquippedItemReference>(StringComparer.Ordinal);
            foreach (EquipmentSlotSnapshot snapshot in equipmentSnapshots)
                equipmentBindings[snapshot.SlotId] = new EquippedItemReference(snapshot.Definition, snapshot.InstanceId);
            List<string> coverageConflicts = equipment.FindCoverageConflicts(equipmentBindings);
            if (coverageConflicts.Count > 0)
            {
                foreach (string slotId in coverageConflicts)
                {
                    EquipmentSlotSnapshot dropped = equipmentSnapshots.Find(s => s.SlotId == slotId);
                    string name = dropped.Definition != null ? dropped.Definition.DisplayName : slotId;
                    warnings.Add($"'{name}' was unequipped because a pair now covers equipment slot '{slotId}'.");
                }
                equipmentSnapshots.RemoveAll(s => coverageConflicts.Contains(s.SlotId));
            }

            // Validate both collections on isolated probes first. This keeps the operation atomic: malformed
            // hotbar data can never leave the live equipment state half-restored.
            var equipmentProbe = new EquipmentLoadout(equipment.Profile);
            if (!equipmentProbe.TryRestore(equipmentSnapshots, out string equipmentError))
            {
                return new InventoryPersistenceResult(false, equipmentError);
            }

            var hotbarProbe = new HotbarBindings(hotbar.Capacity);
            if (!hotbarProbe.TryRestore(hotbarSnapshots, data.activeHotbarIndex, out string hotbarError))
            {
                return new InventoryPersistenceResult(false, hotbarError);
            }

            equipment.TryRestore(equipmentSnapshots, out _);
            hotbar.TryRestore(hotbarSnapshots, data.activeHotbarIndex, out _);

            string message = warnings.Count == 0
                ? "Loadout loaded."
                : $"Loadout loaded with {warnings.Count} adjustment(s): {string.Join(" ", warnings)}";
            return new InventoryPersistenceResult(true, message);
        }

        private static InventoryPersistenceResult ResolveOwnedInstance(
            InventoryContainer ownerContainer,
            InventoryItemDefinition definition,
            string savedInstanceId,
            bool legacySchema,
            HashSet<string> reservedInstances,
            string bindingKind,
            string bindingLabel,
            List<string> warnings,
            out string resolvedInstanceId)
        {
            resolvedInstanceId = savedInstanceId ?? string.Empty;
            if (!string.IsNullOrEmpty(resolvedInstanceId))
            {
                if (!ownerContainer.TryGetByInstanceId(resolvedInstanceId, out _, out InventorySlotState ownedSlot))
                {
                    warnings.Add($"The {bindingKind} binding '{bindingLabel}' was cleared because its item instance is no longer owned.");
                    resolvedInstanceId = string.Empty;
                    return new InventoryPersistenceResult(true, string.Empty);
                }

                if (ownedSlot.Definition == null ||
                    !string.Equals(ownedSlot.Definition.ItemId, definition.ItemId, StringComparison.Ordinal))
                {
                    return new InventoryPersistenceResult(false,
                        $"Loadout {bindingKind} binding '{bindingLabel}' associates instance '{savedInstanceId}' with the wrong item definition.");
                }

                if (reservedInstances.Contains(resolvedInstanceId))
                {
                    return new InventoryPersistenceResult(false,
                        $"Loadout binds instance '{resolvedInstanceId}' to more than one {bindingKind} slot.");
                }

                return new InventoryPersistenceResult(true, string.Empty);
            }

            // Schema 1/2 did not record instance identity. Schema 3 may also contain a definition-only binding
            // created by an older extension API; resolve either form deterministically rather than inventing an id.
            InventorySlotState candidate = ownerContainer.Slots
                .Select((slot, index) => new { Slot = slot, Index = index })
                .Where(value => value.Slot != null && !value.Slot.IsEmpty &&
                    value.Slot.Definition != null &&
                    string.Equals(value.Slot.Definition.ItemId, definition.ItemId, StringComparison.Ordinal) &&
                    !string.IsNullOrEmpty(value.Slot.InstanceId) &&
                    !reservedInstances.Contains(value.Slot.InstanceId))
                .OrderBy(value => value.Slot.AcquiredOrder > 0 ? value.Slot.AcquiredOrder : long.MaxValue)
                .ThenBy(value => value.Index)
                .Select(value => value.Slot)
                .FirstOrDefault();

            if (candidate == null)
            {
                warnings.Add($"The {bindingKind} binding '{bindingLabel}' was cleared because no owned '{definition.DisplayName}' instance is available.");
                return new InventoryPersistenceResult(true, string.Empty);
            }

            resolvedInstanceId = candidate.InstanceId;
            warnings.Add(legacySchema
                ? $"The legacy {bindingKind} binding '{bindingLabel}' was migrated to an owned item instance."
                : $"The definition-only {bindingKind} binding '{bindingLabel}' was resolved to an owned item instance.");
            return new InventoryPersistenceResult(true, string.Empty);
        }
    }
}
