using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryUIAnchorTests
    {
        private const string TestsFolder = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests";

        // Screen-level v1 hierarchy names. Tests reach these through InventoryUIAnchor IDs, never by path, so the same
        // tests run against any production layout.
        private static readonly string[] ScreenLevelNames =
        {
            "Inventory Window", "Feature Mockups", "Hotbar/", "Production Interaction Prompt", "Production Notifications",
            "Prototype Label", "Window/", "Chest Storage", "Shop Purchase", "Shop Dialogue", "Loot Popup", "Sell Mode",
            "Stack Split", "Primary Action Grid", "Slot Grid", "Category Rail"
        };

        private static readonly Regex FindLiteral = new Regex(@"\bFind\(\s*\$?""(?<path>[^""]*)""", RegexOptions.CultureInvariant);

        [Test]
        public void TestSources_DoNotLookUpScreenLevelUiByHierarchyPath()
        {
            string root = Path.GetFullPath(TestsFolder);
            var offenders = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.EndsWith(nameof(InventoryUIAnchorTests) + ".cs"))
                .SelectMany(file => FindLiteral.Matches(File.ReadAllText(file)).Cast<Match>()
                    .Select(match => match.Groups["path"].Value)
                    .Where(path => ScreenLevelNames.Any(path.Contains))
                    .Select(path => Path.GetFileName(file) + ": " + path))
                .ToArray();
            Assert.That(offenders, Is.Empty, "Use InventoryUIAnchor IDs instead of hierarchy paths:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void Anchors_AreFoundByIdIncludingInactiveObjects()
        {
            var root = new GameObject("Root");
            try
            {
                var child = new GameObject("Child");
                child.transform.SetParent(root.transform);
                child.AddComponent<InventoryUIAnchor>().SetId("test.child");
                child.SetActive(false);
                Assert.That(InventoryUIAnchor.Find(root.transform, "test.child"), Is.Not.Null);
                Assert.That(InventoryUIAnchor.Find<Transform>(root.transform, "test.child"), Is.EqualTo(child.transform));
                Assert.That(InventoryUIAnchor.Find(root.transform, "test.missing"), Is.Null);
                Assert.That(InventoryUIAnchor.Find(null, "test.child"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ProductionPrefabV1_CarriesEveryAnchorTheTestsUseExactlyOnce()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3StationWindowSetup.PrefabPath);
            try
            {
                Transform canvas = root.GetComponentInChildren<Canvas>(true).transform;
                string[] ids = InventoryUIAnchor.IdsUnder(canvas).ToArray();
                Assert.That(ids, Is.Unique, "Anchor IDs must be unique within a production UI.");
                string[] required =
                {
                    InventoryUIIds.InventoryGrid, InventoryUIIds.InventoryActions, InventoryUIIds.ActionUse, InventoryUIIds.ActionEquip,
                    InventoryUIIds.ActionSplit, InventoryUIIds.ActionDrop, InventoryUIIds.InventorySort, InventoryUIIds.SortOption("quantity"),
                    InventoryUIIds.InventoryTab(1), InventoryUIIds.InventorySlot(1), InventoryUIIds.InventorySlot(18), InventoryUIIds.Hotbar,
                    InventoryUIIds.HotbarSlot(1), InventoryUIIds.InteractionPrompt, InventoryUIIds.InteractionPromptTitle,
                    InventoryUIIds.FeatureRoot, InventoryUIIds.Feature(0), InventoryUIIds.FeatureClose(13), InventoryUIIds.SplitPanel,
                    InventoryUIIds.SplitSlider, InventoryUIIds.ChestQuantity, InventoryUIIds.ChestPlayerSlot(1), InventoryUIIds.ChestSlot(8),
                    InventoryUIIds.ShopRow(1), InventoryUIIds.ShopPayment(3), InventoryUIIds.ShopBuy, InventoryUIIds.DialogueBuy,
                    InventoryUIIds.LootTake(2), InventoryUIIds.LootClose, InventoryUIIds.SellSlot(1), InventoryUIIds.SellConfirm,
                    InventoryUIIds.PrototypeLauncher
                };
                string[] missing = required.Where(id => !ids.Contains(id)).ToArray();
                Assert.That(missing, Is.Empty, "Missing anchors: " + string.Join(", ", missing));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void AnchorSetup_IsIdempotent()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3StationWindowSetup.PrefabPath);
            try
            {
                Transform canvas = root.GetComponentInChildren<Canvas>(true).transform;
                int before = canvas.GetComponentsInChildren<InventoryUIAnchor>(true).Length;
                InventoryV3AnchorSetup.Apply(canvas);
                Assert.That(canvas.GetComponentsInChildren<InventoryUIAnchor>(true).Length, Is.EqualTo(before));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
