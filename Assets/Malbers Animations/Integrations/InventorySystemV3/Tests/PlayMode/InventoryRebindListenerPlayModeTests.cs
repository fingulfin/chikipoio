using System;
using System.Collections;
using System.IO;
using MalbersAnimations.Controls;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// CONTROL_REBINDING_PLAN R3: rebinding listens through the shared listener. It ignores the press that started it until
    /// that press is released, and takes mouse buttons in the keyboard and mouse column.
    /// </summary>
    public sealed class InventoryRebindListenerPlayModeTests
    {
        private IDisposable scope;
        private string root;
        private Gamepad pad;
        private Mouse mouse;
        private GameObject owner;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", "rb3-" + Guid.NewGuid().ToString("N"));
            scope = InventoryStorageEnvironment.PushScope(root, "RB3Listener");
            pad = InputSystem.AddDevice<Gamepad>("RB3ListenerPad");
            mouse = InputSystem.AddDevice<Mouse>("RB3ListenerMouse");
        }

        [TearDown]
        public void TearDown()
        {
            if (owner != null) Object.Destroy(owner);
            if (pad != null) InputSystem.RemoveDevice(pad);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            scope?.Dispose();
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { }
        }

        private InventoryInputRouter NewRouter()
        {
            owner = new GameObject("Router (listener test)");
            var router = owner.AddComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            return router;
        }

        [UnityTest]
        public IEnumerator TheStartingPress_IsNotTakenAsTheNewButton()
        {
            InventoryInputRouter router = NewRouter();
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            InputSystem.Update();
            yield return null;

            string chosen = null;
            bool guarded = false;
            Assert.That(router.StartInteractiveRebind("Interact", InventoryInputDeviceMode.Gamepad, path =>
            {
                chosen = path;
                guarded = ControlRebindListener.JustFinished;
            }, () => { }), Is.True);
            Assert.That(router.IsRebinding, Is.True);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.That(chosen, Is.Null, "Still holding the button that opened listening: nothing is taken yet.");

            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.Update();
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
            InputSystem.Update();
            for (int i = 0; i < 30 && chosen == null; i++) yield return null;
            Assert.That(chosen, Is.EqualTo("<Gamepad>/buttonWest"));
            Assert.That(router.IsRebinding, Is.False);
            Assert.That(guarded, Is.True, "Commands are ignored for a moment after listening, so the pressed button doesn't also act.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.Update();
        }

        [UnityTest]
        public IEnumerator MouseButtons_CanBeChosen_ForTheKeyboardAndMouseColumn()
        {
            InventoryInputRouter router = NewRouter();
            yield return null;
            string chosen = null;
            Assert.That(router.StartInteractiveRebind("Hotbar01", InventoryInputDeviceMode.KeyboardMouse, path => chosen = path, () => { }), Is.True);
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Forward));
            InputSystem.Update();
            for (int i = 0; i < 30 && chosen == null; i++) yield return null;
            Assert.That(chosen, Is.EqualTo("<Mouse>/forwardButton"));
            Assert.That(router.ApplyBindingOverride("Hotbar01", InventoryInputDeviceMode.KeyboardMouse, chosen), Is.True);
            Assert.That(router.GetEffectivePath("Hotbar01", InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("<Mouse>/forwardButton"));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            router.RemoveAllBindingOverrides();
        }

        [UnityTest]
        public IEnumerator MovingTheMouse_IsNeverTakenAsAButton()
        {
            InventoryInputRouter router = NewRouter();
            yield return null;
            string chosen = null;
            router.StartInteractiveRebind("Hotbar02", InventoryInputDeviceMode.KeyboardMouse, path => chosen = path, () => { });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(40f, 25f), position = new Vector2(300f, 200f) });
            InputSystem.Update();
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(chosen, Is.Null);
            Assert.That(router.IsRebinding, Is.True);
            router.CancelInteractiveRebind();
            yield return null;
            Assert.That(router.IsRebinding, Is.False);
        }
    }
}
