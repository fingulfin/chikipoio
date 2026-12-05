using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The loot demo: four ready loot tables to start from (Enemy drops, Treasure chest, Common materials, Boss), gold and
    /// upgraded weapons in the Bandit Cache, the demo items' world prefabs, and two things to hit in the demo scene: a Loot
    /// Dummy whose body is lootable and a Supply Crate that bursts its loot. Safe to run again.
    /// </summary>
    public static class InventoryV3DemoLoot
    {
        private static readonly string Root = InventoryV3PackagePaths.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string LootFolder = Data + "/Loot";
        public static readonly string CommonMaterialsPath = LootFolder + "/CommonMaterials.asset";
        public static readonly string EnemyDropsPath = LootFolder + "/EnemyDrops.asset";
        public static readonly string TreasureChestPath = LootFolder + "/TreasureChest.asset";
        public static readonly string BossDropsPath = LootFolder + "/BossDrops.asset";
        public static readonly string BanditCachePath = LootFolder + "/BanditCache.asset";
        private const string DummyPrefabPath = "Assets/Malbers Animations/Common/Prefabs/Interactables/Dummy Bag.prefab";

        public const string LootDummyName = "Loot Dummy";
        public const string SupplyCrateName = "Supply Crate";
        private static readonly Vector3 LootDummyPosition = new Vector3(-13.05f, 0f, 1.18f);
        private static readonly Vector3 SupplyCratePosition = new Vector3(-4.05f, 0f, -7.82f);

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Apply Demo Loot")]
        private static void FromMenu()
        {
            Debug.Log("[Inventory V3] " + ApplyData());
            if (!EditorApplication.isPlaying) Debug.Log("[Inventory V3] " + ApplyScene());
        }

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyData()
        {
            InventoryV3LootAssets.Ensure();
            var report = new List<string>();
            if (AssignWorldPrefabs() > 0) report.Add("world prefabs for the demo items");

            InventoryItemDefinition Item(string file) => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Data}/Items/{file}.asset");
            InventoryCurrencyDefinition gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Data + "/Currencies/Gold.asset");
            InventoryCurrencyDefinition silver = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Data + "/Currencies/Silver.asset");

            InventoryLootTable common = Ensure(CommonMaterialsPath, "malbers.v3.loot.common-materials", InventoryLootStrategy.WeightedRolls, 1, 2, true, report,
                new InventoryLootTableEntry(Item("IronOre"), 4f, 2, 5),
                new InventoryLootTableEntry(Item("WoodLog"), 3f, 1, 3),
                new InventoryLootTableEntry(Item("ScrapMetal"), 2f, 1, 2),
                new InventoryLootTableEntry(Item("RawMeat"), 2f, 1, 2));

            Ensure(EnemyDropsPath, "malbers.v3.loot.enemy-drops", InventoryLootStrategy.WeightedRolls, 1, 2, false, report,
                InventoryLootTableEntry.ForCurrency(gold, 1f, 5, 15, always: true),
                InventoryLootTableEntry.ForNothing(2f),
                InventoryLootTableEntry.ForTable(common, 4f),
                new InventoryLootTableEntry(Item("HealthPotion"), 1f, 1, 1),
                new InventoryLootTableEntry(Item("HunterBow"), 0.6f, 1, 1).WithUpgrades(new InventoryLootUpgrades(0.3f, 1, 2, 0.15f, 0.1f)),
                new InventoryLootTableEntry(Item("WoodcutterAxe"), 0.8f, 1, 1).WithUpgrades(new InventoryLootUpgrades(0.25f, 1, 2, 0f, 0f)));

            Ensure(TreasureChestPath, "malbers.v3.loot.treasure-chest", InventoryLootStrategy.IndependentChance, 0, 0, true, report,
                InventoryLootTableEntry.ForCurrency(gold, 1f, 40, 90, always: true),
                InventoryLootTableEntry.ForCurrency(silver, 1f, 5, 15).WithChance(0.5f),
                new InventoryLootTableEntry(Item("HealthPotion"), 1f, 0.6f, 1, 2),
                new InventoryLootTableEntry(Item("Ruby"), 1f, 0.35f, 1, 1),
                new InventoryLootTableEntry(Item("Sapphire"), 1f, 0.25f, 1, 1),
                new InventoryLootTableEntry(Item("IronSword"), 1f, 0.2f, 1, 1).WithUpgrades(new InventoryLootUpgrades(0.6f, 1, 3, 0.4f, 0.25f)),
                new InventoryLootTableEntry(Item("PerfectRuby"), 1f, 0.05f, 1, 1));

            Ensure(BossDropsPath, "malbers.v3.loot.boss-drops", InventoryLootStrategy.WeightedRolls, 2, 3, false, report,
                new InventoryLootTableEntry(Item("IronSword"), 1f, 1, 1).Always().WithUpgrades(new InventoryLootUpgrades(1f, 2, 3, 1f, 0.5f)),
                InventoryLootTableEntry.ForCurrency(gold, 1f, 120, 200, always: true),
                InventoryLootTableEntry.ForTable(common, 3f),
                new InventoryLootTableEntry(Item("PerfectRuby"), 1f, 1, 1),
                new InventoryLootTableEntry(Item("HunterArmour"), 1f, 1, 1).WithUpgrades(new InventoryLootUpgrades(0.5f, 1, 2, 0.3f, 0.3f)),
                new InventoryLootTableEntry(Item("AncientKey"), 0.3f, 1, 1));

            if (UpdateBanditCache(gold, Item("HunterBow"))) report.Add("gold and upgraded bows in the Bandit Cache");
            AssetDatabase.SaveAssets();
            return report.Count == 0 ? "demo loot data already set up." : "demo loot: " + string.Join(", ", report) + ".";
        }

        private static InventoryLootTable Ensure(string path, string id, InventoryLootStrategy strategy, int minimum, int maximum, bool duplicates,
            List<string> report, params InventoryLootTableEntry[] entries)
        {
            var table = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(path);
            if (table != null) return table;
            table = ScriptableObject.CreateInstance<InventoryLootTable>();
            table.EditorSetData(entries.Where(entry => entry != null), minimum, maximum, duplicates);
            table.EditorSetContract(id, strategy);
            AssetDatabase.CreateAsset(table, path);
            report.Add(System.IO.Path.GetFileNameWithoutExtension(path) + " table");
            return table;
        }

        /// <summary>Gold every time, a share of Nothing, and bows that can come upgraded. Kept once added.</summary>
        private static bool UpdateBanditCache(InventoryCurrencyDefinition gold, InventoryItemDefinition bow)
        {
            var table = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(BanditCachePath);
            if (table == null || gold == null) return false;
            if (table.Entries.Any(entry => entry != null && entry.Kind == InventoryLootRowKind.Currency)) return false;
            var entries = new List<InventoryLootTableEntry>(table.Entries.Where(entry => entry != null));
            foreach (InventoryLootTableEntry entry in entries)
                if (entry.Item == bow) entry.WithUpgrades(new InventoryLootUpgrades(0.35f, 1, 2, 0.2f, 0.1f));
            entries.Add(InventoryLootTableEntry.ForCurrency(gold, 1f, 20, 45, always: true));
            entries.Add(InventoryLootTableEntry.ForNothing(1.5f));
            table.EditorSetData(entries, table.MinimumRolls, table.MaximumRolls, table.AllowDuplicates);
            EditorUtility.SetDirty(table);
            return true;
        }

        /// <summary>The demo items' authored world prefabs, so dropped loot looks like the item rather than a box.</summary>
        private static int AssignWorldPrefabs()
        {
            var pairs = new Dictionary<string, string>
            {
                { "IronOre", "IronOreWorld" }, { "IronSword", "IronSwordWorld" }, { "BakedApple", "BakedAppleWorld" },
                { "RawMeat", "RawMeatWorld" }, { "AncientKey", "AncientKeyWorld" }, { "RedApple", "RedAppleWorld" },
                { "WoodcutterAxe", "WoodcutterAxeWorld" }, { "WoodLog", "WoodLogWorld" }
            };
            int changed = 0;
            foreach (KeyValuePair<string, string> pair in pairs)
            {
                var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Data}/Items/{pair.Key}.asset");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/WorldItems/{pair.Value}.prefab");
                if (item == null || prefab == null) continue;
                var so = new SerializedObject(item);
                SerializedProperty world = so.FindProperty("worldPrefab");
                if (world.objectReferenceValue != null) continue;
                world.objectReferenceValue = prefab;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed++;
            }
            return changed;
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyScene()
        {
            var report = new List<string>();
            var enemyDrops = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(EnemyDropsPath);
            var treasure = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(TreasureChestPath);
            if (enemyDrops != null && EnsureTarget(LootDummyName, LootDummyPosition, enemyDrops, InventoryLootDelivery.LootableBody, 60f, false))
                report.Add("Loot Dummy (lootable body)");
            if (treasure != null && EnsureTarget(SupplyCrateName, SupplyCratePosition, treasure, InventoryLootDelivery.Automatic, 40f, true))
                report.Add("Supply Crate (bursts its loot)");
            if (report.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return report.Count == 0 ? "demo scene loot already set up." : "demo scene: added " + string.Join(", ", report) + ".";
        }

        /// <summary>
        /// A crate that bursts the Treasure Chest table's loot onto the ground when its health runs out, then comes back
        /// (One-Click Setup's starter content). Returns the crate, or null when the table or Malbers' Dummy Bag is missing.
        /// </summary>
        public static GameObject AddCrate(string name, Vector3 position)
        {
            var treasure = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(TreasureChestPath);
            if (treasure == null || !EnsureTarget(name, position, treasure, InventoryLootDelivery.Automatic, 40f, true)) return null;
            return GameObject.Find(name);
        }

        /// <summary>A practice dummy that drops loot when its health runs out, and comes back after a while.</summary>
        private static bool EnsureTarget(string name, Vector3 position, InventoryLootTable table, InventoryLootDelivery delivery, float health, bool crate)
        {
            if (GameObject.Find(name) != null) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
            if (prefab == null) return false;
            var target = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(target, "Add " + name);
            target.name = name;
            GameObject group = GameObject.Find("Practice Targets");
            if (group != null) target.transform.SetParent(group.transform, true);
            target.transform.position = Ground(position);

            var stats = target.GetComponent<Stats>();
            if (stats != null)
            {
                var so = new SerializedObject(stats);
                for (int i = 0; i < stats.stats.Count; i++)
                {
                    if (stats.stats[i]?.ID == null || stats.stats[i].ID.name != "Health") continue;
                    string path = $"stats.Array.data[{i}]";
                    Set(so, path + ".value", health);
                    Set(so, path + ".maxValue", health);
                    SetBool(so, path + ".DisableOnEmpty", false);
                    SetBool(so, path + ".regenerate", true);
                    Set(so, path + ".RegenRate", health / 2f);
                    Set(so, path + ".RegenWaitTime", 15f);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (crate)
            {
                // Looks like a crate: the bag becomes a box.
                Transform bag = target.transform.Find("Bag");
                if (bag != null && bag.TryGetComponent(out MeshFilter filter))
                {
                    filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    if (bag.TryGetComponent(out MeshRenderer renderer))
                    {
                        Material wood = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Data/Materials/SupplyCrate.mat");
                        if (wood == null)
                        {
                            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                            wood = new Material(shader) { name = "SupplyCrate" };
                            if (wood.HasProperty("_BaseColor")) wood.SetColor("_BaseColor", new Color(0.52f, 0.37f, 0.22f));
                            if (wood.HasProperty("_Color")) wood.SetColor("_Color", new Color(0.52f, 0.37f, 0.22f));
                            AssetDatabase.CreateAsset(wood, Root + "/Data/Materials/SupplyCrate.mat");
                        }
                        renderer.sharedMaterial = wood;
                    }
                }
            }

            var drop = target.AddComponent<InventoryLootDrop>();
            drop.EditorConfigure(table, delivery);
            EditorUtility.SetDirty(target);
            return true;
        }

        private static Vector3 Ground(Vector3 position) =>
            Physics.Raycast(position + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : position;

        private static void Set(SerializedObject so, string path, float value)
        {
            SerializedProperty property = so.FindProperty(path + ".ConstantValue");
            SerializedProperty constant = so.FindProperty(path + ".UseConstant");
            if (constant != null) constant.boolValue = true;
            if (property != null) property.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string path, bool value)
        {
            SerializedProperty property = so.FindProperty(path + ".ConstantValue");
            SerializedProperty constant = so.FindProperty(path + ".UseConstant");
            if (constant != null) constant.boolValue = true;
            if (property != null) property.boolValue = value;
        }
    }
}
