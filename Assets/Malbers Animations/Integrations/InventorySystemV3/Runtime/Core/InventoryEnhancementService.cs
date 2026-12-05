using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Raises an item's enhancement level. Every attempt uses its materials and currency; the roll decides the outcome.
    /// A failed roll is still a completed operation: it reports Kept, Dropped, or Destroyed, and the preview discloses
    /// the risk first. A protection item stops a drop or destruction and is used only when it does.
    /// </summary>
    public sealed class InventoryEnhancementService
    {
        public InventoryItemOperationPreview Preview(InventoryContainer inventory, int slotIndex, InventoryEnhancementProfile profile,
            InventoryCurrencyLedger ledger, bool useProtection = false)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item to enhance.");
            InventoryItemDefinition item = slot.Definition;
            if (!item.CanEnhance) return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} cannot be enhanced.");
            int level = slot.Modifications.EnhancementLevel;
            if (level >= item.MaxEnhancementLevel)
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} is at its highest level, +{level}.");
            InventoryEnhancementStep step = profile != null ? profile.StepTo(level + 1) : null;
            if (step == null) return preview.Block(InventoryStationBlockReason.NotEligible, $"This station cannot enhance to +{level + 1}.");

            preview.SuccessChance = step.successChance;
            preview.Facts.Add($"+{level} → +{level + 1}{(profile.IsMilestone(level + 1) ? "  ·  milestone" : string.Empty)}");
            InventoryItemOperations.AddCost(preview, ledger, profile.Currency, step.cost);
            InventoryItemOperations.AddMaterials(preview, inventory, step.materials, 1, null);

            bool risky = step.successChance < 1f && step.failure != InventoryEnhancementFailure.Nothing;
            bool protectedAttempt = useProtection && profile.ProtectionItem != null;
            if (protectedAttempt && inventory.GetTotalQuantity(profile.ProtectionItem.ItemId) < 1)
                preview.Block(InventoryStationBlockReason.MissingItems, $"You have no {profile.ProtectionItem.DisplayName}.");
            if (step.successChance < 1f)
            {
                preview.Facts.Add(step.failure == InventoryEnhancementFailure.Nothing || protectedAttempt
                    ? $"On failure it stays +{level} and the materials are used"
                    : step.failure == InventoryEnhancementFailure.DropOne
                        ? $"On failure it drops to +{Math.Max(0, level - 1)}"
                        : "On failure the item is destroyed");
            }

            if (risky && protectedAttempt) preview.Facts.Add($"{profile.ProtectionItem.DisplayName} is used only if it saves the item");
            if (risky && !protectedAttempt)
            {
                preview.Warnings.Add(step.failure == InventoryEnhancementFailure.DropOne
                    ? $"A failure drops it to +{Math.Max(0, level - 1)}."
                    : "A failure destroys the item.");
                preview.RequiresConfirmation = true;
            }

            return preview;
        }

        public InventoryStationOperationResult Execute(InventoryContainer inventory, int slotIndex, InventoryEnhancementProfile profile,
            InventoryCurrencyLedger ledger, bool useProtection = false, Random random = null)
        {
            InventoryItemOperationPreview preview = Preview(inventory, slotIndex, profile, ledger, useProtection);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            InventorySlotState slot = inventory.GetSlot(slotIndex);
            int level = slot.Modifications.EnhancementLevel;
            string name = slot.Definition.DisplayName;
            InventoryEnhancementStep step = profile.StepTo(level + 1);
            bool success = (random ?? new Random()).NextDouble() < step.successChance;
            bool protectedAttempt = useProtection && profile.ProtectionItem != null;

            var transaction = new InventoryStationTransaction(inventory, ledger);
            InventoryContainer working = transaction.Working;
            InventoryEnhancementOutcome outcome;
            int resulting = level;
            bool charmUsed = false;
            if (success)
            {
                outcome = InventoryEnhancementOutcome.Upgraded;
                resulting = level + 1;
            }
            else if (step.failure == InventoryEnhancementFailure.Nothing)
            {
                outcome = InventoryEnhancementOutcome.Kept;
            }
            else if (protectedAttempt)
            {
                outcome = InventoryEnhancementOutcome.Kept;
                charmUsed = true;
            }
            else if (step.failure == InventoryEnhancementFailure.DropOne)
            {
                outcome = InventoryEnhancementOutcome.Dropped;
                resulting = Math.Max(0, level - 1);
            }
            else
            {
                outcome = InventoryEnhancementOutcome.Destroyed;
            }

            if (outcome == InventoryEnhancementOutcome.Destroyed) working.RemoveInstance(slot.InstanceId);
            else if (resulting != level) working.SetModifications(slot.InstanceId, slot.Modifications.WithEnhancementLevel(resulting));
            foreach (InventoryIngredientStatus material in preview.Materials)
                if (!working.Remove(material.Item.ItemId, material.Need).Succeeded)
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.MissingItems, "Materials are no longer available.");
            if (charmUsed && !working.Remove(profile.ProtectionItem.ItemId, 1).Succeeded)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.MissingItems, "The protection item is no longer available.");
            foreach (InventoryCurrencyCostStatus cost in preview.Costs) transaction.AddCharge(cost.Currency.CurrencyId, cost.Amount);
            if (!transaction.TryCommit("Enhance " + name, out string error))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, error);

            var result = InventoryStationOperationResult.Success(outcome switch
            {
                InventoryEnhancementOutcome.Upgraded => $"{name} is now +{resulting}",
                InventoryEnhancementOutcome.Dropped => $"Enhancement failed: {name} dropped to +{resulting}",
                InventoryEnhancementOutcome.Destroyed => $"Enhancement failed: {name} was destroyed",
                _ => charmUsed
                    ? $"Enhancement failed: {profile.ProtectionItem.DisplayName} kept {name} at +{resulting}"
                    : $"Enhancement failed: {name} stays +{resulting}"
            });
            result.EnhancementOutcome = outcome;
            result.ResultingLevel = resulting;
            result.ProtectionUsed = charmUsed;
            result.PreviousLevel = level;
            return result;
        }
    }
}
