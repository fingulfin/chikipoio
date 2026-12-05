using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Quest rewards, turn-ins and item-collected reporting work with no extra wiring and can't be farmed.</summary>
    public sealed class InventoryQuestIntegrationPlayModeTests
    {
        private IDisposable storageScope;
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        private InventoryV3Controller Inventory => InventoryV3Controller.Player;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            string root = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            storageScope = InventoryStorageEnvironment.PushScope(root);
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            foreach (UnityEngine.Object value in created) if (value != null) UnityEngine.Object.Destroy(value);
            created.Clear();
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        [UnityTest]
        public IEnumerator RewardService_ItemRewardsNeedNoWiringOrWallet()
        {
            var host = new GameObject("Unwired reward service");
            created.Add(host);
            InventoryQuestRewardService service = host.AddComponent<InventoryQuestRewardService>();
            InventoryItemDefinition ore = Ore();
            int before = Inventory.Container.GetTotalQuantity(ore.ItemId);

            InventoryOperationResult granted = service.GrantAtomic(new[] { new InventoryQuestItemReward(ore, 3) }, null);
            Assert.That(granted.Succeeded, Is.True, granted.Message);
            Assert.That(Inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(before + 3), "Falls back to the player's inventory.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Delivery_TakesEverythingOrNothing()
        {
            InventoryQuestRewardService service = InventoryQuestRewardService.Resolve();
            Assert.That(service, Is.Not.Null, "A service is found or added to the player.");
            InventoryItemDefinition ore = Ore();
            Inventory.AddItem(ore, 4);
            int owned = Inventory.Container.GetTotalQuantity(ore.ItemId);

            InventoryOperationResult tooMany = service.TakeAtomic(new[] { new InventoryQuestItemReward(ore, owned + 1) }, null);
            Assert.That(tooMany.Succeeded, Is.False);
            StringAssert.Contains("you have", tooMany.Message, "Says what is missing.");
            Assert.That(Inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(owned), "Nothing was taken.");

            var removed = new List<InventoryItemChange>();
            Inventory.ItemsChanged += removed.Add;
            InventoryOperationResult taken = service.TakeAtomic(new[] { new InventoryQuestItemReward(ore, 2) }, null);
            Inventory.ItemsChanged -= removed.Add;
            Assert.That(taken.Succeeded, Is.True, taken.Message);
            Assert.That(Inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(owned - 2));
            Assert.That(removed.Any(change => change.Item == ore && change.Quantity < 0 && change.Reason == InventoryChangeReason.QuestRemoval), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Adapter_CountsPickupsButNotChestWithdrawals()
        {
            InventoryQuestForgeAdapter adapter = UnityEngine.Object.FindAnyObjectByType<InventoryQuestForgeAdapter>();
            Assert.That(adapter, Is.Not.Null, "The demo has a QuestForge adapter.");
            var collected = new List<string>();
            var collectedEvent = (InventoryStringEvent)typeof(InventoryQuestForgeAdapter)
                .GetField("onItemCollected", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(adapter);
            collectedEvent.AddListener(collected.Add);
            try
            {
                InventoryItemDefinition ore = Ore();
                InventoryChest chest = UnityEngine.Object.FindObjectsByType<InventoryChest>().First();
                chest.Container.Add(ore, 2);
                int chestSlot = Enumerable.Range(0, chest.Container.Capacity).First(index => chest.Container.GetSlot(index).Definition == ore);
                Assert.That(chest.Withdraw(Inventory.Container, chestSlot).Succeeded, Is.True);
                yield return null;
                Assert.That(collected, Is.Empty, "Taking something back out of a chest is not collecting it.");

                using (InventoryChangeReasons.Begin(InventoryChangeReason.WorldPickup)) Inventory.AddItem(ore, 1);
                yield return null;
                Assert.That(collected, Does.Contain(ore.ItemId), "Picking it up in the world is.");
            }
            finally
            {
                collectedEvent.RemoveListener(collected.Add);
            }
        }

        private InventoryItemDefinition Ore() => Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
    }
}
