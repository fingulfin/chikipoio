using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryPeripheralEditorTests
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
        public void EveryPeripheral_UsesTheBrandedInspectorSurface()
        {
            Component[] components =
            {
                New("Chest").AddComponent<InventoryChest>(),
                New("Chest Coordinator").AddComponent<InventoryChestCoordinator>(),
                New("Vendor").AddComponent<InventoryVendor>(),
                New("Account").AddComponent<InventoryCurrencyAccount>(),
                New("Cooking").AddComponent<InventoryCookingStation>(),
                New("Loot").AddComponent<InventoryLootBag>(),
                New("Spawner").AddComponent<InventoryWorldSpawner>(),
                New("Item").AddComponent<InventoryWorldItem>(),
                New("Currency").AddComponent<InventoryCurrencyPickup>(),
                New("Interaction").AddComponent<InventoryWorldInteractable>(),
                New("Camera").AddComponent<InventoryShopCameraHook>(),
                New("Bridge").AddComponent<MalbersWorldInteractionBridge>(),
                New("Drop Service").AddComponent<InventoryWorldDropService>(),
                New("Station").AddComponent<InventoryCraftingStation>(),
                New("Add-on").AddComponent<InventoryStationAddon>(),
                New("Zone").AddComponent<InventoryStatusEffectZone>(),
                New("Receiver").AddComponent<InventoryStatusReceiver>(),
                New("Particles").AddComponent<InventoryStatusParticles>(),
                New("Status Events").AddComponent<InventoryStatusUnityEventsTarget>()
            };

            foreach (Component component in components)
            {
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(component));
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), component.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, component.GetType().Name + ": Malbers-style inspectors are IMGUI.");
            }
        }

        [Test]
        public void StatusEffectAssets_UseTheMalbersStyleInspector()
        {
            UnityEngine.Object[] assets =
            {
                Track(ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryStatusEffectCatalog>())
            };
            foreach (UnityEngine.Object asset in assets)
            {
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(asset));
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), asset.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI.");
            }
        }

        [Test]
        public void EmptyAutomaticReferences_AreHintsNotProblems()
        {
            InventoryWorldItem item = New("Pickup").AddComponent<InventoryWorldItem>();
            InventoryCurrencyPickup coin = New("Coin").AddComponent<InventoryCurrencyPickup>();

            Assert.That(InventoryV3PeripheralValidationService.Validate(item).Issues.Select(issue => issue.Id),
                Has.No.Member(InventoryV3PeripheralValidationService.MissingCore), "An empty target inventory is the player's.");
            Assert.That(InventoryV3PeripheralValidationService.Validate(coin).Issues.Select(issue => issue.Message),
                Has.None.Contains("currency account"), "An empty account is the player's wallet.");
        }

        [Test]
        public void StationInteraction_NeedsItsCraftingStation()
        {
            GameObject host = New("Forge");
            InventoryWorldInteractable interaction = host.AddComponent<InventoryWorldInteractable>();
            interaction.EditorConfigure(InventoryInteractionKind.Station, "Forge", string.Empty, null);
            Assert.That(InventoryV3PeripheralValidationService.Validate(interaction).Issues.Select(issue => issue.Id),
                Contains.Item(InventoryV3PeripheralValidationService.MissingInteraction));

            interaction.EditorConfigure(InventoryInteractionKind.Station, "Forge", string.Empty, host.AddComponent<InventoryCraftingStation>());
            Assert.That(InventoryV3PeripheralValidationService.Validate(interaction).Issues.Select(issue => issue.Message),
                Has.None.Contains("no matching action target"));
        }

        [Test]
        public void PeripheralValidation_IsReadOnlyAndExplainsIncompleteChest()
        {
            InventoryChest chest = New("Incomplete Chest").AddComponent<InventoryChest>();
            string before = EditorJsonUtility.ToJson(chest);

            InventoryV3ValidationResult result = InventoryV3PeripheralValidationService.Validate(chest);

            Assert.That(EditorJsonUtility.ToJson(chest), Is.EqualTo(before));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3PeripheralValidationService.MissingContent));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3PeripheralValidationService.MissingInteraction));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3PeripheralValidationService.MissingCollider));
        }

        [Test]
        public void PeripheralPlan_BlocksWhenSceneHasNoCore()
        {
            InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, null);
            Assert.That(plan.HasConflicts, Is.True);
            Assert.That(plan.Steps.Select(step => step.Id), Contains.Item("PERIPHERAL-CORE"));
            Assert.That(plan.HasExecutableChanges, Is.False);
        }

        [Test]
        public void AllPeripheralKinds_CreateStructurallyCompleteIdempotentRigs()
        {
            CreateCore();
            InventoryV3PeripheralKind[] kinds = Enum.GetValues(typeof(InventoryV3PeripheralKind)).Cast<InventoryV3PeripheralKind>()
                .Where(kind => kind != InventoryV3PeripheralKind.CurrencyAccount).ToArray();

            foreach (InventoryV3PeripheralKind kind in kinds)
            {
                Selection.activeObject = null;
                InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(kind, null);
                GameObject created = Selection.activeGameObject;
                Assert.That(report.Succeeded, Is.True, kind.ToString());
                Assert.That(created, Is.Not.Null, kind.ToString());
                InventoryV3SetupPlan second = InventoryV3PeripheralSetupPlanner.Build(kind, created);
                Assert.That(second.HasConflicts, Is.False, kind.ToString());
                Assert.That(second.HasExecutableChanges, Is.False,
                    kind + ": " + string.Join(" | ", second.Steps.Select(step => $"{step.Id}:{step.Kind}:{step.IsExecutable}")));
            }
        }

        [Test]
        public void ChestCreator_WiresTypedInteractionAndUniqueCoreAuthorities()
        {
            InventoryV3Controller core = CreateCore();
            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.StorageChest, null);
            GameObject created = Selection.activeGameObject;
            InventoryChest chest = created.GetComponent<InventoryChest>();
            InventoryWorldInteractable interaction = created.GetComponent<InventoryWorldInteractable>();

            Assert.That(report.Succeeded, Is.True);
            Assert.That(chest, Is.Not.Null);
            Assert.That(chest.ChestId, Does.StartWith("inv3.chest."));
            Assert.That(created.GetComponent<Collider>(), Is.Not.Null);
            Assert.That(created.GetComponent<MalbersWorldInteractionBridge>(), Is.Not.Null);
            Assert.That(interaction.Kind, Is.EqualTo(InventoryInteractionKind.Chest));
            Assert.That(Reference(chest, "catalog"), Is.SameAs(core.Catalog));
            Assert.That(Reference(chest, "coordinator"), Is.SameAs(core.GetComponent<InventoryChestCoordinator>()));
        }

        [Test]
        public void DuplicatePersistentIdentity_BlocksRepairBeforeMutation()
        {
            CreateCore();
            InventoryChest first = New("First").AddComponent<InventoryChest>();
            InventoryChest second = New("Second").AddComponent<InventoryChest>();
            SetString(first, "chestId", "duplicate-chest");
            SetString(second, "chestId", "duplicate-chest");
            string before = EditorJsonUtility.ToJson(second);

            InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, second.gameObject);
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);

            Assert.That(plan.HasConflicts, Is.True);
            Assert.That(report.Succeeded, Is.False);
            Assert.That(EditorJsonUtility.ToJson(second), Is.EqualTo(before));
            Assert.That(second.GetComponent<MalbersWorldInteractionBridge>(), Is.Null);
        }

        [Test]
        public void CreatedPeripheral_CanBeUndoneAsOneOperation()
        {
            CreateCore();
            InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.CookingStation, null);
            GameObject created = Selection.activeGameObject;
            Assert.That(report.Succeeded, Is.True);
            Assert.That(created, Is.Not.Null);

            Undo.PerformUndo();

            Assert.That(created == null, Is.True);
            Undo.ClearAll();
        }

        [Test]
        public void PrefabMode_CreatorBuildsAStandaloneStructuralRigWithoutSceneCore()
        {
            string assetPath = $"Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode/__PeripheralEditor_{Guid.NewGuid():N}.prefab";
            GameObject source = New("Chest Prefab");
            PrefabUtility.SaveAsPrefabAsset(source, assetPath);
            UnityEngine.Object.DestroyImmediate(source);

            try
            {
                PrefabStage stage = PrefabStageUtility.OpenPrefab(assetPath);
                Assert.That(stage, Is.Not.Null);
                GameObject root = stage.prefabContentsRoot;
                InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, root);

                Assert.That(plan.HasConflicts, Is.False);
                Assert.That(InventoryV3SetupExecutor.Execute(plan).Succeeded, Is.True);
                Assert.That(root.GetComponent<InventoryChest>(), Is.Not.Null);
                Assert.That(root.GetComponent<Collider>(), Is.Not.Null);
                Assert.That(root.GetComponent<InventoryWorldInteractable>(), Is.Not.Null);
                Assert.That(root.GetComponent<MalbersWorldInteractionBridge>(), Is.Not.Null);
                Assert.That(root.GetComponent<InventoryChest>().ChestId, Does.StartWith("inv3.chest."));
                Assert.That(InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, root).HasExecutableChanges, Is.False);
            }
            finally
            {
                StageUtility.GoToMainStage();
                AssetDatabase.DeleteAsset(assetPath);
                AssetDatabase.Refresh();
            }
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
        private static UnityEngine.Object Reference(UnityEngine.Object target, string property) => new SerializedObject(target).FindProperty(property)?.objectReferenceValue;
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
