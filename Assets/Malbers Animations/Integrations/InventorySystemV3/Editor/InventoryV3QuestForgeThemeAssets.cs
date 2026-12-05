using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Creates the QuestForge-style theme and the V3-owned assets it uses: generated shape sprites, a Roboto Bold
    /// Italic TextMeshPro font asset, and the theme asset itself. Values are copied from the QuestForge journal
    /// palette; nothing references QuestForge assets, so V3 keeps working when QuestForge is removed.
    /// Every step is idempotent: existing assets are reused and only missing or changed content is written.
    /// </summary>
    public static class InventoryV3QuestForgeThemeAssets
    {
        public static readonly string Root = InventoryV3PackagePaths.Root;
        public static readonly string StyleFolder = Root + "/UI/QuestForgeStyle";
        public static readonly string ThemePath = Root + "/Data/Themes/InventoryV3QuestForgeTheme.asset";
        public static readonly string FieldThemePath = Root + "/Data/Themes/InventoryV3FieldTheme.asset";
        public static readonly string FontSourcePath = StyleFolder + "/Roboto-BoldItalic.ttf";
        public static readonly string FontAssetPath = StyleFolder + "/InventoryV3 Roboto-BoldItalic SDF.asset";

        // QuestForge journal palette.
        public static readonly Color Ink = Hex(0x0B0C0F);
        public static readonly Color Slate = Hex(0x17191F);
        public static readonly Color SlateLift = Hex(0x262A36);
        public static readonly Color Parchment = Hex(0xECE6D6);
        public static readonly Color Muted = Hex(0x8E8B82);
        public static readonly Color Gold = Hex(0xFFD940);
        public static readonly Color Gain = Hex(0x70C266);
        public static readonly Color Loss = Hex(0xDB6654);
        public static readonly Color Sky = Hex(0x6FB3C9);
        public static readonly Color Rule = new Color(0.925f, 0.902f, 0.839f, 0.12f);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.9f);

        public static string SpritePath(InventoryThemeShape shape) => $"{StyleFolder}/InventoryV3_{shape}.png";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Build QuestForge Theme Assets")]
        private static void BuildFromMenu()
        {
            string report = EnsureAll();
            Debug.Log("[Inventory V3] " + report);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<InventoryUITheme>(ThemePath));
        }

        /// <summary>Creates or refreshes every asset. Returns a one-line summary of what changed.</summary>
        public static string EnsureAll()
        {
            if (!AssetDatabase.IsValidFolder(StyleFolder))
                throw new InvalidOperationException($"'{StyleFolder}' is missing. It must contain Roboto-BoldItalic.ttf.");

            int spritesWritten = EnsureSprites();
            bool fontCreated = EnsureFontAsset(out TMP_FontAsset font);
            bool themeCreated = EnsureTheme(font);
            AssetDatabase.SaveAssets();
            return $"QuestForge theme assets ready: {spritesWritten} sprite(s) written, font asset {(fontCreated ? "created" : "reused")}, theme {(themeCreated ? "created" : "kept")}.";
        }

        public static int EnsureSprites()
        {
            int written = 0;
            foreach (InventoryThemeShape shape in Enum.GetValues(typeof(InventoryThemeShape)))
            {
                string path = SpritePath(shape);
                Vector2Int size = InventoryThemeShapes.GetSize(shape);
                var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                texture.SetPixels32(InventoryThemeShapes.Rasterize(shape));
                texture.Apply(false);
                byte[] png = texture.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(texture);

                string fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath) || !File.ReadAllBytes(fullPath).SequenceEqual(png))
                {
                    File.WriteAllBytes(fullPath, png);
                    written++;
                }

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ConfigureImporter(path, shape);
            }

            return written;
        }

        private static void ConfigureImporter(string path, InventoryThemeShape shape)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool repeat = InventoryThemeShapes.Repeats(shape);
            Vector4 border = InventoryThemeShapes.GetBorder(shape);
            bool changed = importer.textureType != TextureImporterType.Sprite ||
                           settings.spriteMode != (int)SpriteImportMode.Single ||
                           settings.spriteMeshType != SpriteMeshType.FullRect ||
                           settings.spriteBorder != border ||
                           !importer.alphaIsTransparency || importer.mipmapEnabled ||
                           importer.textureCompression != TextureImporterCompression.Uncompressed ||
                           importer.filterMode != FilterMode.Bilinear ||
                           importer.wrapMode != (repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);
            if (!changed) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        public static bool EnsureFontAsset(out TMP_FontAsset fontAsset)
        {
            fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (fontAsset != null) return false;

            Font source = AssetDatabase.LoadAssetAtPath<Font>(FontSourcePath);
            if (source == null) throw new InvalidOperationException($"Font source '{FontSourcePath}' is missing.");

            fontAsset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            fontAsset.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

            Texture2D atlas = fontAsset.atlasTextures[0];
            atlas.name = fontAsset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, fontAsset);

            Material material = fontAsset.material;
            material.name = fontAsset.name + " Material";
            if (material.HasProperty("_WeightBold")) material.SetFloat("_WeightBold", 0.75f);
            AssetDatabase.AddObjectToAsset(material, fontAsset);

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);
            fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            return true;
        }

        /// <summary>
        /// Creates the QuestForge theme if it is missing. An existing theme keeps every value (customers may have edited
        /// it); only missing sprites and a missing font are filled in. Use <see cref="ResetTheme"/> to restore the values.
        /// </summary>
        public static bool EnsureTheme(TMP_FontAsset font)
        {
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(ThemePath);
            bool created = theme == null;
            if (created)
            {
                theme = ScriptableObject.CreateInstance<InventoryUITheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
                WriteQuestForgeValues(theme, font);
                return true;
            }

            FillMissingAssets(theme, font);
            return false;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Reset QuestForge Theme")]
        private static void ResetFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset QuestForge Theme",
                    "Restore every value of the shipped QuestForge theme? Changes made to that asset are lost. Themes made with " +
                    "Create my theme are not touched.", "Reset", "Cancel")) return;
            Debug.Log("[Inventory V3] " + ResetTheme());
        }

        /// <summary>Restores every QuestForge theme value on purpose. Returns a one-line summary.</summary>
        public static string ResetTheme()
        {
            EnsureFontAsset(out TMP_FontAsset font);
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(ThemePath);
            if (theme == null)
            {
                EnsureTheme(font);
                AssetDatabase.SaveAssets();
                return "QuestForge theme created.";
            }
            WriteQuestForgeValues(theme, font);
            AssetDatabase.SaveAssets();
            return "QuestForge theme reset to its shipped values.";
        }

        /// <summary>Sets a missing slot sprite, shape sprite, or font from the QuestForge assets. Colours are never changed.</summary>
        public static int FillMissingAssets(InventoryUITheme theme, TMP_FontAsset font)
        {
            var so = new SerializedObject(theme);
            int filled = 0;
            var field = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(FieldThemePath);
            if (field != null)
            {
                filled += FillObject(so, "slotBackground", field.SlotBackground);
                filled += FillObject(so, "selectionCorners", field.SelectionCorners);
            }
            filled += FillObject(so, "fontAsset", font);
            foreach (KeyValuePair<InventoryThemeShape, string> pair in ShapeProperties)
                filled += FillObject(so, pair.Value, AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(pair.Key)));
            if (filled == 0) return 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
            return filled;
        }

        private static int FillObject(SerializedObject so, string property, UnityEngine.Object value)
        {
            SerializedProperty target = so.FindProperty(property);
            if (target == null || target.objectReferenceValue != null || value == null) return 0;
            target.objectReferenceValue = value;
            return 1;
        }

        private static readonly Dictionary<InventoryThemeShape, string> ShapeProperties = new Dictionary<InventoryThemeShape, string>
        {
            { InventoryThemeShape.DiamondFilled, "diamondFilled" },
            { InventoryThemeShape.DiamondOutline, "diamondOutline" },
            { InventoryThemeShape.DiamondDashed, "diamondDashed" },
            { InventoryThemeShape.DiamondCheck, "diamondCheck" },
            { InventoryThemeShape.Chevron, "chevron" },
            { InventoryThemeShape.DottedLine, "dottedLine" },
            { InventoryThemeShape.Pill, "pill" },
            { InventoryThemeShape.FocusFrame, "focusFrame" }
        };

        /// <summary>Writes the QuestForge journal palette, font, type scale, and sprites into <paramref name="theme"/>.</summary>
        public static void WriteQuestForgeValues(InventoryUITheme theme, TMP_FontAsset font)
        {
            var field = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(FieldThemePath);
            var so = new SerializedObject(theme);

            // Slot artwork is shared with the field theme so slots keep their shape; only colours change.
            if (field != null)
            {
                SetObject(so, "slotBackground", field.SlotBackground);
                SetObject(so, "selectionCorners", field.SelectionCorners);
            }

            SetColor(so, "emptySlotColor", Color.white);
            SetColor(so, "hoverSlotColor", SlateLift);
            SetColor(so, "selectedSlotColor", Color.white);
            SetColor(so, "disabledSlotColor", new Color(Muted.r, Muted.g, Muted.b, 0.45f));
            SetColor(so, "emptySlotAccentColor", new Color(SlateLift.r, SlateLift.g, SlateLift.b, 0.6f));
            SetColor(so, "commonColor", Hex(0xA9A496));
            SetColor(so, "uncommonColor", Gain);
            SetColor(so, "rareColor", Sky);
            SetColor(so, "epicColor", Hex(0xB68CF0));
            SetColor(so, "legendaryColor", Hex(0xF2A04A));

            SetButtonColors(so, "primaryButtonColors", Gold, Hex(0xFFE36E), Hex(0xE0BC2A));
            SetButtonColors(so, "positiveButtonColors", Gain, Hex(0x86D07C), Hex(0x5AA652));
            SetButtonColors(so, "neutralButtonColors", Slate, SlateLift, Hex(0x11131A));
            SetButtonColors(so, "destructiveButtonColors", Loss, Hex(0xE5806F), Hex(0xB9503F));

            SetColor(so, "windowColor", Ink);
            SetColor(so, "surfaceColor", Slate);
            SetColor(so, "surfaceRaisedColor", SlateLift);
            SetColor(so, "ruleColor", Rule);
            SetColor(so, "dimColor", Dim);
            SetColor(so, "textPrimaryColor", Parchment);
            SetColor(so, "textSecondaryColor", Muted);
            SetColor(so, "accentColor", Gold);
            SetColor(so, "gainColor", Gain);
            SetColor(so, "lossColor", Loss);
            SetColor(so, "infoColor", Sky);
            SetObject(so, "fontAsset", font);

            SerializedProperty scale = so.FindProperty("typeScale");
            scale.FindPropertyRelative("title").floatValue = 40f;
            scale.FindPropertyRelative("heading").floatValue = 52f;
            scale.FindPropertyRelative("body").floatValue = 23f;
            scale.FindPropertyRelative("row").floatValue = 24f;
            scale.FindPropertyRelative("caption").floatValue = 16f;
            scale.FindPropertyRelative("eyebrow").floatValue = 17f;
            scale.FindPropertyRelative("eyebrowSpacing").floatValue = 28f;
            scale.FindPropertyRelative("tally").floatValue = 22f;

            SetColor(so, "focusFrameColor", Gold);
            so.FindProperty("focusFrameThickness").floatValue = 3f;
            so.FindProperty("focusFramePadding").floatValue = 3f;
            so.FindProperty("focusPulseMinimumAlpha").floatValue = 0.6f;
            so.FindProperty("focusPulseSpeed").floatValue = 6f;

            // Item states: banded durability (loss up to 25%, gold below 75%, gain above), gold equipped edge.
            SetColor(so, "durabilityLowColor", Loss);
            SetColor(so, "durabilityMidColor", Gold);
            SetColor(so, "durabilityHighColor", Gain);
            so.FindProperty("durabilityBanded").boolValue = true;
            SetColor(so, "hotbarEquippedEdgeColor", Gold);
            SetColor(so, "hotbarActiveEdgeColor", Gold);
            SetColor(so, "emptyCellColor", Hex(0x121318));
            SetColor(so, "destructiveColor", Loss);
            SetColor(so, "onAccentTextColor", Ink);
            SetColor(so, "gemFallbackColor", Sky);
            SetColor(so, "enchantColor", Sky);
            SetColor(so, "shadeColor", Color.black);

            foreach (KeyValuePair<InventoryThemeShape, string> pair in ShapeProperties)
                SetObject(so, pair.Value, AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(pair.Key)));

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
        }

        private static void SetColor(SerializedObject so, string property, Color value) => so.FindProperty(property).colorValue = value;
        private static void SetObject(SerializedObject so, string property, UnityEngine.Object value) => so.FindProperty(property).objectReferenceValue = value;

        private static void SetButtonColors(SerializedObject so, string property, Color normal, Color highlighted, Color pressed)
        {
            SerializedProperty block = so.FindProperty(property);
            block.FindPropertyRelative("m_NormalColor").colorValue = normal;
            block.FindPropertyRelative("m_HighlightedColor").colorValue = highlighted;
            block.FindPropertyRelative("m_PressedColor").colorValue = pressed;
            block.FindPropertyRelative("m_SelectedColor").colorValue = highlighted;
            block.FindPropertyRelative("m_DisabledColor").colorValue = new Color(Slate.r, Slate.g, Slate.b, 0.45f);
            block.FindPropertyRelative("m_ColorMultiplier").floatValue = 1f;
            block.FindPropertyRelative("m_FadeDuration").floatValue = 0.1f;
        }

        private static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
