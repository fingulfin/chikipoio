using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Player-facing inventory sections. The authoritative inventory remains a single
    /// container so quantities, transfers, hotbar bindings and persistence cannot diverge.
    /// Tabs are deterministic views over that container and preserve V2's routing semantics.
    /// </summary>
    public enum InventoryTabCategory
    {
        General,
        Weapons,
        Armour,
        Resources,
        KeyItems
    }

    public static class InventoryTabCategoryRules
    {
        public static InventoryTabCategory FromItem(InventoryItemDefinition definition)
        {
            if (definition == null)
            {
                return InventoryTabCategory.General;
            }

            switch (definition.Category)
            {
                case InventoryItemCategory.Weapon:
                case InventoryItemCategory.Ammo:
                    return InventoryTabCategory.Weapons;
                case InventoryItemCategory.Armour:
                    return InventoryTabCategory.Armour;
                case InventoryItemCategory.Resource:
                    return InventoryTabCategory.Resources;
                case InventoryItemCategory.KeyItem:
                    return InventoryTabCategory.KeyItems;
                default:
                    return InventoryTabCategory.General;
            }
        }

        public static bool Contains(InventoryTabCategory tab, InventoryItemDefinition definition)
        {
            return definition != null && FromItem(definition) == tab;
        }

        public static string DisplayName(InventoryTabCategory tab)
        {
            return tab == InventoryTabCategory.KeyItems ? "KEY ITEMS" : tab.ToString().ToUpperInvariant();
        }
    }
}
