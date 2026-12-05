using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public sealed class InventoryV3ProjectSnapshot
    {
        public InventoryV3ProjectSnapshot(
            DateTime scannedAtUtc,
            string sceneName,
            IReadOnlyList<InventoryItemDefinition> items,
            IReadOnlyList<InventoryV3Controller> controllers,
            int catalogCount,
            int recipeCount,
            int currencyCount,
            int vendorCount,
            int chestCount,
            int cookingStationCount,
            int lootTableCount,
            int persistenceCoordinatorCount,
            bool malbersAvailable,
            bool questForgeAvailable)
        {
            ScannedAtUtc = scannedAtUtc;
            SceneName = sceneName ?? string.Empty;
            Items = items ?? Array.Empty<InventoryItemDefinition>();
            Controllers = controllers ?? Array.Empty<InventoryV3Controller>();
            CatalogCount = catalogCount;
            RecipeCount = recipeCount;
            CurrencyCount = currencyCount;
            VendorCount = vendorCount;
            ChestCount = chestCount;
            CookingStationCount = cookingStationCount;
            LootTableCount = lootTableCount;
            PersistenceCoordinatorCount = persistenceCoordinatorCount;
            MalbersAvailable = malbersAvailable;
            QuestForgeAvailable = questForgeAvailable;
        }

        public DateTime ScannedAtUtc { get; }
        public string SceneName { get; }
        public IReadOnlyList<InventoryItemDefinition> Items { get; }
        public IReadOnlyList<InventoryV3Controller> Controllers { get; }
        public int CatalogCount { get; }
        public int RecipeCount { get; }
        public int CurrencyCount { get; }
        public int VendorCount { get; }
        public int ChestCount { get; }
        public int CookingStationCount { get; }
        public int LootTableCount { get; }
        public int PersistenceCoordinatorCount { get; }
        public bool MalbersAvailable { get; }
        public bool QuestForgeAvailable { get; }
    }

    /// <summary>
    /// Cached project/scene discovery for editor views. Scanning only occurs on explicit request or invalidation.
    /// </summary>
    [InitializeOnLoad]
    public static class InventoryV3ProjectScanner
    {
        private static InventoryV3ProjectSnapshot cached;
        private static bool dirty = true;
        private static int revision;
        private static int contentRevision;

        // Asset-side results, kept until an asset changes (scene edits don't touch them).
        private static IReadOnlyList<InventoryItemDefinition> cachedItems;
        private static int[] cachedCounts;
        private static bool? malbersAvailable, questForgeAvailable;
        private static int cachedContentRevision = -1;

        static InventoryV3ProjectScanner()
        {
            EditorApplication.projectChanged += Invalidate;
            EditorApplication.hierarchyChanged += InvalidateScene;
        }

        public static bool HasCachedSnapshot => cached != null && !dirty;

        /// <summary>Changes whenever the project or the scene changes.</summary>
        public static int Revision => revision;

        /// <summary>Changes only when assets change (not on scene edits), so asset checks can be cached across scene edits.</summary>
        public static int ContentRevision => contentRevision;

        public static InventoryV3ProjectSnapshot Scan(bool force = false)
        {
            if (!force && cached != null && !dirty) return cached;

            if (force || cachedContentRevision != contentRevision || cachedItems == null)
            {
                cachedItems = LoadAssets<InventoryItemDefinition>();
                cachedCounts = new[]
                {
                    FindAssetCount<InventoryItemCatalog>(),
                    FindAssetCount<InventoryRecipeDefinition>(),
                    FindAssetCount<InventoryCurrencyDefinition>(),
                    FindAssetCount<InventoryVendorDefinition>(),
                    FindAssetCount<InventoryLootTable>()
                };
                cachedContentRevision = contentRevision;
            }
            if (malbersAvailable == null) malbersAvailable = IsTypeAvailable("MalbersAnimations.Controller.MAnimal");
            if (questForgeAvailable == null) questForgeAvailable = IsTypeAvailable("MalbersAnimations.QuestForge.QuestManager");

            Scene scene = SceneManager.GetActiveScene();
            cached = new InventoryV3ProjectSnapshot(
                DateTime.UtcNow,
                scene.IsValid() ? scene.name : string.Empty,
                cachedItems,
                FindSceneObjects<InventoryV3Controller>(scene),
                cachedCounts[0],
                cachedCounts[1],
                cachedCounts[2],
                cachedCounts[3],
                FindSceneObjects<InventoryChest>(scene).Count,
                FindSceneObjects<InventoryCookingStation>(scene).Count,
                cachedCounts[4],
                FindSceneObjects<InventoryPersistenceCoordinator>(scene).Count,
                malbersAvailable.Value,
                questForgeAvailable.Value);
            dirty = false;
            return cached;
        }

        /// <summary>Something in the project (or anything at all) changed: rescan everything next time.</summary>
        public static void Invalidate()
        {
            dirty = true;
            revision++;
            contentRevision++;
            InventoryV3ProjectAuditService.Invalidate();
        }

        /// <summary>Only the scene changed: rescan the scene next time, keep the asset results.</summary>
        public static void InvalidateScene()
        {
            dirty = true;
            revision++;
        }

        private static int FindAssetCount<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}").Length;

        private static IReadOnlyList<T> LoadAssets<T>() where T : UnityEngine.Object
        {
            return AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(asset => asset != null)
                .OrderBy(asset => AssetDatabase.GetAssetPath(asset), StringComparer.Ordinal)
                .ToArray();
        }

        private static IReadOnlyList<T> FindSceneObjects<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid()) return Array.Empty<T>();
            var paths = new Dictionary<Transform, string>();
            return Resources.FindObjectsOfTypeAll<T>()
                .Where(value => value != null && value.gameObject.scene == scene)
                .OrderBy(value => GetHierarchyPath(value.transform, paths), StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>"Root/Child/Leaf", memoised per parent so a scene with thousands of objects builds each prefix once.</summary>
        internal static string GetHierarchyPath(Transform value, Dictionary<Transform, string> memo)
        {
            if (value == null) return string.Empty;
            if (memo.TryGetValue(value, out string path)) return path;
            path = value.parent == null ? value.name : GetHierarchyPath(value.parent, memo) + "/" + value.name;
            memo[value] = path;
            return path;
        }

        private static bool IsTypeAvailable(string fullName)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetType(fullName, false) != null);
        }
    }
}
