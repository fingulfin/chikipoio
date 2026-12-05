using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The shipped sample themes. Each starts as a copy of the QuestForge theme (so it has the same sprites, font, and
    /// control prompts) and changes only colours. Parchment is the light test theme: it exists to catch views that assume
    /// a dark background.
    /// </summary>
    public static class InventoryV3SampleThemes
    {
        public static readonly string Folder = InventoryV3ThemeAssets.ThemesFolder + "/Samples";
        public const string Ember = "InventoryV3 Ember Theme";
        public const string Glacier = "InventoryV3 Glacier Theme";
        public const string HighContrast = "InventoryV3 High Contrast Theme";
        public const string Parchment = "InventoryV3 Parchment Theme";

        public static readonly string[] Names = { Ember, Glacier, HighContrast, Parchment };

        public static string PathOf(string name) => Folder + "/" + name + ".asset";

        public static InventoryUITheme Load(string name) => AssetDatabase.LoadAssetAtPath<InventoryUITheme>(PathOf(name));

        private sealed class Palette
        {
            public readonly Dictionary<InventoryThemeColor, Color> Colors = new Dictionary<InventoryThemeColor, Color>();
            public Color PrimaryHover, PrimaryPressed;

            public Palette Set(InventoryThemeColor role, int rgb, float alpha = 1f)
            {
                Colors[role] = Hex(rgb, alpha);
                return this;
            }
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Build Sample Themes")]
        private static void BuildFromMenu() => Debug.Log("[Inventory V3] " + EnsureAll(true));

        /// <summary>
        /// Creates missing sample themes. With <paramref name="overwrite"/>, existing samples are rewritten to their shipped
        /// values. Returns a one-line summary.
        /// </summary>
        public static string EnsureAll(bool overwrite = false)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(InventoryV3ThemeAssets.ThemesFolder, "Samples");
            InventoryUITheme source = InventoryV3ThemeAssets.QuestForgeTheme;
            if (source == null) return "the QuestForge theme is missing; run Build QuestForge Theme Assets first.";
            int created = 0, written = 0;
            foreach (string name in Names)
            {
                InventoryUITheme theme = Load(name);
                bool isNew = theme == null;
                if (!isNew && !overwrite) continue;
                if (isNew)
                {
                    theme = ScriptableObject.CreateInstance<InventoryUITheme>();
                    EditorUtility.CopySerialized(source, theme);
                    theme.name = name;
                    AssetDatabase.CreateAsset(theme, PathOf(name));
                    created++;
                }
                else
                {
                    EditorUtility.CopySerialized(source, theme);
                    theme.name = name;
                }
                Write(theme, PaletteFor(name));
                written++;
            }
            AssetDatabase.SaveAssets();
            return $"sample themes: {created} created, {written} written.";
        }

        private static Palette PaletteFor(string name)
        {
            switch (name)
            {
                case Ember: return EmberPalette();
                case Glacier: return GlacierPalette();
                case HighContrast: return HighContrastPalette();
                default: return ParchmentPalette();
            }
        }

        // Warm dark: charcoal-brown surfaces, copper accent.
        private static Palette EmberPalette()
        {
            var p = new Palette { PrimaryHover = Hex(0xFFA266), PrimaryPressed = Hex(0xE07428) };
            p.Set(InventoryThemeColor.Window, 0x120B09).Set(InventoryThemeColor.Surface, 0x1E1512).Set(InventoryThemeColor.SurfaceRaised, 0x302219)
             .Set(InventoryThemeColor.EmptyCell, 0x171009).Set(InventoryThemeColor.Rule, 0xF2DCC8, 0.12f).Set(InventoryThemeColor.Dim, 0x000000, 0.88f)
             .Set(InventoryThemeColor.Shade, 0x000000)
             .Set(InventoryThemeColor.TextPrimary, 0xF4E6D8).Set(InventoryThemeColor.TextSecondary, 0xAE9A89).Set(InventoryThemeColor.OnAccent, 0x1A0F0A)
             .Set(InventoryThemeColor.Accent, 0xFF8A3D).Set(InventoryThemeColor.Gain, 0x8CC56B).Set(InventoryThemeColor.Loss, 0xEA6A5E)
             .Set(InventoryThemeColor.Info, 0x7DB4D4).Set(InventoryThemeColor.Destructive, 0xEA6A5E).Set(InventoryThemeColor.Enchant, 0x86C1DE)
             .Set(InventoryThemeColor.GemFallback, 0x86C1DE).Set(InventoryThemeColor.FocusFrame, 0xFF8A3D)
             .Set(InventoryThemeColor.HotbarEquippedEdge, 0xFF8A3D).Set(InventoryThemeColor.HotbarActiveEdge, 0xFF8A3D)
             .Set(InventoryThemeColor.EmptySlotAccent, 0x302219, 0.6f)
             .Set(InventoryThemeColor.RarityCommon, 0xB3A597).Set(InventoryThemeColor.RarityUncommon, 0x8CC56B).Set(InventoryThemeColor.RarityRare, 0x7DB4D4)
             .Set(InventoryThemeColor.RarityEpic, 0xC795EC).Set(InventoryThemeColor.RarityLegendary, 0xFFB347);
            return p;
        }

        // Cool dark: slate-blue surfaces, ice accent.
        private static Palette GlacierPalette()
        {
            var p = new Palette { PrimaryHover = Hex(0xA3E2FA), PrimaryPressed = Hex(0x5CC2EA) };
            p.Set(InventoryThemeColor.Window, 0x0A0F14).Set(InventoryThemeColor.Surface, 0x121A22).Set(InventoryThemeColor.SurfaceRaised, 0x1F2C39)
             .Set(InventoryThemeColor.EmptyCell, 0x0E151C).Set(InventoryThemeColor.Rule, 0xD6E6F2, 0.12f).Set(InventoryThemeColor.Dim, 0x000000, 0.88f)
             .Set(InventoryThemeColor.Shade, 0x000000)
             .Set(InventoryThemeColor.TextPrimary, 0xE6F0F7).Set(InventoryThemeColor.TextSecondary, 0x91A3B0).Set(InventoryThemeColor.OnAccent, 0x06121A)
             .Set(InventoryThemeColor.Accent, 0x7FD4F5).Set(InventoryThemeColor.Gain, 0x6FCF97).Set(InventoryThemeColor.Loss, 0xF07575)
             .Set(InventoryThemeColor.Info, 0x9DB8FF).Set(InventoryThemeColor.Destructive, 0xF07575).Set(InventoryThemeColor.Enchant, 0xB9A6FF)
             .Set(InventoryThemeColor.GemFallback, 0x9DB8FF).Set(InventoryThemeColor.FocusFrame, 0x7FD4F5)
             .Set(InventoryThemeColor.HotbarEquippedEdge, 0x7FD4F5).Set(InventoryThemeColor.HotbarActiveEdge, 0x7FD4F5)
             .Set(InventoryThemeColor.EmptySlotAccent, 0x1F2C39, 0.6f)
             .Set(InventoryThemeColor.RarityCommon, 0xA7B3BD).Set(InventoryThemeColor.RarityUncommon, 0x6FCF97).Set(InventoryThemeColor.RarityRare, 0x7FB2F5)
             .Set(InventoryThemeColor.RarityEpic, 0xB9A6FF).Set(InventoryThemeColor.RarityLegendary, 0xF5C26B);
            return p;
        }

        // Accessibility: black and near-black surfaces, white text, a strong yellow accent, brighter rules.
        private static Palette HighContrastPalette()
        {
            var p = new Palette { PrimaryHover = Hex(0xFFF066), PrimaryPressed = Hex(0xE6CF00) };
            p.Set(InventoryThemeColor.Window, 0x000000).Set(InventoryThemeColor.Surface, 0x0D0D0D).Set(InventoryThemeColor.SurfaceRaised, 0x2B2B2B)
             .Set(InventoryThemeColor.EmptyCell, 0x080808).Set(InventoryThemeColor.Rule, 0xFFFFFF, 0.4f).Set(InventoryThemeColor.Dim, 0x000000, 0.92f)
             .Set(InventoryThemeColor.Shade, 0x000000)
             .Set(InventoryThemeColor.TextPrimary, 0xFFFFFF).Set(InventoryThemeColor.TextSecondary, 0xD4D4D4).Set(InventoryThemeColor.OnAccent, 0x000000)
             .Set(InventoryThemeColor.Accent, 0xFFE600).Set(InventoryThemeColor.Gain, 0x4CFF7A).Set(InventoryThemeColor.Loss, 0xFF6B6B)
             .Set(InventoryThemeColor.Info, 0x5CC8FF).Set(InventoryThemeColor.Destructive, 0xFF6B6B).Set(InventoryThemeColor.Enchant, 0x7FE3FF)
             .Set(InventoryThemeColor.GemFallback, 0x7FE3FF).Set(InventoryThemeColor.FocusFrame, 0xFFE600)
             .Set(InventoryThemeColor.HotbarEquippedEdge, 0xFFE600).Set(InventoryThemeColor.HotbarActiveEdge, 0xFFE600)
             .Set(InventoryThemeColor.EmptySlotAccent, 0xFFFFFF, 0.4f)
             .Set(InventoryThemeColor.RarityCommon, 0xE0E0E0).Set(InventoryThemeColor.RarityUncommon, 0x4CFF7A).Set(InventoryThemeColor.RarityRare, 0x5CC8FF)
             .Set(InventoryThemeColor.RarityEpic, 0xE39BFF).Set(InventoryThemeColor.RarityLegendary, 0xFFB000);
            return p;
        }

        // Light test theme: aged-paper surfaces (not near-white, so there is no glare), dark ink text, deep ochre accent.
        // The shade is a dark ink, not black.
        private static Palette ParchmentPalette()
        {
            var p = new Palette { PrimaryHover = Hex(0x955812), PrimaryPressed = Hex(0x63390A) };
            p.Set(InventoryThemeColor.Window, 0xDCCFB4).Set(InventoryThemeColor.Surface, 0xD2C4A6).Set(InventoryThemeColor.SurfaceRaised, 0xBFAE8B)
             .Set(InventoryThemeColor.EmptyCell, 0xD6C9AD).Set(InventoryThemeColor.Rule, 0x2A2118, 0.25f).Set(InventoryThemeColor.Dim, 0x1A140C, 0.6f)
             .Set(InventoryThemeColor.Shade, 0x3A3024)
             .Set(InventoryThemeColor.TextPrimary, 0x1C150E).Set(InventoryThemeColor.TextSecondary, 0x4A3F33).Set(InventoryThemeColor.OnAccent, 0xFBF6EC)
             .Set(InventoryThemeColor.Accent, 0x7A4509).Set(InventoryThemeColor.Gain, 0x245A1C).Set(InventoryThemeColor.Loss, 0x8E271E)
             .Set(InventoryThemeColor.Info, 0x1D5070).Set(InventoryThemeColor.Destructive, 0x8E271E).Set(InventoryThemeColor.Enchant, 0x2B4F7C)
             .Set(InventoryThemeColor.GemFallback, 0x2B4F7C).Set(InventoryThemeColor.FocusFrame, 0x7A4509)
             .Set(InventoryThemeColor.HotbarEquippedEdge, 0x7A4509).Set(InventoryThemeColor.HotbarActiveEdge, 0x7A4509)
             .Set(InventoryThemeColor.EmptySlotAccent, 0x6E604A, 0.8f)
             .Set(InventoryThemeColor.RarityCommon, 0x584C3E).Set(InventoryThemeColor.RarityUncommon, 0x245A1C).Set(InventoryThemeColor.RarityRare, 0x1D5070)
             .Set(InventoryThemeColor.RarityEpic, 0x5A2A7E).Set(InventoryThemeColor.RarityLegendary, 0x864407);
            return p;
        }

        private static void Write(InventoryUITheme theme, Palette palette)
        {
            foreach (KeyValuePair<InventoryThemeColor, Color> pair in palette.Colors) SetRole(theme, pair.Key, pair.Value);
            var so = new SerializedObject(theme);
            Color accent = palette.Colors[InventoryThemeColor.Accent];
            Color surface = palette.Colors[InventoryThemeColor.Surface];
            Color raised = palette.Colors[InventoryThemeColor.SurfaceRaised];
            Color gain = palette.Colors[InventoryThemeColor.Gain];
            Color loss = palette.Colors[InventoryThemeColor.Loss];
            SetButtons(so, "primaryButtonColors", accent, palette.PrimaryHover, palette.PrimaryPressed, surface);
            SetButtons(so, "positiveButtonColors", gain, Color.Lerp(gain, Color.white, 0.15f), Color.Lerp(gain, Color.black, 0.2f), surface);
            SetButtons(so, "neutralButtonColors", surface, raised, Color.Lerp(surface, Color.black, 0.3f), surface);
            SetButtons(so, "destructiveButtonColors", loss, Color.Lerp(loss, Color.white, 0.15f), Color.Lerp(loss, Color.black, 0.2f), surface);
            so.FindProperty("durabilityLowColor").colorValue = loss;
            so.FindProperty("durabilityMidColor").colorValue = accent;
            so.FindProperty("durabilityHighColor").colorValue = gain;
            so.FindProperty("hoverSlotColor").colorValue = raised;
            Color muted = palette.Colors[InventoryThemeColor.TextSecondary];
            so.FindProperty("disabledSlotColor").colorValue = new Color(muted.r, muted.g, muted.b, 0.45f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
        }

        /// <summary>Writes one role through serialisation so the change is saved and undoable in the editor.</summary>
        public static void SetRole(InventoryUITheme theme, InventoryThemeColor role, Color value)
        {
            string property = PropertyOf(role);
            if (property == null) return;
            var so = new SerializedObject(theme);
            so.FindProperty(property).colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The serialised field behind a role.</summary>
        public static string PropertyOf(InventoryThemeColor role)
        {
            switch (role)
            {
                case InventoryThemeColor.Window: return "windowColor";
                case InventoryThemeColor.Surface: return "surfaceColor";
                case InventoryThemeColor.SurfaceRaised: return "surfaceRaisedColor";
                case InventoryThemeColor.EmptyCell: return "emptyCellColor";
                case InventoryThemeColor.Rule: return "ruleColor";
                case InventoryThemeColor.Dim: return "dimColor";
                case InventoryThemeColor.Shade: return "shadeColor";
                case InventoryThemeColor.TextPrimary: return "textPrimaryColor";
                case InventoryThemeColor.TextSecondary: return "textSecondaryColor";
                case InventoryThemeColor.OnAccent: return "onAccentTextColor";
                case InventoryThemeColor.Accent: return "accentColor";
                case InventoryThemeColor.Gain: return "gainColor";
                case InventoryThemeColor.Loss: return "lossColor";
                case InventoryThemeColor.Info: return "infoColor";
                case InventoryThemeColor.Destructive: return "destructiveColor";
                case InventoryThemeColor.Enchant: return "enchantColor";
                case InventoryThemeColor.GemFallback: return "gemFallbackColor";
                case InventoryThemeColor.FocusFrame: return "focusFrameColor";
                case InventoryThemeColor.HotbarEquippedEdge: return "hotbarEquippedEdgeColor";
                case InventoryThemeColor.HotbarActiveEdge: return "hotbarActiveEdgeColor";
                case InventoryThemeColor.EmptySlotAccent: return "emptySlotAccentColor";
                case InventoryThemeColor.RarityCommon: return "commonColor";
                case InventoryThemeColor.RarityUncommon: return "uncommonColor";
                case InventoryThemeColor.RarityRare: return "rareColor";
                case InventoryThemeColor.RarityEpic: return "epicColor";
                case InventoryThemeColor.RarityLegendary: return "legendaryColor";
                default: return null;
            }
        }

        private static void SetButtons(SerializedObject so, string property, Color normal, Color highlighted, Color pressed, Color surface)
        {
            SerializedProperty block = so.FindProperty(property);
            block.FindPropertyRelative("m_NormalColor").colorValue = normal;
            block.FindPropertyRelative("m_HighlightedColor").colorValue = highlighted;
            block.FindPropertyRelative("m_PressedColor").colorValue = pressed;
            block.FindPropertyRelative("m_SelectedColor").colorValue = highlighted;
            block.FindPropertyRelative("m_DisabledColor").colorValue = new Color(surface.r, surface.g, surface.b, 0.45f);
        }

        private static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }
}
