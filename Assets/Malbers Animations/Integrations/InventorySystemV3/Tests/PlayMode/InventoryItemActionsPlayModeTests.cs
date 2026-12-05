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
    public sealed class RefusingTestAction : InventoryItemAction
    {
        public string Reason = "Not today";
        public int Executed;
        public override bool CanExecute(in InventoryItemActionContext context, out string reason) { reason = Reason; return false; }
        public override void Execute(in InventoryItemActionContext context) => Executed++;
    }

    /// <summary>
    /// The item actions plan (ITEM_ACTIONS_PLAN.md) in the demo scene: nothing is lost on a refused use, the hotbar says why,
    /// and each new action does what its card says with nothing wired.
    /// </summary>
    public sealed class InventoryItemActionsPlayModeTests
    {
        private IDisposable storageScope;
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        private static InventoryV3Controller Inventory => InventoryV3Controller.Player;
        private static InventoryCurrencyAccount Wallet => InventoryCurrencyAccount.Player;
        private static InventoryCurrencyDefinition Gold => Wallet.Currencies.First(currency => currency.DisplayName == "Gold");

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
            InventoryRandomAction.Roll = () => UnityEngine.Random.value;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            InventoryRandomAction.Roll = () => UnityEngine.Random.value;
            foreach (UnityEngine.Object value in created) if (value != null) UnityEngine.Object.Destroy(value);
            created.Clear();
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        [UnityTest]
        public IEnumerator ARefusedUse_KeepsTheItem_AndOnlyTheHotbarPathNotifies()
        {
            var refuse = Track(ScriptableObject.CreateInstance<RefusingTestAction>());
            InventoryItemDefinition crate = Item("Test Crate", refuse);
            Inventory.AddItem(crate, 2);
            InventoryNotificationManager.Instance.ClearAll();
            int notices = Notices().Count;

            InventoryItemUseResult bag = Inventory.UseItem(crate.ItemId, InventoryUseSource.Bag);
            Assert.That(bag.Status, Is.EqualTo(InventoryItemUseStatus.Refused));
            Assert.That(Notices().Count, Is.EqualTo(notices), "The bag shows the reason on its Unavailable line.");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Crate"));
            InventoryItemUseResult hotbar = Inventory.UseItem(crate.ItemId, InventoryUseSource.Hotbar);
            yield return null;
            Assert.That(hotbar.Status, Is.EqualTo(InventoryItemUseStatus.Refused));
            Assert.That(hotbar.Reason, Is.EqualTo("Not today"));
            Assert.That(Inventory.Container.GetTotalQuantity(crate.ItemId), Is.EqualTo(2), "Nothing was used up.");
            Assert.That(refuse.Executed, Is.Zero);
            InventoryNotificationEntry notice = Notices().Last();
            Assert.That(notice.Title, Does.Contain("Can't use Test Crate"));
            Assert.That(notice.Body, Does.Contain("Not today").And.Contain("Nothing was used up"));
            Assert.That(notice.Kind, Is.EqualTo(InventoryNotificationKind.Warning));
        }

        [UnityTest]
        public IEnumerator Currency_GivesAndTakes_AndTakingNeverOverdraws()
        {
            var give = Track(ScriptableObject.CreateInstance<InventoryCurrencyAction>());
            give.EditorSet(Gold, InventoryCurrencyAction.Operation.Give, 25);
            InventoryItemDefinition pouch = Item("Test Pouch", give);
            Inventory.AddItem(pouch, 1);
            long before = Wallet.Ledger.GetBalance(Gold.CurrencyId);
            InventoryNotificationManager.Instance.ClearAll();

            Assert.That(Inventory.UseItem(pouch.ItemId, InventoryUseSource.Hotbar).Used, Is.True);
            yield return null;
            Assert.That(Wallet.Ledger.GetBalance(Gold.CurrencyId), Is.EqualTo(before + 25));
            Assert.That(Inventory.Container.GetTotalQuantity(pouch.ItemId), Is.Zero);
            Assert.That(Notices().Last().Title, Is.EqualTo("Test Pouch"));
            Assert.That(Notices().Last().Body, Does.Contain("+25 Gold"));

            var take = Track(ScriptableObject.CreateInstance<InventoryCurrencyAction>());
            take.EditorSet(Gold, InventoryCurrencyAction.Operation.Take, before + 1000);
            InventoryItemDefinition toll = Item("Test Toll", take);
            Inventory.AddItem(toll, 1);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Toll"));
            InventoryItemUseResult refused = Inventory.UseItem(toll.ItemId, InventoryUseSource.Hotbar);
            Assert.That(refused.Reason, Does.StartWith("Not enough Gold"));
            Assert.That(Wallet.Ledger.GetBalance(Gold.CurrencyId), Is.EqualTo(before + 25));
            Assert.That(Inventory.Container.GetTotalQuantity(toll.ItemId), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator GiveItems_FixedRowsMustFit_ThenArriveWithASummary()
        {
            InventoryItemDefinition ore = Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            InventoryItemDefinition blade = Inventory.Catalog.Items.First(item => !item.Stackable && item.IsEquippable);
            var tooMuch = Track(ScriptableObject.CreateInstance<InventoryGiveItemsAction>());
            tooMuch.EditorSet(new[] { new InventorySeedEntry(blade, Inventory.Container.Capacity + 5) });
            InventoryItemDefinition hoard = Item("Test Hoard", tooMuch);
            Inventory.AddItem(hoard, 1);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Hoard"));
            InventoryItemUseResult refused = Inventory.UseItem(hoard.ItemId, InventoryUseSource.Hotbar);
            Assert.That(refused.Reason, Does.StartWith("Not enough room: needs"));
            Assert.That(Inventory.Container.GetTotalQuantity(hoard.ItemId), Is.EqualTo(1), "The crate stays.");

            var give = Track(ScriptableObject.CreateInstance<InventoryGiveItemsAction>());
            give.EditorSet(new[] { new InventorySeedEntry(ore, 3) });
            InventoryItemDefinition crate = Item("Test Supply Crate", give);
            Inventory.AddItem(crate, 1);
            int oreBefore = Inventory.Container.GetTotalQuantity(ore.ItemId);
            InventoryNotificationManager.Instance.ClearAll();
            Assert.That(Inventory.UseItem(crate.ItemId, InventoryUseSource.Bag).Used, Is.True);
            yield return null;
            Assert.That(Inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(oreBefore + 3));
            Assert.That(Notices().Last().Body, Does.Contain("+3 Iron Ore"));
        }

        [UnityTest]
        public IEnumerator TurnInto_TheLastPotionBecomesTheBottleInItsOwnSlot()
        {
            InventoryItemDefinition bottle = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            bottle.EditorSetData("test.empty-bottle", "Empty Bottle", string.Empty, null, InventoryItemCategory.Resource, InventoryItemRarity.Common,
                true, 20, 0.1f, false, true, string.Empty);
            var turn = Track(ScriptableObject.CreateInstance<InventoryTurnIntoAction>());
            turn.EditorSet(bottle);
            InventoryItemDefinition potion = Item("Test Potion", turn);

            Inventory.AddItem(potion, 2);
            Assert.That(Inventory.UseItem(potion.ItemId, InventoryUseSource.Bag).Used, Is.True);
            Assert.That(Inventory.Container.GetTotalQuantity(potion.ItemId), Is.EqualTo(1), "One potion used, one left.");
            Assert.That(Inventory.Container.GetTotalQuantity(bottle.ItemId), Is.EqualTo(1));

            int slot = Inventory.Container.FindFirst(potion.ItemId);
            InventoryNotificationManager.Instance.ClearAll();
            Assert.That(Inventory.UseItem(potion.ItemId, InventoryUseSource.Bag).Used, Is.True);
            yield return null;
            Assert.That(Inventory.Container.GetTotalQuantity(potion.ItemId), Is.Zero);
            Assert.That(Inventory.Container.GetSlot(slot).Definition, Is.EqualTo(bottle), "The last potion became a bottle in its own slot.");
            Assert.That(Inventory.Container.GetTotalQuantity(bottle.ItemId), Is.EqualTo(2), "It isn't used up twice.");
            Assert.That(Notices().Last().Body, Does.Contain("Test Potion → Empty Bottle"));
        }

        [UnityTest]
        public IEnumerator Random_ChecksEveryOutcomeBeforeRolling()
        {
            var give = Track(ScriptableObject.CreateInstance<InventoryCurrencyAction>());
            give.EditorSet(Gold, InventoryCurrencyAction.Operation.Give, 5);
            var impossible = Track(ScriptableObject.CreateInstance<InventoryCurrencyAction>());
            impossible.EditorSet(Gold, InventoryCurrencyAction.Operation.Take, 999999999);
            var mystery = Track(ScriptableObject.CreateInstance<InventoryRandomAction>());
            mystery.EditorSetPickOne(new[] { ((InventoryItemAction)give, 9f), ((InventoryItemAction)impossible, 1f) });
            InventoryItemDefinition box = Item("Test Mystery", mystery);
            Inventory.AddItem(box, 1);
            InventoryRandomAction.Roll = () => 0f; // would pick the gift

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Mystery"));
            Assert.That(Inventory.UseItem(box.ItemId, InventoryUseSource.Hotbar).Status, Is.EqualTo(InventoryItemUseStatus.Refused),
                "One possible outcome can't happen, so the box is never opened on a roll that might fail.");

            var chance = Track(ScriptableObject.CreateInstance<InventoryRandomAction>());
            chance.EditorSetChance(30f, new InventoryItemAction[] { give });
            InventoryItemDefinition lucky = Item("Test Lucky", chance);
            Inventory.AddItem(lucky, 2);
            long balance = Wallet.Ledger.GetBalance(Gold.CurrencyId);
            InventoryRandomAction.Roll = () => 0.5f; // 50 ≥ 30: misses
            Assert.That(Inventory.UseItem(lucky.ItemId, InventoryUseSource.Bag).Used, Is.True);
            Assert.That(Wallet.Ledger.GetBalance(Gold.CurrencyId), Is.EqualTo(balance));
            InventoryRandomAction.Roll = () => 0.1f; // hits
            Assert.That(Inventory.UseItem(lucky.ItemId, InventoryUseSource.Bag).Used, Is.True);
            Assert.That(Wallet.Ledger.GetBalance(Gold.CurrencyId), Is.EqualTo(balance + 5));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ItemUsedListener_ReactsOnlyInRange()
        {
            InventoryItemDefinition key = Item("Test Key", Array.Empty<InventoryItemAction>());
            Inventory.AddItem(key, 3);
            Transform player = InventoryLootRuntime.PlayerTransform;
            var door = Track(new GameObject("Test Door"));
            door.transform.position = player.position + Vector3.forward;
            InventoryItemUsedListener listener = door.AddComponent<InventoryItemUsedListener>();
            listener.EditorConfigure(key, 3f);
            int opened = 0;
            listener.OnUsed.AddListener(() => opened++);

            Assert.That(Inventory.UseItem(key.ItemId, InventoryUseSource.Bag).Used, Is.True);
            Assert.That(opened, Is.EqualTo(1), "Used next to the door, so it opens.");
            door.transform.position = player.position + Vector3.forward * 50f;
            Assert.That(Inventory.UseItem(key.ItemId, InventoryUseSource.Hotbar).Used, Is.True);
            Assert.That(opened, Is.EqualTo(1), "Too far away.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Teleport_MovesThePlayer_AndIsRefusedWhenThePointIsMissing()
        {
            Transform player = InventoryLootRuntime.PlayerTransform;
            var home = Track(new GameObject("Test Home"));
            home.transform.position = player.position + new Vector3(6f, 0f, 0f);
            InventoryTeleportPoint point = home.AddComponent<InventoryTeleportPoint>();
            point.EditorConfigure("test.home", "Home");
            var teleport = Track(ScriptableObject.CreateInstance<InventoryTeleportAction>());
            teleport.EditorSet("test.home", "Home");
            InventoryItemDefinition stone = Item("Test Recall Stone", teleport);
            Inventory.AddItem(stone, 3);

            Assert.That(Inventory.UseItem(stone.ItemId, InventoryUseSource.Bag).Used, Is.True);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.That(Vector3.Distance(player.position, home.transform.position), Is.LessThan(1f), "The player arrived at Home.");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Recall Stone"));
            Assert.That(Inventory.UseItem(stone.ItemId, InventoryUseSource.Hotbar).Status, Is.EqualTo(InventoryItemUseStatus.Refused),
                "Straight after arriving, a second teleport is refused with a reason instead of silently failing.");
            for (int i = 0; i < InventoryTeleport.CooldownFrames + 2; i++) yield return null;

            UnityEngine.Object.Destroy(home);
            yield return null;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Cannot use Test Recall Stone"));
            InventoryItemUseResult nowhere = Inventory.UseItem(stone.ItemId, InventoryUseSource.Hotbar);
            Assert.That(nowhere.Reason, Does.StartWith("Nowhere to go from here"));
            Assert.That(Inventory.Container.GetTotalQuantity(stone.ItemId), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Spawn_PlacesThePrefabInFrontOfThePlayer()
        {
            var prefab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            prefab.name = "Test Campfire";
            prefab.SetActive(false);
            var spawn = Track(ScriptableObject.CreateInstance<InventorySpawnPrefabAction>());
            spawn.EditorSet(prefab, 2f, false);
            InventoryItemDefinition kit = Item("Test Campfire Kit", spawn);
            Inventory.AddItem(kit, 1);
            Transform player = InventoryLootRuntime.PlayerTransform;

            Assert.That(Inventory.UseItem(kit.ItemId, InventoryUseSource.Bag).Used, Is.True);
            yield return null;
            GameObject placed = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Select(value => value.gameObject).First(value => value.name.StartsWith("Test Campfire(Clone)"));
            created.Add(placed);
            Vector3 flat = Vector3.ProjectOnPlane(placed.transform.position - player.position, Vector3.up);
            Assert.That(flat.magnitude, Is.EqualTo(2f).Within(0.05f));
            Assert.That(Vector3.Dot(flat.normalized, Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator EnchantScroll_ChoosesAnItem_ConfirmsOrCancels_AndOnlyThenUsesTheScroll()
        {
            InventoryModificationCatalog catalog = InventoryLootRuntime.ModificationCatalog;
            InventoryItemDefinition weapon = Inventory.Catalog.Items.First(item => item.CanEnchant && !item.Stackable &&
                catalog.Enchantments.Any(value => value != null && value.Accepts(item)));
            InventoryEnchantmentDefinition frost = catalog.Enchantments.First(value => value != null && value.Accepts(weapon));
            var upgrade = Track(ScriptableObject.CreateInstance<InventoryUpgradeItemAction>());
            upgrade.EditorSet(InventoryUpgradeItemAction.Mode.Enchant, frost);
            InventoryItemDefinition scroll = Item("Test Scroll", upgrade);
            Inventory.AddItem(scroll, 2);
            Inventory.Container.Add(weapon, 1);
            InventoryWindowController window = Inventory.GetComponent<InventoryWindowController>();
            window.Close();
            yield return null;

            // From the hotbar: the bag opens straight into pick mode, and nothing is used yet.
            Assert.That(Inventory.UseItem(scroll.ItemId, InventoryUseSource.Hotbar).Status, Is.EqualTo(InventoryItemUseStatus.ChoosingTarget));
            yield return null;
            Assert.That(window.IsOpen, Is.True);
            Assert.That(Inventory.ActivePick, Is.Not.Null);
            Assert.That(Inventory.IsValidTarget(Inventory.ActivePick, Inventory.SelectedIndex, out _), Is.True, "It starts on an item that can take it.");
            int ore = Inventory.Container.FindFirst(Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore").ItemId);
            if (ore >= 0) Assert.That(Inventory.IsValidTarget(Inventory.ActivePick, ore, out _), Is.False, "A stack of ore can't be enchanted.");
            Assert.That(Inventory.Container.GetTotalQuantity(scroll.ItemId), Is.EqualTo(2));

            // Back cancels: the scroll is kept and, opened from the hotbar, the window closes again.
            Inventory.CancelPick();
            yield return null;
            Assert.That(Inventory.ActivePick, Is.Null);
            Assert.That(window.IsOpen, Is.False);
            Assert.That(Inventory.Container.GetTotalQuantity(scroll.ItemId), Is.EqualTo(2));

            // From the bag: confirm on the chosen weapon.
            window.Open();
            yield return null;
            Assert.That(Inventory.UseItem(scroll.ItemId, InventoryUseSource.Bag).Status, Is.EqualTo(InventoryItemUseStatus.ChoosingTarget));
            int target = Inventory.Container.FindFirst(weapon.ItemId);
            Inventory.SelectSlot(target);
            string instance = Inventory.Container.GetSlot(target).InstanceId;
            InventoryNotificationManager.Instance.ClearAll();
            if (!string.IsNullOrEmpty(Inventory.TargetConfirmation(Inventory.ActivePick, target)))
                Assert.That(Inventory.ConfirmPick().Status, Is.EqualTo(InventoryItemUseStatus.ChoosingTarget), "Replacing asks first.");
            Assert.That(Inventory.ConfirmPick().Used, Is.True);
            yield return null;
            Assert.That(Inventory.ActivePick, Is.Null);
            Assert.That(window.IsOpen, Is.True, "Opened from the bag, it stays open.");
            Assert.That(Inventory.Container.TryGetByInstanceId(instance, out _, out InventorySlotState enchanted), Is.True);
            Assert.That(enchanted.Modifications.EnchantmentId, Is.EqualTo(frost.EnchantmentId));
            Assert.That(Inventory.Container.GetTotalQuantity(scroll.ItemId), Is.EqualTo(1), "Used up only after confirming.");
            // The upgrade popup tells the player (UP-D4), so the reward toast leaves the enchant line out. A New item
            // popup for the test's own items holds the screen first; the upgrade popup opens when it closes.
            InventoryNotificationPresenter newItems = Inventory.GetComponent<InventoryNotificationPresenter>();
            for (int i = 0; i < 20 && newItems != null; i++) newItems.CloseFirstTime();
            InventoryUpgradePopupPresenter popup = Inventory.GetComponent<InventoryUpgradePopupPresenter>();
            Assert.That(popup != null && popup.IsOpen, Is.True, "The enchant shows in the upgrade popup.");
            Assert.That(popup.Current.Enchantment, Is.SameAs(frost));
            Assert.That(Notices().Any(notice => notice.Body != null && notice.Body.Contains("Enchanted")), Is.False);
            popup.Dismiss(true);
        }

        [UnityTest]
        public IEnumerator RepairKit_OnAnEquippedSlot_RepairsWithoutAPick()
        {
            InventoryLoadoutController loadout = Inventory.GetComponent<InventoryLoadoutController>();
            int slot = Enumerable.Range(0, Inventory.Container.Capacity).First(index =>
            {
                InventorySlotState state = Inventory.Container.GetSlot(index);
                return !state.IsEmpty && state.Definition.UsesDurability && state.Definition.IsEquippable && !state.Definition.Stackable;
            });
            InventoryItemDefinition gear = Inventory.Container.GetSlot(slot).Definition;
            string instance = Inventory.Container.GetSlot(slot).InstanceId;
            Inventory.SelectSlot(slot);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            Inventory.Container.SetDurability(instance, 1);
            string slotId = gear.EquipmentSlotId;
            InventoryEquipmentSlotDefinition slotDefinition = loadout.EquipmentProfile.Find(slotId);
            var repair = Track(ScriptableObject.CreateInstance<InventoryUpgradeItemAction>());
            repair.EditorSet(InventoryUpgradeItemAction.Mode.Repair, choose: InventoryUpgradeItemAction.Target.EquippedInSlot, equippedSlot: slotDefinition);
            InventoryItemDefinition kit = Item("Test Repair Kit", repair);
            Inventory.AddItem(kit, 1);

            Assert.That(Inventory.UseItem(kit.ItemId, InventoryUseSource.Hotbar).Used, Is.True, "A fixed target needs no pick.");
            yield return null;
            Assert.That(Inventory.Container.TryGetByInstanceId(instance, out _, out InventorySlotState repaired), Is.True);
            Assert.That(repaired.Durability, Is.EqualTo(gear.MaxDurability));
            Assert.That(Inventory.ActivePick, Is.Null);
        }

        [UnityTest]
        public IEnumerator BiggerBag_GrowsForGood_KeepsEveryItem_AndSurvivesSaveAndLoad()
        {
            int before = Inventory.Container.Capacity;
            var snapshot = Inventory.Container.Capture().ToDictionary(slot => slot.SlotIndex, slot => (slot.Definition, slot.Quantity));
            var grow = Track(ScriptableObject.CreateInstance<InventoryGrowBagAction>());
            grow.EditorSet(10, 15f);
            InventoryItemDefinition pack = Item("Test Backpack", grow);
            Inventory.AddItem(pack, 1);
            float limitBefore = Inventory.MaxCarryWeight;
            int packSlot = Inventory.Container.FindFirst(pack.ItemId);
            snapshot.Remove(packSlot);

            Assert.That(Inventory.UseItem(pack.ItemId, InventoryUseSource.Bag).Used, Is.True);
            yield return null;
            Assert.That(Inventory.Container.Capacity, Is.EqualTo(before + 10));
            Assert.That(Inventory.BonusSlots, Is.EqualTo(10));
            if (Inventory.HasCarryLimit) Assert.That(Inventory.MaxCarryWeight, Is.GreaterThan(limitBefore));
            foreach (var pair in snapshot)
            {
                InventorySlotState slot = Inventory.Container.GetSlot(pair.Key);
                Assert.That(slot.Definition, Is.EqualTo(pair.Value.Definition), "Every item keeps its place.");
                Assert.That(slot.Quantity, Is.EqualTo(pair.Value.Quantity));
            }

            // Fill a new slot, save, reload: the bigger bag and what's in it come back.
            InventoryItemDefinition ore = Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            int last = Inventory.Container.Capacity - 1;
            Assert.That(Inventory.Container.Add(ore, 3).Succeeded, Is.True);
            int from = Enumerable.Range(0, last).Last(index => Inventory.Container.GetSlot(index).Definition == ore);
            Assert.That(Inventory.Container.Move(from, last).Succeeded, Is.True, "An item can go in one of the new slots.");
            int oreTotal = Inventory.Container.GetTotalQuantity(ore.ItemId);
            float bonus = Inventory.BonusCarryWeight;
            InventoryPersistenceCoordinator coordinator = Inventory.GetComponent<InventoryPersistenceCoordinator>();
            Assert.That(coordinator.Save().Succeeded, Is.True);
            Assert.That(coordinator.Load().Succeeded, Is.True);
            yield return null;
            Assert.That(Inventory.Container.Capacity, Is.EqualTo(before + 10), "The bigger bag was saved.");
            Assert.That(Inventory.BonusCarryWeight, Is.EqualTo(bonus));
            Assert.That(Inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(oreTotal));
            Assert.That(Inventory.Container.GetSlot(last).Definition, Is.EqualTo(ore), "The item in the new slot came back where it was.");
        }

        [UnityTest]
        public IEnumerator BiggerBag_IsRefusedPastTheProfilesCap()
        {
            var grow = Track(ScriptableObject.CreateInstance<InventoryGrowBagAction>());
            grow.EditorSet(10, 0f);
            InventoryItemDefinition pack = Item("Test Big Pack", grow);
            Inventory.AddItem(pack, 3);
            var context = new InventoryItemActionContext(pack, null, Inventory.Container, -1, Inventory.gameObject, null,
                InventoryActionServices.For(Inventory, Inventory.gameObject), null);
            if (Inventory.MaxExtraSlots == 0)
            {
                Assert.That(grow.CanExecute(context, out _), Is.True, "No cap: it always fits.");
                yield break;
            }
            while (Inventory.BonusSlots + 10 <= Inventory.MaxExtraSlots) Assert.That(Inventory.UseItem(pack.ItemId, InventoryUseSource.Bag).Used, Is.True);
            Assert.That(grow.CanExecute(context, out string reason), Is.False);
            Assert.That(reason, Does.StartWith("Your bag is as big as it gets"));
            yield return null;
        }

        private InventoryItemDefinition Item(string title, params InventoryItemAction[] use)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData("test." + title.ToLowerInvariant().Replace(' ', '-'), title, string.Empty, null, InventoryItemCategory.Consumable,
                InventoryItemRarity.Common, true, 20, 0.1f, true, true, string.Empty);
            item.EditorSetActions(InventoryItemActionPhase.Use, use);
            return item;
        }

        private static IReadOnlyList<InventoryNotificationEntry> Notices() => InventoryNotificationManager.Instance.Feed.Entries;

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            created.Add(value);
            return value;
        }
    }
}
