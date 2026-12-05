using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Reduced motion for every Inventory V3 animation: fades, slides, pulses, and press scaling finish at once. It is on
    /// when the active theme's Reduce Motion is set, or when a game sets <see cref="ForceReduced"/> from its own
    /// accessibility settings.
    /// </summary>
    public static class InventoryMotion
    {
        private static InventoryUITheme activeTheme;

        /// <summary>Set from a game's settings to turn animations off regardless of the theme.</summary>
        public static bool ForceReduced { get; set; }

        /// <summary>The theme animations fall back to when they have none of their own (the inventory's theme).</summary>
        public static InventoryUITheme ActiveTheme
        {
            get => activeTheme;
            set { if (value != null) activeTheme = value; }
        }

        public static bool Reduced(InventoryUITheme theme = null)
        {
            if (ForceReduced) return true;
            InventoryUITheme source = theme != null ? theme : activeTheme;
            return source != null && source.ReduceMotion;
        }

        /// <summary>Set from a game's settings to halve status effect screen effects regardless of the theme.</summary>
        public static bool ForceReducedScreenEffects { get; set; }

        /// <summary>True when status effect screen effects (darkening, colour shifts, sway, muffling) are halved.</summary>
        public static bool ScreenEffectsReduced(InventoryUITheme theme = null)
        {
            if (ForceReducedScreenEffects) return true;
            InventoryUITheme source = theme != null ? theme : activeTheme;
            return source != null && source.ReduceScreenEffects;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            activeTheme = null;
            ForceReduced = false;
            ForceReducedScreenEffects = false;
        }
    }
}
