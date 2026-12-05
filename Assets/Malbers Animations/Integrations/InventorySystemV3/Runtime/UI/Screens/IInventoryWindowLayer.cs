namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A screen layered over the main inventory window, such as the loadout or controls screen. While it is open, the
    /// window controller offers it each command first; returning true consumes the command (Cancel backs out one layer).
    /// </summary>
    public interface IInventoryWindowLayer
    {
        bool IsOpen { get; }
        bool HandleCommand(InventoryInputCommand command);
    }
}
