using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace MalbersAnimations.ControlPrompts
{
    /// <summary>
    /// Detects which <see cref="ControlDeviceFamily"/> a device belongs to and picks the matching authored
    /// <see cref="ControlPromptSet"/> from a per-brand collection, so on-screen glyphs reflect the ACTIVE device
    /// (Xbox / PlayStation / Switch / generic pad, or keyboard / mouse). Product-neutral: shared by any product.
    ///
    /// Brand detection is done by layout/product string tokens rather than hard references to platform-gated device
    /// classes, so it compiles and runs everywhere the Input System does.
    /// </summary>
    public static class ControlDeviceFamilyUtility
    {
        /// <summary>Classify a device into a control family.</summary>
        public static ControlDeviceFamily FamilyOf(InputDevice device)
        {
            if (device == null) return ControlDeviceFamily.Generic;
            if (device is Keyboard) return ControlDeviceFamily.Keyboard;
            if (device is Mouse) return ControlDeviceFamily.Mouse;
            if (device is Gamepad)
            {
                string product = device.description.product ?? "";
                string manufacturer = device.description.manufacturer ?? "";
                return GamepadFamilyFromTokens(device.layout, product, manufacturer);
            }
            return ControlDeviceFamily.Generic;
        }

        /// <summary>
        /// Pure token-based gamepad-brand classifier (layout name + product + manufacturer). Exposed for testing and
        /// so callers can classify a device description without a live device.
        /// </summary>
        public static ControlDeviceFamily GamepadFamilyFromTokens(string layout, string product, string manufacturer)
        {
            string s = ((layout ?? "") + " " + (product ?? "") + " " + (manufacturer ?? "")).ToLowerInvariant();

            if (Has(s, "dualsense") || Has(s, "dualshock") || Has(s, "playstation") || Has(s, "sony") ||
                Has(s, "wireless controller") || Has(s, "ps4") || Has(s, "ps5"))
                return ControlDeviceFamily.PlayStationGamepad;

            if (Has(s, "switch") || Has(s, "nintendo") || Has(s, "npad") || Has(s, "joy-con") || Has(s, "joycon"))
                return ControlDeviceFamily.SwitchGamepad;

            if (Has(s, "xinput") || Has(s, "xbox") || Has(s, "microsoft"))
                return ControlDeviceFamily.XboxGamepad;

            return ControlDeviceFamily.Generic;
        }

        private static bool Has(string haystack, string token) => haystack.IndexOf(token, StringComparison.Ordinal) >= 0;

        /// <summary>The family of the currently active gamepad, or Generic when none is connected.</summary>
        public static ControlDeviceFamily ActiveGamepadFamily()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return ControlDeviceFamily.Generic;
            // Prompts ask every few frames; classifying builds and lower-cases strings, and a device's brand never changes.
            if (!ReferenceEquals(pad, lastPad))
            {
                lastPad = pad;
                lastPadFamily = FamilyOf(pad);
            }
            return lastPadFamily;
        }

        private static Gamepad lastPad;
        private static ControlDeviceFamily lastPadFamily;

        /// <summary>
        /// Choose the set whose <see cref="ControlPromptSet.gamepadFamily"/> matches <paramref name="device"/>'s family.
        /// Keyboard/mouse devices map to a Keyboard/Mouse-tagged set if present, else the first Generic/any set.
        /// Falls back to the first non-null set. Returns null only when the collection has no usable set.
        /// </summary>
        public static ControlPromptSet SelectSet(IReadOnlyList<ControlPromptSet> sets, InputDevice device)
        {
            if (sets == null || sets.Count == 0) return null;
            return SelectSetForFamily(sets, FamilyOf(device));
        }

        /// <summary>Choose the set matching an explicit family (see <see cref="SelectSet"/>).</summary>
        public static ControlPromptSet SelectSetForFamily(IReadOnlyList<ControlPromptSet> sets, ControlDeviceFamily family)
        {
            if (sets == null || sets.Count == 0) return null;

            ControlPromptSet exact = null, generic = null, first = null;
            for (int i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                if (set == null) continue;
                if (first == null) first = set;
                if (set.gamepadFamily == family) { exact = set; break; }
                if (set.gamepadFamily == ControlDeviceFamily.Generic && generic == null) generic = set;
            }
            return exact != null ? exact : (generic != null ? generic : first);
        }
    }
}
