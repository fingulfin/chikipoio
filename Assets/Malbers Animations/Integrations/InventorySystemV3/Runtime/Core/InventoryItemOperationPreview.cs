using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Side-effect-free description of an operation on one item (salvage, repair, enhance, socket, rune, enchant):
    /// whether it can run and why not, its costs and materials, what it produces, its odds, and any warning the
    /// player must see (and confirm) before an irreversible or unfavourable result.
    /// </summary>
    public sealed class InventoryItemOperationPreview
    {
        public InventoryItemOperationPreview(int slotIndex, InventorySlotState slot)
        {
            SlotIndex = slotIndex;
            if (slot == null || slot.IsEmpty) return;
            Item = slot.Definition;
            InstanceId = slot.InstanceId;
            Durability = slot.Durability;
            Modifications = slot.Modifications;
        }

        public int SlotIndex { get; }
        public InventoryItemDefinition Item { get; }
        public string InstanceId { get; } = string.Empty;
        public int Durability { get; }
        public InventoryItemModifications Modifications { get; } = InventoryItemModifications.None;

        public bool CanExecute => BlockReason == InventoryStationBlockReason.None;
        public InventoryStationBlockReason BlockReason { get; internal set; }
        public string ReasonText { get; internal set; } = string.Empty;

        public List<InventoryIngredientStatus> Materials { get; } = new List<InventoryIngredientStatus>();
        public List<InventoryCurrencyCostStatus> Costs { get; } = new List<InventoryCurrencyCostStatus>();
        public List<InventoryOutputPreview> Outputs { get; } = new List<InventoryOutputPreview>();
        /// <summary>Plain facts for the details pane, such as "Durability 40 → 100".</summary>
        public List<string> Facts { get; } = new List<string>();
        /// <summary>What will be lost or cannot be undone. The UI confirms before committing when this is not empty.</summary>
        public List<string> Warnings { get; } = new List<string>();
        /// <summary>Chance the roll succeeds (1 for operations without a roll).</summary>
        public float SuccessChance { get; internal set; } = 1f;
        /// <summary>True when committing needs an explicit confirmation (permanent placement, overwrite, possible loss).</summary>
        public bool RequiresConfirmation { get; internal set; }
        /// <summary>How many items an "all" preview covers.</summary>
        public int ItemCount { get; internal set; } = 1;

        internal InventoryItemOperationPreview Block(InventoryStationBlockReason reason, string text)
        {
            if (BlockReason == InventoryStationBlockReason.None)
            {
                BlockReason = reason;
                ReasonText = text ?? string.Empty;
            }

            return this;
        }
    }

    internal static class InventoryItemOperations
    {
        public static bool TryGetSlot(InventoryContainer inventory, int slotIndex, out InventorySlotState slot)
        {
            slot = inventory != null && slotIndex >= 0 && slotIndex < inventory.Capacity ? inventory.GetSlot(slotIndex) : null;
            if (slot != null && slot.IsEmpty) slot = null;
            return slot != null;
        }

        public static bool IsReserved(InventorySlotState slot, System.Predicate<string> reserved) =>
            reserved != null && slot != null && !string.IsNullOrEmpty(slot.InstanceId) && reserved(slot.InstanceId);

        /// <summary>Adds material statuses and blocks when any is short.</summary>
        public static void AddMaterials(InventoryItemOperationPreview preview, InventoryContainer inventory,
            IEnumerable<InventoryRecipeIngredient> materials, int times, System.Predicate<string> reserved)
        {
            foreach (InventoryRecipeIngredient material in materials ?? new InventoryRecipeIngredient[0])
            {
                if (material?.Item == null || material.Quantity <= 0) continue;
                int have = inventory.GetTotalQuantity(material.Item.ItemId, reserved);
                int need = material.Quantity * times;
                preview.Materials.Add(new InventoryIngredientStatus(material.Item, have, need));
                if (have < need) preview.Block(InventoryStationBlockReason.MissingItems, $"Missing {need - have} {material.Item.DisplayName}.");
            }
        }

        public static void AddCost(InventoryItemOperationPreview preview, InventoryCurrencyLedger ledger, InventoryCurrencyDefinition currency, long amount)
        {
            if (currency == null || amount <= 0) return;
            long balance = ledger != null ? ledger.GetBalance(currency.CurrencyId) : 0;
            preview.Costs.Add(new InventoryCurrencyCostStatus(currency, amount, balance));
            if (balance < amount) preview.Block(InventoryStationBlockReason.Currency, $"Not enough {currency.DisplayName}.");
        }
    }
}
