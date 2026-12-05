using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Collects every localisation key Inventory V3 uses, with its English fallback, from the source, and writes them to a
    /// CSV string table for translators. Keys are the <c>inventory-v3.*</c> literals passed with a fallback to
    /// <see cref="InventoryLocalization"/> or to the UI kit's labels, buttons, tabs, and modals.
    /// </summary>
    public static class InventoryV3StringTableExport
    {
        public static readonly string OutputPath = InventoryV3QuestForgeThemeAssets.Root + "/Localization/InventoryV3_StringTable.csv";

        private static readonly Regex KeyAndFallback = new Regex(
            "\"(inventory-v3\\.[A-Za-z0-9_.\\-]+)\"\\s*,\\s*\\$?\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

        public sealed class Entry
        {
            public string Key;
            public string Fallback;
            public string File;
        }

        /// <summary>Every key and fallback in the runtime and integration sources, in source order.</summary>
        public static List<Entry> Collect()
        {
            var entries = new List<Entry>();
            foreach (string folder in new[] { "Runtime", "Integrations" })
            {
                string root = Path.Combine(InventoryV3QuestForgeThemeAssets.Root, folder);
                if (!Directory.Exists(root)) continue;
                foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    string source = File.ReadAllText(file);
                    foreach (Match match in KeyAndFallback.Matches(source))
                        entries.Add(new Entry { Key = match.Groups[1].Value, Fallback = Regex.Unescape(match.Groups[2].Value), File = file.Replace('\\', '/') });
                }
            }
            return entries;
        }

        /// <summary>Keys used with more than one different fallback (a translator could only give one of them).</summary>
        public static List<string> Conflicts(IEnumerable<Entry> entries) =>
            entries.GroupBy(entry => entry.Key)
                .Where(group => group.Select(entry => entry.Fallback).Distinct().Count() > 1)
                .Select(group => group.Key + ": " + string.Join(" | ", group.Select(entry => entry.Fallback).Distinct()))
                .ToList();

        [MenuItem("Tools/Malbers Animations/Inventory V3/Localization/Export String Table")]
        private static void ExportFromMenu()
        {
            string report = Export();
            Debug.Log("[Inventory V3] " + report);
            EditorUtility.RevealInFinder(OutputPath);
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Localization/Pseudo-Localise Text")]
        private static void TogglePseudo() => InventoryLocalization.Pseudo = !InventoryLocalization.Pseudo;

        [MenuItem("Tools/Malbers Animations/Inventory V3/Localization/Pseudo-Localise Text", true)]
        private static bool TogglePseudoValidate()
        {
            Menu.SetChecked("Tools/Malbers Animations/Inventory V3/Localization/Pseudo-Localise Text", InventoryLocalization.Pseudo);
            return true;
        }

        /// <summary>Writes the string table (key, English, one row per key). Returns a one-line summary.</summary>
        public static string Export()
        {
            List<Entry> entries = Collect();
            var builder = new StringBuilder("key,english\n");
            foreach (IGrouping<string, Entry> key in entries.GroupBy(entry => entry.Key).OrderBy(group => group.Key, StringComparer.Ordinal))
                builder.Append(Csv(key.Key)).Append(',').Append(Csv(key.First().Fallback)).Append('\n');
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllText(OutputPath, builder.ToString(), new UTF8Encoding(true));
            AssetDatabase.ImportAsset(OutputPath);
            List<string> conflicts = Conflicts(entries);
            return $"string table: {entries.Select(entry => entry.Key).Distinct().Count()} keys written to {OutputPath}" +
                   (conflicts.Count > 0 ? $"; {conflicts.Count} keys have more than one fallback" : string.Empty);
        }

        private static string Csv(string value)
        {
            value ??= string.Empty;
            return value.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}
