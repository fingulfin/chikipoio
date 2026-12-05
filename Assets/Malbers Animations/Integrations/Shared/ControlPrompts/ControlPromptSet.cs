using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.ControlPrompts
{
    /// <summary>
    /// Which controller family a set's gamepad glyphs depict. Keyboard/Mouse glyphs are resolved by their own
    /// control paths regardless of this value; this only distinguishes which gamepad brand art the set carries.
    /// </summary>
    public enum ControlDeviceFamily
    {
        Generic = 0,
        Keyboard = 1,
        Mouse = 2,
        XboxGamepad = 3,
        PlayStationGamepad = 4,
        SwitchGamepad = 5
    }

    /// <summary>
    /// One authored input row: a sprite (and short label) for a single Input System control path.
    /// </summary>
    [Serializable]
    public sealed class ControlPromptEntry
    {
        [Tooltip("Input System control path this glyph represents, e.g. \"<Gamepad>/buttonSouth\", \"<Keyboard>/e\", \"<Mouse>/leftButton\".")]
        public string controlPath = "";

        [Tooltip("Short player-facing label (e.g. 'A', 'Cross', 'E'). Optional; used as a text fallback.")]
        public string label = "";

        [Tooltip("Glyph sprite shown for this control.")]
        public Sprite sprite;
    }

    /// <summary>
    /// Shared, product-neutral control-prompt (button-glyph) database. Maps Input System control paths to sprites so
    /// on-screen hints never hard-code art. Designers populate it by scanning an InputActionAsset (see the editor)
    /// or by hand. Ship separate sets per gamepad brand and pick the active set at runtime; keyboard/mouse rows can
    /// live in the same set because they use distinct control paths.
    ///
    /// This type is intentionally dependency-free (Unity + Input System only) and lives in the shared
    /// MalbersAnimations.ControlPrompts assembly so multiple separately-sold products can reference the SAME type
    /// and asset without depending on each other.
    /// </summary>
    [CreateAssetMenu(menuName = "Malbers Animations/Control Prompts/Control Prompt Set", fileName = "ControlPromptSet")]
    public sealed class ControlPromptSet : ScriptableObject
    {
        [Tooltip("Which gamepad brand this set's gamepad glyphs depict. Keyboard/mouse rows are family-independent.")]
        public ControlDeviceFamily gamepadFamily = ControlDeviceFamily.Generic;

        [Tooltip("Sprite returned when no entry matches a requested control path.")]
        public Sprite fallbackSprite;

        [Tooltip("One row per input control path.")]
        public List<ControlPromptEntry> entries = new List<ControlPromptEntry>();

        // Rebuilt lazily; keyed by normalized control path for O(1) lookup at runtime.
        private Dictionary<string, ControlPromptEntry> lookup;

        private void OnEnable() => lookup = null;      // rebuild after (de)serialization
        private void OnValidate() => lookup = null;    // rebuild after inspector edits

        /// <summary>
        /// The sprite file name (without extension) a control path maps to for folder auto-assignment: the device
        /// prefix is dropped and '/' becomes '_'. "&lt;Gamepad&gt;/buttonSouth" → "buttonSouth",
        /// "&lt;Gamepad&gt;/dpad/up" → "dpad_up", "&lt;Mouse&gt;/leftButton" → "leftButton". Matching is case-insensitive.
        /// </summary>
        public static string SpriteNameFor(string controlPath)
        {
            if (string.IsNullOrEmpty(controlPath)) return "";
            string p = controlPath.Trim();
            if (p.StartsWith("<"))
            {
                int close = p.IndexOf(">/", StringComparison.Ordinal);
                if (close >= 0) p = p.Substring(close + 2);
            }
            return p.Replace('/', '_');
        }

        /// <summary>Normalizes a control path for matching (trim + lower-invariant). Public so the resolver/editor agree.</summary>
        public static string Normalize(string controlPath)
        {
            if (string.IsNullOrEmpty(controlPath)) return "";
            // Prompts look paths up every few frames; lower-casing "<Keyboard>/e" would make a new string each time.
            if (normalized.TryGetValue(controlPath, out string cached)) return cached;
            string value = controlPath.Trim().ToLowerInvariant();
            normalized[controlPath] = value;
            return value;
        }

        private static readonly Dictionary<string, string> normalized = new Dictionary<string, string>(StringComparer.Ordinal);

        private void EnsureLookup()
        {
            if (lookup != null) return;
            lookup = new Dictionary<string, ControlPromptEntry>();
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.controlPath)) continue;
                string key = Normalize(e.controlPath);
                if (!lookup.ContainsKey(key)) lookup[key] = e; // first entry wins on duplicates
            }
        }

        /// <summary>Looks up an entry by control path. Returns false (and null) when there is no match.</summary>
        public bool TryGet(string controlPath, out ControlPromptEntry entry)
        {
            EnsureLookup();
            return lookup.TryGetValue(Normalize(controlPath), out entry) && entry != null;
        }

        /// <summary>Returns the sprite for a control path, or <see cref="fallbackSprite"/> when unmatched.</summary>
        public Sprite GetSprite(string controlPath)
            => TryGet(controlPath, out var e) && e.sprite != null ? e.sprite : fallbackSprite;

        /// <summary>Returns the label for a control path, or an empty string when unmatched.</summary>
        public string GetLabel(string controlPath)
            => TryGet(controlPath, out var e) ? e.label : "";

        /// <summary>True if an entry exists for the control path (used by the editor's scan to avoid duplicates).</summary>
        public bool Contains(string controlPath)
        {
            EnsureLookup();
            return lookup.ContainsKey(Normalize(controlPath));
        }

        /// <summary>Editor/authoring helper: adds a row for a control path if absent. Returns true if added.</summary>
        public bool AddIfMissing(string controlPath, string label = "")
        {
            if (string.IsNullOrEmpty(controlPath) || Contains(controlPath)) return false;
            entries.Add(new ControlPromptEntry { controlPath = controlPath, label = label });
            lookup = null;
            return true;
        }
    }
}
