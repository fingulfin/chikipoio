#if MALBERS_QUESTFORGE
using System.Linq;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>
    /// Apply QuestForge Shop Demo (SHOPS_PLAN SH-D13): adds QuestForge's managers to the open scene if missing, registers
    /// the Merchants faction and Tobias Fenn on that scene's managers (instance overrides only), and gives the Supply
    /// Trader QuestForge reputation answering to Tobias, with its dearest item locked behind Friendly. It is a separate
    /// step so the V3 demo scene stays free of QuestForge. No QuestForge file, prefab, or asset is changed. Idempotent.
    /// </summary>
    public static class InventoryQuestForgeShopDemo
    {
        private const string QuestForgeRoot = "Assets/Malbers Animations/Integrations/Malbers Quest Forge";
        public const string ManagersPrefabPath = QuestForgeRoot + "/Prefabs/QuestForgeManagers.prefab";
        public const string MerchantsPath = QuestForgeRoot + "/Assets/Factions/Demo/Faction_Merchants.asset";
        public const string TobiasPath = QuestForgeRoot + "/Assets/Factions/Demo/Character_Tobias.asset";
        public const string SupplyTraderId = "malbers.v3.vendor.supply-trader";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Apply QuestForge Shop Demo")]
        private static void FromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Inventory V3] Leave Play Mode first: the QuestForge shop demo changes the open scene.");
                return;
            }
            Debug.Log("[Inventory V3] " + ApplyTo(SceneManager.GetActiveScene()) + " Save the scene to keep it.");
        }

        /// <summary>Sets up the QuestForge shop demo in <paramref name="scene"/>. Returns a short report.</summary>
        public static string ApplyTo(Scene scene)
        {
            var merchants = AssetDatabase.LoadAssetAtPath<Faction>(MerchantsPath);
            var tobias = AssetDatabase.LoadAssetAtPath<CharacterRelationshipProfile>(TobiasPath);
            if (merchants == null || tobias == null) return "QuestForge's demo faction or character is missing.";
            int changed = 0;

            FactionManager factions = Find<FactionManager>(scene);
            CharacterRelationshipManager relationships = Find<CharacterRelationshipManager>(scene);
            if (factions == null || relationships == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagersPrefabPath);
                if (prefab == null) return "QuestForge's QuestForgeManagers prefab is missing.";
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Add QuestForge managers");
                changed++;
                factions = factions != null ? factions : instance.GetComponentInChildren<FactionManager>(true);
                relationships = relationships != null ? relationships : instance.GetComponentInChildren<CharacterRelationshipManager>(true);
            }
            if (factions != null) changed += Register(factions, "allFactions", merchants);
            if (relationships != null) changed += Register(relationships, "allProfiles", tobias);

            InventoryVendor trader = Find<InventoryVendor>(scene, vendor => vendor.VendorId == SupplyTraderId);
            if (trader == null) return $"{changed} change(s); no Supply Trader in this scene to give reputation to.";
            InventoryQuestForgeVendorReputation reputation = trader.GetComponent<InventoryQuestForgeVendorReputation>();
            if (reputation == null)
            {
                reputation = Undo.AddComponent<InventoryQuestForgeVendorReputation>(trader.gameObject);
                changed++;
            }
            if (reputation.Character != tobias)
            {
                Undo.RecordObject(reputation, "Configure QuestForge reputation");
                reputation.EditorConfigure(tobias, null);
                changed++;
            }
            InventoryVendorDefinition definition = trader.Definition;
            InventoryVendorEntryDefinition dearest = definition != null
                ? definition.Stock.Where(entry => entry?.Item != null).OrderByDescending(entry => entry.Prices.Sum(price => price?.Amount ?? 0)).FirstOrDefault()
                : null;
            var serialized = new SerializedObject(reputation);
            SerializedProperty requirements = serialized.FindProperty("requirements");
            if (dearest != null && requirements != null && requirements.arraySize == 0)
            {
                reputation.EditorSetRequirements(new[]
                {
                    new InventoryQuestForgeVendorReputation.StockRequirement { item = dearest.Item, minimum = FactionDisposition.Friendly }
                });
                EditorUtility.SetDirty(reputation);
                changed++;
            }
            if (changed > 0 && scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            return $"QuestForge shop demo: {changed} change{(changed == 1 ? string.Empty : "s")}.";
        }

        // Adds an asset to a manager's list on this scene's instance (a prefab override), never on the prefab.
        private static int Register(Object manager, string listName, Object asset)
        {
            var serialized = new SerializedObject(manager);
            SerializedProperty list = serialized.FindProperty(listName);
            if (list == null) return 0;
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == asset) return 0;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = asset;
            serialized.ApplyModifiedProperties();
            return 1;
        }

        private static T Find<T>(Scene scene, System.Func<T, bool> match = null) where T : Component
        {
            if (!scene.IsValid()) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (T value in root.GetComponentsInChildren<T>(true))
                    if (match == null || match(value)) return value;
            return null;
        }
    }
}
#endif
