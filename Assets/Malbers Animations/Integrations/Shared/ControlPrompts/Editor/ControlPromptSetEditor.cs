using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.ControlPrompts.EditorTools
{
    /// <summary>
    /// Inspector for <see cref="ControlPromptSet"/>. Two authoring shortcuts so designers never hand-list paths or drag
    /// dozens of sprites:
    ///   • <b>Scan Input Action Asset</b> — adds a row for every distinct binding path not already present.
    ///   • <b>Assign Sprites From Folder</b> — fills each row's sprite from a folder of sprites named by
    ///     <see cref="ControlPromptSet.SpriteNameFor"/> (e.g. "buttonSouth.png", "dpad_up.png"). Rows that already
    ///     have a sprite are kept unless "Overwrite" is ticked, and the missing rows are reported.
    /// Both are safe to re-run and never remove authored rows.
    /// </summary>
    [CustomEditor(typeof(ControlPromptSet))]
    public sealed class ControlPromptSetEditor : Editor
    {
        private InputActionAsset scanSource;
        private DefaultAsset spriteFolder;
        private bool overwriteExisting;
        private string lastReport = "";

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Populate From Inputs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Scan an InputActionAsset to add a row for every binding control path not already present. " +
                "Then assign a sprite (and optional label) per row. Rows are never removed by scanning.",
                MessageType.None);

            scanSource = (InputActionAsset)EditorGUILayout.ObjectField("Input Action Asset", scanSource, typeof(InputActionAsset), false);

            using (new EditorGUI.DisabledScope(scanSource == null))
            {
                if (GUILayout.Button("Scan & Add Missing Rows"))
                    Scan((ControlPromptSet)target, scanSource);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Assign Sprites From Folder", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Pick a folder of sprites named after each row's control path: drop the device prefix and turn '/' " +
                "into '_' (\"<Gamepad>/dpad/up\" → dpad_up.png). Case doesn't matter.",
                MessageType.None);

            spriteFolder = (DefaultAsset)EditorGUILayout.ObjectField("Sprite Folder", spriteFolder, typeof(DefaultAsset), false);
            overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", overwriteExisting);

            string folderPath = spriteFolder != null ? AssetDatabase.GetAssetPath(spriteFolder) : null;
            bool validFolder = !string.IsNullOrEmpty(folderPath) && AssetDatabase.IsValidFolder(folderPath);
            using (new EditorGUI.DisabledScope(!validFolder))
            {
                if (GUILayout.Button("Assign Sprites From Folder"))
                    lastReport = AssignFromFolder((ControlPromptSet)target, folderPath, overwriteExisting);
            }

            if (!string.IsNullOrEmpty(lastReport))
                EditorGUILayout.HelpBox(lastReport, MessageType.Info);
        }

        private static void Scan(ControlPromptSet set, InputActionAsset asset)
        {
            if (set == null || asset == null) return;

            Undo.RecordObject(set, "Scan Control Prompts");
            int added = 0;

            foreach (InputActionMap map in asset.actionMaps)
            {
                foreach (InputAction action in map.actions)
                {
                    var bindings = action.bindings;
                    for (int i = 0; i < bindings.Count; i++)
                    {
                        var b = bindings[i];
                        if (b.isComposite) continue;
                        string path = b.effectivePath;
                        if (string.IsNullOrEmpty(path)) continue;

                        // Default label = the control's last segment (e.g. "buttonSouth" -> "buttonSouth").
                        string label = LastSegment(path);
                        if (set.AddIfMissing(path, label)) added++;
                    }
                }
            }

            EditorUtility.SetDirty(set);
            Debug.Log($"[ControlPrompts] Scan complete — added {added} new row(s) from '{asset.name}'. Total rows: {set.entries.Count}.", set);
        }

        /// <summary>
        /// Assign sprites to rows by file name from <paramref name="folderPath"/> (searched recursively). Returns a
        /// human-readable report listing matched and missing rows. Public so product-side tooling can reuse it.
        /// </summary>
        public static string AssignFromFolder(ControlPromptSet set, string folderPath, bool overwrite)
        {
            if (set == null || string.IsNullOrEmpty(folderPath)) return "";

            // file name / sprite name (lower-case) -> sprite
            var byName = new Dictionary<string, Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folderPath }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                string fileKey = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                {
                    if (!(o is Sprite s)) continue;
                    if (!byName.ContainsKey(fileKey)) byName[fileKey] = s;          // single-sprite textures
                    string spriteKey = s.name.ToLowerInvariant();
                    if (!byName.ContainsKey(spriteKey)) byName[spriteKey] = s;     // multi-sprite sheets
                }
            }

            Undo.RecordObject(set, "Assign Control Prompt Sprites");
            int assigned = 0, kept = 0;
            var missing = new List<string>();
            foreach (var entry in set.entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.controlPath)) continue;
                if (entry.sprite != null && !overwrite) { kept++; continue; }

                string key = ControlPromptSet.SpriteNameFor(entry.controlPath).ToLowerInvariant();
                if (byName.TryGetValue(key, out Sprite sprite))
                {
                    entry.sprite = sprite;
                    assigned++;
                }
                else
                {
                    missing.Add($"{ControlPromptSet.SpriteNameFor(entry.controlPath)}  ({entry.controlPath})");
                }
            }
            EditorUtility.SetDirty(set);

            string report = $"Assigned {assigned}, kept {kept} existing, missing {missing.Count} of {set.entries.Count} rows.";
            if (missing.Count > 0) report += "\nMissing sprite files:\n  " + string.Join("\n  ", missing);
            Debug.Log($"[ControlPrompts] '{set.name}': {report}", set);
            return report;
        }

        private static string LastSegment(string controlPath)
        {
            int slash = controlPath.LastIndexOf('/');
            return slash >= 0 && slash < controlPath.Length - 1 ? controlPath.Substring(slash + 1) : controlPath;
        }
    }
}
