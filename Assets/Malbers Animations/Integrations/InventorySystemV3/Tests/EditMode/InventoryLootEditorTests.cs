using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Loot plan L7: health checks, the Loot Drop inspector, and the odds shown by Simulate.</summary>
    public sealed class InventoryLootEditorTests
    {
        private readonly List<Object> cleanup = new List<Object>();
        private Scene scene;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject root in scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>())
                if (root != null) Object.DestroyImmediate(root);
            foreach (Object value in cleanup.AsEnumerable().Reverse()) if (value != null) Object.DestroyImmediate(value);
            cleanup.Clear();
        }

        [Test]
        public void LootDrop_HealthCheck_AsksForATable_AndExplainsAMissingDeath()
        {
            var plain = new GameObject("Cursed Altar");
            InventoryLootDrop drop = plain.AddComponent<InventoryLootDrop>();
            string[] ids = InventoryV3PeripheralValidationService.Validate(drop).Issues.Select(issue => issue.Id).ToArray();
            Assert.That(ids, Contains.Item(InventoryV3PeripheralValidationService.MissingContent));
            Assert.That(ids, Contains.Item(InventoryV3PeripheralValidationService.NoDeathSource));

            drop.EditorConfigure(Table(new InventoryLootTableEntry(Item("ore"), 1f, 1, 1)));
            InventoryV3ValidationIssue warning = InventoryV3PeripheralValidationService.Validate(drop).Issues.Single();
            Assert.That(warning.Id, Is.EqualTo(InventoryV3PeripheralValidationService.NoDeathSource));
            Assert.That(warning.Severity, Is.EqualTo(InventoryV3IssueSeverity.Warning), "Calling Drop() from an event is fine, so it's only a warning.");
        }

        [Test]
        public void LootDrop_FindsAHealthStat_AndPicksABurst()
        {
            StatID health = AssetDatabase.FindAssets("t:StatID Health").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<StatID>).FirstOrDefault(value => value != null && value.name == "Health");
            Assume.That(health, Is.Not.Null, "The Malbers Health stat ID ships with the Animal Controller.");
            var crate = new GameObject("Crate");
            Stats stats = crate.AddComponent<Stats>();
            stats.stats = new List<Stat> { new Stat { ID = health } };
            InventoryLootDrop drop = crate.AddComponent<InventoryLootDrop>();
            InventoryLootDeathInfo info = drop.DeathInfo;
            Assert.That(info.Found, Is.True);
            Assert.That(info.KeepsBody, Is.False);
            Assert.That(drop.ResolvedDelivery, Is.EqualTo(InventoryLootDelivery.ScatteredWorldDrops), "Automatic bursts loot from things without a body.");
            Assert.That(InventoryV3PeripheralValidationService.Validate(drop).Issues.Select(issue => issue.Id),
                Has.No.Member(InventoryV3PeripheralValidationService.NoDeathSource));
        }

        [Test]
        public void LootDrop_UsesTheMalbersStyleInspector()
        {
            InventoryLootDrop drop = new GameObject("Drop").AddComponent<InventoryLootDrop>();
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(drop);
            cleanup.Add(editor);
            Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>());
            Assert.That(editor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI.");
        }

        [Test]
        public void LootAssets_UseTheMalbersStyleInspector_WithTheirTabs()
        {
            InventoryLootTable table = Table();
            InventoryLootSettings settings = ScriptableObject.CreateInstance<InventoryLootSettings>();
            cleanup.Add(settings);
            foreach ((Object asset, int tabs) in new (Object, int)[] { (table, 3), (settings, 4) }) // settings: General, Beacons, Drop burst, Effects
            {
                UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(asset);
                cleanup.Add(editor);
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), asset.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI.");
                Assert.That(((InventoryV3Inspector)editor).TabCountForTests, Is.EqualTo(tabs), asset.GetType().Name);
            }
        }

        [Test]
        public void Spawner_WarnsWhenItsItemListHidesTheTable_AndNeedsNoWiring()
        {
            InventoryItemDefinition ore = Item("ore");
            var host = new GameObject("Spawner");
            InventoryWorldSpawner spawner = host.AddComponent<InventoryWorldSpawner>();
            spawner.EditorConfigure(Table(new InventoryLootTableEntry(ore, 1f, 1, 1)), InventoryLootDelivery.SingularLootBag,
                new[] { new InventoryWorldSpawnEntry(ore, 1f, 1, 1, 1, 1) }, null, null, null, host.transform, 2f);
            string[] ids = InventoryV3PeripheralValidationService.Validate(spawner).Issues.Select(issue => issue.Id).ToArray();
            Assert.That(ids, Contains.Item(InventoryV3PeripheralValidationService.ItemListOverridesTable));
            Assert.That(ids, Has.No.Member(InventoryV3PeripheralValidationService.InvalidDelivery), "The bag and the inventory are found at runtime.");
        }

        [Test]
        public void LootTable_HealthChecks_CatchEachMistake()
        {
            InventoryItemDefinition ore = Item("ore");
            InventoryLootTable loop = Table();
            InventoryLootTable other = Table(InventoryLootTableEntry.ForTable(loop, 1f));
            loop.EditorSetData(new[] { InventoryLootTableEntry.ForTable(other, 1f) }, 1, 1, true);
            Assert.That(Messages(loop), Has.Some.Contains("contains itself"));

            InventoryLootTable incomplete = Table(InventoryLootTableEntry.ForCurrency(null, 1f, 1, 1), InventoryLootTableEntry.ForTable(null, 1f),
                new InventoryLootTableEntry(ore, 1f, 1, 1).WithUpgrades(new InventoryLootUpgrades(1f, 1, 2, 0f, 0f)));
            string[] messages = Messages(incomplete);
            Assert.That(messages, Has.Some.Contains("Currency row with no currency"));
            Assert.That(messages, Has.Some.Contains("Table row with no table"));
            Assert.That(messages, Has.Some.Contains("can't be enhanced"));

            InventoryLootTable independent = Table(InventoryLootTableEntry.ForNothing(1f), new InventoryLootTableEntry(ore, 1f, 1, 1));
            independent.EditorSetContract("test.independent", InventoryLootStrategy.IndependentChance);
            Assert.That(Messages(independent), Has.Some.Contains("only means something in a Weighted Rolls table"));

            InventoryLootTable alwaysOnly = Table(new InventoryLootTableEntry(ore, 0f, 1, 1).Always());
            Assert.That(Messages(alwaysOnly), Has.None.Contains("positive weight"), "A table of always-drop rows needs no weights.");
        }

        [Test]
        public void Simulate_ShowsTheOddsTheTableRolls()
        {
            InventoryItemDefinition ore = Item("ore");
            InventoryItemDefinition apple = Item("apple");
            InventoryLootTable table = Table(new InventoryLootTableEntry(ore, 1f, 1, 1), new InventoryLootTableEntry(apple, 3f, 1, 1), InventoryLootTableEntry.ForNothing(4f));
            LootSimulation result = LootSimulation.Run(table, 4000, 1f, 0, null);
            Assert.That(result.Lines.Single(line => line.Name == "apple").Rate, Is.EqualTo(0.375f).Within(0.03f));
            Assert.That(result.Lines.Single(line => line.Name == "ore").Rate, Is.EqualTo(0.125f).Within(0.02f));
            Assert.That(result.NothingRate, Is.EqualTo(0.5f).Within(0.03f));
        }

        [Test]
        public void ShippedLootSettings_AreReadyWithNoSetup()
        {
            InventoryLootSettings settings = InventoryV3LootAssets.Settings;
            Assert.That(settings, Is.Not.Null, "Loot Settings ship in a Resources folder.");
            Assert.That(Resources.Load<InventoryLootSettings>(InventoryLootSettings.ResourcePath), Is.SameAs(settings));
            Assert.That(settings.LootBagPrefab, Is.Not.Null, "A loot bag ships.");
            Assert.That(settings.LootBagPrefab.GetComponent<InventoryWorldInteractable>()?.Kind, Is.EqualTo(InventoryInteractionKind.Loot));
            Assert.That(settings.GlowMaterial, Is.Not.Null);
            Assert.That(settings.BeamMaterial, Is.Not.Null);
            Assert.That(settings.LegendarySound, Is.Not.Null);
            Assert.That(settings.HoldToTakeAll, Is.EqualTo(0.5f).Within(0.001f), "Hold matches the shop's hold to buy.");
            Assert.That(settings.BeaconFor(InventoryItemRarity.Common), Is.EqualTo(InventoryLootBeaconStyle.None));
            Assert.That(settings.BeaconFor(InventoryItemRarity.Uncommon), Is.EqualTo(InventoryLootBeaconStyle.Glow));
            Assert.That(settings.BeaconFor(InventoryItemRarity.Epic), Is.EqualTo(InventoryLootBeaconStyle.Beam));
            Assert.That(settings.BeaconFor(InventoryItemRarity.Legendary), Is.EqualTo(InventoryLootBeaconStyle.TallBeam));
        }

        private string[] Messages(InventoryLootTable table) =>
            InventoryV3ContentValidationService.Validate(table).Issues.Select(issue => issue.Message).ToArray();

        private InventoryLootTable Table(params InventoryLootTableEntry[] entries)
        {
            InventoryLootTable table = ScriptableObject.CreateInstance<InventoryLootTable>();
            table.EditorSetData(entries, 1, 1, true);
            table.EditorSetContract("test.loot." + cleanup.Count, InventoryLootStrategy.WeightedRolls);
            cleanup.Add(table);
            return table;
        }

        private InventoryItemDefinition Item(string id)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 1f, false, true, string.Empty);
            item.name = id;
            cleanup.Add(item);
            return item;
        }
    }
}
