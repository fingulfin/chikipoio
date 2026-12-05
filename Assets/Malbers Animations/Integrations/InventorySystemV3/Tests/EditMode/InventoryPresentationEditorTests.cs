using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryPresentationEditorTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();
        private Scene scene;

        [SetUp]
        public void SetUp()
        {
            StageUtility.GoToMainStage();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Selection.activeObject = null;
        }

        [TearDown]
        public void TearDown()
        {
            StageUtility.GoToMainStage();
            Undo.ClearAll(); Selection.activeObject = null;
            foreach (GameObject root in scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>())
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            foreach (UnityEngine.Object value in cleanup.AsEnumerable().Reverse())
                if (value != null) UnityEngine.Object.DestroyImmediate(value);
            cleanup.Clear(); InventoryV3ProjectScanner.Invalidate();
        }

        [Test]
        public void EveryMainPresentationSurface_UsesTheBrandedPresentationInspector()
        {
            UnityEngine.Object[] targets =
            {
                Track(ScriptableObject.CreateInstance<InventoryUITheme>()),
                Add<InventoryFeatureShowcaseController>(), Add<InventoryInteractionPresenter>(), Add<InventoryNotificationPresenter>(), Add<InventoryNotificationManager>(),
                Add<InventoryPagedCollectionView>(), Add<InventoryResponsiveLayout>(), Add<InventorySafeArea>(), Add<InventoryUIFocusController>(),
                Add<InventoryWindowController>(), Add<InventoryTabController>(), Add<InventorySortDropdownController>(), Add<InventoryPrimaryActionsController>(),
                Add<InventoryDialogueController>(), Add<InventoryLocalizedText>(), Add<InventoryAccessibilityNode>(), Add<InventoryVendorPriceListView>(),
                Add<InventoryDescriptionScroller>(), Add<InventoryGridHoverController>(), Add<InventoryChestSlotDragHandler>(), Add<InventoryActionRunner>(),
                Add<InventoryQuestForgeAdapter>(), Add<InventoryQuestRewardService>(),
                Track(ScriptableObject.CreateInstance<InventoryNotificationStyles>()), Add<InventoryThemeScope>(),
                Add<InventoryUINavigationGroup>(), Add<InventoryUINavigationCoordinator>(), Add<InventoryPromptBar>(),
                Add<InventoryWorldPromptController>(), Add<InventoryPinnedRecipeTracker>()
            };
            foreach (UnityEngine.Object target in targets)
            {
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(target));
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), target.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, target.GetType().Name + ": Malbers-style inspectors are IMGUI");
            }
        }

        [Test]
        public void PresentationValidation_IsReadOnlyAndExplainsBrokenSortMapping()
        {
            InventorySortDropdownController sort = Add<InventorySortDropdownController>();
            var so = new SerializedObject(sort); so.FindProperty("optionButtons").arraySize = 2; so.FindProperty("optionModes").arraySize = 1; so.ApplyModifiedPropertiesWithoutUndo();
            string before = EditorJsonUtility.ToJson(sort);
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(sort);
            Assert.That(EditorJsonUtility.ToJson(sort), Is.EqualTo(before));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3PresentationValidationService.InvalidPairing));
        }

        [Test]
        public void ShippedProductionTemplate_HasNoMissingScriptsAndAllWorkflowSurfaces()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUISetupPlanner.TemplatePath);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                Assert.That(root.GetComponentsInChildren<Component>(true).Count(component => component == null), Is.Zero);
                Assert.That(canvas, Is.Not.Null);
                Assert.That(root.GetComponentInChildren<EventSystem>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventoryV3Controller>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventoryFeatureShowcaseController>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventoryNotificationManager>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventoryNotificationPresenter>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventoryUIFocusController>(true), Is.Not.Null);
                Assert.That(root.GetComponentInChildren<InventorySafeArea>(true), Is.Not.Null);
                Assert.That(InventoryV3PresentationValidationService.ValidateCanvas(canvas).HasBlockingErrors, Is.False);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void ShippedProductionTemplate_NotificationContentStaysInsideItsCard()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUISetupPlanner.TemplatePath);
            try
            {
                Transform modal = FindDeep(root.transform, "First Time Item Notification");
                Assert.That(modal, Is.Not.Null);
                RectTransform card = modal as RectTransform;
                Assert.That(card, Is.Not.Null);

                string[] children = { "Accent", "Icon", "Item Icon", "Title", "Body", "Timer" };
                foreach (string childName in children)
                {
                    RectTransform child = modal.Find(childName) as RectTransform;
                    Assert.That(child, Is.Not.Null, childName);
                    Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(card, child);
                    Assert.That(bounds.min.x, Is.GreaterThanOrEqualTo(card.rect.xMin - 0.1f), childName);
                    Assert.That(bounds.max.x, Is.LessThanOrEqualTo(card.rect.xMax + 0.1f), childName);
                    Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(card.rect.yMin - 0.1f), childName);
                    Assert.That(bounds.max.y, Is.LessThanOrEqualTo(card.rect.yMax + 0.1f), childName);
                }

                Transform notificationRoot = FindDeep(root.transform, "Production Notifications");
                Assert.That(notificationRoot, Is.Not.Null);
                for (int index = 0; index < 4; index++)
                {
                    RectTransform row = notificationRoot.Find($"Notification {index + 1}") as RectTransform;
                    Assert.That(row, Is.Not.Null);
                    Assert.That(row.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
                    Assert.That(row.anchorMax, Is.EqualTo(new Vector2(0f, 1f)));
                    Assert.That(row.sizeDelta, Is.EqualTo(new Vector2(380f, 92f)));
                    Assert.That(row.Find("Close"), Is.Not.Null);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void CleanSceneSetup_CreatesCompleteIdempotentUndoableProductionUI()
        {
            InventoryV3SetupPlan plan = InventoryV3ProductionUISetupPlanner.Build(null);
            Assert.That(plan.HasConflicts, Is.False); Assert.That(plan.HasExecutableChanges, Is.True);
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);
            GameObject root = Selection.activeGameObject;
            Assert.That(report.Succeeded, Is.True); Assert.That(root, Is.Not.Null);
            Canvas canvas = root.GetComponentInChildren<Canvas>(true);
            Assert.That(canvas, Is.Not.Null);
            Assert.That(UnityEngine.Object.FindObjectsByType<EventSystem>().Length, Is.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>().Length, Is.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<Light>().Any(value => value.type == LightType.Directional), Is.True);
            Assert.That(InventoryV3PresentationValidationService.ValidateCanvas(canvas).HasBlockingErrors, Is.False);
            InventoryV3SetupPlan second = InventoryV3ProductionUISetupPlanner.Build(canvas.gameObject);
            Assert.That(second.HasConflicts, Is.False); Assert.That(second.HasExecutableChanges, Is.False);
            Undo.PerformUndo();
            Assert.That(root == null, Is.True);
            Undo.ClearAll();
        }

        [Test]
        public void ExistingProductionUI_RepairsAnUnambiguousCameraReferenceOnly()
        {
            Assert.That(InventoryV3ProductionUISetupPlanner.Execute(null).Succeeded, Is.True);
            Canvas canvas = Selection.activeGameObject.GetComponentInChildren<Canvas>(true);
            InventoryInteractionPresenter presenter = canvas.GetComponent<InventoryInteractionPresenter>();
            var so = new SerializedObject(presenter); so.FindProperty("interactionCamera").objectReferenceValue = null; so.ApplyModifiedPropertiesWithoutUndo();
            InventoryV3SetupPlan repair = InventoryV3ProductionUISetupPlanner.Build(canvas.gameObject);
            Assert.That(repair.HasExecutableChanges, Is.True);
            Assert.That(InventoryV3SetupExecutor.Execute(repair).Succeeded, Is.True);
            Assert.That(new SerializedObject(presenter).FindProperty("interactionCamera").objectReferenceValue, Is.Not.Null);
            Assert.That(InventoryV3ProductionUISetupPlanner.Build(canvas.gameObject).HasExecutableChanges, Is.False);
        }

        [Test]
        public void DuplicateCore_BlocksUISetupBeforeMutation()
        {
            New("Core A").AddComponent<InventoryV3Controller>(); New("Core B").AddComponent<InventoryV3Controller>();
            int before = scene.rootCount;
            InventoryV3SetupPlan plan = InventoryV3ProductionUISetupPlanner.Build(null);
            Assert.That(plan.HasConflicts, Is.True);
            Assert.That(InventoryV3SetupExecutor.Execute(plan).Succeeded, Is.False);
            Assert.That(scene.rootCount, Is.EqualTo(before));
        }

        [Test]
        public void ProductionTemplate_IsAdoptableAsANoOpInPrefabMode()
        {
            PrefabStage stage = PrefabStageUtility.OpenPrefab(InventoryV3ProductionUISetupPlanner.TemplatePath);
            Assert.That(stage, Is.Not.Null);
            InventoryV3SetupPlan plan = InventoryV3ProductionUISetupPlanner.Build(stage.prefabContentsRoot);
            Assert.That(plan.HasConflicts, Is.False);
            Assert.That(plan.HasExecutableChanges, Is.False);
        }

        [Test]
        public void OptionalQuestAdapter_RemainsValidWithoutAReceiver()
        {
            InventoryQuestForgeAdapter adapter = Add<InventoryQuestForgeAdapter>();
            SetReference(adapter, "inventory", Add<InventoryV3Controller>());
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(adapter);
            Assert.That(result.HasBlockingErrors, Is.False);
            Assert.That(result.Issues.All(issue => issue.Severity != InventoryV3IssueSeverity.Error), Is.True);
        }

        [Test]
        public void ResponsivePreview_CoversEveryProfileWithoutMutatingLayout()
        {
            InventoryResponsiveLayout layout = Add<InventoryResponsiveLayout>();
            RectTransform canvas = New("Canvas").AddComponent<RectTransform>(); canvas.sizeDelta = new Vector2(1920f, 1080f);
            RectTransform primary = New("Primary").AddComponent<RectTransform>(); primary.sizeDelta = new Vector2(1420f, 720f);
            RectTransform feature = New("Feature").AddComponent<RectTransform>(); feature.sizeDelta = new Vector2(1200f, 700f);
            var so = new SerializedObject(layout);
            so.FindProperty("canvasRect").objectReferenceValue = canvas;
            so.FindProperty("primaryWindow").objectReferenceValue = primary;
            so.FindProperty("featureWindows").arraySize = 1;
            so.FindProperty("featureWindows").GetArrayElementAtIndex(0).objectReferenceValue = feature;
            so.ApplyModifiedPropertiesWithoutUndo();
            string before = EditorJsonUtility.ToJson(layout);
            Vector3 primaryScale = primary.localScale;

            foreach (InventoryV3ResponsivePreviewProfile profile in Enum.GetValues(typeof(InventoryV3ResponsivePreviewProfile)))
            {
                InventoryV3ResponsivePreviewReport report = InventoryV3ResponsivePreviewService.Calculate(layout, profile);
                Assert.That(report.Resolution.x, Is.GreaterThan(0));
                Assert.That(report.PrimaryScale, Is.InRange(0f, 1f));
                Assert.That(report.FeatureScales.Count, Is.EqualTo(1));
            }

            Assert.That(EditorJsonUtility.ToJson(layout), Is.EqualTo(before));
            Assert.That(primary.localScale, Is.EqualTo(primaryScale));
        }

        private T Add<T>() where T : Component => New(typeof(T).Name).AddComponent<T>();
        private GameObject New(string name) => new GameObject(name);
        private T Track<T>(T value) where T : UnityEngine.Object { cleanup.Add(value); return value; }
        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform result = FindDeep(child, name);
                if (result != null) return result;
            }
            return null;
        }
        private static void SetReference(UnityEngine.Object target, string property, UnityEngine.Object value)
        { var so = new SerializedObject(target); so.FindProperty(property).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
