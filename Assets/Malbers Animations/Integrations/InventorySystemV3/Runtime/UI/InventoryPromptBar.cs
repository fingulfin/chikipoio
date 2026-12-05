using System;
using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using MalbersAnimations.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>How a prompt glyph chip is drawn. Face buttons use their conventional colours; others are neutral.</summary>
    public enum InventoryPromptGlyphStyle
    {
        FaceSouth,
        FaceEast,
        FaceWest,
        FaceNorth,
        Shoulder,
        Key
    }

    [Serializable]
    public sealed class InventoryPromptEntry
    {
        [Tooltip("Stable identifier used to show, hide, or relabel this entry at runtime.")]
        public string id;
        public string label;
        public string keyboardGlyph;
        public string gamepadGlyph;
        public InventoryPromptGlyphStyle gamepadStyle = InventoryPromptGlyphStyle.FaceSouth;
        public bool visible = true;
        [Tooltip("Router commands whose current bindings supply button icons. Empty shows the text glyphs only.")]
        public InventoryInputCommand[] commands = Array.Empty<InventoryInputCommand>();

        public InventoryPromptEntry() { }

        public InventoryPromptEntry(string id, string label, string keyboardGlyph, string gamepadGlyph,
            InventoryPromptGlyphStyle gamepadStyle = InventoryPromptGlyphStyle.FaceSouth)
        {
            this.id = id;
            this.label = label;
            this.keyboardGlyph = keyboardGlyph;
            this.gamepadGlyph = gamepadGlyph;
            this.gamepadStyle = gamepadStyle;
        }

        /// <summary>Shows button icons for <paramref name="boundCommands"/>, using the text glyphs when no icon exists.</summary>
        public InventoryPromptEntry WithCommands(params InventoryInputCommand[] boundCommands)
        {
            commands = boundCommands ?? Array.Empty<InventoryInputCommand>();
            return this;
        }
    }

    /// <summary>
    /// A row of "glyph + label" prompts for the focused screen. Glyphs follow the input router's active device, so
    /// keyboard players see keys and gamepad players see buttons. Entries bound to router commands show the shared
    /// control prompt icon for each command's current binding (rebinds included) and fall back to text glyphs when a
    /// control has no icon. Entries are data; rows are built and pooled here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryPromptBar : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("Supplies the active device. Empty searches the scene once.")]
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private List<InventoryPromptEntry> entries = new List<InventoryPromptEntry>();
        [Tooltip("Control prompt sets for button icons. Empty uses the theme's sets.")]
        [SerializeField] private List<ControlPromptSet> promptSets = new List<ControlPromptSet>();
        [SerializeField, Min(0f)] private float spacing = 28f;
        [SerializeField, Min(1f)] private float chipHeight = 26f;

        private readonly List<Row> rows = new List<Row>();
        private readonly List<string> pathBuffer = new List<string>();
        private readonly List<Sprite> iconBuffer = new List<Sprite>();
        private bool built;

        public IReadOnlyList<InventoryPromptEntry> Entries => entries;
        public InventoryInputDeviceMode DeviceMode => input != null ? input.DeviceMode : InventoryInputDeviceMode.KeyboardMouse;
        public int VisibleRowCount { get { int count = 0; foreach (Row row in rows) if (row.Root.activeSelf) count++; return count; } }
        public IReadOnlyList<ControlPromptSet> PromptSets => promptSets != null && promptSets.Count > 0
            ? promptSets
            : theme != null ? theme.ControlPromptSets : null;

        /// <summary>
        /// Fills <paramref name="icons"/> with one sprite per control path. Returns false (and clears the list) when any
        /// path has no icon, so a prompt never mixes icons and text.
        /// </summary>
        public static bool TryResolveIcons(IReadOnlyList<ControlPromptSet> sets, IReadOnlyList<string> controlPaths, List<Sprite> icons)
        {
            icons?.Clear();
            if (icons == null || sets == null || sets.Count == 0 || controlPaths == null || controlPaths.Count == 0) return false;
            foreach (string path in controlPaths)
            {
                if (!ControlPromptResolver.TryResolve(sets, path, out Sprite sprite, out _) || sprite == null)
                {
                    icons.Clear();
                    return false;
                }

                icons.Add(sprite);
            }

            return true;
        }

        /// <summary>
        /// The text for the controls an entry uses now ("A", "✕", "L Shift", "LB RB"), in the active pad's brand. Entries
        /// with commands always show their real buttons; the entry's own glyph text is only for entries without any.
        /// </summary>
        public static string GlyphText(IReadOnlyList<string> controlPaths)
        {
            if (controlPaths == null || controlPaths.Count == 0) return string.Empty;
            var names = new List<string>(controlPaths.Count);
            foreach (string path in controlPaths) names.Add(ControlNames.ShortName(path));
            return string.Join(" ", names);
        }

        /// <summary>The chip colour style of a real control: each face button its colour, the rest neutral.</summary>
        public static InventoryPromptGlyphStyle StyleFor(string controlPath, InventoryPromptGlyphStyle fallback)
        {
            if (string.IsNullOrEmpty(controlPath)) return fallback;
            if (ControlDevices.Of(controlPath) != ControlDevice.Gamepad) return InventoryPromptGlyphStyle.Key;
            if (controlPath.EndsWith("/buttonSouth", StringComparison.OrdinalIgnoreCase)) return InventoryPromptGlyphStyle.FaceSouth;
            if (controlPath.EndsWith("/buttonEast", StringComparison.OrdinalIgnoreCase)) return InventoryPromptGlyphStyle.FaceEast;
            if (controlPath.EndsWith("/buttonWest", StringComparison.OrdinalIgnoreCase)) return InventoryPromptGlyphStyle.FaceWest;
            if (controlPath.EndsWith("/buttonNorth", StringComparison.OrdinalIgnoreCase)) return InventoryPromptGlyphStyle.FaceNorth;
            return InventoryPromptGlyphStyle.Shoulder;
        }

        /// <summary>The glyph text an entry shows for a device, falling back to the other device's glyph.</summary>
        public static string ResolveGlyph(InventoryPromptEntry entry, InventoryInputDeviceMode mode)
        {
            if (entry == null) return string.Empty;
            string preferred = mode == InventoryInputDeviceMode.Gamepad ? entry.gamepadGlyph : entry.keyboardGlyph;
            string fallback = mode == InventoryInputDeviceMode.Gamepad ? entry.keyboardGlyph : entry.gamepadGlyph;
            return !string.IsNullOrWhiteSpace(preferred) ? preferred : fallback ?? string.Empty;
        }

        /// <summary>Chip colour for a glyph style on a device. Keyboard glyphs are always neutral key caps.</summary>
        public static Color ResolveChipColor(InventoryUITheme theme, InventoryPromptGlyphStyle style, InventoryInputDeviceMode mode)
        {
            if (mode != InventoryInputDeviceMode.Gamepad) style = InventoryPromptGlyphStyle.Key;
            if (theme == null) return Color.white;
            switch (style)
            {
                case InventoryPromptGlyphStyle.FaceSouth: return theme.GainColor;
                case InventoryPromptGlyphStyle.FaceEast: return theme.LossColor;
                case InventoryPromptGlyphStyle.FaceWest: return theme.InfoColor;
                case InventoryPromptGlyphStyle.FaceNorth: return theme.AccentColor;
                case InventoryPromptGlyphStyle.Shoulder: return theme.SurfaceRaisedColor;
                default: return theme.TextPrimaryColor;
            }
        }

        public void Configure(InventoryUITheme value, InventoryInputRouter router)
        {
            theme = value;
            if (input != router)
            {
                Unsubscribe();
                input = router;
                if (isActiveAndEnabled) Subscribe();
            }

            Refresh();
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            Refresh();
        }

        public void SetEntries(IEnumerable<InventoryPromptEntry> values)
        {
            entries = values != null ? new List<InventoryPromptEntry>(values) : new List<InventoryPromptEntry>();
            Refresh();
        }

        public bool SetVisible(string id, bool visible)
        {
            InventoryPromptEntry entry = entries.Find(value => value != null && value.id == id);
            if (entry == null) return false;
            entry.visible = visible;
            Refresh();
            return true;
        }

        public string GetGlyphText(int index) => index >= 0 && index < rows.Count ? rows[index].Glyph.text : string.Empty;

        /// <summary>True when the row at <paramref name="index"/> shows button icons instead of its text glyph.</summary>
        public bool ShowsIcons(int index) => index >= 0 && index < rows.Count && rows[index].IconCount > 0;

        /// <summary>The icon sprites shown by the row at <paramref name="index"/> (empty when it shows text).</summary>
        public IReadOnlyList<Sprite> GetIcons(int index)
        {
            var result = new List<Sprite>();
            if (index < 0 || index >= rows.Count) return result;
            for (int i = 0; i < rows[index].IconCount; i++) result.Add(rows[index].Icons[i].sprite);
            return result;
        }

        private void OnEnable()
        {
            if (input == null) input = FindAnyObjectByType<InventoryInputRouter>();
            Subscribe();
            Refresh();
        }

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (input == null) return;
            input.DeviceModeChanged -= HandleDeviceModeChanged;
            input.DeviceModeChanged += HandleDeviceModeChanged;
            input.BindingsChanged -= Refresh;
            input.BindingsChanged += Refresh;
            input.GamepadFamilyChanged -= Refresh;
            input.GamepadFamilyChanged += Refresh;
        }

        private void Unsubscribe()
        {
            if (input == null) return;
            input.DeviceModeChanged -= HandleDeviceModeChanged;
            input.BindingsChanged -= Refresh;
            input.GamepadFamilyChanged -= Refresh;
        }

        private void HandleDeviceModeChanged(InventoryInputDeviceMode mode) => Refresh();

        public void Refresh()
        {
            EnsureLayout();
            InventoryInputDeviceMode mode = DeviceMode;
            for (int i = 0; i < entries.Count; i++)
            {
                Row row = i < rows.Count ? rows[i] : CreateRow(i);
                InventoryPromptEntry entry = entries[i];
                bool show = entry != null && entry.visible && !string.IsNullOrWhiteSpace(entry.label);
                row.Root.SetActive(show);
                if (!show) continue;
                List<string> paths = ResolveEntryPaths(entry, mode);
                row.Glyph.text = paths != null ? GlyphText(paths) : ResolveGlyph(entry, mode);
                row.Label.text = entry.label;
                ShowIcons(row, paths != null && TryResolveIcons(PromptSets, paths, iconBuffer) ? iconBuffer : null);
                Color chip = ResolveChipColor(theme, paths != null ? StyleFor(paths[0], entry.gamepadStyle) : entry.gamepadStyle, mode);
                row.Chip.color = chip;
                row.Glyph.color = theme != null ? theme.WindowColor : Color.black;
                row.Label.color = theme != null ? theme.TextSecondaryColor : Color.white;
                if (theme != null)
                {
                    if (theme.Pill != null) { row.Chip.sprite = theme.Pill; row.Chip.type = Image.Type.Sliced; }
                    if (theme.FontAsset != null) { row.Glyph.font = theme.FontAsset; row.Label.font = theme.FontAsset; }
                    row.Label.fontSize = theme.TypeScale.caption;
                    row.Glyph.fontSize = Mathf.Max(8f, theme.TypeScale.caption * 0.8f);
                }
            }

            for (int i = entries.Count; i < rows.Count; i++) rows[i].Root.SetActive(false);
        }

        // The real controls behind an entry's commands, or null when it has none (or one isn't bound).
        private List<string> ResolveEntryPaths(InventoryPromptEntry entry, InventoryInputDeviceMode mode)
        {
            pathBuffer.Clear();
            if (input == null || entry.commands == null || entry.commands.Length == 0) return null;
            foreach (InventoryInputCommand command in entry.commands)
            {
                string path = input.GetBindingPath(command, mode);
                if (string.IsNullOrEmpty(path)) return null;
                pathBuffer.Add(path);
            }

            return pathBuffer;
        }

        private void ShowIcons(Row row, List<Sprite> icons)
        {
            int count = icons != null ? icons.Count : 0;
            while (row.Icons.Count < count) row.Icons.Add(CreateIcon(row));
            for (int i = 0; i < row.Icons.Count; i++)
            {
                bool show = i < count;
                row.Icons[i].gameObject.SetActive(show);
                if (show) row.Icons[i].sprite = icons[i];
            }

            row.IconCount = count;
            row.Chip.gameObject.SetActive(count == 0);
        }

        private Image CreateIcon(Row row)
        {
            var go = new GameObject("Icon " + row.Icons.Count, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(row.Root.transform, false);
            go.transform.SetSiblingIndex(row.Icons.Count);
            LayoutElement element = go.GetComponent<LayoutElement>();
            // Button art has transparent padding, so icons get a little more room than text chips to read at the same size.
            float size = chipHeight * 1.3f;
            element.preferredWidth = element.minWidth = size;
            element.preferredHeight = element.minHeight = size;
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        private void EnsureLayout()
        {
            if (built) return;
            built = true;
            HorizontalLayoutGroup layout = GetComponent<HorizontalLayoutGroup>();
            if (layout == null) layout = gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        }

        private Row CreateRow(int index)
        {
            var root = new GameObject("Prompt " + index, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            root.transform.SetParent(transform, false);
            var rowLayout = root.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;

            var chip = new GameObject("Chip", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
            chip.transform.SetParent(root.transform, false);
            var chipLayout = chip.GetComponent<HorizontalLayoutGroup>();
            chipLayout.padding = new RectOffset(7, 7, 0, 0);
            chipLayout.childAlignment = TextAnchor.MiddleCenter;
            chipLayout.childControlWidth = chipLayout.childControlHeight = true;
            var chipElement = chip.GetComponent<LayoutElement>();
            chipElement.minWidth = chipHeight;
            chipElement.flexibleWidth = 0f;
            chipElement.preferredHeight = chipElement.minHeight = chipHeight;
            Image chipImage = chip.GetComponent<Image>();
            chipImage.raycastTarget = false;

            TextMeshProUGUI glyph = CreateText("Glyph", chip.transform, TextAlignmentOptions.Center, FontStyles.Bold);
            TextMeshProUGUI label = CreateText("Label", root.transform, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            var row = new Row(root, chipImage, glyph, label);
            rows.Add(row);
            return row;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, TextAlignmentOptions alignment, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.alignment = alignment;
            text.fontStyle = style;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private sealed class Row
        {
            public Row(GameObject root, Image chip, TMP_Text glyph, TMP_Text label)
            {
                Root = root;
                Chip = chip;
                Glyph = glyph;
                Label = label;
            }

            public GameObject Root { get; }
            public Image Chip { get; }
            public TMP_Text Glyph { get; }
            public TMP_Text Label { get; }
            public List<Image> Icons { get; } = new List<Image>();
            public int IconCount { get; set; }
        }
    }
}
