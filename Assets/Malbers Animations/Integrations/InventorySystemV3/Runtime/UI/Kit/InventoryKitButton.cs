using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A kit button: fill, optional outline, optional icon, label, and an optional glyph chip for its input.</summary>
    [InventoryDescription("Themed kit button: fill, outline, icon and label coloured by its role")]
    [DisallowMultipleComponent]
    public sealed class InventoryKitButton : MonoBehaviour, IInventoryThemeable
    {
        public Button button;
        public Image background;
        public Image outline;
        public Image icon;
        public TMP_Text label;
        public InventoryKitButtonRole role;
        public InventoryUITheme theme;

        public bool Interactable
        {
            get => button != null && button.interactable;
            set { if (button != null) button.interactable = value; ApplyRole(role); }
        }

        // Ghost and Quiet buttons saved before 6 Oct rest on clear white, which flashes pale grey as the hover fades.
        private void Awake()
        {
            if (button != null && button.colors.normalColor == new Color(1f, 1f, 1f, 0f))
                button.colors = TintFor(role);
        }

        public void SetLabel(string text)
        {
            if (label != null) label.text = text;
        }

        /// <summary>
        /// Takes a new theme. The fill, label, and outline follow through their theme roles (kept current by
        /// <see cref="ApplyRole"/>), including colours a screen set after building; only the hover tint is recomputed here.
        /// </summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (button != null) button.colors = TintFor(role);
        }

        private ColorBlock TintFor(InventoryKitButtonRole value)
        {
            bool transparent = value == InventoryKitButtonRole.Ghost || value == InventoryKitButtonRole.Quiet;
            ColorBlock colors = InventoryUIKit.TintColors(theme, transparent);
            if (value == InventoryKitButtonRole.Primary)
            {
                colors.highlightedColor = colors.selectedColor = colors.pressedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                colors.disabledColor = Color.white;
            }
            return colors;
        }

        /// <summary>Recolours the button for <paramref name="value"/>. Disabled buttons dim to 35%.</summary>
        public void ApplyRole(InventoryKitButtonRole value)
        {
            role = value;
            bool enabled = button == null || button.interactable;
            InventoryPaletteColor fill, text, line = new Color(0f, 0f, 0f, 0f);
            switch (role)
            {
                case InventoryKitButtonRole.Primary:
                    fill = enabled ? P.Accent(theme) : P.Lift(theme);
                    text = enabled ? P.OnAccent(theme) : P.Muted(theme);
                    break;
                case InventoryKitButtonRole.Destructive:
                    fill = P.Slate(theme);
                    text = enabled ? P.Mix(P.Destructive(theme), P.Text(theme), 0.35f) : P.Muted(theme);
                    line = P.WithAlpha(P.Destructive(theme), enabled ? 0.45f : 0f);
                    break;
                case InventoryKitButtonRole.Ghost:
                    fill = new Color(0f, 0f, 0f, 0f);
                    text = enabled ? P.Text(theme, 0.85f) : P.Muted(theme);
                    line = P.Rule(theme);
                    break;
                case InventoryKitButtonRole.Quiet:
                    fill = new Color(0f, 0f, 0f, 0f);
                    text = enabled ? P.Text(theme) : P.Muted(theme);
                    break;
                default:
                    fill = P.Slate(theme);
                    text = enabled ? P.Text(theme) : P.Muted(theme);
                    break;
            }

            // Transparent roles draw a white graphic that the tint block hides at rest and lifts on hover (a zero-alpha
            // graphic would stay invisible whatever the tint).
            InventoryUIKit.SetColor(background, fill.a <= 0f ? (InventoryPaletteColor)Color.white : fill);
            InventoryUIKit.SetColor(label, text);
            InventoryUIKit.SetColor(icon, role == InventoryKitButtonRole.Primary && enabled ? P.OnAccent(theme) : P.Muted(theme));
            if (outline != null)
            {
                outline.enabled = line.a > 0f;
                InventoryUIKit.SetColor(outline, line);
            }

            if (button != null) button.colors = TintFor(role);
        }
    }
}
