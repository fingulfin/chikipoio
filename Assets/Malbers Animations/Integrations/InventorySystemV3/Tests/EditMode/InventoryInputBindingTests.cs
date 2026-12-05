using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The default controls: every rebindable command is listed, and none clash within a context.</summary>
    public sealed class InventoryInputBindingTests
    {
        private GameObject host;
        private InventoryInputRouter router;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Router");
            router = host.AddComponent<InventoryInputRouter>();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

        [Test]
        public void EveryCommand_ExceptHotbarCycling_IsOnTheControlsScreen()
        {
            foreach (InventoryInputCommand command in Enum.GetValues(typeof(InventoryInputCommand)))
            {
                if (command == InventoryInputCommand.PreviousHotbar || command == InventoryInputCommand.NextHotbar) continue;
                Assert.That(InventoryInputBindingCatalog.Find(command.ToString()), Is.Not.Null, $"{command} can't be rebound.");
            }
        }

        [TestCase(InventoryInputDeviceMode.KeyboardMouse)]
        [TestCase(InventoryInputDeviceMode.Gamepad)]
        public void DefaultControls_NeverClashWithinAContext(InventoryInputDeviceMode mode)
        {
            var entries = InventoryInputBindingCatalog.Entries;
            foreach (InventoryInputBindingEntry entry in entries)
            {
                string path = router.GetEffectivePath(entry.ActionName, mode);
                if (string.IsNullOrEmpty(path)) continue;
                InventoryInputBindingEntry clash = InventoryInputBindingCatalog.FindConflict(router, entry.ActionName, mode, path);
                Assert.That(clash, Is.Null, $"{entry.ActionName} and {clash?.ActionName} both use {path} on {mode}.");
            }
        }

        [Test]
        public void SwapHands_HasDefaultsOnBothDevices()
        {
            Assert.That(router.GetEffectivePath("SwapHands", InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/x"));
            Assert.That(router.GetEffectivePath("SwapHands", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/dpad/up"));
            Assert.That(InventoryInputBindingCatalog.Find("SwapHands").Contexts, Is.EqualTo(InventoryInputContext.World));
        }
    }
}
