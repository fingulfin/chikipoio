using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What the player chose to do with a vendor.</summary>
    public enum InventoryVendorChoice
    {
        Buy,
        Sell,
        Leave
    }

    /// <summary>
    /// Replaces Inventory V3's vendor dialogue with another dialogue system for one vendor. Add a component that
    /// implements this to the vendor's GameObject. When the vendor opens, <see cref="Begin"/> runs instead of the V3
    /// dialogue panel; call <paramref name="choose"/> once with the player's choice, and the Buy or Sell screen opens (or
    /// the vendor closes on Leave). Backing out of Buy or Sell starts the conversation again. Return false from
    /// <see cref="Begin"/> to use the V3 dialogue this time instead, for example when the other system is missing.
    /// </summary>
    public interface IInventoryVendorConversation
    {
        bool Begin(InventoryVendor vendor, Action<InventoryVendorChoice> choose);
    }
}
