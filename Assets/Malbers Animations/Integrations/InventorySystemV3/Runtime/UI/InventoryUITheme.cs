using System;
using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Font sizes and eyebrow tracking used by themed windows, rows, and HUD widgets.</summary>
    [Serializable]
    public sealed class InventoryThemeTypeScale
    {
        [Min(1f)] public float title = 40f;
        [Min(1f)] public float heading = 52f;
        [Min(1f)] public float body = 23f;
        [Min(1f)] public float row = 24f;
        [Min(1f)] public float caption = 16f;
        [Min(1f)] public float eyebrow = 17f;
        [Tooltip("TextMeshPro character spacing applied to uppercase eyebrow labels.")]
        public float eyebrowSpacing = 28f;
        [Min(1f)] public float tally = 22f;
    }

    /// <summary>Semantic colour role for a themed action button (see <see cref="InventoryButtonTheme"/>).</summary>
    public enum InventoryButtonRole
    {
        Primary,
        Positive,
        Neutral,
        Destructive
    }

    // Created from Assets > Create > Malbers > Inventory V3 > UI Theme, which copies the QuestForge theme (see the editor's
    // InventoryV3ThemeAssets) so a new theme starts complete, with its sprites, font, and control prompts.
    public sealed class InventoryUITheme : ScriptableObject
    {
        [SerializeField] private Sprite slotBackground;
        [SerializeField] private Sprite selectionCorners;
        [SerializeField] private Color emptySlotColor = Color.white;
        [SerializeField] private Color hoverSlotColor = new Color(0.18f, 0.48f, 0.5f, 1f);
        [SerializeField] private Color selectedSlotColor = Color.white;
        [SerializeField] private Color disabledSlotColor = new Color(0.35f, 0.38f, 0.4f, 0.6f);
        [Tooltip("Neutral accent drawn on the rarity edge of slots that hold no item, so empty cells read as a uniform default rather than a leftover rarity colour.")]
        [SerializeField] private Color emptySlotAccentColor = new Color(0.30f, 0.34f, 0.38f, 0.5f);
        [SerializeField] private Color commonColor = new Color(0.32f, 0.72f, 0.66f, 1f);
        [SerializeField] private Color uncommonColor = new Color(0.34f, 0.82f, 0.55f, 1f);
        [SerializeField] private Color rareColor = new Color(0.35f, 0.64f, 0.93f, 1f);
        [SerializeField] private Color epicColor = new Color(0.66f, 0.42f, 0.9f, 1f);
        [SerializeField] private Color legendaryColor = new Color(0.9f, 0.65f, 0.28f, 1f);

        [Header("Action button palette (ColorTint)")]
        [Tooltip("Main action (e.g. Use). Applied to buttons with the Primary role.")]
        [SerializeField] private ColorBlock primaryButtonColors = MakeButtonColors(
            new Color(0.024f, 0.255f, 0.235f), new Color(0.039f, 0.384f, 0.357f), new Color(0.016f, 0.176f, 0.165f));
        [Tooltip("Constructive/beneficial actions (e.g. Equip, Add to Hotbar). Applied to buttons with the Positive role.")]
        [SerializeField] private ColorBlock positiveButtonColors = MakeButtonColors(
            new Color(0.106f, 0.420f, 0.240f), new Color(0.160f, 0.560f, 0.330f), new Color(0.070f, 0.300f, 0.170f));
        [Tooltip("Reversible/non-committal actions (e.g. Unequip, Split). Applied to buttons with the Neutral role.")]
        [SerializeField] private ColorBlock neutralButtonColors = MakeButtonColors(
            new Color(0.160f, 0.220f, 0.290f), new Color(0.240f, 0.320f, 0.400f), new Color(0.110f, 0.160f, 0.220f));
        [Tooltip("Destructive actions (e.g. Drop, Delete). Applied to buttons with the Destructive role.")]
        [SerializeField] private ColorBlock destructiveButtonColors = MakeButtonColors(
            new Color(0.687f, 0.105f, 0.133f), new Color(0.710f, 0.184f, 0.231f), new Color(0.435f, 0.082f, 0.125f));

        // Surface and typography tokens for windows, rows, and HUD widgets that are built from the theme. The defaults
        // mirror the current field palette, so assigning this theme never changes the existing screens.
        [Header("Surfaces")]
        [SerializeField] private Color windowColor = new Color(0.035f, 0.098f, 0.137f, 1f);
        [SerializeField] private Color surfaceColor = new Color(0.075f, 0.1f, 0.145f, 1f);
        [SerializeField] private Color surfaceRaisedColor = new Color(0.15f, 0.19f, 0.25f, 1f);
        [SerializeField] private Color ruleColor = new Color(0.91f, 0.88f, 0.78f, 0.12f);
        [Tooltip("Full-screen dim drawn behind modal windows.")]
        [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.72f);

        [Header("Text and accents")]
        [SerializeField] private Color textPrimaryColor = new Color(0.91f, 0.878f, 0.78f, 1f);
        [SerializeField] private Color textSecondaryColor = new Color(0.792f, 0.753f, 0.667f, 1f);
        [SerializeField] private Color accentColor = new Color(0.208f, 0.784f, 0.702f, 1f);
        [SerializeField] private Color gainColor = new Color(0.12f, 0.72f, 0.61f, 1f);
        [SerializeField] private Color lossColor = new Color(0.82f, 0.24f, 0.22f, 1f);
        [SerializeField] private Color infoColor = new Color(0.24f, 0.62f, 0.86f, 1f);

        [Header("Typography")]
        [Tooltip("Font for themed text. Empty uses the TextMeshPro default font.")]
        [SerializeField] private TMP_FontAsset fontAsset;
        [SerializeField] private InventoryThemeTypeScale typeScale = new InventoryThemeTypeScale();

        [Header("Gamepad focus frame")]
        [SerializeField] private Color focusFrameColor = new Color(0.208f, 0.784f, 0.702f, 1f);
        [SerializeField, Min(1f)] private float focusFrameThickness = 3f;
        [SerializeField, Min(0f)] private float focusFramePadding = 3f;
        [InventoryShowIf(nameof(focusPulseSpeed))]
        [SerializeField, Range(0f, 1f)] private float focusPulseMinimumAlpha = 0.6f;
        [Tooltip("Pulse angular speed in radians per second. Zero disables the pulse.")]
        [SerializeField, Min(0f)] private float focusPulseSpeed = 6f;

        [Header("Shape sprites")]
        [SerializeField] private Sprite diamondFilled;
        [SerializeField] private Sprite diamondOutline;
        [SerializeField] private Sprite diamondDashed;
        [SerializeField] private Sprite diamondCheck;
        [SerializeField] private Sprite chevron;
        [Tooltip("Tiled sprite for paths that have not been walked yet.")]
        [SerializeField] private Sprite dottedLine;
        [Tooltip("Sliced capsule used by tally pills and chips.")]
        [SerializeField] private Sprite pill;
        [Tooltip("Sliced square outline used by the gamepad focus frame. Empty uses a generated outline.")]
        [SerializeField] private Sprite focusFrame;
        [Tooltip("Shared control prompt sets (keyboard and mouse, and one per gamepad family) used for button icons in prompt bars. " +
                 "Controls without an icon fall back to text glyphs.")]
        [SerializeField] private List<ControlPromptSet> controlPromptSets = new List<ControlPromptSet>();

        // Item-state tokens. Defaults reproduce the original field look; the QuestForge theme overrides them.
        [Header("Item states")]
        [Tooltip("Durability bar colour when empty (or at or below the low threshold when banded).")]
        [SerializeField] private Color durabilityLowColor = new Color(0.88f, 0.22f, 0.18f, 1f);
        [Tooltip("Durability bar colour between the thresholds. Used only when banded.")]
        [InventoryShowIf(nameof(durabilityBanded))]
        [SerializeField] private Color durabilityMidColor = new Color(1f, 0.851f, 0.251f, 1f);
        [Tooltip("Durability bar colour when full (or at or above the high threshold when banded).")]
        [SerializeField] private Color durabilityHighColor = new Color(0.24f, 0.82f, 0.46f, 1f);
        [Tooltip("Off blends from low to high. On uses three bands split by the thresholds.")]
        [SerializeField] private bool durabilityBanded;
        [InventoryShowIf(nameof(durabilityBanded))]
        [SerializeField, Range(0f, 1f)] private float durabilityLowThreshold = 0.25f;
        [InventoryShowIf(nameof(durabilityBanded))]
        [SerializeField, Range(0f, 1f)] private float durabilityHighThreshold = 0.75f;
        [Tooltip("Active hotbar edge for an equipped item.")]
        [SerializeField] private Color hotbarEquippedEdgeColor = new Color(0.95f, 0.68f, 0.26f, 1f);
        [Tooltip("Active hotbar edge for any other item.")]
        [SerializeField] private Color hotbarActiveEdgeColor = new Color(0.23f, 0.91f, 0.82f, 1f);
        [Tooltip("Icon opacity for an item that is assigned but not currently available.")]
        [SerializeField, Range(0f, 1f)] private float unavailableIconAlpha = 0.3f;
        [Tooltip("Background of an empty cell in grids and the hotbar.")]
        [SerializeField] private Color emptyCellColor = new Color(0.071f, 0.075f, 0.094f, 1f);
        [Tooltip("Outline and text colour of destructive buttons.")]
        [SerializeField] private Color destructiveColor = new Color(0.859f, 0.4f, 0.329f, 1f);
        [Tooltip("Text drawn on the accent colour, such as a primary button label.")]
        [SerializeField] private Color onAccentTextColor = new Color(0.043f, 0.047f, 0.059f, 1f);
        [Tooltip("Fallback colour for a gem or rune without its own display colour.")]
        [SerializeField] private Color gemFallbackColor = new Color(0.435f, 0.702f, 0.788f, 1f);
        [Tooltip("Marks enchanted items.")]
        [SerializeField] private Color enchantColor = new Color(0.435f, 0.702f, 0.788f, 1f);
        [Tooltip("Overlays that darken what is under them, such as a durability track or a cooldown sweep. Each use sets its own opacity.")]
        [SerializeField] private Color shadeColor = Color.black;

        [Header("Motion")]
        [Tooltip("Turns off pulses, lifts, and slides. Fades are kept.")]
        [SerializeField] private bool reduceMotion;
        [Tooltip("Halves status effect screen effects (darkening, colour shifts, sway) and audio muffling.")]
        [SerializeField] private bool reduceScreenEffects;
        [InventoryShowIf(nameof(reduceMotion), false, Grey = true)]
        [SerializeField, Min(0f)] private float toastSlideSeconds = 0.28f;
        [InventoryShowIf(nameof(reduceMotion), false, Grey = true)]
        [SerializeField, Min(0f)] private float hotbarLift = 8f;

        [Header("Tooltips")]
        [Tooltip("Show tooltips when the mouse rests on something. Mouse and keyboard only: they hide while a gamepad is in use.")]
        [SerializeField] private bool showTooltips = true;
        [Tooltip("Seconds the mouse rests on something before its tooltip shows.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField, Range(0f, 2f)] private float tooltipDelay = 0.35f;
        [Tooltip("Moving to something else within this many seconds of leaving the last one shows its tooltip at once.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField, Range(0f, 1f)] private float tooltipSwapWindow = 0.3f;
        [Tooltip("Widest a tooltip gets, in reference units (the UI is laid out at 1920×1080). Longer text wraps.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField, Range(240f, 720f)] private float tooltipMaxWidth = 440f;
        [Tooltip("Show what the mouse buttons and keys do (LMB Equip, Alt More) at the bottom of a tooltip.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipFooter = true;
        [Tooltip("Items, and their stats, enchantments and sockets.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipItems = true;
        [Tooltip("Status effect icons and lists.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipStatusEffects = true;
        [Tooltip("Price breakdowns in shops.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipPrices = true;
        [Tooltip("Ingredients in crafting stations.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipCrafting = true;
        [Tooltip("Why a greyed-out button can't be used.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipActions = true;
        [Tooltip("Empty and locked equipment slots.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipEquipment = true;
        [Tooltip("The carry weight and slots bar.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipCapacity = true;
        [Tooltip("Hotbar slots and ammo.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipHotbar = true;
        [Tooltip("Unlabelled icons: wallet, tabs, sort and item badges.")]
        [InventoryShowIf(nameof(showTooltips), true, Grey = true)]
        [SerializeField] private bool tooltipSmallIcons = true;

        [Header("Popups")]
        [Tooltip("Show a popup when an item is enhanced, enchanted or has a gem or rune socketed. Off: a notification is shown instead.")]
        [SerializeField] private bool showUpgradePopups = true;
        [Tooltip("Enhancing at a station or with a whetstone.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField] private bool upgradePopupEnhance = true;
        [Tooltip("Enchanting at a station or with a scroll.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField] private bool upgradePopupEnchant = true;
        [Tooltip("Setting a gem or placing a rune.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField] private bool upgradePopupSocket = true;
        [Tooltip("Crafting at a station (instant, hold and minigame crafts; queued orders are told when they are queued).")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField] private bool upgradePopupCraft = true;
        [Tooltip("Also show a popup when an enhancement roll fails (the level is kept, drops, or the item is destroyed).")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField] private bool upgradePopupFailures = true;
        [Tooltip("Seconds after a popup opens during which Submit and Cancel are ignored, so a held button can't skip it.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField, Range(0f, 1f)] private float upgradePopupInputLock = 0.3f;
        [Tooltip("Close the popup by itself after this many seconds. 0 waits for Dismiss.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField, Min(0f)] private float upgradePopupAutoClose;
        [Tooltip("Most results waiting to be shown. Older successes are dropped first; failures are always kept.")]
        [InventoryShowIf(nameof(showUpgradePopups), true, Grey = true)]
        [SerializeField, Range(1, 20)] private int upgradePopupMaxQueue = 8;

        public Color DurabilityLowColor => durabilityLowColor;
        public Color DurabilityHighColor => durabilityHighColor;
        public Color HotbarEquippedEdgeColor => hotbarEquippedEdgeColor;
        public Color HotbarActiveEdgeColor => hotbarActiveEdgeColor;
        public float UnavailableIconAlpha => unavailableIconAlpha;
        public Color EmptyCellColor => emptyCellColor;
        public Color DestructiveColor => destructiveColor;
        public Color OnAccentTextColor => onAccentTextColor;
        public Color GemFallbackColor => gemFallbackColor;
        public Color EnchantColor => enchantColor;
        public Color ShadeColor => shadeColor;
        public bool ReduceMotion => reduceMotion;
        public bool ReduceScreenEffects => reduceScreenEffects;
        public float ToastSlideSeconds => reduceMotion ? 0f : toastSlideSeconds;
        public float HotbarLift => reduceMotion ? 0f : hotbarLift;
        public bool ShowTooltips => showTooltips;
        public float TooltipDelay => Mathf.Max(0f, tooltipDelay);
        public float TooltipSwapWindow => Mathf.Max(0f, tooltipSwapWindow);
        public float TooltipMaxWidth => Mathf.Clamp(tooltipMaxWidth, 240f, 720f);
        public bool TooltipFooter => tooltipFooter;

        /// <summary>True when tooltips are on and this kind's switch is on.</summary>
        public bool ShowsTooltip(InventoryTooltipKind kind)
        {
            if (!showTooltips) return false;
            switch (InventoryTooltipKinds.SwitchOf(kind))
            {
                case InventoryTooltipSwitch.Items: return tooltipItems;
                case InventoryTooltipSwitch.StatusEffects: return tooltipStatusEffects;
                case InventoryTooltipSwitch.Prices: return tooltipPrices;
                case InventoryTooltipSwitch.Crafting: return tooltipCrafting;
                case InventoryTooltipSwitch.Actions: return tooltipActions;
                case InventoryTooltipSwitch.Equipment: return tooltipEquipment;
                case InventoryTooltipSwitch.Capacity: return tooltipCapacity;
                case InventoryTooltipSwitch.Hotbar: return tooltipHotbar;
                case InventoryTooltipSwitch.SmallIcons: return tooltipSmallIcons;
                default: return true;
            }
        }

        /// <summary>Turns one kind's tooltips on or off (the theme's own switch; used by tests and options screens).</summary>
        public void SetTooltipSwitch(InventoryTooltipSwitch kind, bool value)
        {
            switch (kind)
            {
                case InventoryTooltipSwitch.Items: tooltipItems = value; break;
                case InventoryTooltipSwitch.StatusEffects: tooltipStatusEffects = value; break;
                case InventoryTooltipSwitch.Prices: tooltipPrices = value; break;
                case InventoryTooltipSwitch.Crafting: tooltipCrafting = value; break;
                case InventoryTooltipSwitch.Actions: tooltipActions = value; break;
                case InventoryTooltipSwitch.Equipment: tooltipEquipment = value; break;
                case InventoryTooltipSwitch.Capacity: tooltipCapacity = value; break;
                case InventoryTooltipSwitch.Hotbar: tooltipHotbar = value; break;
                case InventoryTooltipSwitch.SmallIcons: tooltipSmallIcons = value; break;
            }
        }

        /// <summary>Turns every tooltip on or off.</summary>
        public void SetShowTooltips(bool value) => showTooltips = value;

        public bool ShowUpgradePopups => showUpgradePopups;
        public bool UpgradePopupFailures => upgradePopupFailures;
        public float UpgradePopupInputLock => Mathf.Clamp(upgradePopupInputLock, 0f, 1f);
        public float UpgradePopupAutoClose => Mathf.Max(0f, upgradePopupAutoClose);
        public int UpgradePopupMaxQueue => Mathf.Clamp(upgradePopupMaxQueue, 1, 20);

        /// <summary>True when popups are on for this kind of upgrade (and for failures, when it is one).</summary>
        public bool ShowsUpgradePopup(InventoryUpgradeKind kind) =>
            showUpgradePopups && (kind == InventoryUpgradeKind.Enhance ? upgradePopupEnhance
                : kind == InventoryUpgradeKind.Enchant ? upgradePopupEnchant
                : kind == InventoryUpgradeKind.Craft ? upgradePopupCraft : upgradePopupSocket);

        /// <summary>True when <paramref name="report"/> gets a popup under this theme's switches.</summary>
        public bool ShowsUpgradePopup(InventoryUpgradeReport report) =>
            report != null && ShowsUpgradePopup(report.Kind) && (!report.IsFailure || upgradePopupFailures);

        /// <summary>Turns popups on or off for one kind of upgrade (used by tests and options screens).</summary>
        public void SetUpgradePopupSwitch(InventoryUpgradeKind kind, bool value)
        {
            switch (kind)
            {
                case InventoryUpgradeKind.Enhance: upgradePopupEnhance = value; break;
                case InventoryUpgradeKind.Enchant: upgradePopupEnchant = value; break;
                case InventoryUpgradeKind.Craft: upgradePopupCraft = value; break;
                default: upgradePopupSocket = value; break;
            }
        }

        /// <summary>Turns every upgrade popup on or off.</summary>
        public void SetShowUpgradePopups(bool value) => showUpgradePopups = value;
        public void SetUpgradePopupFailures(bool value) => upgradePopupFailures = value;
        public void SetUpgradePopupTiming(float inputLock, float autoClose)
        {
            upgradePopupInputLock = Mathf.Clamp(inputLock, 0f, 1f);
            upgradePopupAutoClose = Mathf.Max(0f, autoClose);
        }

        /// <summary>Colour of a durability bar at <paramref name="normalized"/> (0 to 1).</summary>
        public Color GetDurabilityColor(float normalized)
        {
            normalized = Mathf.Clamp01(normalized);
            if (!durabilityBanded) return Color.Lerp(durabilityLowColor, durabilityHighColor, normalized);
            if (normalized <= durabilityLowThreshold) return durabilityLowColor;
            return normalized < durabilityHighThreshold ? durabilityMidColor : durabilityHighColor;
        }

        public Color WindowColor => windowColor;
        public Color SurfaceColor => surfaceColor;
        public Color SurfaceRaisedColor => surfaceRaisedColor;
        public Color RuleColor => ruleColor;
        public Color DimColor => dimColor;
        public Color TextPrimaryColor => textPrimaryColor;
        public Color TextSecondaryColor => textSecondaryColor;
        public Color AccentColor => accentColor;
        public Color GainColor => gainColor;
        public Color LossColor => lossColor;
        public Color InfoColor => infoColor;
        public TMP_FontAsset FontAsset => fontAsset;
        public IReadOnlyList<ControlPromptSet> ControlPromptSets => controlPromptSets;
        public InventoryThemeTypeScale TypeScale => typeScale ?? (typeScale = new InventoryThemeTypeScale());
        public Color FocusFrameColor => focusFrameColor;
        public float FocusFrameThickness => focusFrameThickness;
        public float FocusFramePadding => focusFramePadding;
        public float FocusPulseMinimumAlpha => focusPulseMinimumAlpha;
        public float FocusPulseSpeed => focusPulseSpeed;
        public Sprite DiamondFilled => diamondFilled;
        public Sprite DiamondOutline => diamondOutline;
        public Sprite DiamondDashed => diamondDashed;
        public Sprite DiamondCheck => diamondCheck;
        public Sprite Chevron => chevron;
        public Sprite DottedLine => dottedLine;
        public Sprite Pill => pill;
        public Sprite FocusFrame => focusFrame;

        /// <summary>Tint for a count that is satisfied (accent) or short (loss); the pill background uses the same hue at low alpha.</summary>
        public Color GetTallyColor(bool satisfied) => satisfied ? accentColor : lossColor;

        public Sprite SlotBackground => slotBackground;
        public Sprite SelectionCorners => selectionCorners;
        public Color EmptySlotColor => emptySlotColor;
        public Color EmptySlotAccentColor => emptySlotAccentColor;
        public Color HoverSlotColor => hoverSlotColor;
        public Color SelectedSlotColor => selectedSlotColor;
        public Color DisabledSlotColor => disabledSlotColor;

        public Color GetSlotColor(bool isSelected, bool isHovered, bool interactable = true)
        {
            if (!interactable) return disabledSlotColor;
            if (isHovered) return hoverSlotColor;
            if (isSelected) return selectedSlotColor;
            return emptySlotColor;
        }

        public Color GetRarityColor(InventoryItemRarity rarity)
        {
            switch (rarity)
            {
                case InventoryItemRarity.Uncommon: return uncommonColor;
                case InventoryItemRarity.Rare: return rareColor;
                case InventoryItemRarity.Epic: return epicColor;
                case InventoryItemRarity.Legendary: return legendaryColor;
                default: return commonColor;
            }
        }

        /// <summary>The ColorTint block for a themed action button of the given semantic role.</summary>
        public ColorBlock GetButtonColors(InventoryButtonRole role)
        {
            switch (role)
            {
                case InventoryButtonRole.Positive: return positiveButtonColors;
                case InventoryButtonRole.Neutral: return neutralButtonColors;
                case InventoryButtonRole.Destructive: return destructiveButtonColors;
                default: return primaryButtonColors;
            }
        }

        // ─── Colour roles ──────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Raised when a theme's values change: edited in the inspector during Play mode, or set from code.</summary>
        public static event Action<InventoryUITheme> Changed;

        // Play mode without a domain reload keeps statics: drop listeners left from the last run.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;

        [NonSerialized] private int version;
        [NonSerialized] private int fingerprintVersion = -1;
        [NonSerialized] private string fingerprint;

        /// <summary>Goes up every time a value changes, so views can skip work when nothing did.</summary>
        public int Version => version;

        /// <summary>The colour for <paramref name="role"/>. <see cref="InventoryThemeColor.None"/> is white.</summary>
        public Color GetColor(InventoryThemeColor role)
        {
            switch (role)
            {
                case InventoryThemeColor.Window: return windowColor;
                case InventoryThemeColor.Surface: return surfaceColor;
                case InventoryThemeColor.SurfaceRaised: return surfaceRaisedColor;
                case InventoryThemeColor.EmptyCell: return emptyCellColor;
                case InventoryThemeColor.Rule: return ruleColor;
                case InventoryThemeColor.Dim: return dimColor;
                case InventoryThemeColor.Shade: return shadeColor;
                case InventoryThemeColor.TextPrimary: return textPrimaryColor;
                case InventoryThemeColor.TextSecondary: return textSecondaryColor;
                case InventoryThemeColor.OnAccent: return onAccentTextColor;
                case InventoryThemeColor.Accent: return accentColor;
                case InventoryThemeColor.Gain: return gainColor;
                case InventoryThemeColor.Loss: return lossColor;
                case InventoryThemeColor.Info: return infoColor;
                case InventoryThemeColor.Destructive: return destructiveColor;
                case InventoryThemeColor.Enchant: return enchantColor;
                case InventoryThemeColor.GemFallback: return gemFallbackColor;
                case InventoryThemeColor.FocusFrame: return focusFrameColor;
                case InventoryThemeColor.HotbarEquippedEdge: return hotbarEquippedEdgeColor;
                case InventoryThemeColor.HotbarActiveEdge: return hotbarActiveEdgeColor;
                case InventoryThemeColor.EmptySlotAccent: return emptySlotAccentColor;
                case InventoryThemeColor.RarityCommon: return commonColor;
                case InventoryThemeColor.RarityUncommon: return uncommonColor;
                case InventoryThemeColor.RarityRare: return rareColor;
                case InventoryThemeColor.RarityEpic: return epicColor;
                case InventoryThemeColor.RarityLegendary: return legendaryColor;
                default: return Color.white;
            }
        }

        /// <summary>Changes the colour for <paramref name="role"/> at runtime and tells every view using this theme.</summary>
        public void SetColor(InventoryThemeColor role, Color value)
        {
            switch (role)
            {
                case InventoryThemeColor.Window: windowColor = value; break;
                case InventoryThemeColor.Surface: surfaceColor = value; break;
                case InventoryThemeColor.SurfaceRaised: surfaceRaisedColor = value; break;
                case InventoryThemeColor.EmptyCell: emptyCellColor = value; break;
                case InventoryThemeColor.Rule: ruleColor = value; break;
                case InventoryThemeColor.Dim: dimColor = value; break;
                case InventoryThemeColor.Shade: shadeColor = value; break;
                case InventoryThemeColor.TextPrimary: textPrimaryColor = value; break;
                case InventoryThemeColor.TextSecondary: textSecondaryColor = value; break;
                case InventoryThemeColor.OnAccent: onAccentTextColor = value; break;
                case InventoryThemeColor.Accent: accentColor = value; break;
                case InventoryThemeColor.Gain: gainColor = value; break;
                case InventoryThemeColor.Loss: lossColor = value; break;
                case InventoryThemeColor.Info: infoColor = value; break;
                case InventoryThemeColor.Destructive: destructiveColor = value; break;
                case InventoryThemeColor.Enchant: enchantColor = value; break;
                case InventoryThemeColor.GemFallback: gemFallbackColor = value; break;
                case InventoryThemeColor.FocusFrame: focusFrameColor = value; break;
                case InventoryThemeColor.HotbarEquippedEdge: hotbarEquippedEdgeColor = value; break;
                case InventoryThemeColor.HotbarActiveEdge: hotbarActiveEdgeColor = value; break;
                case InventoryThemeColor.EmptySlotAccent: emptySlotAccentColor = value; break;
                case InventoryThemeColor.RarityCommon: commonColor = value; break;
                case InventoryThemeColor.RarityUncommon: uncommonColor = value; break;
                case InventoryThemeColor.RarityRare: rareColor = value; break;
                case InventoryThemeColor.RarityEpic: epicColor = value; break;
                case InventoryThemeColor.RarityLegendary: legendaryColor = value; break;
                default: return;
            }
            NotifyChanged();
        }

        /// <summary>Call after changing several values from code, so views recolour once.</summary>
        public void NotifyChanged()
        {
            version++;
            Changed?.Invoke(this);
        }

        /// <summary>
        /// A short text that changes whenever any colour, the font, or a button palette changes. Scopes compare it with
        /// what they last applied, so a UI is recoloured on start only when the theme was edited since.
        /// </summary>
        public string Fingerprint
        {
            get
            {
                if (fingerprint != null && fingerprintVersion == version) return fingerprint;
                unchecked
                {
                    int hash = 17;
                    foreach (InventoryThemeColor role in InventoryThemeColors.All) hash = hash * 31 + Quantize(GetColor(role));
                    foreach (InventoryButtonRole role in (InventoryButtonRole[])Enum.GetValues(typeof(InventoryButtonRole)))
                    {
                        ColorBlock block = GetButtonColors(role);
                        hash = hash * 31 + Quantize(block.normalColor);
                        hash = hash * 31 + Quantize(block.highlightedColor);
                        hash = hash * 31 + Quantize(block.pressedColor);
                    }
                    hash = hash * 31 + (fontAsset != null ? fontAsset.name.GetHashCode() : 0);
                    fingerprint = hash.ToString("x8");
                }
                fingerprintVersion = version;
                return fingerprint;
            }
        }

        private static int Quantize(Color color)
        {
            Color32 c = color;
            return (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        private void OnValidate()
        {
            version++;
            // Edit-mode changes do not recolour scene objects (that would write overrides onto prefab instances); use
            // Apply to UI on the Helper's Themes page. In Play mode every open UI follows at once.
            if (Application.isPlaying) Changed?.Invoke(this);
        }

        // Shared disabled tint so every role greys out identically; selected mirrors highlighted like the shipped UI.
        private static readonly Color DisabledButtonColor = new Color(0.061f, 0.070f, 0.080f, 0.45f);

        private static ColorBlock MakeButtonColors(Color normal, Color highlighted, Color pressed)
        {
            return new ColorBlock
            {
                normalColor = normal,
                highlightedColor = highlighted,
                pressedColor = pressed,
                selectedColor = highlighted,
                disabledColor = DisabledButtonColor,
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
        }

#if UNITY_EDITOR
        /// <summary>Editor setup: the QuestForge item-state palette.</summary>
        public void EditorSetItemStates(Color low, Color mid, Color high, bool banded, Color equippedEdge, Color activeEdge,
            Color emptyCell, Color destructive, Color onAccent, Color gemFallback, Color enchant)
        {
            durabilityLowColor = low;
            durabilityMidColor = mid;
            durabilityHighColor = high;
            durabilityBanded = banded;
            hotbarEquippedEdgeColor = equippedEdge;
            hotbarActiveEdgeColor = activeEdge;
            emptyCellColor = emptyCell;
            destructiveColor = destructive;
            onAccentTextColor = onAccent;
            gemFallbackColor = gemFallback;
            enchantColor = enchant;
        }

        public void EditorSetAssets(Sprite background, Sprite corners)
        {
            slotBackground = background;
            selectionCorners = corners;
        }
#endif
    }
}
