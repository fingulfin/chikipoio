using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a notification is about. Each category can have its own look, sound and duration, or be turned off.</summary>
    public enum InventoryNotificationCategory
    {
        /// <summary>Anything not in a category below (messages sent from your own scripts, by default).</summary>
        General,
        ItemAdded,
        ItemRemoved,
        CurrencyGained,
        CurrencySpent,
        Quest,
        Crafting,
        Equipment,
        Weight,
        System,
        // Appended: enum values are serialized as integers, so never reorder.
        /// <summary>Enhancing, enchanting and socketing results (the upgrade popup plays this category's sound).</summary>
        Upgrades
    }

    /// <summary>Where a category's accent colour comes from.</summary>
    public enum InventoryNotificationColourSource
    {
        /// <summary>The theme colour for the notification's kind (success, warning, error, information).</summary>
        Kind,
        /// <summary>A named colour role from the active theme, so it follows theme changes.</summary>
        ThemeRole,
        /// <summary>A fixed colour set here.</summary>
        Custom
    }

    /// <summary>How one category of notification looks and behaves.</summary>
    [Serializable]
    public sealed class InventoryNotificationCategoryStyle
    {
        [SerializeField] private InventoryNotificationCategory category;
        [Tooltip("Off: notifications in this category are not shown.")]
        [SerializeField] private bool enabled = true;
        [Tooltip("Shown when the notification has no item or icon of its own.")]
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [SerializeField] private Sprite icon;
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [SerializeField] private InventoryNotificationColourSource colourSource = InventoryNotificationColourSource.Kind;
        [Tooltip("Used when Colour Source is Theme Role.")]
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [InventoryShowIf(nameof(colourSource), InventoryNotificationColourSource.ThemeRole)]
        [SerializeField] private InventoryThemeColor themeRole = InventoryThemeColor.Accent;
        [Tooltip("Used when Colour Source is Custom.")]
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [InventoryShowIf(nameof(colourSource), InventoryNotificationColourSource.Custom)]
        [SerializeField] private Color customColour = Color.white;
        [Tooltip("Played when the notification appears. Needs an Audio Source on the Notification Manager.")]
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [SerializeField] private AudioClip sound;
        [Tooltip("Seconds on screen. Zero uses the manager's default duration.")]
        [InventoryShowIf(nameof(enabled), Grey = true)]
        [SerializeField, Min(0f)] private float duration;

        public InventoryNotificationCategoryStyle() { }

        public InventoryNotificationCategoryStyle(InventoryNotificationCategory value, InventoryNotificationColourSource source,
            InventoryThemeColor role = InventoryThemeColor.Accent, float seconds = 0f)
        {
            category = value;
            colourSource = source;
            themeRole = role;
            duration = seconds;
        }

        public InventoryNotificationCategory Category => category;
        public bool Enabled => enabled;
        public Sprite Icon => icon;
        public InventoryNotificationColourSource ColourSource => colourSource;
        public InventoryThemeColor ThemeRole => themeRole;
        public Color CustomColour => customColour;
        public AudioClip Sound => sound;
        public float Duration => Mathf.Max(0f, duration);

        public void SetEnabled(bool value) => enabled = value;
        public void SetColour(InventoryNotificationColourSource source, InventoryThemeColor role, Color custom)
        {
            colourSource = source;
            themeRole = role;
            customColour = custom;
        }
        public void SetIcon(Sprite value) => icon = value;
        public void SetSound(AudioClip value) => sound = value;
        public void SetDuration(float seconds) => duration = Mathf.Max(0f, seconds);
    }

    /// <summary>
    /// The look of each notification category: icon, colour, sound, duration, and on/off. Assign it to the Notification
    /// Manager. Categories not listed here look as their kind (success, warning, error, information) does.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Notification Styles", menuName = "Malbers/Inventory V3/Notification Styles")]
    public sealed class InventoryNotificationStyles : ScriptableObject
    {
        [SerializeField] private List<InventoryNotificationCategoryStyle> styles = new List<InventoryNotificationCategoryStyle>();

        public IReadOnlyList<InventoryNotificationCategoryStyle> Styles => styles;

        public InventoryNotificationCategoryStyle Get(InventoryNotificationCategory category)
        {
            foreach (InventoryNotificationCategoryStyle style in styles)
                if (style != null && style.Category == category) return style;
            return null;
        }

        /// <summary>Adds (or returns) the style for a category.</summary>
        public InventoryNotificationCategoryStyle GetOrAdd(InventoryNotificationCategory category)
        {
            InventoryNotificationCategoryStyle style = Get(category);
            if (style != null) return style;
            style = new InventoryNotificationCategoryStyle(category, InventoryNotificationColourSource.Kind);
            styles.Add(style);
            return style;
        }

        /// <summary>Fills in the styles V3 ships with: items, money, quests and so on each get their own colour.</summary>
        public void ResetToDefaults()
        {
            styles = new List<InventoryNotificationCategoryStyle>
            {
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.General, InventoryNotificationColourSource.Kind),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.ItemAdded, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Gain),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.ItemRemoved, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.TextSecondary, 2.5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.CurrencyGained, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.RarityLegendary, 2.5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.CurrencySpent, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Loss, 2.5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.Quest, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Enchant, 5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.Crafting, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Accent),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.Equipment, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Info, 2.5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.Weight, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Destructive, 5f),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.System, InventoryNotificationColourSource.ThemeRole, InventoryThemeColor.Info),
                new InventoryNotificationCategoryStyle(InventoryNotificationCategory.Upgrades, InventoryNotificationColourSource.Kind)
            };
        }
    }
}
