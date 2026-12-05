using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Proves Inventory V3 stands on its own. No asset, scene or editor script in the package may depend on the
    /// deprecated Inventory V2 folder, and every other outside dependency must come from a root a customer is
    /// guaranteed to have: Animal Controller (Malbers Common and Super Item), TextMesh Pro or Control Prompts. QuestForge is
    /// optional, so no asset may need it either: not QuestForge's own scripts or assets, and not V3's QuestForge-only
    /// scripts (whole files behind MALBERS_QUESTFORGE), which are missing scripts in projects without it.
    /// </summary>
    public static class InventoryV3IndependenceCheck
    {
        public enum Problem
        {
            /// <summary>Depends on the deprecated Inventory V2 folder.</summary>
            InventoryV2,
            /// <summary>Depends on a folder customers are not guaranteed to have.</summary>
            OutsideAllowedRoots,
            /// <summary>Needs QuestForge: one of its assets or scripts, or a V3 script that only exists with it.</summary>
            QuestForgeOnly,
            /// <summary>
            /// Needs Horse AnimSet Pro: its riding system (the HAP namespace, Common/Scripts/Riding System) or
            /// its folder. Customers have Animal Controller or Horse AnimSet Pro, so V3 may only use what Animal Controller
            /// ships, such as the IRider interface.
            /// </summary>
            HorseAnimSetProOnly
        }

        public readonly struct Finding
        {
            public readonly Problem Problem;
            public readonly string Source;
            public readonly string Dependency;

            public Finding(Problem problem, string source, string dependency)
            {
                Problem = problem;
                Source = source;
                Dependency = dependency;
            }

            public override string ToString() => $"{Problem}: {Source} -> {Dependency}";
        }

        // Split so this file does not report itself when scripts are scanned for the path.
        public const string InventoryV2Root = "Assets/Malbers Animations/Integrations/" + "InventorySystem/";
        public const string QuestForgeRoot = "Assets/Malbers Animations/Integrations/Malbers Quest Forge/";
        public const string QuestForgeSymbol = "MALBERS_QUESTFORGE";
        // Horse AnimSet Pro adds the riding system to Common and its own folder; plain Animal Controller has neither.
        public const string RidingSystemRoot = "Assets/Malbers Animations/Common/Scripts/Riding System/";
        public const string HorseAnimSetProRoot = "Assets/Malbers Animations/Horse AnimSet Pro/";
        // Split so this file does not report itself.
        public const string HorseAnimSetProNamespace = "MalbersAnimations." + "HAP";

        /// <summary>Folders outside the package that V3 may depend on.</summary>
        public static readonly string[] AllowedRoots =
        {
            "Assets/Malbers Animations/Common/",
            "Assets/Malbers Animations/Animal Controller/",
            // Not part of Animal Controller: V3's export includes them (see the dev Export Package menu), as QuestForge's does.
            "Assets/Malbers Animations/Shared/ControlPrompts/",
            "Assets/Malbers Animations/Shared/Controls/",
            "Assets/TextMesh Pro/",
            "Packages/",
        };

        /// <summary>Checks every asset and script in the package. An empty list means V3 stands alone.</summary>
        public static List<Finding> Run()
        {
            string root = InventoryV3HelperDocs.PackageRoot.TrimEnd('/');
            var findings = new List<Finding>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var questForgeOnly = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path) || !seen.Add(path)) continue;

                if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    ScanScript(path, findings);
                    continue;
                }

                foreach (string dependency in AssetDatabase.GetDependencies(path, false))
                {
                    if (!dependency.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                    if (dependency.StartsWith(root + "/", StringComparison.Ordinal))
                    {
                        if (dependency.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && IsQuestForgeOnlyScript(dependency, questForgeOnly))
                            findings.Add(new Finding(Problem.QuestForgeOnly, path, dependency));
                        continue;
                    }
                    Problem? problem = Classify(dependency);
                    if (problem.HasValue) findings.Add(new Finding(problem.Value, path, dependency));
                }
            }

            return findings;
        }

        /// <summary>Null when the dependency is allowed.</summary>
        public static Problem? Classify(string dependency)
        {
            if (dependency.StartsWith(InventoryV2Root, StringComparison.Ordinal)) return Problem.InventoryV2;
            if (dependency.StartsWith(QuestForgeRoot, StringComparison.Ordinal)) return Problem.QuestForgeOnly;
            if (dependency.StartsWith(RidingSystemRoot, StringComparison.Ordinal) ||
                dependency.StartsWith(HorseAnimSetProRoot, StringComparison.Ordinal)) return Problem.HorseAnimSetProOnly;
            foreach (string allowed in AllowedRoots)
                if (dependency.StartsWith(allowed, StringComparison.Ordinal)) return null;
            return Problem.OutsideAllowedRoots;
        }

        /// <summary>True for a script that is entirely behind MALBERS_QUESTFORGE, so its classes don't exist without QuestForge.</summary>
        public static bool IsQuestForgeOnlyScript(string path)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch (IOException) { return false; }
            return IsQuestForgeOnlySource(text);
        }

        /// <summary>True when the first code line opens a MALBERS_QUESTFORGE block that the last line closes.</summary>
        public static bool IsQuestForgeOnlySource(string text)
        {
            string[] lines = (text ?? string.Empty).Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
            return lines.Length > 1 && lines[0] == "#if " + QuestForgeSymbol && lines[lines.Length - 1].StartsWith("#endif", StringComparison.Ordinal);
        }

        private static bool IsQuestForgeOnlyScript(string path, Dictionary<string, bool> cache)
        {
            if (!cache.TryGetValue(path, out bool value)) cache[path] = value = IsQuestForgeOnlyScript(path);
            return value;
        }

        private static void ScanScript(string path, List<Finding> findings)
        {
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { return; }

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(InventoryV2Root, StringComparison.Ordinal) >= 0)
                    findings.Add(new Finding(Problem.InventoryV2, $"{path}:{i + 1}", InventoryV2Root));
                // A using or a qualified name: either fails to compile with only Animal Controller installed.
                int hap = lines[i].IndexOf(HorseAnimSetProNamespace, StringComparison.Ordinal);
                if (hap >= 0 && (hap + HorseAnimSetProNamespace.Length == lines[i].Length ||
                                 !char.IsLetterOrDigit(lines[i][hap + HorseAnimSetProNamespace.Length])))
                    findings.Add(new Finding(Problem.HorseAnimSetProOnly, $"{path}:{i + 1}", HorseAnimSetProNamespace));
            }
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Check V3 Stands Alone", false, 200)]
        public static void RunAndLog()
        {
            List<Finding> findings = Run();
            if (findings.Count == 0)
            {
                Debug.Log("[Inventory V3] Stands alone: nothing in the package depends on Inventory V2, on QuestForge or on folders outside the allowed roots.");
                return;
            }

            int v2 = findings.Count(value => value.Problem == Problem.InventoryV2);
            int questForge = findings.Count(value => value.Problem == Problem.QuestForgeOnly);
            Debug.LogWarning($"[Inventory V3] {findings.Count} outside dependencies ({v2} on Inventory V2, {questForge} that need QuestForge):\n" +
                string.Join("\n", findings.Select(value => value.ToString())));
        }
    }
}
