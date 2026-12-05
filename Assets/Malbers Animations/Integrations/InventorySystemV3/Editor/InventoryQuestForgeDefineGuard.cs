using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Keeps MALBERS_QUESTFORGE honest. If QuestForge is removed while the symbol is still set, the project would stop
    /// compiling; this removes the symbol as soon as QuestForge's files go (and checks again whenever scripts reload).
    /// This assembly never references QuestForge, so it keeps compiling and running when QuestForge is missing.
    /// </summary>
    [InitializeOnLoad]
    public sealed class InventoryQuestForgeDefineGuard : AssetPostprocessor
    {
        static InventoryQuestForgeDefineGuard()
        {
            EditorApplication.delayCall += () => Repair(false);
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (deleted.Length == 0 && movedFrom.Length == 0) return;
            Repair(false);
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Integrations/Repair QuestForge Symbol")]
        private static void RepairFromMenu() => Repair(true);

        /// <summary>Removes MALBERS_QUESTFORGE when QuestForge is not installed. Returns true when it changed anything.</summary>
        public static bool Repair(bool report)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            bool enabled = InventoryQuestForgeIntegrationMenu.IsEnabled;
            bool installed = InventoryQuestForgeIntegrationMenu.IsInstalled;
            if (enabled && !installed)
            {
                InventoryQuestForgeIntegrationMenu.Disable();
                Debug.LogWarning("[Inventory V3] QuestForge is no longer in the project, so the MALBERS_QUESTFORGE symbol was removed " +
                                 "to keep the project compiling. Re-enable it from Tools > Malbers Animations > Inventory V3 > Integrations after reinstalling QuestForge.");
                return true;
            }
            if (report)
                Debug.Log(installed
                    ? $"[Inventory V3] QuestForge is installed and the integration is {(enabled ? "enabled" : "disabled")}. Nothing to repair."
                    : "[Inventory V3] QuestForge is not installed and the integration is off. Nothing to repair.");
            return false;
        }
    }
}
