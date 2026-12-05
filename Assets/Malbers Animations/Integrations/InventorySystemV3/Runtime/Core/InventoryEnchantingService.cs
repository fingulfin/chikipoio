using System;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Applies, replaces, and removes enchantments. An item holds one enchantment; applying a different one replaces it,
    /// so the preview warns and the window confirms. Enchanting needs a station whose type offers the Enchant tab (and the
    /// enchantment's own station type, if it names one). Limited enchantments count down with <see cref="TickUse"/> and
    /// raise <see cref="Expired"/> when they run out.
    /// </summary>
    public sealed class InventoryEnchantingService
    {
        /// <summary>Raised when a limited enchantment runs out. Arguments: the item instance and the enchantment.</summary>
        public event Action<string, InventoryEnchantmentDefinition> Expired;

        public InventoryItemOperationPreview Preview(InventoryContainer inventory, int slotIndex, InventoryEnchantmentDefinition enchantment,
            InventoryCurrencyLedger ledger, InventoryStationType station, InventoryModificationCatalog catalog = null)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item to enchant.");
            InventoryItemDefinition item = slot.Definition;
            if (!item.CanEnchant) return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} cannot be enchanted.");
            if (enchantment == null) return preview.Block(InventoryStationBlockReason.NotEligible, "Choose an enchantment.");
            if (!enchantment.Accepts(item))
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{enchantment.DisplayName} does not work on {item.DisplayName}.");
            if (station == null || !station.Offers(InventoryStationTabs.Enchant))
                return preview.Block(InventoryStationBlockReason.WrongStation, "Enchanting needs an enchanting station.");
            if (enchantment.RequiredStationType != null && enchantment.RequiredStationType != station)
                return preview.Block(InventoryStationBlockReason.WrongStation, $"{enchantment.DisplayName} needs a {enchantment.RequiredStationType.DisplayName}.");

            InventoryItemModifications mods = slot.Modifications;
            bool same = mods.EnchantmentId == enchantment.EnchantmentId;
            if (same && enchantment.Permanent)
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} already has {enchantment.DisplayName}.");

            preview.Facts.Add($"{enchantment.DisplayName}: {enchantment.Stats.Summary()}");
            preview.Facts.Add(enchantment.Permanent ? "Permanent" : same
                ? $"Refreshes to {enchantment.MaxUses} uses (now {mods.EnchantmentUsesRemaining})"
                : $"Lasts {enchantment.MaxUses} uses");
            InventoryItemOperations.AddMaterials(preview, inventory, enchantment.Materials, 1, null);
            foreach (InventoryCurrencyPrice price in enchantment.CurrencyCosts.Where(value => value?.Currency != null && value.Amount > 0))
                InventoryItemOperations.AddCost(preview, ledger, price.Currency, price.Amount);
            if (mods.HasEnchantment && !same)
            {
                preview.Warnings.Add($"Replaces {catalog?.GetDisplayName(mods.EnchantmentId) ?? mods.EnchantmentId}: it will be lost.");
                preview.RequiresConfirmation = true;
            }

            return preview;
        }

        public InventoryStationOperationResult Execute(InventoryContainer inventory, int slotIndex, InventoryEnchantmentDefinition enchantment,
            InventoryCurrencyLedger ledger, InventoryStationType station, InventoryModificationCatalog catalog = null)
        {
            InventoryItemOperationPreview preview = Preview(inventory, slotIndex, enchantment, ledger, station, catalog);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            InventorySlotState slot = inventory.GetSlot(slotIndex);
            var transaction = new InventoryStationTransaction(inventory, ledger);
            transaction.Working.SetModifications(slot.InstanceId, slot.Modifications.WithEnchantment(enchantment.EnchantmentId, enchantment.MaxUses));
            foreach (InventoryIngredientStatus material in preview.Materials)
                if (!transaction.Working.Remove(material.Item.ItemId, material.Need).Succeeded)
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.MissingItems, "Materials are no longer available.");
            foreach (InventoryCurrencyCostStatus cost in preview.Costs) transaction.AddCharge(cost.Currency.CurrencyId, cost.Amount);
            string replaced = slot.Modifications.HasEnchantment && slot.Modifications.EnchantmentId != enchantment.EnchantmentId
                ? slot.Modifications.EnchantmentId
                : string.Empty;
            if (!transaction.TryCommit("Enchant", out string error)) return InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, error);
            InventoryStationOperationResult result = InventoryStationOperationResult.Success($"{slot.Definition.DisplayName} enchanted with {enchantment.DisplayName}");
            result.ReplacedEnchantmentId = replaced;
            return result;
        }

        public InventoryItemOperationPreview PreviewRemove(InventoryContainer inventory, int slotIndex, InventoryModificationCatalog catalog = null)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item.");
            if (!slot.Modifications.HasEnchantment)
                return preview.Block(InventoryStationBlockReason.NotEligible, $"{slot.Definition.DisplayName} has no enchantment.");
            preview.Warnings.Add($"{catalog?.GetDisplayName(slot.Modifications.EnchantmentId) ?? slot.Modifications.EnchantmentId} will be lost.");
            preview.RequiresConfirmation = true;
            return preview;
        }

        public InventoryStationOperationResult ExecuteRemove(InventoryContainer inventory, int slotIndex, InventoryModificationCatalog catalog = null)
        {
            InventoryItemOperationPreview preview = PreviewRemove(inventory, slotIndex, catalog);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            InventorySlotState slot = inventory.GetSlot(slotIndex);
            string name = slot.Definition.DisplayName;
            inventory.SetModifications(slot.InstanceId, slot.Modifications.WithoutEnchantment());
            return InventoryStationOperationResult.Success($"Enchantment removed from {name}");
        }

        /// <summary>
        /// Uses up a limited enchantment, for example once per hit. Returns the uses left, or −1 when the item has no
        /// limited enchantment. At zero the enchantment is removed and <see cref="Expired"/> is raised.
        /// </summary>
        public int TickUse(InventoryContainer inventory, string instanceId, InventoryModificationCatalog catalog, int uses = 1)
        {
            if (inventory == null || !inventory.TryGetByInstanceId(instanceId, out _, out InventorySlotState slot)) return -1;
            InventoryItemModifications mods = slot.Modifications;
            InventoryEnchantmentDefinition enchantment = catalog?.GetEnchantment(mods.EnchantmentId);
            if (!mods.HasEnchantment || mods.EnchantmentUsesRemaining <= 0 || enchantment == null || enchantment.Permanent) return -1;
            int left = Math.Max(0, mods.EnchantmentUsesRemaining - Math.Max(1, uses));
            inventory.SetModifications(instanceId, left > 0 ? mods.WithEnchantment(mods.EnchantmentId, left) : mods.WithoutEnchantment());
            if (left == 0) Expired?.Invoke(instanceId, enchantment);
            return left;
        }
    }
}
