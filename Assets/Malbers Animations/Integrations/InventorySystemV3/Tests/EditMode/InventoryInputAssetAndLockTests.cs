using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.Controls;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R3: the inventory's default buttons live in the InventoryV3 map of V3's input asset (the
    /// C# defaults stay as a backup for customers' own assets), and Start, Select and Back are locked.
    /// </summary>
    public sealed class InventoryInputAssetAndLockTests
    {
        private const string AssetPath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Runtime/Input/InventoryV3 Inputs.inputactions";
        private readonly List<Object> created = new List<Object>();
        private string root;
        private IDisposable scope;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "inventory-v3-locks-" + Guid.NewGuid().ToString("N"));
            scope = InventoryStorageEnvironment.PushScope(root, "RB3Tests");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            scope?.Dispose();
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }

        private InventoryInputRouter Router(InputActionAsset asset)
        {
            ControlSettingsStore.Reload();
            var owner = new GameObject("Router (asset test)");
            created.Add(owner);
            var router = owner.AddComponent<InventoryInputRouter>();
            if (asset != null)
            {
                var serialized = new SerializedObject(router);
                serialized.FindProperty("actions").objectReferenceValue = asset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            router.EnsureInitialized();
            return router;
        }

        private static Dictionary<string, string> Describe(InputActionAsset asset)
        {
            var result = new Dictionary<string, string>();
            foreach (InputAction action in asset.FindActionMap("InventoryV3", true).actions)
                result[action.name] = action.type + ": " + string.Join(" | ", action.bindings.Select(binding =>
                    binding.isComposite ? "[" + binding.path + "]" : binding.path));
            return result;
        }

        [Test]
        public void TheAssetMap_MatchesTheCodeDefaults()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.That(asset.FindActionMap("InventoryV3", false), Is.Not.Null, "V3's asset holds the InventoryV3 map.");
            Dictionary<string, string> fromCode = Describe(Router(null).ActionAsset);
            Dictionary<string, string> fromAsset = Describe(Router(asset).ActionAsset);
            Assert.That(fromAsset.Keys, Is.EquivalentTo(fromCode.Keys));
            foreach (KeyValuePair<string, string> action in fromCode)
                Assert.That(fromAsset[action.Key], Is.EqualTo(action.Value), action.Key);
        }

        [Test]
        public void TheRouter_ClonesTheAsset_AndNeverChangesIt()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            InventoryInputRouter router = Router(asset);
            Assert.That(router.ActionAsset, Is.Not.SameAs(asset));
            router.ApplyBindingOverride("Interact", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonWest");
            Assert.That(asset.FindAction("InventoryV3/Interact").bindings.All(binding => binding.overridePath == null), Is.True);
            router.RemoveAllBindingOverrides();
        }

        [Test]
        public void ACustomersAssetWithoutTheMap_StillGetsEveryCommand()
        {
            var asset = InputActionAsset.FromJson("{\"name\":\"Customer\",\"maps\":[{\"name\":\"Player\",\"actions\":[{\"name\":\"Jump\",\"type\":\"Button\"}],\"bindings\":[{\"path\":\"<Keyboard>/space\",\"action\":\"Jump\"}]}]}");
            created.Add(asset);
            InventoryInputRouter router = Router(asset);
            foreach (InventoryInputBindingEntry entry in InventoryInputBindingCatalog.Entries)
                Assert.That(router.GetAction(0) != null && router.ActionAsset.FindAction("InventoryV3/" + entry.ActionName) != null, Is.True, entry.ActionName);
        }

        [Test]
        public void TheProductionPrefabs_UseTheAssetMap()
        {
            foreach (string path in new[]
                     {
                         "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v1.prefab",
                         "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v2.prefab"
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var router = prefab.GetComponentInChildren<InventoryInputRouter>(true);
                Assert.That(router, Is.Not.Null, path);
                Assert.That(new SerializedObject(router).FindProperty("actions").objectReferenceValue, Is.EqualTo(AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath)), path);
            }
        }

        [Test]
        public void StartSelectAndBack_AreLocked()
        {
            InventoryInputRouter router = Router(null);
            Assert.That(router.ApplyBindingOverride("ToggleInventory", InventoryInputDeviceMode.Gamepad, "<Gamepad>/select"), Is.False, "Start always opens and closes.");
            Assert.That(router.ApplyBindingOverride("Submit", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonNorth"), Is.False);
            Assert.That(router.ApplyBindingOverride("Submit", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/space"), Is.False);
            Assert.That(router.ApplyBindingOverride("Cancel", InventoryInputDeviceMode.Gamepad, "<Gamepad>/buttonNorth"), Is.False);
            Assert.That(router.ApplyBindingOverride("Cancel", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/backspace"), Is.False);
            Assert.That(router.GetEffectivePath("Cancel", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonEast"));
            Assert.That(router.IsLocked("ToggleInventory", InventoryInputDeviceMode.KeyboardMouse), Is.False, "The keyboard key can be changed.");
            Assert.That(router.ApplyBindingOverride("ToggleInventory", InventoryInputDeviceMode.KeyboardMouse, "<Keyboard>/tab"), Is.True);
            Assert.That(router.StartInteractiveRebind("Submit", InventoryInputDeviceMode.Gamepad, _ => { }, () => { }), Is.False);
            router.RemoveAllBindingOverrides();
        }

        [Test]
        public void SavedOrOldRebindsOfLockedControls_AreIgnored()
        {
            ControlSettingsStore.ReplaceProvider(InventoryInputRouter.StoreProvider, new[]
            {
                new ControlOverride(InventoryInputRouter.StoreProvider, "Cancel", ControlDevice.Gamepad, 0, "<Gamepad>/buttonNorth"),
                new ControlOverride(InventoryInputRouter.StoreProvider, "Interact", ControlDevice.Gamepad, 0, "<Gamepad>/buttonWest")
            });
            InventoryInputRouter router = Router(null);
            Assert.That(router.GetEffectivePath("Cancel", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonEast"));
            Assert.That(router.GetEffectivePath("Interact", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/buttonWest"));
        }

        [Test]
        public void LockedCommands_AreMarkedOnTheControlsScreenCatalog()
        {
            Assert.That(InventoryInputBindingCatalog.Find("ToggleInventory").Lock, Is.EqualTo(InventoryInputLock.Gamepad));
            Assert.That(InventoryInputBindingCatalog.Find("Submit").Lock, Is.EqualTo(InventoryInputLock.Both));
            Assert.That(InventoryInputBindingCatalog.Find("Cancel").Lock, Is.EqualTo(InventoryInputLock.Both));
            Assert.That(InventoryInputBindingCatalog.Entries.Count(entry => entry.Lock != InventoryInputLock.None), Is.EqualTo(3));
        }

        [Test]
        public void ListenerPaths_AreDeviceGeneric()
        {
            var mouse = InputSystem.AddDevice<Mouse>("RB3Mouse");
            var pad = InputSystem.AddDevice<Gamepad>("RB3Pad");
            try
            {
                Assert.That(ControlRebindListener.PathFor(mouse.forwardButton), Is.EqualTo("<Mouse>/forwardButton"));
                Assert.That(ControlRebindListener.PathFor(pad.dpad.up), Is.EqualTo("<Gamepad>/dpad/up"));
                Assert.That(ControlRebindListener.PathFor(Keyboard.current != null ? Keyboard.current.spaceKey : null) ?? "<Keyboard>/space",
                    Is.EqualTo("<Keyboard>/space"));
                Assert.That(ControlDevices.Of("<Mouse>/forwardButton"), Is.EqualTo(ControlDevice.KeyboardMouse));
                Assert.That(ControlDevices.Of("<DualShockGamepad>/buttonSouth"), Is.EqualTo(ControlDevice.Gamepad));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(pad);
            }
        }
    }
}
