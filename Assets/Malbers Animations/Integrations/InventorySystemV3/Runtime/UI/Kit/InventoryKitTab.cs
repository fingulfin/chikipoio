using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A header tab: label, optional live count in mono, and a gold underline when selected.</summary>
    [InventoryDescription("Window tab: label, count and underline", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitTab : MonoBehaviour, IInventoryThemeable
    {
        public Button button;
        public TMP_Text label;
        public TMP_Text count;
        public Image underline;
        public InventoryUITheme theme;

        public bool Selected { get; private set; }

        // Tabs saved before 6 Oct rest on clear white, which flashes pale grey as the hover fades in and out.
        private void Awake()
        {
            if (button != null && button.colors.normalColor == new Color(1f, 1f, 1f, 0f))
                button.colors = InventoryUIKit.TintColors(theme, true);
        }

        public void SetSelected(bool value)
        {
            Selected = value;
            if (underline != null) underline.enabled = value;
            if (label != null) InventoryUIKit.SetColor(label, value ? P.Text(theme) : P.Muted(theme));
            if (count != null) InventoryUIKit.SetColor(count, value ? P.Accent(theme) : P.Muted(theme));
        }

        /// <summary>Takes a new theme. Label and underline colours follow through their theme roles.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (button != null) button.colors = InventoryUIKit.TintColors(theme, true);
        }

        /// <summary>Shows a live count after the label, or hides it when <paramref name="value"/> is negative.</summary>
        public void SetCount(int value)
        {
            if (count == null) return;
            count.gameObject.SetActive(value >= 0);
            if (value >= 0) count.SetText("{0}", value);
        }
    }
}
