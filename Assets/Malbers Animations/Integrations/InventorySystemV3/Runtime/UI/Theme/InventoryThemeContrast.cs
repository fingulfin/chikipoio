using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One foreground-on-background pair the contrast check reads, and the ratio it needs.</summary>
    public readonly struct InventoryThemeContrastPair
    {
        public readonly InventoryThemeColor Foreground;
        public readonly InventoryThemeColor Background;
        /// <summary>4.5 for body text, 3 for large text, icons, and bars (WCAG 2.1 AA).</summary>
        public readonly float Required;
        public readonly string Use;

        public InventoryThemeContrastPair(InventoryThemeColor foreground, InventoryThemeColor background, float required, string use)
        {
            Foreground = foreground;
            Background = background;
            Required = required;
            Use = use;
        }
    }

    /// <summary>A pair's measured ratio.</summary>
    public readonly struct InventoryThemeContrastResult
    {
        public readonly InventoryThemeContrastPair Pair;
        public readonly float Ratio;
        public bool Passes => Ratio + 0.005f >= Pair.Required;

        public InventoryThemeContrastResult(InventoryThemeContrastPair pair, float ratio)
        {
            Pair = pair;
            Ratio = ratio;
        }

        public override string ToString() =>
            $"{InventoryThemeColors.DisplayName(Pair.Foreground)} on {InventoryThemeColors.DisplayName(Pair.Background)}: " +
            $"{Ratio:0.0}:1 (needs {Pair.Required:0.#}:1, {Pair.Use})";
    }

    /// <summary>
    /// WCAG 2.1 contrast for theme colours. Translucent foregrounds are blended over their background first, as they draw.
    /// Used by the theme inspector, the Helper's Themes page, and the tests.
    /// </summary>
    public static class InventoryThemeContrast
    {
        /// <summary>The pairs the production UI draws most, checked on every theme.</summary>
        public static readonly InventoryThemeContrastPair[] Pairs =
        {
            new InventoryThemeContrastPair(InventoryThemeColor.TextPrimary, InventoryThemeColor.Window, 4.5f, "body text in windows"),
            new InventoryThemeContrastPair(InventoryThemeColor.TextPrimary, InventoryThemeColor.Surface, 4.5f, "text on rows and panels"),
            new InventoryThemeContrastPair(InventoryThemeColor.TextPrimary, InventoryThemeColor.SurfaceRaised, 4.5f, "text on a selected row"),
            new InventoryThemeContrastPair(InventoryThemeColor.TextSecondary, InventoryThemeColor.Window, 4.5f, "muted text in windows"),
            new InventoryThemeContrastPair(InventoryThemeColor.TextSecondary, InventoryThemeColor.Surface, 4.5f, "muted text on rows"),
            new InventoryThemeContrastPair(InventoryThemeColor.OnAccent, InventoryThemeColor.Accent, 4.5f, "primary button labels"),
            new InventoryThemeContrastPair(InventoryThemeColor.Accent, InventoryThemeColor.Window, 3f, "titles and focus"),
            new InventoryThemeContrastPair(InventoryThemeColor.Accent, InventoryThemeColor.Surface, 3f, "selection and counts"),
            new InventoryThemeContrastPair(InventoryThemeColor.Gain, InventoryThemeColor.Surface, 3f, "gains and success"),
            new InventoryThemeContrastPair(InventoryThemeColor.Loss, InventoryThemeColor.Surface, 3f, "losses and errors"),
            new InventoryThemeContrastPair(InventoryThemeColor.Info, InventoryThemeColor.Surface, 3f, "information"),
            new InventoryThemeContrastPair(InventoryThemeColor.RarityCommon, InventoryThemeColor.Surface, 3f, "rarity stripes"),
            new InventoryThemeContrastPair(InventoryThemeColor.RarityUncommon, InventoryThemeColor.Surface, 3f, "rarity stripes"),
            new InventoryThemeContrastPair(InventoryThemeColor.RarityRare, InventoryThemeColor.Surface, 3f, "rarity stripes"),
            new InventoryThemeContrastPair(InventoryThemeColor.RarityEpic, InventoryThemeColor.Surface, 3f, "rarity stripes"),
            new InventoryThemeContrastPair(InventoryThemeColor.RarityLegendary, InventoryThemeColor.Surface, 3f, "rarity stripes")
        };

        public static float RelativeLuminance(Color color)
        {
            return 0.2126f * Channel(color.r) + 0.7152f * Channel(color.g) + 0.0722f * Channel(color.b);
        }

        /// <summary>Contrast ratio (1 to 21) of <paramref name="foreground"/> drawn over <paramref name="background"/>.</summary>
        public static float Ratio(Color foreground, Color background)
        {
            background.a = 1f;
            Color drawn = Color.Lerp(background, new Color(foreground.r, foreground.g, foreground.b, 1f), Mathf.Clamp01(foreground.a));
            float a = RelativeLuminance(drawn), b = RelativeLuminance(background);
            float light = Mathf.Max(a, b), dark = Mathf.Min(a, b);
            return (light + 0.05f) / (dark + 0.05f);
        }

        public static List<InventoryThemeContrastResult> Check(InventoryUITheme theme)
        {
            var results = new List<InventoryThemeContrastResult>(Pairs.Length);
            if (theme == null) return results;
            foreach (InventoryThemeContrastPair pair in Pairs)
                results.Add(new InventoryThemeContrastResult(pair, Ratio(theme.GetColor(pair.Foreground), theme.GetColor(pair.Background))));
            return results;
        }

        /// <summary>The pairs that fall short.</summary>
        public static List<InventoryThemeContrastResult> Failures(InventoryUITheme theme)
        {
            List<InventoryThemeContrastResult> results = Check(theme);
            results.RemoveAll(result => result.Passes);
            return results;
        }

        private static float Channel(float value) =>
            value <= 0.03928f ? value / 12.92f : Mathf.Pow((value + 0.055f) / 1.055f, 2.4f);
    }
}
