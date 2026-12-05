using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Preview-first, Undo-safe one-click controller/input configuration and navigation repair for a production
    /// Inventory V3 canvas. Adopts an existing compatible EventSystem, replaces only an incompatible input module,
    /// assigns the V3 UI actions when none are set, and installs the focus/navigation components — without creating a
    /// second EventSystem or clobbering a customer's own action asset.
    /// </summary>
    public static class InventoryV3ControllerSetupPlanner
    {
        public static readonly string UiActionAssetPath =
            InventoryV3PackagePaths.Combine("Runtime/Input/InventoryV3 Inputs.inputactions");

        public static InventoryV3SetupPlan Build(GameObject selected)
        {
            Canvas canvas = InventoryV3ControllerReadinessService.ResolveCanvas(selected, out Scene scene);
            if (InventoryV3ControllerReadinessService.InputSystemUiModuleType() == null)
                return Conflict("CONTROLLER-INPUT-PACKAGE", "Install the Input System package",
                    "Controller support requires the Unity Input System package (InputSystemUIInputModule).", scene.name);
            if (!scene.IsValid() || !scene.isLoaded)
                return Conflict("CONTROLLER-SCENE", "Open an editable scene",
                    "Controller setup requires a loaded scene.", "No active scene");
            if (canvas == null)
                return Conflict("CONTROLLER-CANVAS", "Create or select the Inventory V3 UI",
                    "No Inventory V3 canvas was found. Create the production UI first, or select its Canvas.", scene.name);

            InventoryV3Controller[] controllers = FindScene<InventoryV3Controller>(scene);
            if (controllers.Length > 1)
                return Conflict("CONTROLLER-AUTHORITY", "Resolve inventory authority",
                    $"The scene has {controllers.Length} Inventory V3 controllers. Keep exactly one before configuring controller support.", scene.name);
            if (FindScene<EventSystem>(scene).Length > 1)
                return Conflict("CONTROLLER-EVENTSYSTEM", "Resolve EventSystem authority",
                    "Multiple EventSystems exist. Keep exactly one so controller setup can adopt it without creating another.", scene.name);

            bool pending = !IsFullyConfigured(canvas, scene);
            var steps = new List<IInventoryV3SetupStep> { new ControllerSetupStep(canvas, scene, pending) };
            return new InventoryV3SetupPlan("Configure controller support", InventoryV3SetupTemplate.FullFeature, steps);
        }

        public static InventoryV3SetupReport Execute(GameObject selected)
        {
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(Build(selected));
            if (report.Succeeded)
            {
                Scene scene = Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid()
                    ? Selection.activeGameObject.scene : SceneManager.GetActiveScene();
                if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            }
            return report;
        }

        public static InventoryV3SetupPlan BuildRepair(GameObject selected)
        {
            Canvas canvas = InventoryV3ControllerReadinessService.ResolveCanvas(selected, out Scene scene);
            if (canvas == null)
                return Conflict("CONTROLLER-REPAIR-CANVAS", "Select the Inventory V3 UI",
                    "Select the Inventory V3 canvas whose controller navigation should be repaired.", scene.name);
            var steps = new List<IInventoryV3SetupStep> { new NavigationRepairStep(canvas, scene) };
            return new InventoryV3SetupPlan("Repair controller navigation", InventoryV3SetupTemplate.FullFeature, steps);
        }

        public static InventoryV3SetupReport ExecuteRepair(GameObject selected) =>
            InventoryV3SetupExecutor.Execute(BuildRepair(selected));

        // Fully configured means the readiness service reports no blocking errors AND no navigation/module warnings
        // that this operation can fix (so a green checklist keeps the apply button disabled/idempotent).
        private static bool IsFullyConfigured(Canvas canvas, Scene scene)
        {
            InventoryV3ControllerReadinessReport report = InventoryV3ControllerReadinessService.Evaluate(canvas, scene);
            return report.Checks.Where(check => IsFixable(check.Id)).All(check => check.Passed);
        }

        // The deterministic checks this operation always achieves regardless of the canvas hierarchy. Navigation
        // groups and per-screen focus contexts depend on the shipped template's hierarchy, so they are intentionally
        // excluded here: a custom canvas can be fully "controller configured" without the shipped feature screens,
        // and this keeps the one-click operation idempotent instead of always reporting pending work.
        private static bool IsFixable(string id)
        {
            switch (id)
            {
                case "EVENTSYSTEM":
                case "UI-MODULE":
                case "NO-DUPLICATE-MODULE":
                case "UI-ACTIONS":
                case "ROUTER":
                case "ROUTER-ACTIONS":
                case "FOCUS-CONTROLLER":
                case "NAV-COORDINATOR":
                case "NO-NAVIGABLE-BACKDROP":
                    return true;
                default:
                    return false;
            }
        }

        private static InventoryV3SetupStepResult ConfigureController(InventoryV3SetupExecutionContext context, Canvas canvas, Scene scene)
        {
            EnsureEventSystemAndModule(context, scene);
            EnsureRouter(context, canvas);
            EnsureFocusComponents(context, canvas);
            InventoryV3NavigationSetup.Configure(canvas);
            FixNavigableBackdrops(context, canvas);
            EditorSceneManager.MarkSceneDirty(scene);

            InventoryV3ControllerReadinessReport report = InventoryV3ControllerReadinessService.Evaluate(canvas, scene);
            if (report.ErrorCount > 0)
                return InventoryV3SetupStepResult.Failure("Controller setup still has blocking issues: " +
                    string.Join(" | ", report.Checks.Where(check => !check.Passed && check.Severity == InventoryV3IssueSeverity.Error)
                        .Take(3).Select(check => check.Label)));
            return InventoryV3SetupStepResult.Success(
                "Configured the EventSystem input module, UI actions, input router, focus controller, navigation coordinator, and explicit navigation graph.");
        }

        private static void EnsureEventSystemAndModule(InventoryV3SetupExecutionContext context, Scene scene)
        {
            EventSystem[] systems = FindScene<EventSystem>(scene);
            EventSystem eventSystem = systems.FirstOrDefault();
            if (eventSystem == null)
            {
                // No EventSystem exists: create exactly one. An existing one is always adopted (never a second).
                var owner = new GameObject("Inventory V3 EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(owner, scene);
                context.RegisterCreatedObject(owner);
                eventSystem = owner.GetComponent<EventSystem>();
            }

            Type inputModuleType = InventoryV3ControllerReadinessService.InputSystemUiModuleType();
            if (inputModuleType == null) return;

            StandaloneInputModule legacy = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacy != null) Undo.DestroyObjectImmediate(legacy);

            Component module = eventSystem.GetComponent(inputModuleType) ?? Undo.AddComponent(eventSystem.gameObject, inputModuleType);
            AssignActionAssetIfEmpty(module, inputModuleType);
        }

        private static void EnsureRouter(InventoryV3SetupExecutionContext context, Canvas canvas)
        {
            InventoryInputRouter router = canvas.GetComponent<InventoryInputRouter>();
            if (router == null) router = Undo.AddComponent<InventoryInputRouter>(canvas.gameObject);

            // Inspect and assign via SerializedObject so the Editor assembly keeps no hard Input System dependency.
            var serialized = new SerializedObject(router);
            SerializedProperty actions = serialized.FindProperty("actions");
            if (actions == null || actions.objectReferenceValue != null) return;

            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(UiActionAssetPath);
            if (asset == null) return;
            context.RecordObject(router);
            actions.objectReferenceValue = asset;
            serialized.ApplyModifiedProperties();
            context.MarkDirty(router);
        }

        private static void EnsureFocusComponents(InventoryV3SetupExecutionContext context, Canvas canvas)
        {
            GameObject owner = canvas.gameObject;
            if (owner.GetComponent<InventoryUINavigationCoordinator>() == null)
                Undo.AddComponent<InventoryUINavigationCoordinator>(owner);
            InventoryUIFocusController focus = owner.GetComponent<InventoryUIFocusController>();
            if (focus == null) focus = Undo.AddComponent<InventoryUIFocusController>(owner);

            // Best-effort deterministic references; deep per-screen context authoring is provided by the shipped
            // template and is intentionally not fabricated here.
            SetReference(context, focus, "stateCoordinator", owner.GetComponent<InventoryUIStateCoordinator>());
            SetReference(context, focus, "input", owner.GetComponent<InventoryInputRouter>());
        }

        private static void FixNavigableBackdrops(InventoryV3SetupExecutionContext context, Canvas canvas)
        {
            foreach (Selectable selectable in canvas.GetComponentsInChildren<Selectable>(true))
            {
                if (selectable == null || selectable.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (selectable.navigation.mode == Navigation.Mode.None) continue;
                context.RecordObject(selectable);
                selectable.navigation = new Navigation { mode = Navigation.Mode.None };
                context.MarkDirty(selectable);
            }
        }

        private static void AssignActionAssetIfEmpty(Component module, Type moduleType)
        {
            System.Reflection.PropertyInfo assetProperty = moduleType.GetProperty("actionsAsset");
            if (assetProperty == null) return;
            // Unity's default UI actions count as empty: Unity adds them to every EventSystem (see IsUnityDefaultUIActions).
            UnityEngine.Object current = assetProperty.GetValue(module, null) as UnityEngine.Object;
            if (current != null && !InventoryV3ControllerReadinessService.IsUnityDefaultUIActions(current)) return;

            Type assetType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("UnityEngine.InputSystem.InputActionAsset", false))
                .FirstOrDefault(type => type != null);
            if (assetType == null) return;

            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath(UiActionAssetPath, assetType);
            if (asset != null) assetProperty.SetValue(module, asset, null);
        }

        private static void SetReference(InventoryV3SetupExecutionContext context, UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            if (target == null || value == null) return;
            var serialized = new SerializedObject(target);
            SerializedProperty reference = serialized.FindProperty(property);
            if (reference == null || reference.objectReferenceValue == value) return;
            context.RecordObject(target);
            reference.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            context.MarkDirty(target);
        }

        private static InventoryV3SetupPlan Conflict(string id, string title, string description, string target) =>
            new InventoryV3SetupPlan("Configure controller support", InventoryV3SetupTemplate.FullFeature,
                new[] { new InventoryV3PreviewSetupStep(id, title, description, target, InventoryV3SetupOperationKind.Conflict) });

        private static T[] FindScene<T>(Scene scene) where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == scene).ToArray();

        private sealed class ControllerSetupStep : IInventoryV3SetupStep
        {
            private readonly Canvas canvas;
            private readonly Scene scene;
            private readonly bool pending;
            public ControllerSetupStep(Canvas canvas, Scene scene, bool pending) { this.canvas = canvas; this.scene = scene; this.pending = pending; }
            public string Id => "CONTROLLER-CONFIGURE";
            public string Title => "Configure controller support";
            public string Description =>
                "Adopts the existing EventSystem (or creates one only when none exists), replaces an incompatible input module, assigns the V3 UI actions when unset, and installs the focus controller, navigation coordinator, and explicit navigation graph.";
            public string Target => canvas != null ? canvas.name : scene.name;
            public InventoryV3SetupOperationKind Kind => pending ? InventoryV3SetupOperationKind.Repair : InventoryV3SetupOperationKind.Skip;
            public bool IsExecutable => pending;
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => ConfigureController(context, canvas, scene);
        }

        private sealed class NavigationRepairStep : IInventoryV3SetupStep
        {
            private readonly Canvas canvas;
            private readonly Scene scene;
            public NavigationRepairStep(Canvas canvas, Scene scene) { this.canvas = canvas; this.scene = scene; }
            public string Id => "CONTROLLER-REPAIR-NAV";
            public string Title => "Repair controller navigation";
            public string Description =>
                "Rebuilds the shipped explicit navigation graph and disables navigation on any full-screen backdrop. Authored navigation outside the known groups is left untouched.";
            public string Target => canvas != null ? canvas.name : scene.name;
            public InventoryV3SetupOperationKind Kind => InventoryV3SetupOperationKind.Repair;
            public bool IsExecutable => true;
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context)
            {
                if (canvas.GetComponent<InventoryUINavigationCoordinator>() == null)
                    Undo.AddComponent<InventoryUINavigationCoordinator>(canvas.gameObject);
                InventoryV3NavigationSetup.Configure(canvas);
                FixNavigableBackdrops(context, canvas);
                EditorSceneManager.MarkSceneDirty(scene);
                return InventoryV3SetupStepResult.Success("Rebuilt the explicit navigation graph and normalized backdrop navigation.");
            }
        }
    }

    /// <summary>Read-only "Test Controller Focus" preview: resolves the initial control for a chosen screen context.</summary>
    public sealed class InventoryV3ControllerFocusPreview
    {
        private InventoryV3ControllerFocusPreview(InventoryUIScreenState state, GameObject root, GameObject initial, string message)
        {
            State = state;
            Root = root;
            InitialControl = initial;
            Message = message;
        }

        public InventoryUIScreenState State { get; }
        public GameObject Root { get; }
        public GameObject InitialControl { get; }
        public string Message { get; }
        public bool HasTarget => InitialControl != null;

        public static InventoryV3ControllerFocusPreview Resolve(Canvas canvas, InventoryUIScreenState state)
        {
            if (canvas == null)
                return new InventoryV3ControllerFocusPreview(state, null, null, "No Inventory V3 canvas is available.");
            InventoryUIFocusController focus = canvas.GetComponent<InventoryUIFocusController>();
            if (focus == null)
                return new InventoryV3ControllerFocusPreview(state, null, null, "No focus controller is present on the canvas.");

            GameObject root = null;
            Selectable first = null;
            var serialized = new SerializedObject(focus);
            SerializedProperty contexts = serialized.FindProperty("contexts");
            if (contexts != null)
            {
                for (int i = 0; i < contexts.arraySize; i++)
                {
                    SerializedProperty element = contexts.GetArrayElementAtIndex(i);
                    if ((element.FindPropertyRelative("state")?.enumValueIndex ?? -1) != (int)state) continue;
                    root = element.FindPropertyRelative("root")?.objectReferenceValue as GameObject;
                    first = element.FindPropertyRelative("firstSelection")?.objectReferenceValue as Selectable;
                    break;
                }
            }

            if (root == null && first == null)
                return new InventoryV3ControllerFocusPreview(state, null, null,
                    $"No focus context is configured for '{state}'. Controller focus would fall back to the canvas.");

            GameObject initial = first != null ? first.gameObject : FirstNavigable(root);
            string message = initial != null
                ? $"Initial control for '{state}': {initial.name}."
                : $"'{state}' has a context root but no navigable initial control.";
            return new InventoryV3ControllerFocusPreview(state, root, initial, message);
        }

        /// <summary>Applies the preview by selecting/pinging the resolved control (read-only until this is called).</summary>
        public void Apply()
        {
            if (InitialControl == null) return;
            Selection.activeGameObject = InitialControl;
            EditorGUIUtility.PingObject(InitialControl);
            if (Application.isPlaying && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(InitialControl);
        }

        // Mirror of the runtime focus controller's first-navigable rule: first active, interactable, navigable child.
        private static GameObject FirstNavigable(GameObject root)
        {
            if (root == null) return null;
            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>(false))
                if (selectable != null && selectable.IsActive() && selectable.IsInteractable() &&
                    selectable.navigation.mode != Navigation.Mode.None)
                    return selectable.gameObject;
            return null;
        }
    }
}
