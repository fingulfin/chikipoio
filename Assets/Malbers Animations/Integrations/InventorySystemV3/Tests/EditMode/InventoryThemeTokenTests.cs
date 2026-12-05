using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryThemeTokenTests
    {
        private const string RuntimeUiFolder = "Assets/Malbers Animations/Integrations/InventorySystemV3/Runtime/UI";
        private const string QuestForgeThemePath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Themes/InventoryV3QuestForgeTheme.asset";

        // Files allowed to hold literal colours: the theme itself (its defaults), the kit's no-theme fallback palette, the
        // shape generator (alpha masks), and the v1-only presentation that the frozen v1 prefab serialises. The station
        // window builder keeps its fallbacks until it moves onto the kit.
        private static readonly string[] Allowed =
        {
            "InventoryUITheme.cs", "InventoryUIKitPalette.cs", "InventoryThemeShapes.cs", "InventoryFeatureShowcaseController.cs",
            "InventoryTabController.cs", "InventoryVendorPriceListView.cs", "InventoryNotificationManager.cs"
        };

        private static readonly Regex LiteralColour = new Regex(
            @"new Color(?:32)?\(\s*(?<r>[0-9.]+)f?\s*,\s*(?<g>[0-9.]+)f?\s*,\s*(?<b>[0-9.]+)f?", RegexOptions.CultureInvariant);

        [Test]
        public void RuntimeUi_TakesItsColoursFromTheTheme()
        {
            string root = Path.GetFullPath(RuntimeUiFolder);
            var offenders = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(file => !Allowed.Contains(Path.GetFileName(file)))
                .SelectMany(file => LiteralColour.Matches(File.ReadAllText(file)).Cast<Match>()
                    .Where(match => !IsNeutral(match))
                    .Select(match => Path.GetFileName(file) + ": " + match.Value))
                .ToArray();
            Assert.That(offenders, Is.Empty, "Use InventoryUITheme tokens instead of literal colours:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void DurabilityColour_BlendsByDefaultAndBandsWhenAsked()
        {
            var theme = ScriptableObject.CreateInstance<InventoryUITheme>();
            try
            {
                Assert.That(theme.GetDurabilityColor(0f), Is.EqualTo(theme.DurabilityLowColor));
                Assert.That(theme.GetDurabilityColor(1f), Is.EqualTo(theme.DurabilityHighColor));
                Assert.That(theme.GetDurabilityColor(0.5f), Is.EqualTo(Color.Lerp(theme.DurabilityLowColor, theme.DurabilityHighColor, 0.5f)));
            }
            finally
            {
                Object.DestroyImmediate(theme);
            }

            var questForge = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(QuestForgeThemePath);
            Assert.That(questForge, Is.Not.Null);
            Assert.That(questForge.GetDurabilityColor(0.2f), Is.EqualTo(questForge.LossColor), "At or below 25% is loss.");
            Assert.That(questForge.GetDurabilityColor(0.5f), Is.EqualTo(questForge.AccentColor), "Between the bands is gold.");
            Assert.That(questForge.GetDurabilityColor(0.9f), Is.EqualTo(questForge.GainColor), "At or above 75% is gain.");
            Assert.That(questForge.HotbarEquippedEdgeColor, Is.EqualTo(questForge.AccentColor));
        }

        // White or black with any alpha is neutral tinting, not a palette colour.
        private static bool IsNeutral(Match match)
        {
            float r = Parse(match.Groups["r"].Value), g = Parse(match.Groups["g"].Value), b = Parse(match.Groups["b"].Value);
            bool white = r >= 0.999f && g >= 0.999f && b >= 0.999f || r >= 254f && g >= 254f && b >= 254f;
            bool black = r <= 0.001f && g <= 0.001f && b <= 0.001f;
            return white || black;
        }

        private static float Parse(string value) => float.Parse(value.TrimEnd('f'), CultureInfo.InvariantCulture);
    }
}
