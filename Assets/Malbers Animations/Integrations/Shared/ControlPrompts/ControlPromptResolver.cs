using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.ControlPrompts
{
    /// <summary>
    /// Resolves a button-glyph from a <see cref="ControlPromptSet"/> for a given input, honoring the active device
    /// and any runtime binding overrides (it reads each binding's <c>effectivePath</c>, so rebinds are reflected).
    /// Stateless and product-neutral: any product can call it against a shared set/asset.
    /// </summary>
    public static class ControlPromptResolver
    {
        /// <summary>The control-path prefix for a device class, or null for "any".</summary>
        public static string DevicePrefix(InputDevice device)
        {
            switch (device)
            {
                case Gamepad _: return "<Gamepad>";
                case Keyboard _: return "<Keyboard>";
                case Mouse _: return "<Mouse>";
                default: return null;
            }
        }

        /// <summary>Resolve directly by control path.</summary>
        public static bool TryResolve(ControlPromptSet set, string controlPath, out Sprite sprite, out string label)
        {
            sprite = null;
            label = "";
            if (set == null || string.IsNullOrEmpty(controlPath)) return false;
            if (set.TryGet(controlPath, out var e))
            {
                sprite = e.sprite != null ? e.sprite : set.fallbackSprite;
                label = e.label;
                return sprite != null || !string.IsNullOrEmpty(label);
            }
            sprite = set.fallbackSprite;
            return sprite != null;
        }

        /// <summary>
        /// Resolve for an action, preferring the binding that targets <paramref name="device"/> (pass the active
        /// device; null accepts the first bound control). Uses the effective (override-aware) binding path.
        /// </summary>
        public static bool TryResolve(ControlPromptSet set, InputAction action, InputDevice device, out Sprite sprite, out string label)
        {
            sprite = null;
            label = "";
            if (set == null || action == null) return false;

            string path = FindBindingPath(action, DevicePrefix(device));
            if (string.IsNullOrEmpty(path)) return false;
            return TryResolve(set, path, out sprite, out label);
        }

        /// <summary>Resolve for an action given a device family preference (true = gamepad, false = keyboard/mouse).</summary>
        public static bool TryResolve(ControlPromptSet set, InputAction action, bool preferGamepad, out Sprite sprite, out string label)
        {
            sprite = null;
            label = "";
            if (set == null || action == null) return false;

            // Try the preferred device family first, then fall back to any binding.
            string wanted = preferGamepad ? "<Gamepad>" : null;
            string path = FindBindingPath(action, wanted);
            if (string.IsNullOrEmpty(path) && preferGamepad) path = FindBindingPath(action, null);
            if (string.IsNullOrEmpty(path)) return false;
            return TryResolve(set, path, out sprite, out label);
        }

        /// <summary>
        /// The effective (override-aware) binding path an action would show for the given device family: a gamepad
        /// binding when <paramref name="preferGamepad"/> (falling back to any), otherwise the first non-gamepad one
        /// (falling back to any). Null when the action has no usable binding.
        /// </summary>
        public static string GetBindingPath(InputAction action, bool preferGamepad)
        {
            if (action == null) return null;
            if (preferGamepad) return FindBindingPath(action, "<Gamepad>") ?? FindBindingPath(action, null);
            return FindNonGamepadPath(action) ?? FindBindingPath(action, null);
        }

        /// <summary>
        /// Resolve a control path across several sets. Lookups are keyed by control path, so a keyboard or mouse path
        /// can only match a set that contains it; the only real choice is between gamepad brands, so gamepad paths
        /// prefer the set matching the ACTIVE gamepad's family (see <see cref="ControlDeviceFamilyUtility"/>), then any
        /// set that contains the path. Additive companion to the single-set overloads.
        /// </summary>
        public static bool TryResolve(System.Collections.Generic.IReadOnlyList<ControlPromptSet> sets, string controlPath,
            out Sprite sprite, out string label)
        {
            sprite = null;
            label = "";
            if (sets == null || sets.Count == 0 || string.IsNullOrEmpty(controlPath)) return false;

            if (controlPath.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase))
            {
                ControlPromptSet brand = ControlDeviceFamilyUtility.SelectSetForFamily(sets, ControlDeviceFamilyUtility.ActiveGamepadFamily());
                if (brand != null && brand.Contains(controlPath) && TryResolve(brand, controlPath, out sprite, out label)) return true;
            }

            for (int i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                if (set != null && set.Contains(controlPath) && TryResolve(set, controlPath, out sprite, out label)) return true;
            }
            return false;
        }

        private static string FindNonGamepadPath(InputAction action)
        {
            try
            {
                var bindings = action.bindings;
                for (int i = 0; i < bindings.Count; i++)
                {
                    var b = bindings[i];
                    if (b.isComposite) continue;
                    string p = b.effectivePath;
                    if (!string.IsNullOrEmpty(p) && !p.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase)) return p;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ControlPrompts] Could not read bindings for '{action?.name}': {exception.Message}");
            }
            return null;
        }

        // Returns the effective path of the first non-composite binding matching the wanted device prefix
        // (null prefix = any). Composite headers are skipped; part bindings are considered so a stick/dpad part
        // can still be glyph-mapped if authored.
        private static string FindBindingPath(InputAction action, string wantedPrefix)
        {
            try
            {
                var bindings = action.bindings;
                for (int i = 0; i < bindings.Count; i++)
                {
                    var b = bindings[i];
                    if (b.isComposite) continue;
                    string p = b.effectivePath;
                    if (string.IsNullOrEmpty(p)) continue;
                    if (wantedPrefix == null || p.StartsWith(wantedPrefix, StringComparison.OrdinalIgnoreCase))
                        return p;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ControlPrompts] Could not read bindings for '{action?.name}': {exception.Message}");
            }
            return null;
        }
    }
}
