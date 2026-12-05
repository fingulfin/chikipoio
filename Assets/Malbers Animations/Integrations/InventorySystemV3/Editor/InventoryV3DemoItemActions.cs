using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The item actions demo (ITEM_ACTIONS_PLAN.md, IA-D14): one demo item per new action, sold by the Supply Trader, plus a
    /// Home teleport point and a cellar door that opens with the Cellar Key. Existing demo items, traps and scene edits are
    /// left alone. Safe to run again.
    /// </summary>
    public static class InventoryV3DemoItemActions
    {
        private static readonly string Data = InventoryV3PackagePaths.Root + "/Data";
        public static readonly string ItemsFolder = Data + "/Items";
        public static readonly string ActionsFolder = Data + "/ItemActions";
        public const string HomePointId = "malbers.v3.demo.teleport.home";
        public const string HomePointName = "Teleport Point - Home";
        public const string CellarDoorName = "Cellar Door (Item Used Listener)";
        private static readonly Vector3 CellarDoorPosition = new Vector3(-8.5f, 0f, -12.5f);

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Apply Demo Item Actions")]
        private static void FromMenu()
        {
            Debug.Log("[Inventory V3] " + ApplyData());
            if (!EditorApplication.isPlaying) Debug.Log("[Inventory V3] " + ApplyScene());
        }

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyData()
        {
            InventoryV3ContentTypes.EnsureFolder(ActionsFolder);
            var report = new List<string>();
            InventoryItemDefinition Item(string file) => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{ItemsFolder}/{file}.asset");
            InventoryCurrencyDefinition gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Data + "/Currencies/Gold.asset");
            var frostbite = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(Data + "/Enchantments/FrostbiteEnchantment.asset");
            var common = AssetDatabase.LoadAssetAtPath<InventoryLootTable>(InventoryV3DemoLoot.CommonMaterialsPath);

            // Actions.
            var give = Action<InventoryGiveItemsAction>("Open Supply Box", report, a => a.EditorSet(new[] { new InventorySeedEntry(Item("IronOre"), 3), new InventorySeedEntry(Item("RedApple"), 2) }, common));
            InventoryItemDefinition bottle = EnsureItem("EmptyBottle", "malbers.v3.demo.empty-bottle", "Empty Bottle", "What's left of a tonic. Worth a coin or two.",
                Item("HealthPotion"), InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 0.1f, false, false, 2, 1, report);
            var turn = Action<InventoryTurnIntoAction>("Leave Empty Bottle", report, a => a.EditorSet(bottle));
            var pouch = Action<InventoryCurrencyAction>("Open Coin Pouch", report, a => a.EditorSet(gold, InventoryCurrencyAction.Operation.Give, 25));
            var scroll = Action<InventoryUpgradeItemAction>("Frostbite Scroll", report, a => a.EditorSet(InventoryUpgradeItemAction.Mode.Enchant, frostbite));
            var whet = Action<InventoryUpgradeItemAction>("Sharpen +1", report, a => a.EditorSet(InventoryUpgradeItemAction.Mode.Enhance, add: 1));
            var campfire = Action<InventorySpawnPrefabAction>("Place Campfire", report, a => a.EditorSet(EnsureCampfirePrefab(report), 2f, true, 90f));
            var recall = Action<InventoryTeleportAction>("Recall Home", report, a => a.EditorSet(HomePointId, "Home"));
            var grow = Action<InventoryGrowBagAction>("Bigger Bag +10", report, a => a.EditorSet(10, 15f));
            var poison = AssetDatabase.LoadAssetAtPath<InventoryItemAction>(Data + "/Actions/ApplyRawMeatPoison.asset");
            var apples = Action<InventoryGiveItemsAction>("Give 3 Apples", report, a => a.EditorSet(new[] { new InventorySeedEntry(Item("RedApple"), 3) }));
            var mystery = Action<InventoryRandomAction>("Mystery Box", report, a => a.EditorSetPickOne(new[]
                { ((InventoryItemAction)pouch, 3f), ((InventoryItemAction)apples, 3f), (poison, 1f) }.Where(pair => pair.Item1 != null)));

            // Items: one per action, each borrowing the icon of a demo item it looks like.
            var made = new List<(InventoryItemDefinition item, long price)>
            {
                (EnsureItem("SupplyBox", "malbers.v3.demo.supply-box", "Supply Box", "Iron ore, apples and whatever else is inside.",
                    Item("ScrapMetal"), InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 10, 1f, true, true, 30, 10, report, give), 30),
                (EnsureItem("TravelTonic", "malbers.v3.demo.travel-tonic", "Travel Tonic", "Heals a little over time and leaves an Empty Bottle.",
                    Item("HealthPotion"), InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 10, 0.3f, true, true, 25, 8, report,
                    Item("HealthPotion").GetActions(InventoryItemActionPhase.Use).Concat(new InventoryItemAction[] { turn }).ToArray()), 25),
                (EnsureItem("CoinPouch", "malbers.v3.demo.coin-pouch", "Coin Pouch", "Jingles. Open it for 25 gold.",
                    Item("LuckyClover"), InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 10, 0.2f, true, true, 20, 0, report, pouch), 20),
                (EnsureItem("FrostbiteScroll", "malbers.v3.demo.frostbite-scroll", "Frostbite Scroll", "Enchants a weapon with Frostbite. You choose which.",
                    Item("BakedAppleRecipe"), InventoryItemCategory.Consumable, InventoryItemRarity.Rare, true, 5, 0.1f, true, true, 120, 40, report, scroll), 120),
                (EnsureItem("Whetstone", "malbers.v3.demo.whetstone", "Whetstone", "Sharpens a weapon by one level.",
                    Item("IronIngot"), InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 10, 0.5f, true, true, 60, 20, report, whet), 60),
                (EnsureItem("CellarKey", "malbers.v3.demo.cellar-key", "Cellar Key", "Opens the cellar door. Use it next to the door.",
                    Item("AncientKey"), InventoryItemCategory.KeyItem, InventoryItemRarity.Uncommon, false, 1, 0.1f, true, false, 15, 0, report), 15),
                (EnsureItem("CampfireKit", "malbers.v3.demo.campfire-kit", "Campfire Kit", "Places a campfire in front of you for a minute and a half.",
                    Item("WoodLog"), InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 5, 2f, true, true, 20, 5, report, campfire), 20),
                (EnsureItem("RecallStone", "malbers.v3.demo.recall-stone", "Recall Stone", "Takes you Home. Works anywhere Home is in the same area.",
                    Item("Sapphire"), InventoryItemCategory.Consumable, InventoryItemRarity.Rare, true, 5, 0.2f, true, true, 80, 25, report, recall), 80),
                (EnsureItem("TravellersBackpack", "malbers.v3.demo.travellers-backpack", "Traveller's Backpack", "Your bag gets 10 more slots and 15 kg more carry limit, for good.",
                    Item("ScoutPauldron"), InventoryItemCategory.Consumable, InventoryItemRarity.Epic, true, 1, 1.5f, true, true, 250, 0, report, grow), 250),
                (EnsureItem("MysteryBox", "malbers.v3.demo.mystery-box", "Mystery Box", "Gold, apples, or something you'll regret.",
                    Item("Ruby"), InventoryItemCategory.Consumable, InventoryItemRarity.Rare, true, 10, 0.5f, true, true, 35, 10, report, mystery), 35),
            };

            if (AddToCatalog(made.Select(pair => pair.item).Append(bottle))) report.Add("the new items in the demo catalog");
            if (AddToSupplyTrader(made, gold)) report.Add("the new items at the Supply Trader");
            if (CapBackpacks()) report.Add("a cap of 30 extra slots on the demo capacity profile");
            string quest = ApplyQuestForge(Item("Whetstone"));
            if (!string.IsNullOrEmpty(quest)) report.Add(quest);
            AssetDatabase.SaveAssets();
            return report.Count == 0 ? "demo item actions already set up." : "demo item actions: " + string.Join(", ", report) + ".";
        }

        private static T Action<T>(string title, List<string> report, Action<T> configure) where T : InventoryItemAction
        {
            string path = $"{ActionsFolder}/{title}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var action = ScriptableObject.CreateInstance<T>();
            configure(action);
            AssetDatabase.CreateAsset(action, path);
            report.Add(title + " action");
            return action;
        }

        private static InventoryItemDefinition EnsureItem(string file, string id, string title, string description, InventoryItemDefinition iconFrom,
            InventoryItemCategory category, InventoryItemRarity rarity, bool stackable, int stack, float weight, bool usable, bool consume,
            int buy, int sell, List<string> report, params InventoryItemAction[] use)
        {
            string path = $"{ItemsFolder}/{file}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            if (existing != null) return existing;
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            bool key = category == InventoryItemCategory.KeyItem; // key items are protected: not dropped, sold or deleted
            item.EditorSetData(id, title, description, iconFrom != null ? iconFrom.Icon : null, category, rarity, stackable, stack, weight, usable, !key,
                string.Empty, InventoryEquipmentSlot.None, !key, !key, buy, sell);
            if (use != null && use.Length > 0) item.EditorSetActions(InventoryItemActionPhase.Use, use.Where(action => action != null));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("consumeOnUse").boolValue = consume;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(item, path);
            report.Add(title);
            return item;
        }

        private static bool AddToCatalog(IEnumerable<InventoryItemDefinition> items)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            if (catalog == null) return false;
            List<InventoryItemDefinition> missing = items.Where(item => item != null && !catalog.Items.Contains(item)).ToList();
            if (missing.Count == 0) return false;
            catalog.EditorSetItems(catalog.Items.Concat(missing).ToList());
            EditorUtility.SetDirty(catalog);
            return true;
        }

        private static bool AddToSupplyTrader(List<(InventoryItemDefinition item, long price)> items, InventoryCurrencyDefinition gold)
        {
            var trader = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(Data + "/Vendors/SupplyTrader.asset");
            if (trader == null || gold == null) return false;
            List<(InventoryItemDefinition item, long price)> missing = items.Where(pair => pair.item != null && trader.Stock.All(entry => entry.Item != pair.item)).ToList();
            if (missing.Count == 0) return false;
            var stock = trader.Stock.ToList();
            foreach ((InventoryItemDefinition item, long price) in missing)
                stock.Add(new InventoryVendorEntryDefinition(item, item.Stackable ? 10 : 1, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, price) }));
            trader.EditorSetData(trader.VendorId, trader.DisplayName, stock);
            EditorUtility.SetDirty(trader);
            return true;
        }

        private static bool CapBackpacks()
        {
            var profile = AssetDatabase.LoadAssetAtPath<InventoryCapacityProfile>(Data + "/InventoryV3DemoCapacity.asset");
            if (profile == null) return false;
            var serialized = new SerializedObject(profile);
            SerializedProperty cap = serialized.FindProperty("maxExtraSlots");
            if (cap == null || cap.intValue != 0) return false;
            cap.intValue = 30;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// A small campfire: logs and V3's own campfire flames (in the current effect look). Made once, next to the demo
        /// item actions; an older one with the Malbers fire particles is remade (same file, so links keep working).
        /// </summary>
        public static GameObject EnsureCampfirePrefab(List<string> report)
        {
            string path = ActionsFolder + "/Demo Campfire.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject flamesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3EffectPrefabs.AuraPath(InventoryV3EffectPrefabs.Campfire))
                ?? InventoryV3EffectPrefabs.Aura(InventoryV3EffectPrefabs.Campfire);
            if (existing != null && UsesOwnFlames(existing, flamesPrefab)) return existing;
            var root = new GameObject("Demo Campfire");
            for (int i = 0; i < 3; i++)
            {
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = "Log";
                log.transform.SetParent(root.transform, false);
                log.transform.localScale = new Vector3(0.12f, 0.35f, 0.12f);
                log.transform.localRotation = Quaternion.Euler(90f, i * 60f, 0f);
                log.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                Object.DestroyImmediate(log.GetComponent<Collider>());
            }
            if (flamesPrefab != null)
            {
                var flames = (GameObject)PrefabUtility.InstantiatePrefab(flamesPrefab);
                flames.transform.SetParent(root.transform, false);
                flames.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            report.Add(existing != null ? "the demo campfire's flames (V3's own now)" : "a demo campfire prefab");
            return saved;
        }

        private static bool UsesOwnFlames(GameObject campfire, GameObject flames)
        {
            foreach (Transform child in campfire.transform)
                if (flames != null && PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == flames) return true;
            return false;
        }

        /// <summary>With QuestForge installed: a Sealed Letter that starts a small quest ("use a Whetstone once").</summary>
        private static string ApplyQuestForge(InventoryItemDefinition whetstone)
        {
            Type hook = InventoryV3ActionCatalog.FindType("MalbersAnimations.InventorySystem.V3.QuestForge.Editor.InventoryQuestForgeDemoItemActions");
            var apply = hook?.GetMethod("Apply", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return apply != null ? apply.Invoke(null, new object[] { ItemsFolder, ActionsFolder, whetstone }) as string : null;
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyScene()
        {
            var report = new List<string>();
            if (EnsureHome()) report.Add("a Home teleport point by the player");
            if (EnsureCellarDoor()) report.Add("a cellar door that opens with the Cellar Key");
            if (report.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return report.Count == 0 ? "demo scene item actions already set up." : "demo scene: added " + string.Join(", ", report) + ".";
        }

        private static bool EnsureHome()
        {
            if (InventoryV3TeleportPoints.Find(HomePointId) != null) return false;
            Transform player = Object.FindAnyObjectByType<InventoryStatusReceiver>()?.transform;
            var go = new GameObject(HomePointName);
            go.transform.position = player != null ? player.position + player.right * 1.5f : Vector3.zero;
            go.transform.rotation = player != null ? player.rotation : Quaternion.identity;
            go.AddComponent<InventoryTeleportPoint>().EditorConfigure(HomePointId, "Home");
            Undo.RegisterCreatedObjectUndo(go, "Add Home teleport point");
            return true;
        }

        private static bool EnsureCellarDoor()
        {
            if (GameObject.Find(CellarDoorName) != null) return false;
            var key = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(ItemsFolder + "/CellarKey.asset");
            if (key == null) return false;
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = CellarDoorName;
            door.transform.position = GroundAt(CellarDoorPosition) + Vector3.up * 1.1f;
            door.transform.localScale = new Vector3(1.4f, 2.2f, 0.2f);
            var listener = door.AddComponent<InventoryItemUsedListener>();
            listener.EditorConfigure(key, 3f, true);
            // Using the key next to the door hides it: the door is "open".
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(listener.OnUsed, door.SetActive, false);
            Undo.RegisterCreatedObjectUndo(door, "Add cellar door");
            return true;
        }

        private static Vector3 GroundAt(Vector3 position) =>
            Physics.Raycast(position + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : position;
    }
}
