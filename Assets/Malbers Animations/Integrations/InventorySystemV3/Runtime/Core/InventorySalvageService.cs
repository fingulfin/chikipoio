using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Breaks items down into materials. Equipped instances, key items, and items marked not salvageable are never
    /// eligible. Socketed gems come back; runes and enchantments are destroyed and the preview says so. Every execute
    /// is all-or-nothing: if everything salvage could return does not fit, nothing changes.
    /// </summary>
    public sealed class InventorySalvageService
    {
        public InventoryItemOperationPreview Preview(InventoryContainer inventory, int slotIndex, InventorySalvageProfile profile,
            Predicate<string> isReserved = null, IInventoryModificationRules rules = null)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item to salvage.");
            InventoryItemDefinition item = slot.Definition;
            if (!item.Salvageable || item.Category == InventoryItemCategory.KeyItem)
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} cannot be salvaged.");
            if (InventoryItemOperations.IsReserved(slot, isReserved))
                return preview.Block(InventoryStationBlockReason.Equipped, "Unequip it before salvaging.");
            IReadOnlyList<InventorySalvageYield> yields = profile != null ? profile.YieldsFor(item) : Array.Empty<InventorySalvageYield>();
            if (yields.All(value => value?.item == null || value.maximum <= 0))
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} gives nothing when salvaged.");

            int level = slot.Modifications.EnhancementLevel;
            foreach (InventorySalvageYield value in yields)
            {
                if (value?.item == null || value.maximum <= 0) continue;
                preview.Outputs.Add(new InventoryOutputPreview(value.item, profile.Scale(value.minimum, level),
                    profile.Scale(value.maximum, level), value.chance, !value.IsGuaranteed));
            }

            foreach (InventoryItemDefinition gem in ReturnedGems(slot, profile, rules))
                preview.Outputs.Add(new InventoryOutputPreview(gem, 1, 1, 1f, false));
            AddWarnings(preview, slot, rules);
            preview.Facts.Add(level > 0 ? $"+{level} enhancement adds {level * profile.BonusPerEnhancementLevel:P0} to every yield" : "Salvaging destroys the item");
            if (!Fits(inventory, slotIndex, preview.Outputs, true))
                preview.Block(InventoryStationBlockReason.InventoryFull, "There is no room for everything salvage could return.");
            preview.RequiresConfirmation = preview.Warnings.Count > 0;
            return preview;
        }

        public InventoryStationOperationResult Execute(InventoryContainer inventory, int slotIndex, InventorySalvageProfile profile,
            Predicate<string> isReserved = null, IInventoryModificationRules rules = null, Random random = null)
        {
            InventoryItemOperationPreview preview = Preview(inventory, slotIndex, profile, isReserved, rules);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            InventoryContainer working = inventory.CreateWorkingCopy();
            var result = InventoryStationOperationResult.Success($"Salvaged {preview.Item.DisplayName}.");
            if (!TrySalvageInto(working, slotIndex, profile, rules, random ?? new Random(), result, out string error))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, error);
            return inventory.TryRestore(working.Capture(), out error)
                ? result
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, error);
        }

        /// <summary>Non-stackable items that Salvage All would take: eligible and at or below the profile's rarity limit.</summary>
        public List<int> BulkCandidates(InventoryContainer inventory, InventorySalvageProfile profile, Predicate<string> isReserved = null,
            IInventoryModificationRules rules = null)
        {
            var candidates = new List<int>();
            if (inventory == null || profile == null) return candidates;
            for (int i = 0; i < inventory.Capacity; i++)
            {
                InventorySlotState slot = inventory.GetSlot(i);
                if (slot == null || slot.IsEmpty || slot.Definition.Stackable || slot.Definition.Rarity > profile.BulkMaximumRarity) continue;
                InventoryItemOperationPreview single = Preview(inventory, i, profile, isReserved, rules);
                if (single.CanExecute || single.BlockReason == InventoryStationBlockReason.InventoryFull) candidates.Add(i);
            }

            return candidates;
        }

        public InventoryItemOperationPreview PreviewAll(InventoryContainer inventory, InventorySalvageProfile profile,
            Predicate<string> isReserved = null, IInventoryModificationRules rules = null)
        {
            List<int> candidates = BulkCandidates(inventory, profile, isReserved, rules);
            var preview = new InventoryItemOperationPreview(-1, null) { ItemCount = candidates.Count };
            if (candidates.Count == 0)
                return preview.Block(InventoryStationBlockReason.NotEligible,
                    $"Nothing {(profile != null ? profile.BulkMaximumRarity.ToString().ToLowerInvariant() : "common")} or lower to salvage.");
            var totals = new Dictionary<InventoryItemDefinition, (int min, int max, float chance, bool extra)>();
            foreach (int index in candidates)
            {
                InventoryItemOperationPreview single = Preview(inventory, index, profile, isReserved, rules);
                foreach (InventoryOutputPreview output in single.Outputs)
                {
                    totals.TryGetValue(output.Item, out var sum);
                    totals[output.Item] = (sum.min + (output.IsByproduct ? 0 : output.MinimumQuantity), sum.max + output.MaximumQuantity,
                        Math.Max(sum.chance, output.Chance), sum.extra || output.IsByproduct);
                }

                preview.Warnings.AddRange(single.Warnings);
            }

            foreach (var pair in totals)
                preview.Outputs.Add(new InventoryOutputPreview(pair.Key, pair.Value.min, pair.Value.max, pair.Value.chance, pair.Value.extra));
            preview.Facts.Add($"{candidates.Count} item{(candidates.Count == 1 ? string.Empty : "s")} up to {profile.BulkMaximumRarity}");
            InventoryContainer probe = inventory.CreateWorkingCopy();
            foreach (int index in candidates) probe.RemoveAt(index, 1);
            if (!Fits(probe, -1, preview.Outputs, true))
                preview.Block(InventoryStationBlockReason.InventoryFull, "There is no room for everything salvage could return.");
            preview.RequiresConfirmation = true;
            return preview;
        }

        public InventoryStationOperationResult ExecuteAll(InventoryContainer inventory, InventorySalvageProfile profile,
            Predicate<string> isReserved = null, IInventoryModificationRules rules = null, Random random = null)
        {
            InventoryItemOperationPreview preview = PreviewAll(inventory, profile, isReserved, rules);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            List<int> candidates = BulkCandidates(inventory, profile, isReserved, rules);
            InventoryContainer working = inventory.CreateWorkingCopy();
            var result = InventoryStationOperationResult.Success($"Salvaged {candidates.Count} items.");
            random = random ?? new Random();
            foreach (int index in candidates)
            {
                if (!TrySalvageInto(working, index, profile, rules, random, result, out string error))
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, error);
            }

            return inventory.TryRestore(working.Capture(), out string restoreError)
                ? result
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, restoreError);
        }

        private static bool TrySalvageInto(InventoryContainer working, int slotIndex, InventorySalvageProfile profile,
            IInventoryModificationRules rules, Random random, InventoryStationOperationResult result, out string error)
        {
            InventorySlotState slot = working.GetSlot(slotIndex);
            InventoryItemDefinition item = slot.Definition;
            int level = slot.Modifications.EnhancementLevel;
            List<InventoryItemDefinition> gems = ReturnedGems(slot, profile, rules).ToList();
            working.RemoveAt(slotIndex, 1);
            foreach (InventorySalvageYield value in profile.YieldsFor(item))
            {
                if (value?.item == null || value.maximum <= 0 || random.NextDouble() >= value.chance) continue;
                int quantity = profile.Scale(random.Next(value.minimum, value.maximum + 1), level);
                if (!Give(working, value.item, quantity, !value.IsGuaranteed, result, out error)) return false;
            }

            foreach (InventoryItemDefinition gem in gems)
                if (!Give(working, gem, 1, false, result, out error)) return false;
            error = string.Empty;
            return true;
        }

        private static bool Give(InventoryContainer working, InventoryItemDefinition item, int quantity, bool extra,
            InventoryStationOperationResult result, out string error)
        {
            error = string.Empty;
            if (quantity <= 0) return true;
            if (working.GetAddableQuantity(item) < quantity || working.Add(item, quantity).QuantityChanged != quantity)
            {
                error = $"There is no room for {quantity} {item.DisplayName}.";
                return false;
            }

            result.Produced.Add(new InventoryProducedItem(item, quantity, extra));
            return true;
        }

        private static IEnumerable<InventoryItemDefinition> ReturnedGems(InventorySlotState slot, InventorySalvageProfile profile,
            IInventoryModificationRules rules)
        {
            if (profile == null || !profile.ReturnGems || rules == null) yield break;
            foreach (string gem in slot.Modifications.GemIds)
            {
                InventoryItemDefinition item = string.IsNullOrEmpty(gem) ? null : rules.GetSocketableItem(gem);
                if (item != null) yield return item;
            }
        }

        private static void AddWarnings(InventoryItemOperationPreview preview, InventorySlotState slot, IInventoryModificationRules rules)
        {
            InventoryItemModifications mods = slot.Modifications;
            if (mods.RuneIds.Count > 0)
                preview.Warnings.Add($"Runes destroyed: {string.Join(", ", mods.RuneIds.Select(id => rules?.GetDisplayName(id) ?? id))}");
            if (mods.HasEnchantment)
                preview.Warnings.Add($"Enchantment lost: {rules?.GetDisplayName(mods.EnchantmentId) ?? mods.EnchantmentId}");
        }

        /// <summary>True when the largest possible result fits after the salvaged item is removed.</summary>
        private static bool Fits(InventoryContainer inventory, int removedSlot, IEnumerable<InventoryOutputPreview> outputs, bool useMaximum)
        {
            if (inventory == null) return false;
            InventoryContainer probe = inventory.CreateWorkingCopy();
            if (removedSlot >= 0) probe.RemoveAt(removedSlot, 1);
            foreach (InventoryOutputPreview output in outputs)
            {
                int quantity = useMaximum ? output.MaximumQuantity : output.MinimumQuantity;
                if (quantity <= 0) continue;
                if (probe.GetAddableQuantity(output.Item) < quantity) return false;
                probe.Add(output.Item, quantity);
            }

            return true;
        }
    }
}
