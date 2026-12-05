using System;
using System.Collections.Generic;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// One rule of a clash layout: a product's own defaults, adjusted so products installed together never put two
    /// actions on one button. Either a new default for one action on one device (an empty path means "no button"), or
    /// the whole action switched off with a reason the Controls screen shows ("Handled by the hotbar").
    /// </summary>
    public sealed class ControlLayoutRule
    {
        public string Provider;
        public string Action;
        public ControlDevice Device;
        /// <summary>The new default for slot 0 on <see cref="Device"/>; null when the rule switches the action off.</summary>
        public string Path;
        /// <summary>When set, the action is switched off on both devices and this is shown instead of its buttons.</summary>
        public string OffReason;

        public bool SwitchesOff => !string.IsNullOrEmpty(OffReason);

        public static ControlLayoutRule Default(string provider, string action, ControlDevice device, string path) =>
            new ControlLayoutRule { Provider = provider, Action = action, Device = device, Path = path ?? string.Empty };

        public static ControlLayoutRule Off(string provider, string action, string reason) =>
            new ControlLayoutRule { Provider = provider, Action = action, OffReason = reason };
    }

    /// <summary>
    /// The clash layouts in force. A product registers its rules while the situation they fix exists (for example
    /// Inventory V3 managing the character's weapons) and removes them when it ends, which puts the buttons back.
    /// Layouts sit between each product's defaults and the player's own rebinds: Reset returns to them.
    /// </summary>
    public static class ControlLayouts
    {
        private static readonly Dictionary<object, List<ControlLayoutRule>> byOwner = new Dictionary<object, List<ControlLayoutRule>>();

        /// <summary>Raised when rules are added or removed.</summary>
        public static event Action Changed;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            byOwner.Clear();
            Changed = null;
        }

        /// <summary>Sets (replaces) the rules one owner contributes. An empty list removes them.</summary>
        public static void Set(object owner, IEnumerable<ControlLayoutRule> rules)
        {
            if (owner == null) return;
            var list = rules != null ? new List<ControlLayoutRule>(rules) : new List<ControlLayoutRule>();
            list.RemoveAll(rule => rule == null || string.IsNullOrEmpty(rule.Provider) || string.IsNullOrEmpty(rule.Action));
            bool had = byOwner.TryGetValue(owner, out List<ControlLayoutRule> previous);
            if (list.Count == 0)
            {
                if (!had) return;
                byOwner.Remove(owner);
            }
            else
            {
                if (had && Same(previous, list)) return;
                byOwner[owner] = list;
            }
            Changed?.Invoke();
        }

        public static void Remove(object owner) => Set(owner, null);

        /// <summary>Every rule for one product's action.</summary>
        public static List<ControlLayoutRule> For(string provider, string action)
        {
            var result = new List<ControlLayoutRule>();
            foreach (List<ControlLayoutRule> rules in byOwner.Values)
                foreach (ControlLayoutRule rule in rules)
                    if (rule.Provider == provider && rule.Action == action) result.Add(rule);
            return result;
        }

        /// <summary>Every action of one product that some rule touches.</summary>
        public static List<string> ActionsFor(string provider)
        {
            var result = new List<string>();
            foreach (List<ControlLayoutRule> rules in byOwner.Values)
                foreach (ControlLayoutRule rule in rules)
                    if (rule.Provider == provider && !result.Contains(rule.Action)) result.Add(rule.Action);
            return result;
        }

        /// <summary>The layout's default for one action on one device, or null when the layout doesn't change it.</summary>
        public static string DefaultFor(string provider, string action, ControlDevice device)
        {
            foreach (ControlLayoutRule rule in For(provider, action))
                if (!rule.SwitchesOff && rule.Device == device) return rule.Path;
            return null;
        }

        /// <summary>Why the layout switches an action off, or null.</summary>
        public static string OffReasonFor(string provider, string action)
        {
            foreach (ControlLayoutRule rule in For(provider, action))
                if (rule.SwitchesOff) return rule.OffReason;
            return null;
        }

        private static bool Same(List<ControlLayoutRule> a, List<ControlLayoutRule> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].Provider != b[i].Provider || a[i].Action != b[i].Action || a[i].Device != b[i].Device ||
                    a[i].Path != b[i].Path || a[i].OffReason != b[i].OffReason) return false;
            return true;
        }
    }
}
