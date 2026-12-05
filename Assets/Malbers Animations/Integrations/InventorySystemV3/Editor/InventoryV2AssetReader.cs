using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>A reference in a Unity YAML file: {fileID: …, guid: …}.</summary>
    public readonly struct InventoryV2Reference
    {
        private static readonly Regex Pattern = new Regex(@"\{fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-f]{32}))?", RegexOptions.Compiled);

        public readonly long FileId;
        public readonly string Guid;

        public InventoryV2Reference(long fileId, string guid)
        {
            FileId = fileId;
            Guid = guid;
        }

        public bool IsSet => FileId != 0 && !string.IsNullOrEmpty(Guid);
        public string AssetPath => IsSet ? AssetDatabase.GUIDToAssetPath(Guid) : string.Empty;
        /// <summary>The referenced asset's file name without extension, or empty. Works when that asset's script is missing.</summary>
        public string AssetName => string.IsNullOrEmpty(AssetPath) ? string.Empty : Path.GetFileNameWithoutExtension(AssetPath);

        public static InventoryV2Reference Parse(string value)
        {
            Match match = value != null ? Pattern.Match(value) : Match.Empty;
            return match.Success
                ? new InventoryV2Reference(long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), match.Groups[2].Success ? match.Groups[2].Value : null)
                : default;
        }
    }

    /// <summary>One node of a Unity YAML document: a scalar, a map or a list.</summary>
    public sealed class InventoryV2YamlNode
    {
        public static readonly InventoryV2YamlNode Empty = new InventoryV2YamlNode();

        public string Scalar = string.Empty;
        public readonly List<KeyValuePair<string, InventoryV2YamlNode>> Entries = new List<KeyValuePair<string, InventoryV2YamlNode>>();
        public readonly List<InventoryV2YamlNode> Items = new List<InventoryV2YamlNode>();

        /// <summary>The child under <paramref name="key"/>, or an empty node.</summary>
        public InventoryV2YamlNode this[string key]
        {
            get
            {
                foreach (KeyValuePair<string, InventoryV2YamlNode> entry in Entries)
                    if (entry.Key == key) return entry.Value;
                return Empty;
            }
        }

        public bool Has(string key) => Entries.Any(entry => entry.Key == key);

        public string String(string key, string fallback = "")
        {
            string value = this[key].Scalar;
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        public int Int(string key, int fallback = 0) =>
            int.TryParse(this[key].Scalar, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;

        public float Float(string key, float fallback = 0f) =>
            float.TryParse(this[key].Scalar, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

        public bool Bool(string key) => Int(key) != 0;

        public InventoryV2Reference Reference(string key) => InventoryV2Reference.Parse(this[key].Scalar);
    }

    /// <summary>An Inventory V2 ScriptableObject read from its YAML text.</summary>
    public sealed class InventoryV2Asset
    {
        public string Path;
        public string Guid;
        public string ScriptGuid;
        public InventoryV2YamlNode Root = InventoryV2YamlNode.Empty;

        public string Name => Root.String("m_Name", System.IO.Path.GetFileNameWithoutExtension(Path ?? string.Empty));
    }

    /// <summary>
    /// Reads Inventory V2 assets as YAML text, so V2's code is not needed. Once V2's scripts are gone Unity cannot
    /// load these assets, but their text is still there. Handles the subset Unity writes: nested maps, lists (whose
    /// items Unity puts at their key's indentation), inline references and folded or quoted strings.
    /// </summary>
    public static class InventoryV2AssetReader
    {
        /// <summary>GUIDs of V2's scripts. They ship in V2's .meta files, so they are the same in every project.</summary>
        public const string ItemScriptGuid = "8e63ce81d1de48343862dbb33f4fda3d";
        public const string RecipeScriptGuid = "995d1da7b12c8a547b442a3a16f5e377";
        public const string LootTableScriptGuid = "13d2ad000f48b4b43a7f0cd03d8d69c2";

        private static readonly Regex KeyPattern = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*:(\s|$)", RegexOptions.Compiled);

        /// <summary>Every V2 asset with the given script under a folder, read from disk.</summary>
        public static List<InventoryV2Asset> ReadFolder(string assetFolder, string scriptGuid)
        {
            var assets = new List<InventoryV2Asset>();
            string absolute = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", assetFolder));
            if (!Directory.Exists(absolute)) return assets;

            string marker = "guid: " + scriptGuid;
            foreach (string file in Directory.GetFiles(absolute, "*.asset", SearchOption.AllDirectories).OrderBy(value => value, StringComparer.Ordinal))
            {
                string text = File.ReadAllText(file);
                if (!text.Contains(marker)) continue;
                string assetPath = assetFolder.TrimEnd('/') + "/" + file.Substring(absolute.Length).TrimStart('\\', '/').Replace('\\', '/');
                InventoryV2Asset asset = Parse(text, assetPath);
                if (asset.ScriptGuid == scriptGuid) assets.Add(asset);
            }
            return assets;
        }

        /// <summary>Reads one asset file. Null when it is not a V2 asset with that script.</summary>
        public static InventoryV2Asset Read(string assetPath, string scriptGuid)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string absolute = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", assetPath));
            if (!File.Exists(absolute)) return null;
            InventoryV2Asset asset = Parse(File.ReadAllText(absolute), assetPath);
            return asset.ScriptGuid == scriptGuid ? asset : null;
        }

        /// <summary>Reads the first MonoBehaviour document of a Unity YAML asset.</summary>
        public static InventoryV2Asset Parse(string text, string assetPath = null)
        {
            var asset = new InventoryV2Asset { Path = assetPath, Guid = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.AssetPathToGUID(assetPath) };
            string[] lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            int i = Array.FindIndex(lines, line => line.StartsWith("MonoBehaviour:", StringComparison.Ordinal));
            if (i < 0) return asset;
            i++;
            asset.Root = ParseBlock(lines, ref i, 2);
            asset.ScriptGuid = asset.Root.Reference("m_Script").Guid;
            return asset;
        }

        private static InventoryV2YamlNode ParseBlock(string[] lines, ref int i, int indent)
        {
            var node = new InventoryV2YamlNode();
            while (i < lines.Length)
            {
                string line = lines[i];
                if (line.StartsWith("---", StringComparison.Ordinal)) break;
                if (string.IsNullOrWhiteSpace(line)) { i++; continue; }
                int lineIndent = Indent(line);
                if (lineIndent < indent) break;
                if (lineIndent > indent) { i++; continue; }

                string content = line.Substring(lineIndent);
                if (content == "-" || content.StartsWith("- ", StringComparison.Ordinal))
                {
                    if (node.Entries.Count > 0) break;
                    string rest = content.Length > 1 ? content.Substring(2) : string.Empty;
                    i++;
                    var item = new InventoryV2YamlNode();
                    if (KeyPattern.IsMatch(rest))
                    {
                        // The item's first entry is on the dash line; the rest follow two spaces in.
                        ParseEntry(rest, lines, ref i, lineIndent + 2, item);
                        item.Entries.AddRange(ParseBlock(lines, ref i, lineIndent + 2).Entries);
                    }
                    else
                    {
                        item.Scalar = ReadScalar(rest, lines, ref i, lineIndent);
                    }
                    node.Items.Add(item);
                    continue;
                }

                if (node.Items.Count > 0 || !KeyPattern.IsMatch(content)) break;
                i++;
                ParseEntry(content, lines, ref i, lineIndent, node);
            }
            return node;
        }

        private static void ParseEntry(string content, string[] lines, ref int i, int indent, InventoryV2YamlNode map)
        {
            int colon = content.IndexOf(':');
            string key = content.Substring(0, colon);
            string value = content.Substring(colon + 1).Trim();
            InventoryV2YamlNode child;
            if (value.Length > 0)
            {
                child = new InventoryV2YamlNode { Scalar = ReadScalar(value, lines, ref i, indent) };
            }
            else if (i < lines.Length && !lines[i].StartsWith("---", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(lines[i]) &&
                     (Indent(lines[i]) > indent || Indent(lines[i]) == indent && lines[i].TrimStart().StartsWith("-", StringComparison.Ordinal)))
            {
                child = ParseBlock(lines, ref i, Indent(lines[i]));
            }
            else
            {
                child = new InventoryV2YamlNode();
            }
            map.Entries.Add(new KeyValuePair<string, InventoryV2YamlNode>(key, child));
        }

        /// <summary>A scalar, joined with any continuation lines (more indented than its key) and unquoted.</summary>
        private static string ReadScalar(string value, string[] lines, ref int i, int indent)
        {
            bool inline = value.StartsWith("{", StringComparison.Ordinal) || value.StartsWith("[", StringComparison.Ordinal);
            while (!inline && i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) && Indent(lines[i]) > indent &&
                   (IsOpenQuote(value) || !IsQuoted(value)))
                value += " " + lines[i++].Trim();
            return Unquote(value);
        }

        private static int Indent(string line)
        {
            int count = 0;
            while (count < line.Length && line[count] == ' ') count++;
            return count;
        }

        private static bool IsQuoted(string value) => value.StartsWith("'", StringComparison.Ordinal) || value.StartsWith("\"", StringComparison.Ordinal);

        /// <summary>True when a quoted value has not been closed yet, so it continues on the next line.</summary>
        private static bool IsOpenQuote(string value)
        {
            if (!IsQuoted(value)) return false;
            char quote = value[0];
            for (int i = 1; i < value.Length; i++)
            {
                if (quote == '\'' && value[i] == '\'')
                {
                    if (i + 1 < value.Length && value[i + 1] == '\'') { i++; continue; } // '' is an escaped quote
                    return false;
                }
                if (quote == '"')
                {
                    if (value[i] == '\\') { i++; continue; }
                    if (value[i] == '"') return false;
                }
            }
            return true;
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'')
                return value.Substring(1, value.Length - 2).Replace("''", "'");
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                return Regex.Unescape(value.Substring(1, value.Length - 2));
            return value;
        }
    }
}
