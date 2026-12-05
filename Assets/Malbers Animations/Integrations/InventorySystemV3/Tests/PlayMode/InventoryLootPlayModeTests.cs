using System;
using System.Collections;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Loot plan L2–L6 in the demo scene: Loot Drop, bodies, bursts, coins, saving, beacons, hold to take all.</summary>
    public sealed class InventoryLootPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, $"InventoryV3.Tests.{identity}");
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            yield return null;
            storageScope?.Dispose();
            storageScope = null;
            string expected = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expected + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        [UnityTest]
        public IEnumerator LootDummy_DiesAndItsBodyBecomesLootable_WithNothingWired()
        {
            GameObject dummy = GameObject.Find("Loot Dummy");
            Assert.That(dummy, Is.Not.Null, "The demo has a Loot Dummy.");
            var drop = dummy.GetComponent<InventoryLootDrop>();
            Assert.That(drop.LootTable, Is.Not.Null);
            Kill(dummy);
            yield return null;

            Assert.That(drop.DroppedThisLife, Is.True, "Emptying its Health dropped the loot.");
            InventoryLootBag body = drop.Body;
            Assert.That(body, Is.Not.Null, "The loot is on the body.");
            Assert.That(body.IsBody, Is.True);
            Assert.That(body.DisplayName, Is.EqualTo("Loot Dummy"));
            Assert.That(body.Collection.IsEmpty, Is.False, "The enemy table always drops gold.");
            Assert.That(body.Collection.Entries.Any(entry => entry.Kind == InventoryLootEntryKind.Currency), Is.True);
            var interactable = body.GetComponent<InventoryWorldInteractable>();
            Assert.That(interactable, Is.Not.Null);
            Assert.That(interactable.Kind, Is.EqualTo(InventoryInteractionKind.Loot));
            Assert.That(body.GetComponent<MalbersWorldInteractionBridge>(), Is.Not.Null, "The Malbers Interactor can focus it like a placed bag.");
            Assert.That(body.GetComponent<Collider>().isTrigger, Is.True);

            Kill(dummy);
            yield return null;
            Assert.That(drop.Body, Is.SameAs(body), "Dying again before coming back doesn't drop twice.");
        }

        [UnityTest]
        public IEnumerator SupplyCrate_BurstsItsLootOntoTheGround_AndCoinsGoToTheWallet()
        {
            GameObject crate = GameObject.Find("Supply Crate");
            Assert.That(crate, Is.Not.Null, "The demo has a Supply Crate.");
            var drop = crate.GetComponent<InventoryLootDrop>();
            InventoryLootDeliveryResult result = default;
            drop.Dropped += value => result = value;
            string collectedBy = null;
            InventoryCurrencyPickup.AnyCollected += pickup => collectedBy = collectedBy ?? Environment.StackTrace;
            Kill(crate);
            yield return null;

            Assert.That(result.Result.Succeeded, Is.True, result.Result.Message);
            Assert.That(result.Bag, Is.Null, "A crate has no body: its loot bursts out.");
            Assert.That(result.Spawned.Count, Is.GreaterThan(0));
            InventoryCurrencyPickup coin = result.Spawned.OfType<InventoryCurrencyPickup>().FirstOrDefault();
            Assert.That(coin, Is.Not.Null, "The treasure table always drops gold, as coins.");

            yield return new WaitForSeconds(InventoryLootSettings.Active.BurstDuration + 0.4f);
            foreach (Component piece in result.Spawned.Where(value => value != null))
            {
                Assert.That(InventoryLootBurst.IsFlying(piece), Is.False, piece.name + " landed.");
                Assert.That(Vector3.Distance(Flat(piece.transform.position), Flat(crate.transform.position)), Is.LessThan(4f), piece.name + " landed near the crate.");
                Assert.That(piece.transform.position.y, Is.GreaterThan(crate.transform.position.y - 1f), piece.name + " didn't fall through the ground.");
            }
            InventoryWorldItem item = result.Spawned.OfType<InventoryWorldItem>().FirstOrDefault();
            if (item != null)
            {
                Assert.That(item.IsLoot, Is.True);
                Assert.That(item.GetComponent<InventoryWorldInteractable>(), Is.Not.Null, "Loot on the ground can be picked up.");
            }

            InventoryCurrencyAccount wallet = InventoryCurrencyAccount.Player;
            Assert.That(wallet, Is.Not.Null, "The player has a wallet.");
            Assert.That(coin != null, Is.True, "The coin is still on the ground (nothing else collected it). " + collectedBy);
            Assert.That(coin.Collected, Is.False, "Nothing else collected the coin.");
            Assert.That(wallet.Currencies.Any(value => value != null && value.CurrencyId == coin.Currency.CurrencyId), Is.True,
                "The player's wallet holds " + coin.Currency.CurrencyId);
            long before = wallet.Ledger.GetBalance(coin.Currency.CurrencyId);
            long amount = coin.Amount;
            Assert.That(coin.Collect(), Is.True);
            Assert.That(wallet.Ledger.GetBalance(coin.Currency.CurrencyId), Is.EqualTo(before + amount));
        }

        [UnityTest]
        public IEnumerator HoldToTakeAll_EmptiesTheBody_AndATapOpensTheLootScreen()
        {
            GameObject dummy = GameObject.Find("Loot Dummy");
            var drop = dummy.GetComponent<InventoryLootDrop>();
            Kill(dummy);
            yield return null;
            InventoryLootBag body = drop.Body;
            var interactable = body.GetComponent<InventoryWorldInteractable>();
            var presenter = UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>();
            var screens = UnityEngine.Object.FindAnyObjectByType<InventoryFeatureShowcaseController>();

            // A tap: press and release at once opens the Loot screen.
            presenter.SetFocused(interactable);
            yield return null;
            Assert.That(presenter.BeginInteract(), Is.True, "Interact on a body waits for the release.");
            Assert.That(presenter.EndInteract(), Is.True, "Released at once: a tap.");
            interactable.Interact();
            yield return null;
            Assert.That(screens.IsLootOpen, Is.True);
            Assert.That(screens.ActiveLootBag, Is.SameAs(body));
            screens.BackOrCloseFeature();
            yield return null;
            yield return null;

            // A hold: after the hold time, everything that fits is taken without a screen.
            presenter.SetFocused(interactable);
            yield return null;
            var card = UnityEngine.Object.FindAnyObjectByType<InventoryWorldPromptCard>(FindObjectsInactive.Include);
            if (card != null && card.gameObject.activeInHierarchy)
            {
                Assert.That(card.ShowsHold, Is.True, "The prompt shows Hold · Take all.");
                Assert.That(card.TitleText, Is.EqualTo("Loot Dummy"));
            }
            Assert.That(presenter.BeginInteract(), Is.True);
            float end = Time.unscaledTime + InventoryLootSettings.Active.HoldToTakeAll + 0.3f;
            while (Time.unscaledTime < end) yield return null;
            Assert.That(body.Collection.IsEmpty, Is.True, "Holding took everything.");
            Assert.That(screens.IsLootOpen, Is.False, "No screen opened.");
            Assert.That(presenter.EndInteract(), Is.False, "Releasing after a hold doesn't also open it.");
            yield return null;
            Assert.That(drop.Body, Is.Null, "The emptied body stops being lootable.");
        }

        [UnityTest]
        public IEnumerator DroppedBags_AndBodies_AreSavedAndComeBackAsBags()
        {
            GameObject dummy = GameObject.Find("Loot Dummy");
            var drop = dummy.GetComponent<InventoryLootDrop>();
            Kill(dummy);
            yield return null;
            InventoryLootBag body = drop.Body;
            IInventoryWorldState state = body;
            Assert.That(state.StateKind, Is.EqualTo(InventoryLootBag.DroppedKind));
            Assert.That(state.IsPersistent, Is.True);
            string json = state.CaptureState();
            var saved = JsonUtility.FromJson<InventoryDroppedBagSaveData>(json);
            Assert.That(saved.body, Is.True);
            Assert.That(saved.entries.Count, Is.EqualTo(body.Collection.RemainingCount));

            var inventory = InventoryV3Controller.Player;
            InventoryLootBag restored = InventoryLootBag.SpawnDropped("restored-bag", json, inventory.Catalog, SceneManager.GetActiveScene());
            yield return null;
            Assert.That(restored, Is.Not.Null, "An unemptied body comes back as a bag where it lay.");
            Assert.That(restored.IsBody, Is.False);
            Assert.That(restored.DisplayName, Is.EqualTo("Loot Dummy"));
            Assert.That(restored.PersistentId, Is.EqualTo("restored-bag"));
            Assert.That(Vector3.Distance(restored.transform.position, body.transform.position), Is.LessThan(0.01f));
            Assert.That(restored.Collection.RemainingCount, Is.EqualTo(body.Collection.RemainingCount));
            Assert.That(restored.GetComponent<InventoryWorldInteractable>(), Is.Not.Null);

            restored.Collection.DiscardAll();
            Assert.That(((IInventoryWorldState)restored).IsPersistent, Is.False, "An emptied dropped bag is not saved again.");
        }

        [UnityTest]
        public IEnumerator Spawner_BagDelivery_WorksWithNoBagAssigned()
        {
            var host = new GameObject("Test Spawner");
            host.transform.position = GameObject.Find("Supply Crate").transform.position + Vector3.right * 3f;
            var table = UnityEngine.Object.FindObjectsByType<InventoryLootBag>()
                .Select(bag => (InventoryLootTable)typeof(InventoryLootBag).GetField("lootTable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(bag))
                .FirstOrDefault(value => value != null);
            Assert.That(table, Is.Not.Null, "The demo bag has a table.");
            InventoryWorldSpawner spawner = host.AddComponent<InventoryWorldSpawner>();
            typeof(InventoryWorldSpawner).GetField("lootTable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(spawner, table);
            typeof(InventoryWorldSpawner).GetField("delivery", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(spawner, InventoryLootDelivery.SingularLootBag);
            int bagsBefore = UnityEngine.Object.FindObjectsByType<InventoryLootBag>().Length;
            InventoryOperationResult result = spawner.Spawn(1234);
            yield return null;
            Assert.That(result.Succeeded, Is.True, result.Message);
            InventoryLootBag spawned = UnityEngine.Object.FindObjectsByType<InventoryLootBag>()
                .FirstOrDefault(bag => bag.SpawnedAtRuntime && !bag.IsBody);
            Assert.That(UnityEngine.Object.FindObjectsByType<InventoryLootBag>().Length, Is.EqualTo(bagsBefore + 1));
            Assert.That(spawned, Is.Not.Null, "The shipped bag was used.");
            Assert.That(spawned.GetComponent<MalbersWorldInteractionBridge>(), Is.Not.Null);
            UnityEngine.Object.Destroy(host);
        }

        [UnityTest]
        public IEnumerator Beacons_FollowRarity_AndTheCap()
        {
            InventoryV3Controller inventory = InventoryV3Controller.Player;
            Assert.That(inventory.Catalog.TryGet("malbers.v3.demo.iron-sword", out InventoryItemDefinition rare), Is.True);
            Assert.That(inventory.Catalog.TryGet("malbers.v3.demo.iron-ore", out InventoryItemDefinition common), Is.True);
            Vector3 origin = GameObject.Find("Supply Crate").transform.position + Vector3.forward * 3f;
            Component sword = InventoryLootDeliveryService.DropOne(new InventoryLootRoll(rare, 1), origin);
            Component ore = InventoryLootDeliveryService.DropOne(new InventoryLootRoll(common, 2), origin);
            yield return new WaitForSeconds(InventoryLootSettings.Active.BurstDuration + 0.4f);
            Assert.That(InventoryLootBeacon.StyleOf(sword), Is.EqualTo(InventoryLootBeaconStyle.Beam), "Rare gets a beam.");
            Assert.That(InventoryLootBeacon.StyleOf(ore), Is.EqualTo(InventoryLootBeaconStyle.None), "Common gets nothing.");
            Assert.That(InventoryLootBeacon.VisibleCount, Is.LessThanOrEqualTo(InventoryLootSettings.Active.MaxBeacons));
            UnityEngine.Object.Destroy(sword.gameObject);
            yield return null;
            yield return null;
            Assert.That(InventoryLootBeacon.StyleOf(sword), Is.EqualTo(InventoryLootBeaconStyle.None), "A picked-up item loses its beacon.");
        }

        [UnityTest]
        public IEnumerator Prompts_ShowTheButtonThatReallyInteracts()
        {
            yield return null;
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            var action = steve.GetComponent<UnityEngine.InputSystem.PlayerInput>().actions.FindAction("Interact");
            string expected = MalbersAnimations.ControlPrompts.ControlPromptResolver.GetBindingPath(action, true);
            string path = InventoryInteractBinding.PathFor(router, InventoryInputDeviceMode.Gamepad);
            Assert.That(path, Is.EqualTo(expected), "The prompt uses Steve's own Interact binding, not the inventory's.");
            Assert.That(InventoryInteractBinding.ShortText("<Gamepad>/buttonNorth", InventoryInputDeviceMode.Gamepad), Is.EqualTo("Y"));
            Assert.That(InventoryInteractBinding.PathFor(router, InventoryInputDeviceMode.KeyboardMouse),
                Is.EqualTo(MalbersAnimations.ControlPrompts.ControlPromptResolver.GetBindingPath(action, false)));
        }

        [UnityTest]
        public IEnumerator APickupAtYourFeet_BeatsAFocusedBagFurtherAway()
        {
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            var presenter = UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>();
            InventoryLootBag bag = UnityEngine.Object.FindObjectsByType<InventoryLootBag>().First();
            presenter.SetFocused(bag.GetComponent<InventoryWorldInteractable>());
            yield return null;
            Assert.That(presenter.Current, Is.SameAs(bag.GetComponent<InventoryWorldInteractable>()), "With nothing nearer, the focused bag is the target.");

            InventoryV3Controller inventory = InventoryV3Controller.Player;
            Assert.That(inventory.Catalog.TryGet("malbers.v3.demo.ruby", out InventoryItemDefinition ruby), Is.True);
            InventoryWorldItem item = InventoryWorldDropService.CreateWorldItem(ruby, steve.transform.position + steve.transform.forward * 0.5f, Quaternion.identity);
            item.Initialize(ruby, 1, 0, null, inventory);
            yield return null;
            yield return null;
            Assert.That(presenter.Current, Is.SameAs(item.GetComponent<InventoryWorldInteractable>()), "The item at your feet is nearer, so it's the target.");
            UnityEngine.Object.Destroy(item.gameObject);
        }

        private static void Kill(GameObject target)
        {
            var stats = target.GetComponent<Stats>();
            Assert.That(stats, Is.Not.Null);
            var health = (Stat)stats.Stat_Get("Health");
            Assert.That(health, Is.Not.Null);
            health.Value = health.MinValue;
        }

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);
    }
}
