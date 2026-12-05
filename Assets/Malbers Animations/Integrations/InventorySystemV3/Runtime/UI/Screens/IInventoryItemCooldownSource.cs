namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Optional source of per-item cooldowns for the hotbar. V3 has no cooldown rules of its own; a game that has them
    /// assigns an implementation to the loadout controller and the hotbar draws a sweep while an item cools down.
    /// </summary>
    public interface IInventoryItemCooldownSource
    {
        /// <summary>Remaining cooldown as 0 (ready) to 1 (just used) for <paramref name="itemId"/>.</summary>
        float GetCooldown(string itemId);
        /// <summary>Seconds left before <paramref name="itemId"/> can be used again, or 0.</summary>
        float GetRemainingSeconds(string itemId);
    }
}
