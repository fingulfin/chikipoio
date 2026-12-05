using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A list row: rarity stripe, icon box, name, subtitle, and a trailing value or tally pill, with an optional check box
    /// for multi-select lists and an optional trailing mini button.
    /// </summary>
    [InventoryDescription("List row: icon, title, trailing value, tally, action and hint chip", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitRow : MonoBehaviour, IInventoryThemeable
    {
        public Button button;
        public Image background;
        public Image stripe;
        public Image iconBox;
        public Image icon;
        public TMP_Text title;
        public TMP_Text subtitle;
        public TMP_Text trailing;
        public InventoryTallyPill tally;
        public Image check;
        public InventoryKitButton action;
        public Image selection;
        [Tooltip("Optional small chip under the trailing value: stock hints, restock time, requirements.")]
        public RectTransform hintRoot;
        [InventoryShowIf(nameof(hintRoot))]
        public Image hintBackground;
        [InventoryShowIf(nameof(hintRoot))]
        public TMP_Text hint;
        public InventoryUITheme theme;

        public bool Selected { get; private set; }
        public bool Dimmed { get; private set; }

        private InventoryPaletteColor? subtitleColor;
        private InventoryPaletteColor stripeColor;
        private InventoryPaletteColor? trailingColor;
        private InventoryPaletteColor? hintColor;

        /// <summary>The hint chip's text, or null when no hint shows.</summary>
        public string HintText => hintRoot != null && hintRoot.gameObject.activeSelf && hint != null ? hint.text : null;

        public bool Checked { get; private set; }

        /// <summary>The subtitle's intended colour; a selected row shows muted text lighter so it keeps 4.5:1 on Lift.</summary>
        public Color SubtitleColor => subtitleColor ?? (subtitle != null ? subtitle.color : (Color)P.Muted(theme));

        public void Bind(Sprite iconSprite, InventoryPaletteColor stripeColour, string name, string detail)
        {
            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
            }
            stripeColor = stripeColour;
            if (stripe != null)
            {
                stripe.enabled = stripeColour.a > 0f;
                InventoryUIKit.SetColor(stripe, stripeColour);
            }
            if (title != null) title.text = name;
            if (subtitle != null) subtitle.text = detail;
            SetDimmed(Dimmed);
        }

        public void SetTrailing(string value, InventoryPaletteColor? color = null)
        {
            if (trailing == null) return;
            trailing.gameObject.SetActive(!string.IsNullOrEmpty(value));
            trailing.text = value;
            trailingColor = color;
            InventoryUIKit.SetColor(trailing, color.HasValue ? color.Value : P.Text(theme));
        }

        /// <summary>
        /// Shows a small chip under the trailing value (null or empty hides it). The trailing value moves up to make room.
        /// </summary>
        public void SetHint(string value, InventoryPaletteColor? color = null)
        {
            if (hintRoot == null) return;
            bool show = !string.IsNullOrEmpty(value);
            hintRoot.gameObject.SetActive(show);
            if (hint != null)
            {
                hint.text = value ?? string.Empty;
                hintColor = color;
                InventoryUIKit.SetColor(hint, color.HasValue ? color.Value : P.Muted(theme));
            }
            if (trailing != null)
            {
                RectTransform rect = trailing.rectTransform;
                rect.anchorMin = new Vector2(rect.anchorMin.x, show ? 0.46f : 0f);
                rect.anchorMax = new Vector2(rect.anchorMax.x, show ? 0.94f : 1f);
            }
        }

        public void SetSubtitleColor(InventoryPaletteColor color)
        {
            subtitleColor = color;
            ApplySubtitleColor();
        }

        private void ApplySubtitleColor()
        {
            if (subtitle == null) return;
            InventoryPaletteColor intended = subtitleColor ?? P.Muted(theme);
            subtitleColor = intended;
            Color muted = P.Muted(theme);
            bool isMuted = intended.Role == InventoryThemeColor.TextSecondary ||
                           !intended.IsThemed && Mathf.Abs(intended.r - muted.r) < 0.01f && Mathf.Abs(intended.g - muted.g) < 0.01f &&
                           Mathf.Abs(intended.b - muted.b) < 0.01f;
            InventoryUIKit.SetColor(subtitle, Selected && isMuted ? P.Text(theme, 0.85f) : intended);
        }

        public void SetChecked(bool value)
        {
            Checked = value;
            if (check == null) return;
            check.sprite = InventoryUIKit.Diamond(theme, value ? InventoryThemeShape.DiamondCheck : InventoryThemeShape.DiamondOutline);
            InventoryUIKit.SetColor(check, value ? P.Accent(theme) : P.Muted(theme));
        }

        public void SetSelected(bool value)
        {
            Selected = value;
            if (selection != null)
            {
                selection.enabled = value;
                InventoryUIKit.SetColor(selection, P.Accent(theme));
            }
            if (background != null) InventoryUIKit.SetColor(background, value ? P.Lift(theme) : P.Slate(theme));
            ApplySubtitleColor();
        }

        /// <summary>Dims a row that cannot be picked; its subtitle should say why.</summary>
        public void SetDimmed(bool value)
        {
            Dimmed = value;
            if (title != null) InventoryUIKit.SetColor(title, value ? P.Muted(theme) : P.Text(theme));
            if (icon != null) icon.color = new Color(1f, 1f, 1f, value ? 0.5f : 1f);
            if (stripe != null) InventoryUIKit.SetColor(stripe, value ? stripeColor.WithAlpha(0.35f) : stripeColor);
        }

        /// <summary>
        /// Takes a new theme. Every colour follows through its theme role (kept current by the setters); the hover tint
        /// and the remembered colours used by later state changes are updated here.
        /// </summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (button != null) button.colors = InventoryUIKit.TintColors(theme);
            stripeColor = stripeColor.For(theme);
            if (subtitleColor.HasValue) subtitleColor = subtitleColor.Value.For(theme);
            if (trailingColor.HasValue) trailingColor = trailingColor.Value.For(theme);
            if (hintColor.HasValue) hintColor = hintColor.Value.For(theme);
        }
    }
}
