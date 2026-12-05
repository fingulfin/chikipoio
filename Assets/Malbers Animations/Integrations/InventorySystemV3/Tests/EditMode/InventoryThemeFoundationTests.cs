using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Theme surface/typography tokens, the QuestForge-style theme asset, generated shape sprites, and the pure logic
    /// behind the themed widgets (tally pill, hold button, prompt bar, diamond trail, focus frame).
    /// </summary>
    public sealed class InventoryThemeFoundationTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void FieldTheme_KeepsItsExistingPresentationValues()
        {
            var field = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.FieldThemePath);
            Assert.That(field, Is.Not.Null);

            AssertColor(field.HoverSlotColor, new Color(0.18f, 0.48f, 0.5f, 1f));
            AssertColor(field.GetRarityColor(InventoryItemRarity.Common), new Color(0.32f, 0.72f, 0.66f, 1f));
            AssertColor(field.GetRarityColor(InventoryItemRarity.Legendary), new Color(0.9f, 0.65f, 0.28f, 1f));
            AssertColor(field.GetButtonColors(InventoryButtonRole.Destructive).normalColor, new Color(0.687f, 0.105f, 0.133f, 1f));
            Assert.That(field.SlotBackground, Is.Not.Null);
            Assert.That(field.SelectionCorners, Is.Not.Null);

            // New tokens default to the current field palette and no themed font, so existing screens are unaffected.
            AssertColor(field.AccentColor, new Color(0.208f, 0.784f, 0.702f, 1f));
            AssertColor(field.WindowColor, new Color(0.035f, 0.098f, 0.137f, 1f));
            Assert.That(field.FontAsset, Is.Null);
        }

        [Test]
        public void QuestForgeTheme_UsesTheJournalPaletteAndOnlyV3OwnedAssets()
        {
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            Assert.That(theme, Is.Not.Null, "Run Tools > Malbers Animations > Inventory V3 > Maintenance > Build QuestForge Theme Assets.");

            AssertColor(theme.WindowColor, InventoryV3QuestForgeThemeAssets.Ink);
            AssertColor(theme.SurfaceColor, InventoryV3QuestForgeThemeAssets.Slate);
            AssertColor(theme.SurfaceRaisedColor, InventoryV3QuestForgeThemeAssets.SlateLift);
            AssertColor(theme.TextPrimaryColor, InventoryV3QuestForgeThemeAssets.Parchment);
            AssertColor(theme.TextSecondaryColor, InventoryV3QuestForgeThemeAssets.Muted);
            AssertColor(theme.AccentColor, InventoryV3QuestForgeThemeAssets.Gold);
            AssertColor(theme.FocusFrameColor, InventoryV3QuestForgeThemeAssets.Gold);
            AssertColor(theme.GainColor, InventoryV3QuestForgeThemeAssets.Gain);
            AssertColor(theme.LossColor, InventoryV3QuestForgeThemeAssets.Loss);
            Assert.That(theme.TypeScale.heading, Is.EqualTo(52f));
            Assert.That(theme.TypeScale.eyebrowSpacing, Is.EqualTo(28f));

            Assert.That(theme.FontAsset, Is.Not.Null);
            Assert.That(theme.FontAsset.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic));
            Assert.That(new[] { theme.DiamondFilled, theme.DiamondOutline, theme.DiamondDashed, theme.DiamondCheck,
                theme.Chevron, theme.DottedLine, theme.Pill, theme.FocusFrame }, Has.None.Null);

            string[] dependencies = AssetDatabase.GetDependencies(InventoryV3QuestForgeThemeAssets.ThemePath, true);
            Assert.That(dependencies.Where(path => path.Contains("Malbers Quest Forge")), Is.Empty,
                "The V3 theme must never depend on QuestForge assets.");
            Assert.That(AssetDatabase.LoadAssetAtPath<TextAsset>(InventoryV3QuestForgeThemeAssets.StyleFolder + "/LICENSE-Roboto.txt"),
                Is.Not.Null, "The bundled font must ship with its licence.");
        }

        [Test]
        public void ThemeValidation_ReportsNoIssuesForTheShippedThemes()
        {
            foreach (string path in new[] { InventoryV3QuestForgeThemeAssets.FieldThemePath, InventoryV3QuestForgeThemeAssets.ThemePath })
            {
                InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(
                    AssetDatabase.LoadAssetAtPath<InventoryUITheme>(path));
                Assert.That(result.ErrorCount + result.WarningCount + result.RecommendationCount, Is.Zero, path);
            }
        }

        [Test]
        public void ThemeValidation_WarnsWhenTheFocusFrameIsNearlyInvisible()
        {
            var theme = Track(ScriptableObject.CreateInstance<InventoryUITheme>());
            var so = new SerializedObject(theme);
            so.FindProperty("focusFrameColor").colorValue = new Color(1f, 1f, 1f, 0.05f);
            so.ApplyModifiedPropertiesWithoutUndo();

            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(theme);

            Assert.That(result.WarningCount, Is.EqualTo(1));
        }

        [Test]
        public void ShapeGeometry_MatchesTheIntendedSilhouettes()
        {
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondFilled, 0.5f, 0.5f), Is.True);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondFilled, 0.05f, 0.05f), Is.False);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondOutline, 0.5f, 0.5f), Is.False, "Outline is hollow.");
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondOutline, 0.5f, 0.1f), Is.True);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondCheck, 0.44f, 0.35f), Is.False, "The tick is cut out.");
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DiamondCheck, 0.5f, 0.75f), Is.True);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.Pill, 0.5f, 0.5f), Is.True);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.Pill, 0.02f, 0.02f), Is.False);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.FocusFrame, 0.5f, 0.5f), Is.False, "Frame centre is open.");
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DottedLine, 0.5f, 0.9f), Is.True);
            Assert.That(InventoryThemeShapes.Contains(InventoryThemeShape.DottedLine, 0.5f, 0.1f), Is.False);

            // Walk the upper-right edge inside the outline band (|u-.5|+|v-.5| = 0.42): dashes must alternate.
            int dashTransitions = 0;
            bool previous = InventoryThemeShapes.Contains(InventoryThemeShape.DiamondDashed, 0.5f, 0.92f);
            for (int i = 1; i <= 60; i++)
            {
                float a = 0.42f * i / 60f;
                bool current = InventoryThemeShapes.Contains(InventoryThemeShape.DiamondDashed, 0.5f + a, 0.5f + 0.42f - a);
                if (current != previous) dashTransitions++;
                previous = current;
            }
            Assert.That(dashTransitions, Is.GreaterThanOrEqualTo(2), "The dashed outline alternates along an edge.");
        }

        [Test]
        public void GeneratedSprites_UseSpriteImportSettingsAndSliceBorders()
        {
            foreach (InventoryThemeShape shape in System.Enum.GetValues(typeof(InventoryThemeShape)))
            {
                string path = InventoryV3QuestForgeThemeAssets.SpritePath(shape);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.wrapMode, Is.EqualTo(InventoryThemeShapes.Repeats(shape) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp), path);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.That(sprite.border, Is.EqualTo(InventoryThemeShapes.GetBorder(shape)), path);
                Assert.That((int)sprite.rect.width, Is.EqualTo(InventoryThemeShapes.GetSize(shape).x), path);
            }
        }

        [Test]
        public void TallyPill_ShowsBothNumbersAndColoursByState()
        {
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            var go = Track(new GameObject("Tally", typeof(RectTransform), typeof(Image)));
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            text.transform.SetParent(go.transform, false);
            var pill = go.AddComponent<InventoryTallyPill>();
            pill.Configure(theme, go.GetComponent<Image>(), text.GetComponent<TextMeshProUGUI>());

            pill.SetTally(3, 4);
            Assert.That(pill.Text, Is.EqualTo("3 / 4"));
            Assert.That(pill.IsSatisfied, Is.False);
            AssertColor(text.GetComponent<TextMeshProUGUI>().color, theme.LossColor);
            Assert.That(go.GetComponent<Image>().color.a, Is.EqualTo(InventoryTallyPill.BackgroundAlpha).Within(0.001f));
            Assert.That(go.GetComponent<Image>().sprite, Is.SameAs(theme.Pill));

            pill.SetTally(4, 4);
            Assert.That(pill.IsSatisfied, Is.True);
            AssertColor(text.GetComponent<TextMeshProUGUI>().color, theme.AccentColor);
            Assert.That(InventoryTallyPill.Format(-2, 5), Is.EqualTo("0 / 5"));
        }

        [Test]
        public void HoldProgress_CompletesOnceAfterTheDurationAndResetsOnCancel()
        {
            var hold = new InventoryHoldProgress(0.9f);
            Assert.That(hold.Tick(1f), Is.False, "Not holding yet.");

            hold.Begin(10f);
            Assert.That(hold.Tick(10.45f), Is.False);
            Assert.That(hold.Progress, Is.EqualTo(0.5f).Within(0.001f));
            hold.Cancel();
            Assert.That(hold.IsHolding, Is.False);
            Assert.That(hold.Progress, Is.Zero);

            hold.Begin(20f);
            Assert.That(hold.Tick(20.95f), Is.True);
            Assert.That(hold.Tick(21.5f), Is.False, "Completion fires exactly once.");

            var instant = new InventoryHoldProgress(0f);
            instant.Begin(0f);
            Assert.That(instant.Tick(0f), Is.True);
        }

        [Test]
        public void PromptBar_ResolvesGlyphsAndChipColoursPerDevice()
        {
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            var craft = new InventoryPromptEntry("craft", "Hold to craft", "Enter", "A", InventoryPromptGlyphStyle.FaceSouth);
            var padOnly = new InventoryPromptEntry("tabs", "Tabs", null, "LB RB", InventoryPromptGlyphStyle.Shoulder);

            Assert.That(InventoryPromptBar.ResolveGlyph(craft, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("Enter"));
            Assert.That(InventoryPromptBar.ResolveGlyph(craft, InventoryInputDeviceMode.Gamepad), Is.EqualTo("A"));
            Assert.That(InventoryPromptBar.ResolveGlyph(padOnly, InventoryInputDeviceMode.KeyboardMouse), Is.EqualTo("LB RB"),
                "A missing keyboard glyph falls back to the gamepad glyph.");
            AssertColor(InventoryPromptBar.ResolveChipColor(theme, InventoryPromptGlyphStyle.FaceSouth, InventoryInputDeviceMode.Gamepad), theme.GainColor);
            AssertColor(InventoryPromptBar.ResolveChipColor(theme, InventoryPromptGlyphStyle.FaceNorth, InventoryInputDeviceMode.Gamepad), theme.AccentColor);
            AssertColor(InventoryPromptBar.ResolveChipColor(theme, InventoryPromptGlyphStyle.FaceSouth, InventoryInputDeviceMode.KeyboardMouse),
                theme.TextPrimaryColor, "Keyboard glyphs are neutral key caps.");
        }

        [Test]
        public void DiamondTrail_ClassifiesNodesAndMilestones()
        {
            Assert.That(InventoryDiamondTrail.GetNodeState(0, 2), Is.EqualTo(InventoryTrailNodeState.Reached));
            Assert.That(InventoryDiamondTrail.GetNodeState(2, 2), Is.EqualTo(InventoryTrailNodeState.Reached));
            Assert.That(InventoryDiamondTrail.GetNodeState(3, 2), Is.EqualTo(InventoryTrailNodeState.Next));
            Assert.That(InventoryDiamondTrail.GetNodeState(4, 2), Is.EqualTo(InventoryTrailNodeState.Ahead));
            Assert.That(InventoryDiamondTrail.GetNodeState(0, -1), Is.EqualTo(InventoryTrailNodeState.Next));
            Assert.That(InventoryDiamondTrail.IsMilestone(6, new[] { 3, 6, 9 }), Is.True);
            Assert.That(InventoryDiamondTrail.IsMilestone(5, new[] { 3, 6, 9 }), Is.False);
            Assert.That(InventoryDiamondTrail.NodePosition(0, 11), Is.Zero);
            Assert.That(InventoryDiamondTrail.NodePosition(10, 11), Is.EqualTo(1f));
            Assert.That(InventoryDiamondTrail.NodePosition(0, 1), Is.EqualTo(0.5f));
        }

        [Test]
        public void FocusFramePulse_StaysBetweenTheThemeMinimumAndFullAlpha()
        {
            float lowest = 1f, highest = 0f;
            for (int i = 0; i < 200; i++)
            {
                float alpha = InventoryFocusFrame.PulseAlpha(i * 0.013f, 0.6f, 6f);
                lowest = Mathf.Min(lowest, alpha);
                highest = Mathf.Max(highest, alpha);
            }

            Assert.That(lowest, Is.GreaterThanOrEqualTo(0.6f - 0.0001f));
            Assert.That(lowest, Is.LessThan(0.62f));
            Assert.That(highest, Is.LessThanOrEqualTo(1f));
            Assert.That(highest, Is.GreaterThan(0.98f));
            Assert.That(InventoryFocusFrame.PulseAlpha(3f, 0.6f, 0f), Is.EqualTo(1f), "Zero speed disables the pulse.");
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private static void AssertColor(Color actual, Color expected, string message = null)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.004f), message);
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.004f), message);
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.004f), message);
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.004f), message);
        }
    }
}
