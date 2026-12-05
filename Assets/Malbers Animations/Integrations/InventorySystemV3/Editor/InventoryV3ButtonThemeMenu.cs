using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Re-bakes every themed action button in the open scene(s) after the shared theme palette changes.</summary>
    internal static class InventoryV3ButtonThemeMenu
    {
        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Apply Button Themes In Scene")]
        private static void ApplyInScene()
        {
            InventoryButtonTheme[] themed = Object.FindObjectsByType<InventoryButtonTheme>(
                FindObjectsInactive.Include);
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Apply Inventory V3 Button Themes");
            int group = Undo.GetCurrentGroup();
            int count = 0;
            foreach (InventoryButtonTheme themeComponent in themed)
            {
                Button button = themeComponent.GetComponent<Button>();
                if (button != null) Undo.RecordObject(button, "Apply Button Theme");
                themeComponent.Apply();
                if (button != null) EditorUtility.SetDirty(button);
                count++;
            }
            Undo.CollapseUndoOperations(group);
            Debug.Log($"[Inventory V3] Applied button themes to {count} button(s) in the open scene(s).");
        }
    }
}
