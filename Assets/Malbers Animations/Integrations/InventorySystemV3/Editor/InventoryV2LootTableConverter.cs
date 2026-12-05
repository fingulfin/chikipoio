using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Converts an Inventory V2 loot table into a V3 one. It reads the V2 asset as text, so V2's scripts are not needed.
    /// Items map onto the V2 Migration tool's converted items ("v2.item.{V2 ID}"), or onto V3 items with the same name.
    /// </summary>
    public static class InventoryV2LootTableConverter
    {
        [MenuItem("Assets/Malbers Inventory V3/Convert Selected V2 Loot Table", true)]
        private static bool CanConvertSelected() =>
            InventoryV2AssetReader.Read(AssetDatabase.GetAssetPath(Selection.activeObject), InventoryV2AssetReader.LootTableScriptGuid) != null;

        [MenuItem("Assets/Malbers Inventory V3/Convert Selected V2 Loot Table")]
        private static void ConvertSelected()
        {
            string sourcePath = AssetDatabase.GetAssetPath(Selection.activeObject);
            string targetPath = AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.ChangeExtension(sourcePath, null) + " V3.asset");
            InventoryItemCatalog catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(
                InventoryV3PackagePaths.Combine("MigratedV2/" + InventoryV2MigrationWindow.ItemCatalogName));
            if (catalog == null)
            {
                Debug.LogWarning("[Inventory V3 Loot Converter] Convert the V2 items first (Tools > Malbers Animations > Inventory V3 > V2 Migration).");
                return;
            }
            InventoryLootTable converted = Convert(sourcePath, catalog, targetPath, out IReadOnlyList<string> warnings);
            foreach (string warning in warnings) Debug.LogWarning("[Inventory V3 Loot Converter] " + warning);
            if (converted == null) return;
            Selection.activeObject = converted;
            EditorGUIUtility.PingObject(converted);
        }

        public static InventoryLootTable Convert(string sourcePath, InventoryItemCatalog catalog, string targetPath, out IReadOnlyList<string> warnings)
        {
            var report = new List<string>();
            warnings = report;
            InventoryV2Asset source = InventoryV2AssetReader.Read(sourcePath, InventoryV2AssetReader.LootTableScriptGuid);
            if (source == null || catalog == null)
            {
                report.Add("The source is not a V2 loot table, or there is no V3 item catalog; nothing was converted.");
                return null;
            }

            var entries = new List<InventoryLootTableEntry>();
            List<InventoryV2YamlNode> legacyEntries = source.Root["lootTable"]["lootEntries"].Items;
            for (int i = 0; i < legacyEntries.Count; i++)
            {
                InventoryV2YamlNode legacy = legacyEntries[i];
                InventoryV2Asset item = InventoryV2AssetReader.Read(legacy.Reference("item").AssetPath, InventoryV2AssetReader.ItemScriptGuid);
                if (item == null) { report.Add($"Skipped entry {i + 1}: its V2 item is missing."); continue; }

                InventoryItemDefinition match = InventoryV2SaveConverter.ResolveItem(
                    new InventoryV2SavedItem { ID = item.Root.Int("ID"), itemName = item.Root.String("itemName", item.Name) }, catalog);
                if (match == null) { report.Add($"No V3 item for '{item.Root.String("itemName", item.Name)}'; entry {i + 1} skipped."); continue; }

                float chance = legacy["ChanceToDrop"].Float("maxValue") - legacy["ChanceToDrop"].Float("minValue");
                int minimum = legacy["minMaxQuantity"].Int("minValue", 1);
                int maximum = legacy["minMaxQuantity"].Int("maxValue", minimum);
                entries.Add(new InventoryLootTableEntry(match, 1f, Mathf.Clamp01(chance), Mathf.Max(1, minimum), Mathf.Max(1, maximum)));
            }

            InventoryLootTable target = ScriptableObject.CreateInstance<InventoryLootTable>();
            target.EditorSetData(entries, 0, 0, true);
            int legacyId = source.Root.Int("LootTableUniqueID");
            target.EditorSetContract(legacyId != 0 ? $"v2.loot.{legacyId}" : System.Guid.NewGuid().ToString("N"), InventoryLootStrategy.IndependentChance);
            AssetDatabase.CreateAsset(target, targetPath);
            AssetDatabase.SaveAssets();
            return target;
        }
    }
}
