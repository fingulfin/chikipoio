using System.Linq;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R8: the Helper's shared controls report — one table of every product's buttons, clashes
    /// across products, and checks with a one-step Fix. It never changes the scene, assets or anyone's saved rebinds.
    /// </summary>
    public sealed class InventoryControlsReportTests
    {
        private const string DemoScene = "Assets/Malbers Animations/Integrations/InventorySystemV3/Scenes/InventoryV3Demo.unity";
        private Scene opened;

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            opened = default;
        }

        [Test]
        public void TheDemo_ListsEveryProductsButtons_WithNoClashes_AndChangesNothing()
        {
            opened = EditorSceneManager.OpenScene(DemoScene, OpenSceneMode.Single);
            var malbers = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Malbers Animations/Common/Input System/Assets/Malbers Inputs.inputactions");
            ControlBindingsReport report = ControlBindingsReport.Build();

            Assert.That(report.Rows.Any(row => row.Section == "character"), Is.True);
            Assert.That(report.Rows.Any(row => row.Section == "inventory"), Is.True);
            Assert.That(report.Rows.Any(row => row.Section == "hotbar"), Is.True);
            Assert.That(report.Rows.First(row => row.Action == "Holster3").OffReason, Is.Not.Null, "The approved layout is shown.");
            Assert.That(report.ClashCount, Is.Zero, string.Join("\n", report.Checks.Select(check => check.Detail)));
            Assert.That(report.Checks.First().State, Is.EqualTo(ControlCheckState.Pass));
            Assert.That(report.Checks.Any(check => check.Label == "Interact can be rebound"), Is.True);
            Assert.That(opened.isDirty, Is.False, "The report never changes the scene.");
            Assert.That(malbers.Sum(action => action.bindings.Count(binding => binding.overridePath != null)), Is.Zero,
                "Nothing is left on the character's input asset.");
        }

        [Test]
        public void AClashAcrossProducts_IsReported()
        {
            opened = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var routerObject = new GameObject("Router");
            SceneManager.MoveGameObjectToScene(routerObject, opened);
            routerObject.AddComponent<InventoryInputRouter>();
            var hero = new GameObject("Hero") { tag = "Player" };
            SceneManager.MoveGameObjectToScene(hero, opened);
            var input = hero.AddComponent<PlayerInput>();
            input.actions = InputActionAsset.FromJson("{\"name\":\"Hero\",\"maps\":[{\"name\":\"Gameplay\",\"actions\":[{\"name\":\"Wave\",\"type\":\"Button\"}]," +
                                                      "\"bindings\":[{\"path\":\"<Gamepad>/dpad/up\",\"action\":\"Wave\"}]}]}");
            try
            {
                ControlBindingsReport report = ControlBindingsReport.Build();
                Assert.That(report.ClashCount, Is.EqualTo(1), "The hero's Wave and the inventory's Swap hands both use D-pad Up in gameplay.");
                ControlBindingsReportRow wave = report.Rows.First(row => row.Action == "Wave");
                Assert.That(wave.ClashGamepad, Is.Not.Null.And.Contains("Swap"));
                Assert.That(report.Checks.First().State, Is.EqualTo(ControlCheckState.Warning));
            }
            finally
            {
                Object.DestroyImmediate(input.actions);
            }
        }

        [Test]
        public void ARouterWithoutTheMap_IsFixedInOneUndoStep()
        {
            opened = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var routerObject = new GameObject("Router");
            SceneManager.MoveGameObjectToScene(routerObject, opened);
            var router = routerObject.AddComponent<InventoryInputRouter>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();

            ControlBindingsReport report = ControlBindingsReport.Build();
            ControlBindingsCheck check = report.Checks.First(value => value.Label == "The inventory uses its built-in buttons");
            Assert.That(check.Fix, Is.Not.Null);
            check.Fix();
            Assert.That(new SerializedObject(router).FindProperty("actions").objectReferenceValue, Is.Not.Null);
            Assert.That(ControlBindingsReport.Build().Checks.Any(value => value.Label.StartsWith("Inventory buttons come from")), Is.True);
            Undo.RevertAllDownToGroup(group);
            Assert.That(new SerializedObject(router).FindProperty("actions").objectReferenceValue, Is.Null, "One Undo step puts it back.");
        }
    }
}
