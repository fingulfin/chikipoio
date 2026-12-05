using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Explicit, Undo-aware content operations shared by inspectors and the Helper.</summary>
    public static class InventoryV3ContentAuthoring
    {
        /// <summary>Every definition kind's stable ID field. A copy must never keep its source's ID.</summary>
        public static readonly string[] StableIdProperties =
        {
            "itemId", "currencyId", "recipeId", "vendorId", "tableId", "slotId",
            "stationTypeId", "socketableId", "runeWordId", "enchantmentId", "effectId"
        };

        /// <summary>Gives <paramref name="asset"/> a fresh stable ID in whichever ID field it has.</summary>
        public static void RegenerateStableIds(SerializedObject serialized)
        {
            foreach (string propertyName in StableIdProperties)
            {
                SerializedProperty property = serialized.FindProperty(propertyName);
                if (property != null && property.propertyType == SerializedPropertyType.String)
                    property.stringValue = Guid.NewGuid().ToString("N");
            }
        }

        /// <summary>The catalog list a definition belongs in, or null when that kind has no catalog.</summary>
        public static string CatalogListFor(UnityEngine.Object definition, UnityEngine.Object catalog)
        {
            if (definition is InventoryItemDefinition && catalog is InventoryItemCatalog) return "items";
            if (definition is InventoryRecipeDefinition && catalog is InventoryRecipeCatalog) return "recipes";
            if (definition is InventorySocketableDefinition && catalog is InventoryModificationCatalog) return "socketables";
            if (definition is InventoryRuneWordDefinition && catalog is InventoryModificationCatalog) return "runeWords";
            if (definition is InventoryEnchantmentDefinition && catalog is InventoryModificationCatalog) return "enchantments";
            if (definition is InventoryStatusEffectDefinition && catalog is InventoryStatusEffectCatalog) return "effects";
            if (definition is InventoryStatusReaction && catalog is InventoryStatusEffectCatalog) return "reactions";
            return null;
        }

        /// <summary>The asset type of the catalog a definition belongs in, or null.</summary>
        public static Type CatalogTypeFor(UnityEngine.Object definition)
        {
            switch (definition)
            {
                case InventoryItemDefinition _: return typeof(InventoryItemCatalog);
                case InventoryRecipeDefinition _: return typeof(InventoryRecipeCatalog);
                case InventorySocketableDefinition _:
                case InventoryRuneWordDefinition _:
                case InventoryEnchantmentDefinition _: return typeof(InventoryModificationCatalog);
                case InventoryStatusEffectDefinition _:
                case InventoryStatusReaction _: return typeof(InventoryStatusEffectCatalog);
                default: return null;
            }
        }

        /// <summary>True when <paramref name="catalog"/> already lists <paramref name="definition"/>.</summary>
        public static bool CatalogContains(UnityEngine.Object catalog, UnityEngine.Object definition)
        {
            string listName = CatalogListFor(definition, catalog);
            SerializedProperty list = listName == null ? null : new SerializedObject(catalog).FindProperty(listName);
            for (int i = 0; list != null && i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == definition) return true;
            return false;
        }

        public static UnityEngine.Object CreateVariant(UnityEngine.Object source)
        {
            if (source == null || !EditorUtility.IsPersistent(source)) return null;
            if (!(source is ScriptableObject)) return null;

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string directory = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/') ?? "Assets";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{source.name} Variant.asset");
            var clone = ScriptableObject.CreateInstance(source.GetType());
            EditorUtility.CopySerialized(source, clone);
            clone.name = Path.GetFileNameWithoutExtension(path);

            var serialized = new SerializedObject(clone);
            RegenerateStableIds(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(clone, path);
            Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 variant");
            // The copy has a new ID, so register it wherever the original is (catalogs, its Malbers weapon, a gem's bag item).
            InventoryV3ContentRegistrations.CopyFrom(source, clone, InventoryV3CatalogChoice.LikeSource);
            AssetDatabase.SaveAssets();
            InventoryV3ProjectScanner.Invalidate();
            Selection.activeObject = clone;
            EditorGUIUtility.PingObject(clone);
            return clone;
        }

        public static bool TryAddToCatalog(UnityEngine.Object definition, UnityEngine.Object catalog, out string message)
        {
            message = string.Empty;
            // A catalog that ships with Inventory V3 is replaced by updates: list new content in the project's own copy.
            catalog = InventoryV3ContentRegistrations.Writable(catalog);
            string listName = CatalogListFor(definition, catalog);
            if (listName == null)
            {
                message = "This definition and catalog type are not compatible.";
                return false;
            }

            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty(listName);
            if (list == null)
            {
                message = $"Catalog does not expose its '{listName}' list.";
                return false;
            }

            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == definition)
                {
                    message = $"'{definition.name}' is already in '{catalog.name}'.";
                    return true;
                }
            }

            Undo.RecordObject(catalog, "Add Inventory V3 definition to catalog");
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            list.GetArrayElementAtIndex(index).objectReferenceValue = definition;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            InventoryV3ProjectScanner.Invalidate();
            message = $"Added '{definition.name}' to '{catalog.name}'.";
            return true;
        }

        public static void ShowAddToCatalogMenu(UnityEngine.Object definition)
        {
            Type catalogType = CatalogTypeFor(definition);
            string filter = catalogType != null ? "t:" + catalogType.Name : string.Empty;
            if (string.IsNullOrEmpty(filter))
            {
                EditorUtility.DisplayDialog("Catalog unavailable",
                    "This definition type does not use a catalog asset in the current V3 runtime contract.", "OK");
                return;
            }

            UnityEngine.Object[] catalogs = AssetDatabase.FindAssets(filter)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadMainAssetAtPath)
                .Where(asset => asset != null)
                .OrderBy(asset => asset.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (catalogs.Length == 0)
            {
                EditorUtility.DisplayDialog("No catalog found",
                    "Create a compatible catalog asset first, then run Add to Catalog again.", "OK");
                return;
            }

            var menu = new GenericMenu();
            foreach (UnityEngine.Object catalog in catalogs)
            {
                UnityEngine.Object captured = catalog;
                menu.AddItem(new GUIContent(catalog.name), false, () =>
                {
                    TryAddToCatalog(definition, captured, out string result);
                    Debug.Log($"[Inventory V3] {result}", captured);
                });
            }
            menu.ShowAsContext();
        }

        public static IReadOnlyList<UnityEngine.Object> FindReferences(UnityEngine.Object target)
        {
            if (target == null) return Array.Empty<UnityEngine.Object>();
            string targetPath = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(targetPath)) return Array.Empty<UnityEngine.Object>();

            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (string filter in new[] { "t:ScriptableObject", "t:Prefab", "t:Scene" })
                foreach (string guid in AssetDatabase.FindAssets(filter)) paths.Add(AssetDatabase.GUIDToAssetPath(guid));

            return paths.Where(path => !string.Equals(path, targetPath, StringComparison.Ordinal))
                .Where(path => AssetDatabase.GetDependencies(path, true).Contains(targetPath))
                .Select(AssetDatabase.LoadMainAssetAtPath)
                .Where(asset => asset != null)
                .OrderBy(asset => AssetDatabase.GetAssetPath(asset), StringComparer.Ordinal)
                .ToArray();
        }

        public static void SelectReferences(UnityEngine.Object target)
        {
            IReadOnlyList<UnityEngine.Object> references = FindReferences(target);
            if (references.Count == 0)
            {
                EditorUtility.DisplayDialog("No asset references found",
                    "No ScriptableObject, prefab, or scene asset currently depends on this asset.", "OK");
                return;
            }
            Selection.objects = references.ToArray();
            EditorGUIUtility.PingObject(references[0]);
        }

        public static InventoryItemAction CreateActionForItem(
            InventoryItemDefinition item, InventoryItemActionPhase phase, Type actionType)
        {
            if (item == null || actionType == null || !typeof(InventoryItemAction).IsAssignableFrom(actionType) || actionType.IsAbstract)
                return null;

            string itemPath = AssetDatabase.GetAssetPath(item);
            if (string.IsNullOrEmpty(itemPath)) return null;
            string directory = Path.GetDirectoryName(itemPath)?.Replace('\\', '/') ?? "Assets";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{item.name} {phase} {ObjectNames.NicifyVariableName(actionType.Name)}.asset");
            var action = (InventoryItemAction)ScriptableObject.CreateInstance(actionType);
            action.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(action, path);
            Undo.RegisterCreatedObjectUndo(action, "Create Inventory V3 item action");

            var serialized = new SerializedObject(item);
            SerializedProperty list = serialized.FindProperty(ActionPropertyName(phase));
            Undo.RecordObject(item, "Assign Inventory V3 item action");
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            list.GetArrayElementAtIndex(index).objectReferenceValue = action;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssets();
            Selection.activeObject = action;
            return action;
        }

        public static Type[] GetActionTypes() => TypeCache.GetTypesDerivedFrom<InventoryItemAction>()
            .Where(type => !type.IsAbstract && typeof(ScriptableObject).IsAssignableFrom(type))
            .OrderBy(type => ObjectNames.NicifyVariableName(type.Name), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        private static string ActionPropertyName(InventoryItemActionPhase phase)
        {
            return InventoryItemDefinition.ActionFieldName(phase);
        }
    }
}
