using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Coverage for the scenario-style Scene tools: content seeding, visible placeholder, placement,
    /// idempotency, undo, and back-compat with the legacy logic-only path. Runs in an isolated single scene.</summary>
    public sealed class InventoryPeripheralScenarioTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();
        private Scene scene;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Selection.activeObject = null;
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();
            Selection.activeObject = null;
            foreach (GameObject root in scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>())
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            foreach (UnityEngine.Object value in cleanup.AsEnumerable().Reverse())
                if (value != null) UnityEngine.Object.DestroyImmediate(value);
            cleanup.Clear();
            InventoryV3ProjectScanner.Invalidate();
        }

        [Test]
        public void Build_LogicOnly_MatchesLegacyPath()
        {
            CreateCore();
            InventoryV3SetupPlan legacy = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, null);
            InventoryV3SetupPlan explicitLogic = InventoryV3PeripheralSetupPlanner.Build(
                InventoryV3PeripheralKind.StorageChest, null, InventoryV3PeripheralOptions.LogicOnly);
            Assert.That(explicitLogic.HasConflicts, Is.EqualTo(legacy.HasConflicts));
            Assert.That(explicitLogic.HasExecutableChanges, Is.EqualTo(legacy.HasExecutableChanges));
        }

        [Test]
        public void Chest_WithContent_SeedsCapacityAndStartingItems()
        {
            CreateCore();
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            var options = new InventoryV3PeripheralOptions { Capacity = 30, Visual = InventoryV3VisualMode.None };
            options.StartingItems.Add(new InventorySeedEntry(item, 4));

            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.StorageChest, null, options);
            GameObject created = Selection.activeGameObject;

            Assert.That(report.Succeeded, Is.True);
            InventoryChest chest = created.GetComponent<InventoryChest>();
            Assert.That(IntValue(chest, "capacity"), Is.EqualTo(30));
            Assert.That(ArraySize(chest, "startingItems"), Is.EqualTo(1));
        }

        [Test]
        public void ItemPickup_SeedsItemAndQuantity()
        {
            CreateCore();
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            var options = new InventoryV3PeripheralOptions { Item = item, Quantity = 5, Visual = InventoryV3VisualMode.None };

            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.ItemPickup, null, options);
            InventoryWorldItem worldItem = Selection.activeGameObject.GetComponent<InventoryWorldItem>();

            Assert.That(report.Succeeded, Is.True);
            Assert.That(worldItem.Item, Is.SameAs(item));
            Assert.That(worldItem.Quantity, Is.EqualTo(5));
        }

        [Test]
        public void CurrencyPickup_SeedsCurrencyAndAmount()
        {
            CreateCore();
            InventoryCurrencyDefinition currency = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            var options = new InventoryV3PeripheralOptions { Currency = currency, CurrencyAmount = 42, Visual = InventoryV3VisualMode.None };

            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.CurrencyPickup, null, options);
            InventoryCurrencyPickup pickup = Selection.activeGameObject.GetComponent<InventoryCurrencyPickup>();

            Assert.That(report.Succeeded, Is.True);
            Assert.That(pickup.Currency, Is.SameAs(currency));
            Assert.That(LongValue(pickup, "amount"), Is.EqualTo(42));
        }

        [Test]
        public void Visual_Primitive_AddsChildRendererAndSizesCollider()
        {
            CreateCore();
            var options = new InventoryV3PeripheralOptions { Visual = InventoryV3VisualMode.Primitive, Placement = InventoryV3PlacementMode.Origin };

            InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.StorageChest, null, options);
            GameObject created = Selection.activeGameObject;

            Transform visual = created.transform.Find("Visual");
            Assert.That(visual, Is.Not.Null, "A visible placeholder child should be added.");
            Assert.That(visual.GetComponent<Renderer>(), Is.Not.Null);
            Assert.That(visual.GetComponent<Collider>(), Is.Null, "The placeholder must not carry its own collider.");
            Assert.That(created.GetComponent<BoxCollider>(), Is.Not.Null, "The root keeps the interaction collider.");
        }

        [Test]
        public void Placement_SceneViewPivot_DoesNotThrowHeadless()
        {
            CreateCore();
            var options = new InventoryV3PeripheralOptions { Placement = InventoryV3PlacementMode.SceneViewPivot, Visual = InventoryV3VisualMode.None };
            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.LootBag, null, options);
            Assert.That(report.Succeeded, Is.True, "Scene-view placement must fall back gracefully without an active Scene view.");
        }

        [Test]
        public void CreateWithContent_IsIdempotent()
        {
            CreateCore();
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            var options = new InventoryV3PeripheralOptions { Capacity = 24, Visual = InventoryV3VisualMode.Primitive };
            options.StartingItems.Add(new InventorySeedEntry(item, 2));

            InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.StorageChest, null, options);
            GameObject created = Selection.activeGameObject;

            InventoryV3SetupPlan second = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, created, options);
            Assert.That(second.HasConflicts, Is.False);
            Assert.That(second.HasExecutableChanges, Is.False,
                "Re-running with the same content and an existing visual should have nothing left to do.");
        }

        [Test]
        public void CreatedScenario_UndoesAsOneOperation()
        {
            CreateCore();
            var options = new InventoryV3PeripheralOptions { Visual = InventoryV3VisualMode.Primitive };
            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.CookingStation, null, options);
            GameObject created = Selection.activeGameObject;
            Assert.That(report.Succeeded, Is.True);
            Assert.That(created, Is.Not.Null);

            Undo.PerformUndo();

            Assert.That(created == null, Is.True, "Undo should remove the created object and its visual in one step.");
            Undo.ClearAll();
        }

        private InventoryV3Controller CreateCore()
        {
            GameObject root = New("Inventory Core");
            InventoryV3Controller inventory = root.AddComponent<InventoryV3Controller>();
            root.AddComponent<InventoryFeatureShowcaseController>();
            root.AddComponent<InventoryInteractionPresenter>();
            root.AddComponent<InventoryChestCoordinator>();
            root.AddComponent<InventoryWorldDropService>();
            InventoryCurrencyAccount account = root.AddComponent<InventoryCurrencyAccount>();
            InventoryItemCatalog catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            InventoryCurrencyDefinition currency = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            SetReference(inventory, "itemCatalog", catalog);
            SetString(account, "accountId", "test-player");
            var accountSo = new SerializedObject(account);
            SerializedProperty currencies = accountSo.FindProperty("currencies");
            currencies.arraySize = 1;
            currencies.GetArrayElementAtIndex(0).objectReferenceValue = currency;
            accountSo.ApplyModifiedPropertiesWithoutUndo();
            return inventory;
        }

        private GameObject New(string name) => new GameObject(name);
        private T Track<T>(T value) where T : UnityEngine.Object { cleanup.Add(value); return value; }
        private static int IntValue(Component target, string property) => new SerializedObject(target).FindProperty(property).intValue;
        private static long LongValue(Component target, string property) => new SerializedObject(target).FindProperty(property).longValue;
        private static int ArraySize(Component target, string property) => new SerializedObject(target).FindProperty(property).arraySize;
        private static void SetReference(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var so = new SerializedObject(target); so.FindProperty(property).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetString(UnityEngine.Object target, string property, string value)
        {
            var so = new SerializedObject(target); so.FindProperty(property).stringValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
