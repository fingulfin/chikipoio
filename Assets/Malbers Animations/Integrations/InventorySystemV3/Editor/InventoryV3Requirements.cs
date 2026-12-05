using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>One project setting Inventory V3 needs, whether it is set, and how to fix it.</summary>
    public sealed class InventoryV3Requirement
    {
        public string Name;
        public string Detail;
        public bool Met;
        public string FixLabel;
        public Action Fix;
    }

    /// <summary>
    /// The project settings Inventory V3 needs beyond its package dependencies (those are enforced by the assembly
    /// definitions, so V3 would not compile without them): the Input System turned on, TextMeshPro's essential
    /// resources, and the "Animal" tag and "Item" layer Animal Controller uses for characters and pickups.
    /// </summary>
    public static class InventoryV3Requirements
    {
        public const string AnimalTag = "Animal";
        public const string ItemLayer = "Item";

        /// <summary>0 = Input Manager (old) only, 1 = Input System only, 2 = both.</summary>
        public static int ActiveInputHandler
        {
            get
            {
                SerializedProperty property = PlayerSettingsProperty("activeInputHandler");
                return property != null ? property.intValue : -1;
            }
        }

        public static bool AllMet => Check().All(value => value.Met);

        public static List<InventoryV3Requirement> Check()
        {
            int input = ActiveInputHandler;
            bool tmp = Resources.Load<TMPro.TMP_Settings>("TMP Settings") != null;
            bool tag = InternalEditorUtility.tags.Contains(AnimalTag);
            bool layer = LayerMask.NameToLayer(ItemLayer) >= 0;

            return new List<InventoryV3Requirement>
            {
                new InventoryV3Requirement
                {
                    Name = "Input System turned on",
                    Met = input == 1 || input == 2,
                    Detail = input == 1 || input == 2
                        ? "Active Input Handling includes the Input System, which the inventory controls and gamepad support use."
                        : "Active Input Handling is set to the old Input Manager only, so the inventory controls and gamepads won't work.",
                    FixLabel = "Use both…",
                    Fix = UseBothInputSystems
                },
                new InventoryV3Requirement
                {
                    Name = "TextMeshPro essentials",
                    Met = tmp,
                    Detail = tmp ? "Imported. Every inventory screen uses TextMeshPro text."
                        : "Not imported yet, so the inventory screens can't show text.",
                    FixLabel = "Import",
                    Fix = () => EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources")
                },
                new InventoryV3Requirement
                {
                    Name = $"\"{AnimalTag}\" tag",
                    Met = tag,
                    Detail = tag ? "Found. Coin pickups use it to recognise the player."
                        : "Missing. Coin pickups use it to recognise the player. Animal Controller's setup normally adds it.",
                    FixLabel = "Add tag",
                    Fix = () => AddTag(AnimalTag)
                },
                new InventoryV3Requirement
                {
                    Name = $"\"{ItemLayer}\" layer",
                    Met = layer,
                    Detail = layer ? "Found. World items and pickups sit on it."
                        : "Missing. World items and pickups sit on it. Animal Controller's setup normally adds it; add it in Tags and Layers.",
                    FixLabel = "Open Tags and Layers",
                    Fix = () => SettingsService.OpenProjectSettings("Project/Tags and Layers")
                },
            };
        }

        private static void UseBothInputSystems()
        {
            if (!EditorUtility.DisplayDialog("Turn on the Input System",
                    "Set Active Input Handling to \"Both\", so the Input System and the old Input Manager both work? " +
                    "Unity needs to restart to apply this.", "Set to Both", "Cancel"))
                return;

            SerializedProperty property = PlayerSettingsProperty("activeInputHandler");
            if (property == null) return;
            property.intValue = 2;
            property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog("Restart Unity", "Active Input Handling is now \"Both\". Restart Unity now?", "Restart", "Later"))
                EditorApplication.OpenProject(System.IO.Directory.GetCurrentDirectory());
        }

        public static void AddTag(string tag)
        {
            if (InternalEditorUtility.tags.Contains(tag)) return;
            UnityEngine.Object manager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (manager == null) return;
            var serialized = new SerializedObject(manager);
            SerializedProperty tags = serialized.FindProperty("tags");
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty PlayerSettingsProperty(string name)
        {
            UnityEngine.Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            return settings != null ? new SerializedObject(settings).FindProperty(name) : null;
        }
    }
}
