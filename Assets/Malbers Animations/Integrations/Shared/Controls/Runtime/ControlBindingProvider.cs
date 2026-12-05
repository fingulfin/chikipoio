using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// Where a control acts. Two controls that act at the same time (share a context) can't use the same button.
    /// </summary>
    [Flags]
    public enum ControlContext
    {
        None = 0,
        /// <summary>Inventory and other menu screens.</summary>
        Menus = 1,
        /// <summary>Gameplay: the character, interaction, the hotbar.</summary>
        World = 2,
        /// <summary>A crafting station window.</summary>
        Station = 4,
        /// <summary>A conversation.</summary>
        Dialogue = 8,
        /// <summary>A quest journal.</summary>
        Journal = 16,
        /// <summary>A world map.</summary>
        Map = 32
    }

    /// <summary>Devices a control is locked on (it can't be rebound there).</summary>
    [Flags]
    public enum ControlDeviceMask
    {
        None = 0,
        KeyboardMouse = 1,
        Gamepad = 2,
        Both = KeyboardMouse | Gamepad
    }

    /// <summary>One row of the Controls screen: an action a product lets the player rebind (or shows read-only).</summary>
    public sealed class ControlBindingRow
    {
        /// <summary>The action's name inside its product; stable, and what the save file uses.</summary>
        public string Action;
        public string Label;
        public string LabelKey;
        public string Description;
        public string DescriptionKey;
        /// <summary>The section it's listed under, such as "character", "menus", "world", "hotbar" or "questforge".</summary>
        public string Section;
        public ControlContext Contexts;
        public ControlDeviceMask Locked;
        /// <summary>Shown but not rebindable (sticks and axes).</summary>
        public bool ReadOnly;
        /// <summary>Not listed at all.</summary>
        public bool Hidden;
        /// <summary>When set, the row is switched off by a clash layout; the text says why ("Handled by the hotbar").</summary>
        public string OffReason;
        /// <summary>Opens or closes menus or pauses; menu buttons may share Start with each other.</summary>
        public bool IsMenuButton;
        /// <summary>
        /// Rows that may share this row's buttons: names of rows in the same product, or "provider/action" for another
        /// product's row (QuestForge's Submit and the character's Advance dialogue both use A in a conversation).
        /// </summary>
        public string[] SharesWith;
        /// <summary>The product's own object for this row, for its own use.</summary>
        public object Tag;

        public bool IsLockedOn(ControlDevice device) =>
            (Locked & (device == ControlDevice.Gamepad ? ControlDeviceMask.Gamepad : ControlDeviceMask.KeyboardMouse)) != 0;

        public bool IsOff => !string.IsNullOrEmpty(OffReason);

        public bool CanRebind(ControlDevice device) => !ReadOnly && !Hidden && !IsOff && !IsLockedOn(device);

        public override string ToString() => Section + "/" + Action;
    }

    /// <summary>
    /// One product's rebindable controls, as the shared Controls screen, the clash checks and the Helpers see them.
    /// Products register one with <see cref="ControlBindingProviders"/>; the screen lists whatever is registered.
    /// </summary>
    public interface IControlBindingProvider
    {
        /// <summary>Stable id, also used in the save file: "inventory-v3", "character", "questforge".</summary>
        string Id { get; }
        string DisplayName { get; }
        /// <summary>Lower first on the screen.</summary>
        int Order { get; }
        bool IsAvailable { get; }
        IReadOnlyList<ControlBindingRow> Rows { get; }

        /// <summary>The live action behind a row (for listening and prompts), or null.</summary>
        InputAction GetAction(ControlBindingRow row);
        /// <summary>The paths a row uses now on a device, one per binding (switched-off bindings are left out).</summary>
        IReadOnlyList<string> GetPaths(ControlBindingRow row, ControlDevice device);
        /// <summary>The path a row goes back to on Reset (its default, or the clash layout's).</summary>
        string GetDefaultPath(ControlBindingRow row, ControlDevice device);
        /// <summary>The binding index a rebind of this row on this device changes, or -1.</summary>
        int GetBindingIndex(ControlBindingRow row, ControlDevice device);

        /// <summary>Sets a row's control on a device (and switches off any second key there). Saved at once.</summary>
        bool Apply(ControlBindingRow row, ControlDevice device, string path);
        /// <summary>Puts a row back to its default on a device. Saved at once.</summary>
        bool Reset(ControlBindingRow row, ControlDevice device);
        /// <summary>Puts every row back. Saved at once.</summary>
        void ResetAll();

        /// <summary>Raised after any binding or the row list changes.</summary>
        event Action Changed;
    }

    /// <summary>The providers the shared Controls screen lists, in order.</summary>
    public static class ControlBindingProviders
    {
        private static readonly List<IControlBindingProvider> providers = new List<IControlBindingProvider>();

        /// <summary>Raised when a provider is added or removed, or any provider's bindings change.</summary>
        public static event Action Changed;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            providers.Clear();
            Changed = null;
        }

        public static IReadOnlyList<IControlBindingProvider> All
        {
            get
            {
                providers.RemoveAll(provider => provider == null || (provider is UnityEngine.Object unityObject && unityObject == null));
                return providers;
            }
        }

        public static void Register(IControlBindingProvider provider)
        {
            if (provider == null || providers.Contains(provider)) return;
            providers.Add(provider);
            providers.Sort((a, b) => a.Order.CompareTo(b.Order));
            provider.Changed += RaiseChanged;
            RaiseChanged();
        }

        public static void Unregister(IControlBindingProvider provider)
        {
            if (provider == null || !providers.Remove(provider)) return;
            provider.Changed -= RaiseChanged;
            RaiseChanged();
        }

        public static IControlBindingProvider Find(string id)
        {
            foreach (IControlBindingProvider provider in All)
                if (provider.Id == id && provider.IsAvailable) return provider;
            return null;
        }

        /// <summary>The first available provider with a row for <paramref name="action"/>.</summary>
        public static bool TryFindRow(string providerId, string action, out IControlBindingProvider provider, out ControlBindingRow row)
        {
            provider = Find(providerId);
            row = null;
            if (provider == null) return false;
            foreach (ControlBindingRow candidate in provider.Rows)
                if (candidate.Action == action) { row = candidate; return true; }
            return false;
        }

        /// <summary>Resets every provider (the screen's Reset all).</summary>
        public static void ResetAll()
        {
            foreach (IControlBindingProvider provider in new List<IControlBindingProvider>(All))
                if (provider.IsAvailable) provider.ResetAll();
        }

        public static void RaiseChanged() => Changed?.Invoke();
    }

    /// <summary>A row that already uses a control, found by <see cref="ControlConflicts.Find"/>.</summary>
    public readonly struct ControlConflict
    {
        public ControlConflict(IControlBindingProvider provider, ControlBindingRow row)
        {
            Provider = provider;
            Row = row;
        }

        public IControlBindingProvider Provider { get; }
        public ControlBindingRow Row { get; }
        public bool Exists => Provider != null && Row != null;
    }

    /// <summary>
    /// The shared clash rule: two rows that act at the same time (their contexts overlap) can't use the same control on
    /// the same device, across every installed product. Exceptions: a product can say two of its rows may share, and
    /// menu buttons (open inventory, pause) may share Start.
    /// </summary>
    public static class ControlConflicts
    {
        public static ControlConflict Find(IControlBindingProvider provider, ControlBindingRow row, ControlDevice device, string path)
        {
            if (provider == null || row == null || string.IsNullOrEmpty(path)) return default;
            foreach (IControlBindingProvider other in ControlBindingProviders.All)
            {
                if (!other.IsAvailable) continue;
                foreach (ControlBindingRow candidate in other.Rows)
                {
                    if (ReferenceEquals(candidate, row) || candidate.Hidden || candidate.IsOff) continue;
                    if ((candidate.Contexts & row.Contexts) == 0) continue;
                    if (MayShare(provider, row, other, candidate)) continue;
                    foreach (string used in other.GetPaths(candidate, device))
                        if (string.Equals(used, path, StringComparison.OrdinalIgnoreCase)) return new ControlConflict(other, candidate);
                }
            }
            return default;
        }

        /// <summary>Every clash that exists right now, for the Helper.</summary>
        public static List<(IControlBindingProvider, ControlBindingRow, IControlBindingProvider, ControlBindingRow, ControlDevice, string)> All()
        {
            var result = new List<(IControlBindingProvider, ControlBindingRow, IControlBindingProvider, ControlBindingRow, ControlDevice, string)>();
            var seen = new HashSet<string>();
            foreach (IControlBindingProvider provider in ControlBindingProviders.All)
            {
                if (!provider.IsAvailable) continue;
                foreach (ControlBindingRow row in provider.Rows)
                {
                    if (row.Hidden || row.IsOff) continue;
                    foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
                        foreach (string path in provider.GetPaths(row, device))
                        {
                            ControlConflict conflict = Find(provider, row, device, path);
                            if (!conflict.Exists) continue;
                            string a = provider.Id + "/" + row.Action, b = conflict.Provider.Id + "/" + conflict.Row.Action;
                            string key = string.CompareOrdinal(a, b) < 0 ? a + "|" + b + "|" + device : b + "|" + a + "|" + device;
                            if (seen.Add(key)) result.Add((provider, row, conflict.Provider, conflict.Row, device, path));
                        }
                }
            }
            return result;
        }

        public static bool MayShare(IControlBindingProvider providerA, ControlBindingRow a, IControlBindingProvider providerB, ControlBindingRow b)
        {
            if (a.IsMenuButton && b.IsMenuButton) return true;
            // Another product's row is named "provider/action", such as "character/AdvanceDialogue".
            if (providerA != providerB)
                return providerA != null && providerB != null && (Lists(a, providerB.Id + "/" + b.Action) || Lists(b, providerA.Id + "/" + a.Action));
            return Lists(a, b.Action) || Lists(b, a.Action);
        }

        private static bool Lists(ControlBindingRow row, string action)
        {
            if (row.SharesWith == null) return false;
            foreach (string name in row.SharesWith)
                if (name == action) return true;
            return false;
        }
    }
}
