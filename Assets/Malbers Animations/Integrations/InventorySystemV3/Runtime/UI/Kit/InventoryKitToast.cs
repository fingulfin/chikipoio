using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A toast: 6-unit accent bar by kind, icon box, title, body, a countdown, and a line that drains with it.</summary>
    [InventoryDescription("Notification toast with a draining timer", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitToast : MonoBehaviour, IInventoryThemeable
    {
        public Image accent;
        public Image icon;
        public TMP_Text title;
        public TMP_Text body;
        public TMP_Text timer;
        public RectTransform drain;
        [InventoryShowIf(nameof(drain))]
        public Image drainImage;
        public Button dismiss;
        public CanvasGroup group;
        public InventoryUITheme theme;

        private float shownSeconds = -1f;

        public InventoryNotificationKind Kind { get; private set; } = InventoryNotificationKind.Information;

        /// <summary>Takes a new theme. The kind accent follows through its theme role.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void Bind(InventoryNotificationKind kind, Sprite iconSprite, string heading, string text)
        {
            Kind = kind;
            InventoryPaletteColor color = P.Kind(theme, kind);
            InventoryUIKit.SetColor(accent, color);
            InventoryUIKit.SetColor(drainImage, P.WithAlpha(color, 0.5f));
            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
            }
            if (title != null) title.text = heading;
            if (body != null)
            {
                body.gameObject.SetActive(!string.IsNullOrEmpty(text));
                body.text = text;
            }
        }

        /// <summary>Recolours the accent bar and drain line (a category style or a kind colour override).</summary>
        public void SetAccent(InventoryPaletteColor color)
        {
            InventoryUIKit.SetColor(accent, color);
            InventoryUIKit.SetColor(drainImage, P.WithAlpha(color, 0.5f));
        }

        /// <summary>Updates the countdown. The text changes only when the tenth of a second changes, so it never allocates per frame.</summary>
        public void SetRemaining(float remaining, float duration)
        {
            float tenths = Mathf.Max(0f, Mathf.Ceil(remaining * 10f) / 10f);
            if (timer != null && !Mathf.Approximately(tenths, shownSeconds))
            {
                shownSeconds = tenths;
                timer.SetText("{0:1}s", tenths);
            }
            if (drain != null) drain.anchorMax = new Vector2(duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f, drain.anchorMax.y);
        }
    }
}
