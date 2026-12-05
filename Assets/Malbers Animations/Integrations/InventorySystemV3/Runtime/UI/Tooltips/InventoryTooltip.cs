using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A tooltip for your own UI: add it to a button or image and type a title and a line. It uses the inventory's
    /// tooltip look, delay and placement, and follows the theme. For text that changes, implement
    /// <see cref="IInventoryTooltipSource"/> on a component next to it instead.
    /// </summary>
    [AddComponentMenu("Malbers Animations/Inventory V3/Inventory Tooltip")]
    [InventoryDescription("A tooltip on your own UI element: title, text and an optional icon")]
    public sealed class InventoryTooltip : InventoryTooltipTrigger
    {
        [Tooltip("Shown in bold at the top.")]
        [SerializeField] private string title;
        [Tooltip("Optional localization key for the title. The title above is the English text.")]
        [SerializeField] private string titleKey;
        [Tooltip("Shown under the title.")]
        [SerializeField, TextArea(2, 5)] private string text;
        [Tooltip("Optional localization key for the text. The text above is the English text.")]
        [SerializeField] private string textKey;
        [Tooltip("Optional icon beside the title.")]
        [SerializeField] private Sprite icon;
        [Tooltip("Colour of the line along the top and the title.")]
        [SerializeField] private InventoryThemeColor accent = InventoryThemeColor.Accent;

        public string Title => title;
        public string Text => text;

        private void Reset()
        {
            kind = InventoryTooltipKind.Custom;
            EnsureRaycastTarget(gameObject);
        }

        private void Awake()
        {
            kind = InventoryTooltipKind.Custom;
            EnsureRaycastTarget(gameObject);
        }

        /// <summary>Sets the title and text from code.</summary>
        public void Set(string tooltipTitle, string tooltipText, Sprite tooltipIcon = null)
        {
            title = tooltipTitle;
            text = tooltipText;
            titleKey = textKey = null;
            if (tooltipIcon != null) icon = tooltipIcon;
            Refresh();
        }

        public override bool Fill(InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            if (GetComponent<IInventoryTooltipSource>() != null) return base.Fill(content, request);
            string shownTitle = string.IsNullOrEmpty(titleKey) ? title : InventoryLocalization.Get(titleKey, title);
            string shownText = string.IsNullOrEmpty(textKey) ? text : InventoryLocalization.Get(textKey, text);
            if (string.IsNullOrWhiteSpace(shownTitle) && string.IsNullOrWhiteSpace(shownText)) return false;
            InventoryPaletteColor color = accent == InventoryThemeColor.None
                ? InventoryUIKitPalette.Accent(request.Theme)
                : InventoryUIKitPalette.Role(request.Theme, accent);
            content.Header(icon, shownTitle, null, color);
            if (!string.IsNullOrWhiteSpace(shownText)) content.Text(shownText);
            return true;
        }
    }
}
