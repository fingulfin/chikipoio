using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// What the Helper's Got a Bug? page puts in a report: the user's setup (filled in for them), what they were doing,
    /// a copy of Unity's Console, all formatted to paste into a Malbers Discord forum post. QuestForge has a twin
    /// (QuestForgeBugReport); the products ship separately, so neither depends on the other.
    /// </summary>
    public static class InventoryV3BugReport
    {
        public const string Product = "Inventory V3";
        public const string DiscordInvite = "https://discord.gg/evr5tSP";

        /// <summary>The longest message Discord accepts without Nitro.</summary>
        public const int DiscordLimit = 2000;

        public static readonly string[] HowOften = { "Every time", "Sometimes", "Only once" };

        /// <summary>One line of the setup list.</summary>
        public readonly struct SetupLine
        {
            public SetupLine(string label, string value)
            {
                Label = label;
                Value = value;
            }

            public string Label { get; }
            public string Value { get; }
        }

        /// <summary>What the user typed, kept for the editor session so a recompile doesn't lose it.</summary>
        public static class Answers
        {
            private const string Prefix = "Malbers.InventoryV3.Bug.";

            public static string Trying { get => SessionState.GetString(Prefix + "Trying", string.Empty); set => SessionState.SetString(Prefix + "Trying", value ?? string.Empty); }
            public static string Happened { get => SessionState.GetString(Prefix + "Happened", string.Empty); set => SessionState.SetString(Prefix + "Happened", value ?? string.Empty); }
            public static int Often { get => SessionState.GetInt(Prefix + "Often", -1); set => SessionState.SetInt(Prefix + "Often", value); }
            public static bool IncludeLogs { get => SessionState.GetBool(Prefix + "Logs", false); set => SessionState.SetBool(Prefix + "Logs", value); }
            public static string Console { get => SessionState.GetString(Prefix + "Console", string.Empty); set => SessionState.SetString(Prefix + "Console", value ?? string.Empty); }
            public static string ConsoleSummary { get => SessionState.GetString(Prefix + "ConsoleSummary", string.Empty); set => SessionState.SetString(Prefix + "ConsoleSummary", value ?? string.Empty); }

            public static void Clear()
            {
                Trying = Happened = Console = ConsoleSummary = string.Empty;
                Often = -1;
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // Setup
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Versions, pipeline, input, platform and the open scene: everything we'd ask for first.</summary>
        public static List<SetupLine> Setup(InventoryV3SceneReport status)
        {
            var lines = new List<SetupLine>
            {
                new SetupLine(Product, InventoryV3Version.Version),
                new SetupLine("Animal Controller", AnimalControllerVersion()),
                new SetupLine("QuestForge", InventoryQuestForgeIntegrationMenu.IsEnabled ? "installed, integration on" : "integration off"),
                new SetupLine("Unity", Application.unityVersion),
                new SetupLine("Render pipeline", RenderPipeline()),
                new SetupLine("Input", InputHandling()),
                new SetupLine("Cinemachine", PackageVersion("com.unity.cinemachine") ?? "not installed"),
                new SetupLine("Build target", EditorUserBuildSettings.activeBuildTarget.ToString()),
                new SetupLine("Computer", SystemInfo.operatingSystem),
                new SetupLine("Graphics", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})"),
                new SetupLine("Scene", SceneLine()),
                new SetupLine("Inventory in scene", InventoryLine(status)),
            };
            return lines;
        }

        /// <summary>Read by reflection so the report works whichever assembly the Animal Controller editor lives in.</summary>
        private static string AnimalControllerVersion()
        {
            foreach (Type type in TypeCache.GetTypesDerivedFrom<UnityEditor.Editor>())
            {
                if (type.FullName != "MalbersAnimations.Controller.MAnimalEditor") continue;
                FieldInfo field = type.GetField("Version", BindingFlags.Public | BindingFlags.Static);
                if (field != null) return field.GetValue(null) as string ?? "unknown";
            }
            return "unknown";
        }

        private static string RenderPipeline()
        {
            RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null) return "Built-in";
            string type = asset.GetType().Name;
            if (type.Contains("Universal")) return $"URP {PackageVersion("com.unity.render-pipelines.universal")} ({asset.name})";
            if (type.Contains("HDRender")) return $"HDRP {PackageVersion("com.unity.render-pipelines.high-definition")} ({asset.name})";
            return $"{type} ({asset.name})";
        }

        private static string InputHandling()
        {
#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
            const string handling = "Both";
#elif ENABLE_INPUT_SYSTEM
            const string handling = "Input System only";
#else
            const string handling = "Old Input Manager only";
#endif
            string package = PackageVersion("com.unity.inputsystem");
            return package == null ? handling : $"{handling} · Input System {package}";
        }

        private static string SceneLine()
        {
            Scene scene = SceneManager.GetActiveScene();
            string name = string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name;
            return EditorApplication.isPlaying ? name + " (in Play Mode)" : name;
        }

        private static string InventoryLine(InventoryV3SceneReport s)
        {
            if (s == null || !s.HasInventory) return "none";
            var parts = new List<string>
            {
                s.UiIsV2 ? "screens v2" : "screens v1",
                s.PlayerReady ? "player ready" : "player not set up",
                s.ControlsReady ? "controls ready" : "controls need attention",
                s.SavesReady ? (s.AutoSave ? "autosave on" : "autosave off") : "no save system",
            };
            int problems = Enum.GetValues(typeof(InventoryV3HelperArea)).Cast<InventoryV3HelperArea>().Sum(area => s.Blocking(area));
            if (problems > 0) parts.Add($"{problems} Helper warning(s)");
            return string.Join(", ", parts);
        }

        private static string PackageVersion(string name)
        {
            foreach (UnityEditor.PackageManager.PackageInfo package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
                if (package.name == name) return package.version;
            return null;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Console
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>A copy of the Console, newest last, with repeats folded together.</summary>
        public sealed class ConsoleCopy
        {
            public int Errors, Warnings, Logs, Shown;
            public string Text = string.Empty;

            public string Summary
            {
                get
                {
                    if (Errors + Warnings + Logs == 0) return "The Console was empty";
                    var parts = new List<string> { Count(Errors, "error"), Count(Warnings, "warning") };
                    if (Logs > 0) parts.Add(Count(Logs, "log"));
                    return string.Join(", ", parts) + $" · copied {DateTime.Now:HH:mm}";
                }
            }

            private static string Count(int count, string word) => $"{count} {word}{(count == 1 ? string.Empty : "s")}";
        }

        private sealed class Entry
        {
            public int Kind; // 0 error, 1 warning, 2 log
            public string Message;
            public int Count;
            public int Last;
        }

        // Bits of UnityEditor.LogEntry.mode (LogMessageFlags).
        private const int ErrorModes = 1 | 2 | 16 | 64 | 256 | 2048 | 131072 | 1048576 | 2097152 | 4194304;
        private const int WarningModes = 128 | 512 | 4096;

        // Bits of LogEntries.consoleFlags.
        private const int CollapseFlag = 1, ShowLogs = 1 << 7, ShowWarnings = 1 << 8, ShowErrors = 1 << 9;

        private const int MaxErrors = 15, MaxWarnings = 10, MaxLogs = 10;

        /// <summary>
        /// Reads Unity's Console. Every entry is read (the Console's own filters and Collapse are switched off for the
        /// moment it takes, then put back). Keeps the newest errors, warnings and, when asked, logs.
        /// </summary>
        public static ConsoleCopy CopyConsole(bool includeLogs)
        {
            var copy = new ConsoleCopy();
            Type entries = typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries");
            Type entryType = typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntry");
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            MethodInfo start = entries?.GetMethod("StartGettingEntries", any);
            MethodInfo get = entries?.GetMethod("GetEntryInternal", any);
            MethodInfo end = entries?.GetMethod("EndGettingEntries", any);
            PropertyInfo flags = entries?.GetProperty("consoleFlags", any);
            FieldInfo messageField = entryType?.GetField("message");
            FieldInfo modeField = entryType?.GetField("mode");
            if (start == null || get == null || end == null || messageField == null || modeField == null)
            {
                copy.Text = "(This version of Unity doesn't let the Helper read the Console. Copy it by hand: select the lines and press Ctrl+C.)";
                return copy;
            }

            var found = new Dictionary<string, Entry>();
            int oldFlags = flags != null ? (int)flags.GetValue(null) : 0;
            int wanted = (oldFlags & ~CollapseFlag) | ShowLogs | ShowWarnings | ShowErrors;
            bool changeFlags = flags != null && flags.CanWrite && wanted != oldFlags;
            try
            {
                if (changeFlags) flags.SetValue(null, wanted);
                int count = (int)start.Invoke(null, null);
                object entry = Activator.CreateInstance(entryType);
                for (int i = 0; i < count; i++)
                {
                    get.Invoke(null, new[] { (object)i, entry });
                    string message = (messageField.GetValue(entry) as string ?? string.Empty).TrimEnd();
                    int mode = (int)modeField.GetValue(entry);
                    int kind = (mode & ErrorModes) != 0 ? 0 : (mode & WarningModes) != 0 ? 1 : 2;
                    if (kind == 0) copy.Errors++; else if (kind == 1) copy.Warnings++; else copy.Logs++;
                    if (kind == 2 && !includeLogs) continue;
                    string key = kind + message;
                    if (!found.TryGetValue(key, out Entry known)) found[key] = known = new Entry { Kind = kind, Message = message };
                    known.Count++;
                    known.Last = i;
                }
            }
            finally
            {
                end.Invoke(null, null);
                if (changeFlags) flags.SetValue(null, oldFlags);
            }
            if (!includeLogs) copy.Logs = 0;

            List<Entry> kept = found.Values.Where(e => e.Kind == 0).OrderByDescending(e => e.Last).Take(MaxErrors)
                .Concat(found.Values.Where(e => e.Kind == 1).OrderByDescending(e => e.Last).Take(MaxWarnings))
                .Concat(found.Values.Where(e => e.Kind == 2).OrderByDescending(e => e.Last).Take(MaxLogs))
                .OrderBy(e => e.Last).ToList();
            copy.Shown = kept.Count;

            var text = new StringBuilder();
            int total = found.Count;
            if (total > kept.Count) text.AppendLine($"(newest {kept.Count} of {total} different messages)");
            foreach (Entry e in kept)
            {
                string[] lines = e.Message.Split('\n');
                text.Append(e.Kind == 0 ? "[Error] " : e.Kind == 1 ? "[Warning] " : "[Log] ").Append(lines[0].TrimEnd());
                if (e.Count > 1) text.Append($"  (x{e.Count})");
                text.AppendLine();
                int stack = e.Kind == 0 ? 6 : e.Kind == 1 ? 2 : 0;
                foreach (string line in lines.Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("UnityEngine.Debug:", StringComparison.Ordinal)).Take(stack))
                    text.Append("    ").AppendLine(line);
            }
            copy.Text = text.ToString().TrimEnd();
            return copy;
        }

        // ---------------------------------------------------------------------------------------------------------
        // The report
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>A forum post title from the first words of what the user was doing.</summary>
        public static string Title()
        {
            string trying = (Answers.Trying ?? string.Empty).Trim().Split('\n')[0].Trim();
            if (trying.Length > 70) trying = trying.Substring(0, 67).TrimEnd() + "...";
            return $"[{Product}] " + (trying.Length > 0 ? trying : "short description of the bug");
        }

        /// <summary>The whole report in Discord markdown.</summary>
        public static string Compose(IEnumerable<SetupLine> setup, bool withConsole = true)
        {
            var text = new StringBuilder();
            text.AppendLine($"**{Title()}**");
            text.AppendLine();
            text.AppendLine("**What I was trying to do**");
            text.AppendLine(Answer(Answers.Trying));
            text.AppendLine();
            text.AppendLine("**What happened**");
            text.AppendLine(Answer(Answers.Happened));
            text.AppendLine();
            int often = Answers.Often;
            text.AppendLine("**How often:** " + (often >= 0 && often < HowOften.Length ? HowOften[often] : "not said"));
            text.AppendLine();
            text.AppendLine("**Setup**");
            foreach (SetupLine line in setup) text.AppendLine($"- {line.Label}: {line.Value}");
            if (withConsole)
            {
                text.AppendLine();
                if (string.IsNullOrEmpty(Answers.Console))
                    text.AppendLine("**Console:** not copied");
                else
                {
                    text.AppendLine($"**Console** ({Answers.ConsoleSummary})");
                    text.AppendLine("```");
                    text.AppendLine(Answers.Console.Replace("```", "'''"));
                    text.AppendLine("```");
                }
            }
            return text.ToString().TrimEnd();
        }

        private static string Answer(string value) => string.IsNullOrWhiteSpace(value) ? "_(not filled in)_" : value.Trim();
    }
}
