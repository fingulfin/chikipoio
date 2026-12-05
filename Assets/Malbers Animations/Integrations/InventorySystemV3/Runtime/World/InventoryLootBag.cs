using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryLootDespawnPolicy
    {
        Never,
        Time,
        Distance
    }

    /// <summary>A loot bag dropped at runtime (by a spawner or a Loot Drop, or a body that wasn't emptied), as saved with its scene.</summary>
    [Serializable]
    public sealed class InventoryDroppedBagSaveData
    {
        public string displayName;
        public bool body;
        public string prefabKey;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public List<InventoryLootSaveData> entries = new List<InventoryLootSaveData>();
    }

    [DisallowMultipleComponent]
    public sealed class InventoryLootBag : MonoBehaviour, IInventoryWorldState
    {
        public const string DroppedKind = "dropped-bag";

        [SerializeField] private string persistentId;
        [SerializeField] private InventoryLootTable lootTable;
        [Tooltip("The screens that show the Loot screen. Empty: found at runtime.")]
        [SerializeField] private InventoryFeatureShowcaseController featureShowcase;
        [SerializeField] private InventoryLootDespawnPolicy despawnPolicy;
        [InventoryShowIf(nameof(despawnPolicy), InventoryLootDespawnPolicy.Time)]
        [SerializeField, Min(1f)] private float despawnSeconds = 120f;
        [InventoryShowIf(nameof(despawnPolicy), InventoryLootDespawnPolicy.Distance)]
        [SerializeField, Min(1f)] private float despawnDistance = 40f;
        [Tooltip("Distance is measured from this. Empty: the player.")]
        [InventoryShowIf(nameof(despawnPolicy), InventoryLootDespawnPolicy.Distance)]
        [SerializeField] private Transform distanceTarget;
        [SerializeField] private bool destroyWhenEmpty = true;
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onEmptied = new UnityEvent();

        private readonly InventoryLootCollection collection = new InventoryLootCollection();
        private float remainingTime;
        // Bags created at runtime (a spawner, a Loot Drop, a body) are saved as dropped bags and recreated on load.
        private bool spawnedAtRuntime;
        private string displayName;
        private bool isBody;
        private string prefabKey = "default";

        public InventoryLootCollection Collection => collection;
        public string PersistentId => string.IsNullOrWhiteSpace(persistentId) ? gameObject.scene.name + "/" + name : persistentId;
        /// <summary>The name the Loot screen shows: the enemy's name for a body, else the bag's.</summary>
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? CleanName(name) : displayName;
        /// <summary>True when this is loot on a dead creature rather than a bag.</summary>
        public bool IsBody => isBody;
        public bool SpawnedAtRuntime => spawnedAtRuntime;
        public InventoryLootDespawnPolicy DespawnPolicy => despawnPolicy;

        /// <summary>Raised when the bag is emptied (before it is destroyed, if it is).</summary>
        public event Action Emptied;

        public void Initialize(IEnumerable<InventoryLootRoll> rolls)
        {
            var entries = new List<InventoryLootEntry>();
            if (rolls != null)
            {
                foreach (InventoryLootRoll roll in rolls)
                    if (roll.IsValid)
                        entries.Add(roll.ToEntry());
            }
            MarkRuntime();
            collection.SetEntries(entries);
        }

        /// <summary>Makes this the loot on a dead creature: named after it, never destroyed with it, and saved as a bag.</summary>
        public void InitializeBody(IEnumerable<InventoryLootRoll> rolls, string creatureName)
        {
            isBody = true;
            destroyWhenEmpty = false;
            despawnPolicy = InventoryLootDespawnPolicy.Never;
            displayName = creatureName;
            Initialize(rolls);
        }

        /// <summary>Which prefab recreates this bag after a reload (see <see cref="InventoryLootSettings.KeyFor"/>).</summary>
        public void SetPrefabKey(string key) => prefabKey = string.IsNullOrEmpty(key) ? "default" : key;

        public void SetDisplayName(string value) => displayName = value;

        /// <summary>Gives a bag created at runtime its own saved identity. Call before it is enabled (see InventoryLootDelivery.CreateBag).</summary>
        internal void MarkRuntime()
        {
            if (spawnedAtRuntime) return;
            spawnedAtRuntime = true;
            if (string.IsNullOrWhiteSpace(persistentId) || !persistentId.StartsWith("dropbag-", StringComparison.Ordinal))
                persistentId = "dropbag-" + InventoryPersistentIds.New();
        }

        private void Awake()
        {
            remainingTime = despawnSeconds;
            collection.Changed += HandleChanged;
            if (lootTable != null)
            {
                collection.SetEntries(ToEntries(lootTable.RollForPlayer(unchecked(Environment.TickCount ^ GetEntityId().GetHashCode()))));
            }
        }

        private static IEnumerable<InventoryLootEntry> ToEntries(IEnumerable<InventoryLootRoll> rolls)
        {
            foreach (InventoryLootRoll roll in rolls)
                if (roll.IsValid) yield return roll.ToEntry();
        }

        public IEnumerable<InventoryLootSnapshot> CaptureState() => collection.Capture();

        public bool RestoreState(IEnumerable<InventoryLootSnapshot> state, InventoryItemCatalog catalog)
        {
            return collection.TryRestore(state, catalog, out _);
        }

        private void OnEnable()
        {
            InventoryWorldStateRegistry.Register(this);
            InventoryLootBeacon.Track(this);
        }

        private void OnDisable()
        {
            InventoryWorldStateRegistry.Unregister(this);
            InventoryLootBeacon.Untrack(this);
        }

        private void OnDestroy()
        {
            collection.Changed -= HandleChanged;
        }

        // Saved with its scene by the persistence coordinator. An emptied bag is saved as empty, so it stays gone.
        public event Action StateChanged;
        public string StateKind => spawnedAtRuntime ? DroppedKind : "loot-bag";
        public Scene StateScene => gameObject.scene;
        // A dropped bag that was emptied is gone: its record is removed rather than kept.
        public bool IsPersistent => !spawnedAtRuntime || !collection.IsEmpty;

        string IInventoryWorldState.CaptureState()
        {
            if (spawnedAtRuntime)
            {
                var dropped = new InventoryDroppedBagSaveData
                {
                    displayName = displayName, body = isBody, prefabKey = prefabKey,
                    position = transform.position, rotation = isBody ? Quaternion.identity : transform.rotation
                };
                foreach (InventoryLootSnapshot loot in CaptureState()) dropped.entries.Add(InventoryLootSaveConversion.ToSave(loot));
                return JsonUtility.ToJson(dropped);
            }

            var saved = new InventoryLootBagSnapshot { persistentId = PersistentId };
            foreach (InventoryLootSnapshot loot in CaptureState()) saved.entries.Add(InventoryLootSaveConversion.ToSave(loot));
            return JsonUtility.ToJson(saved);
        }

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            // A dropped bag is recreated from its record (SpawnDropped), so it is already in its saved state.
            if (spawnedAtRuntime) { error = null; return true; }
            InventoryLootBagSnapshot saved;
            try { saved = JsonUtility.FromJson<InventoryLootBagSnapshot>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            if (saved == null) { error = $"Loot bag '{PersistentId}' state is missing."; return false; }
            var probe = new InventoryLootCollection();
            if (!probe.TryRestore(InventoryLootSaveConversion.FromSave(saved.entries), catalog, out error)) return false;
            RestoreState(InventoryLootSaveConversion.FromSave(saved.entries), catalog);
            if (collection.IsEmpty && destroyWhenEmpty) Destroy(gameObject);
            return true;
        }

        /// <summary>Recreates a saved dropped bag (or an unemptied body, as a bag) in its scene. Null when it can't be.</summary>
        public static InventoryLootBag SpawnDropped(string id, string json, InventoryItemCatalog catalog, Scene scene)
        {
            InventoryDroppedBagSaveData saved;
            try { saved = JsonUtility.FromJson<InventoryDroppedBagSaveData>(json); }
            catch (Exception) { return null; }
            if (saved == null || saved.entries == null || saved.entries.Count == 0) return null;
            var restored = new InventoryLootCollection();
            if (!restored.TryRestore(InventoryLootSaveConversion.FromSave(saved.entries), catalog, out _) || restored.IsEmpty) return null;

            InventoryLootSettings settings = InventoryLootSettings.Active;
            InventoryLootBag prefab = settings.PrefabFor(saved.prefabKey);
            InventoryLootBag bag = InventoryLootDeliveryService.CreateBag(prefab, saved.position, saved.rotation);
            if (bag == null) return null;
            if (scene.IsValid() && scene.isLoaded && bag.gameObject.scene != scene) SceneManager.MoveGameObjectToScene(bag.gameObject, scene);
            bag.persistentId = id;
            bag.spawnedAtRuntime = true;
            bag.prefabKey = string.IsNullOrEmpty(saved.prefabKey) ? "default" : saved.prefabKey;
            bag.displayName = saved.displayName;
            bag.collection.TryRestore(InventoryLootSaveConversion.FromSave(saved.entries), catalog, out _);
            return bag;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterRespawner() =>
            InventoryWorldStateRegistry.RegisterDroppedKind(DroppedKind, (id, json, catalog, scene) => SpawnDropped(id, json, catalog, scene) != null);

        private void Update()
        {
            if (despawnPolicy == InventoryLootDespawnPolicy.Time)
            {
                // The clock waits while the player has this bag open.
                if (IsOpen) return;
                remainingTime -= Time.deltaTime;
                if (remainingTime <= 0f) Destroy(gameObject);
            }
            else if (despawnPolicy == InventoryLootDespawnPolicy.Distance)
            {
                Transform target = distanceTarget != null ? distanceTarget : InventoryLootRuntime.PlayerTransform;
                if (target != null && !IsOpen &&
                    Vector3.SqrMagnitude(target.position - transform.position) > despawnDistance * despawnDistance)
                    Destroy(gameObject);
            }
        }

        /// <summary>True while the Loot screen shows this bag.</summary>
        public bool IsOpen
        {
            get
            {
                InventoryFeatureShowcaseController screens = Screens;
                return screens != null && screens.ActiveLootBag == this && screens.IsLootOpen;
            }
        }

        private InventoryFeatureShowcaseController Screens => featureShowcase != null ? featureShowcase : InventoryLootRuntime.Showcase;

        public void Open()
        {
            Screens?.OpenLootBag(this);
            onOpened.Invoke();
        }

        /// <summary>Takes everything that fits without opening a screen (hold to take all).</summary>
        public InventoryOperationResult TakeAll()
        {
            InventoryFeatureShowcaseController screens = Screens;
            return screens != null
                ? screens.TakeAllFrom(this)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "There is no inventory to take loot into.");
        }

        private void HandleChanged()
        {
            StateChanged?.Invoke();
            InventoryLootBeacon.Refresh(this);
            if (!collection.IsEmpty)
            {
                return;
            }

            onEmptied.Invoke();
            Emptied?.Invoke();
            if (destroyWhenEmpty) Destroy(gameObject);
        }

        private static string CleanName(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            value = value.Replace("(Clone)", string.Empty).Trim();
            return value.StartsWith("Loot Bag - ", StringComparison.Ordinal) ? value.Substring("Loot Bag - ".Length) : value;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryLootTable table,
            InventoryFeatureShowcaseController showcase,
            InventoryLootDespawnPolicy policy,
            Transform target)
        {
            lootTable = table;
            featureShowcase = showcase;
            despawnPolicy = policy;
            distanceTarget = target;
            if (string.IsNullOrWhiteSpace(persistentId)) persistentId = GuidFromHierarchy(transform);
        }

        public void EditorSetPersistentId(string id) => persistentId = id;

        private static string GuidFromHierarchy(Transform value)
        {
            string path = value != null ? value.name : "loot";
            for (Transform parent = value?.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return "scene-loot:" + path;
        }
#endif
    }
}
