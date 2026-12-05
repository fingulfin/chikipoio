using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Keeps the IDs scene objects are saved under valid: every chest, pickup, loot bag and spawner has one, no two in a
    /// scene share one (a duplicated chest would otherwise share its original's contents), and the scene has an
    /// <see cref="InventorySceneIdentity"/>. Runs automatically when a scene with inventory objects is saved.
    /// </summary>
    [InitializeOnLoad]
    public static class InventoryV3PersistentIdTools
    {
        public readonly struct Entry
        {
            public readonly Component Component;
            public readonly string Kind;
            public readonly string Field;

            public Entry(Component component, string kind, string field)
            {
                Component = component;
                Kind = kind;
                Field = field;
            }

            public string Id => new SerializedObject(Component).FindProperty(Field)?.stringValue ?? string.Empty;
        }

        static InventoryV3PersistentIdTools()
        {
            EditorSceneManager.sceneSaving -= HandleSceneSaving;
            EditorSceneManager.sceneSaving += HandleSceneSaving;
        }

        private static void HandleSceneSaving(Scene scene, string path)
        {
            if (Application.isPlaying || !HasInventoryObjects(scene)) return;
            int changed = Repair(scene, false);
            if (changed > 0) Debug.Log($"[Inventory V3] Gave {changed} scene objects in '{scene.name}' their own save IDs.");
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Fix Save IDs In Open Scenes", false, 201)]
        public static void RepairOpenScenes()
        {
            int changed = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && HasInventoryObjects(scene)) changed += Repair(scene, true);
            }
            Debug.Log(changed > 0 ? $"[Inventory V3] Fixed {changed} save IDs." : "[Inventory V3] Every save ID is already unique.");
        }

        /// <summary>Every object in the scene saved under an ID it holds itself.</summary>
        public static List<Entry> Entries(Scene scene)
        {
            var entries = new List<Entry>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (InventoryChest chest in root.GetComponentsInChildren<InventoryChest>(true)) entries.Add(new Entry(chest, "chest", "chestId"));
                foreach (InventoryWorldItem item in root.GetComponentsInChildren<InventoryWorldItem>(true)) entries.Add(new Entry(item, "pickup", "persistentId"));
                foreach (InventoryCurrencyPickup pickup in root.GetComponentsInChildren<InventoryCurrencyPickup>(true)) entries.Add(new Entry(pickup, "pickup", "persistentId"));
                foreach (InventoryLootBag bag in root.GetComponentsInChildren<InventoryLootBag>(true)) entries.Add(new Entry(bag, "loot-bag", "persistentId"));
                foreach (InventoryWorldSpawner spawner in root.GetComponentsInChildren<InventoryWorldSpawner>(true)) entries.Add(new Entry(spawner, "spawner", "persistentId"));
            }
            return entries;
        }

        /// <summary>Groups of objects in the scene that share a save ID.</summary>
        public static List<List<Entry>> Duplicates(Scene scene) =>
            Entries(scene).Where(entry => !string.IsNullOrWhiteSpace(entry.Id))
                .GroupBy(entry => entry.Kind + "\n" + entry.Id).Where(group => group.Count() > 1)
                .Select(group => group.ToList()).ToList();

        /// <summary>Vendors that share a vendor definition in one scene. Their stock would be saved as one.</summary>
        public static List<string> DuplicateVendors(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<InventoryVendor>(true))
                .Where(vendor => !string.IsNullOrWhiteSpace(vendor.VendorId)).GroupBy(vendor => vendor.VendorId)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToList();

        public static bool HasInventoryObjects(Scene scene) =>
            scene.IsValid() && scene.isLoaded && scene.GetRootGameObjects().Any(root =>
                root.GetComponentInChildren<InventoryPersistenceCoordinator>(true) != null || Entries(scene).Count > 0);

        /// <summary>Adds a scene identity and gives missing or duplicated IDs new ones. Returns how many changed.</summary>
        public static int Repair(Scene scene, bool undo)
        {
            int changed = EnsureSceneIdentity(scene, undo) ? 1 : 0;
            var seen = new HashSet<string>();
            foreach (Entry entry in Entries(scene))
            {
                string id = entry.Id;
                bool missing = string.IsNullOrWhiteSpace(id);
                if (!missing && seen.Add(entry.Kind + "\n" + id)) continue;
                SetId(entry, InventoryPersistentIds.New(), undo);
                changed++;
            }
            if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        }

        /// <summary>Adds an <see cref="InventorySceneIdentity"/> when the scene has none. True when one was added.</summary>
        public static bool EnsureSceneIdentity(Scene scene, bool undo)
        {
            if (!scene.IsValid() || scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<InventorySceneIdentity>(true) != null)) return false;
            var holder = new GameObject("Inventory Scene Identity");
            SceneManager.MoveGameObjectToScene(holder, scene);
            if (undo) Undo.RegisterCreatedObjectUndo(holder, "Add Inventory Scene Identity");
            InventorySceneIdentity identity = holder.AddComponent<InventorySceneIdentity>();
            identity.EditorSetId(InventoryPersistentIds.New());
            return true;
        }

        private static void SetId(Entry entry, string id, bool undo)
        {
            var serialized = new SerializedObject(entry.Component);
            SerializedProperty property = serialized.FindProperty(entry.Field);
            if (property == null) return;
            property.stringValue = id;
            if (undo) serialized.ApplyModifiedProperties();
            else serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
