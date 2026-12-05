namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Stable migration map for V2 ArmourType serialized integer values (None plus 19 locations).</summary>
    public static class InventoryV2ArmourSlotMigration
    {
        private static readonly string[] SlotIds =
        {
            string.Empty, "head", "neck", "chest", "right-shoulder", "right-upper-arm",
            "right-lower-arm", "right-hand", "left-shoulder", "left-upper-arm",
            "left-lower-arm", "left-hand", "groin", "right-upper-leg", "right-lower-leg",
            "right-foot", "left-upper-leg", "left-lower-leg", "left-foot", "cape"
        };

        public static bool TryMapArmourLocation(int v2ArmourType, out string slotId)
        {
            if (v2ArmourType <= 0 || v2ArmourType >= SlotIds.Length)
            { slotId = string.Empty; return false; }
            slotId = SlotIds[v2ArmourType]; return true;
        }
    }
}
