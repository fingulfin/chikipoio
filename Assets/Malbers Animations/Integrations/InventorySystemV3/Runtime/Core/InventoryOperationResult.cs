namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryOperationCode
    {
        Success,
        Partial,
        InvalidQuantity,
        InvalidSlot,
        MissingItem,
        InventoryFull,
        NotUsable,
        NotDroppable,
        NoChange,
        /// <summary>Refused because it would go over the carry limit (capacity profile set to Block).</summary>
        TooHeavy
    }

    public readonly struct InventoryOperationResult
    {
        public InventoryOperationResult(InventoryOperationCode code, int quantityChanged, string message)
        {
            Code = code;
            QuantityChanged = quantityChanged;
            Message = message;
        }

        public InventoryOperationCode Code { get; }
        public int QuantityChanged { get; }
        public string Message { get; }
        public bool Succeeded => Code == InventoryOperationCode.Success || Code == InventoryOperationCode.Partial;

        public static InventoryOperationResult Success(int quantity, string message = null) =>
            new InventoryOperationResult(InventoryOperationCode.Success, quantity, message ?? string.Empty);

        public static InventoryOperationResult Failure(InventoryOperationCode code, string message) =>
            new InventoryOperationResult(code, 0, message);
    }
}
