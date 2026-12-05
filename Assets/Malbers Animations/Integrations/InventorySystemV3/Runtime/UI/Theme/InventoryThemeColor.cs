using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// What a colour is for. Every theme colour has a role; themed graphics store the role, not the colour, so they follow
    /// the theme. Values are serialised: never renumber them, only add.
    /// </summary>
    public enum InventoryThemeColor
    {
        /// <summary>Not themed: the graphic keeps its own colour.</summary>
        None = 0,

        Window = 1,
        Surface = 2,
        SurfaceRaised = 3,
        EmptyCell = 4,
        Rule = 5,
        Dim = 6,
        Shade = 7,

        TextPrimary = 10,
        TextSecondary = 11,
        OnAccent = 12,

        Accent = 20,
        Gain = 21,
        Loss = 22,
        Info = 23,
        Destructive = 24,
        Enchant = 25,
        GemFallback = 26,

        FocusFrame = 30,
        HotbarEquippedEdge = 31,
        HotbarActiveEdge = 32,
        EmptySlotAccent = 33,

        RarityCommon = 40,
        RarityUncommon = 41,
        RarityRare = 42,
        RarityEpic = 43,
        RarityLegendary = 44
    }

    /// <summary>Lists, groups, and plain names for <see cref="InventoryThemeColor"/>, used by inspectors, tools, and tests.</summary>
    public static class InventoryThemeColors
    {
        /// <summary>Every role except <see cref="InventoryThemeColor.None"/>, in inspector order.</summary>
        public static readonly InventoryThemeColor[] All =
        {
            InventoryThemeColor.Window, InventoryThemeColor.Surface, InventoryThemeColor.SurfaceRaised, InventoryThemeColor.EmptyCell,
            InventoryThemeColor.Rule, InventoryThemeColor.Dim, InventoryThemeColor.Shade,
            InventoryThemeColor.TextPrimary, InventoryThemeColor.TextSecondary, InventoryThemeColor.OnAccent,
            InventoryThemeColor.Accent, InventoryThemeColor.Gain, InventoryThemeColor.Loss, InventoryThemeColor.Info,
            InventoryThemeColor.Destructive, InventoryThemeColor.Enchant, InventoryThemeColor.GemFallback,
            InventoryThemeColor.FocusFrame, InventoryThemeColor.HotbarEquippedEdge, InventoryThemeColor.HotbarActiveEdge,
            InventoryThemeColor.EmptySlotAccent,
            InventoryThemeColor.RarityCommon, InventoryThemeColor.RarityUncommon, InventoryThemeColor.RarityRare,
            InventoryThemeColor.RarityEpic, InventoryThemeColor.RarityLegendary
        };

        public static InventoryThemeColor ForRarity(InventoryItemRarity rarity)
        {
            switch (rarity)
            {
                case InventoryItemRarity.Uncommon: return InventoryThemeColor.RarityUncommon;
                case InventoryItemRarity.Rare: return InventoryThemeColor.RarityRare;
                case InventoryItemRarity.Epic: return InventoryThemeColor.RarityEpic;
                case InventoryItemRarity.Legendary: return InventoryThemeColor.RarityLegendary;
                default: return InventoryThemeColor.RarityCommon;
            }
        }

        public static InventoryThemeColor ForKind(InventoryNotificationKind kind)
        {
            switch (kind)
            {
                case InventoryNotificationKind.Success: return InventoryThemeColor.Gain;
                case InventoryNotificationKind.Warning: return InventoryThemeColor.Accent;
                case InventoryNotificationKind.Error: return InventoryThemeColor.Loss;
                default: return InventoryThemeColor.Info;
            }
        }

        /// <summary>A plain-words name, such as "Raised surface".</summary>
        public static string DisplayName(InventoryThemeColor role)
        {
            switch (role)
            {
                case InventoryThemeColor.Window: return "Window";
                case InventoryThemeColor.Surface: return "Surface";
                case InventoryThemeColor.SurfaceRaised: return "Raised surface";
                case InventoryThemeColor.EmptyCell: return "Empty cell";
                case InventoryThemeColor.Rule: return "Rule lines";
                case InventoryThemeColor.Dim: return "Screen dim";
                case InventoryThemeColor.Shade: return "Shade";
                case InventoryThemeColor.TextPrimary: return "Text";
                case InventoryThemeColor.TextSecondary: return "Muted text";
                case InventoryThemeColor.OnAccent: return "Text on accent";
                case InventoryThemeColor.Accent: return "Accent";
                case InventoryThemeColor.Gain: return "Gain";
                case InventoryThemeColor.Loss: return "Loss";
                case InventoryThemeColor.Info: return "Information";
                case InventoryThemeColor.Destructive: return "Destructive";
                case InventoryThemeColor.Enchant: return "Enchanted";
                case InventoryThemeColor.GemFallback: return "Gem (default)";
                case InventoryThemeColor.FocusFrame: return "Focus frame";
                case InventoryThemeColor.HotbarEquippedEdge: return "Hotbar edge (equipped)";
                case InventoryThemeColor.HotbarActiveEdge: return "Hotbar edge (active)";
                case InventoryThemeColor.EmptySlotAccent: return "Empty slot edge";
                case InventoryThemeColor.RarityCommon: return "Common";
                case InventoryThemeColor.RarityUncommon: return "Uncommon";
                case InventoryThemeColor.RarityRare: return "Rare";
                case InventoryThemeColor.RarityEpic: return "Epic";
                case InventoryThemeColor.RarityLegendary: return "Legendary";
                default: return "None";
            }
        }

        /// <summary>The inspector group a role belongs to.</summary>
        public static string Group(InventoryThemeColor role)
        {
            int value = (int)role;
            if (value >= 40) return "Rarity";
            if (value >= 30) return "Item states";
            if (value >= 20) return "Accents and states";
            if (value >= 10) return "Text";
            return value > 0 ? "Surfaces" : string.Empty;
        }

        public static bool IsDefined(InventoryThemeColor role) => role != InventoryThemeColor.None && Enum.IsDefined(typeof(InventoryThemeColor), role);
    }
}
