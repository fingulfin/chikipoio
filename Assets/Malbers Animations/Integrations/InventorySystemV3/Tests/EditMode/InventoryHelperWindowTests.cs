using System;
using System.Linq;
using System.Reflection;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The rebuilt Helper window (HELPER_WINDOW_PLAN.md): one-click setup, fixes, content helpers, menus and Find.</summary>
    public sealed class InventoryHelperWindowTests
    {
        [SetUp]
        public void SetUp()
        {
            StageUtility.GoToMainStage();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            InventoryV3ProjectScanner.Invalidate();
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            InventoryV3ProjectScanner.Invalidate();
            Undo.ClearAll();
        }

        private static InventoryV3OneClickResult SetUpSteveScene(bool starter)
        {
            if (!InventoryV3OneClickSetup.TestSceneAvailable) Assert.Ignore("Animal Controller's Create Test Scene (Steve) isn't in this project.");
            return InventoryV3OneClickSetup.SetUpTestScene(starter);
        }

        [Test]
        public void FreshScene_OneClickWithSteve_SetsUpEverythingWithNothingLeftToFix()
        {
            InventoryV3SceneReport before = InventoryV3HelperStatus.Evaluate();
            Assert.That(before.IsFresh, Is.True, "An empty scene is recognised as fresh, so Home offers the test scene.");

            InventoryV3OneClickResult result = SetUpSteveScene(true);
            Assert.That(result.Succeeded, Is.True, string.Join("; ", result.Lines.Select(line => line.Label + ": " + line.Detail)));

            Scene scene = SceneManager.GetActiveScene();
            GameObject steve = result.Player;
            Assert.That(steve, Is.Not.Null);
            Assert.That(steve.GetComponent<MAnimal>(), Is.Not.Null);
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(scene).Length, Is.EqualTo(1));
            Assert.That(InventoryV3PlayerSetupPlanner.Build(steve, InventoryV3SetupTemplate.FullFeature).HasExecutableChanges, Is.False, "Steve is fully wired.");
            Assert.That(InventoryV3ControllerSetupPlanner.Build(null).HasExecutableChanges, Is.False, "Controls are set up.");

            // Steve from the test scene uses MInputLink (Input System), not MalbersInput: interaction and the menu lock still find it.
            MonoBehaviour input = InventoryV3PlayerSetupPlanner.ResolveInputSource(steve);
            Assert.That(input, Is.Not.Null);
            Assert.That(new SerializedObject(steve.GetComponent<MalbersInteractionInputBridge>()).FindProperty("inputSource").objectReferenceValue, Is.SameAs(input));
            SerializedProperty locks = new SerializedObject(InventoryV3HelperStatus.FindInScene<InventoryUIStateCoordinator>(scene)[0]).FindProperty("disableWhileScreenOpen");
            Assert.That(Enumerable.Range(0, locks.arraySize).Select(i => locks.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(),
                Does.Contain(input).And.Not.Contain(null), "Player input pauses while a screen is open, and the list has no empty rows.");

            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryChest>(scene).Length, Is.EqualTo(1), "Starter chest");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryVendor>(scene).Length, Is.EqualTo(1), "Starter shop");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryCurrencyPickup>(scene).Length, Is.EqualTo(1), "Starter gold");
            string saveFile = new SerializedObject(InventoryV3HelperStatus.FindInScene<InventoryPersistenceCoordinator>(scene)[0]).FindProperty("saveFileName").stringValue;
            Assert.That(saveFile, Does.StartWith("inventory-v3-test-"), "A test scene never overwrites the game's save.");

            // Every feature added since the first one-click, by name, so a later change can't quietly drop one.
            Assert.That(steve.GetComponent<MalbersSuperItemBridge>(), Is.Not.Null, "Weapons appear as Super Items.");
            Assert.That(new SerializedObject(steve.GetComponent<MalbersSuperItemBridge>()).FindProperty("catalog").objectReferenceValue, Is.Not.Null, "Super Item catalog");
            Assert.That(steve.GetComponent<MalbersPouchBridge>(), Is.Not.Null, "Ammo comes from the bag.");
            Assert.That(steve.GetComponent<MalbersEnchantmentEffects>(), Is.Not.Null, "Enchantment effects");
            Assert.That(steve.GetComponent<MalbersEncumbranceBridge>(), Is.Not.Null, "Encumbrance");
            Assert.That(steve.GetComponent<MalbersInventoryStatReceiver>(), Is.Not.Null, "Combat bonuses");
            Assert.That(steve.GetComponent<InventoryStatusReceiver>(), Is.Not.Null, "Status effects");
            Assert.That(steve.GetComponent<MalbersStatusTarget>(), Is.Not.Null, "Status effects move and hurt a Malbers character.");
            Assert.That(InventoryV3SuperItemTemplateMatch.Mismatch(steve), Is.Null, "Steve matches the Super Item template (bow pose, grip and aim).");
            Assert.That(InventoryV3SuperItemInputRepair.MissingInputs(steve), Is.Empty, "Super Item actions have their input buttons.");
            Assert.That(InventoryV3CameraRig.NeedsRig(scene), Is.False, "The scene has the Malbers camera rig, so bows aim on the crosshair.");
            foreach (Type type in new[] { typeof(InventoryWorkbench), typeof(InventoryInstanceStats), typeof(InventoryTooltipPresenter), typeof(InventoryAmmoCounter),
                         typeof(InventoryStatusHud), typeof(InventoryStatusScreenEffects), typeof(InventoryPinnedRecipeTracker), typeof(InventoryThemeScope),
                         typeof(InventoryControlsScreen), typeof(InventoryWorldPromptController) })
                Assert.That(Resources.FindObjectsOfTypeAll(type).OfType<Component>().Any(value => value.gameObject.scene == scene), Is.True, type.Name + " is in the scene.");

            // The newer starter content.
            InventoryChest starterChest = InventoryV3HelperStatus.FindInScene<InventoryChest>(scene)[0];
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryCraftingStation>(scene).Select(value => new SerializedObject(value).FindProperty("stationType").objectReferenceValue?.name),
                Does.Contain("InventoryV3ForgeStation"), "Starter Forge");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryLootDrop>(scene).Length, Is.EqualTo(1), "Starter crate");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryStatusEffectZone>(scene).Length, Is.EqualTo(1), "Haste zone");
            Assert.That(starterChest.name, Does.Contain("Starter Chest"));

            InventoryV3ProjectScanner.Invalidate();
            InventoryV3SceneReport after = InventoryV3HelperStatus.Evaluate();
            Assert.That(after.HasInventory && after.UiReady && after.PlayerReady && after.ControlsReady && after.SavesReady, Is.True);
            foreach (InventoryV3HelperArea area in new[] { InventoryV3HelperArea.ScenePlayer, InventoryV3HelperArea.Screens, InventoryV3HelperArea.Controls, InventoryV3HelperArea.Saves })
                Assert.That(after.Issues(area).Where(issue => issue.Severity >= InventoryV3IssueSeverity.Warning).Select(issue => issue.Id + " " + issue.Message), Is.Empty,
                    $"{area}: a fresh one-click scene has nothing to fix.");
        }

        /// <summary>Animal Controller's own test scene, with its stock (Weapon Manager) Steve: what a customer's character looks like.</summary>
        private static GameObject CreateAnimalControllerSteveScene()
        {
            if (!InventoryV3OneClickSetup.TestSceneAvailable) Assert.Ignore("Animal Controller's Create Test Scene (Steve) isn't in this project.");
            Type menu = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("MalbersAnimations.MalbersACMenu", false)).First(type => type != null);
            menu.GetMethod("CreateSampleSceneSteve", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            return InventoryV3OneClickSetup.FindPlayer(SceneManager.GetActiveScene(), out _);
        }

        [Test]
        public void TestScene_UsesInventoryV3sOwnSteve_AndLeavesAnimalControllersPrefabAlone()
        {
            InventoryV3OneClickResult result = SetUpSteveScene(false);
            Assert.That(result.Succeeded, Is.True);
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(PrefabUtility.GetOutermostPrefabInstanceRoot(result.Player));
            Assert.That(AssetDatabase.GetAssetPath(source), Is.EqualTo(InventoryV3OneClickSetup.InventoryStevePath), "The test scene's Steve is Inventory V3's Steve.");
            Assert.That(result.Player.GetComponent<MalbersAnimations.Items.SuperItemManager>(), Is.Not.Null);
            Assert.That(result.Player.GetComponent<MalbersAnimations.Items.PouchManager>(), Is.Not.Null);
            AnimalControllerAssets_HaveNoInventoryV3Parts();
        }

        /// <summary>
        /// Inventory V3 must never be saved into another product's assets: customers have the stock files, so anything V3
        /// stored there (as happened to Animal Controller's Steve) silently disappears in their projects.
        /// </summary>
        [Test]
        public void AnimalControllerAssets_HaveNoInventoryV3Parts()
        {
            string v3 = InventoryV3PackagePaths.Root;
            var scripts = new System.Collections.Generic.HashSet<string>(AssetDatabase.FindAssets("t:MonoScript", new[] { v3 }).Distinct());
            var guid = new System.Text.RegularExpressions.Regex("m_Script: \\{fileID: 11500000, guid: ([0-9a-f]{32})");
            var offenders = new System.Collections.Generic.List<string>();
            foreach (string assetGuid in AssetDatabase.FindAssets("t:Prefab t:Scene", new[] { "Assets/Malbers Animations" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(assetGuid);
                if (path.StartsWith(v3 + "/", StringComparison.Ordinal) || !System.IO.File.Exists(path)) continue;
                foreach (System.Text.RegularExpressions.Match match in guid.Matches(System.IO.File.ReadAllText(path)))
                    if (scripts.Contains(match.Groups[1].Value)) { offenders.Add(path); break; }
            }
            Assert.That(offenders, Is.Empty, "These Malbers assets contain Inventory V3 components. Restore the product's own copy and keep V3's parts in V3's prefabs or scenes.");
        }

        [Test]
        public void OneClick_InventoryPartIsOneUndoStep()
        {
            // A customer's own character: Animal Controller's stock Steve, which One-Click wires up from nothing.
            CreateAnimalControllerSteveScene();
            InventoryV3OneClickResult result = InventoryV3OneClickSetup.Run(null, true);
            Assert.That(result.Succeeded, Is.True);
            GameObject steve = result.Player;
            Undo.PerformUndo();
            Scene scene = SceneManager.GetActiveScene();
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(scene), Is.Empty);
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryChest>(scene), Is.Empty);
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryCraftingStation>(scene), Is.Empty, "The starter Forge goes too.");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryLootDrop>(scene), Is.Empty, "The starter crate goes too.");
            Assert.That(InventoryV3HelperStatus.FindInScene<InventoryStatusEffectZone>(scene), Is.Empty, "The Haste zone goes too.");
            Assert.That(steve != null && steve.GetComponent<MalbersInventoryPlayerBridge>() == null, Is.True, "Steve stays, without the inventory parts.");
        }

        [Test]
        public void Fix_RepairsABrokenChestRig()
        {
            Assert.That(SetUpSteveScene(true).Succeeded, Is.True);
            InventoryChest chest = InventoryV3HelperStatus.FindInScene<InventoryChest>(SceneManager.GetActiveScene())[0];
            Object.DestroyImmediate(chest.GetComponent<MalbersWorldInteractionBridge>());
            InventoryV3ValidationIssue issue = InventoryV3PeripheralValidationService.Validate(chest).Issues
                .FirstOrDefault(value => value.Id == InventoryV3PeripheralValidationService.MissingBridge);
            Assert.That(issue, Is.Not.Null);
            InventoryV3HelperFix fix = InventoryV3HelperFixes.For(issue);
            Assert.That(fix, Is.Not.Null);
            Assert.That(fix.Automatic, Is.True);
            fix.Apply();
            Assert.That(chest.GetComponent<MalbersWorldInteractionBridge>(), Is.Not.Null);
            Assert.That(InventoryV3PeripheralValidationService.Validate(chest).Issues.Where(value => value.Severity >= InventoryV3IssueSeverity.Warning), Is.Empty);
        }

        [Test]
        public void Fix_CleansEmptyAndRepeatedCatalogRows()
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            var catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            try
            {
                var serialized = new SerializedObject(catalog);
                SerializedProperty list = serialized.FindProperty("items");
                foreach (Object value in new Object[] { item, null, item })
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = value;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                InventoryV3HelperFixes.CleanLists(catalog);
                SerializedProperty cleaned = new SerializedObject(catalog).FindProperty("items");
                Assert.That(cleaned.arraySize, Is.EqualTo(1));
                Assert.That(cleaned.GetArrayElementAtIndex(0).objectReferenceValue, Is.SameAs(item));
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Duplicates_GetAFreshIdForEveryKind()
        {
            foreach (string path in new[]
                     {
                         "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Stations/InventoryV3ForgeStation.asset",
                         "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/StatusEffects/Burning.asset",
                         "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Items/IronSword.asset"
                     })
            {
                Object source = AssetDatabase.LoadMainAssetAtPath(path);
                Assert.That(source, Is.Not.Null, path);
                Object copy = InventoryV3ContentAuthoring.CreateVariant(source);
                try
                {
                    string Id(Object asset) => InventoryV3ContentAuthoring.StableIdProperties.Select(name => new SerializedObject(asset).FindProperty(name))
                        .First(property => property != null).stringValue;
                    Assert.That(Id(copy), Is.Not.Empty.And.Not.EqualTo(Id(source)), path);
                }
                finally
                {
                    // Duplicating registers the copy in the shipped catalogs; take it back out so the demo data stays clean.
                    InventoryV3ContentRegistrations.Forget(copy as InventoryItemDefinition);
                    AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(copy));
                    AssetDatabase.SaveAssets();
                }
            }
        }

        [Test]
        public void ContentTypes_ClassifyEveryShippedItemAndOfferTemplates()
        {
            foreach (InventoryItemDefinition item in InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.Items).OfType<InventoryItemDefinition>())
                Assert.That(InventoryV3ContentTypes.Of(item), Is.Not.Null, item.name);
            foreach (string id in new[] { "weapon", "ammo", "armour", "consumable", "material", "recipe", "shop", "effect" })
                Assert.That(InventoryV3ContentTypes.Templates(InventoryV3ContentTypes.Get(id)), Is.Not.Empty, id + " has a shipped example to start from.");
            Assert.That(InventoryV3ContentTypes.All.Count(type => type.Group != InventoryV3ContentTypes.Settings), Is.EqualTo(16), "Sixteen content cards on Create (Status reaction joined in Addendum C).");
            Assert.That(InventoryV3ActionCatalog.All.Any(value => value.Kind == InventoryV3ActionKind.ApplyStatusEffect), Is.True);
        }

        [Test]
        public void EveryAuthorableAssetType_CanBeCreatedFromTheHelper()
        {
            var assemblies = new[] { typeof(InventoryItemDefinition).Assembly, typeof(MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog).Assembly };
            string[] missing = assemblies.SelectMany(assembly => assembly.GetTypes())
                .Where(type => !type.IsAbstract && typeof(ScriptableObject).IsAssignableFrom(type))
                .Where(type => type.GetCustomAttributes(typeof(CreateAssetMenuAttribute), false).Length > 0)
                .Where(type => !typeof(InventoryItemAction).IsAssignableFrom(type)) // made by the Item action card, one per action kind
                .Where(type => InventoryV3ContentTypes.All.All(card => card.AssetType != type))
                .Select(type => type.Name)
                .ToArray();
            Assert.That(missing, Is.Empty, "These asset types have no card on the Helper's Create page.");
        }

        [Test]
        public void Menus_LiveUnderOneRoot()
        {
            string[] stray = TypeCache.GetMethodsWithAttribute<MenuItem>()
                .Where(method => (method.DeclaringType?.Namespace ?? string.Empty).StartsWith("MalbersAnimations.InventorySystem.V3", StringComparison.Ordinal))
                .SelectMany(method => method.GetCustomAttributes<MenuItem>())
                .Select(attribute => attribute.menuItem)
                .Where(path => path.StartsWith("Malbers/", StringComparison.Ordinal) || path.StartsWith("Malbers Animations/", StringComparison.Ordinal))
                .ToArray();
            Assert.That(stray, Is.Empty, "Every Inventory V3 menu is under Tools > Malbers Animations > Inventory V3.");
            Assert.That(TypeCache.GetMethodsWithAttribute<MenuItem>().SelectMany(method => method.GetCustomAttributes<MenuItem>())
                .Any(attribute => attribute.menuItem == InventoryV3HelperWindow.MenuPath + " %#i"), Is.True, "The Helper opens with Ctrl+Shift+I.");
        }

        [Test]
        public void FindAnything_OffersPagesThingsToDoAndContent()
        {
            var frame = new InventoryV3HelperFrame(new UnityEngine.UIElements.VisualElement(), InventoryV3HelperWindow.CreatePages());
            string[] titles = frame.AllCommands().Select(command => command.Title).ToArray();
            Assert.That(titles, Does.Contain("Library").And.Contain("Tools"));
            Assert.That(titles, Does.Contain("Create a weapon").And.Contain("Add a storage chest to the scene").And.Contain("Set up a test scene with Steve"));
            Assert.That(titles, Does.Contain("Run a health check"));
        }
    }
}
