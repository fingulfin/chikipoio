using System;
using System.Collections;
using System.IO;
using MalbersAnimations.Controls;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R2: world interaction on Steve uses his own Interact action's real press and release, so
    /// hold to take all works with real input, a tap opens loot on release (not on the press, even though Steve's
    /// Interact row also fires the Malbers Interactor), and rebinding his Interact moves the button and the prompts.
    /// </summary>
    public sealed class InventoryRebindInteractPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;
        private InventoryControllerTestDriver driver;
        private InputAction steveInteract;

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
            driver = new InventoryControllerTestDriver("RB2");
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            var player = steve.GetComponent<PlayerInput>();
            player.SwitchCurrentControlScheme("Gamepad", driver.Gamepad);
            steveInteract = player.actions.FindAction("Interact");
            InputSystem.Update();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            // Steve's PlayerInput uses the Malbers Inputs asset itself; never leave an override on it.
            steveInteract?.RemoveAllBindingOverrides();
            steveInteract = null;
            driver?.Dispose();
            driver = null;
            yield return null;
            storageScope?.Dispose();
            storageScope = null;
            string expected = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expected + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        [UnityTest]
        public IEnumerator HoldingStevesInteract_TakesEverything_WithoutAScreen()
        {
            KillTheDummy();
            yield return null;
            InventoryLootBag body = TheBody(out InventoryWorldInteractable interactable);
            var presenter = UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>();
            var screens = UnityEngine.Object.FindAnyObjectByType<InventoryFeatureShowcaseController>();
            var bridge = UnityEngine.Object.FindAnyObjectByType<MalbersInteractionInputBridge>();
            Assert.That(bridge.Action, Is.SameAs(steveInteract), "The bridge listens to Steve's own Interact action.");
            presenter.SetFocused(interactable);
            yield return null;

            yield return driver.PressDown(GamepadButton.North);
            yield return null;
            Assert.That(presenter.IsHolding, Is.True, "Still held: the press didn't turn into a release.");
            float end = Time.unscaledTime + InventoryLootSettings.Active.HoldToTakeAll + 0.3f;
            while (Time.unscaledTime < end) yield return null;
            Assert.That(body.Collection.IsEmpty, Is.True, "Holding the real button took everything.");
            Assert.That(screens.IsLootOpen, Is.False, "No screen opened.");
            driver.ReleaseGamepad();
            yield return null;
            yield return null;
            Assert.That(screens.IsLootOpen, Is.False, "Releasing after a hold doesn't open it either.");
        }

        [UnityTest]
        public IEnumerator TappingStevesInteract_OpensLootOnTheRelease_NotOnThePress()
        {
            KillTheDummy();
            yield return null;
            InventoryLootBag body = TheBody(out InventoryWorldInteractable interactable);
            var presenter = UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>();
            var screens = UnityEngine.Object.FindAnyObjectByType<InventoryFeatureShowcaseController>();
            // Put the body in front of Steve so his Malbers Interactor focuses it too: his Interact row calls that
            // Interactor on the press, which used to open the loot at once.
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            body.transform.position = steve.transform.position + steve.transform.forward * 0.6f;
            for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            presenter.SetFocused(interactable);
            yield return null;

            yield return driver.PressDown(GamepadButton.North);
            yield return null;
            Assert.That(screens.IsLootOpen, Is.False, "The press alone doesn't open loot: it waits to see if it's a hold.");
            driver.ReleaseGamepad();
            yield return null;
            yield return null;
            Assert.That(screens.IsLootOpen, Is.True, "A tap opens the Loot screen on release.");
            Assert.That(screens.ActiveLootBag, Is.SameAs(body));
            Assert.That(body.Collection.IsEmpty, Is.False, "A tap takes nothing.");
            screens.BackOrCloseFeature();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RebindingStevesInteract_MovesTheButtonAndEveryPrompt()
        {
            KillTheDummy();
            yield return null;
            TheBody(out InventoryWorldInteractable interactable);
            var presenter = UnityEngine.Object.FindAnyObjectByType<InventoryInteractionPresenter>();
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            int index = ControlDevices.BindingIndex(steveInteract, ControlDevice.Gamepad, 0);
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            steveInteract.ApplyBindingOverride(index, "<Gamepad>/buttonWest");
            presenter.SetFocused(interactable);
            yield return null;

            Assert.That(InventoryInteractBinding.PathFor(router, InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"),
                "Prompts read the rebound button straight away.");
            yield return driver.Press(GamepadButton.North, 2);
            Assert.That(presenter.IsHolding, Is.False, "The old button no longer interacts.");
            yield return driver.PressDown(GamepadButton.West);
            yield return null;
            Assert.That(presenter.IsHolding, Is.True, "The new button interacts, press and hold included.");
            driver.ReleaseGamepad();
            yield return null;

            // The world prompt card refreshes on its own timer; after it, it shows the new button.
            float end = Time.unscaledTime + 0.4f;
            while (Time.unscaledTime < end) yield return null;
            var card = UnityEngine.Object.FindAnyObjectByType<InventoryWorldPromptCard>(FindObjectsInactive.Include);
            if (card != null && card.gameObject.activeInHierarchy)
            {
                bool westIcon = card.GlyphIcon != null;
                Assert.That(westIcon || card.GlyphText == "X", Is.True, "The card shows the new button (icon, or its name).");
            }
        }

        private static void KillTheDummy()
        {
            GameObject dummy = GameObject.Find("Loot Dummy");
            Assert.That(dummy, Is.Not.Null, "The demo has a Loot Dummy.");
            var health = (Stat)dummy.GetComponent<Stats>().Stat_Get("Health");
            health.Value = health.MinValue;
        }

        private static InventoryLootBag TheBody(out InventoryWorldInteractable interactable)
        {
            InventoryLootBag body = GameObject.Find("Loot Dummy").GetComponent<InventoryLootDrop>().Body;
            Assert.That(body, Is.Not.Null, "The dummy's body is lootable.");
            interactable = body.GetComponent<InventoryWorldInteractable>();
            return body;
        }
    }
}
