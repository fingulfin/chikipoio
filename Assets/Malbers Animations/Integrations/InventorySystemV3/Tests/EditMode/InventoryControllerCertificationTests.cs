using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Static certification for authored focus, navigation, bindings, and input-module wiring.</summary>
    public sealed class InventoryControllerCertificationTests
    {
        private const string PrefabPath =
            "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v1.prefab";
        private const string DemoScenePath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Scenes/InventoryV3Demo.unity";
        private const string ActionsPath =
            "Assets/Malbers Animations/Integrations/InventorySystemV3/Runtime/Input/InventoryV3 Inputs.inputactions";
        private const string ReadmePath =
            "Assets/Malbers Animations/Integrations/InventorySystemV3/README.md";
        private const string ControllerSetupPath =
            "Assets/Malbers Animations/Integrations/InventorySystemV3/CONTROLLER_SETUP.md";

        [Test]
        public void ProductionPrefab_HasCompleteFocusPolicyAndReachableActiveNavigationGraph()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                InventoryUIFocusController focus = root.GetComponentInChildren<InventoryUIFocusController>(true);
                Assert.That(focus, Is.Not.Null, "The production UI prefab has no focus controller.");

                var serialized = new SerializedObject(focus);
                SerializedProperty contexts = serialized.FindProperty("contexts");
                Assert.That(contexts, Is.Not.Null);
                Assert.That(contexts.arraySize, Is.GreaterThanOrEqualTo(7),
                    "Every blocking Inventory V3 screen state requires a focus context.");

                var states = new HashSet<int>();
                for (int i = 0; i < contexts.arraySize; i++)
                {
                    SerializedProperty context = contexts.GetArrayElementAtIndex(i);
                    int state = context.FindPropertyRelative("state").enumValueIndex;
                    GameObject contextRoot = context.FindPropertyRelative("root").objectReferenceValue as GameObject;
                    Selectable initial = context.FindPropertyRelative("firstSelection").objectReferenceValue as Selectable;
                    Assert.That(states.Add(state), Is.True, $"Screen state {state} has duplicate focus contexts.");
                    Assert.That(contextRoot, Is.Not.Null, $"Screen state {state} has no focus root.");

                    Selectable fallback = initial ?? contextRoot.GetComponentsInChildren<Selectable>(true)
                        .FirstOrDefault(IsStaticNavigable);
                    Assert.That(fallback, Is.Not.Null,
                        $"Screen state {state} has neither an initial selection nor a navigable fallback policy.");
                    if (initial != null)
                        Assert.That(initial.transform.IsChildOf(contextRoot.transform) || initial.gameObject == contextRoot, Is.True,
                            $"The initial selection for state {state} is outside its focus root.");
                }

                Selectable[] backdrops = root.GetComponentsInChildren<Selectable>(true)
                    .Where(value => value.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                Assert.That(backdrops, Is.Not.Empty, "The certification fixture expected authored click-catcher backdrops.");
                Assert.That(backdrops.All(value => value.navigation.mode == Navigation.Mode.None), Is.True,
                    "Backdrops must remain clickable but never controller-navigable.");

                InventoryChestCoordinator chest = root.GetComponentInChildren<InventoryChestCoordinator>(true);
                Assert.That(chest, Is.Not.Null);
                Assert.That(new SerializedObject(chest).FindProperty("transferQuantitySlider").objectReferenceValue,
                    Is.Not.Null, "The production prefab must serialize the chest exact-quantity slider reference.");

                foreach (InventoryUINavigationGroup group in root.GetComponentsInChildren<InventoryUINavigationGroup>(false))
                    group.Rebuild();

                GameObject inventoryRoot = Enumerable.Range(0, contexts.arraySize)
                    .Select(index => contexts.GetArrayElementAtIndex(index))
                    .Where(context => context.FindPropertyRelative("state").enumValueIndex == (int)InventoryUIScreenState.Inventory)
                    .Select(context => context.FindPropertyRelative("root").objectReferenceValue as GameObject)
                    .Single();
                Selectable inventoryInitial = Enumerable.Range(0, contexts.arraySize)
                    .Select(index => contexts.GetArrayElementAtIndex(index))
                    .Where(context => context.FindPropertyRelative("state").enumValueIndex == (int)InventoryUIScreenState.Inventory)
                    .Select(context => context.FindPropertyRelative("firstSelection").objectReferenceValue as Selectable)
                    .Single();
                AssertActiveGraph(inventoryRoot, inventoryInitial);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void InputActions_ContainRequiredBindingsWithoutPerActionDuplicates()
        {
            InputActionAsset configuredAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            Assert.That(configuredAsset, Is.Not.Null);
            Assert.That(configuredAsset.FindActionMap("UI", false), Is.Not.Null,
                "The configured asset must provide the InputSystemUIInputModule action map.");

            // The router deliberately supplies a complete runtime fallback when a customer/UI asset does not contain
            // the InventoryV3 command map. Certification inspects the effective owned asset, not only the source UI
            // asset, because these are the bindings that actually drive the runtime command boundary.
            GameObject owner = new GameObject("Controller certification router", typeof(InventoryInputRouter));
            InventoryInputRouter router = owner.GetComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            InputActionMap map = router.ActionAsset.FindActionMap("InventoryV3", true);

            var required = new Dictionary<string, string[]>
            {
                { "ToggleInventory", new[] { "<Keyboard>/i", "<Gamepad>/start" } },
                { "Cancel", new[] { "<Keyboard>/escape", "<Gamepad>/buttonEast" } },
                { "Submit", new[] { "<Keyboard>/enter", "<Gamepad>/buttonSouth" } },
                { "QuickTransfer", new[] { "<Keyboard>/leftShift", "<Gamepad>/buttonWest" } },
                { "PreviousTab", new[] { "<Gamepad>/leftShoulder" } },
                { "NextTab", new[] { "<Gamepad>/rightShoulder" } },
                { "FocusActions", new[] { "<Keyboard>/f", "<Gamepad>/buttonNorth" } },
                { "HotbarCycle", new[] { "<Gamepad>/dpad/left", "<Gamepad>/dpad/right" } }
            };

            try
            {
                foreach (KeyValuePair<string, string[]> entry in required)
                {
                    InputAction action = map.FindAction(entry.Key, true);
                    string[] paths = action.bindings.Where(binding => !binding.isComposite)
                        .Select(binding => binding.path).Where(path => !string.IsNullOrEmpty(path)).ToArray();
                    foreach (string expected in entry.Value)
                        Assert.That(paths, Does.Contain(expected), $"{entry.Key} is missing {expected}.");

                    string[] duplicates = paths.GroupBy(path => path, StringComparer.OrdinalIgnoreCase)
                        .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
                    Assert.That(duplicates, Is.Empty,
                        $"{entry.Key} contains duplicate bindings: {string.Join(", ", duplicates)}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        [Test]
        public void DemoScene_UsesOneSupportedUiModuleAndNoLegacyModule()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            try
            {
                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                EventSystem[] systems = Resources.FindObjectsOfTypeAll<EventSystem>()
                    .Where(value => value.gameObject.scene == scene).ToArray();
                Assert.That(systems, Has.Length.EqualTo(1));
                Assert.That(systems[0].GetComponent<InputSystemUIInputModule>(), Is.Not.Null,
                    "The demo EventSystem must use the supported Input System UI module.");
                Assert.That(systems[0].GetComponent<StandaloneInputModule>(), Is.Null,
                    "The demo must not retain a conflicting legacy UI input module.");

                Canvas canvas = Resources.FindObjectsOfTypeAll<InventoryV3Controller>()
                    .Single(value => value.gameObject.scene == scene).GetComponentInParent<Canvas>();
                InventoryV3ControllerReadinessReport readiness = InventoryV3ControllerReadinessService.Evaluate(canvas, scene);
                Assert.That(readiness.ErrorCount, Is.Zero,
                    string.Join(" | ", readiness.Checks.Where(check => !check.Passed)
                        .Select(check => check.Label + ": " + check.Detail)));
            }
            finally
            {
                if (!string.IsNullOrEmpty(previous) && AssetDatabase.LoadAssetAtPath<SceneAsset>(previous) != null)
                    EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }

        [Test]
        public void RuntimeInput_DoesNotDependOnLegacyInputManagerAxes()
        {
            string runtime = Path.Combine(Application.dataPath, "Malbers Animations", "Integrations",
                "InventorySystemV3", "Runtime");
            string[] forbidden = { "Input.GetAxis", "Input.GetButton", "Input.GetKey", "Input.inputString" };
            var violations = new List<string>();
            foreach (string path in Directory.GetFiles(runtime, "*.cs", SearchOption.AllDirectories))
            {
                string source = File.ReadAllText(path);
                foreach (string API in forbidden)
                    if (source.IndexOf(API, StringComparison.Ordinal) >= 0)
                        violations.Add(Path.GetFileName(path) + " uses " + API);
            }
            Assert.That(violations, Is.Empty, string.Join(" | ", violations));
        }

        private const string PrefabV2Path =
            "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v2.prefab";

        /// <summary>The shipped (v2) UI: authored first selections stay in their screens, and backdrops are never pad stops.</summary>
        [Test]
        public void ProductionPrefabV2_FirstSelectionsStayInTheirScreensAndBackdropsAreSkipped()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabV2Path);
            try
            {
                InventoryFeatureScreen[] screens = root.GetComponentsInChildren<InventoryFeatureScreen>(true);
                Assert.That(screens, Is.Not.Empty, "The v2 prefab has its feature screens.");
                // Many screens build their rows when opened, so whether the pad can enter each one is checked in play mode
                // (InventoryProductionUIv2PlayModeTests.Controller_EveryScreenGivesThePadSomewhereToStart). Here: an
                // authored first selection must sit inside its own screen.
                var outside = new List<string>();
                foreach (InventoryFeatureScreen screen in screens)
                {
                    Selectable first = null;
                    try { first = screen.FirstSelectable; } catch (Exception) { }
                    if (first != null && !first.transform.IsChildOf(screen.transform)) outside.Add(screen.name);
                }
                Assert.That(outside, Is.Empty, "Screens whose first selection is outside them: " + string.Join(", ", outside));

                Selectable[] backdrops = root.GetComponentsInChildren<Selectable>(true)
                    .Where(value => value.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                Assert.That(backdrops.All(value => value.navigation.mode == Navigation.Mode.None), Is.True,
                    "Backdrops stay clickable but are never a controller stop.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void ProductionPrefab_HidesPrototypeOnlyLauncher()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform launcher = root.GetComponentsInChildren<Transform>(true)
                    .SingleOrDefault(value => value.name == "Prototype Label");
                Assert.That(launcher, Is.Not.Null, "The serialized showcase reference must remain available to the configurator.");
                Assert.That(launcher.gameObject.activeSelf, Is.False,
                    "The prototype showcase launcher must not appear in the customer-facing production UI.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void ProductionPrefab_StationUiLivesUnderTheCanvasAndIsWired()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                Assert.That(canvas, Is.Not.Null);
                foreach (string name in new[] { "Station Window", "Pinned Recipe Tracker", "Crafting Queue Widget" })
                {
                    Transform[] matches = root.GetComponentsInChildren<Transform>(true).Where(value => value.name == name).ToArray();
                    Assert.That(matches.Length, Is.EqualTo(1), name + " exists once.");
                    Assert.That(matches[0].parent, Is.EqualTo(canvas.transform), name + " is drawn by the canvas.");
                }

                Assert.That(root.GetComponentsInChildren<InventoryWorkbench>(true).Length, Is.EqualTo(1));
                var workbench = canvas.GetComponent<InventoryWorkbench>();
                Assert.That(workbench, Is.Not.Null, "The workbench sits with the other canvas services.");
                Assert.That(new SerializedObject(canvas.GetComponent<InventoryFeatureShowcaseController>())
                    .FindProperty("workbench").objectReferenceValue, Is.SameAs(workbench));
                Assert.That(new SerializedObject(canvas.GetComponent<InventoryPersistenceCoordinator>())
                    .FindProperty("workbench").objectReferenceValue, Is.SameAs(workbench), "Crafting state is saved.");
                Assert.That(new SerializedObject(canvas.GetComponent<InventoryWindowController>())
                    .FindProperty("stationWindow").objectReferenceValue, Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryInstanceStats>(), Is.Not.Null);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void ControllerDocumentation_CoversCustomerSetupAndOperationContract()
        {
            string readme = File.ReadAllText(Path.GetFullPath(ReadmePath));
            string guide = File.ReadAllText(Path.GetFullPath(ControllerSetupPath));
            string combined = readme + "\n" + guide;
            string[] required =
            {
                "Input System Package (New)", "Both", "InputSystemUIInputModule", "EventSystem ownership",
                "FocusActions", "button North", "ApplyBindingOverride", "storage", "hotbar", "Stack Split",
                "shop", "cooking", "loot", "Troubleshooting"
            };

            foreach (string value in required)
                Assert.That(combined, Does.Contain(value).IgnoreCase,
                    $"Customer controller documentation is missing '{value}'.");
        }

        [Test]
        public void RuntimeSources_ContainNoInternalDeliveryCommentary()
        {
            string runtime = Path.Combine(Application.dataPath, "Malbers Animations", "Integrations",
                "InventorySystemV3", "Runtime");
            string[] forbidden =
            {
                "implementation assistant", "implementation-assistant", "controller-debug",
                "phase 0", "phase 1", "phase 2", "phase 3", "phase 4", "phase 5", "phase 6", "phase 7", "phase 8"
            };
            var violations = new List<string>();
            foreach (string path in Directory.GetFiles(runtime, "*.cs", SearchOption.AllDirectories))
            {
                string source = File.ReadAllText(path);
                foreach (string phrase in forbidden)
                    if (source.IndexOf(phrase, StringComparison.OrdinalIgnoreCase) >= 0)
                        violations.Add(Path.GetFileName(path) + " contains " + phrase);
            }

            Assert.That(violations, Is.Empty, string.Join(" | ", violations));
        }

        private static void AssertActiveGraph(GameObject contextRoot, Selectable configuredInitial)
        {
            Selectable[] controls = contextRoot.GetComponentsInChildren<Selectable>(false)
                .Where(IsRuntimeNavigable).ToArray();
            var allowed = new HashSet<Selectable>(controls);
            Assert.That(controls, Is.Not.Empty);

            foreach (Selectable control in controls)
            {
                Navigation navigation = control.navigation;
                if (navigation.mode != Navigation.Mode.Explicit) continue;
                foreach (Selectable target in Neighbours(navigation).Where(value => value != null))
                {
                    Assert.That(target.gameObject.activeInHierarchy, Is.True,
                        $"{control.name} links to inactive control {target.name}.");
                    Assert.That(allowed.Contains(target), Is.True,
                        $"{control.name} links outside the active Inventory context to {target.name}.");
                }
            }

            Selectable initial = IsRuntimeNavigable(configuredInitial) ? configuredInitial : controls[0];
            var reachable = new HashSet<Selectable> { initial };
            var queue = new Queue<Selectable>();
            queue.Enqueue(initial);
            while (queue.Count > 0)
            {
                Navigation navigation = queue.Dequeue().navigation;
                foreach (Selectable target in Neighbours(navigation))
                    if (target != null && allowed.Contains(target) && reachable.Add(target)) queue.Enqueue(target);
            }

            Selectable[] unreachable = controls.Where(control => !reachable.Contains(control)).ToArray();
            Assert.That(unreachable, Is.Empty,
                "Interactive controls unreachable from the Inventory initial selection: " +
                string.Join(", ", unreachable.Select(value => value.name)));
        }

        private static IEnumerable<Selectable> Neighbours(Navigation navigation)
        {
            yield return navigation.selectOnUp;
            yield return navigation.selectOnDown;
            yield return navigation.selectOnLeft;
            yield return navigation.selectOnRight;
        }

        private static bool IsStaticNavigable(Selectable value) => value != null && value.IsInteractable() &&
            value.navigation.mode != Navigation.Mode.None &&
            value.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) < 0;

        private static bool IsRuntimeNavigable(Selectable value) => value != null && value.gameObject.activeInHierarchy &&
            value.IsInteractable() && value.navigation.mode != Navigation.Mode.None &&
            value.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) < 0;
    }
}
