#if MALBERS_QUESTFORGE && UNITY_INCLUDE_TESTS
using System;
using System.IO;
using System.Linq;
using MalbersAnimations.Controls;
using MalbersAnimations.QuestForge;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Integrations.QuestForge.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R6: QuestForge's commands on the shared Controls screen through Inventory V3's link, using
    /// only QuestForge's public router API. QuestForge's own saved rebinds are snapshotted and put back.
    /// </summary>
    public sealed class QuestForgeBindingLinkTests
    {
        private const string RebindsKey = "Malbers.QuestForge.Rebinds";
        private const string OverridesKey = "Malbers.QuestForge.InputOverrides";
        private string savedRebinds, savedOverrides;
        private GameObject owner;
        private QuestForgeInputRouter router;
        private QuestForgeBindingLink link;
        private string root;
        private IDisposable scope;

        [SetUp]
        public void SetUp()
        {
            savedRebinds = PlayerPrefs.HasKey(RebindsKey) ? PlayerPrefs.GetString(RebindsKey) : null;
            savedOverrides = PlayerPrefs.HasKey(OverridesKey) ? PlayerPrefs.GetString(OverridesKey) : null;
            PlayerPrefs.DeleteKey(RebindsKey);
            PlayerPrefs.DeleteKey(OverridesKey);
            root = Path.Combine(Path.GetTempPath(), "qf-link-" + Guid.NewGuid().ToString("N"));
            scope = ControlSettingsStore.PushScope(root);
            owner = new GameObject("QuestForge Router (test)");
            router = owner.AddComponent<QuestForgeInputRouter>();
            router.EnsureInitialized();
            link = QuestForgeBindingLink.Create(router, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (link != null) ControlBindingProviders.Unregister(link);
            link?.Dispose();
            if (router != null) router.RemoveAllBindingOverrides();
            if (owner != null) Object.DestroyImmediate(owner);
            Restore(RebindsKey, savedRebinds);
            Restore(OverridesKey, savedOverrides);
            PlayerPrefs.Save();
            scope?.Dispose();
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }

        private static void Restore(string key, string value)
        {
            if (value == null) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, value);
        }

        private ControlBindingRow Row(QuestForgeUICommand command) => link.Rows.First(row => row.Action == router.GetActionName(command));

        [Test]
        public void QuestForgesCommands_AreListed_WithSelectBackAndStartLocked()
        {
            Assert.That(link.Rows.Count, Is.EqualTo(router.GetRebindableCommands().Count));
            Assert.That(Row(QuestForgeUICommand.Submit).Locked, Is.EqualTo(ControlDeviceMask.Both));
            Assert.That(Row(QuestForgeUICommand.Cancel).Locked, Is.EqualTo(ControlDeviceMask.Both));
            Assert.That(Row(QuestForgeUICommand.ToggleControlsMenu).IsLockedOn(ControlDevice.Gamepad), Is.True);
            Assert.That(Row(QuestForgeUICommand.ToggleControlsMenu).IsLockedOn(ControlDevice.KeyboardMouse), Is.False, "F1 can change.");
            Assert.That(Row(QuestForgeUICommand.MapZoomIn).Contexts, Is.EqualTo(ControlContext.Map));
            Assert.That(link.Rows.All(row => row.Section == QuestForgeBindingLink.ProviderId), Is.True);
        }

        [Test]
        public void ARebindOnTheSharedScreen_ReachesQuestForge_AndTheSharedFile()
        {
            ControlBindingRow zoom = Row(QuestForgeUICommand.MapZoomIn);
            Assert.That(link.Apply(zoom, ControlDevice.Gamepad, "<Gamepad>/leftStickPress"), Is.True);
            Assert.That(link.GetPaths(zoom, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/leftStickPress" }));
            Assert.That(PlayerPrefs.HasKey(RebindsKey), Is.False, "QuestForge saves to the shared file now, not PlayerPrefs.");
            ControlSettingsStore.Reload();
            Assert.That(ControlSettingsStore.GetOverrides(QuestForgeBindingLink.ProviderId).Any(entry => entry.path == "<Gamepad>/leftStickPress"),
                Is.True, "Mirrored into the shared controls file.");
            Assert.That(link.Apply(Row(QuestForgeUICommand.Submit), ControlDevice.Gamepad, "<Gamepad>/buttonNorth"), Is.False, "Select is locked.");
        }

        [Test]
        public void ARebindInQuestForgesOwnScreen_IsSavedToTheSharedFile()
        {
            ControlBindingRow center = Row(QuestForgeUICommand.MapCenterOnPlayer);
            int index = link.GetBindingIndex(center, ControlDevice.KeyboardMouse);
            router.ApplyBindingOverride(center.Action, index, "<Keyboard>/v");
            ControlSettingsStore.Reload();
            Assert.That(ControlSettingsStore.GetOverrides(QuestForgeBindingLink.ProviderId).Single().path, Is.EqualTo("<Keyboard>/v"));
        }

        [Test]
        public void OnStart_TheSharedFileWins()
        {
            ControlSettingsStore.ReplaceProvider(QuestForgeBindingLink.ProviderId, new[]
            {
                new ControlOverride(QuestForgeBindingLink.ProviderId, router.GetActionName(QuestForgeUICommand.MapZoomOut), ControlDevice.KeyboardMouse, 0, "<Keyboard>/k")
            });
            link.Dispose();
            link = QuestForgeBindingLink.Create(router, true);
            Assert.That(link.GetPaths(Row(QuestForgeUICommand.MapZoomOut), ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/k" }));
        }

        [Test]
        public void ResettingOneDevice_KeepsTheOthersRebind()
        {
            ControlBindingRow waypoint = Row(QuestForgeUICommand.MapPlaceWaypoint);
            link.Apply(waypoint, ControlDevice.KeyboardMouse, "<Keyboard>/h");
            link.Apply(waypoint, ControlDevice.Gamepad, "<Gamepad>/leftStickPress");
            Assert.That(link.Reset(waypoint, ControlDevice.Gamepad), Is.True);
            Assert.That(link.GetPaths(waypoint, ControlDevice.Gamepad), Is.EqualTo(new[] { "<Gamepad>/buttonNorth" }));
            Assert.That(link.GetPaths(waypoint, ControlDevice.KeyboardMouse), Is.EqualTo(new[] { "<Keyboard>/h" }));
        }

        [Test]
        public void WhenQuestForgeListsItsOwnCommands_TheLinkStandsAside()
        {
            ControlBindingProviders.Register(link);
            Assert.That(link.IsAvailable, Is.True, "An older QuestForge: the link lists its commands.");
            IControlBindingProvider native = router.BindingProvider;
            ControlBindingProviders.Register(native);
            try
            {
                Assert.That(QuestForgeBindingLink.NativeQuestForge, Is.True);
                Assert.That(link.IsAvailable, Is.False, "QuestForge lists its own commands; the link steps aside.");
                Assert.That(ControlBindingProviders.Find(QuestForgeBindingLink.ProviderId), Is.SameAs(native));
            }
            finally { ControlBindingProviders.Unregister(native); }
        }

        [Test]
        public void QuestForgesOwnSharingRule_Holds()
        {
            ControlBindingProviders.Register(link);
            ControlConflict conflict = ControlConflicts.Find(link, Row(QuestForgeUICommand.MapFastTravel), ControlDevice.Gamepad, "<Gamepad>/buttonSouth");
            Assert.That(conflict.Exists, Is.False, "Fast travel confirms with Select, by design.");
            ControlConflict clash = ControlConflicts.Find(link, Row(QuestForgeUICommand.MapZoomIn), ControlDevice.Gamepad, "<Gamepad>/buttonNorth");
            Assert.That(clash.Exists && clash.Row.Action == router.GetActionName(QuestForgeUICommand.MapPlaceWaypoint), Is.True,
                "Two map commands can't share a button.");
        }
    }
}
#endif
