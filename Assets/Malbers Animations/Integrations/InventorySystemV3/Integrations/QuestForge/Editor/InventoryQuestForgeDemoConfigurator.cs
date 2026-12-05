#if MALBERS_QUESTFORGE
using System.Linq;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>
    /// Sets up the QuestForge demo in InventoryV3Demo. The scene only ever holds Inventory V3 components: the quests,
    /// QuestManager and reporter are built in Play Mode by <see cref="InventoryQuestForgeDemoQuests"/>, and the screen
    /// bridge attaches itself (<see cref="InventoryQuestForgeAutoBridge"/>), so the shipped scene opens cleanly in
    /// projects without QuestForge. Also removes what older versions saved into the scene and the Data/QuestForge assets.
    /// </summary>
    public static class InventoryQuestForgeDemoConfigurator
    {
        public const string DemoObjectName = "Inventory V3 QuestForge Demo";
        private const string LegacyReporterName = "Inventory V3 QuestForge Reporter";
        private static readonly string LegacyRoot = MalbersAnimations.InventorySystem.V3.Editor.InventoryV3PackagePaths.Combine("Data/QuestForge");

        [MenuItem("Tools/Malbers Animations/Inventory V3/Integrations/Configure QuestForge Demo")]
        public static void Configure()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "InventoryV3Demo") { Debug.LogError("[Inventory V3] Open InventoryV3Demo first."); return; }
            InventoryV3Controller inventory = Object.FindAnyObjectByType<InventoryV3Controller>();
            InventoryQuestRewardService service = Object.FindAnyObjectByType<InventoryQuestRewardService>();
            InventoryQuestForgeAdapter adapter = Object.FindAnyObjectByType<InventoryQuestForgeAdapter>();
            InventoryItemDefinition ore = Item(inventory, "malbers.v3.demo.iron-ore");
            InventoryItemDefinition apple = Item(inventory, "malbers.v3.demo.red-apple");
            InventoryItemDefinition whetstone = Item(inventory, "malbers.v3.demo.whetstone");
            InventoryCurrencyAccount account = Object.FindAnyObjectByType<InventoryCurrencyAccount>();
            InventoryCurrencyDefinition gold = AssetDatabase.FindAssets("t:InventoryCurrencyDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(value => value != null && value.CurrencyId == "malbers.v3.currency.gold");
            if (inventory == null || service == null || adapter == null || ore == null || apple == null || account == null || gold == null)
            { Debug.LogError("[Inventory V3] QuestForge demo dependencies are incomplete. Run Configure Functional Demo first."); return; }

            int removed = RemoveLegacy();
            GameObject root = GameObject.Find(DemoObjectName);
            if (root == null) { root = new GameObject(DemoObjectName); Undo.RegisterCreatedObjectUndo(root, "Add QuestForge demo"); }
            InventoryQuestForgeDemoQuests demo = root.GetComponent<InventoryQuestForgeDemoQuests>() ?? Undo.AddComponent<InventoryQuestForgeDemoQuests>(root);
            demo.EditorConfigure(ore, apple, gold, whetstone, adapter);
            adapter.EditorConfigure(inventory, null);
            service.EditorConfigure(inventory, account);
            EditorUtility.SetDirty(demo);
            EditorUtility.SetDirty(adapter);
            EditorUtility.SetDirty(service);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Inventory V3] QuestForge demo configured: its quests are built in Play Mode" +
                      (removed > 0 ? $"; removed {removed} QuestForge object(s) older versions saved into the scene." : "."));
        }

        /// <summary>
        /// Removes the QuestForge components and assets older versions saved into the demo (they're missing scripts in
        /// projects without QuestForge). Returns how many scene objects or components went.
        /// </summary>
        public static int RemoveLegacy()
        {
            int removed = 0;
            GameObject reporter = GameObject.Find(LegacyReporterName);
            if (reporter != null) { Undo.DestroyObjectImmediate(reporter); removed++; }
            GameObject root = GameObject.Find(DemoObjectName);
            if (root != null)
                foreach (Component component in root.GetComponents<Component>())
                    if (component is QuestManager || component is QuestForgeUIStateCoordinator || component is QuestEventReporter)
                    { Undo.DestroyObjectImmediate(component); removed++; }
            if (root != null) removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
            foreach (InventoryUIStateCoordinator screens in Object.FindObjectsByType<InventoryUIStateCoordinator>(FindObjectsInactive.Include))
                foreach (Component component in screens.GetComponents<Component>())
                {
                    if (!(component is InventoryQuestForgeScreenBridge) && !(component is InventoryQuestForgeHudObstruction)) continue;
                    // Ones that come from a prefab are removed in the prefab, not as a scene override.
                    if (PrefabUtility.IsPartOfPrefabInstance(component) && !PrefabUtility.IsAddedComponentOverride(component)) continue;
                    Undo.DestroyObjectImmediate(component);
                    removed++;
                }
            if (AssetDatabase.IsValidFolder(LegacyRoot)) AssetDatabase.DeleteAsset(LegacyRoot);
            return removed;
        }

        private static InventoryItemDefinition Item(InventoryV3Controller inventory, string itemId) =>
            inventory?.Catalog?.Items.FirstOrDefault(value => value != null && value.ItemId == itemId);
    }
}
#endif
