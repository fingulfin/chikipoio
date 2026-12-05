using System;
using System.Collections;
using System.IO;
using System.Linq;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R5 in the demo: the one shared Controls screen, hosted by the inventory, walks through the
    /// plan's player walkthroughs (1.1 rebind with a Swap across products, 1.2 Reset all, 1.3 never locked out).
    /// </summary>
    public sealed class InventorySharedControlsScreenPlayModeTests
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
            ControlBindingProviders.ResetAll();
            yield return null;
            storageScope?.Dispose();
            storageScope = null;
            string expected = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expected + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        private static InventoryControlsScreen Host => UnityEngine.Object.FindAnyObjectByType<InventoryControlsScreen>(FindObjectsInactive.Include);

        private static IEnumerator OpenFromTheInventory()
        {
            var window = UnityEngine.Object.FindAnyObjectByType<InventoryWindowController>();
            window.Open();
            yield return null;
            InventoryUIAnchor anchor = InventoryUIAnchor.FindInScene("inventory.open-controls");
            Button button = anchor != null ? anchor.GetComponent<Button>() : null;
            Assert.That(button, Is.Not.Null, "The inventory has a Controls button.");
            button.onClick.Invoke();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Walkthrough1_RebindingInteract_OffersASwapWithTheCharactersDodge()
        {
            yield return OpenFromTheInventory();
            InventoryControlsScreen host = Host;
            Assert.That(host.IsOpen, Is.True);
            ControlsScreen screen = host.Screen;
            Assert.That(screen.VisibleRows.Any(row => row.Section == "character"), Is.True, "The Character section is there, with nothing set up.");
            Assert.That(screen.VisibleRows.Any(row => row.Section == "inventory"), Is.True);
            Assert.That(screen.VisibleRows.Any(row => row.Section == "hotbar"), Is.True);

            screen.SetDevice(ControlDevice.Gamepad);
            Assert.That(screen.Select(PlayerInputBindingProvider.ProviderId, "Interact"), Is.True);
            screen.CompleteRebind("<Gamepad>/buttonWest");
            Assert.That(screen.ConflictOpen, Is.True, "X is Steve's Dodge: a Swap is offered.");
            Assert.That(screen.PendingConflict.Row.Action, Is.EqualTo("Ability1"));
            screen.ConfirmModal();

            IControlBindingProvider character = ControlBindingProviders.Find(PlayerInputBindingProvider.ProviderId);
            ControlBindingRow interact = character.Rows.First(row => row.Action == "Interact");
            ControlBindingRow dodge = character.Rows.First(row => row.Action == "Ability1");
            Assert.That(character.GetPaths(interact, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonWest" }));
            Assert.That(character.GetPaths(dodge, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonNorth" }), "Swapped.");
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            Assert.That(InventoryInteractBinding.PathFor(router, InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"),
                "The world prompts follow at once.");
            Assert.That(screen.TrailingText(PlayerInputBindingProvider.ProviderId, "Interact"), Does.Contain("●"));

            // Walkthrough 1.2: Reset all puts everything back, in every section.
            screen.AskResetAll();
            screen.ConfirmModal();
            Assert.That(character.GetPaths(interact, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonNorth" }));
            Assert.That(character.GetPaths(dodge, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonWest" }));
            host.Close();
        }

        [UnityTest]
        public IEnumerator Walkthrough3_StartSelectAndBack_CantBeRebound_AndBackAlwaysBacksOut()
        {
            yield return OpenFromTheInventory();
            ControlsScreen screen = Host.Screen;
            screen.SetDevice(ControlDevice.Gamepad);
            Assert.That(screen.Select(InventoryInputRouter.StoreProvider, "ToggleInventory"), Is.True);
            Assert.That(screen.StartRebind(), Is.False, "Start is locked.");
            Assert.That(screen.Select(InventoryInputRouter.StoreProvider, "Cancel"), Is.True);
            Assert.That(screen.StartRebind(), Is.False, "Back is locked.");
            Assert.That(screen.Select(PlayerInputBindingProvider.ProviderId, "Pause"), Is.True);
            Assert.That(screen.StartRebind(), Is.False, "The character's Pause stays on Start too.");

            // Something can't be swapped onto a locked button either.
            screen.Select(PlayerInputBindingProvider.ProviderId, "Jump");
            screen.CompleteRebind("<Gamepad>/start");
            Assert.That(screen.ModalOpen, Is.True);
            Assert.That(screen.ConflictOpen, Is.False, "Only OK: a locked button is never swapped away.");
            Assert.That(Host.HandleCommand(InventoryInputCommand.Cancel), Is.True, "B closes the box first...");
            Assert.That(screen.ModalOpen, Is.False);
            Assert.That(screen.IsOpen, Is.True);
            Assert.That(Host.HandleCommand(InventoryInputCommand.Cancel), Is.True, "...then the screen.");
            Assert.That(screen.IsOpen, Is.False);
            Assert.That(UnityEngine.Object.FindAnyObjectByType<InventoryWindowController>().IsOpen, Is.True, "The inventory stays open.");
        }

        [UnityTest]
        public IEnumerator OpenedFromGameplay_ItBlocksGameplay_AndClosesBackToIt()
        {
            yield return null;
            var uiState = UnityEngine.Object.FindAnyObjectByType<InventoryUIStateCoordinator>();
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(ControlsScreenHosts.Open(ControlsOpenRequest.For(PlayerInputBindingProvider.ProviderId)), Is.True,
                "Any product can open the one Controls screen.");
            yield return null;
            Assert.That(Host.IsOpen, Is.True);
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Controls));
            Assert.That(uiState.BlocksGameplay, Is.True);
            Assert.That(Host.Screen.SelectedProvider.Id, Is.EqualTo(PlayerInputBindingProvider.ProviderId), "It starts at the section asked for.");
            Assert.That(ControlsScreenHosts.Open(default), Is.True, "Asking again doesn't open a second one.");
            Assert.That(UnityEngine.Object.FindObjectsByType<ControlsScreen>(FindObjectsInactive.Include).Count(value => value.IsOpen), Is.EqualTo(1));
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            var window = UnityEngine.Object.FindAnyObjectByType<InventoryWindowController>();
            router.GetType().GetMethod("Emit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(router, new object[] { InventoryInputCommand.ToggleInventory, null });
            yield return null;
            Assert.That(Host.IsOpen, Is.False, "Start closes it...");
            Assert.That(window.IsOpen, Is.False, "...rather than opening the inventory behind it.");
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
        }

        [UnityTest]
        public IEnumerator AHotbarKeyRebind_ShowsOnItsSlotAtOnce()
        {
            yield return null;
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            HotbarSlotView first = UnityEngine.Object.FindObjectsByType<HotbarSlotView>(FindObjectsInactive.Include)
                .First(view => view.SlotIndex == 0);
            Assert.That(first.KeyLabel, Is.EqualTo("1"));
            router.ApplyBindingOverride("Hotbar01", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/z");
            yield return null;
            Assert.That(first.KeyLabel, Is.EqualTo("Z"), "The slot shows the new key straight away.");
            router.RemoveAllBindingOverrides();
            yield return null;
            Assert.That(first.KeyLabel, Is.EqualTo("1"));
        }

        [UnityTest]
        public IEnumerator SwitchingTheme_RecoloursTheOpenScreen()
        {
            yield return OpenFromTheInventory();
            ControlsScreen screen = Host.Screen;
            InventoryUITheme other = ScriptableObject.CreateInstance<InventoryUITheme>();
            other.SetColor(InventoryThemeColor.Accent, new Color(0.9f, 0.2f, 0.6f, 1f));
            Host.ApplyTheme(other);
            yield return null;
            Assert.That(screen.Style.Accent, Is.EqualTo(other.GetColor(InventoryThemeColor.Accent)));
            Image topRule = screen.GetComponentsInChildren<Image>(true).First(image => image.name == "Top Rule");
            Assert.That(topRule.color, Is.EqualTo(other.GetColor(InventoryThemeColor.Accent)));
            Host.Close();
            UnityEngine.Object.Destroy(other);
        }
    }
}
