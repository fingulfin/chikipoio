using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Owns the synthetic devices used by controller certification tests. Registration, binding resolution,
    /// press/release boundaries, hot-plug, and disposal all happen through one deterministic helper so a failed
    /// test cannot leave a device or held control behind for the next fixture.
    /// </summary>
    internal sealed class InventoryControllerTestDriver : IDisposable
    {
        private InventoryInputRouter router;
        private InputActionAsset uiActions;
        private bool disposed;

        public InventoryControllerTestDriver(string name = "InventoryV3Certification")
        {
            Keyboard = InputSystem.AddDevice<Keyboard>(name + "Keyboard");
            Gamepad = InputSystem.AddDevice<Gamepad>(name + "Gamepad");
        }

        public Keyboard Keyboard { get; private set; }
        public Gamepad Gamepad { get; private set; }

        public IEnumerator Resolve(InventoryInputRouter input)
        {
            router = input;
            AssertUsable();
            router.EnsureInitialized();
            router.ActionAsset.devices = new InputDevice[] { Keyboard, Gamepad };
            InputSystemUIInputModule module = EventSystem.current != null
                ? EventSystem.current.currentInputModule as InputSystemUIInputModule
                : null;
            uiActions = module != null ? module.actionsAsset : null;
            if (uiActions != null) uiActions.devices = new InputDevice[] { Keyboard, Gamepad };
            InputSystem.Update();
            yield return null;

            // Device notifications from the editor can cross one player-loop boundary. A disable/enable after that
            // boundary forces a final binding-resolution pass before any test input is queued.
            router.ActionAsset.Disable();
            router.ActionAsset.Enable();
            if (uiActions != null)
            {
                uiActions.Disable();
                uiActions.Enable();
            }
            InputSystem.Update();
            yield return null;
        }

        public IEnumerator Press(GamepadButton button, int settleFrames = 1)
        {
            yield return PressDown(button);
            ReleaseGamepad();
            for (int i = 0; i < settleFrames; i++) yield return null;
        }

        public IEnumerator PressDown(GamepadButton button)
        {
            AssertUsable();
            InputSystem.QueueStateEvent(Gamepad, new GamepadState().WithButton(button));
            InputSystem.Update();
            yield return null;
        }

        public void ReleaseGamepad()
        {
            AssertUsable();
            InputSystem.QueueStateEvent(Gamepad, new GamepadState());
            InputSystem.Update();
        }

        /// <summary>Pulls a trigger fully and lets go (triggers are axes, not buttons).</summary>
        public IEnumerator PullTrigger(bool right, int settleFrames = 1)
        {
            AssertUsable();
            InputSystem.QueueStateEvent(Gamepad, right ? new GamepadState { rightTrigger = 1f } : new GamepadState { leftTrigger = 1f });
            InputSystem.Update();
            yield return null;
            yield return null;
            ReleaseGamepad();
            for (int i = 0; i < settleFrames; i++) yield return null;
        }

        public IEnumerator MoveStick(Vector2 direction, int settleFrames = 1)
        {
            AssertUsable();
            InputSystem.QueueStateEvent(Gamepad, new GamepadState { leftStick = direction });
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(Gamepad, new GamepadState());
            InputSystem.Update();
            for (int i = 0; i < settleFrames; i++) yield return null;
        }

        public IEnumerator PressKey(Key key, int settleFrames = 1)
        {
            AssertUsable();
            InputSystem.QueueStateEvent(Keyboard, new KeyboardState(key));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(Keyboard, new KeyboardState());
            InputSystem.Update();
            for (int i = 0; i < settleFrames; i++) yield return null;
        }

        public void DisconnectGamepad()
        {
            AssertUsable();
            InputSystem.RemoveDevice(Gamepad);
            Gamepad = null;
            InputSystem.Update();
        }

        public IEnumerator ReconnectGamepad(string name = "InventoryV3ReconnectedGamepad")
        {
            if (disposed) throw new ObjectDisposedException(nameof(InventoryControllerTestDriver));
            if (Gamepad != null && Gamepad.added) throw new InvalidOperationException("The synthetic gamepad is already connected.");
            Gamepad = InputSystem.AddDevice<Gamepad>(name);
            if (router != null)
            {
                router.ActionAsset.devices = new InputDevice[] { Keyboard, Gamepad };
                if (uiActions != null) uiActions.devices = new InputDevice[] { Keyboard, Gamepad };
                InputSystem.Update();
                yield return null;
                router.ActionAsset.Disable();
                router.ActionAsset.Enable();
                InputSystem.Update();
            }
            yield return null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            if (Gamepad != null && Gamepad.added)
            {
                InputSystem.QueueStateEvent(Gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.RemoveDevice(Gamepad);
            }
            if (Keyboard != null && Keyboard.added)
            {
                InputSystem.QueueStateEvent(Keyboard, new KeyboardState());
                InputSystem.Update();
                InputSystem.RemoveDevice(Keyboard);
            }

            Gamepad = null;
            Keyboard = null;
            router = null;
            if (uiActions != null) uiActions.devices = null;
            uiActions = null;
        }

        private void AssertUsable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(InventoryControllerTestDriver));
            if (Keyboard == null || !Keyboard.added) throw new InvalidOperationException("The synthetic keyboard is not connected.");
            if (Gamepad == null || !Gamepad.added) throw new InvalidOperationException("The synthetic gamepad is not connected.");
        }
    }
}
