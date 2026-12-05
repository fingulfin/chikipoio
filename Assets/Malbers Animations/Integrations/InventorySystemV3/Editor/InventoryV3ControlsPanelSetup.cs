using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Builds the standalone controls panel prefab: the production UI controls screen on its own canvas, for a game's own
    /// settings menu. It finds the scene's <see cref="InventoryInputRouter"/> at runtime; call
    /// <see cref="InventoryControlsScreen.Open"/> to show it.
    /// </summary>
    public static class InventoryV3ControlsPanelSetup
    {
        public static readonly string PrefabPath = InventoryV3QuestForgeThemeAssets.Root + "/Prefabs/InventoryV3ControlsPanel.prefab";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Build Controls Panel Prefab")]
        public static string Build()
        {
            InventoryV3QuestForgeThemeAssets.EnsureAll();
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            var root = new GameObject("Inventory V3 Controls Panel", typeof(RectTransform));
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 60;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                root.AddComponent<GraphicRaycaster>();
                InventoryControlsScreen screen = InventoryControlsScreen.Build((RectTransform)root.transform, theme);
                screen.Configure(theme, null, null, true);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return "controls panel built: " + PrefabPath;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
