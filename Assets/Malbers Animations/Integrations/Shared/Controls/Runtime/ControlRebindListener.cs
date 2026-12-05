using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// Waits for the player to press a new control for one binding, the same way in every product:
    /// <list type="bullet">
    /// <item>it first waits for the press that started listening to be released (so Enter or A isn't taken as the answer);</item>
    /// <item>keyboard keys and mouse buttons in the keyboard and mouse column, any gamepad button in the gamepad column
    /// (never mouse movement, the scroll wheel or stick directions);</item>
    /// <item>Esc (keyboard) or Start (gamepad) cancels;</item>
    /// <item>UI navigation is paused while listening, and for two frames after, the product ignores its own commands
    /// (see <see cref="JustFinished"/>) so the pressed control doesn't also act.</item>
    /// </list>
    /// Nothing is applied: <see cref="completed"/> receives the chosen control path, so the caller can check for
    /// clashes first and then apply it.
    /// </summary>
    public sealed class ControlRebindListener : IDisposable
    {
        /// <summary>Frames after listening ends during which a product should ignore its commands.</summary>
        public const int GuardFrames = 2;
        /// <summary>The longest wait for the starting press to be released before listening anyway.</summary>
        public const float ReleaseTimeout = 1f;

        private static int lastFinishedFrame = -100;
        private static ControlRebindListener current;

        private readonly InputAction action;
        private readonly int bindingIndex;
        private readonly ControlDevice device;
        private readonly Action<string> completed;
        private readonly Action cancelled;
        private readonly bool actionWasEnabled;
        private readonly string previousOverride;
        private InputActionRebindingExtensions.RebindingOperation operation;
        private float waitUntil;
        private bool navigationWasOn;
        private EventSystem pausedEventSystem;
        private bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            lastFinishedFrame = -100;
            current = null;
        }

        private static readonly string[] Excluded =
        {
            "<Mouse>/position", "<Mouse>/delta", "<Mouse>/scroll", "<Mouse>/scroll/x", "<Mouse>/scroll/y", "<Mouse>/scroll/up",
            "<Mouse>/scroll/down", "<Mouse>/scroll/left", "<Mouse>/scroll/right", "<Pointer>/position", "<Pointer>/delta",
            "<Gamepad>/leftStick", "<Gamepad>/leftStick/up", "<Gamepad>/leftStick/down", "<Gamepad>/leftStick/left", "<Gamepad>/leftStick/right",
            "<Gamepad>/rightStick", "<Gamepad>/rightStick/up", "<Gamepad>/rightStick/down", "<Gamepad>/rightStick/left",
            "<Gamepad>/rightStick/right"
        };

        private ControlRebindListener(InputAction action, int bindingIndex, ControlDevice device, Action<string> completed, Action cancelled)
        {
            this.action = action;
            this.bindingIndex = bindingIndex;
            this.device = device;
            this.completed = completed;
            this.cancelled = cancelled;
            actionWasEnabled = action.enabled;
            previousOverride = action.bindings[bindingIndex].overridePath;
        }

        /// <summary>True while any product is listening for a control.</summary>
        public static bool IsListening => current != null;

        /// <summary>True for <see cref="GuardFrames"/> frames after listening ends.</summary>
        public static bool JustFinished => Time.frameCount - lastFinishedFrame <= GuardFrames;

        /// <summary>True until the starting press is released and listening really begins.</summary>
        public bool WaitingForRelease => operation == null && !finished;

        /// <summary>
        /// Starts listening for binding <paramref name="bindingIndex"/> of <paramref name="action"/> on
        /// <paramref name="device"/>. Returns null when something else is already listening or the binding doesn't exist.
        /// </summary>
        public static ControlRebindListener Start(InputAction action, int bindingIndex, ControlDevice device, Action<string> completed,
            Action cancelled)
        {
            if (current != null || action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count) return null;
            var listener = new ControlRebindListener(action, bindingIndex, device, completed, cancelled);
            current = listener;
            listener.Begin();
            return listener;
        }

        /// <summary>Stops listening without choosing anything.</summary>
        public void Cancel()
        {
            if (finished) return;
            if (operation != null) operation.Cancel();
            else Finish(null, true);
        }

        public void Dispose() => Cancel();

        private void Begin()
        {
            if (action.enabled) action.Disable();
            pausedEventSystem = EventSystem.current;
            if (pausedEventSystem != null)
            {
                navigationWasOn = pausedEventSystem.sendNavigationEvents;
                pausedEventSystem.sendNavigationEvents = false;
            }
            waitUntil = Time.unscaledTime + ReleaseTimeout;
            if (AnyButtonHeld()) InputSystem.onAfterUpdate += WaitForRelease;
            else StartOperation();
        }

        private void WaitForRelease()
        {
            if (finished) { InputSystem.onAfterUpdate -= WaitForRelease; return; }
            if (action == null || action.actionMap == null) { Finish(null, true); return; }
            if (AnyButtonHeld() && Time.unscaledTime < waitUntil) return;
            InputSystem.onAfterUpdate -= WaitForRelease;
            StartOperation();
        }

        private void StartOperation()
        {
            bool pad = device == ControlDevice.Gamepad;
            operation = action.PerformInteractiveRebinding(bindingIndex).WithExpectedControlType("Button");
            // Never mouse movement, the wheel or stick directions (explicit paths: the matcher takes no wildcards here).
            foreach (string excluded in Excluded) operation.WithControlsExcluding(excluded);
            operation
                .WithCancelingThrough(pad ? "<Gamepad>/start" : "<Keyboard>/escape")
                .WithMatchingEventsBeingSuppressed()
                .OnComplete(done => Finish(done.selectedControl != null ? PathFor(done.selectedControl) : null, false))
                .OnCancel(done => Finish(null, true));
            if (pad) operation.WithControlsHavingToMatchPath("<Gamepad>");
            else
            {
                operation.WithControlsHavingToMatchPath("<Keyboard>");
                operation.WithControlsHavingToMatchPath("<Mouse>");
            }
            operation.Start();
        }

        private void Finish(string path, bool wasCancelled)
        {
            if (finished) return;
            finished = true;
            InputSystem.onAfterUpdate -= WaitForRelease;
            operation?.Dispose();
            operation = null;
            // The operation stores its choice as an override; put back what was there so the caller decides.
            try
            {
                if (action != null && action.actionMap != null)
                {
                    if (previousOverride != null) action.ApplyBindingOverride(bindingIndex, previousOverride);
                    else action.RemoveBindingOverride(bindingIndex);
                    if (actionWasEnabled) action.Enable();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Malbers Controls] Listening ended after its action went away: " + exception.Message);
            }
            if (pausedEventSystem != null) pausedEventSystem.sendNavigationEvents = navigationWasOn;
            lastFinishedFrame = Time.frameCount;
            if (current == this) current = null;
            if (wasCancelled || string.IsNullOrEmpty(path)) cancelled?.Invoke();
            else completed?.Invoke(path);
        }

        /// <summary>
        /// A control as a device-generic path: "/Gamepad1/buttonSouth" becomes "&lt;Gamepad&gt;/buttonSouth", a key
        /// "&lt;Keyboard&gt;/space", a mouse button "&lt;Mouse&gt;/backButton".
        /// </summary>
        public static string PathFor(InputControl control)
        {
            if (control == null) return null;
            string prefix = control.device is Gamepad ? "<Gamepad>" : control.device is Mouse ? "<Mouse>" : control.device is Keyboard ? "<Keyboard>"
                : "<" + control.device.layout + ">";
            string full = control.path;
            int slash = full.IndexOf('/', 1);
            return prefix + (slash > 0 ? full.Substring(slash) : "/" + control.name);
        }

        /// <summary>True while any key, mouse button or gamepad button is held.</summary>
        public static bool AnyButtonHeld()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed) return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                                  mouse.backButton.isPressed || mouse.forwardButton.isPressed)) return true;
            foreach (Gamepad pad in Gamepad.all)
                foreach (InputControl control in pad.allControls)
                    if (control is ButtonControl button && !button.synthetic && button.isPressed) return true;
            return false;
        }
    }
}
