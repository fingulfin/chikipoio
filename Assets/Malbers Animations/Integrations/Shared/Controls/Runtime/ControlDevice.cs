using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace MalbersAnimations.Controls
{
    /// <summary>The two columns of the Controls screen: keyboard and mouse, or a gamepad.</summary>
    public enum ControlDevice
    {
        KeyboardMouse = 0,
        Gamepad = 1
    }

    /// <summary>Device ids used in the save file, and how a binding is sorted into a device column.</summary>
    public static class ControlDevices
    {
        public const string KeyboardMouseId = "keyboardMouse";
        public const string GamepadId = "gamepad";

        public static string ToId(ControlDevice device) => device == ControlDevice.Gamepad ? GamepadId : KeyboardMouseId;

        public static bool TryParse(string id, out ControlDevice device)
        {
            device = ControlDevice.KeyboardMouse;
            if (string.Equals(id, GamepadId, StringComparison.OrdinalIgnoreCase)) { device = ControlDevice.Gamepad; return true; }
            return string.Equals(id, KeyboardMouseId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The column a control path belongs to: anything on a gamepad layout is Gamepad; keyboard, mouse, pointer and
        /// everything else is KeyboardMouse.
        /// </summary>
        public static ControlDevice Of(string controlPath)
        {
            if (string.IsNullOrEmpty(controlPath)) return ControlDevice.KeyboardMouse;
            if (controlPath.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase)) return ControlDevice.Gamepad;
            string layout = InputControlPath.TryGetDeviceLayout(controlPath);
            if (string.IsNullOrEmpty(layout)) return ControlDevice.KeyboardMouse;
            try
            {
                return InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad") ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse;
            }
            catch (Exception)
            {
                return ControlDevice.KeyboardMouse;
            }
        }

        /// <summary>
        /// The binding indices of <paramref name="action"/> that belong to <paramref name="device"/>, in order (slot 0 is
        /// the first). Composites and their parts are skipped; the column is decided by each binding's default path, so
        /// a rebind never moves a binding between columns.
        /// </summary>
        public static List<int> Slots(InputAction action, ControlDevice device)
        {
            var slots = new List<int>();
            if (action == null) return slots;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding binding = bindings[i];
                if (binding.isComposite || binding.isPartOfComposite || string.IsNullOrEmpty(binding.path)) continue;
                if (Of(binding.path) == device) slots.Add(i);
            }
            return slots;
        }

        /// <summary>The binding index of a slot, or -1.</summary>
        public static int BindingIndex(InputAction action, ControlDevice device, int slot)
        {
            if (slot < 0) return -1;
            List<int> slots = Slots(action, device);
            return slot < slots.Count ? slots[slot] : -1;
        }
    }
}
