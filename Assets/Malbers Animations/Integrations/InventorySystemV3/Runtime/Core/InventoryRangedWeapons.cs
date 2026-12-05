using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a character's drawn ranged weapon is doing, for the HUD's ammo counter.</summary>
    public interface IInventoryRangedWeaponState
    {
        /// <summary>The inventory this character's ammo lives in.</summary>
        InventoryV3Controller Inventory { get; }

        /// <summary>
        /// The ranged weapon in the character's hands, or false when none is drawn. A weapon with a chamber (a crossbow,
        /// a gun) also reports how many rounds are loaded and how many fit; <paramref name="chamberSize"/> is 0 without one.
        /// </summary>
        bool TryGetDrawn(out InventoryItemDefinition weapon, out int loaded, out int chamberSize);
    }

    /// <summary>Where the HUD finds the ranged weapon state. The Malbers Pouch bridge registers itself here.</summary>
    public static class InventoryRangedWeapons
    {
        private static readonly List<IInventoryRangedWeaponState> sources = new List<IInventoryRangedWeaponState>();

        public static void Register(IInventoryRangedWeaponState source)
        {
            if (source != null && !sources.Contains(source)) sources.Add(source);
        }

        public static void Unregister(IInventoryRangedWeaponState source) => sources.Remove(source);

        /// <summary>The first registered source for this inventory (any source when <paramref name="inventory"/> is null).</summary>
        public static IInventoryRangedWeaponState For(InventoryV3Controller inventory)
        {
            for (int i = 0; i < sources.Count; i++)
                if (sources[i] != null && (inventory == null || sources[i].Inventory == inventory)) return sources[i];
            return null;
        }
    }
}
