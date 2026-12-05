using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A scene object whose state is saved with its scene rather than with the player: chests, vendors, loot bags,
    /// pickups, spawners. Implement it on your own components to save them the same way. The object registers with
    /// <see cref="InventoryWorldStateRegistry"/> while enabled; the persistence coordinator restores it when it appears
    /// and captures it when it saves or when the object goes away (for example when its scene unloads).
    /// </summary>
    public interface IInventoryWorldState
    {
        /// <summary>Unique within its scene and stable between sessions.</summary>
        string PersistentId { get; }
        /// <summary>Short stable type name, for example "chest". Together with the ID it identifies the record.</summary>
        string StateKind { get; }
        /// <summary>The scene the object belongs to.</summary>
        Scene StateScene { get; }
        /// <summary>False for objects that should not be saved right now (for example a pickup spawned at runtime).</summary>
        bool IsPersistent { get; }
        /// <summary>The object's current state as JSON.</summary>
        string CaptureState();
        /// <summary>Applies saved state. Must change nothing and return false with a reason when the state is invalid.</summary>
        bool TryRestoreState(string json, InventoryItemCatalog catalog, out string error);
        /// <summary>Raised whenever the state changes, so it gets saved.</summary>
        event Action StateChanged;
    }

    /// <summary>
    /// A saved scene object with timers (restocking, respawning). After its scene loads again it is told how much play
    /// time passed while the scene was not loaded, so its timers catch up instead of freezing.
    /// </summary>
    public interface IInventoryPlayTimeAware
    {
        void AdvancePlayTime(double seconds);
    }

    /// <summary>One saved scene object.</summary>
    [Serializable]
    public sealed class InventoryWorldRecord
    {
        public string kind;
        public string id;
        public string json;

        public bool Matches(string recordKind, string recordId) =>
            string.Equals(kind, recordKind, StringComparison.Ordinal) && string.Equals(id, recordId, StringComparison.Ordinal);
    }

    /// <summary>Everything saved for one scene. Records of objects that are not in the scene are kept unchanged.</summary>
    [Serializable]
    public sealed class InventorySceneSaveData
    {
        public string sceneKey;
        public string sceneName;
        /// <summary>Total play time when this section was last saved, so timers can catch up on return.</summary>
        public double playSecondsAtSave;
        public List<InventoryWorldRecord> records = new List<InventoryWorldRecord>();

        public InventoryWorldRecord Find(string kind, string id)
        {
            foreach (InventoryWorldRecord record in records)
                if (record != null && record.Matches(kind, id)) return record;
            return null;
        }

        public void Put(string kind, string id, string json)
        {
            InventoryWorldRecord record = Find(kind, id);
            if (record == null) records.Add(new InventoryWorldRecord { kind = kind, id = id, json = json });
            else record.json = json;
        }

        public int RemoveAll(string kind) => records.RemoveAll(record => record == null || record.kind == kind);
    }

    /// <summary>
    /// One save slot (schema 3): the player's state, which travels between scenes, and one section per scene the player
    /// has visited. Written as one atomic file, so the bag and a chest can never disagree after a crash.
    /// </summary>
    [Serializable]
    public sealed class InventorySaveDocument
    {
        public const int CurrentSchemaVersion = 3;
        /// <summary>The section that holds world state from saves made before scenes had their own sections.</summary>
        public const string LegacySceneKey = "legacy";

        public int schemaVersion = CurrentSchemaVersion;
        public string transactionId;
        public string commitMarker;
        public long utcTicks;
        /// <summary>Play time across every scene, in seconds. Restock and crafting timers use it.</summary>
        public double playSeconds;
        /// <summary>The player's state: bag, loadout, wallet, recipes, crafting queues, status effects. World lists are empty.</summary>
        public InventoryWorldSnapshot player;
        public List<InventorySceneSaveData> scenes = new List<InventorySceneSaveData>();

        public InventorySceneSaveData Scene(string key, bool create = false)
        {
            foreach (InventorySceneSaveData scene in scenes)
                if (scene != null && scene.sceneKey == key) return scene;
            if (!create) return null;
            var created = new InventorySceneSaveData { sceneKey = key };
            scenes.Add(created);
            return created;
        }
    }

    /// <summary>Scene objects with saved state that are currently enabled.</summary>
    public static class InventoryWorldStateRegistry
    {
        private static readonly List<IInventoryWorldState> states = new List<IInventoryWorldState>();

        public static IReadOnlyList<IInventoryWorldState> All => states;
        public static event Action<IInventoryWorldState> Registered;
        public static event Action<IInventoryWorldState> Unregistering;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            states.Clear();
            Registered = null;
            Unregistering = null;
        }

        public static void Register(IInventoryWorldState state)
        {
            if (state == null || states.Contains(state)) return;
            states.Add(state);
            Registered?.Invoke(state);
        }

        public static void Unregister(IInventoryWorldState state)
        {
            if (state == null || !states.Contains(state)) return;
            Unregistering?.Invoke(state);
            states.Remove(state);
        }

        // Kinds of objects created at runtime that the coordinator recreates from their records when their scene loads.
        // Not cleared with the other statics: registrations are the same every play session.
        private static readonly Dictionary<string, Func<string, string, InventoryItemCatalog, Scene, bool>> droppedKinds =
            new Dictionary<string, Func<string, string, InventoryItemCatalog, Scene, bool>>();

        /// <summary>
        /// Registers a kind of object created at runtime (like a dropped loot bag). When its scene loads, each saved
        /// record of that kind whose object isn't in the scene is passed to <paramref name="respawn"/> (id, json, item
        /// catalog, scene), which recreates it and returns false when it can't (the record is then dropped).
        /// </summary>
        public static void RegisterDroppedKind(string kind, Func<string, string, InventoryItemCatalog, Scene, bool> respawn)
        {
            if (string.IsNullOrEmpty(kind) || respawn == null) return;
            droppedKinds[kind] = respawn;
        }

        public static bool TryGetDroppedKind(string kind, out Func<string, string, InventoryItemCatalog, Scene, bool> respawn) =>
            droppedKinds.TryGetValue(kind ?? string.Empty, out respawn);

        /// <summary>The registered objects in one scene.</summary>
        public static List<IInventoryWorldState> InScene(Scene scene)
        {
            var result = new List<IInventoryWorldState>();
            foreach (IInventoryWorldState state in states)
                if (state is UnityEngine.Object unity && unity != null && state.StateScene == scene) result.Add(state);
            return result;
        }
    }

    /// <summary>Stable names for scenes, from <see cref="InventorySceneIdentity"/> when the scene has one.</summary>
    public static class InventorySceneKeys
    {
        public static string KeyFor(Scene scene)
        {
            string id = InventorySceneIdentity.IdFor(scene);
            if (!string.IsNullOrWhiteSpace(id)) return id;
            if (!string.IsNullOrWhiteSpace(scene.path)) return scene.path;
            return string.IsNullOrWhiteSpace(scene.name) ? "untitled" : scene.name;
        }
    }

    /// <summary>Helpers for persistent IDs of scene objects.</summary>
    public static class InventoryPersistentIds
    {
        public static string New() => Guid.NewGuid().ToString("N");

#if UNITY_EDITOR
        /// <summary>
        /// True when the editor may give this object its own ID: it sits in a saved scene. Prefab assets (no scene) and
        /// prefabs open in Prefab Mode (not a .unity scene) get none, or every placed copy would share one; each placed
        /// copy gets its own. Objects in a scene that was never saved get theirs when it is first saved.
        /// </summary>
        public static bool CanAssignInEditor(Component component)
        {
            if (component == null) return false;
            UnityEngine.SceneManagement.Scene scene = component.gameObject.scene;
            return scene.IsValid() && !string.IsNullOrEmpty(scene.path) && scene.path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase);
        }
