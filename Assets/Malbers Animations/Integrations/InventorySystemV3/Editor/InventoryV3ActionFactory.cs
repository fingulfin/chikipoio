using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Creates configured item-action assets, attaches them to item phases, and enumerates project
    /// StatIDs — the no-code back-end for the Helper's Item actions page.</summary>
    public static class InventoryV3ActionFactory
    {
        public static readonly string DefaultFolder = InventoryV3PackagePaths.Combine("Data/Actions");

        public static InventoryItemAction Create(InventoryV3ActionKind kind, string folder = null)
        {
            InventoryV3ActionScenario scenario = InventoryV3ActionCatalog.Get(kind);
            var asset = ScriptableObject.CreateInstance(scenario.ActionType) as InventoryItemAction;
            if (asset == null) return null;
            asset.name = SanitizeFileName("New " + scenario.Title);

            string directory = EnsureFolder(string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{asset.name}.asset");
            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(asset, "Create Inventory V3 item action");
            AssetDatabase.SaveAssets();
            InventoryV3ProjectScanner.Invalidate();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            return asset;
        }

        public static bool IsAttached(InventoryItemAction action, InventoryItemDefinition item, InventoryItemActionPhase phase)
        {
            if (action == null || item == null) return false;
            SerializedProperty list = new SerializedObject(item).FindProperty(PhaseProperty(phase));
            if (list == null) return false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == action) return true;
            return false;
        }

        public static void Attach(InventoryItemAction action, InventoryItemDefinition item, InventoryItemActionPhase phase)
        {
            if (action == null || item == null || IsAttached(action, item, phase)) return;
            Undo.RecordObject(item, "Add item action");
            var serialized = new SerializedObject(item);
            SerializedProperty list = serialized.FindProperty(PhaseProperty(phase));
            if (list == null) return;
            int index = list.arraySize;
            list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = action;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssets();
        }

        public static IReadOnlyList<InventoryItemAction> FindAll(string search)
        {
            string filter = "t:InventoryItemAction" + (string.IsNullOrWhiteSpace(search) ? string.Empty : " " + search);
            return AssetDatabase.FindAssets(filter)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<InventoryItemAction>)
                .Where(action => action != null)
                .OrderBy(action => action.name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Every Malbers StatID asset in the project, for the stat dropdowns.</summary>
        public static IReadOnlyList<StatID> StatIds() =>
            AssetDatabase.FindAssets("t:StatID")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<StatID>)
                .Where(stat => stat != null)
                .OrderBy(stat => stat.name, StringComparer.OrdinalIgnoreCase)
                .ToList();

        private static string PhaseProperty(InventoryItemActionPhase phase)
        {
            return InventoryItemDefinition.ActionFieldName(phase);
        }

        /// <summary>Titles like "Restore / Modify Player Stat" contain characters that are illegal in an asset file
        /// name (notably '/', which would be read as a folder separator). Collapse those to spaces.</summary>
        private static string SanitizeFileName(string name)
        {
            char[] invalid = System.IO.Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
                builder.Append(Array.IndexOf(invalid, c) >= 0 ? ' ' : c);
            string result = System.Text.RegularExpressions.Regex.Replace(builder.ToString(), "\\s+", " ").Trim();
            return string.IsNullOrEmpty(result) ? "New Item Action" : result;
        }

        private static string EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return path;
            string[] parts = path.Split('/');
            string current = parts[0]; // "Assets"
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
            return AssetDatabase.IsValidFolder(current) ? current : "Assets";
        }
    }
}
