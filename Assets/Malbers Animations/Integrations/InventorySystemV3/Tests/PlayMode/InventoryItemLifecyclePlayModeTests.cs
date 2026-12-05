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
    public sealed class LifecycleCountingAction : InventoryItemAction
    {
        public int Executed;
        public override void Execute(in InventoryItemActionContext context) => Executed++;
    }

    /// <summary>Items that leave the bag any way at all are unequipped properly, and every action phase runs when it should.</summary>
    public sealed class InventoryItemLifecyclePlayModeTests
    {
        private IDisposable storageScope;
        private readonly List<(InventoryItemDefinition item, InventoryItemActionPhase phase, List<InventoryItemAction> actions)> changedActions =
            new List<(InventoryItemDefinition, InventoryItemActionPhase, List<InventoryItemAction>)>();

        private InventoryV3Controller Inventory => InventoryV3Controller.Player;
        private InventoryLoadoutController Loadout => Inventory.GetComponent<InventoryLoadoutController>();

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
            foreach (var (item, phase, actions) in changedActions) item.EditorSetActions(phase, actions);
            changedActions.Clear();
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        [UnityTest]
        public IEnumerator EquippedItem_StoredInAChest_IsUnequippedWithItsActions()
        {
            int slot = FirstEquippableSlot();
            InventoryItemDefinition weapon = Inventory.Container.GetSlot(slot).Definition;
            string instance = Inventory.Container.GetSlot(slot).InstanceId;
            Inventory.SelectSlot(slot);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            LifecycleCountingAction unequip = Counter(weapon, InventoryItemActionPhase.Unequip);
            LifecycleCountingAction remove = Counter(weapon, InventoryItemActionPhase.Remove);
            var unequipped = new List<InventoryItemDefinition>();
            Loadout.OnItemUnequipped.AddListener(unequipped.Add);

            InventoryChest chest = UnityEngine.Object.FindObjectsByType<InventoryChest>().First();
            Assert.That(chest.Deposit(Inventory.Container, slot).Succeeded, Is.True);
            yield return null;

            Assert.That(Loadout.Equipment.IsInstanceEquipped(instance), Is.False);
            Assert.That(unequip.Executed, Is.EqualTo(1), "Its Unequip actions ran, so stat changes from equipping are undone.");
            Assert.That(remove.Executed, Is.EqualTo(1), "Storing it in a chest runs its Remove actions.");
            Assert.That(unequipped, Does.Contain(weapon));
            Loadout.OnItemUnequipped.RemoveListener(unequipped.Add);
        }

        [UnityTest]
        public IEnumerator Acquire_RunsForNewItemsButNotWhenASaveLoads()
        {
            InventoryItemDefinition ore = Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            LifecycleCountingAction acquire = Counter(ore, InventoryItemActionPhase.Acquire);
            LifecycleCountingAction buy = Counter(ore, InventoryItemActionPhase.Buy);

            using (InventoryChangeReasons.Begin(InventoryChangeReason.Purchase)) Inventory.AddItem(ore, 2);
            Assert.That(acquire.Executed, Is.EqualTo(1));
            Assert.That(buy.Executed, Is.EqualTo(1));

            InventoryPersistenceCoordinator coordinator = Inventory.GetComponent<InventoryPersistenceCoordinator>();
            Assert.That(coordinator.Save().Succeeded, Is.True);
            Inventory.Container.Remove(ore, 2);
            Assert.That(coordinator.Load().Succeeded, Is.True);
            yield return null;
            Assert.That(acquire.Executed, Is.EqualTo(1), "Loading a save is not acquiring anything.");
        }

        [UnityTest]
        public IEnumerator SwapHands_RunsUnequipAndEquipForBothHands()
        {
            int first = FirstEquippableSlot(InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition weapon = Inventory.Container.GetSlot(first).Definition;
            Inventory.AddItem(weapon, 1);
            int second = Enumerable.Range(0, Inventory.Container.Capacity)
                .Last(index => Inventory.Container.GetSlot(index).Definition == weapon);
            Inventory.SelectSlot(first);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            Inventory.SelectSlot(second);
            Assert.That(Loadout.TryEquipSelectedToOffHand(), Is.True);
            yield return null;
            LifecycleCountingAction unequip = Counter(weapon, InventoryItemActionPhase.Unequip);
            LifecycleCountingAction equip = Counter(weapon, InventoryItemActionPhase.Equip);

            Assert.That(Loadout.SwapHands().Succeeded, Is.True);
            Assert.That(unequip.Executed, Is.EqualTo(2));
            Assert.That(equip.Executed, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator BagChanges_ReportWhyItemsCameAndWent()
        {
            InventoryItemDefinition ore = Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            var changes = new List<InventoryItemChange>();
            Inventory.ItemsChanged += changes.Add;

            InventoryChest chest = UnityEngine.Object.FindObjectsByType<InventoryChest>().First();
            chest.Container.Add(ore, 3);
            int chestSlot = Enumerable.Range(0, chest.Container.Capacity).First(index => chest.Container.GetSlot(index).Definition == ore);
            Assert.That(chest.Withdraw(Inventory.Container, chestSlot).Succeeded, Is.True);
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Sell)) Inventory.Container.Remove(ore, 1);
            yield return null;
            Inventory.ItemsChanged -= changes.Add;

            Assert.That(changes.Any(change => change.Item == ore && change.Quantity > 0 && change.Reason == InventoryChangeReason.ChestWithdraw), Is.True);
            Assert.That(changes.Any(change => change.Item == ore && change.Quantity == -1 && change.Reason == InventoryChangeReason.Sell), Is.True);
        }

        [UnityTest]
        public IEnumerator TwoHandedWeapons_PutAwayTheOtherHandAndSaySo()
        {
            int first = FirstEquippableSlot(InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition weapon = Inventory.Container.GetSlot(first).Definition;
            Inventory.AddItem(weapon, 1);
            int second = Enumerable.Range(0, Inventory.Container.Capacity).Last(index => Inventory.Container.GetSlot(index).Definition == weapon);
            Inventory.SelectSlot(second);
            Assert.That(Loadout.TryEquipSelectedToOffHand(), Is.True, "Start with something in the off hand.");
            string offHand = Loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            LifecycleCountingAction unequip = Counter(weapon, InventoryItemActionPhase.Unequip);

            weapon.EditorSetTwoHanded(true);
            try
            {
                var titles = new List<string>();
                InventoryNotificationManager.Instance.NotificationPublished += entry => titles.Add(entry.Title);
                Inventory.SelectSlot(first);
                Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
                Assert.That(Loadout.Equipment.GetEquipped(offHand), Is.Null, "The off hand was put away for the two-handed weapon.");
                Assert.That(unequip.Executed, Is.GreaterThanOrEqualTo(1));
                Assert.That(titles.Any(title => title.Contains("put away")), Is.True, "The player is told why.");
                Inventory.SelectSlot(second);
                Assert.That(Loadout.CanEquipSelectedToOffHand(), Is.False, "A two-handed weapon never goes in the off hand.");
            }
            finally
            {
                weapon.EditorSetTwoHanded(false);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SwapHandsCommand_WorksInGameplayButNotInMenusOrWhileBusy()
        {
            int first = FirstEquippableSlot(InventoryEquipmentSlot.MainHand);
            InventoryItemDefinition weapon = Inventory.Container.GetSlot(first).Definition;
            Inventory.AddItem(weapon, 1);
            int second = Enumerable.Range(0, Inventory.Container.Capacity).Last(index => Inventory.Container.GetSlot(index).Definition == weapon);
            string firstInstance = Inventory.Container.GetSlot(first).InstanceId;
            Inventory.SelectSlot(first);
            Assert.That(Loadout.TryEquipSelectedItem(), Is.True);
            Inventory.SelectSlot(second);
            Assert.That(Loadout.TryEquipSelectedToOffHand(), Is.True);
            string main = Loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            Inventory.GetComponent<InventoryWindowController>().CloseEverything();
            yield return null;

            var busy = new BusyHands { Busy = true };
            InventoryHands.Register(busy);
            try
            {
                SendCommand(InventoryInputCommand.SwapHands);
                Assert.That(Loadout.Equipment.GetEquippedInstanceId(main), Is.EqualTo(firstInstance), "No swap while the hands are busy.");
                busy.Busy = false;
                // The weapons just equipped are still being drawn; the hands are free once that finishes.
                float waitUntil = Time.realtimeSinceStartup + 5f;
                while (InventoryHands.Busy && Time.realtimeSinceStartup < waitUntil) yield return null;
                SendCommand(InventoryInputCommand.SwapHands);
                InventoryUIStateCoordinator state = Inventory.GetComponent<InventoryUIStateCoordinator>();
                Assert.That(Loadout.Equipment.GetEquippedInstanceId(main), Is.Not.EqualTo(firstInstance),
                    $"Swapped during gameplay (hands busy: {InventoryHands.Busy}, screen: {(state != null ? state.CurrentState.ToString() : "none")}).");

                Inventory.GetComponent<InventoryWindowController>().Open();
                yield return null;
                string before = Loadout.Equipment.GetEquippedInstanceId(main);
                SendCommand(InventoryInputCommand.SwapHands);
                Assert.That(Loadout.Equipment.GetEquippedInstanceId(main), Is.EqualTo(before), "Not while the inventory is open.");
            }
            finally
            {
                InventoryHands.Unregister(busy);
            }
        }

        [UnityTest]
        public IEnumerator DragPageFlip_TurnsThePageItPoints()
        {
            var host = new GameObject("Page flip");
            try
            {
                InventoryDragPageFlip forward = host.AddComponent<InventoryDragPageFlip>();
                forward.Configure(Inventory, 1);
                int pages = Inventory.PageCount;
                int before = Inventory.PageIndex;
                Assert.That(forward.Flip(), Is.EqualTo(before < pages - 1), "Turns forward when there is a next page.");
                forward.Configure(Inventory, -1);
                int now = Inventory.PageIndex;
                Assert.That(forward.Flip(), Is.EqualTo(now > 0), "Turns back when there is a previous page.");
            }
            finally
            {
                UnityEngine.Object.Destroy(host);
            }
            yield return null;
        }

        private sealed class BusyHands : IInventoryHandsBusy
        {
            public bool Busy;
            public bool HandsBusy => Busy;
        }

        private void SendCommand(InventoryInputCommand command) =>
            typeof(InventoryLoadoutController).GetMethod("HandleGameplayCommand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(Loadout, new object[] { command });

        private int FirstEquippableSlot(InventoryEquipmentSlot? slotType = null) =>
            Enumerable.Range(0, Inventory.Container.Capacity).First(index =>
            {
                InventoryItemDefinition item = Inventory.Container.GetSlot(index).Definition;
                return item != null && item.IsEquippable && !item.Stackable && (slotType == null || item.EquipmentSlot == slotType);
            });

        private LifecycleCountingAction Counter(InventoryItemDefinition item, InventoryItemActionPhase phase)
        {
            changedActions.Add((item, phase, item.GetActions(phase).ToList()));
            LifecycleCountingAction counter = ScriptableObject.CreateInstance<LifecycleCountingAction>();
            item.EditorSetActions(phase, item.GetActions(phase).Concat(new[] { counter }));
            return counter;
        }
    }
}
