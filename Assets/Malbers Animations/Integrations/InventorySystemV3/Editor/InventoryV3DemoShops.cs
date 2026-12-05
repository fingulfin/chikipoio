using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The demo's shops (SHOPS_PLAN S8). Data: the default Sell Value Profile, two junk items (Scrap Metal, Broken Arrows)
    /// in the demo catalog, and the Weapon Smith's 15% markup with its first entry restocking every 10 minutes of play.
    /// Scene: every vendor uses the profile, and the player starts with some junk to sell. Idempotent.
    /// </summary>
    public static class InventoryV3DemoShops
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string ProfilePath = Data + "/Commerce/DefaultSellValueProfile.asset";
        public static readonly string ScrapMetalPath = Data + "/Items/ScrapMetal.asset";
        public static readonly string BrokenArrowsPath = Data + "/Items/BrokenArrows.asset";
        public const string ScrapMetalId = "malbers.v3.demo.scrap-metal";
        public const string BrokenArrowsId = "malbers.v3.demo.broken-arrows";
        private static readonly string CatalogPath = Data + "/InventoryV3DemoCatalog.asset";
        private static readonly string WeaponSmithPath = Data + "/Vendors/WeaponSmith.asset";
        public const float WeaponSmithMarkup = 15f;
        public const float WeaponSmithRestockSeconds = 600f;

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Apply Demo Shops")]
        private static void FromMenu()
        {
            Debug.Log("[Inventory V3] " + ApplyData());
            if (!EditorApplication.isPlaying) Debug.Log("[Inventory V3] " + ApplyScene());
        }

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyData()
        {
            int changed = 0;
            InventorySellValueProfile profile = EnsureProfile(ref changed);

            var ingot = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(Data + "/Items/IronIngot.asset");
            var arrows = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(Data + "/Items/HuntingArrows.asset");
            InventoryItemDefinition scrap = EnsureJunk(ScrapMetalPath, ScrapMetalId, "Scrap Metal",
                "Bent fittings and offcuts. Worth a few coins to a merchant.", ingot, InventoryItemCategory.Resource, 3, 20, ref changed);
            InventoryItemDefinition broken = EnsureJunk(BrokenArrowsPath, BrokenArrowsId, "Broken Arrows",
                "Snapped shafts and bent heads. No good for shooting.", arrows, InventoryItemCategory.General, 1, 30, ref changed);

            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(CatalogPath);
            if (catalog != null)
            {
                List<InventoryItemDefinition> items = catalog.Items.Where(item => item != null).ToList();
                foreach (InventoryItemDefinition item in new[] { scrap, broken })
                    if (item != null && !items.Contains(item)) { items.Add(item); changed++; }
                catalog.EditorSetItems(items);
                EditorUtility.SetDirty(catalog);
            }

            var smith = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(WeaponSmithPath);
            if (smith != null)
            {
                if (!Mathf.Approximately(smith.BuyMarkupPercent, WeaponSmithMarkup)) { smith.EditorSetRates(WeaponSmithMarkup, smith.SellRatePercent); changed++; }
                InventoryVendorEntryDefinition first = smith.Stock.Count > 0 ? smith.Stock[0] : null;
                if (first != null && (first.Restock != InventoryRestockRule.Every || !Mathf.Approximately(first.RestockIntervalSeconds, WeaponSmithRestockSeconds)))
                {
                    first.EditorSetRestock(InventoryRestockRule.Every, WeaponSmithRestockSeconds);
                    changed++;
                }
                EditorUtility.SetDirty(smith);
            }
            AssetDatabase.SaveAssets();
            return $"Demo shop data: {changed} change{(changed == 1 ? string.Empty : "s")} (profile {(profile != null ? "ready" : "missing")}).";
        }

        private static InventorySellValueProfile EnsureProfile(ref int changed)
        {
            var profile = AssetDatabase.LoadAssetAtPath<InventorySellValueProfile>(ProfilePath);
            if (profile != null) return profile;
            string folder = System.IO.Path.GetDirectoryName(ProfilePath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Data, "Commerce");
            profile = ScriptableObject.CreateInstance<InventorySellValueProfile>();
            profile.EditorSetData(InventorySellValueProfile.DefaultBrokenFactor, InventorySellValueProfile.DefaultPercentPerEnhancementLevel,
                InventorySellValueProfile.DefaultSocketShare, InventorySellValueProfile.DefaultEnchantmentShare,
                AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath));
            AssetDatabase.CreateAsset(profile, ProfilePath);
            changed++;
            return profile;
        }

        private static InventoryItemDefinition EnsureJunk(string path, string id, string name, string description, InventoryItemDefinition looksLike,
            InventoryItemCategory category, int sellPrice, int stack, ref int changed)
        {
            var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            if (item != null)
            {
                if (!item.Junk) { item.EditorSetJunk(true); EditorUtility.SetDirty(item); changed++; }
                return item;
            }
            item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, name, description, looksLike != null ? looksLike.Icon : null, category, InventoryItemRarity.Common, true, stack, 0.2f,
                false, true, string.Empty, canSell: true, itemBuyPriceGold: 0, itemSellPriceGold: sellPrice, canAssignToHotbar: false,
                itemWorldPrefab: looksLike != null ? looksLike.WorldPrefab : null, itemSellCurrency: looksLike != null ? looksLike.SellCurrency : null);
            item.EditorSetJunk(true);
            AssetDatabase.CreateAsset(item, path);
            changed++;
            return item;
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyScene()
        {
            var profile = AssetDatabase.LoadAssetAtPath<InventorySellValueProfile>(ProfilePath);
            if (profile == null) return "Run the data step first: the Sell Value Profile is missing.";
            int changed = 0;
            foreach (InventoryVendor vendor in Object.FindObjectsByType<InventoryVendor>(FindObjectsInactive.Include))
            {
                var serialized = new SerializedObject(vendor);
                SerializedProperty field = serialized.FindProperty("sellValueProfile");
                if (field == null || field.objectReferenceValue == profile) continue;
                field.objectReferenceValue = profile;
                serialized.ApplyModifiedProperties();
                changed++;
            }

            InventoryV3Controller player = Object.FindObjectsByType<InventoryV3Controller>(FindObjectsInactive.Include).FirstOrDefault();
            if (player != null)
            {
                var serialized = new SerializedObject(player);
                SerializedProperty seeds = serialized.FindProperty("initialItems");
                changed += AddSeed(seeds, AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(ScrapMetalPath), 6);
                changed += AddSeed(seeds, AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(BrokenArrowsPath), 10);
                serialized.ApplyModifiedProperties();
            }
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(player != null ? player.gameObject.scene : EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }
            return $"Demo shop scene: {changed} change{(changed == 1 ? string.Empty : "s")}.";
        }

        private static int AddSeed(SerializedProperty seeds, InventoryItemDefinition item, int quantity)
        {
            if (seeds == null || item == null) return 0;
            for (int i = 0; i < seeds.arraySize; i++)
                if (seeds.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue == item) return 0;
            seeds.arraySize++;
            SerializedProperty entry = seeds.GetArrayElementAtIndex(seeds.arraySize - 1);
            entry.FindPropertyRelative("item").objectReferenceValue = item;
            entry.FindPropertyRelative("quantity").intValue = quantity;
            return 1;
        }
    }
}
