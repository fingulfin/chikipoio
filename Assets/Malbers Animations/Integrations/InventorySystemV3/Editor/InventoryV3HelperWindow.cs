using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The Inventory V3 Helper: one window to set up a scene, create and find content, add world objects, check health,
    /// test in Play Mode and reach every maintenance tool. Built with UI Toolkit in the QuestForge Helper's style.
    /// Tools > Malbers Animations > Inventory V3 > Helper (Ctrl+Shift+I).
    /// </summary>
    public sealed class InventoryV3HelperWindow : EditorWindow
    {
        public const string MenuPath = "Tools/Malbers Animations/Inventory V3/Helper";
        private InventoryV3HelperFrame frame;
        private string pendingPage;
        private object pendingArgument;

        public InventoryV3HelperFrame Frame => frame;

        [MenuItem(MenuPath + " %#i", false, 0)]
        public static void Open()
        {
            InventoryV3HelperWindow window = GetWindow<InventoryV3HelperWindow>();
            window.titleContent = new GUIContent("Inventory V3", InventoryV3HelperUI.Logo);
            window.minSize = new Vector2(780f, 560f);
            window.Show();
        }

        /// <summary>Opens the Helper on a page (by id), passing it something to open.</summary>
        public static void OpenPage(string pageId, object argument = null)
        {
            Open();
            InventoryV3HelperWindow window = GetWindow<InventoryV3HelperWindow>();
            if (window.frame != null) window.frame.Select(pageId, argument);
            else { window.pendingPage = pageId; window.pendingArgument = argument; }
        }

        // Openers used by the inspectors' buttons.
        public static void OpenProjectSetup() => OpenPage(InventoryV3HomePage.PageId);
        public static void OpenSceneTools() => OpenPage(InventoryV3ScenePage.PageId, Selection.activeGameObject);
        public static void OpenPresentationSetup() => OpenPage(InventoryV3ScreensPage.PageId);
        public static void OpenNotificationSetup() => OpenPage(InventoryV3ScreensPage.PageId);
        public static void OpenControllerSetup() => OpenPage(InventoryV3ControlsPage.PageId);
        public static void OpenThemes() => OpenPage(InventoryV3ScreensPage.PageId, "themes");
        public static void OpenItemActions() => OpenPage(InventoryV3CreatePage.PageId, "action");
        public static void OpenHealth() => OpenPage(InventoryV3HealthPage.PageId);
        public static void OpenLibrary(Object asset = null) => OpenPage(InventoryV3LibraryPage.PageId, asset);

        public static List<InventoryV3HelperPage> CreatePages() => new List<InventoryV3HelperPage>
        {
            new InventoryV3HomePage(),
            new InventoryV3CreatePage(),
            new InventoryV3LibraryPage(),
            new InventoryV3ScenePage(),
            new InventoryV3ScreensPage(),
            new InventoryV3ControlsPage(),
            new InventoryV3HealthPage(),
            new InventoryV3PlayTestPage(),
            new InventoryV3SavesPage(),
            new InventoryV3CheckPage(),
            new InventoryV3ToolsPage(),
            new InventoryV3BugPage()
        };

        private void OnEnable()
        {
            EditorApplication.projectChanged += OnChanged;
            EditorApplication.hierarchyChanged += OnChanged;
            Undo.undoRedoPerformed += OnChanged;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += OnSceneSaved;
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += OnSceneSwitched;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnChanged;
            EditorApplication.hierarchyChanged -= OnChanged;
            Undo.undoRedoPerformed -= OnChanged;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaved -= OnSceneSaved;
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode -= OnSceneSwitched;
        }

        public void CreateGUI()
        {
            frame = new InventoryV3HelperFrame(rootVisualElement, CreatePages());
            if (pendingPage != null)
            {
                frame.Select(pendingPage, pendingArgument);
                pendingPage = null;
                pendingArgument = null;
            }
        }

        private void OnChanged() => frame?.RequestRefresh();
        private void OnSceneSaved(UnityEngine.SceneManagement.Scene scene) => frame?.RequestRefresh();
        private void OnSceneSwitched(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to) => frame?.RequestRefresh();
    }

    /// <summary>Opens the Helper by itself once per project, the first time Inventory V3 is imported.</summary>
    [InitializeOnLoad]
    internal static class InventoryV3HelperWelcome
    {
        static InventoryV3HelperWelcome()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                InventoryV3HelperSettings settings = InventoryV3HelperSettings.instance;
                if (settings.Welcomed) return;
                settings.Welcomed = true;
                InventoryV3HelperWindow.OpenPage(InventoryV3HomePage.PageId);
            };
        }
    }
}
