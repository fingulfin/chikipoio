#if MALBERS_QUESTFORGE
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>"Add QuestForge Reputation" on a vendor: adds the reputation component with default prices by standing.</summary>
    internal static class InventoryQuestForgeVendorReputationMenu
    {
        private const string MenuPath = "CONTEXT/InventoryVendor/Add QuestForge Reputation";

        [MenuItem(MenuPath)]
        private static void Add(MenuCommand command)
        {
            var vendor = command.context as InventoryVendor;
            if (vendor == null) return;
            InventoryQuestForgeVendorReputation reputation = Undo.AddComponent<InventoryQuestForgeVendorReputation>(vendor.gameObject);
            EditorGUIUtility.PingObject(reputation);
            Debug.Log($"[Inventory V3] Added QuestForge reputation to '{vendor.name}'. Pick a Faction or Character, or add QuestForge's " +
                      "Faction Member to the vendor. Prices by standing are filled in (Hostile refuses service).", vendor);
        }

        [MenuItem(MenuPath, true)]
        private static bool CanAdd(MenuCommand command) =>
            command.context is InventoryVendor vendor && vendor.GetComponent<InventoryQuestForgeVendorReputation>() == null;
    }
}
#endif
