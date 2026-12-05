using System;
using System.Collections.Generic;
using System.IO;
using MalbersAnimations.ControlPrompts;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Creates V3-owned control prompt sets for the shared <c>MalbersAnimations.ControlPrompts</c> system: generic
    /// gamepad and keyboard and mouse. The CC0 button sprites and the labels are copied once from the QuestForge prompt
    /// library when it is installed; nothing references QuestForge assets, so V3 keeps its icons when QuestForge is
    /// removed. Every control bound by the V3 input router's defaults gets an entry. Idempotent: existing sprites and
    /// entries are kept, and only missing ones are added.
    /// </summary>
    public static class InventoryV3ControlPromptAssets
    {
        public static readonly string Folder = InventoryV3QuestForgeThemeAssets.Root + "/UI/ControlPrompts";
        public static readonly string GenericSetPath = Folder + "/InventoryV3_Prompts_Generic.asset";
        public static readonly string KeyboardMouseSetPath = Folder + "/InventoryV3_Prompts_KeyboardMouse.asset";
        public static readonly string XboxSetPath = Folder + "/InventoryV3_Prompts_Xbox.asset";
        public static readonly string PlayStationSetPath = Folder + "/InventoryV3_Prompts_PlayStation.asset";
        public static readonly string SwitchSetPath = Folder + "/InventoryV3_Prompts_Switch.asset";

        /// <summary>Every gamepad control a player can pick on the Controls screen: each brand set lists all of them.</summary>
        public static readonly string[] PickableGamepadControls =
        {
            "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/buttonWest", "<Gamepad>/buttonNorth",
            "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder", "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger",
            "<Gamepad>/leftStickPress", "<Gamepad>/rightStickPress", "<Gamepad>/start", "<Gamepad>/select",
            "<Gamepad>/dpad/up", "<Gamepad>/dpad/down", "<Gamepad>/dpad/left", "<Gamepad>/dpad/right"
        };

        // Mouse buttons a player can pick for the keyboard and mouse column (text until icons are added).
        private static readonly (string path, string label, string sprite)[] MouseButtons =
        {
            ("<Mouse>/leftButton", "Mouse 1", "mouse_left"), ("<Mouse>/rightButton", "Mouse 2", "mouse_right"),
            ("<Mouse>/middleButton", "Mouse 3", "mouse_scroll"), ("<Mouse>/backButton", "Mouse 4", null), ("<Mouse>/forwardButton", "Mouse 5", null)
        };
        public const string SourceFolder = "Assets/Malbers Animations/Integrations/Malbers Quest Forge/Assets/ControlPrompts";

        private static readonly string[] SpriteFolders = { "Generic", "KeyboardMouse" };

        // Router default bindings the QuestForge sets do not list, with the copied sprite each one uses.
        private static readonly (string path, string label, string sprite)[] RouterExtras =
        {
            ("<Keyboard>/t", "T", "keyboard_t"),
            ("<Keyboard>/leftShift", "Shift", "shift"),
            ("<Keyboard>/leftAlt", "Alt", "keyboard_alt"),
            ("<Keyboard>/1", "1", "keyboard_1"), ("<Keyboard>/2", "2", "keyboard_2"), ("<Keyboard>/3", "3", "keyboard_3"),
            ("<Keyboard>/4", "4", "keyboard_4"), ("<Keyboard>/5", "5", "keyboard_5"), ("<Keyboard>/6", "6", "keyboard_6"),
            ("<Keyboard>/7", "7", "keyboard_7"), ("<Keyboard>/8", "8", "keyboard_8"), ("<Keyboard>/9", "9", "keyboard_9"),
            ("<Keyboard>/0", "0", "keyboard_0"), ("<Keyboard>/x", "X", "keyboard_x"),
        };

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Build Control Prompt Sets")]
        private static void BuildFromMenu()
        {
            Debug.Log("[Inventory V3] " + EnsureAll());
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<ControlPromptSet>(KeyboardMouseSetPath));
        }

        /// <summary>Creates or refreshes the sets and assigns them to the QuestForge-style theme. Returns a summary.</summary>
        public static string EnsureAll()
        {
            EnsureFolder(Folder);
            int copied = CopySprites();
            int added = 0;
            added += EnsureSet(GenericSetPath, ControlDeviceFamily.Generic, "Generic", "QF_Prompts_Generic.asset", null);
            added += EnsureSet(KeyboardMouseSetPath, ControlDeviceFamily.Keyboard, "KeyboardMouse", "QF_Prompts_KeyboardMouse.asset", RouterExtras);
            added += EnsureSet(KeyboardMouseSetPath, ControlDeviceFamily.Keyboard, "KeyboardMouse", null, MouseButtons);
            // One set per pad brand, listing every control a player can pick. Xbox uses the generic (Xbox-style) art;
            // PlayStation and Switch show their own names (✕ ○ □ △, B A Y X) until their icons are added (RB-D15).
            added += EnsureSet(GenericSetPath, ControlDeviceFamily.Generic, "Generic", null, BrandEntries(ControlDeviceFamily.XboxGamepad, true));
            added += EnsureSet(XboxSetPath, ControlDeviceFamily.XboxGamepad, "Generic", null, BrandEntries(ControlDeviceFamily.XboxGamepad, true));
            added += EnsureSet(PlayStationSetPath, ControlDeviceFamily.PlayStationGamepad, "PlayStation", null, BrandEntries(ControlDeviceFamily.PlayStationGamepad, false));
            added += EnsureSet(SwitchSetPath, ControlDeviceFamily.SwitchGamepad, "Switch", null, BrandEntries(ControlDeviceFamily.SwitchGamepad, false));
            bool assigned = AssignToTheme();
            AssetDatabase.SaveAssets();
            return $"Control prompts: copied {copied} sprite(s), added {added} entr{(added == 1 ? "y" : "ies")}, " +
                   (assigned ? "assigned the sets to the QuestForge theme." : "theme already up to date.");
        }

        private static (string path, string label, string sprite)[] BrandEntries(ControlDeviceFamily family, bool withSprites)
        {
            var entries = new (string path, string label, string sprite)[PickableGamepadControls.Length];
            for (int i = 0; i < PickableGamepadControls.Length; i++)
            {
                string path = PickableGamepadControls[i];
                entries[i] = (path, MalbersAnimations.Controls.ControlNames.ShortName(path, family), withSprites ? ControlPromptSet.SpriteNameFor(path) : null);
            }
            return entries;
        }

        /// <summary>The V3 sets, keyboard and mouse first, then each pad brand, then generic. Missing sets are skipped.</summary>
        public static List<ControlPromptSet> LoadSets()
        {
            var sets = new List<ControlPromptSet>();
            foreach (string path in new[] { KeyboardMouseSetPath, XboxSetPath, PlayStationSetPath, SwitchSetPath, GenericSetPath })
            {
                ControlPromptSet set = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(path);
                if (set != null) sets.Add(set);
            }

            return sets;
        }

        private static int CopySprites()
        {
            if (!AssetDatabase.IsValidFolder(SourceFolder)) return 0;
            int copied = 0;
            foreach (string sub in SpriteFolders)
            {
                string from = SourceFolder + "/Sprites/" + sub;
                string to = Folder + "/Sprites/" + sub;
                if (!AssetDatabase.IsValidFolder(from)) continue;
                EnsureFolder(to);
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { from }))
                {
                    string source = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetDirectoryName(source)?.Replace('\\', '/') != from) continue;
                    string target = to + "/" + Path.GetFileName(source);
                    if (File.Exists(target)) continue;
                    if (AssetDatabase.CopyAsset(source, target)) copied++;
                }
            }

            string licence = SourceFolder + "/Licence/License.txt";
            string licenceTarget = Folder + "/Sprites/License.txt";
            if (File.Exists(licence) && !File.Exists(licenceTarget) && AssetDatabase.CopyAsset(licence, licenceTarget)) copied++;
            return copied;
        }

        private static int EnsureSet(string path, ControlDeviceFamily family, string spriteFolder, string sourceSetName,
            (string path, string label, string sprite)[] extras)
        {
            ControlPromptSet set = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ControlPromptSet>();
                set.gamepadFamily = family;
                AssetDatabase.CreateAsset(set, path);
            }

            Dictionary<string, Sprite> sprites = LoadSprites(Folder + "/Sprites/" + spriteFolder);
            int added = 0;
            ControlPromptSet source = AssetDatabase.LoadAssetAtPath<ControlPromptSet>(SourceFolder + "/" + sourceSetName);
            if (source != null && source.entries != null)
            {
                foreach (ControlPromptEntry entry in source.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.controlPath)) continue;
                    string spriteName = entry.sprite != null ? entry.sprite.name : ControlPromptSet.SpriteNameFor(entry.controlPath);
                    if (Add(set, entry.controlPath, entry.label, Find(sprites, spriteName))) added++;
                }
            }

            if (extras != null)
                foreach ((string controlPath, string label, string sprite) in extras)
                    if (Add(set, controlPath, label, Find(sprites, sprite))) added++;

            if (added > 0) EditorUtility.SetDirty(set);
            return added;
        }

        private static bool Add(ControlPromptSet set, string controlPath, string label, Sprite sprite)
        {
            if (!set.AddIfMissing(controlPath, label ?? string.Empty)) return false;
            set.entries[set.entries.Count - 1].sprite = sprite;
            return true;
        }

        private static Sprite Find(Dictionary<string, Sprite> sprites, string name)
            => !string.IsNullOrEmpty(name) && sprites.TryGetValue(name.ToLowerInvariant(), out Sprite sprite) ? sprite : null;

        private static Dictionary<string, Sprite> LoadSprites(string folder)
        {
            var result = new Dictionary<string, Sprite>();
            if (!AssetDatabase.IsValidFolder(folder)) return result;
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                string key = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                if (sprite != null && !result.ContainsKey(key)) result[key] = sprite;
            }

            return result;
        }

        private static bool AssignToTheme()
        {
            InventoryUITheme theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            if (theme == null) return false;
            List<ControlPromptSet> sets = LoadSets();
            var serialized = new SerializedObject(theme);
            SerializedProperty list = serialized.FindProperty("controlPromptSets");
            bool same = list.arraySize == sets.Count;
            for (int i = 0; same && i < sets.Count; i++) same = list.GetArrayElementAtIndex(i).objectReferenceValue == sets[i];
            if (same) return false;
            list.arraySize = sets.Count;
            for (int i = 0; i < sets.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sets[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(theme);
            return true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) throw new InvalidOperationException("Invalid folder: " + path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
