using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Where a command acts. Two commands that share a context cannot share a control.</summary>
    [Flags]
    public enum InventoryInputContext
    {
        None = 0,
        /// <summary>Inventory and feature screens.</summary>
        Menus = 1,
        /// <summary>Gameplay: interaction and the hotbar.</summary>
        World = 2,
        /// <summary>The crafting station window, which adds Pin and a secondary action.</summary>
        Station = 4
    }

    /// <summary>Which devices a command's control is locked on: it can't be rebound there.</summary>
    [Flags]
    public enum InventoryInputLock
    {
        None = 0,
        KeyboardMouse = 1,
        Gamepad = 2,
        Both = KeyboardMouse | Gamepad
    }

    /// <summary>Which list section a command appears under on the controls screen.</summary>
    public enum InventoryInputGroup
    {
        Menus,
        World,
        Hotbar
    }

    /// <summary>One rebindable command: its router action, name, description, and contexts.</summary>
    public sealed class InventoryInputBindingEntry
    {
        public InventoryInputBindingEntry(string actionName, string labelKey, string label, string description, InventoryInputGroup group,
            InventoryInputContext contexts, InventoryInputLock locked = InventoryInputLock.None)
        {
            ActionName = actionName;
            LabelKey = labelKey;
            Label = label;
            Description = description;
            Group = group;
            Contexts = contexts;
            Lock = locked;
        }

        public string ActionName { get; }
        public string LabelKey { get; }
        public string Label { get; }
        public string Description { get; }
        public InventoryInputGroup Group { get; }
        public InventoryInputContext Contexts { get; }
        /// <summary>Devices this command's control is locked on (Start, Select and Back never move).</summary>
        public InventoryInputLock Lock { get; }

        public bool IsLockedOn(InventoryInputDeviceMode mode) =>
            (Lock & (mode == InventoryInputDeviceMode.Gamepad ? InventoryInputLock.Gamepad : InventoryInputLock.KeyboardMouse)) != 0;

        public string DisplayLabel => InventoryLocalization.Get(LabelKey, Label);
    }

    /// <summary>
    /// The rebindable Inventory V3 commands, and the rule for conflicts: two commands in the same context cannot use the
    /// same control on the same device. Sharing across contexts is allowed and used by the defaults (E is Interact in the
    /// world and Next tab in menus; the gamepad's north button is Item actions in menus and Pin in the station window).
    /// </summary>
    public static class InventoryInputBindingCatalog
    {
        private static List<InventoryInputBindingEntry> entries;

        public static IReadOnlyList<InventoryInputBindingEntry> Entries
        {
            get
            {
                if (entries != null) return entries;
                const InventoryInputContext menus = InventoryInputContext.Menus;
                const InventoryInputContext world = InventoryInputContext.World;
                const InventoryInputContext station = InventoryInputContext.Station;
                entries = new List<InventoryInputBindingEntry>
                {
                    Entry("ToggleInventory", "Open inventory", "Opens and closes the inventory.", InventoryInputGroup.Menus, menus | world,
                        InventoryInputLock.Gamepad),
                    Entry("Submit", "Select", "Selects, confirms, or carries the focused item.", InventoryInputGroup.Menus, menus | station,
                        InventoryInputLock.Both),
                    Entry("Cancel", "Back", "Backs out one layer, or closes the screen.", InventoryInputGroup.Menus, menus | station,
                        InventoryInputLock.Both),
                    Entry("QuickTransfer", "Quick transfer", "Moves the focused stack across, or a screen's second action.", InventoryInputGroup.Menus, menus),
                    Entry("FocusActions", "Item actions", "Jumps to the item's actions, or a screen's main action (Take all, Buy).", InventoryInputGroup.Menus, menus),
                    Entry("PreviousTab", "Previous tab", "Switches to the tab on the left.", InventoryInputGroup.Menus, menus | station),
                    Entry("NextTab", "Next tab", "Switches to the tab on the right.", InventoryInputGroup.Menus, menus | station),
                    Entry("PreviousPage", "Previous page or less", "Pages back, or lowers an amount.", InventoryInputGroup.Menus, menus | station),
                    Entry("NextPage", "Next page or more", "Pages forward, or raises an amount.", InventoryInputGroup.Menus, menus | station),
                    Entry("Pin", "Pin recipe", "Pins the recipe to the tracker in the crafting station.", InventoryInputGroup.Menus, station),
                    Entry("Secondary", "Secondary action", "The crafting station's second action.", InventoryInputGroup.Menus, station),
                    Entry("Sort", "Sort list", "Changes how a shop's list is sorted.", InventoryInputGroup.Menus, menus),
                    Entry("MoreDetail", "More detail", "Hold over something with a tooltip to see more about it.", InventoryInputGroup.Menus, menus | station),
                    Entry("Interact", "Interact", "Picks up items and opens chests, vendors, and stations.", InventoryInputGroup.World, world),
                    Entry("SwapHands", "Swap hands", "Swaps the weapons in your main hand and off hand.", InventoryInputGroup.World, world),
                    Entry("NextAmmo", "Next ammo", "Switches your bow or gun to the next ammo in your bag.", InventoryInputGroup.World, world)
                };
                for (int i = 1; i <= 12; i++)
                    entries.Add(new InventoryInputBindingEntry($"Hotbar{i:00}", $"inventory-v3.controls.hotbar{i:00}", $"Hotbar slot {i}",
                        $"Uses the item in hotbar slot {i}.", InventoryInputGroup.Hotbar, world));
                return entries;
            }
        }

        public static InventoryInputBindingEntry Find(string actionName)
        {
            foreach (InventoryInputBindingEntry entry in Entries)
                if (entry.ActionName == actionName) return entry;
            return null;
        }

        /// <summary>
        /// True when a command's control can't be changed on a device: gamepad Start (open and close), and Select and Back
        /// on both devices. A player can always get back out of the menus, whatever else they rebind.
        /// </summary>
        public static bool IsLocked(string actionName, InventoryInputDeviceMode mode)
        {
            InventoryInputBindingEntry entry = Find(actionName);
            return entry != null && entry.IsLockedOn(mode);
        }

        /// <summary>
        /// The command that already uses <paramref name="controlPath"/> on this device in a context
        /// <paramref name="actionName"/> shares, or null when the control is free for it.
        /// </summary>
        public static InventoryInputBindingEntry FindConflict(InventoryInputRouter router, string actionName, InventoryInputDeviceMode mode,
            string controlPath)
        {
            InventoryInputBindingEntry mine = Find(actionName);
            if (router == null || mine == null || string.IsNullOrEmpty(controlPath)) return null;
            foreach (InventoryInputBindingEntry other in Entries)
            {
                if (other == mine || (other.Contexts & mine.Contexts) == 0) continue;
                string path = router.GetEffectivePath(other.ActionName, mode);
                if (!string.IsNullOrEmpty(path) && string.Equals(path, controlPath, StringComparison.OrdinalIgnoreCase)) return other;
            }
            return null;
        }

        /// <summary>The contexts a command acts in, for display.</summary>
        public static string ContextLabel(InventoryInputContext contexts)
        {
            var parts = new List<string>();
            if ((contexts & InventoryInputContext.Menus) != 0) parts.Add(InventoryLocalization.Get("inventory-v3.controls.context-menus", "Menus"));
            if ((contexts & InventoryInputContext.World) != 0) parts.Add(InventoryLocalization.Get("inventory-v3.controls.context-world", "World"));
            if ((contexts & InventoryInputContext.Station) != 0) parts.Add(InventoryLocalization.Get("inventory-v3.controls.context-station", "Crafting"));
            return string.Join(" · ", parts);
        }

        private static InventoryInputBindingEntry Entry(string action, string label, string description, InventoryInputGroup group,
            InventoryInputContext contexts, InventoryInputLock locked = InventoryInputLock.None) =>
            new InventoryInputBindingEntry(action, "inventory-v3.controls." + action.ToLowerInvariant(), label, description, group, contexts, locked);
    }
}
