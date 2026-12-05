using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Theme lookups used by the UI kit. Every colour comes from <see cref="InventoryUITheme"/>; the fallbacks here apply
    /// only when a builder runs without a theme, and match the QuestForge palette. Each lookup returns an
    /// <see cref="InventoryPaletteColor"/> that remembers its role, so kit builders can tag what they create and it follows
    /// later theme changes.
    /// </summary>
    public static class InventoryUIKitPalette
    {
        private static readonly Color FallbackInk = new Color(0.043f, 0.047f, 0.059f, 1f);
        private static readonly Color FallbackSlate = new Color(0.09f, 0.098f, 0.122f, 1f);
        private static readonly Color FallbackLift = new Color(0.149f, 0.165f, 0.212f, 1f);
        private static readonly Color FallbackEmpty = new Color(0.071f, 0.075f, 0.094f, 1f);
        private static readonly Color FallbackParchment = new Color(0.925f, 0.902f, 0.839f, 1f);
        private static readonly Color FallbackMuted = new Color(0.557f, 0.545f, 0.51f, 1f);
        private static readonly Color FallbackGold = new Color(1f, 0.851f, 0.251f, 1f);
        private static readonly Color FallbackGain = new Color(0.439f, 0.761f, 0.4f, 1f);
        private static readonly Color FallbackLoss = new Color(0.859f, 0.4f, 0.329f, 1f);
        private static readonly Color FallbackSky = new Color(0.435f, 0.702f, 0.788f, 1f);
        private static readonly Color FallbackRule = new Color(0.925f, 0.902f, 0.839f, 0.12f);
        private static readonly Color FallbackDim = new Color(0f, 0f, 0f, 0.72f);

        /// <summary>The theme's colour for <paramref name="role"/>, or the QuestForge fallback without a theme.</summary>
        public static Color Get(InventoryUITheme theme, InventoryThemeColor role)
        {
            if (theme != null) return theme.GetColor(role);
            switch (role)
            {
                case InventoryThemeColor.Window: return FallbackInk;
                case InventoryThemeColor.Surface: return FallbackSlate;
                case InventoryThemeColor.SurfaceRaised: return FallbackLift;
                case InventoryThemeColor.EmptyCell: return FallbackEmpty;
                case InventoryThemeColor.Rule: return FallbackRule;
                case InventoryThemeColor.Dim: return FallbackDim;
                case InventoryThemeColor.Shade: return Color.black;
                case InventoryThemeColor.TextPrimary: return FallbackParchment;
                case InventoryThemeColor.TextSecondary: return FallbackMuted;
                case InventoryThemeColor.OnAccent: return FallbackInk;
                case InventoryThemeColor.Accent:
                case InventoryThemeColor.FocusFrame:
                case InventoryThemeColor.HotbarEquippedEdge:
                case InventoryThemeColor.HotbarActiveEdge: return FallbackGold;
                case InventoryThemeColor.Gain: return FallbackGain;
                case InventoryThemeColor.Loss:
                case InventoryThemeColor.Destructive: return FallbackLoss;
                case InventoryThemeColor.Info:
                case InventoryThemeColor.Enchant:
                case InventoryThemeColor.GemFallback: return FallbackSky;
                case InventoryThemeColor.EmptySlotAccent: return FallbackLift;
                case InventoryThemeColor.RarityCommon:
                case InventoryThemeColor.RarityUncommon:
                case InventoryThemeColor.RarityRare:
                case InventoryThemeColor.RarityEpic:
                case InventoryThemeColor.RarityLegendary: return FallbackMuted;
                default: return Color.white;
            }
        }

        /// <summary>The role's colour, tagged with the role.</summary>
        public static InventoryPaletteColor Role(InventoryUITheme theme, InventoryThemeColor role) =>
            new InventoryPaletteColor(Get(theme, role), role);

        public static InventoryPaletteColor Ink(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Window);
        public static InventoryPaletteColor Slate(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Surface);
        public static InventoryPaletteColor Lift(InventoryUITheme theme) => Role(theme, InventoryThemeColor.SurfaceRaised);
        public static InventoryPaletteColor EmptyCell(InventoryUITheme theme) => Role(theme, InventoryThemeColor.EmptyCell);
        public static InventoryPaletteColor Text(InventoryUITheme theme) => Role(theme, InventoryThemeColor.TextPrimary);
        public static InventoryPaletteColor Text(InventoryUITheme theme, float alpha) => WithAlpha(Text(theme), alpha);
        public static InventoryPaletteColor Muted(InventoryUITheme theme) => Role(theme, InventoryThemeColor.TextSecondary);
        public static InventoryPaletteColor Accent(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Accent);
        public static InventoryPaletteColor Gain(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Gain);
        public static InventoryPaletteColor Loss(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Loss);
        public static InventoryPaletteColor Info(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Info);
        public static InventoryPaletteColor Rule(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Rule);
        public static InventoryPaletteColor Dim(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Dim);
        public static InventoryPaletteColor Shade(InventoryUITheme theme, float alpha) => WithAlpha(Role(theme, InventoryThemeColor.Shade), alpha);
        public static InventoryPaletteColor Destructive(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Destructive);
        public static InventoryPaletteColor OnAccent(InventoryUITheme theme) => Role(theme, InventoryThemeColor.OnAccent);
        public static InventoryPaletteColor Enchant(InventoryUITheme theme) => Role(theme, InventoryThemeColor.Enchant);
        public static InventoryPaletteColor GemFallback(InventoryUITheme theme) => Role(theme, InventoryThemeColor.GemFallback);
        public static InventoryPaletteColor Rarity(InventoryUITheme theme, InventoryItemRarity rarity) =>
            Role(theme, InventoryThemeColors.ForRarity(rarity));
        public static Color Durability(InventoryUITheme theme, float normalized) =>
            theme != null ? theme.GetDurabilityColor(normalized) : Color.Lerp(FallbackLoss, FallbackGain, normalized);

        /// <summary>Colour for a notification or banner of the given kind.</summary>
        public static InventoryPaletteColor Kind(InventoryUITheme theme, InventoryNotificationKind kind) =>
            Role(theme, InventoryThemeColors.ForKind(kind));

        /// <summary><paramref name="from"/> blended toward <paramref name="to"/> by <paramref name="amount"/>, keeping both roles.</summary>
        public static InventoryPaletteColor Mix(InventoryPaletteColor from, InventoryPaletteColor to, float amount)
        {
            Color color = Color.Lerp(from.Color, to.Color, amount);
            if (!from.IsThemed || !to.IsThemed) return color;
            return new InventoryPaletteColor(color, from.Role, from.Alpha, to.Role, amount);
        }

        public static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        public static InventoryPaletteColor WithAlpha(InventoryPaletteColor color, float alpha) => color.WithAlpha(alpha);

        /// <summary>Tint for a gold (primary) button drawn at its final colour: hover brightens, press darkens.</summary>
        public static UnityEngine.UI.ColorBlock PrimaryTint() => new UnityEngine.UI.ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f),
            pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f),
            selectedColor = Color.white,
            disabledColor = new Color(0.35f, 0.35f, 0.4f, 1f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
    }
}
