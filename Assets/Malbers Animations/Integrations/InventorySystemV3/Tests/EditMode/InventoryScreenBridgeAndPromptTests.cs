using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using MalbersAnimations.ControlPrompts;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Shared control prompt icons for router commands, and the screen gate and close request that let another UI
    /// system (QuestForge, through its bridge) share the screen stack.
    /// </summary>
    public sealed class InventoryScreenBridgeAndPromptTests
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object value in created) if (value != null) UnityEngine.Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void ThemeControlPromptSets_ResolveAnIconForEveryRouterDefaultBinding()
        {
            var theme = UnityEditor.AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            Assert.That(theme, Is.Not.Null);
            // Keyboard and mouse, one set per pad brand (Xbox, PlayStation, Switch) and the generic gamepad (RB-D15).
            Assert.That(theme.ControlPromptSets.Select(set => set.gamepadFamily), Is.EquivalentTo(new[]
            {
                ControlDeviceFamily.Keyboard, ControlDeviceFamily.XboxGamepad, ControlDeviceFamily.PlayStationGamepad,
                ControlDeviceFamily.SwitchGamepad, ControlDeviceFamily.Generic
            }));
            foreach (ControlPromptSet set in theme.ControlPromptSets)
                StringAssert.StartsWith(InventoryV3ControlPromptAssets.Folder, UnityEditor.AssetDatabase.GetAssetPath(set),
                    "Prompt sets are V3-owned copies, never QuestForge assets.");

            InventoryInputRouter router = Router();
            var sprites = new List<Sprite>();
            int resolved = 0;
            foreach (InventoryInputCommand command in Enum.GetValues(typeof(InventoryInputCommand)))
            {
                if (router.GetAction(command) == null) continue; // hotbar cycling is a composite axis, not a prompt
                foreach (InventoryInputDeviceMode mode in Enum.GetValues(typeof(InventoryInputDeviceMode)))
                {
                    string path = router.GetBindingPath(command, mode);
                    // Next ammo has no free pad button next to a Malbers character: it ships unbound there, to be rebound.
                    if (command == InventoryInputCommand.NextAmmo && mode == InventoryInputDeviceMode.Gamepad && string.IsNullOrEmpty(path)) continue;
                    // More detail is for tooltips, which are mouse and keyboard only (TT-D1): it has no pad binding.
                    if (command == InventoryInputCommand.MoreDetail && mode == InventoryInputDeviceMode.Gamepad && string.IsNullOrEmpty(path)) continue;
                    Assert.That(path, Is.Not.Null.And.Not.Empty, $"{command} has no {mode} binding.");
                    Assert.That(InventoryPromptBar.TryResolveIcons(theme.ControlPromptSets, new[] { path }, sprites), Is.True,
                        $"{command} ({path}) has no prompt icon.");
                    StringAssert.StartsWith(InventoryV3ControlPromptAssets.Folder, UnityEditor.AssetDatabase.GetAssetPath(sprites[0]));
                    resolved++;
                }
            }

            Assert.That(resolved, Is.GreaterThanOrEqualTo(24));
        }

        [Test]
        public void PromptIcons_FollowRebindsAndNeverMixWithText()
        {
            var theme = UnityEditor.AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            string root = Path.Combine(Path.GetTempPath(), "InventoryV3PromptTests");
            using (InventoryStorageEnvironment.PushScope(root, "InventoryV3PromptTests"))
            {
                InventoryInputRouter router = Router();
                int changes = 0;
                router.BindingsChanged += () => changes++;
                try
                {
                    Assert.That(router.GetBindingPath(InventoryInputCommand.Pin, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/t"));
                    Assert.That(router.GetBindingPath(InventoryInputCommand.Pin, InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonNorth"));
                    Assert.That(router.ApplyBindingOverride("Pin", 0, "<Keyboard>/g"), Is.True);
                    Assert.That(changes, Is.EqualTo(1), "Rebinding tells prompt bars to refresh.");
                    Assert.That(router.GetBindingPath(InventoryInputCommand.Pin, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/g"));

                    var sprites = new List<Sprite>();
                    Assert.That(InventoryPromptBar.TryResolveIcons(theme.ControlPromptSets, new[] { "<Keyboard>/g" }, sprites), Is.True);
                    Assert.That(sprites[0].name, Is.EqualTo("g"));
                    Assert.That(InventoryPromptBar.TryResolveIcons(theme.ControlPromptSets, new[] { "<Keyboard>/leftBracket", "<Keyboard>/rightBracket" }, sprites), Is.True);
                    Assert.That(sprites.Count, Is.EqualTo(2), "A two-control prompt shows both icons.");
                    Assert.That(InventoryPromptBar.TryResolveIcons(theme.ControlPromptSets, new[] { "<Keyboard>/g", "<Keyboard>/f13" }, sprites), Is.False);
                    Assert.That(sprites, Is.Empty, "One control without an icon puts the whole prompt back to text.");
                    Assert.That(InventoryPromptBar.TryResolveIcons(null, new[] { "<Keyboard>/g" }, sprites), Is.False, "No sets means text glyphs.");
                }
                finally
                {
                    router.RemoveAllBindingOverrides();
                }

                Assert.That(changes, Is.EqualTo(2));
                Assert.That(router.GetBindingPath(InventoryInputCommand.Pin, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/t"));
            }
        }

        [Test]
        public void ScreenGate_RefusesOpeningFromGameplayOnly()
        {
            InventoryUIStateCoordinator screens = Coordinator();
            var gate = new FakeGate { Allow = false };
            screens.RegisterGate(gate);

            Assert.That(screens.CanOpen(InventoryUIScreenState.Inventory), Is.False);
            Assert.That(screens.TryOpen(InventoryUIScreenState.Inventory), Is.False);
            Assert.That(screens.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(gate.Asked, Is.EqualTo(InventoryUIScreenState.Inventory));
            Assert.That(screens.CanOpen(InventoryUIScreenState.NothingOpen), Is.True, "Closing is never gated.");

            screens.ForceState(InventoryUIScreenState.Inventory);
            Assert.That(screens.CanOpen(InventoryUIScreenState.Station), Is.True, "Moving between open screens is not re-checked.");

            screens.UnregisterGate(gate);
            screens.CloseCurrent();
            Assert.That(screens.TryOpen(InventoryUIScreenState.Inventory), Is.True);

            screens.Lock();
            screens.RegisterGate(new FakeGate { Allow = true });
            Assert.That(screens.CanOpen(InventoryUIScreenState.Station), Is.False, "Nothing opens while locked.");
            Assert.That(screens.IsGameplayHeldElsewhere, Is.False);
            screens.RegisterGate(new FakeGate { Allow = true, Holds = true });
            Assert.That(screens.IsGameplayHeldElsewhere, Is.True);
        }

        [Test]
        public void RequestCloseAll_AsksOwnersToCloseAndReportsTheResult()
        {
            InventoryUIStateCoordinator screens = Coordinator();
            int requests = 0;
            bool closes = true;
            screens.CloseRequested += () =>
            {
                requests++;
                if (closes) screens.CloseCurrent();
            };

            Assert.That(screens.RequestCloseAll(), Is.True);
            Assert.That(requests, Is.EqualTo(0), "Nothing open means nothing to ask.");

            screens.ForceState(InventoryUIScreenState.Station);
            Assert.That(screens.RequestCloseAll(), Is.True);
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(screens.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));

            closes = false;
            screens.ForceState(InventoryUIScreenState.Modal);
            Assert.That(screens.RequestCloseAll(), Is.False, "A screen that stays open is reported.");

            screens.Lock();
            Assert.That(screens.RequestCloseAll(), Is.False);
            Assert.That(requests, Is.EqualTo(2), "A locked UI is not asked to close.");
        }

        private InventoryInputRouter Router()
        {
            var owner = new GameObject("Prompt Router");
            created.Add(owner);
            InventoryInputRouter router = owner.AddComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            created.Add(router.ActionAsset);
            return router;
        }

        private InventoryUIStateCoordinator Coordinator()
        {
            var owner = new GameObject("Screens");
            created.Add(owner);
            InventoryUIStateCoordinator screens = owner.AddComponent<InventoryUIStateCoordinator>();
            screens.EditorConfigure(new Behaviour[0], false);
            return screens;
        }

        private sealed class FakeGate : IInventoryScreenGate
        {
            public bool Allow;
            public bool Holds;
            public InventoryUIScreenState Asked = InventoryUIScreenState.NothingOpen;

            public bool AllowsOpening(InventoryUIScreenState state)
            {
                Asked = state;
                return Allow;
            }

            public bool HoldsGameplay => Holds;
        }
    }
}
