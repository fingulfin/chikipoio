using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Colours an Image or text from a theme role, so it follows the theme. The UI kit adds it to everything it builds; add
    /// it to your own UI to match. Inside an <see cref="InventoryThemeScope"/> the scope's theme is used; elsewhere, set
    /// <see cref="Theme"/>. Remove it (or tick Ignore Theme) to keep a colour you set by hand.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    [AddComponentMenu("Malbers/Inventory V3/Inventory Themed Colour")]
    public sealed class InventoryThemedColor : MonoBehaviour
    {
        [Tooltip("Which theme colour this graphic uses.")]
        [InventoryShowIf(nameof(ignoreTheme), false)]
        [SerializeField] private InventoryThemeColor role = InventoryThemeColor.Surface;
        [Tooltip("Use a fixed opacity instead of the theme colour's own.")]
        [InventoryShowIf(nameof(ignoreTheme), false)]
        [SerializeField] private bool overrideAlpha;
        [InventoryShowIf(nameof(ignoreTheme), false), InventoryShowIf(nameof(overrideAlpha))]
        [SerializeField, Range(0f, 1f)] private float alpha = 1f;
        [Tooltip("Blend a second theme colour in, for example a pale destructive label.")]
        [InventoryShowIf(nameof(ignoreTheme), false)]
        [SerializeField] private InventoryThemeColor mixWith = InventoryThemeColor.None;
        [InventoryShowIf(nameof(ignoreTheme), false), InventoryShowIf(nameof(mixWith), InventoryThemeColor.None, Not = true)]
        [SerializeField, Range(0f, 1f)] private float mixAmount;
        [Tooltip("Keep the graphic's current colour; the theme no longer changes it.")]
        [SerializeField] private bool ignoreTheme;
        [Tooltip("Theme used outside an Inventory Theme Scope. Inside a scope, the scope's theme wins.")]
        [InventoryShowIf(nameof(ignoreTheme), false)]
        [SerializeField] private InventoryUITheme theme;

        private Graphic graphic;

        public InventoryThemeColor Role => role;
        public bool OverrideAlpha => overrideAlpha;
        public float Alpha => alpha;
        public InventoryThemeColor MixWith => mixWith;
        public float MixAmount => mixAmount;
        public bool IgnoreTheme => ignoreTheme;
        public InventoryUITheme Theme { get => theme; set => theme = value; }

        public Graphic Graphic => graphic != null ? graphic : graphic = GetComponent<Graphic>();

        /// <summary>Sets the role (and opacity and blend) from a palette value.</summary>
        public void Configure(InventoryPaletteColor value)
        {
            role = value.Role;
            overrideAlpha = value.Alpha >= 0f;
            alpha = overrideAlpha ? value.Alpha : 1f;
            mixWith = value.MixRole;
            mixAmount = value.Mix;
        }

        public void Configure(InventoryThemeColor value, float opacity = -1f)
        {
            role = value;
            overrideAlpha = opacity >= 0f;
            alpha = overrideAlpha ? opacity : 1f;
            mixWith = InventoryThemeColor.None;
            mixAmount = 0f;
        }

        /// <summary>The colour this graphic has under <paramref name="source"/>.</summary>
        public Color Resolve(InventoryUITheme source)
        {
            Graphic target = Graphic;
            Color current = target != null ? target.color : Color.white;
            return InventoryPaletteColor.Resolve(source, role, overrideAlpha ? alpha : -1f, mixWith, mixAmount, current);
        }

        /// <summary>Recolours the graphic for <paramref name="source"/>. Returns true when the colour changed.</summary>
        public bool Apply(InventoryUITheme source)
        {
            if (ignoreTheme || role == InventoryThemeColor.None) return false;
            Graphic target = Graphic;
            if (target == null) return false;
            Color next = Resolve(source);
            if (target.color == next) return false;
            target.color = next;
            return true;
        }

        /// <summary>The theme that applies here: the enclosing scope's, or this component's own.</summary>
        public InventoryUITheme ResolveTheme()
        {
            InventoryThemeScope scope = GetComponentInParent<InventoryThemeScope>(true);
            return scope != null && scope.Theme != null ? scope.Theme : theme;
        }

        private void OnEnable()
        {
            // Standalone use: a scope applies its own children, so only colour here when nothing else will.
            if (!Application.isPlaying || theme == null) return;
            if (GetComponentInParent<InventoryThemeScope>(true) == null)
            {
                Apply(theme);
                InventoryUITheme.Changed += HandleThemeChanged;
            }
        }

        private void OnDisable() => InventoryUITheme.Changed -= HandleThemeChanged;

        private void HandleThemeChanged(InventoryUITheme changed)
        {
            if (changed == theme) Apply(theme);
        }
    }
}
