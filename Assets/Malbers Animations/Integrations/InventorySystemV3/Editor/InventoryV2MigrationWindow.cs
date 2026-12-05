using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Moves an Inventory V2 project onto V3: converts V2 items and recipes into V3 assets, and sets up the import of
    /// players' V2 saves. It reads V2 assets as text, so it works whether or not V2's scripts are still in the
    /// project. V2 assets and saves are never changed. Running it again updates the converted assets in place.
    /// </summary>
    public sealed class InventoryV2MigrationWindow : EditorWindow
    {
        public const string ItemCatalogName = "V2 Migrated Item Catalog.asset";
        public const string RecipeCatalogName = "V2 Migrated Recipe Catalog.asset";

        private static string DefaultSource => InventoryV3IndependenceCheck.InventoryV2Root.TrimEnd('/');
        private static string DefaultTarget => InventoryV3PackagePaths.Combine("MigratedV2");

        private DefaultAsset sourceFolder;
        private DefaultAsset targetFolder;
        private InventoryEquipmentProfile equipmentProfile;
        private bool customKey;
        private string key = InventoryV2SaveReader.DefaultKey;
        private string iv = InventoryV2SaveReader.DefaultIV;
        private Vector2 scroll;
        private readonly List<string> report = new List<string>();

        [MenuItem("Tools/Malbers Animations/Inventory V3/V2 Migration", false, 30)]
        private static void Open() => GetWindow<InventoryV2MigrationWindow>("Inventory V2 Migration");

        private void OnEnable()
        {
            sourceFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultSource);
            targetFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(DefaultTarget);
        }

        private string Source => sourceFolder != null ? AssetDatabase.GetAssetPath(sourceFolder) : DefaultSource;
        private string Target => targetFolder != null ? AssetDatabase.GetAssetPath(targetFolder) : DefaultTarget;

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Works whether or not Inventory V2's scripts are still in the project. V2 assets and saves are never changed. " +
                                    "See MIGRATION_GUIDE.md for the whole process.", MessageType.Info);

            EditorGUILayout.LabelField("1. Items and recipes", EditorStyles.boldLabel);
            sourceFolder = (DefaultAsset)EditorGUILayout.ObjectField("V2 items folder", sourceFolder, typeof(DefaultAsset), false);
            targetFolder = (DefaultAsset)EditorGUILayout.ObjectField("Put V3 items in", targetFolder, typeof(DefaultAsset), false);
            equipmentProfile = (InventoryEquipmentProfile)EditorGUILayout.ObjectField("Equipment profile", equipmentProfile, typeof(InventoryEquipmentProfile), false);
            if (GUILayout.Button("Convert V2 items and recipes")) Run(ConvertAssets);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. Players' saves", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Add the V2 Save Importer to your game's first inventory scene. The first time a player runs your V3 build, " +
                                    "it moves their V2 bag, equipped items, hotbar, money, recipes and chests into V3, and keeps the V2 file as a backup.",
                MessageType.None);
            if (GUILayout.Button("Add V2 Save Importer to this scene")) Run(AddImporter);
            customKey = EditorGUILayout.ToggleLeft("My V2 project changed the save encryption key", customKey);
            if (customKey)
            {
                key = EditorGUILayout.TextField("AES key (Base64)", key);
                iv = EditorGUILayout.TextField("AES IV (Base64)", iv);
            }
            if (GUILayout.Button("Preview a V2 save file…")) Run(PreviewSave);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string line in report) EditorGUILayout.LabelField(line, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        private void Run(Action action)
        {
            report.Clear();
            try { action(); }
            catch (Exception exception)
            {
                report.Add("FAILED: " + exception.Message);
                Debug.LogException(exception);
            }
        }

        // -----------------------------------------------------------------------------------------------------------
        // Items and recipes
        // -----------------------------------------------------------------------------------------------------------

        private void ConvertAssets()
        {
            InventoryV2ConversionResult result = Convert(Source, Target, equipmentProfile, report);
            WriteReport(Target, report);
            Selection.activeObject = result.ItemCatalog;
        }

        public sealed class InventoryV2ConversionResult
        {
            public InventoryItemCatalog ItemCatalog;
            public InventoryRecipeCatalog RecipeCatalog;
            public readonly Dictionary<string, InventoryItemDefinition> ItemsByV2Guid = new Dictionary<string, InventoryItemDefinition>(StringComparer.Ordinal);
            public readonly Dictionary<string, InventoryRecipeDefinition> RecipesByV2Guid = new Dictionary<string, InventoryRecipeDefinition>(StringComparer.Ordinal);
        }

        /// <summary>Converts every V2 item and recipe under <paramref name="source"/> into V3 assets under <paramref name="target"/>.</summary>
        public static InventoryV2ConversionResult Convert(string source, string target, InventoryEquipmentProfile profile, List<string> report)
        {
            var result = new InventoryV2ConversionResult();
            EnsureFolder(target + "/Items");
            EnsureFolder(target + "/Recipes");

            List<InventoryV2Asset> items = InventoryV2AssetReader.ReadFolder(source, InventoryV2AssetReader.ItemScriptGuid);
            List<InventoryV2Asset> recipes = InventoryV2AssetReader.ReadFolder(source, InventoryV2AssetReader.RecipeScriptGuid);
            report.Add($"Found {items.Count} V2 items and {recipes.Count} V2 recipes in {source}.");
            var multiCurrency = new List<string>();

            foreach (InventoryV2Asset legacy in items)
            {
                InventoryV2YamlNode data = legacy.Root;
                int legacyId = data.Int("ID");
                string itemId = InventoryV2SaveConverter.MigratedItemIdPrefix + legacyId;
                InventoryEquipmentSlotDefinition slot = ResolveEquipmentSlot(data, profile);
                InventoryV2YamlNode prices = data["BuySellCurrencies"];
                int buy = prices.Items.Count > 0 ? prices.Items[0].Int("BuyValue") : 0;
                int sell = prices.Items.Count > 0 ? prices.Items[0].Int("SellValue") : 0;
                if (prices.Items.Count > 1) multiCurrency.Add(legacy.Name);

                GameObject worldPrefab = Load<GameObject>(data.Reference("inWorldPrefab"));
                InventoryItemDefinition converted = LoadOrCreate<InventoryItemDefinition>(target + "/Items/" + Sanitize(legacy.Name) + ".asset");
                converted.EditorSetData(itemId, data.String("itemName", legacy.Name), data.String("description"),
                    LoadSprite(data.Reference("icon")), Category(data), Rarity(data), data.Bool("Stackable"), Mathf.Max(1, data.Int("maxStacks", 1)),
                    0f, data.Bool("Usable"), data.Bool("Droppable"), data.String("BuffDebuffDescription"),
                    slot != null ? slot.LegacySlot : InventoryEquipmentSlot.None,
                    data.Bool("Discardable"), !data.Bool("NotSellable"), buy, sell,
                    data.Bool("useDurability") ? Mathf.RoundToInt(data.Float("maxDurability")) : 0,
                    data.Bool("CanBeUsedOnHotbar"), worldPrefab, null, null, slot);
                EditorUtility.SetDirty(converted);
                result.ItemsByV2Guid[legacy.Guid] = converted;
                report.Add($"ITEM {legacy.Name} -> {itemId}");

                string[] reactions = new[] { "Use", "Equip", "Unequip", "Drop", "Remove" }
                    .Where(phase => data[phase + "Reaction2"]["reactions"].Items.Count > 0).ToArray();
                if (reactions.Length > 0)
                    report.Add($"REVIEW {legacy.Name}: V2 reactions on {string.Join(", ", reactions)} were not converted. Add V3 item actions for those phases.");
                if (worldPrefab != null && UsesInventoryV2(worldPrefab))
                    report.Add($"REVIEW {legacy.Name}: its world prefab '{worldPrefab.name}' still has Inventory V2 components. Give it V3's World Item instead.");
            }

            if (multiCurrency.Count > 0)
                report.Add($"NOTE {multiCurrency.Count} items had prices in several V2 currencies; V3 items use the first one: {string.Join(", ", multiCurrency)}.");

            var recipeList = new List<InventoryRecipeDefinition>();
            foreach (InventoryV2Asset legacy in recipes)
            {
                InventoryV2YamlNode data = legacy.Root;
                var ingredients = new List<InventoryRecipeIngredient>();
                foreach (InventoryV2YamlNode entry in data["ingredients"].Items)
                {
                    if (result.ItemsByV2Guid.TryGetValue(entry.Reference("item").Guid ?? string.Empty, out InventoryItemDefinition item))
                        ingredients.Add(new InventoryRecipeIngredient(item, Mathf.Max(1, entry.Int("quantity", 1))));
                    else report.Add($"WARN {legacy.Name}: an ingredient is not a converted V2 item and was left out.");
                }

                result.ItemsByV2Guid.TryGetValue(data.Reference("FinishedProductNormal").Guid ?? string.Empty, out InventoryItemDefinition normal);
                result.ItemsByV2Guid.TryGetValue(data.Reference("FinishedProductPerfect").Guid ?? string.Empty, out InventoryItemDefinition perfect);
                string recipeId = "v2.recipe." + legacy.Guid;
                InventoryRecipeDefinition converted = LoadOrCreate<InventoryRecipeDefinition>(target + "/Recipes/" + Sanitize(legacy.Name) + ".asset");
                converted.EditorSetData(recipeId, data.String("RecipeName", legacy.Name), data.String("Description"), LoadSprite(data.Reference("RecipeIcon")),
                    normal, perfect, 1, ingredients, 2f, false);
                converted.EditorSetPresentation(Rarity(data), Difficulty(data.Float("difficulty")), InventoryCookingPolicy.OneWayTiming);
                EditorUtility.SetDirty(converted);
                result.RecipesByV2Guid[legacy.Guid] = converted;
                recipeList.Add(converted);
                report.Add($"RECIPE {legacy.Name} -> {recipeId}");
            }

            foreach (InventoryV2Asset legacy in items)
            {
                string taught = legacy.Root.Reference("RecipeToLearn").Guid;
                if (taught != null && result.RecipesByV2Guid.TryGetValue(taught, out InventoryRecipeDefinition recipe))
                {
                    InventoryItemDefinition item = result.ItemsByV2Guid[legacy.Guid];
                    item.EditorSetRecipeToLearn(recipe);
                    EditorUtility.SetDirty(item);
                }
            }

            result.ItemCatalog = LoadOrCreate<InventoryItemCatalog>(target + "/" + ItemCatalogName);
            result.ItemCatalog.EditorSetItems(result.ItemsByV2Guid.Values.OrderBy(value => value.ItemId, StringComparer.Ordinal));
            EditorUtility.SetDirty(result.ItemCatalog);
            result.RecipeCatalog = LoadOrCreate<InventoryRecipeCatalog>(target + "/" + RecipeCatalogName);
            result.RecipeCatalog.EditorSetRecipes(recipeList.OrderBy(value => value.RecipeId, StringComparer.Ordinal));
            EditorUtility.SetDirty(result.RecipeCatalog);
            AssetDatabase.SaveAssets();
            return result;
        }

        private static bool UsesInventoryV2(GameObject prefab)
        {
            foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0) return true;
                if (child.GetComponents<MonoBehaviour>().Any(value => value != null && value.GetType().Namespace == "MalbersAnimations.InventorySystem")) return true;
            }
            return false;
        }

        // -----------------------------------------------------------------------------------------------------------
        // Players' saves
        // -----------------------------------------------------------------------------------------------------------

        private void AddImporter()
        {
            InventoryPersistenceCoordinator coordinator = FindAnyObjectByType<InventoryPersistenceCoordinator>();
            if (coordinator == null)
            {
                report.Add("This scene has no Inventory V3 yet. Add it with the Helper's One-Click Setup first.");
                return;
            }
            InventoryV2SaveImporter importer = coordinator.GetComponent<InventoryV2SaveImporter>();
            if (importer == null) importer = Undo.AddComponent<InventoryV2SaveImporter>(coordinator.gameObject);
            importer.EditorConfigure(coordinator);
            EditorUtility.SetDirty(importer);
            Selection.activeObject = importer;
            report.Add($"Added the V2 Save Importer to '{coordinator.gameObject.name}'. It uses the inventory's item catalog; point it at '{ItemCatalogName}' if your V2 items are in there.");
        }

        /// <summary>Shows what importing a V2 save into the open scene would do, without changing anything.</summary>
        private void PreviewSave()
        {
            string path = EditorUtility.OpenFilePanel("Choose a V2 save (playerInventories.json)", Application.persistentDataPath, "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!InventoryV2SaveReader.TryRead(File.ReadAllBytes(path), out InventoryV2SaveRoot v2, out string error, key, iv))
            {
                report.Add(error);
                return;
            }

            InventoryItemCatalog catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Target + "/" + ItemCatalogName);
            InventoryRecipeCatalog recipes = AssetDatabase.LoadAssetAtPath<InventoryRecipeCatalog>(Target + "/" + RecipeCatalogName);
            if (catalog == null)
            {
                report.Add("Convert the V2 items first (step 1), so the save's items have V3 items to go into.");
                return;
            }

            // A stand-in for the open scene: its chests and its player account, with room for everything.
            InventoryCurrencyAccount account = FindAnyObjectByType<InventoryCurrencyAccount>();
            var snapshot = new InventoryWorldSnapshot
            {
                player = new InventorySaveData { containerId = "player", capacity = 10000 },
                loadout = new InventoryLoadoutSaveData { hotbarCapacity = 12 }
            };
            if (account != null)
                snapshot.accounts.Add(new InventoryAccountSnapshot
                {
                    accountId = account.AccountId,
                    balances = account.Currencies.Where(value => value != null).Select(value => new InventoryNamedBalanceSaveData { id = value.CurrencyId }).ToList()
                });
            foreach (InventoryChest chest in FindObjectsByType<InventoryChest>(FindObjectsInactive.Include))
                snapshot.chests.Add(new InventorySaveData { containerId = chest.ChestId, capacity = 10000 });

            InventoryV2ImportReport result = InventoryV2SaveConverter.Apply(v2, snapshot, new InventoryV2ImportMapping
            {
                Items = catalog,
                Recipes = recipes != null ? recipes.Recipes : Array.Empty<InventoryRecipeDefinition>(),
                Currencies = account != null ? account.Currencies : Array.Empty<InventoryCurrencyDefinition>(),
                PlayerAccountId = account != null ? account.AccountId : null
            });
            report.Add("PREVIEW (nothing was changed). In a real import, the bag and hotbar use the scene's own sizes.");
            report.AddRange(result.Lines);
        }

        // -----------------------------------------------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------------------------------------------

        private static InventoryEquipmentSlotDefinition ResolveEquipmentSlot(InventoryV2YamlNode source, InventoryEquipmentProfile profile)
        {
            if (profile == null) return null;
            if (InventoryV2ArmourSlotMigration.TryMapArmourLocation(source.Int("armourType"), out string slotId)) return profile.Find(slotId);
            return source.Bool("Equippable") ? profile.Find("main-hand") : null;
        }

        private static InventoryItemCategory Category(InventoryV2YamlNode source)
        {
            string type = source.Reference("type").AssetName.ToLowerInvariant();
            int subType = source.Int("subType");
            if (subType == 2) return InventoryItemCategory.Recipe;
            if (subType == 1) return InventoryItemCategory.Consumable;
            if (type.Contains("weapon")) return InventoryItemCategory.Weapon;
            if (type.Contains("armour") || type.Contains("armor")) return InventoryItemCategory.Armour;
            if (type.Contains("resource")) return InventoryItemCategory.Resource;
            if (type.Contains("key")) return InventoryItemCategory.KeyItem;
            return InventoryItemCategory.General;
        }

        private static InventoryItemRarity Rarity(InventoryV2YamlNode source)
        {
            string value = source.Reference("rarityType").AssetName.ToLowerInvariant();
            if (value.Contains("legend")) return InventoryItemRarity.Legendary;
            if (value.Contains("epic")) return InventoryItemRarity.Epic;
            if (value.Contains("uncommon")) return InventoryItemRarity.Uncommon;
            if (value.Contains("rare")) return InventoryItemRarity.Rare;
            return InventoryItemRarity.Common;
        }

        private static InventoryRecipeDifficulty Difficulty(float value) => value >= .75f ? InventoryRecipeDifficulty.Easy
            : value >= .45f ? InventoryRecipeDifficulty.Normal : value >= .2f ? InventoryRecipeDifficulty.Hard : InventoryRecipeDifficulty.Expert;

        private static T Load<T>(InventoryV2Reference reference) where T : UnityEngine.Object =>
            string.IsNullOrEmpty(reference.AssetPath) ? null : AssetDatabase.LoadAssetAtPath<T>(reference.AssetPath);

        private static Sprite LoadSprite(InventoryV2Reference reference)
        {
            if (string.IsNullOrEmpty(reference.AssetPath)) return null;
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(reference.AssetPath).OfType<Sprite>().ToArray();
            foreach (Sprite sprite in sprites)
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string _, out long fileId) && fileId == reference.FileId)
                    return sprite;
            return sprites.FirstOrDefault();
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static string Sanitize(string value) => string.Concat(value.Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));

        private static void EnsureFolder(string path)
        {
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (AssetDatabase.IsValidFolder(path) || string.IsNullOrEmpty(parent)) return;
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void WriteReport(string target, IEnumerable<string> lines)
        {
            string absolute = Path.GetFullPath(Path.Combine(Application.dataPath, "..", target, "V2_MIGRATION_REPORT.md"));
            File.WriteAllText(absolute, "# Inventory V2 to V3 Migration Report\n\n" + string.Join("\n\n", lines));
            AssetDatabase.Refresh();
        }
    }
}
