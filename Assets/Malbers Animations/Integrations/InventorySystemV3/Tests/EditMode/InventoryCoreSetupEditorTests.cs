using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Utilities;
using MalbersAnimations.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryCoreSetupEditorTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();
        private Scene testScene;

        [SetUp]
        public void SetUp()
        {
            // The Unity Test Runner owns an untitled transient scene. Replace that
            // transient scene so setup searches can never see the user's open demo.
            testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();
            foreach (UnityEngine.Object value in cleanup.AsEnumerable().Reverse())
                if (value != null) UnityEngine.Object.DestroyImmediate(value);
            cleanup.Clear();
            InventoryV3ProjectScanner.Invalidate();
        }

        [Test]
        public void EveryCoreSetupComponent_UsesTheBrandedInspectorSurface()
        {
            GameObject core = NewGameObject("Core Inspector Test");
            GameObject player = CreateMalbersPlayer("Player Inspector Test");
            Component[] components =
            {
                core.AddComponent<InventoryLoadoutController>(),
                core.AddComponent<InventoryInputRouter>(),
                core.AddComponent<InventoryUIStateCoordinator>(),
                core.AddComponent<InventoryPersistenceCoordinator>(),
                player.AddComponent<MalbersInventoryPlayerBridge>(),
                player.AddComponent<MalbersEquipmentBridge>(),
                player.AddComponent<MalbersInventoryStatReceiver>(),
                player.AddComponent<MalbersInteractionInputBridge>()
            };

            foreach (Component component in components)
            {
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(component));
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), component.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI: " + component.GetType().Name);
            }
        }

        [Test]
        public void EquipmentBridgeValidation_TreatsTheProfileAsOptional()
        {
            GameObject player = CreateMalbersPlayer("Profile Player");
            var bridge = player.AddComponent<MalbersEquipmentBridge>();

            InventoryV3ValidationIssue[] issues = InventoryV3CoreValidationService.Validate(bridge).Issues.ToArray();

            Assert.That(issues.Where(issue => issue.Message.Contains("equipment profile")).Select(issue => issue.Severity),
                Is.EqualTo(new[] { InventoryV3IssueSeverity.Information }));
            Assert.That(issues.Where(issue => issue.Severity == InventoryV3IssueSeverity.Error).Select(issue => issue.Message),
                Has.None.Contains("rofile"));
        }

        [Test]
        public void PlayerSetupPlan_BlocksWhenNoAuthoritativeCoreExists()
        {
            GameObject player = CreateMalbersPlayer("No Core Player");

            InventoryV3SetupPlan plan = InventoryV3PlayerSetupPlanner.Build(player, InventoryV3SetupTemplate.StandardRpg);

            Assert.That(plan.HasConflicts, Is.True);
            Assert.That(plan.Steps.Select(step => step.Id), Contains.Item("PLAYER-CORE"));
            Assert.That(plan.HasExecutableChanges, Is.False);
        }

        [Test]
        public void PlayerSetupPlan_BlocksDuplicatePersistenceAuthoritiesBeforeMutation()
        {
            GameObject player = CreateMalbersPlayer("Conflict Player");
            NewGameObject("Core").AddComponent<InventoryV3Controller>();
            NewGameObject("Save A").AddComponent<InventoryPersistenceCoordinator>();
            NewGameObject("Save B").AddComponent<InventoryPersistenceCoordinator>();

            InventoryV3SetupPlan plan = InventoryV3PlayerSetupPlanner.Build(player, InventoryV3SetupTemplate.StandardRpg);
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);

            Assert.That(plan.HasConflicts, Is.True);
            Assert.That(report.Succeeded, Is.False);
            Assert.That(player.GetComponent<MalbersInventoryPlayerBridge>(), Is.Null);
        }

        [Test]
        public void PlayerSetup_IsIdempotentAndConnectsCoreAndMalbersPlayer()
        {
            GameObject player = CreateMalbersPlayer("Configured Player");
            GameObject core = NewGameObject("Inventory Core");
            InventoryV3Controller inventory = core.AddComponent<InventoryV3Controller>();
            core.AddComponent<InventoryInteractionPresenter>();

            InventoryV3SetupReport first = InventoryV3PlayerSetupPlanner.Execute(player, InventoryV3SetupTemplate.StandardRpg);
            InventoryV3SetupPlan secondPlan = InventoryV3PlayerSetupPlanner.Build(player, InventoryV3SetupTemplate.StandardRpg);

            Assert.That(first.Succeeded, Is.True);
            Assert.That(secondPlan.HasConflicts, Is.False);
            Assert.That(secondPlan.HasExecutableChanges, Is.False,
                string.Join(" | ", secondPlan.Steps.Select(step => $"{step.Id}:{step.Kind}:{step.IsExecutable}")));
            Assert.That(core.GetComponents<InventoryLoadoutController>(), Has.Length.EqualTo(1));
            Assert.That(core.GetComponents<InventoryPersistenceCoordinator>(), Has.Length.EqualTo(1));
            Assert.That(player.GetComponents<MalbersInventoryPlayerBridge>(), Has.Length.EqualTo(1));
            Assert.That(player.GetComponents<MalbersEquipmentBridge>(), Has.Length.EqualTo(1));
            Assert.That(player.GetComponents<MalbersInventoryStatReceiver>(), Has.Length.EqualTo(1));
            Assert.That(player.GetComponents<MalbersInteractionInputBridge>(), Has.Length.EqualTo(1));

            var bridge = player.GetComponent<MalbersInventoryPlayerBridge>();
            var serialized = new SerializedObject(bridge);
            Assert.That(serialized.FindProperty("inventory").objectReferenceValue, Is.SameAs(inventory));
            Assert.That(serialized.FindProperty("loadout").objectReferenceValue, Is.SameAs(core.GetComponent<InventoryLoadoutController>()));
            Assert.That(serialized.FindProperty("uiState").objectReferenceValue, Is.SameAs(core.GetComponent<InventoryUIStateCoordinator>()));
        }

        [Test]
        public void PlayerSetup_CanBeUndoneAsOneOperation()
        {
            GameObject player = CreateMalbersPlayer("Undo Player");
            GameObject core = NewGameObject("Undo Core");
            core.AddComponent<InventoryV3Controller>();
            core.AddComponent<InventoryInteractionPresenter>();

            InventoryV3SetupReport report = InventoryV3PlayerSetupPlanner.Execute(player, InventoryV3SetupTemplate.StandardRpg);
            Undo.PerformUndo();

            Assert.That(report.Succeeded, Is.True);
            Assert.That(player.GetComponent<MalbersInventoryPlayerBridge>(), Is.Null);
            Assert.That(core.GetComponent<InventoryLoadoutController>(), Is.Null);
            Undo.ClearAll();
        }

        [Test]
        public void CoreValidation_IsReadOnlyAndDetectsPersistenceConflict()
        {
            var first = NewGameObject("Persistence A").AddComponent<InventoryPersistenceCoordinator>();
            NewGameObject("Persistence B").AddComponent<InventoryPersistenceCoordinator>();
            string before = EditorJsonUtility.ToJson(first);

            InventoryV3ValidationResult result = InventoryV3CoreValidationService.Validate(first);

            Assert.That(EditorJsonUtility.ToJson(first), Is.EqualTo(before));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3CoreValidationService.PersistenceConflict));
        }

        private GameObject CreateMalbersPlayer(string name)
        {
            var player = NewGameObject(name);
            player.AddComponent<Animator>();
            player.AddComponent<Rigidbody>();
            player.AddComponent<CapsuleCollider>();
            player.AddComponent<MAnimal>();
            player.AddComponent<Stats>();
            player.AddComponent<global::MalbersAnimations.MalbersInput>();
            var interactions = new GameObject("Interactions");
            interactions.transform.SetParent(player.transform);
            interactions.AddComponent<MInteractor>();
            return player;
        }

        private GameObject NewGameObject(string name)
        {
            var value = new GameObject(name);
            cleanup.Add(value);
            return value;
        }

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            cleanup.Add(value);
            return value;
        }
    }
}
