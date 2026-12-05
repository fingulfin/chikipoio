using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Changing scene keeps the player's things and each scene's own state: the demo field and the demo dungeon share one
    /// save slot, like two levels of a game.
    /// </summary>
    public sealed class InventorySceneChangePlayModeTests
    {
        private const string Field = "InventoryV3Demo";
        private const string Dungeon = "InventoryV3Demo_Dungeon";
        private const string FieldChest = "inventory-v3-demo-general";
        private const string DungeonChest = "inventory-v3-dungeon-stash";

        private IDisposable storageScope;

        [UnitySetUp]
        public IEnumerator LoadField()
        {
            string root = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            storageScope = InventoryStorageEnvironment.PushScope(root);
            InventoryV3Saves.SetSlot(InventoryV3Saves.DefaultSlot);
            yield return Go(Field, useSession: false);
        }

        [UnityTearDown]
        public IEnumerator Dispose()
        {
            yield return LeaveEmptyScene();
            storageScope?.Dispose();
            storageScope = null;
        }

        /// <summary>Leaves a single empty scene, so the next fixture starts clean.</summary>
        internal static IEnumerator LeaveEmptyScene()
        {
            Scene empty = SceneManager.CreateScene("Inventory V3 Test Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }


        [UnityTest]
        public IEnumerator PlayerState_TravelsToTheNextSceneEvenRightAfterAChange()
        {
            InventoryV3Controller inventory = InventoryV3Controller.Player;
            InventoryItemDefinition ore = inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            InventoryCurrencyAccount wallet = InventoryCurrencyAccount.Player;
            string gold = wallet.Currencies.First(value => value.DisplayName == "Gold").CurrencyId;

            // Equip something unique, so equipment has to travel too.
            int weaponSlot = Enumerable.Range(0, inventory.Container.Capacity)
                .First(index => inventory.Container.GetSlot(index).Definition?.IsEquippable == true);
            string weaponInstance = inventory.Container.GetSlot(weaponSlot).InstanceId;
            inventory.SelectSlot(weaponSlot);
            Assert.That(inventory.GetComponent<InventoryLoadoutController>().TryEquipSelectedItem(), Is.True);

            inventory.Container.Add(ore, 3);
            wallet.Ledger.Add(gold, 777, "test");
            int oreCount = inventory.Container.GetTotalQuantity(ore.ItemId);
            long goldCount = wallet.Ledger.GetBalance(gold);

            // Straight away, inside the autosave delay, and without the session helper: the scene unload must still save.
            yield return Go(Dungeon, useSession: false);

            InventoryPersistenceCoordinator coordinator = Coordinator();
            Assert.That(coordinator.LastResult.Succeeded, Is.True, "The field's chests are not in the dungeon, and that must not block loading: " + coordinator.LastResult.Message);
            inventory = InventoryV3Controller.Player;
            Assert.That(inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(oreCount));
            Assert.That(InventoryCurrencyAccount.Player.Ledger.GetBalance(gold), Is.EqualTo(goldCount));
            Assert.That(inventory.GetComponent<InventoryLoadoutController>().Equipment.IsInstanceEquipped(weaponInstance), Is.True);
        }

        [UnityTest]
        public IEnumerator EachScenesChest_KeepsItsOwnContentsOverARoundTrip()
        {
            InventoryItemDefinition ore = InventoryV3Controller.Player.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            int fieldBefore = Chest(FieldChest).Container.GetTotalQuantity(ore.ItemId);
            Chest(FieldChest).Container.Add(ore, 5);

            yield return Go(Dungeon);
            int stashBefore = Chest(DungeonChest).Container.GetTotalQuantity(ore.ItemId);
            Chest(DungeonChest).Container.Add(ore, 2);

            yield return Go(Field);
            Assert.That(Chest(FieldChest).Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(fieldBefore + 5));

            yield return Go(Dungeon);
            Assert.That(Chest(DungeonChest).Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(stashBefore + 2));
        }

        [UnityTest]
        public IEnumerator CollectedPickups_DoNotComeBack()
        {
            InventoryWorldItem pickup = UnityEngine.Object.FindObjectsByType<InventoryWorldItem>().First(item => !item.IsDropped);
            string id = pickup.PersistentId;
            InventoryCurrencyPickup coins = UnityEngine.Object.FindObjectsByType<InventoryCurrencyPickup>().First();
            string coinsId = coins.PersistentId;
            Assert.That(pickup.PickUp().Succeeded, Is.True);
            Assert.That(coins.Collect(), Is.True);

            yield return Go(Dungeon);
            yield return Go(Field);

            Assert.That(UnityEngine.Object.FindObjectsByType<InventoryWorldItem>().Any(item => item.PersistentId == id), Is.False,
                "A collected pickup stays collected.");
            Assert.That(UnityEngine.Object.FindObjectsByType<InventoryCurrencyPickup>().Any(item => item.PersistentId == coinsId), Is.False,
                "Collected coins stay collected.");
        }

        [UnityTest]
        public IEnumerator DroppedItems_StayWhereTheyWereDropped()
        {
            InventoryV3Controller inventory = InventoryV3Controller.Player;
            InventoryItemDefinition ore = inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            InventoryWorldDropService drops = inventory.GetComponent<InventoryWorldDropService>();
            InventoryWorldItem dropped = drops.SpawnAt(ore, 4, 0, null, new Vector3(3f, 0.5f, 3f), Quaternion.identity, Vector3.up);
            string id = dropped.PersistentId;
            yield return null;
            Assert.That(Coordinator().Save().Succeeded, Is.True);
            Assert.That(Coordinator().Document.scenes.Any(section => section.records.Any(record => record.id == id)), Is.True, "The drop is in the save.");

            yield return Go(Dungeon);
            Assert.That(UnityEngine.Object.FindObjectsByType<InventoryWorldItem>().Any(item => item.PersistentId == id), Is.False,
                "It belongs to the field, not the dungeon.");
            yield return Go(Field);

            InventoryWorldItem back = UnityEngine.Object.FindObjectsByType<InventoryWorldItem>().SingleOrDefault(item => item.PersistentId == id);
            Assert.That(back, Is.Not.Null, "The dropped ore is still in the field.");
            Assert.That(back.Quantity, Is.EqualTo(4));
            Assert.That(back.Item, Is.SameAs(ore));
        }

        [UnityTest]
        public IEnumerator AdditiveLevel_SavesAndRestoresItsObjectsAsItLoadsAndUnloads()
        {
            InventoryItemDefinition ore = InventoryV3Controller.Player.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            Scene level = SceneManager.CreateScene("Additive Test Level");
            InventoryChest chest = CreateChest(level, "additive-chest");
            yield return null;
            chest.Container.Add(ore, 6);

            Assert.That(level.IsValid() && level.isLoaded, Is.True, $"The level is loaded (valid {level.IsValid()}, loaded {level.isLoaded}, scenes {SceneManager.sceneCount}).");
            yield return SceneManager.UnloadSceneAsync(level);
            yield return null;

            level = SceneManager.CreateScene("Additive Test Level");
            chest = CreateChest(level, "additive-chest");
            yield return null;
            yield return null;
            Assert.That(chest.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(6), "The level's chest got its contents back when it loaded again.");
            yield return SceneManager.UnloadSceneAsync(level);
        }

        [UnityTest]
        public IEnumerator SaveSlots_AreIndependentAndSwitchingKeepsTheGameInProgress()
        {
            InventoryV3Controller inventory = InventoryV3Controller.Player;
            InventoryItemDefinition ore = inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            inventory.Container.Add(ore, 9);
            int defaultCount = inventory.Container.GetTotalQuantity(ore.ItemId);
            Assert.That(Coordinator().Save().Succeeded, Is.True);

            InventoryV3Saves.NewGame("second");
            yield return Go(Field);
            int fresh = InventoryV3Controller.Player.Container.GetTotalQuantity(ore.ItemId);
            Assert.That(fresh, Is.Not.EqualTo(defaultCount), "A new slot starts from the scene's starting items.");

            InventoryV3Saves.SetSlot(InventoryV3Saves.DefaultSlot);
            yield return Go(Field);
            Assert.That(InventoryV3Controller.Player.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(defaultCount));
            Assert.That(InventoryV3Saves.List(), Does.Contain("second").And.Contain(InventoryV3Saves.DefaultSlot));
            InventoryV3Saves.Delete("second");
        }

        private static IEnumerator Go(string scene, bool useSession = true)
        {
            if (useSession) InventoryV3Session.LoadScene(scene);
            else SceneManager.LoadScene(scene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene), "The scene change finished.");
            Assert.That(UnityEngine.Object.FindObjectsByType<InventoryPersistenceCoordinator>().Length, Is.EqualTo(1));
        }

        private static InventoryPersistenceCoordinator Coordinator() =>
            UnityEngine.Object.FindObjectsByType<InventoryPersistenceCoordinator>().Single();

        private static InventoryChest Chest(string id) =>
            UnityEngine.Object.FindObjectsByType<InventoryChest>().Single(chest => chest.PersistentId == id);

        private static InventoryChest CreateChest(Scene scene, string id)
        {
            var host = new GameObject("Additive Chest");
            host.SetActive(false);
            SceneManager.MoveGameObjectToScene(host, scene);
            InventoryChest chest = host.AddComponent<InventoryChest>();
            chest.EditorSetPersistentId(id);
            host.SetActive(true);
            return chest;
        }
    }
}
