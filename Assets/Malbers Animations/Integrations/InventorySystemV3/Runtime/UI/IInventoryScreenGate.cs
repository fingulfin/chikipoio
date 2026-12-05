namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Lets another UI system share gameplay blocking with Inventory V3: it can veto opening an inventory screen from
    /// gameplay while its own gameplay-blocking screen is open, and it can take over the gameplay lock when the
    /// inventory closes underneath it. Register it with <see cref="InventoryUIStateCoordinator.RegisterGate"/>.
    /// </summary>
    public interface IInventoryScreenGate
    {
        /// <summary>False refuses to open <paramref name="state"/> while nothing in Inventory V3 is open.</summary>
        bool AllowsOpening(InventoryUIScreenState state);

        /// <summary>
        /// True while this system blocks gameplay with a screen of its own. When the inventory closes while this is
        /// true, Inventory V3 leaves the cursor and the character lock as they are for this system to release.
        /// </summary>
        bool HoldsGameplay { get; }
    }
}
