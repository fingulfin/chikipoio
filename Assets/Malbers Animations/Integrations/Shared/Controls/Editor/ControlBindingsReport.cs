using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.Controls.EditorTools
{
    public enum ControlCheckState { Pass, Info, Warning, Error }

    /// <summary>One check on a Helper's Controls page, with an optional one-click Fix.</summary>
    public sealed class ControlBindingsCheck
    {
        public ControlCheckState State;
        public string Label;
        public string Detail;
        public string FixLabel;
        public Action Fix;
        public UnityEngine.Object Context;

        public static ControlBindingsCheck Pass(string label, string detail = null) => new ControlBindingsCheck { State = ControlCheckState.Pass, Label = label, Detail = detail };
        public static ControlBindingsCheck Info(string label, string detail) => new ControlBindingsCheck { State = ControlCheckState.Info, Label = label, Detail = detail };
        public static ControlBindingsCheck Warning(string label, string detail) => new ControlBindingsCheck { State = ControlCheckState.Warning, Label = label, Detail = detail };

        public ControlBindingsCheck WithFix(string label, Action fix)
        {
            FixLabel = label;
            Fix = fix;
            return this;
        }
    }

    /// <summary>One row of the bindings table: every product's controls, on keyboard and gamepad.</summary>
    public sealed class ControlBindingsReportRow
    {
        public string ProviderId;
        public string ProviderName;
        public string Section;
        public string Action;
        public string Label;
        public ControlContext Contexts;
        public string Keyboard;
        public string Gamepad;
        /// <summary>The control paths behind <see cref="Keyboard"/> and <see cref="Gamepad"/>, for icons.</summary>
        public readonly List<string> KeyboardPaths = new List<string>();
        public readonly List<string> GamepadPaths = new List<string>();
        public bool Locked;
        public bool ReadOnly;
        public string OffReason;
        /// <summary>The other row this one clashes with on the keyboard or the gamepad, or null.</summary>
        public string ClashKeyboard;
        public string ClashGamepad;
        public bool Clashes => !string.IsNullOrEmpty(ClashKeyboard) || !string.IsNullOrEmpty(ClashGamepad);
    }

    /// <summary>
    /// A product's part of the report. In edit mode it makes short-lived providers from the scene and its assets (they
    /// never read or write anyone's saved rebinds) and removes them again; in play mode the live providers are used.
    /// </summary>
    public interface IControlBindingsReportSource
    {
        /// <summary>Edit mode: the providers and clash layout this product would have when the scene plays.</summary>
        void BeginEditTime(List<IControlBindingProvider> providers);
        /// <summary>Edit mode: removes whatever <see cref="BeginEditTime"/> made.</summary>
        void EndEditTime();
        /// <summary>This product's checks.</summary>
        void AddChecks(List<ControlBindingsCheck> checks, bool playing);
    }

    /// <summary>The shared bindings table and checks, for every product's Helper (CONTROL_REBINDING_PLAN 4.9).</summary>
    public sealed class ControlBindingsReport
    {
        private static readonly List<IControlBindingsReportSource> sources = new List<IControlBindingsReportSource>();

        public readonly List<ControlBindingsReportRow> Rows = new List<ControlBindingsReportRow>();
        public readonly List<ControlBindingsCheck> Checks = new List<ControlBindingsCheck>();
        public int ClashCount;

        /// <summary>Adds a product's part (products call this from an [InitializeOnLoad] class). Safe to call often.</summary>
        public static void AddSource(IControlBindingsReportSource source)
        {
            if (source != null && !sources.Exists(existing => existing.GetType() == source.GetType())) sources.Add(source);
        }

        /// <summary>Removes a product's part again (tests and tools that add a temporary one).</summary>
        public static void RemoveSource(IControlBindingsReportSource source) => sources.Remove(source);

        /// <summary>Builds the table and checks now.</summary>
        public static ControlBindingsReport Build()
        {
            var report = new ControlBindingsReport();
            bool playing = Application.isPlaying;
            var made = new List<IControlBindingProvider>();
            try
            {
                if (!playing)
                    foreach (IControlBindingsReportSource source in sources)
                    {
                        try { source.BeginEditTime(made); }
                        catch (Exception exception) { report.Checks.Add(ControlBindingsCheck.Warning("A controls report part failed", exception.Message)); }
                    }
                RegisterUnique(made);
                report.Fill();
            }
            finally
            {
                foreach (IControlBindingProvider provider in made) ControlBindingProviders.Unregister(provider);
                if (!playing)
                    foreach (IControlBindingsReportSource source in sources)
                    {
                        try { source.EndEditTime(); }
                        catch (Exception exception) { Debug.LogWarning("[Malbers Controls] " + exception.Message); }
                    }
            }

            foreach (IControlBindingsReportSource source in sources)
            {
                try { source.AddChecks(report.Checks, playing); }
                catch (Exception exception) { report.Checks.Add(ControlBindingsCheck.Warning("A controls check failed", exception.Message)); }
            }
            report.Checks.Insert(0, report.ClashCount == 0
                ? ControlBindingsCheck.Pass("No button does two things", "Every installed product, on keyboard and gamepad.")
                : ControlBindingsCheck.Warning($"{report.ClashCount} button{(report.ClashCount == 1 ? "" : "s")} do two things at the same time",
                    "Players can move one on the Controls screen; to change a default, rebind it in its product's input asset. " +
                    string.Join(" · ", report.ClashLines)));
            if (!SharedControlsVersion.AtLeast(1))
                report.Checks.Add(ControlBindingsCheck.Warning("The shared controls folder is out of date",
                    "Malbers Animations/Shared/Controls is older than this product needs. Re-import the newest package."));
            return report;
        }

        /// <summary>
        /// Which row, if any, uses <paramref name="path"/> on <paramref name="device"/> while <paramref name="contexts"/>
        /// are live, across every installed product as the scene would play (edit mode builds the same short-lived
        /// providers and clash layout as the report). For setup tools that add default controls, so a Fix never creates
        /// a clash with another product. Providers in <paramref name="ignoreProviders"/> are skipped (usually the tool's
        /// own and the character, which the tool checks itself). Returns "Swap hands (Inventory)" or null.
        /// </summary>
        public static string FindUserOf(string path, ControlDevice device, ControlContext contexts, params string[] ignoreProviders)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string found = null;
            RunWithProviders(() =>
            {
                foreach (IControlBindingProvider provider in ControlBindingProviders.All)
                {
                    if (!provider.IsAvailable || Array.IndexOf(ignoreProviders ?? Array.Empty<string>(), provider.Id) >= 0) continue;
                    foreach (ControlBindingRow row in provider.Rows)
                    {
                        if (row.Hidden || row.IsOff || (row.Contexts & contexts) == 0) continue;
                        foreach (string used in provider.GetPaths(row, device))
                            if (string.Equals(used, path, StringComparison.OrdinalIgnoreCase))
                            {
                                found = Name(row) + " (" + provider.DisplayName + ")";
                                return;
                            }
                    }
                }
            });
            return found;
        }

        // Edit mode: registers every source's short-lived providers and layout around the query, then removes them.
        private static void RunWithProviders(Action query)
        {
            bool playing = Application.isPlaying;
            var made = new List<IControlBindingProvider>();
            try
            {
                if (!playing)
                    foreach (IControlBindingsReportSource source in sources)
                    {
                        try { source.BeginEditTime(made); }
                        catch (Exception exception) { Debug.LogWarning("[Malbers Controls] " + exception.Message); }
                    }
                RegisterUnique(made);
                query();
            }
            finally
            {
                foreach (IControlBindingProvider provider in made) ControlBindingProviders.Unregister(provider);
                if (!playing)
                    foreach (IControlBindingsReportSource source in sources)
                    {
                        try { source.EndEditTime(); }
                        catch (Exception exception) { Debug.LogWarning("[Malbers Controls] " + exception.Message); }
                    }
            }
        }

        // Several products may each make the same provider (both list the player's Character section, say): the first one
        // with an id is used, and ids already registered live are left alone.
        private static void RegisterUnique(List<IControlBindingProvider> made)
        {
            for (int i = 0; i < made.Count; i++)
            {
                bool taken = ControlBindingProviders.Find(made[i].Id) != null;
                if (taken)
                {
                    made.RemoveAt(i--);
                    continue;
                }
                ControlBindingProviders.Register(made[i]);
            }
        }

        private readonly List<string> ClashLines = new List<string>();

        private void Fill()
        {
            var clashes = ControlConflicts.All();
            ClashCount = clashes.Count;
            foreach ((IControlBindingProvider a, ControlBindingRow rowA, IControlBindingProvider b, ControlBindingRow rowB, ControlDevice device, string path) in clashes)
                ClashLines.Add($"{Name(rowA)} and {Name(rowB)} on {ControlNames.ShortName(path)}");

            foreach (IControlBindingProvider provider in ControlBindingProviders.All)
            {
                if (!provider.IsAvailable) continue;
                foreach (ControlBindingRow row in provider.Rows)
                {
                    if (row.Hidden) continue;
                    var entry = new ControlBindingsReportRow
                    {
                        ProviderId = provider.Id,
                        ProviderName = provider.DisplayName,
                        Section = row.Section,
                        Action = row.Action,
                        Label = Name(row),
                        Contexts = row.Contexts,
                        Keyboard = Paths(provider, row, ControlDevice.KeyboardMouse),
                        Gamepad = Paths(provider, row, ControlDevice.Gamepad),
                        Locked = row.Locked != ControlDeviceMask.None,
                        ReadOnly = row.ReadOnly,
                        OffReason = row.OffReason
                    };
                    if (!row.IsOff)
                    {
                        entry.KeyboardPaths.AddRange(provider.GetPaths(row, ControlDevice.KeyboardMouse));
                        entry.GamepadPaths.AddRange(provider.GetPaths(row, ControlDevice.Gamepad));
                    }
                    foreach (var clash in clashes)
                    {
                        ControlBindingRow other = ReferenceEquals(clash.Item2, row) ? clash.Item4 : ReferenceEquals(clash.Item4, row) ? clash.Item2 : null;
                        if (other == null) continue;
                        if (clash.Item5 == ControlDevice.Gamepad) entry.ClashGamepad = Name(other);
                        else entry.ClashKeyboard = Name(other);
                    }
                    Rows.Add(entry);
                }
            }
        }

        private static string Name(ControlBindingRow row) => string.IsNullOrEmpty(row.Label) ? row.Action : row.Label;

        private static string Paths(IControlBindingProvider provider, ControlBindingRow row, ControlDevice device)
        {
            if (row.IsOff) return "off";
            var names = new List<string>();
            foreach (string path in provider.GetPaths(row, device)) names.Add(ControlNames.ShortName(path));
            return names.Count > 0 ? string.Join(" · ", names) : "—";
        }
    }
}
