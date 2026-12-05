using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Adds the Effects Codex (feature 15) to a production UI (v2) canvas: built on the Screen Layer, registered with the
    /// feature showcase, listed in the Feature Index. Adds only what is missing, so it also upgrades a canvas built before
    /// the Codex existed. The demo turns its Developer Tools (the Try it buttons) on; customer canvases start with them off.
    /// </summary>
    public static class InventoryV3EffectsCodexSetup
    {
        /// <summary>Adds the Codex to <paramref name="canvas"/> when missing. Returns 1 when it added it.</summary>
        public static int AddCodex(GameObject canvas, InventoryUITheme theme, bool developerTools)
        {
            if (canvas == null) return 0;
            var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
            InventoryEffectsCodexScreen screen = canvas.GetComponentInChildren<InventoryEffectsCodexScreen>(true);
            int added = 0;
            if (screen == null)
            {
                Transform safe = canvas.transform.Find(InventoryV3ProductionUIv2Setup.SafeAreaName);
                Transform parent = safe != null ? safe : canvas.transform;
                var layer = parent.Find(InventoryV3ProductionUIv2Setup.ScreenLayerName) as RectTransform;
                if (layer == null) return 0;
                if (theme == null) theme = canvas.GetComponent<InventoryThemeScope>()?.Theme;
                screen = InventoryEffectsCodexScreen.Build(layer, theme);
                screen.Configure(showcase, theme, canvas.GetComponent<InventoryInputRouter>(), screen.Window);
                added = 1;
            }
            screen.DeveloperTools = developerTools;
            screen.SetCatalogs(InventoryV3StatusEffectLibrary.Catalog,
                AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath));
            EditorUtility.SetDirty(screen);
            if (showcase != null && showcase.GetScreen(InventoryEffectsCodexScreen.CodexFeatureIndex) != screen)
            {
                showcase.RegisterScreen(screen);
                EditorUtility.SetDirty(showcase);
                added = Mathf.Max(added, 1);
            }
            return added;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Add Effects Codex To Production UI v2")]
        private static void AddToPrefabFromMenu() => Debug.Log("[Inventory V3] " + AddCodexToPrefab(true));

        /// <summary>Adds the Codex to the v2 prefab asset when missing, without rebuilding it (scenes using it keep their overrides).</summary>
        public static string AddCodexToPrefab(bool developerTools)
        {
            string path = InventoryV3ProductionUIv2Setup.V2Path;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return "the v2 prefab is missing.";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "the v2 prefab has no canvas.";
                int added = AddCodex(canvas.gameObject, InventoryV3ThemeAssets.PrefabTheme(path), developerTools);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return added > 0 ? "added the Effects Codex to the v2 prefab." : "the v2 prefab already has the Effects Codex.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// The demo scene's canvas gets the Codex: through the v2 prefab when the canvas is an instance of it (so every demo
        /// scene gets it), else straight into the scene. Developer Tools on. Returns true when anything was added.
        /// </summary>
        public static bool EnsureInScene()
        {
            InventoryV3Controller controller = Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include);
            if (controller == null) return false;
            GameObject canvas = controller.gameObject;
            if (canvas.GetComponentInChildren<InventoryEffectsCodexScreen>(true) != null)
            {
                // Present already: make sure the scene's showcase knows it (an overridden screen list keeps its own copy).
                var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
                InventoryEffectsCodexScreen existing = canvas.GetComponentInChildren<InventoryEffectsCodexScreen>(true);
                if (showcase == null || showcase.GetScreen(InventoryEffectsCodexScreen.CodexFeatureIndex) == existing) return false;
                showcase.RegisterScreen(existing);
                EditorUtility.SetDirty(showcase);
                EditorSceneManager.MarkSceneDirty(canvas.scene);
                return true;
            }
            GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(canvas);
            if (source != null && AssetDatabase.GetAssetPath(source) == InventoryV3ProductionUIv2Setup.V2Path)
            {
                AddCodexToPrefab(true);
                // The scene's showcase may hold its own (overridden) screen list: register there too.
                var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
                InventoryEffectsCodexScreen inScene = canvas.GetComponentInChildren<InventoryEffectsCodexScreen>(true);
                if (showcase != null && inScene != null && showcase.GetScreen(InventoryEffectsCodexScreen.CodexFeatureIndex) != inScene)
                {
                    showcase.RegisterScreen(inScene);
                    EditorUtility.SetDirty(showcase);
                }
                EditorSceneManager.MarkSceneDirty(canvas.scene);
                return true;
            }
            int group = Undo.GetCurrentGroup();
            Undo.RegisterFullObjectHierarchyUndo(canvas, "Add Effects Codex");
            int added = AddCodex(canvas, controller.Theme, true);
            Undo.CollapseUndoOperations(group);
            if (added > 0) EditorSceneManager.MarkSceneDirty(canvas.scene);
            return added > 0;
        }
    }
}
