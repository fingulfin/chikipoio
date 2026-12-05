using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Structure of the generated production UI (v2) prefab. The v1 prefab must be untouched by generating it.</summary>
    public sealed class InventoryProductionUIv2Tests
    {
        [Test]
        public void ProductionPrefabV2_HasLayersServicesAndStationUi()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3ProductionUIv2Setup.V2Path), Is.Not.Null,
                "Run Tools > Malbers Animations > Inventory V3 > Maintenance > Build Production UI v2.");
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                Canvas canvas = root.GetComponentsInChildren<Canvas>(true).First(value => value.isRootCanvas || value.transform.parent == root.transform);
                Transform safe = InventoryUIAnchor.Find(canvas.transform, InventoryV3ProductionUIv2Setup.SafeAreaId)?.transform;
                Assert.That(safe, Is.Not.Null);
                Assert.That(safe.parent, Is.EqualTo(canvas.transform));
                Assert.That(safe.GetComponent<InventorySafeArea>(), Is.Not.Null);

                string[] layers =
                {
                    InventoryV3ProductionUIv2Setup.HudLayerId, InventoryV3ProductionUIv2Setup.ScreenLayerId,
                    InventoryV3ProductionUIv2Setup.ModalLayerId, InventoryV3ProductionUIv2Setup.ToastLayerId
                };
                int previousOrder = int.MinValue;
                foreach (string id in layers)
                {
                    InventoryUIAnchor layer = InventoryUIAnchor.Find(canvas.transform, id);
                    Assert.That(layer, Is.Not.Null, id);
                    Assert.That(layer.transform.parent, Is.EqualTo(safe), id + " sits inside the safe area.");
                    Canvas subCanvas = layer.GetComponent<Canvas>();
                    Assert.That(subCanvas, Is.Not.Null, id + " is a sub-canvas so it batches on its own.");
                    Assert.That(subCanvas.overrideSorting && subCanvas.sortingOrder > previousOrder, Is.True, id + " draws above the layer before it.");
                    previousOrder = subCanvas.sortingOrder;
                }
                Assert.That(InventoryUIAnchor.Find(canvas.transform, InventoryV3ProductionUIv2Setup.HudLayerId)
                    .GetComponent<UnityEngine.UI.GraphicRaycaster>(), Is.Null, "The HUD never takes pointer input.");

                Assert.That(canvas.GetComponent<InventoryV3Controller>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryLoadoutController>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryUIStateCoordinator>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryInputRouter>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryPersistenceCoordinator>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryWorkbench>(), Is.Not.Null);
                var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
                Assert.That(showcase, Is.Not.Null);
                Assert.That(showcase.LegacyPresentation, Is.False, "v2 presents features through its own screens.");

                Transform screens = InventoryUIAnchor.Find(canvas.transform, InventoryV3ProductionUIv2Setup.ScreenLayerId).transform;
                Transform hud = InventoryUIAnchor.Find(canvas.transform, InventoryV3ProductionUIv2Setup.HudLayerId).transform;
                Assert.That(screens.Find(InventoryV3StationWindowSetup.WindowName), Is.Not.Null);
                Transform world = hud.Find(InventoryV3ProductionUIv2Setup.WorldHudName);
                Assert.That(world, Is.Not.Null, "The world HUD group fades while screens are open.");
                Assert.That(world.Find(InventoryV3StationWindowSetup.TrackerName), Is.Not.Null);
                Assert.That(world.Find(InventoryV3StationWindowSetup.QueueWidgetName), Is.Not.Null);
                Transform screenLayer = InventoryUIAnchor.Find(canvas.transform, InventoryV3ProductionUIv2Setup.ScreenLayerId).transform;
                Assert.That(InventoryUIAnchor.Find(canvas.transform, InventoryUIIds.FeatureRoot), Is.Null, "No v1 presentation remains.");
                Assert.That(InventoryUIAnchor.Find(canvas.transform, InventoryUIIds.InventoryTabs).transform.IsChildOf(screenLayer), Is.True,
                    "Category tabs are the v2 window's header tabs.");
                Assert.That(canvas.GetComponent<InventoryV3Controller>() != null && screenLayer.GetComponentInChildren<InventoryMainWindowScreen>(true) != null,
                    Is.True, "The main inventory window is on the screen layer.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void DemoScene_IsAProductionUIv2PrefabInstance()
        {
            string[] dependencies = AssetDatabase.GetDependencies(InventoryV3DemoSceneConverter.DemoScenePath, false);
            Assert.That(dependencies, Does.Contain(InventoryV3ProductionUIv2Setup.V2Path),
                "The demo scene's UI is an instance of the production UI v2 prefab.");
        }

        [Test]
        public void NewScenes_AlwaysGetTheThemedProductionUIv2()
        {
            Assert.That(InventoryV3ProductionUISetupPlanner.CreationTemplatePath, Is.EqualTo(InventoryV3ProductionUIv2Setup.V2Path));
        }

        [Test]
        public void ProductionPrefabV2_PassesPresentationValidation()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3ProductionUIv2Setup.V2Path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                InventoryV3ValidationResult result = InventoryV3PresentationValidationService.ValidateCanvas(canvas);
                Assert.That(result.ErrorCount + result.WarningCount, Is.Zero,
                    string.Join(" | ", result.Issues.Select(issue => issue.Message)));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void ProductionPrefabV1_KeepsTheOriginalPresentation()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3StationWindowSetup.PrefabPath);
            try
            {
                Transform canvas = root.GetComponentInChildren<Canvas>(true).transform;
                Assert.That(InventoryUIAnchor.Find(canvas, InventoryUIIds.InventoryWindow), Is.Not.Null);
                Assert.That(InventoryUIAnchor.Find(canvas, InventoryUIIds.FeatureRoot), Is.Not.Null);
                Assert.That(canvas.GetComponent<InventoryFeatureShowcaseController>().LegacyPresentation, Is.True);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
