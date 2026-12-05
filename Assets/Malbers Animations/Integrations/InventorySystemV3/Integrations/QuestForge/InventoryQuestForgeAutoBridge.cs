#if MALBERS_QUESTFORGE
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Adds the QuestForge screen bridge and HUD obstruction to every Inventory V3 screen state when it wakes, so they are
    /// never saved into V3's shipped prefabs and scenes (projects without QuestForge would get missing scripts). A screen
    /// state that already has a bridge is left alone: add one yourself to change its settings, or add one and turn it off
    /// to keep a screen state out of QuestForge's stack.
    /// </summary>
    public static class InventoryQuestForgeAutoBridge
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            InventoryUIStateCoordinator.Awoken -= Attach;
            InventoryUIStateCoordinator.Awoken += Attach;
        }

        public static void Attach(InventoryUIStateCoordinator screens)
        {
            if (screens == null || screens.GetComponent<InventoryQuestForgeScreenBridge>() != null) return;
            screens.gameObject.AddComponent<InventoryQuestForgeScreenBridge>();
            if (screens.GetComponent<InventoryQuestForgeHudObstruction>() == null)
                screens.gameObject.AddComponent<InventoryQuestForgeHudObstruction>();
        }
    }
}
#endif