#endif

        /// <summary>A fallback ID from the object's place in its scene, for objects saved before they had an ID.</summary>
        public static string FromHierarchy(Component component)
        {
            if (component == null) return string.Empty;
            var path = new System.Text.StringBuilder(component.name);
            for (Transform parent = component.transform.parent; parent != null; parent = parent.parent)
                path.Insert(0, parent.name + "/");
            return path.ToString();
        }
    }
}

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Converts loot entries to and from their saved form.</summary>
    public static class InventoryLootSaveConversion
    {
        public static InventoryLootSaveData ToSave(InventoryLootSnapshot value)
        {
            InventoryItemModifications mods = value.Modifications ?? InventoryItemModifications.None;
            return new InventoryLootSaveData
            {
                kind = (int)value.Kind, itemId = value.ItemId, currency = (int)value.Currency, quantity = value.Quantity,
                currencyId = value.CurrencyId,
                enhancementLevel = mods.EnhancementLevel,
                gemIds = new System.Collections.Generic.List<string>(mods.GemIds),
                runeIds = new System.Collections.Generic.List<string>(mods.RuneIds),
                enchantmentId = mods.EnchantmentId,
                enchantmentUses = mods.EnchantmentUsesRemaining
            };
        }

        public static InventoryLootSnapshot FromSave(InventoryLootSaveData value)
        {
            var kind = (InventoryLootEntryKind)value.kind;
            string currencyId = kind == InventoryLootEntryKind.Currency
                ? (!string.IsNullOrEmpty(value.currencyId) ? value.currencyId : InventoryLegacyCurrencyIds.For((InventoryCurrency)value.currency))
                : string.Empty;
            var mods = new InventoryItemModifications(value.enhancementLevel, value.gemIds, value.runeIds, value.enchantmentId, value.enchantmentUses);
            return new InventoryLootSnapshot(kind, value.itemId, currencyId, value.quantity, mods.IsEmpty ? InventoryItemModifications.None : mods);
        }

        public static System.Collections.Generic.IEnumerable<InventoryLootSnapshot> FromSave(System.Collections.Generic.IEnumerable<InventoryLootSaveData> source)
        {
            if (source == null) yield break;
            foreach (InventoryLootSaveData value in source)
                if (value != null)
                    yield return FromSave(value);
        }
    }
}
