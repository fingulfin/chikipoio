using System;
using System.IO;
using System.Linq;
using MalbersAnimations.Controls;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>CONTROL_REBINDING_PLAN R4: the shared character provider's rules, on a plain PlayerInput character.</summary>
    public sealed class InventorySharedProviderTests
    {
        private const string Json = "{\"name\":\"Hero\",\"maps\":[{\"name\":\"Gameplay\",\"actions\":[" +
                                    "{\"name\":\"Move\",\"type\":\"Value\",\"expectedControlType\":\"Vector2\"}," +
                                    "{\"name\":\"Jump\",\"type\":\"Button\"},{\"name\":\"Action3\",\"type\":\"Button\"},{\"name\":\"Pause\",\"type\":\"Button\"}]," +
                                    "\"bindings\":[" +
                                    "{\"path\":\"<Gamepad>/leftStick\",\"action\":\"Move\"}," +
                                    "{\"path\":\"<Keyboard>/space\",\"action\":\"Jump\"},{\"path\":\"<Gamepad>/buttonSouth\",\"action\":\"Jump\"}," +
                                    "{\"path\":\"<Keyboard>/r\",\"action\":\"Action3\"},{\"path\":\"<Keyboard>/3\",\"action\":\"Action3\"},{\"path\":\"<Gamepad>/leftShoulder\",\"action\":\"Action3\"}," +
                                    "{\"path\":\"<Keyboard>/escape\",\"action\":\"Pause\"},{\"path\":\"<Gamepad>/start\",\"action\":\"Pause\"}]}]}";

        private InputActionAsset asset;
        private GameObject owner;
        private PlayerInputBindingProvider provider;
        private string root;
        private IDisposable scope;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "inventory-v3-provider-" + Guid.NewGuid().ToString("N"));
            scope = InventoryStorageEnvironment.PushScope(root, "RB4Tests");
            asset = InputActionAsset.FromJson(Json);
            owner = new GameObject("Hero");
            var player = owner.AddComponent<PlayerInput>();
            player.actions = asset;
            provider = new PlayerInputBindingProvider(player);
            provider.Load();
        }

        [TearDown]
        public void TearDown()
        {
            provider?.Dispose();
            ControlLayouts.Remove(this);
            if (owner != null) Object.DestroyImmediate(owner);
            if (asset != null) Object.DestroyImmediate(asset);
            scope?.Dispose();
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }

        private ControlBindingRow Row(string action) => provider.Rows.First(row => row.Action == action);

        [Test]
        public void Names_AreTidied()
        {
            Assert.That(InputActionBindingProvider.Tidy("SpeedUp"), Is.EqualTo("Speed up"));
            Assert.That(InputActionBindingProvider.Tidy("Holster1"), Is.EqualTo("Holster 1"));
            Assert.That(InputActionBindingProvider.Tidy("Heavy Attack"), Is.EqualTo("Heavy attack"));
            Assert.That(InputActionBindingProvider.Tidy("LockOn"), Is.EqualTo("Lock on"));
            Assert.That(InputActionBindingProvider.Tidy("UI"), Is.EqualTo("UI"));
        }

        [Test]
        public void ButtonsAreRows_SticksAreReadOnly_PauseKeepsStart()
        {
            Assert.That(provider.Rows.Select(row => row.Action), Is.EquivalentTo(new[] { "Move", "Jump", "Action3", "Pause" }));
            Assert.That(Row("Move").ReadOnly, Is.True);
            Assert.That(Row("Action3").Label, Is.EqualTo("Action 3"));
            Assert.That(Row("Pause").IsMenuButton, Is.True);
            Assert.That(Row("Pause").IsLockedOn(ControlDevice.Gamepad), Is.True);
            Assert.That(provider.Apply(Row("Pause"), ControlDevice.Gamepad, "<Gamepad>/select"), Is.False);
        }

        [Test]
        public void RebindingATwoKeyAction_SwitchesTheSecondKeyOff_AndResetBringsItBack()
        {
            Assert.That(provider.GetPaths(Row("Action3"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/r", "<Keyboard>/3" }));
            Assert.That(provider.Apply(Row("Action3"), ControlDevice.KeyboardMouse, "<Keyboard>/g"), Is.True);
            Assert.That(provider.GetPaths(Row("Action3"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/g" }),
                "The old second key doesn't keep working unseen.");
            Assert.That(provider.GetPaths(Row("Action3"), ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/leftShoulder" }));
            Assert.That(provider.Reset(Row("Action3"), ControlDevice.KeyboardMouse), Is.True);
            Assert.That(provider.GetPaths(Row("Action3"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/r", "<Keyboard>/3" }));
        }

        [Test]
        public void Rebinds_AreSavedAndLoaded()
        {
            provider.Apply(Row("Jump"), ControlDevice.Gamepad, "<Gamepad>/buttonNorth");
            provider.Dispose();
            Assert.That(asset.FindAction("Jump").bindings.All(binding => binding.overridePath == null), Is.True, "Released cleanly.");
            ControlSettingsStore.Reload();
            provider = new PlayerInputBindingProvider(owner.GetComponent<PlayerInput>());
            provider.Load();
            Assert.That(provider.GetPaths(Row("Jump"), ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonNorth" }));
            provider.ResetAll();
            Assert.That(ControlSettingsStore.HasOverrides(PlayerInputBindingProvider.ProviderId), Is.False);
        }

        [Test]
        public void ALayout_ChangesTheDefault_AndSwitchingOff_AndGoingAwayPutsItBack()
        {
            ControlLayouts.Set(this, new[]
            {
                ControlLayoutRule.Default(PlayerInputBindingProvider.ProviderId, "Jump", ControlDevice.KeyboardMouse, "<Keyboard>/j"),
                ControlLayoutRule.Off(PlayerInputBindingProvider.ProviderId, "Action3", "Handled elsewhere")
            });
            Assert.That(provider.GetPaths(Row("Jump"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/j" }));
            Assert.That(provider.GetDefaultPath(Row("Jump"), ControlDevice.KeyboardMouse), Is.EqualTo("<Keyboard>/j"), "Reset returns to the layout.");
            Assert.That(Row("Action3").OffReason, Is.EqualTo("Handled elsewhere"));
            Assert.That(asset.FindAction("Action3").bindings.All(binding => binding.effectivePath == string.Empty), Is.True,
                "A switched-off action has no buttons at all.");
            ControlLayouts.Remove(this);
            Assert.That(provider.GetPaths(Row("Jump"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/space" }));
            Assert.That(provider.GetPaths(Row("Action3"), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/r", "<Keyboard>/3" }));
        }

        [Test]
        public void MenuButtons_MayShareStart_OtherRowsMayNot()
        {
            var a = new ControlBindingRow { Action = "Open", IsMenuButton = true, Contexts = ControlContext.World };
            var b = new ControlBindingRow { Action = "Pause", IsMenuButton = true, Contexts = ControlContext.World };
            var c = new ControlBindingRow { Action = "Jump", Contexts = ControlContext.World };
            Assert.That(ControlConflicts.MayShare(provider, a, provider, b), Is.True);
            Assert.That(ControlConflicts.MayShare(provider, a, provider, c), Is.False);
        }
    }
}
