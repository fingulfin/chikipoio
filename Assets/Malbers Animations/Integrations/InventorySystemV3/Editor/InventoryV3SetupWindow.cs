using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public sealed class InventoryV3SetupWindow : EditorWindow
    {
        private static readonly string DemoScene = InventoryV3PackagePaths.Combine("Scenes/InventoryV3Demo.unity");
        private Vector2 scroll;
        private readonly List<ValidationEntry> results = new List<ValidationEntry>();

        [MenuItem("Tools/Malbers Animations/Inventory V3/Setup and Validation", false, 20)]
        public static void OpenWindow()
        {
            GetWindow<InventoryV3SetupWindow>("Inventory V3");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Inventory System V3", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Installs the functional demo idempotently and validates the production wiring without changing V2 assets.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Demo Scene"))
                    EditorSceneManager.OpenScene(DemoScene, OpenSceneMode.Single);
                if (GUILayout.Button("Configure / Repair"))
                    InventoryV3DemoConfigurator.ConfigureDemoScene();
                if (GUILayout.Button("Validate")) ValidateScene();
            }

            if (GUILayout.Button("Open Unity Test Runner"))
                EditorApplication.ExecuteMenuItem("Window/General/Test Runner");

            EditorGUILayout.Space(8f);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (ValidationEntry result in results)
                EditorGUILayout.HelpBox(result.Message, result.Type);
            EditorGUILayout.EndScrollView();
        }

        private void ValidateScene()
        {
            results.Clear();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != DemoScene)
            {
                Add("Open InventoryV3Demo before validating.", MessageType.Error);
                return;
            }

            Require<InventoryV3Controller>(1, "inventory controller");
            Require<InventoryTabController>(1, "tab controller");
            Require<InventoryLoadoutController>(1, "equipment and hotbar controller");
            Require<InventoryWindowController>(1, "window/input controller");
            Require<InventoryActionRunner>(1, "item action runner");
            Require<InventoryUIStateCoordinator>(1, "UI state coordinator");
            Require<InventoryNotificationManager>(1, "notification manager");
            Require<InventoryNotificationPresenter>(1, "notification presenter");
            Require<InventoryInteractionPresenter>(1, "world interaction presenter");
            Require<InventoryWorldDropService>(1, "world drop service");
            Require<InventoryWorldSpawner>(3, "loot delivery spawners");
            Require<InventoryChest>(3, "persistent demo chests");
            Require<InventoryChestSlotDragHandler>(16, "dual-grid chest drag handlers");
            Require<InventoryWorldItem>(1, "world pickup");
            Require<InventoryLootBag>(1, "loot bag");
            Require<InventoryVendor>(3, "dynamic vendors");
            Require<InventoryVendorPriceListView>(1, "dynamic vendor price list");
            Require<InventoryShopCameraHook>(3, "shop camera hooks");
            Require<InventoryCookingStation>(1, "cooking station");
            Require<InventoryCurrencyAccount>(1, "player currency account");
            Require<InventoryQuestForgeAdapter>(1, "QuestForge adapter");

            InventoryV3Controller controller = FindSceneObjects<InventoryV3Controller>().FirstOrDefault();
            if (controller?.Catalog == null) Add("The inventory catalog is not assigned.", MessageType.Error);
            else
            {
                var ids = new HashSet<string>();
                foreach (InventoryItemDefinition item in controller.Catalog.Items)
                {
                    if (item == null) Add("Catalog contains a missing item reference.", MessageType.Error);
                    else if (string.IsNullOrWhiteSpace(item.ItemId)) Add($"{item.name} has no stable item ID.", MessageType.Error);
                    else if (!ids.Add(item.ItemId)) Add($"Duplicate item ID: {item.ItemId}", MessageType.Error);
                    else if (item.Icon == null) Add($"{item.DisplayName} has no icon.", MessageType.Warning);
                }
            }

            bool inBuild = EditorBuildSettings.scenes.Any(entry => entry.enabled && entry.path == DemoScene);
            Add(inBuild ? "Demo scene is enabled in Build Settings." : "Demo scene is missing from Build Settings.",
                inBuild ? MessageType.Info : MessageType.Warning);

            if (results.All(entry => entry.Type != MessageType.Error))
                results.Insert(0, new ValidationEntry("Validation passed with no blocking errors.", MessageType.Info));
        }

        private void Require<T>(int minimum, string label) where T : Component
        {
            int count = FindSceneObjects<T>().Count;
            Add(count >= minimum
                    ? $"Found {count} {label}."
                    : $"Expected at least {minimum} {label}; found {count}.",
                count >= minimum ? MessageType.Info : MessageType.Error);
        }

        private static List<T> FindSceneObjects<T>() where T : Component
        {
            Scene scene = SceneManager.GetActiveScene();
            return Resources.FindObjectsOfTypeAll<T>()
                .Where(value => value != null && value.gameObject.scene == scene)
                .ToList();
        }

        private void Add(string message, MessageType type) => results.Add(new ValidationEntry(message, type));

        private readonly struct ValidationEntry
        {
            public ValidationEntry(string message, MessageType type)
            {
                Message = message;
                Type = type;
            }

            public string Message { get; }
            public MessageType Type { get; }
        }
    }

}
