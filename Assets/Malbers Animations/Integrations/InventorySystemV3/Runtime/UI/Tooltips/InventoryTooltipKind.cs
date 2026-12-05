namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a tooltip describes. Each kind has one built-in source (see <see cref="InventoryTooltipProviders"/>).</summary>
    public enum InventoryTooltipKind
    {
        /// <summary>An item in a bag, chest, loot or loadout slot. Subject: <see cref="InventorySlotState"/>.</summary>
        Item,
        /// <summary>One stat line of an item. Subject: <see cref="InventoryTooltipStat"/>.</summary>
        Stat,
        /// <summary>An item's enchantment. Subject: <see cref="InventorySlotState"/>.</summary>
        Enchantment,
        /// <summary>One socket of an item. Subject: <see cref="InventoryTooltipSocket"/>.</summary>
        Socket,
        /// <summary>A status effect on the player. Subject: <see cref="InventoryActiveStatusEffect"/>.</summary>
        StatusEffect,
        /// <summary>An equipment slot. Subject: <see cref="InventoryTooltipEquipmentSlot"/>.</summary>
        EquipmentSlot,
        /// <summary>The carry weight and slots. Subject: <see cref="InventoryV3Controller"/>.</summary>
        Capacity,
        /// <summary>A hotbar slot. Subject: <see cref="InventoryTooltipHotbar"/>.</summary>
        Hotbar,
        /// <summary>A shop price. Subject: <see cref="InventoryTooltipPrice"/>.</summary>
        Price,
        /// <summary>A crafting ingredient. Subject: <see cref="InventoryTooltipIngredient"/>.</summary>
        Ingredient,
        /// <summary>A button that can't be used now. Subject: <see cref="InventoryTooltipAction"/>.</summary>
        Action,
        /// <summary>A one-line explanation of an unlabelled icon. Subject: <see cref="InventoryTooltipSimple"/>.</summary>
        Simple,
        /// <summary>Customer UI: the <see cref="InventoryTooltip"/> component or an <see cref="IInventoryTooltipSource"/>.</summary>
        Custom
    }

    /// <summary>The theme's per-kind switches (TT-D13). Several kinds share one switch.</summary>
    public enum InventoryTooltipSwitch
    {
        Items,
        StatusEffects,
        Prices,
        Crafting,
        Actions,
        Equipment,
        Capacity,
        Hotbar,
        SmallIcons,
        /// <summary>Customer tooltips: only the master switch applies.</summary>
        Always
    }

    /// <summary>Colour of a tooltip line's value.</summary>
    public enum InventoryTooltipTone
    {
        Normal,
        Muted,
        Gain,
        Loss,
        Accent,
        Info,
        Enchant
    }

    public static class InventoryTooltipKinds
    {
        /// <summary>The theme switch that turns <paramref name="kind"/> on or off.</summary>
        public static InventoryTooltipSwitch SwitchOf(InventoryTooltipKind kind)
        {
            switch (kind)
            {
                case InventoryTooltipKind.Item:
                case InventoryTooltipKind.Stat:
                case InventoryTooltipKind.Enchantment:
                case InventoryTooltipKind.Socket: return InventoryTooltipSwitch.Items;
                case InventoryTooltipKind.StatusEffect: return InventoryTooltipSwitch.StatusEffects;
                case InventoryTooltipKind.EquipmentSlot: return InventoryTooltipSwitch.Equipment;
                case InventoryTooltipKind.Capacity: return InventoryTooltipSwitch.Capacity;
                case InventoryTooltipKind.Hotbar: return InventoryTooltipSwitch.Hotbar;
                case InventoryTooltipKind.Price: return InventoryTooltipSwitch.Prices;
                case InventoryTooltipKind.Ingredient: return InventoryTooltipSwitch.Crafting;
                case InventoryTooltipKind.Action: return InventoryTooltipSwitch.Actions;
                case InventoryTooltipKind.Simple: return InventoryTooltipSwitch.SmallIcons;
                default: return InventoryTooltipSwitch.Always;
            }
        }
    }
}
