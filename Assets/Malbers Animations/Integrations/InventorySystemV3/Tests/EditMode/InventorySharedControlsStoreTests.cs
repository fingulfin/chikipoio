using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using MalbersAnimations.Controls;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Control rebinds are kept in the shared controls file (Malbers/controls.json), written on every change, so they
    /// survive a restart with no game save (CONTROL_REBINDING_PLAN R1). Older locations are imported once.
    /// </summary>
    public sealed class InventorySharedControlsStoreTests
    {
        private const string PrefsNamespace = "RB1Tests";
        private readonly List<Object> created = new List<Object>();
        private string root;
        private IDisposable scope;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "inventory-v3-controls-" + Guid.NewGuid().ToString("N"));
            scope = InventoryStorageEnvironment.PushScope(root, PrefsNamespace);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            PlayerPrefs.DeleteKey(PrefsNamespace + ".Malbers.InventoryV3.InputOverrides");
            scope?.Dispose();
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }

        private InventoryInputRouter NewRouter()
        {
            // A fresh router is what a new launch sees: the code-built map gets new binding ids every time.
            ControlSettingsStore.Reload();
            var owner = new GameObject("Router (store test)");
            created.Add(owner);
            var router = owner.AddComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            return router;
        }

        [Test]
        public void ARebind_SurvivesARestart_WithNoGameSave()
        {
            InventoryInputRouter first = NewRouter();
            Assert.That(first.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest"), Is.True);
            Assert.That(File.Exists(ControlSettingsStore.FilePath), Is.True, "Saved straight away, not on the next game save.");

            InventoryInputRouter second = NewRouter();
            Assert.That(second.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"));
            Assert.That(second.GetEffectivePath("Interact", InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/e"));
        }

        [Test]
        public void ResetAll_SurvivesARestart()
        {
            InventoryInputRouter first = NewRouter();
            first.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            first.ApplyBindingOverride("Hotbar01", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/z");
            first.RemoveAllBindingOverrides();

            InventoryInputRouter second = NewRouter();
            Assert.That(second.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonSouth"));
            Assert.That(second.GetEffectivePath("Hotbar01", InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/1"));
            Assert.That(ControlSettingsStore.HasOverrides(InventoryInputRouter.StoreProvider), Is.False);
        }

        [Test]
        public void ResettingOneBinding_SurvivesARestart()
        {
            InventoryInputRouter first = NewRouter();
            first.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            first.ApplyBindingOverride("Sort", InventoryInputDeviceMode.Gamepad, "<Gamepad>/leftStickPress");
            first.ResetBindingOverride("Interact", InventoryInputDeviceMode.Gamepad);

            InventoryInputRouter second = NewRouter();
            Assert.That(second.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonSouth"));
            Assert.That(second.GetEffectivePath("Sort", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/leftStickPress"));
        }

        [Test]
        public void OldPlayerPrefsRebinds_AreImportedOnce_ThenRemoved()
        {
            // The id-based format earlier versions wrote; the ids never match a new map, so the action and path are used.
            PlayerPrefs.SetString(PrefsNamespace + ".Malbers.InventoryV3.InputOverrides",
                "{\"bindings\":[{\"action\":\"InventoryV3/Interact\",\"id\":\"52defcfc-64fd-4ab3-9333-0820fed3994c\",\"path\":\"<Gamepad>/buttonNorth\",\"interactions\":\"null\",\"processors\":\"null\"}]}");

            InventoryInputRouter router = NewRouter();
            Assert.That(router.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonNorth"));
            Assert.That(PlayerPrefs.HasKey(PrefsNamespace + ".Malbers.InventoryV3.InputOverrides"), Is.False);
            Assert.That(NewRouter().GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonNorth"),
                "Imported into the shared file.");
        }

        [Test]
        public void OldSettingsJsonRebinds_WinOverPlayerPrefs_AndAreCleared()
        {
            PlayerPrefs.SetString(PrefsNamespace + ".Malbers.InventoryV3.InputOverrides",
                "{\"bindings\":[{\"action\":\"InventoryV3/Interact\",\"id\":\"x\",\"path\":\"<Gamepad>/buttonNorth\"}]}");
            InventoryV3Settings.Save(new InventoryV3SettingsData
            {
                inputBindingOverrides = "{\"bindings\":[{\"action\":\"InventoryV3/Interact\",\"id\":\"y\",\"path\":\"<Gamepad>/buttonWest\"}," +
                                        "{\"action\":\"InventoryV3/Hotbar02\",\"id\":\"z\",\"path\":\"<Keyboard>/q\"}]}",
                themeName = "Keep me"
            });

            InventoryInputRouter router = NewRouter();
            Assert.That(router.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"),
                "settings.json used to overwrite PlayerPrefs on load, so it still wins.");
            Assert.That(router.GetEffectivePath("Hotbar02", InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Keyboard>/q"));
            InventoryV3SettingsData settings = InventoryV3Settings.Load();
            Assert.That(settings.inputBindingOverrides, Is.Empty);
            Assert.That(settings.themeName, Is.EqualTo("Keep me"), "Only the rebinds leave settings.json.");
        }

        [Test]
        public void ASaveFilesRebinds_AreImportedOnlyWhenNothingNewerIsSaved()
        {
            const string legacy = "{\"bindings\":[{\"action\":\"InventoryV3/Interact\",\"id\":\"q\",\"path\":\"<Gamepad>/buttonNorth\"}]}";
            InventoryInputRouter router = NewRouter();
            router.ApplyBindingOverride("Sort", InventoryInputDeviceMode.Gamepad, "<Gamepad>/leftStickPress");
            Assert.That(router.ImportLegacySaveOverrides(legacy), Is.False, "Newer rebinds exist.");
            Assert.That(router.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonSouth"));
        }

        [Test]
        public void ASaveFilesRebinds_AreImportedOnce()
        {
            const string legacy = "{\"bindings\":[{\"action\":\"InventoryV3/Interact\",\"id\":\"q\",\"path\":\"<Gamepad>/buttonNorth\"}]}";
            InventoryInputRouter router = NewRouter();
            Assert.That(router.ImportLegacySaveOverrides(legacy), Is.True);
            Assert.That(NewRouter().GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonNorth"));
            router.RemoveAllBindingOverrides();
            Assert.That(NewRouter().ImportLegacySaveOverrides(legacy), Is.False, "Only once: a later Reset all isn't undone by an old save.");
        }

        [Test]
        public void WithSavingOff_NothingIsWritten()
        {
            var owner = new GameObject("Router (no saving)");
            created.Add(owner);
            var router = owner.AddComponent<InventoryInputRouter>();
            var serialized = new UnityEditor.SerializedObject(router);
            serialized.FindProperty("persistBindingOverrides").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            router.EnsureInitialized();
            router.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            Assert.That(File.Exists(ControlSettingsStore.FilePath), Is.False);
            Assert.That(NewRouter().GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonSouth"));
        }

        [Test]
        public void TheStore_KeepsEachProductsEntriesApart()
        {
            ControlSettingsStore.ReplaceProvider("questforge", new[] { new ControlOverride("questforge", "Submit", ControlDevice.KeyboardMouse, 0, "<Keyboard>/k") });
            NewRouter().ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            NewRouter().RemoveAllBindingOverrides();
            ControlSettingsStore.Reload();
            List<ControlOverride> other = ControlSettingsStore.GetOverrides("questforge");
            Assert.That(other.Count, Is.EqualTo(1), "Resetting the inventory never touches another product's rebinds.");
            Assert.That(other[0].path, Is.EqualTo("<Keyboard>/k"));
        }

        [Test]
        public void TheStore_FollowsTheStorageScope()
        {
            Assert.That(ControlSettingsStore.FilePath, Does.StartWith(Path.GetFullPath(root)));
        }

        [Test]
        public void ADamagedFile_IsIgnored_AndTheBackupIsUsed()
        {
            InventoryInputRouter first = NewRouter();
            first.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            first.ApplyBindingOverride("Sort", InventoryInputDeviceMode.Gamepad, "<Gamepad>/leftStickPress");
            File.WriteAllText(ControlSettingsStore.FilePath, "{ not json");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            try
            {
                Assert.That(NewRouter().GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"));
            }
            finally { UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false; }
        }

        /// <summary>
        /// Both products ship Malbers Animations/Shared with the same files, and the last package imported wins, so V3 and
        /// QuestForge must ship identical ControlPrompts files. A failure here means a shared file changed: export both
        /// products from the same copy, then record the new fingerprints below (last updated 1 Oct 2026, after the
        /// 30 Sep QuestForge fixes).
        /// </summary>
        [Test]
        public void SharedControlPromptsFiles_AreUnchanged()
        {
            string folder = Path.Combine(Application.dataPath, "Malbers Animations", "Shared", "ControlPrompts");
            var expected = new Dictionary<string, string>
            {
                ["ControlDeviceFamilyUtility.cs"] = "8f1d713397f90a6322be4a026526841e9d5cf4241c92c221386c4262fd92a240",
                ["ControlPromptResolver.cs"] = "06b65ddbe0cc22d90c63838197387a6a4d71172eec0a01a4dc2b2e7eb3199c5d",
                ["ControlPromptSet.cs"] = "b61c3fd475aa52315226b15f2fc217d0434bbe57f32fa40d5a929a63540e7763",
                ["MalbersAnimations.ControlPrompts.asmdef"] = "513730d0f3d568f319093484b6f1bcd7e800d28713497d70df3a9c7b3f83bf6d",
                ["Editor/ControlPromptSetEditor.cs"] = "e2e388de89f335fca91b95004e7ca9cb91626675642900e988b0820c4b1f5e09",
                ["Editor/MalbersAnimations.ControlPrompts.Editor.asmdef"] = "215a835e9a27042dccb32bc75003d67b98838a0902f8cf8682401105697cdf10"
            };
            using var sha = SHA256.Create();
            foreach (KeyValuePair<string, string> file in expected)
            {
                byte[] hash = sha.ComputeHash(File.ReadAllBytes(Path.Combine(folder, file.Key)));
                Assert.That(BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant(), Is.EqualTo(file.Value), file.Key);
            }
            Assert.That(SharedControlsVersion.Current, Is.GreaterThanOrEqualTo(1));
        }
    }
}
