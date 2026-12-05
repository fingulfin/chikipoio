using System;
using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using UnityEngine.InputSystem;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// Short names for controls, in the right controller brand: gamepad South is "A" on Xbox, "✕" on PlayStation and "B"
    /// on Switch. Keys read as players know them ("E", "L Shift", "Mouse 4"). Used wherever a button has no icon.
    /// </summary>
    public static class ControlNames
    {
        /// <summary>The brand whose names and icons are shown: the active gamepad's (Generic reads like Xbox).</summary>
        public static ControlDeviceFamily ActiveFamily => ControlDeviceFamilyUtility.ActiveGamepadFamily();

        public static string ShortName(string path) => ShortName(path, ActiveFamily);

        // Names are asked for every few frames (world prompts), and a key's name comes from the Input System's
        // human-readable path, which allocates ~20 KB a call. Each (path, brand) is worked out once.
        private static readonly Dictionary<ControlDeviceFamily, Dictionary<string, string>> cache =
            new Dictionary<ControlDeviceFamily, Dictionary<string, string>>(new FamilyComparer());
        private static bool listening;

        public static string ShortName(string path, ControlDeviceFamily family)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            if (!cache.TryGetValue(family, out Dictionary<string, string> names))
                cache[family] = names = new Dictionary<string, string>(StringComparer.Ordinal);
            if (names.TryGetValue(path, out string cached)) return cached;
            if (!listening)
            {
                // A keyboard's layout (QWERTY, AZERTY…) can change what a key reads as.
                InputSystem.onDeviceChange -= OnDeviceChange;
                InputSystem.onDeviceChange += OnDeviceChange;
                listening = true;
            }
            string name = Resolve(path, family);
            names[path] = name;
            return name;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            cache.Clear();
            listening = false;
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.ConfigurationChanged) cache.Clear();
        }

        // Compares brands without boxing (the default enum comparer can box on some runtimes).
        private sealed class FamilyComparer : IEqualityComparer<ControlDeviceFamily>
        {
            public bool Equals(ControlDeviceFamily a, ControlDeviceFamily b) => a == b;
            public int GetHashCode(ControlDeviceFamily family) => (int)family;
        }

        private static string Resolve(string path, ControlDeviceFamily family)
        {
            string control = path.Substring(path.IndexOf('/') + 1);
            if (ControlDevices.Of(path) == ControlDevice.Gamepad) return GamepadName(control, family);
            if (path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase)) return MouseName(control);
            return KeyName(path, control);
        }

        private static string GamepadName(string control, ControlDeviceFamily family)
        {
            bool ps = family == ControlDeviceFamily.PlayStationGamepad;
            bool sw = family == ControlDeviceFamily.SwitchGamepad;
            switch (control)
            {
                case "buttonSouth": return ps ? "✕" : sw ? "B" : "A";
                case "buttonEast": return ps ? "○" : sw ? "A" : "B";
                case "buttonWest": return ps ? "□" : sw ? "Y" : "X";
                case "buttonNorth": return ps ? "△" : sw ? "X" : "Y";
                case "leftShoulder": return ps ? "L1" : sw ? "L" : "LB";
                case "rightShoulder": return ps ? "R1" : sw ? "R" : "RB";
                case "leftTrigger": return ps ? "L2" : sw ? "ZL" : "LT";
                case "rightTrigger": return ps ? "R2" : sw ? "ZR" : "RT";
                case "leftStickPress": return ps ? "L3" : "LS";
                case "rightStickPress": return ps ? "R3" : "RS";
                case "start": return ps ? "Options" : sw ? "+" : "Menu";
                case "select": return ps ? "Share" : sw ? "−" : "View";
                case "dpad/up": return "D-pad ↑";
                case "dpad/down": return "D-pad ↓";
                case "dpad/left": return "D-pad ←";
                case "dpad/right": return "D-pad →";
                case "dpad": return "D-pad";
                case "leftStick": return "L stick";
                case "rightStick": return "R stick";
            }
            return Readable("<Gamepad>/" + control, control);
        }

        private static string MouseName(string control)
        {
            switch (control)
            {
                case "leftButton": return "Mouse 1";
                case "rightButton": return "Mouse 2";
                case "middleButton": return "Mouse 3";
                case "backButton": return "Mouse 4";
                case "forwardButton": return "Mouse 5";
                case "scroll": return "Wheel";
                case "delta": return "Mouse";
                case "position": return "Pointer";
            }
            return Readable("<Mouse>/" + control, control);
        }

        private static string KeyName(string path, string control)
        {
            switch (control)
            {
                case "leftShift": return "L Shift";
                case "rightShift": return "R Shift";
                case "shift": return "Shift";
                case "leftCtrl": return "L Ctrl";
                case "rightCtrl": return "R Ctrl";
                case "leftAlt": return "L Alt";
                case "rightAlt": return "R Alt";
                case "escape": return "Esc";
                case "enter": return "Enter";
                case "space": return "Space";
                case "tab": return "Tab";
                case "backspace": return "Backspace";
                case "leftBracket": return "[";
                case "rightBracket": return "]";
                case "minus": return "-";
                case "equals": return "=";
                case "delta": return "Mouse";
            }
            string readable = Readable(path, control);
            return readable.Length == 1 ? readable.ToUpperInvariant() : readable;
        }

        private static string Readable(string path, string control)
        {
            try
            {
                string readable = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
                if (!string.IsNullOrEmpty(readable)) return readable;
            }
            catch (Exception) { }
            return control;
        }
    }
}
