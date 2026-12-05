using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A colour that remembers which theme role it came from. The palette returns these, so UI kit builders can tag the
    /// graphics they create with <see cref="InventoryThemedColor"/> and the graphics follow later theme changes. It
    /// converts to and from <see cref="Color"/>; a plain colour has no role and is never re-themed.
    /// </summary>
    public readonly struct InventoryPaletteColor
    {
        /// <summary>The resolved colour for the theme it was built from.</summary>
        public readonly Color Color;
        public readonly InventoryThemeColor Role;
        /// <summary>Opacity that replaces the role's own, or negative to keep the role's.</summary>
        public readonly float Alpha;
        /// <summary>A second role blended in by <see cref="Mix"/>, or None.</summary>
        public readonly InventoryThemeColor MixRole;
        public readonly float Mix;

        public InventoryPaletteColor(Color color, InventoryThemeColor role, float alpha = -1f,
            InventoryThemeColor mixRole = InventoryThemeColor.None, float mix = 0f)
        {
            Color = color;
            Role = role;
            Alpha = alpha;
            MixRole = mixRole;
            Mix = mix;
        }

        public bool IsThemed => Role != InventoryThemeColor.None;

        public float r => Color.r;
        public float g => Color.g;
        public float b => Color.b;
        public float a => Color.a;

        /// <summary>The same role at a different opacity.</summary>
        public InventoryPaletteColor WithAlpha(float alpha) =>
            new InventoryPaletteColor(new Color(Color.r, Color.g, Color.b, alpha), Role, IsThemed ? alpha : -1f, MixRole, Mix);

        /// <summary>The same role (and opacity and blend) resolved for <paramref name="theme"/>.</summary>
        public InventoryPaletteColor For(InventoryUITheme theme) =>
            IsThemed ? new InventoryPaletteColor(Resolve(theme), Role, Alpha, MixRole, Mix) : this;

        /// <summary>This colour's value for <paramref name="theme"/> (its own colour when it has no role or no theme).</summary>
        public Color Resolve(InventoryUITheme theme) => Resolve(theme, Role, Alpha, MixRole, Mix, Color);

        public static Color Resolve(InventoryUITheme theme, InventoryThemeColor role, float alpha, InventoryThemeColor mixRole,
            float mix, Color fallback)
        {
            if (role == InventoryThemeColor.None) return fallback;
            Color color = InventoryUIKitPalette.Get(theme, role);
            if (mixRole != InventoryThemeColor.None && mix > 0f) color = Color.Lerp(color, InventoryUIKitPalette.Get(theme, mixRole), mix);
            if (alpha >= 0f) color.a = alpha;
            return color;
        }

        public static implicit operator Color(InventoryPaletteColor value) => value.Color;
        public static implicit operator InventoryPaletteColor(Color value) => new InventoryPaletteColor(value, InventoryThemeColor.None);

        public override string ToString() => IsThemed ? Role + (Alpha >= 0f ? " @" + Alpha.ToString("0.##") : string.Empty) : Color.ToString();
    }
}
