using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Result of a single controller-readiness check, ready to render as a checklist row.</summary>
    public sealed class InventoryV3ControllerCheck
    {
        public InventoryV3ControllerCheck(string id, string label, bool passed,
            InventoryV3IssueSeverity severity, string detail, UnityEngine.Object context = null)
        {
            Id = id;
            Label = label;
            Passed = passed;
            Severity = severity;
            Detail = detail ?? string.Empty;
            Context = context;
        }

        public string Id { get; }
        public string Label { get; }
        public bool Passed { get; }
        public InventoryV3IssueSeverity Severity { get; }
        public string Detail { get; }
        public UnityEngine.Object Context { get; }
    }

    /// <summary>
    /// Read-only controller/input readiness for a production Inventory V3 canvas. Never mutates its targets; the
    /// one-click configure and repair operations live in <see cref="InventoryV3ControllerSetupPlanner"/>.
    /// </summary>
    public sealed class InventoryV3ControllerReadinessReport
    {
        private readonly List<InventoryV3ControllerCheck> checks;

        internal InventoryV3ControllerReadinessReport(Canvas canvas, Scene scene, string activeInputHandling,
            IEnumerable<InventoryV3ControllerCheck> source)
        {
            Canvas = canvas;
            Scene = scene;
            ActiveInputHandling = activeInputHandling ?? "Unknown";
            checks = (source ?? Array.Empty<InventoryV3ControllerCheck>()).Where(check => check != null).ToList();
        }

        public Canvas Canvas { get; }
        public Scene Scene { get; }
        public bool HasCanvas => Canvas != null;
        public string ActiveInputHandling { get; }
        public IReadOnlyList<InventoryV3ControllerCheck> Checks => checks;

        public int ErrorCount => checks.Count(check => !check.Passed && check.Severity == InventoryV3IssueSeverity.Error);
        public int WarningCount => checks.Count(check => !check.Passed && check.Severity == InventoryV3IssueSeverity.Warning);
        public int PassedCount => checks.Count(check => check.Passed);
        public bool IsReady => ErrorCount == 0 && WarningCount == 0;

        public InventoryV3ValidationResult ToValidationResult()
        {
            return new InventoryV3ValidationResult(checks
                .Where(check => !check.Passed)
                .Select(check => new InventoryV3ValidationIssue(
                    "INV3-CONTROLLER-READY-" + check.Id, check.Severity, $"{check.Label}: {check.Detail}", check.Context)));
        }
    }

    /// <summary>Read-only detection of controller/input configuration on a production Inventory V3 canvas.</summary>
    public static class InventoryV3ControllerReadinessService
    {
        public static InventoryV3ControllerReadinessReport EvaluateActiveScene()
        {
            Canvas canvas = ResolveCanvas(null, out Scene scene);
            return Evaluate(canvas, scene);
        }

        public static InventoryV3ControllerReadinessReport Evaluate(GameObject selected)
        {
            Canvas canvas = ResolveCanvas(selected, out Scene scene);
            return Evaluate(canvas, scene);
        }

        public static InventoryV3ControllerReadinessReport Evaluate(Canvas canvas)
        {
            Scene scene = canvas != null ? canvas.gameObject.scene : SceneManager.GetActiveScene();
            return Evaluate(canvas, scene);
        }

        public static InventoryV3ControllerReadinessReport Evaluate(Canvas canvas, Scene scene)
        {
            var checks = new List<InventoryV3ControllerCheck>();
            string activeInputHandling = DescribeActiveInputHandling(out int handler);

            Type inputModuleType = InputSystemUiModuleType();
            bool inputSystemPresent = inputModuleType != null;
            checks.Add(new InventoryV3ControllerCheck("INPUT-PACKAGE", "Input System package present",
                inputSystemPresent, InventoryV3IssueSeverity.Error,
                inputSystemPresent
                    ? "The Unity Input System package is installed."
                    : "Install the Unity Input System package; the controller UI backend requires InputSystemUIInputModule."));

            // Active Input Handling: New-Input-only (1) or Both (2) is required for the New Input UI module.
            checks.Add(new InventoryV3ControllerCheck("ACTIVE-INPUT", "Active Input Handling compatible",
                handler == 1 || handler == 2, handler == 0 ? InventoryV3IssueSeverity.Error : InventoryV3IssueSeverity.Information,
                $"Player Settings → Active Input Handling is '{activeInputHandling}'. " + (handler == 0
                    ? "Set it to 'Input System Package (New)' or 'Both' so the New Input UI module drives the EventSystem."
                    : "This supports the New Input UI module.")));

            if (canvas == null)
            {
                checks.Add(new InventoryV3ControllerCheck("CANVAS", "Inventory V3 canvas found", false,
                    InventoryV3IssueSeverity.Error,
                    "No Inventory V3 UI canvas was found in the active scene. Create the production UI first, then re-run this check."));
                return new InventoryV3ControllerReadinessReport(null, scene, activeInputHandling, checks);
            }

            GameObject owner = canvas.gameObject;

            // EventSystem authority.
            EventSystem[] systems = FindScene<EventSystem>(scene);
            checks.Add(new InventoryV3ControllerCheck("EVENTSYSTEM", "Exactly one EventSystem",
                systems.Length == 1, InventoryV3IssueSeverity.Error,
                systems.Length == 0 ? "No EventSystem exists in the scene." :
                systems.Length == 1 ? $"One EventSystem: '{systems[0].name}'." :
                $"{systems.Length} EventSystems exist. Keep exactly one so input is not split across objects.",
                systems.Length > 0 ? systems[0] : null));

            EventSystem eventSystem = systems.FirstOrDefault();
            Component newModule = eventSystem != null && inputModuleType != null ? eventSystem.GetComponent(inputModuleType) : null;
            StandaloneInputModule legacyModule = eventSystem != null ? eventSystem.GetComponent<StandaloneInputModule>() : null;

            checks.Add(new InventoryV3ControllerCheck("UI-MODULE", "Input System UI module in use",
                newModule != null, InventoryV3IssueSeverity.Error,
                newModule != null ? "The EventSystem uses InputSystemUIInputModule." :
                legacyModule != null ? "The EventSystem still uses the legacy StandaloneInputModule, which does not work under New-Input-only projects." :
                "The EventSystem has no UI input module.",
                eventSystem));

            checks.Add(new InventoryV3ControllerCheck("NO-DUPLICATE-MODULE", "No duplicate input module",
                !(newModule != null && legacyModule != null), InventoryV3IssueSeverity.Warning,
                newModule != null && legacyModule != null
                    ? "Both an Input System UI module and a legacy StandaloneInputModule are present; remove the legacy one."
                    : "No conflicting input modules were found.",
                eventSystem));

            UnityEngine.Object moduleActions = ReadActionsAsset(newModule, inputModuleType);
            bool unityDefault = IsUnityDefaultUIActions(moduleActions);
            checks.Add(new InventoryV3ControllerCheck("UI-ACTIONS", "UI actions assigned to the module",
                moduleActions != null && !unityDefault, InventoryV3IssueSeverity.Warning,
                unityDefault ? "The UI module uses Unity's default UI actions, where the right stick also moves the selected slot instead of scrolling the details. Run controller setup to use Inventory V3's UI actions." :
                moduleActions != null ? $"The UI module uses '{moduleActions.name}'." :
                    "Assign the Inventory V3 UI action asset (or a compatible one) to the Input System UI module.",
                eventSystem));

            // Inventory router.
            InventoryInputRouter router = owner.GetComponent<InventoryInputRouter>() ?? FindScene<InventoryInputRouter>(scene).FirstOrDefault();
            checks.Add(new InventoryV3ControllerCheck("ROUTER", "Inventory input router present",
                router != null, InventoryV3IssueSeverity.Error,
                router != null ? "The Inventory V3 input router is present." :
                    "Add an Inventory Input Router so gamepad commands reach the inventory UI.",
                router));
            // Read the router's action asset via SerializedObject so the Editor assembly keeps no hard Input System
            // dependency (a customer without the Input System package must still be able to open this Helper).
            UnityEngine.Object routerActions = router != null
                ? new SerializedObject(router).FindProperty("actions")?.objectReferenceValue
                : null;
            checks.Add(new InventoryV3ControllerCheck("ROUTER-ACTIONS", "Router action asset assigned",
                router != null && routerActions != null, InventoryV3IssueSeverity.Warning,
                router == null ? "No router to inspect." :
                routerActions != null ? $"The router uses '{routerActions.name}'." :
                    "Assign the router's action asset so it can bind inventory commands.",
                router));

            // Focus authority.
            InventoryUIFocusController focus = owner.GetComponent<InventoryUIFocusController>();
            checks.Add(new InventoryV3ControllerCheck("FOCUS-CONTROLLER", "Focus controller present",
                focus != null, InventoryV3IssueSeverity.Error,
                focus != null ? "The deterministic focus controller is present." :
                    "Add an Inventory UI Focus Controller so controller focus is restored for every screen.",
                focus));

            InventoryUINavigationCoordinator coordinator = owner.GetComponent<InventoryUINavigationCoordinator>();
            checks.Add(new InventoryV3ControllerCheck("NAV-COORDINATOR", "Navigation coordinator present",
                coordinator != null, InventoryV3IssueSeverity.Warning,
                coordinator != null ? "The navigation coordinator will rebuild the graph as screens change." :
                    "Add an Inventory UI Navigation Coordinator so the explicit graph rebuilds when screens change.",
                coordinator));

            // Focus contexts (read-only via SerializedObject, so the runtime assembly needs no editor accessor).
            EvaluateFocusContexts(focus, checks);

            // Navigation groups + backdrops.
            EvaluateNavigationGroups(canvas, checks);
            EvaluateBackdrops(canvas, checks);

            return new InventoryV3ControllerReadinessReport(canvas, scene, activeInputHandling, checks);
        }

        private static void EvaluateFocusContexts(InventoryUIFocusController focus, List<InventoryV3ControllerCheck> checks)
        {
            if (focus == null)
            {
                checks.Add(new InventoryV3ControllerCheck("FOCUS-CONTEXTS", "Required focus contexts configured",
                    false, InventoryV3IssueSeverity.Warning, "No focus controller to inspect.", null));
                return;
            }

            var configured = new HashSet<int>();
            bool inventoryHasRoot = false;
            var serialized = new SerializedObject(focus);
            SerializedProperty contexts = serialized.FindProperty("contexts");
            if (contexts != null)
            {
                for (int i = 0; i < contexts.arraySize; i++)
                {
                    SerializedProperty element = contexts.GetArrayElementAtIndex(i);
                    int state = element.FindPropertyRelative("state")?.enumValueIndex ?? -1;
                    bool hasRoot = element.FindPropertyRelative("root")?.objectReferenceValue != null;
                    configured.Add(state);
                    if (state == (int)InventoryUIScreenState.Inventory && hasRoot) inventoryHasRoot = true;
                }
            }

            checks.Add(new InventoryV3ControllerCheck("FOCUS-CONTEXTS", "Main inventory focus context configured",
                inventoryHasRoot, InventoryV3IssueSeverity.Warning,
                inventoryHasRoot
                    ? $"{configured.Count} focus context(s) configured, including the main inventory."
                    : "The main Inventory focus context has no root; controller focus would fall back to the whole canvas.",
                focus));
        }

        private static void EvaluateNavigationGroups(Canvas canvas, List<InventoryV3ControllerCheck> checks)
        {
            InventoryUINavigationGroup[] groups = canvas.GetComponentsInChildren<InventoryUINavigationGroup>(true);
            checks.Add(new InventoryV3ControllerCheck("NAV-GROUPS", "Navigation groups installed",
                groups.Length > 0, InventoryV3IssueSeverity.Warning,
                groups.Length > 0 ? $"{groups.Length} explicit navigation group(s) installed." :
                    "No navigation groups were found; controller movement will use default (often incorrect) uGUI navigation.",
                canvas));

            InventoryUINavigationGroup broken = groups.FirstOrDefault(group =>
                new SerializedObject(group).FindProperty("itemsRoot")?.objectReferenceValue == null);
            if (groups.Length > 0)
                checks.Add(new InventoryV3ControllerCheck("NAV-GROUPS-VALID", "Navigation groups valid",
                    broken == null, InventoryV3IssueSeverity.Warning,
                    broken == null ? "Every navigation group has an items root." :
                        $"'{broken.name}' has no items root and cannot build its navigation.",
                    broken));
        }

        private static void EvaluateBackdrops(Canvas canvas, List<InventoryV3ControllerCheck> checks)
        {
            // A backdrop is a full-screen click catcher; it must be clickable but must never be a navigable target
            // (its navigation mode must be None) or controller focus could land on an invisible full-screen button.
            Selectable navigableBackdrop = canvas.GetComponentsInChildren<Selectable>(true).FirstOrDefault(selectable =>
                selectable != null && selectable.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) >= 0 &&
                selectable.navigation.mode != Navigation.Mode.None);
            checks.Add(new InventoryV3ControllerCheck("NO-NAVIGABLE-BACKDROP", "No navigable backdrop",
                navigableBackdrop == null, InventoryV3IssueSeverity.Warning,
                navigableBackdrop == null ? "No backdrop is a navigable focus target." :
                    $"'{navigableBackdrop.name}' is a backdrop with navigation enabled; set its Navigation to None.",
                navigableBackdrop));
        }

        internal static Canvas ResolveCanvas(GameObject selected, out Scene scene)
        {
            if (selected != null)
            {
                scene = selected.scene.IsValid() ? selected.scene : SceneManager.GetActiveScene();
                Canvas explicitCanvas = selected.GetComponent<Canvas>() ?? selected.GetComponentInParent<Canvas>() ??
                    selected.GetComponentInChildren<Canvas>(true);
                if (explicitCanvas != null) return explicitCanvas;
            }

            scene = SceneManager.GetActiveScene();
            InventoryV3Controller[] controllers = FindScene<InventoryV3Controller>(scene);
            if (controllers.Length == 1) return controllers[0].GetComponentInParent<Canvas>() ?? controllers[0].GetComponent<Canvas>();
            return null;
        }

        internal static Type InputSystemUiModuleType() => AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule", false))
            .FirstOrDefault(type => type != null);

        /// <summary>
        /// True for the Input System package's own DefaultInputActions, which Unity puts on every new EventSystem. It isn't a
        /// customer's choice, and its Navigate includes the right stick, so the stick meant for scrolling details moves the
        /// selected slot instead. Setup replaces it with Inventory V3's UI actions; a customer's own asset is kept.
        /// </summary>
        internal static bool IsUnityDefaultUIActions(UnityEngine.Object asset) =>
            asset != null && AssetDatabase.GetAssetPath(asset).StartsWith("Packages/com.unity.inputsystem/", StringComparison.Ordinal);

        private static UnityEngine.Object ReadActionsAsset(Component module, Type moduleType)
        {
            if (module == null || moduleType == null) return null;
            System.Reflection.PropertyInfo property = moduleType.GetProperty("actionsAsset");
            return property?.GetValue(module, null) as UnityEngine.Object;
        }

        private static string DescribeActiveInputHandling(out int handler)
        {
            handler = -1;
            try
            {
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (assets != null && assets.Length > 0)
                {
                    SerializedProperty property = new SerializedObject(assets[0]).FindProperty("activeInputHandler");
                    if (property != null) handler = property.intValue;
                }
            }
            catch
            {
                handler = -1;
            }

            return handler == 0 ? "Input Manager (Old)" :
                handler == 1 ? "Input System Package (New)" :
                handler == 2 ? "Both" : "Unknown";
        }

        private static T[] FindScene<T>(Scene scene) where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == scene).ToArray();
    }
}
