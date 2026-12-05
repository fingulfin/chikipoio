using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The bows and arrows demo. It makes the Arrow ammo type, the Hunter Bow firing Arrows, Hunting Arrows as ammo
    /// (half come back, and broken ones become Broken Arrows), and Broadhead Arrows (+5 damage, sold by the Weapon Smith
    /// and forged at the workbench). Each arrow gets its own V3 projectile, a variant of Malbers' Arrow with the arrow
    /// bridge, linked in the Super Item catalog's Ammo list. In the scene, the player's Pouch bridge reads the catalog.
    /// Safe to run again.
    /// </summary>
    public static class InventoryV3DemoBows
    {
        private static readonly string Root = InventoryV3PackagePaths.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string AmmoFolder = Data + "/Ammo";
        public static readonly string ProjectileFolder = Root + "/Prefabs/Projectiles";
        public static readonly string ArrowTypePath = AmmoFolder + "/Arrow Ammo Type.asset";
        public static readonly string BroadheadPath = Data + "/Items/BroadheadArrows.asset";
        public static readonly string BroadheadRecipePath = Data + "/Recipes/ForgeBroadheadArrowsRecipe.asset";
        public const string ArrowTypeId = "malbers.v3.demo.ammo.arrow";
        public const string HuntingArrowsId = "malbers.v3.demo.hunting-arrows";
        public const string BroadheadArrowsId = "malbers.v3.demo.broadhead-arrows";
        public const string HunterBowId = "malbers.v3.demo.hunter-bow";
        public const float BroadheadDamage = 5f;
        private const string MalbersArrowPath = "Assets/Malbers Animations/Common/Prefabs/Weapons/Projectiles/Arrow.prefab";
        private const string ArrowIdPath = "Assets/Malbers Animations/Common/Scripts/Super Item/Projectile IDs/Arrow.asset";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Apply Demo Bows")]
        private static void FromMenu()
        {
            Debug.Log("[Inventory V3] " + ApplyData());
            if (!EditorApplication.isPlaying) Debug.Log("[Inventory V3] " + ApplyScene());
        }

        private static InventoryItemDefinition Item(string file) => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Data}/Items/{file}.asset");

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyData()
        {
            var report = new List<string>();
            InventoryAmmoType arrow = AssetDatabase.LoadAssetAtPath<InventoryAmmoType>(ArrowTypePath);
            if (arrow == null)
            {
                InventoryV3Ammo.EnsureFolder(AmmoFolder);
                arrow = ScriptableObject.CreateInstance<InventoryAmmoType>();
                arrow.SetData(ArrowTypeId, "Arrow", "Arrows", Item("HuntingArrows") != null ? Item("HuntingArrows").Icon : null);
                AssetDatabase.CreateAsset(arrow, ArrowTypePath);
                report.Add("Arrow ammo type");
            }

            InventoryItemDefinition bow = Item("HunterBow");
            InventoryItemDefinition hunting = Item("HuntingArrows");
            InventoryItemDefinition broken = Item("BrokenArrows");
            if (bow != null && bow.FiresAmmo != arrow)
            {
                bow.SetAmmo(null, arrow);
                EditorUtility.SetDirty(bow);
                report.Add("Hunter Bow fires Arrows");
            }
            if (hunting != null && (hunting.AmmoType != arrow || hunting.Category != InventoryItemCategory.Ammo))
            {
                MakeAmmo(hunting, arrow, broken, "Straight shafts with iron tips. About half can be picked up again after a shot.");
                report.Add("Hunting Arrows are ammo");
            }
            InventoryItemDefinition broadhead = EnsureBroadhead(hunting, arrow, broken, report);

            // Each arrow flies as its own V3 projectile: Malbers' Arrow with the arrow bridge.
            var malbersArrow = AssetDatabase.LoadAssetAtPath<GameObject>(MalbersArrowPath)?.GetComponent<MProjectile>();
            var arrowId = AssetDatabase.LoadAssetAtPath<MalbersAnimations.ProjectileID>(ArrowIdPath);
            MProjectile huntingShot = EnsureProjectile("Hunting Arrow (V3)", malbersArrow, 1f);
            MProjectile broadheadShot = EnsureProjectile("Broadhead Arrow (V3)", malbersArrow, 1.15f);

            var catalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(Data + "/InventoryV3SuperItemCatalog.asset");
            if (catalog != null && arrowId != null)
            {
                List<MalbersSuperItemCatalog.AmmoEntry> ammo = catalog.Ammo.Where(value => value != null &&
                    value.inventoryItemId != HuntingArrowsId && value.inventoryItemId != BroadheadArrowsId).ToList();
                ammo.Add(new MalbersSuperItemCatalog.AmmoEntry { inventoryItemId = HuntingArrowsId, projectileId = arrowId, projectilePrefab = huntingShot });
                ammo.Add(new MalbersSuperItemCatalog.AmmoEntry { inventoryItemId = BroadheadArrowsId, projectileId = arrowId, projectilePrefab = broadheadShot });
                catalog.EditorSetAmmo(ammo);
                EditorUtility.SetDirty(catalog);
                report.Add("both arrows feed the Arrow reserve");
            }

            AddToSmith(broadhead, report);
            EnsureRecipe(broadhead, report);
            AssetDatabase.SaveAssets();
            return "Demo bows: " + (report.Count > 0 ? string.Join(", ", report) : "already up to date") + ".";
        }

        private static void MakeAmmo(InventoryItemDefinition item, InventoryAmmoType arrow, InventoryItemDefinition broken, string description)
        {
            var serialized = new SerializedObject(item);
            serialized.FindProperty("category").enumValueIndex = (int)InventoryItemCategory.Ammo;
            serialized.FindProperty("description").stringValue = description;
            serialized.FindProperty("canUseOnHotbar").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            item.SetAmmo(arrow, null, 0.5f, broken);
            EditorUtility.SetDirty(item);
        }

        private static InventoryItemDefinition EnsureBroadhead(InventoryItemDefinition hunting, InventoryAmmoType arrow, InventoryItemDefinition broken,
            List<string> report)
        {
            var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(BroadheadPath);
            if (item != null) return item;
            if (hunting == null) return null;
            item = Object.Instantiate(hunting);
            var serialized = new SerializedObject(item);
            serialized.FindProperty("itemId").stringValue = BroadheadArrowsId;
            serialized.FindProperty("displayName").stringValue = "Broadhead Arrows";
            serialized.FindProperty("rarity").enumValueIndex = (int)InventoryItemRarity.Uncommon;
            serialized.FindProperty("buyPriceGold").intValue = Mathf.Max(3, hunting.BuyPriceGold * 2);
            serialized.FindProperty("sellPriceGold").intValue = Mathf.Max(1, hunting.SellPriceGold * 2);
            SerializedProperty combat = serialized.FindProperty("baseStats.combat");
            combat.ClearArray();
            combat.InsertArrayElementAtIndex(0);
            combat.GetArrayElementAtIndex(0).FindPropertyRelative("modifier").enumValueIndex = (int)InventoryCombatModifier.Damage;
            combat.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = BroadheadDamage;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            MakeAmmo(item, arrow, broken, "Heavy steel heads that hit harder than hunting arrows (+5 damage). They break more often.");
            item.SetAmmo(arrow, null, 0.35f, broken);
            AssetDatabase.CreateAsset(item, BroadheadPath);

            var itemCatalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            if (itemCatalog != null && !itemCatalog.Items.Contains(item))
            {
                itemCatalog.EditorSetItems(itemCatalog.Items.Where(value => value != null).Concat(new[] { item }).ToList());
                EditorUtility.SetDirty(itemCatalog);
            }
            report.Add("Broadhead Arrows");
            return item;
        }

        private static MProjectile EnsureProjectile(string name, MProjectile source, float scale)
        {
            string path = $"{ProjectileFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing.GetComponent<MProjectile>();
            if (source == null) return null;
            InventoryV3Ammo.EnsureFolder(ProjectileFolder);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source.gameObject);
            try
            {
                instance.name = name;
                instance.AddComponent<MalbersArrowBridge>();
                if (!Mathf.Approximately(scale, 1f)) instance.transform.localScale = source.transform.localScale * scale;
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path, out bool success);
                return success && saved != null ? saved.GetComponent<MProjectile>() : null;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void AddToSmith(InventoryItemDefinition broadhead, List<string> report)
        {
            var smith = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(Data + "/Vendors/WeaponSmith.asset");
            var gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Data + "/Currencies/Gold.asset");
            if (smith == null || broadhead == null || gold == null || smith.Stock.Any(entry => entry != null && entry.Item == broadhead)) return;
            var stock = smith.Stock.Where(entry => entry != null).ToList();
            stock.Add(new InventoryVendorEntryDefinition(broadhead, 40, InventoryCurrencyRequirementMode.Any,
                new[] { new InventoryCurrencyPrice(gold, Mathf.Max(3, broadhead.BuyPriceGold)) }));
            smith.EditorSetData(smith.VendorId, smith.DisplayName, stock);
            EditorUtility.SetDirty(smith);
            report.Add("the Weapon Smith sells Broadhead Arrows");
        }

        private static void EnsureRecipe(InventoryItemDefinition broadhead, List<string> report)
        {
            const string huntingRecipe = "/Recipes/ForgeHuntingArrowsRecipe.asset";
            if (broadhead == null || AssetDatabase.LoadAssetAtPath<InventoryRecipeDefinition>(BroadheadRecipePath) != null) return;
            if (!AssetDatabase.CopyAsset(Data + huntingRecipe, BroadheadRecipePath)) return;
            var recipe = AssetDatabase.LoadAssetAtPath<InventoryRecipeDefinition>(BroadheadRecipePath);
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("recipeId").stringValue = "malbers.v3.demo.recipe.forge-broadhead-arrows";
            serialized.FindProperty("displayName").stringValue = "Broadhead Arrows";
            serialized.FindProperty("description").stringValue = "Steel heads on straight shafts. Makes a bundle of ten.";
            serialized.FindProperty("output").objectReferenceValue = broadhead;
            serialized.FindProperty("perfectOutput").objectReferenceValue = broadhead;
            serialized.FindProperty("rarity").enumValueIndex = (int)InventoryItemRarity.Uncommon;
            // Two iron ore instead of one: heavier heads.
            SerializedProperty ingredients = serialized.FindProperty("ingredients");
            for (int i = 0; i < ingredients.arraySize; i++)
            {
                SerializedProperty row = ingredients.GetArrayElementAtIndex(i);
                if (row.FindPropertyRelative("item").objectReferenceValue == Item("IronOre")) row.FindPropertyRelative("quantity").intValue = 2;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var recipes = AssetDatabase.LoadAssetAtPath<InventoryRecipeCatalog>(Data + "/InventoryV3WorkbenchRecipeCatalog.asset");
            if (recipes != null)
            {
                var list = new SerializedObject(recipes);
                SerializedProperty rows = list.FindProperty("recipes");
                bool listed = false;
                for (int i = 0; rows != null && i < rows.arraySize; i++) listed |= rows.GetArrayElementAtIndex(i).objectReferenceValue == recipe;
                if (rows != null && !listed)
                {
                    rows.InsertArrayElementAtIndex(rows.arraySize);
                    rows.GetArrayElementAtIndex(rows.arraySize - 1).objectReferenceValue = recipe;
                    list.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            report.Add("a Broadhead Arrows recipe at the workbench");
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Points the demo player's Pouch bridge at the catalog's Ammo list (no per-character bindings).</summary>
        public static string ApplyScene()
        {
            MalbersPouchBridge bridge = Object.FindObjectsByType<MalbersPouchBridge>(FindObjectsInactive.Include).FirstOrDefault();
            if (bridge == null) return "Demo bows scene: no Pouch bridge in the open scene.";
            PouchManager pouch = bridge.GetComponent<PouchManager>();
            MalbersSuperItemBridge superItems = bridge.GetComponent<MalbersSuperItemBridge>();
            InventoryV3Controller inventory = Object.FindObjectsByType<InventoryV3Controller>(FindObjectsInactive.Include).FirstOrDefault();
            InventoryLoadoutController loadout = inventory != null ? inventory.GetComponent<InventoryLoadoutController>() : null;
            var catalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(Data + "/InventoryV3SuperItemCatalog.asset");
            Undo.RecordObject(bridge, "Pouch bridge reads the catalog");
            bridge.EditorConfigure(inventory, pouch, catalog, loadout, superItems);
            EditorUtility.SetDirty(bridge);
            EditorSceneManager.MarkSceneDirty(bridge.gameObject.scene);
            EditorSceneManager.SaveScene(bridge.gameObject.scene);
            return "Demo bows scene: the player's Pouch bridge feeds Arrow from the catalog.";
        }
    }
}
