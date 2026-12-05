using UnityEditor;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>The notification category styles V3 ships with, created on first use.</summary>
    public static class InventoryV3NotificationStyleAssets
    {
        public static string DefaultPath => InventoryV3PackagePaths.Root + "/UI/InventoryV3_NotificationStyles.asset";

        /// <summary>Loads the default styles, creating them if they are missing.</summary>
        public static InventoryNotificationStyles EnsureDefault()
        {
            var styles = AssetDatabase.LoadAssetAtPath<InventoryNotificationStyles>(DefaultPath);
            if (styles != null) return styles;
            styles = UnityEngine.ScriptableObject.CreateInstance<InventoryNotificationStyles>();
            styles.ResetToDefaults();
            AssetDatabase.CreateAsset(styles, DefaultPath);
            AssetDatabase.SaveAssets();
            return styles;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Create/Notification Styles")]
        private static void CreateFromMenu()
        {
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Inventory Notification Styles.asset");
            var styles = UnityEngine.ScriptableObject.CreateInstance<InventoryNotificationStyles>();
            styles.ResetToDefaults();
            AssetDatabase.CreateAsset(styles, path);
            Selection.activeObject = styles;
        }
    }
}
