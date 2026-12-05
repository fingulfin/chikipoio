using System;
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

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Editor-tooling coverage for the controller readiness detector and the one-click configure/repair operations.
    /// Each test runs in a fresh, throwaway single-mode scene so the tooling can create/modify scene
    /// objects (EventSystems, components) without ever touching a real project scene; the originally open scene is
    /// restored once the fixture completes.
    /// </summary>
    public sealed class InventoryControllerToolingTests
    {
        private Scene scene;
        private Canvas canvas;
        private string originalScenePath;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            originalScenePath = EditorSceneManager.GetActiveScene().path;
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            // Restore whatever project scene was open before the fixture replaced it with throwaway scenes.
            if (!string.IsNullOrEmpty(originalScenePath))
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
        }

        [SetUp]
        public void SetUp()
        {
            // A brand-new empty single-mode scene isolates every test: nothing here can leak into a real scene,
            // and the next SetUp discards it. New GameObjects auto-parent into this active scene.
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            canvas = new GameObject("Inventory V3 Canvas", typeof(Canvas)).GetComponent<Canvas>();
        }

        [Test]
        public void Readiness_DetectsMissingLegacyAndDuplicateEventSystems()
        {
            InventoryV3ControllerReadinessReport missing = InventoryV3ControllerReadinessService.Evaluate(canvas.gameObject);
            Assert.That(Passed(missing, "EVENTSYSTEM"), Is.False, "No EventSystem should fail the EventSystem check.");

            NewEventSystem<StandaloneInputModule>();
            InventoryV3ControllerReadinessReport legacy = InventoryV3ControllerReadinessService.Evaluate(canvas.gameObject);
            Assert.That(Passed(legacy, "EVENTSYSTEM"), Is.True, "A single EventSystem should pass the EventSystem check.");
            Assert.That(Passed(legacy, "UI-MODULE"), Is.False, "A legacy StandaloneInputModule should fail the UI module check.");

            NewEventSystem<InputSystemUIInputModule>();
            InventoryV3ControllerReadinessReport duplicate = InventoryV3ControllerReadinessService.Evaluate(canvas.gameObject);
            Assert.That(Passed(duplicate, "EVENTSYSTEM"), Is.False, "Two EventSystems should fail the EventSystem check.");
        }

        [Test]
        public void Configure_AdoptsSingleEventSystemAndIsIdempotent()
        {
            NewEventSystem<StandaloneInputModule>();

            InventoryV3SetupReport report = InventoryV3ControllerSetupPlanner.Execute(canvas.gameObject);
            Assert.That(report.Succeeded, Is.True, Describe(report));
            Assert.That(EventSystemCount(), Is.EqualTo(1),
                "Configure must adopt the existing EventSystem, never create a second.");

            InventoryV3ControllerReadinessReport readiness = InventoryV3ControllerReadinessService.Evaluate(canvas.gameObject);
            Assert.That(Passed(readiness, "UI-MODULE"), Is.True, "Configure should upgrade the module to the Input System UI module.");
            Assert.That(Passed(readiness, "ROUTER"), Is.True);
            Assert.That(Passed(readiness, "FOCUS-CONTROLLER"), Is.True);

            InventoryV3SetupPlan second = InventoryV3ControllerSetupPlanner.Build(canvas.gameObject);
            Assert.That(second.HasExecutableChanges, Is.False, "A second configure pass should have nothing left to do.");
        }

        [Test]
        public void Configure_DoesNotCreateASecondEventSystem()
        {
            NewEventSystem<InputSystemUIInputModule>();
            InventoryV3SetupReport report = InventoryV3ControllerSetupPlanner.Execute(canvas.gameObject);
            Assert.That(report.Succeeded, Is.True, Describe(report));
            Assert.That(EventSystemCount(), Is.EqualTo(1), "An existing compatible EventSystem must be adopted, not duplicated.");
        }

        [Test]
        public void Configure_SupportsUndo()
        {
            Assert.That(canvas.GetComponent<InventoryInputRouter>(), Is.Null);

            InventoryV3SetupReport report = InventoryV3ControllerSetupPlanner.Execute(canvas.gameObject);
            Assert.That(report.Succeeded, Is.True, Describe(report));
            Assert.That(canvas.GetComponent<InventoryInputRouter>(), Is.Not.Null, "Configure should add the input router.");

            Undo.PerformUndo();
            Assert.That(canvas.GetComponent<InventoryInputRouter>(), Is.Null, "Undo should remove the router the operation added.");
        }

        [Test]
        public void Configure_DoesNotOverwriteExistingActionAssets()
        {
            GameObject eventSystem = NewEventSystem<InputSystemUIInputModule>();
            InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();
            InputActionAsset customer = ScriptableObject.CreateInstance<InputActionAsset>();
            customer.name = "Customer UI Actions";
            module.actionsAsset = customer;

            InventoryInputRouter router = canvas.gameObject.AddComponent<InventoryInputRouter>();
            SerializedObject serialized = new SerializedObject(router);
            serialized.FindProperty("actions").objectReferenceValue = customer;
            serialized.ApplyModifiedProperties();

            InventoryV3SetupReport report = InventoryV3ControllerSetupPlanner.Execute(canvas.gameObject);
            Assert.That(report.Succeeded, Is.True, Describe(report));

            Assert.That(module.actionsAsset, Is.SameAs(customer), "The module's existing (customer) action asset must be preserved.");
            UnityEngine.Object routerActions = new SerializedObject(canvas.GetComponent<InventoryInputRouter>())
                .FindProperty("actions").objectReferenceValue;
            Assert.That(routerActions, Is.SameAs(customer), "The router's existing (customer) action asset must be preserved.");

            UnityEngine.Object.DestroyImmediate(customer);
        }

        [Test]
        public void RuntimeAssembly_HasNoUnityEditorReference()
        {
            System.Reflection.Assembly runtime = typeof(InventoryV3Controller).Assembly;
            bool referencesEditor = runtime.GetReferencedAssemblies()
                .Any(reference => reference.Name.IndexOf("UnityEditor", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.That(referencesEditor, Is.False,
                $"Runtime assembly '{runtime.GetName().Name}' must not reference UnityEditor.");
        }

        private GameObject NewEventSystem<TModule>() where TModule : Component =>
            new GameObject("EventSystem " + typeof(TModule).Name, typeof(EventSystem), typeof(TModule));

        private int EventSystemCount() => Resources.FindObjectsOfTypeAll<EventSystem>()
            .Count(value => value != null && value.gameObject.scene == scene);

        private static bool Passed(InventoryV3ControllerReadinessReport report, string id)
        {
            InventoryV3ControllerCheck check = report.Checks.FirstOrDefault(value => value.Id == id);
            return check != null && check.Passed;
        }

        private static string Describe(InventoryV3SetupReport report) =>
            string.Join(" | ", report.Entries.Select(entry => $"{entry.Status}:{entry.Message}"));
    }
}
