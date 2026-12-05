using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Restores durability, one item or everything damaged at once, for the profile's currency and materials. Equipped
    /// items can be repaired; a repaired item that was broken contributes its stats again. All-or-nothing.
    /// </summary>
    public sealed class InventoryRepairService
    {
        public InventoryItemOperationPreview Preview(InventoryContainer inventory, int slotIndex, InventoryRepairProfile profile,
            InventoryCurrencyLedger ledger)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item to repair.");
            InventoryItemDefinition item = slot.Definition;
            if (!item.UsesDurability) return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} does not wear out.");
            int missing = item.MaxDurability - slot.Durability;
            preview.Facts.Add($"Durability {slot.Durability} / {item.MaxDurability} → {item.MaxDurability} / {item.MaxDurability}");
            if (missing <= 0) return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} is in perfect condition.");
            if (profile == null) return preview.Block(InventoryStationBlockReason.NotEligible, "This station cannot repair.");
            InventoryItemOperations.AddCost(preview, ledger, profile.Currency, profile.CostFor(item, missing));
            InventoryItemOperations.AddMaterials(preview, inventory, profile.Materials, 1, null);
            if (slot.Durability <= 0) preview.Facts.Add("Broken: its bonuses return once repaired");
            return preview;
        }

        public InventoryStationOperationResult Execute(InventoryContainer inventory, int slotIndex, InventoryRepairProfile profile,
            InventoryCurrencyLedger ledger) => Commit(inventory, ledger, profile, new[] { slotIndex }, Preview(inventory, slotIndex, profile, ledger));

        /// <summary>Every damaged item that uses durability.</summary>
        public List<int> DamagedSlots(InventoryContainer inventory)
        {
            var damaged = new List<int>();
            for (int i = 0; inventory != null && i < inventory.Capacity; i++)
            {
                InventorySlotState slot = inventory.GetSlot(i);
                if (slot != null && !slot.IsEmpty && slot.Definition.UsesDurability && slot.Durability < slot.Definition.MaxDurability) damaged.Add(i);
            }

            return damaged;
        }

        public InventoryItemOperationPreview PreviewAll(InventoryContainer inventory, InventoryRepairProfile profile, InventoryCurrencyLedger ledger)
        {
            List<int> damaged = DamagedSlots(inventory);
            var preview = new InventoryItemOperationPreview(-1, null) { ItemCount = damaged.Count };
            if (damaged.Count == 0) return preview.Block(InventoryStationBlockReason.NotEligible, "Nothing needs repairing.");
            if (profile == null) return preview.Block(InventoryStationBlockReason.NotEligible, "This station cannot repair.");
            long cost = damaged.Sum(index =>
            {
                InventorySlotState slot = inventory.GetSlot(index);
                return profile.CostFor(slot.Definition, slot.Definition.MaxDurability - slot.Durability);
            });
            InventoryItemOperations.AddCost(preview, ledger, profile.Currency, cost);
            InventoryItemOperations.AddMaterials(preview, inventory, profile.Materials, damaged.Count, null);
            preview.Facts.Add($"{damaged.Count} damaged item{(damaged.Count == 1 ? string.Empty : "s")}");
            return preview;
        }

        public InventoryStationOperationResult ExecuteAll(InventoryContainer inventory, InventoryRepairProfile profile, InventoryCurrencyLedger ledger) =>
            Commit(inventory, ledger, profile, DamagedSlots(inventory), PreviewAll(inventory, profile, ledger));

        private static InventoryStationOperationResult Commit(InventoryContainer inventory, InventoryCurrencyLedger ledger,
            InventoryRepairProfile profile, IEnumerable<int> slots, InventoryItemOperationPreview preview)
        {
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            var transaction = new InventoryStationTransaction(inventory, ledger);
            int repaired = 0;
            foreach (int index in slots)
            {
                InventorySlotState slot = transaction.Working.GetSlot(index);
                if (!transaction.Working.SetDurability(slot.InstanceId, slot.Definition.MaxDurability).Succeeded)
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "The item changed before repairing.");
                repaired++;
            }

            foreach (InventoryIngredientStatus material in preview.Materials)
                if (!transaction.Working.Remove(material.Item.ItemId, material.Need).Succeeded)
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.MissingItems, "Materials are no longer available.");
            foreach (InventoryCurrencyCostStatus cost in preview.Costs) transaction.AddCharge(cost.Currency.CurrencyId, cost.Amount);
            return transaction.TryCommit("Repair", out string error)
                ? InventoryStationOperationResult.Success($"Repaired {repaired} item{(repaired == 1 ? string.Empty : "s")}.")
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, error);
        }
    }
}
