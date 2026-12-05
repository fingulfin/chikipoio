using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Save slots, the schema 3 document and upgrading older saves.</summary>
    public sealed class InventorySaveDocumentTests
    {
        private IDisposable scope;
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Application.temporaryCachePath, "InventoryV3SaveDocumentTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            scope = InventoryStorageEnvironment.PushScope(root);
            InventoryV3Saves.SetSlot(InventoryV3Saves.DefaultSlot);
        }

        [TearDown]
        public void TearDown()
        {
            InventoryV3Saves.SetSlot(InventoryV3Saves.DefaultSlot);
            scope?.Dispose();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void Schema2Saves_UpgradeWithTheirWorldObjectsInALegacySection()
        {
            var legacy = new InventoryWorldSnapshot
            {
                schemaVersion = 2,
                transactionId = "t1",
                commitMarker = "t1",
                player = new InventorySaveData { containerId = "player", capacity = 10 },
                loadout = new InventoryLoadoutSaveData()
            };
            legacy.chests.Add(new InventorySaveData { containerId = "chest-a", capacity = 5 });
            legacy.vendors.Add(new InventoryVendorSnapshot { vendorId = "vendor-a" });
            legacy.lootBags.Add(new InventoryLootBagSnapshot { persistentId = "bag-a" });
            legacy.accounts.Add(new InventoryAccountSnapshot { accountId = "player" });

            InventorySaveDocument document = InventoryPersistenceCoordinator.ParseDocument(JsonUtility.ToJson(legacy));

            Assert.That(document, Is.Not.Null);
            Assert.That(document.player.player.containerId, Is.EqualTo("player"));
            Assert.That(document.player.chests, Is.Empty, "World objects move out of the player section.");
            Assert.That(document.player.accounts.Single().accountId, Is.EqualTo("player"), "Wallets stay with the player.");
            InventorySceneSaveData section = document.Scene(InventorySaveDocument.LegacySceneKey);
            Assert.That(section.Find("chest", "chest-a"), Is.Not.Null);
            Assert.That(section.Find("vendor", "vendor-a"), Is.Not.Null);
            Assert.That(section.Find("loot-bag", "bag-a"), Is.Not.Null);
        }

        [Test]
        public void Schema3Documents_RoundTripAndIncompleteOnesAreRejected()
        {
            var document = new InventorySaveDocument
            {
                transactionId = "t2",
                commitMarker = "t2",
                playSeconds = 42,
                player = new InventoryWorldSnapshot { transactionId = "p", commitMarker = "p", player = new InventorySaveData(), loadout = new InventoryLoadoutSaveData() }
            };
            document.Scene("scene-a", true).Put("chest", "c", "{}");

            InventorySaveDocument parsed = InventoryPersistenceCoordinator.ParseDocument(JsonUtility.ToJson(document));
            Assert.That(parsed.playSeconds, Is.EqualTo(42));
            Assert.That(parsed.Scene("scene-a").Find("chest", "c").json, Is.EqualTo("{}"));

            document.commitMarker = "not committed";
            Assert.That(InventoryPersistenceCoordinator.ParseDocument(JsonUtility.ToJson(document)), Is.Null, "A half-written save is never loaded.");
            Assert.That(InventoryPersistenceCoordinator.ParseDocument("{\"schemaVersion\":99}"), Is.Null);
        }

        [Test]
        public void SceneSections_ReplaceRecordsAndKeepOthers()
        {
            var section = new InventorySceneSaveData { sceneKey = "s" };
            section.Put("chest", "a", "1");
            section.Put("pickup", "a", "2");
            section.Put("chest", "a", "3");
            Assert.That(section.records.Count, Is.EqualTo(2));
            Assert.That(section.Find("chest", "a").json, Is.EqualTo("3"));
            Assert.That(section.Find("pickup", "a").json, Is.EqualTo("2"));
        }

        [Test]
        public void Slots_HaveTheirOwnFilesAndTheDefaultSlotKeepsTheOldLocation()
        {
            string defaultPath = InventoryV3Saves.PathFor(InventoryV3Saves.DefaultSlot);
            Assert.That(defaultPath, Is.EqualTo(Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", "inventory-v3-world.json")));
            Assert.That(InventoryV3Saves.PathFor("Slot 2"), Does.Contain(Path.Combine("Slots", "Slot 2")));
            Assert.That(InventoryV3Saves.PathFor("bad/name"), Does.Not.Contain("bad/name"));

            Directory.CreateDirectory(Path.GetDirectoryName(InventoryV3Saves.PathFor("two")));
            File.WriteAllText(InventoryV3Saves.PathFor("two"), "{}");
            Assert.That(InventoryV3Saves.Exists("two"), Is.True);
            Assert.That(InventoryV3Saves.List(), Is.EquivalentTo(new[] { "two" }));

            InventoryV3Saves.NewGame("two");
            Assert.That(InventoryV3Saves.Exists("two"), Is.False);
            Assert.That(InventoryV3Saves.ActiveSlot, Is.EqualTo("two"));
        }

        [Test]
        public void Settings_AreStoredOnceForTheDevice()
        {
            InventoryV3Settings.Save(new InventoryV3SettingsData { inputBindingOverrides = "{\"bindings\":[]}" });
            Assert.That(InventoryV3Settings.Load().inputBindingOverrides, Is.EqualTo("{\"bindings\":[]}"));
            Assert.That(File.Exists(Path.Combine(InventoryV3Saves.Root, "settings.json")), Is.True);
        }
    }
}
