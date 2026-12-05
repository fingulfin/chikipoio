using System;
using System.Collections.Generic;
using MalbersAnimations.Controls;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Inventory V3's rows on the shared Controls screen: the menu, world and hotbar commands of the input router, with
    /// the router's own saving, locks and clash contexts. Interact is left out while a character drives interaction
    /// (its own Interact is listed in the Character section instead, so there's one Interact, CONTROL_REBINDING_PLAN RB-D4).
    /// </summary>
    public sealed class InventoryRouterBindingProvider : IControlBindingProvider, IControlBindingListening
    {
        public const string MenusSection = "inventory";
        public const string HotbarSection = "hotbar";
        private const string HotbarCycleAction = "HotbarCycle";

        private readonly InventoryInputRouter router;
        private List<ControlBindingRow> rows;

        public InventoryRouterBindingProvider(InventoryInputRouter router)
        {
            this.router = router;
            router.BindingsChanged += HandleBindingsChanged;
            InventoryInteractBinding.Changed += HandleRowsChanged;
        }

        public string Id => InventoryInputRouter.StoreProvider;
        public string DisplayName => InventoryLocalization.Get("inventory-v3.controls.product", "Inventory");
        public int Order => 20;
        public bool IsAvailable => router != null && router.isActiveAndEnabled;
        public event Action Changed;

        public IReadOnlyList<ControlBindingRow> Rows => rows ??= BuildRows();

        /// <summary>Overrides whether Interact is left to the character (the Helper's report, before play).</summary>
        public bool? HideInteract { get; set; }

        public void Dispose()
        {
            if (router != null) router.BindingsChanged -= HandleBindingsChanged;
            InventoryInteractBinding.Changed -= HandleRowsChanged;
        }

        private List<ControlBindingRow> BuildRows()
        {
            var result = new List<ControlBindingRow>();
            bool characterInteracts = HideInteract ?? InventoryInteractBinding.HasCharacterAction;
            foreach (InventoryInputBindingEntry entry in InventoryInputBindingCatalog.Entries)
            {
                bool hotbar = entry.Group == InventoryInputGroup.Hotbar;
                result.Add(new ControlBindingRow
                {
                    Action = entry.ActionName,
                    Label = entry.Label,
                    LabelKey = entry.LabelKey,
                    Description = entry.Description,
                    Section = hotbar ? HotbarSection : MenusSection,
                    Contexts = ToContexts(entry.Contexts),
                    Locked = (entry.IsLockedOn(InventoryInputDeviceMode.KeyboardMouse) ? ControlDeviceMask.KeyboardMouse : ControlDeviceMask.None) |
                             (entry.IsLockedOn(InventoryInputDeviceMode.Gamepad) ? ControlDeviceMask.Gamepad : ControlDeviceMask.None),
                    Hidden = entry.ActionName == "Interact" && characterInteracts,
                    IsMenuButton = entry.ActionName == "ToggleInventory",
                    Tag = entry
                });
            }
            // The D-pad steps through the hotbar: shown first in the Hotbar section, read-only.
            int firstSlot = result.FindIndex(row => row.Section == HotbarSection);
            result.Insert(firstSlot < 0 ? result.Count : firstSlot, new ControlBindingRow
            {
                Action = HotbarCycleAction,
                Label = "Previous slot · Next slot",
                LabelKey = "inventory-v3.controls.hotbarcycle",
                Description = "Steps through the hotbar with the D-pad.",
                Section = HotbarSection,
                Contexts = ControlContext.World,
                ReadOnly = true
            });
            return result;
        }

        private static ControlContext ToContexts(InventoryInputContext contexts)
        {
            ControlContext result = ControlContext.None;
            if ((contexts & InventoryInputContext.Menus) != 0) result |= ControlContext.Menus;
            if ((contexts & InventoryInputContext.World) != 0) result |= ControlContext.World;
            if ((contexts & InventoryInputContext.Station) != 0) result |= ControlContext.Station;
            return result;
        }

        private static InventoryInputDeviceMode Mode(ControlDevice device) =>
            device == ControlDevice.Gamepad ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse;

        public InputAction GetAction(ControlBindingRow row) => row != null ? router.FindAction(row.Action) : null;

        public IReadOnlyList<string> GetPaths(ControlBindingRow row, ControlDevice device)
        {
            var paths = new List<string>();
            if (row == null) return paths;
            if (row.Action == HotbarCycleAction)
            {
                InputAction cycle = router.FindAction(HotbarCycleAction);
                if (cycle != null)
                    foreach (InputBinding binding in cycle.bindings)
                        if (binding.isPartOfComposite && ControlDevices.Of(binding.effectivePath) == device) paths.Add(binding.effectivePath);
                return paths;
            }
            string path = router.GetEffectivePath(row.Action, Mode(device));
            if (!string.IsNullOrEmpty(path)) paths.Add(path);
            return paths;
        }

        public string GetDefaultPath(ControlBindingRow row, ControlDevice device) =>
            row != null ? router.GetDefaultPath(row.Action, Mode(device)) : null;

        public int GetBindingIndex(ControlBindingRow row, ControlDevice device) =>
            row != null ? router.FindBindingIndex(row.Action, Mode(device)) : -1;

        public bool Apply(ControlBindingRow row, ControlDevice device, string path) =>
            row != null && row.CanRebind(device) && router.ApplyBindingOverride(row.Action, Mode(device), path);

        public bool Reset(ControlBindingRow row, ControlDevice device) =>
            row != null && !row.ReadOnly && router.ResetBindingOverride(row.Action, Mode(device));

        public void ResetAll() => router.RemoveAllBindingOverrides();

        // Listening goes through the router, which pauses the inventory's commands while it waits.
        public bool StartListening(ControlBindingRow row, ControlDevice device, Action<string> completed, Action cancelled) =>
            row != null && router.StartInteractiveRebind(row.Action, Mode(device), completed, cancelled);

        public void CancelListening() => router.CancelInteractiveRebind();

        public bool IsListening => router.IsRebinding;

        private void HandleBindingsChanged() => Changed?.Invoke();

        private void HandleRowsChanged()
        {
            rows = null;
            Changed?.Invoke();
        }
    }
}
