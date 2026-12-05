using System;
using System.IO;
using System.Linq;
using MalbersAnimations.ControlPrompts;
using MalbersAnimations.Controls;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>CONTROL_REBINDING_PLAN R7: prompts show the real button, in the pad's brand, everywhere.</summary>
    public sealed class InventoryPromptBrandTests
    {
        [Test]
        public void ButtonNames_FollowThePadsBrand()
        {
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonSouth", ControlDeviceFamily.XboxGamepad), Is.EqualTo("A"));
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonSouth", ControlDeviceFamily.PlayStationGamepad), Is.EqualTo("✕"));
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonSouth", ControlDeviceFamily.SwitchGamepad), Is.EqualTo("B"));
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonNorth", ControlDeviceFamily.PlayStationGamepad), Is.EqualTo("△"));
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonNorth", ControlDeviceFamily.Generic), Is.EqualTo("Y"), "Unknown pads read like Xbox.");
            Assert.That(ControlNames.ShortName("<Gamepad>/leftShoulder", ControlDeviceFamily.PlayStationGamepad), Is.EqualTo("L1"));
            Assert.That(ControlNames.ShortName("<Keyboard>/leftShift"), Is.EqualTo("L Shift"));
            Assert.That(ControlNames.ShortName("<Keyboard>/e"), Is.EqualTo("E"));
            Assert.That(ControlNames.ShortName("<Mouse>/backButton"), Is.EqualTo("Mouse 4"));
            Assert.That(InventoryInteractBinding.ShortText("<Gamepad>/buttonNorth", InventoryInputDeviceMode.Gamepad), Is.EqualTo("Y"));
        }

        [Test]
        public void ButtonNames_AreWorkedOutOnce_SoWorldPromptsMakeNoGarbage()
        {
            string first = ControlNames.ShortName("<Keyboard>/e", ControlDeviceFamily.XboxGamepad);
            Assert.That(ControlNames.ShortName("<Keyboard>/e", ControlDeviceFamily.XboxGamepad), Is.SameAs(first));
            Assert.That(ControlNames.ShortName("<Keyboard>/f", ControlDeviceFamily.XboxGamepad), Is.EqualTo("F"), "A new key is still named.");
            Assert.That(ControlNames.ShortName("<Gamepad>/buttonSouth", ControlDeviceFamily.PlayStationGamepad), Is.EqualTo("✕"),
                "Each brand keeps its own names.");

            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            for (int i = 0; i < 200; i++) ControlNames.ShortName("<Keyboard>/e", ControlDeviceFamily.XboxGamepad);
            Assert.That(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before, Is.Zero, "A cached key name allocates nothing.");
        }

        [Test]
        public void EveryBrandSet_ListsEveryControlAPlayerCanPick()
        {
            InventoryV3ControlPromptAssets.EnsureAll();
            foreach (string path in new[]
                     {
                         InventoryV3ControlPromptAssets.XboxSetPath, InventoryV3ControlPromptAssets.PlayStationSetPath,
                         InventoryV3ControlPromptAssets.SwitchSetPath, InventoryV3ControlPromptAssets.GenericSetPath
                     })
            {
                var set = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(path);
                Assert.That(set, Is.Not.Null, path);
                foreach (string control in InventoryV3ControlPromptAssets.PickableGamepadControls)
                    Assert.That(set.Contains(control), Is.True, path + " " + control);
            }
            // Xbox and generic have icons for every face, shoulder and trigger; PlayStation and Switch show their names.
            var xbox = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(InventoryV3ControlPromptAssets.XboxSetPath);
            foreach (string control in InventoryV3ControlPromptAssets.PickableGamepadControls.Take(12))
                Assert.That(xbox.GetSprite(control), Is.Not.Null, control);
            var playStation = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(InventoryV3ControlPromptAssets.PlayStationSetPath);
            Assert.That(playStation.GetLabel("<Gamepad>/buttonSouth"), Is.EqualTo("✕"));
            Assert.That(ControlDeviceFamilyUtility.SelectSetForFamily(InventoryV3ControlPromptAssets.LoadSets(), ControlDeviceFamily.PlayStationGamepad),
                Is.SameAs(playStation), "A PlayStation pad gets the PlayStation set, never Xbox art.");
        }

        [Test]
        public void PromptBarText_IsBuiltFromTheRealButtons()
        {
            Assert.That(InventoryPromptBar.GlyphText(new[] { "<Keyboard>/q", "<Keyboard>/e" }), Is.EqualTo("Q E"));
            Assert.That(InventoryPromptBar.GlyphText(new[] { "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder" }), Does.StartWith("L"));
            Assert.That(InventoryPromptBar.StyleFor("<Gamepad>/buttonWest", InventoryPromptGlyphStyle.FaceNorth), Is.EqualTo(InventoryPromptGlyphStyle.FaceWest),
                "The chip colour follows the real button after a rebind.");
            Assert.That(InventoryPromptBar.StyleFor("<Keyboard>/g", InventoryPromptGlyphStyle.FaceNorth), Is.EqualTo(InventoryPromptGlyphStyle.Key));
        }

        [Test]
        public void APromptBar_ShowsARebindAtOnce()
        {
            string root = Path.Combine(Path.GetTempPath(), "rb7-" + Guid.NewGuid().ToString("N"));
            IDisposable scope = InventoryStorageEnvironment.PushScope(root, "RB7Tests");
            var owner = new GameObject("Prompt bar test", typeof(RectTransform));
            try
            {
                var router = owner.AddComponent<InventoryInputRouter>();
                router.EnsureInitialized();
                var bar = owner.AddComponent<InventoryPromptBar>();
                bar.Configure(null, router);
                bar.SetEntries(new[] { new InventoryPromptEntry("all", "Take all", "F", "Y", InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions) });
                bar.Refresh();
                Assert.That(bar.GetGlyphText(0), Is.EqualTo("F"));
                router.ApplyBindingOverride("FocusActions", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/g");
                bar.Refresh();
                Assert.That(bar.GetGlyphText(0), Is.EqualTo("G"), "Not the old fixed F.");
                router.RemoveAllBindingOverrides();
            }
            finally
            {
                Object.DestroyImmediate(owner);
                scope.Dispose();
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        [Test]
        public void HotbarKeyLabels_FollowRebinds()
        {
            string root = Path.Combine(Path.GetTempPath(), "rb7h-" + Guid.NewGuid().ToString("N"));
            IDisposable scope = InventoryStorageEnvironment.PushScope(root, "RB7Hotbar");
            var owner = new GameObject("Hotbar label test");
            try
            {
                var router = owner.AddComponent<InventoryInputRouter>();
                router.EnsureInitialized();
                Assert.That(HotbarSlotView.KeyLabelFor(router, 0), Is.EqualTo("1"));
                Assert.That(HotbarSlotView.KeyLabelFor(router, 11), Is.EqualTo("="));
                router.ApplyBindingOverride("Hotbar01", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/z");
                Assert.That(HotbarSlotView.KeyLabelFor(router, 0), Is.EqualTo("Z"));
                Assert.That(HotbarSlotView.KeyLabelFor(null, 3), Is.EqualTo("4"), "Without a router, the defaults.");
                router.RemoveAllBindingOverrides();
            }
            finally
            {
                Object.DestroyImmediate(owner);
                scope.Dispose();
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
            }
        }
    }
}
