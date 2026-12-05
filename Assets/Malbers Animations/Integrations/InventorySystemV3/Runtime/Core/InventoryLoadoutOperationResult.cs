using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryLoadoutOperationCode
    {
        Success,
        InvalidSlot,
        MissingItem,
        NotAllowed,
        NotEquippable,
        NoChange
    }

    public readonly struct InventoryLoadoutOperationResult
    {
        public InventoryLoadoutOperationResult(
            InventoryLoadoutOperationCode code,
            InventoryItemDefinition item,
            InventoryItemDefinition replacedItem,
            string message,
            IReadOnlyList<EquippedItemReference> displaced = null)
        {
            Code = code;
            Item = item;
            ReplacedItem = replacedItem;
            Message = message ?? string.Empty;
            Displaced = displaced ?? Array.Empty<EquippedItemReference>();
        }

        public InventoryLoadoutOperationCode Code { get; }
        public InventoryItemDefinition Item { get; }
        public InventoryItemDefinition ReplacedItem { get; }
        public string Message { get; }
        public bool Succeeded => Code == InventoryLoadoutOperationCode.Success;

        /// <summary>
        /// Every binding an equip took off, once per copy: what was in the item's own slot and, for a pair, what was
        /// in the slots it covers, or the pair a single piece was put over. Empty for an unequip or a failure.
        /// </summary>
        public IReadOnlyList<EquippedItemReference> Displaced { get; }

        public static InventoryLoadoutOperationResult Failure(InventoryLoadoutOperationCode code, string message) =>
            new InventoryLoadoutOperationResult(code, null, null, message);
    }
}
