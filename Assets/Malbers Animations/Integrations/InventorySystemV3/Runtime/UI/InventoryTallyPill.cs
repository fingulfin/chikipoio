using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A rounded "have / need" count. Satisfied counts use the theme accent; short counts use the loss colour, and the
    /// label text always carries both numbers so the state never depends on colour alone.
    /// </summary>
    [InventoryDescription("Small have-and-need tally pill", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryTallyPill : MonoBehaviour, IInventoryThemeable
    {
        public const float BackgroundAlpha = 0.14f;

        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text label;

        public int Have { get; private set; }
        public int Need { get; private set; }
        public bool IsSatisfied => IsSatisfiedCount(Have, Need);
        public string Text => label != null ? label.text : Format(Have, Need);

        public static bool IsSatisfiedCount(int have, int need) => have >= need;
        public static string Format(int have, int need) => $"{Mathf.Max(0, have)} / {Mathf.Max(0, need)}";

        public void Configure(InventoryUITheme value, Image backgroundImage, TMP_Text text)
        {
            theme = value;
            background = backgroundImage;
            label = text;
            Apply();
        }

        public void SetTally(int have, int need)
        {
            Have = have;
            Need = need;
            Apply();
        }

        /// <summary>Takes a new theme. Colours follow through their theme roles; later counts use the new theme.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        private void Awake()
        {
            if (background == null) background = GetComponent<Image>();
            if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        }

        private void Apply()
        {
            InventoryPaletteColor tint = theme != null
                ? (IsSatisfied ? InventoryUIKitPalette.Accent(theme) : InventoryUIKitPalette.Loss(theme))
                : (InventoryPaletteColor)(IsSatisfied ? Color.white : Color.red);
            if (label != null)
            {
                label.text = Format(Have, Need);
                InventoryUIKit.SetColor(label, tint);
                if (theme != null)
                {
                    if (theme.FontAsset != null) label.font = theme.FontAsset;
                    label.fontSize = theme.TypeScale.tally;
                }
            }

            if (background != null)
            {
                if (theme != null && theme.Pill != null)
                {
                    background.sprite = theme.Pill;
                    background.type = Image.Type.Sliced;
                }

                InventoryUIKit.SetColor(background, tint.WithAlpha(BackgroundAlpha));
            }
        }
    }
}
