using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Knows a weapon's own damage, before any inventory bonus. A Malbers Super Item weapon, for example, deals its
    /// prefab's Attack. The inventory's own bonuses (base stats, enhancement, gems, runes, enchantment) are added on top.
    /// </summary>
    public interface IInventoryWeaponDamageSource
    {
        /// <summary>The weapon's own damage, or false when this source doesn't know the item.</summary>
        bool TryGetBaseDamage(InventoryItemDefinition item, out float damage);
    }

    /// <summary>
    /// A weapon's full damage for the item screens: its own damage (from a registered <see cref="IInventoryWeaponDamageSource"/>)
    /// plus its inventory bonuses. Without a source the inventory bonus is the whole number.
    /// </summary>
    public static class InventoryWeaponDamage
    {
        private static readonly List<IInventoryWeaponDamageSource> sources = new List<IInventoryWeaponDamageSource>();

        public static void Register(IInventoryWeaponDamageSource source)
        {
            if (source != null && !sources.Contains(source)) sources.Add(source);
        }

        public static void Unregister(IInventoryWeaponDamageSource source) => sources.Remove(source);

        /// <summary>The weapon's own damage from the first source that knows it.</summary>
        public static bool TryGetBaseDamage(InventoryItemDefinition item, out float damage)
        {
            damage = 0f;
            if (item == null) return false;
            for (int i = 0; i < sources.Count; i++)
                if (sources[i] != null && sources[i].TryGetBaseDamage(item, out damage)) return true;
            return false;
        }

        /// <summary>True for an item that has damage to show: a weapon, anything with a damage source, or anything with a damage bonus.</summary>
        public static bool HasDamage(InventoryItemDefinition item, InventoryStatTotals totals) =>
            item != null && (item.Category == InventoryItemCategory.Weapon || TryGetBaseDamage(item, out _) ||
                             totals != null && totals.GetCombat(InventoryCombatModifier.Damage) != 0f);

        /// <summary>The weapon's own damage plus its inventory damage bonus (<paramref name="totals"/>, from the stat service).</summary>
        public static float Total(InventoryItemDefinition item, InventoryStatTotals totals, out float own, out float bonus)
        {
            TryGetBaseDamage(item, out own);
            bonus = totals != null ? totals.GetCombat(InventoryCombatModifier.Damage) : 0f;
            return own + bonus;
        }
    }
}
