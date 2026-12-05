using System;
using System.Collections;
using System.IO;
using System.Linq;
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
    /// CONTROL_REBINDING_PLAN R4 in the demo: Steve's own buttons are listed (named after his input rows), the approved
    /// clash layout leaves no button doing two things, rebinding a character button moves it, and nothing leaks into the
    /// Malbers input asset.
    /// </summary>
    public sealed class InventoryCharacterControlsPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;
        private InventoryControllerTestDriver driver;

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
            driver = new InventoryControllerTestDriver("RB4");
            var player = GameObject.Find("Steve Player (Inventory V3)").GetComponent<PlayerInput>();
            player.SwitchCurrentControlScheme("Gamepad", driver.Gamepad);
            InputSystem.Update();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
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

        private static IControlBindingProvider Character => ControlBindingProviders.Find(PlayerInputBindingProvider.ProviderId);

        private static ControlBindingRow Row(IControlBindingProvider provider, string action) => provider.Rows.First(row => row.Action == action);

        [UnityTest]
        public IEnumerator StevesButtons_AreListedByTheirRowNames_WithNothingSetUp()
        {
            yield return null;
            IControlBindingProvider character = Character;
            Assert.That(character, Is.Not.Null, "The character's section appears on its own.");
            Assert.That(character, Is.InstanceOf<MalbersAnimations.Controls.Malbers.MalbersCharacterBindingProvider>());
            Assert.That(Row(character, "Action1").Label, Is.EqualTo("Heavy attack · Light attack"), "Named after the rows that use it.");
            Assert.That(Row(character, "Ability1").Label, Is.EqualTo("Dodge"));
            Assert.That(Row(character, "SpeedUp").Label, Is.EqualTo("Speed up"));
            Assert.That(character.Rows.Any(row => row.Action == "Inventory"), Is.False, "A row nothing listens to isn't listed.");
            Assert.That(Row(character, "Move").ReadOnly, Is.True);
            Assert.That(character.GetPaths(Row(character, "Move"), ControlDevice.KeyboardMouse), Does.Contain("<Keyboard>/w"));
            Assert.That(Row(character, "Pause").IsLockedOn(ControlDevice.Gamepad), Is.True, "Start stays the menu button.");

            IControlBindingProvider inventory = ControlBindingProviders.Find(InventoryInputRouter.StoreProvider);
            Assert.That(Row(inventory, "Interact").Hidden, Is.True, "One Interact: the character's.");
        }

        [UnityTest]
        public IEnumerator Triggers_AimOrBlockOnTheLeft_AttackOrFireOnTheRight()
        {
            yield return null;
            IControlBindingProvider character = Character;
            Assert.That(character.GetPaths(Row(character, "Action1"), ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/rightTrigger" }),
                "Attack and fire (Action1) on the right trigger.");
            Assert.That(character.GetPaths(Row(character, "Action2"), ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/leftTrigger" }),
                "Aim and block (Action2) on the left trigger.");
            Assert.That(character.GetPaths(Row(character, "Action1"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Mouse>/leftButton" }),
                "The mouse is unchanged.");

            var link = GameObject.Find("Steve Player (Inventory V3)").GetComponent<IInputSource>();
            bool attacked = false, aimed = false;
            link.ConnectInput("Action1", value => attacked |= value);
            link.ConnectInput("Action2", value => aimed |= value);
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            yield return driver.Resolve(router);
            yield return driver.PullTrigger(true, 2);
            Assert.That(attacked, Is.True, "The right trigger attacks.");
            Assert.That(aimed, Is.False);
            yield return driver.PullTrigger(false, 2);
            Assert.That(aimed, Is.True, "The left trigger aims.");
        }

        [UnityTest]
        public IEnumerator TheApprovedLayout_LeavesNoButtonDoingTwoThings()
        {
            yield return null;
            IControlBindingProvider character = Character;
            foreach (string holster in new[] { "Holster1", "Holster2", "Holster3" })
                Assert.That(Row(character, holster).OffReason, Is.EqualTo(MalbersInventoryControlLayout.HandledByHotbar), holster);
            Assert.That(character.GetPaths(Row(character, "SpeedDown"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/z" }));
            Assert.That(character.GetPaths(Row(character, "SpeedUp"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/v" }));
            var clashes = ControlConflicts.All();
            Assert.That(clashes, Is.Empty, string.Join("\n", clashes.Select(c => $"{c.Item2} / {c.Item4} on {c.Item6}")));

            // D-pad Up swaps hands and no longer also draws holster 3.
            var link = GameObject.Find("Steve Player (Inventory V3)").GetComponent<IInputSource>();
            bool holstered = false;
            link.ConnectInput("Holster3", value => holstered |= value);
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            bool swapped = false;
            router.CommandPerformed += command => swapped |= command == InventoryInputCommand.SwapHands;
            yield return driver.Resolve(router);
            yield return driver.Press(GamepadButton.DpadUp, 2);
            Assert.That(swapped, Is.True);
            Assert.That(holstered, Is.False, "The hotbar handles weapons: the holster button is off.");
        }

        [UnityTest]
        public IEnumerator TheHolsterButtons_ComeBack_WhenTheInventoryStopsManagingWeapons()
        {
            yield return null;
            var bridge = UnityEngine.Object.FindAnyObjectByType<MalbersSuperItemBridge>();
            Assert.That(bridge, Is.Not.Null);
            bridge.enabled = false;
            yield return null;
            ControlBindingRow holster3 = Row(Character, "Holster3");
            Assert.That(holster3.IsOff, Is.False);
            Assert.That(Character.GetPaths(holster3, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/dpad/up" }));
            bridge.enabled = true;
            yield return null;
            Assert.That(Row(Character, "Holster3").IsOff, Is.True);
        }

        [UnityTest]
        public IEnumerator ClashesAreFound_AcrossProducts()
        {
            yield return null;
            IControlBindingProvider character = Character;
            IControlBindingProvider inventory = ControlBindingProviders.Find(InventoryInputRouter.StoreProvider);
            ControlConflict dodge = ControlConflicts.Find(character, Row(character, "Jump"), ControlDevice.Gamepad, "<Gamepad>/buttonWest");
            Assert.That(dodge.Exists && dodge.Row.Action == "Ability1", Is.True, "Jump on X would clash with Dodge.");
            ControlConflict strafe = ControlConflicts.Find(inventory, Row(inventory, "SwapHands"), ControlDevice.Gamepad, "<Gamepad>/dpad/down");
            Assert.That(strafe.Exists && strafe.Provider == character && strafe.Row.Action == "Strafe", Is.True,
                "Swap Hands (inventory) on D-pad Down would clash with the character's Strafe.");
            ControlConflict menus = ControlConflicts.Find(inventory, Row(inventory, "QuickTransfer"), ControlDevice.Gamepad, "<Gamepad>/buttonNorth");
            Assert.That(menus.Exists && menus.Provider == inventory, Is.True, "A menu command only clashes with menu commands (Item actions).");
        }

        [UnityTest]
        public IEnumerator ACharacterRebind_MovesTheButton_AndSurvivesARestart()
        {
            yield return null;
            IControlBindingProvider character = Character;
            ControlBindingRow jump = Row(character, "Jump");
            Assert.That(character.Apply(jump, ControlDevice.KeyboardMouse, "<Keyboard>/k"), Is.True);
            var link = GameObject.Find("Steve Player (Inventory V3)").GetComponent<IInputSource>();
            int jumps = 0;
            link.ConnectInput("Jump", value => { if (value) jumps++; });
            var router = UnityEngine.Object.FindAnyObjectByType<InventoryInputRouter>();
            yield return driver.Resolve(router);
            var player = GameObject.Find("Steve Player (Inventory V3)").GetComponent<PlayerInput>();
            player.SwitchCurrentControlScheme(driver.Keyboard);
            yield return null;
            yield return driver.PressKey(Key.Space, 2);
            Assert.That(jumps, Is.EqualTo(0), "The old key doesn't jump.");
            yield return driver.PressKey(Key.K, 2);
            Assert.That(jumps, Is.EqualTo(1), "The new key does.");

            // A new launch: the provider is made again from the saved file.
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            ControlCharacter.Release(steve);
            ControlSettingsStore.Reload();
            ControlCharacter.Use(steve);
            Assert.That(Character.GetPaths(Row(Character, "Jump"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/k" }));
            Character.ResetAll();
            Assert.That(Character.GetPaths(Row(Character, "Jump"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/space" }));
        }

        [UnityTest]
        public IEnumerator ReleasingTheCharacter_LeavesTheMalbersAssetAsItWas()
        {
            yield return null;
            Character.Apply(Row(Character, "Crouch"), ControlDevice.Gamepad, "<Gamepad>/leftStickPress");
            GameObject steve = GameObject.Find("Steve Player (Inventory V3)");
            InputActionAsset actions = steve.GetComponent<PlayerInput>().actions;
            Assert.That(actions.FindAction("Crouch").bindings.Any(binding => binding.overridePath != null), Is.True);
            ControlCharacter.Release(steve);
            Assert.That(actions.Sum(action => action.bindings.Count(binding => binding.overridePath != null)), Is.Zero,
                "Every override (rebinds and the layout) is removed.");
            ControlCharacter.Use(steve);
            Character.ResetAll();
        }
    }
}
