using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Where rolled loot goes. Never reorder: values are serialized.</summary>
    public enum InventoryLootDelivery
    {
        ScatteredWorldDrops,
        SingularLootBag,
        DirectAutoLoot,
        /// <summary>On the dead creature itself: walk up to it to open it (Loot Drop only; a spawner uses a bag).</summary>
        LootableBody,
        /// <summary>A lootable body for a creature with a Death state, else scattered (Loot Drop only).</summary>
        Automatic
    }

    [Serializable]
    public sealed class InventoryLootSpawnRequest
    {
        public string tableId;
        public Vector3 position;
        public int seed;
    }

    [Serializable]
    public sealed class InventoryWorldSpawnEntry
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Range(0f, 1f)] private float chance = 1f;
        [SerializeField, Min(0)] private int minimumSpawnCount = 1;
        [SerializeField, Min(0)] private int maximumSpawnCount = 1;
        [SerializeField, Min(1)] private int minimumQuantity = 1;
        [SerializeField, Min(1)] private int maximumQuantity = 1;

        public InventoryItemDefinition Item => item;
        public float Chance => Mathf.Clamp01(chance);
        public int MinimumSpawnCount => Mathf.Max(0, minimumSpawnCount);
        public int MaximumSpawnCount => Mathf.Max(MinimumSpawnCount, maximumSpawnCount);
        public int MinimumQuantity => Mathf.Max(1, minimumQuantity);
        public int MaximumQuantity => Mathf.Max(MinimumQuantity, maximumQuantity);

        public InventoryWorldSpawnEntry(InventoryItemDefinition definition, float probability,
            int minCount, int maxCount, int minQuantity, int maxQuantity)
        {
            item = definition;
            chance = Mathf.Clamp01(probability);
            minimumSpawnCount = Mathf.Max(0, minCount);
            maximumSpawnCount = Mathf.Max(minimumSpawnCount, maxCount);
            minimumQuantity = Mathf.Max(1, minQuantity);
            maximumQuantity = Mathf.Max(minimumQuantity, maxQuantity);
        }
    }

    [Serializable]
    internal sealed class InventorySpawnerSaveData
    {
        public bool spawned;
    }

    /// <summary>
    /// Rolls a loot table (or its own item list) and drops the result: scattered on the ground, in a bag, or straight into
    /// the player's inventory. Call <see cref="Spawn()"/> from an event, or tick Spawn On Start. For enemies, use
    /// <see cref="InventoryLootDrop"/> instead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryWorldSpawner : MonoBehaviour, IInventoryWorldState
    {
        [Tooltip("Unique in its scene. Generated automatically; the scene remembers whether this spawner already spawned.")]
        [SerializeField] private string persistentId;
        [SerializeField] private InventoryLootTable lootTable;
        [SerializeField] private InventoryLootDelivery delivery = InventoryLootDelivery.ScatteredWorldDrops;
        [Tooltip("Items to spawn without a loot table. When this list has entries, it is used instead of the loot table.")]
        [SerializeField] private List<InventoryWorldSpawnEntry> itemEntries = new List<InventoryWorldSpawnEntry>();
        [Tooltip("Not needed: loot is dropped by the player's inventory. Kept for older scenes.")]
        [SerializeField] private InventoryWorldDropService dropService;
        [Tooltip("The bag to spawn. Empty: the shipped bag in Loot Settings.")]
        [InventoryShowIf(nameof(delivery), InventoryLootDelivery.SingularLootBag, InventoryLootDelivery.LootableBody, InventoryLootDelivery.Automatic)]
        [SerializeField] private InventoryLootBag lootBagPrefab;
        [Tooltip("The inventory Direct Auto Loot adds to. Empty: the player's.")]
        [InventoryShowIf(nameof(delivery), InventoryLootDelivery.DirectAutoLoot)]
        [SerializeField] private InventoryV3Controller autoLootInventory;
        [SerializeField] private Transform spawnOrigin;
        [InventoryShowIf(nameof(delivery), InventoryLootDelivery.ScatteredWorldDrops)]
        [SerializeField, Min(0f)] private float scatterRadius = 2f;
        [SerializeField] private bool spawnOnStart;
        [Tooltip("Spawn only the first time Spawn is called (remembered in saves). Always true when spawning at scene start.")]
        [InventoryShowIf(nameof(spawnOnStart), InventoryShowWhen.NotSet)]
        [SerializeField] private bool onlyOnce;
        [SerializeField] private int seed;

        public InventoryLootDelivery Delivery => delivery;
        public InventoryLootTable LootTable => lootTable;
        /// <summary>True when the item list is used and the loot table is ignored.</summary>
        public bool ItemListOverridesTable => itemEntries.Count > 0 && lootTable != null;
        public bool HasSpawned => spawnedOnce;

        private bool spawnedOnce;
        private bool OnlyOnce => onlyOnce || spawnOnStart;

        private IEnumerator Start()
        {
            // One frame, so a saved "already spawned" (restored when the scene loads) is known before spawning again.
            yield return null;
            if (spawnOnStart && !spawnedOnce) Spawn();
        }

        private void OnEnable() => InventoryWorldStateRegistry.Register(this);

        private void OnDisable() => InventoryWorldStateRegistry.Unregister(this);

        // ─── Saved with its scene. What it spawned is saved as dropped items, so it never spawns twice. ─────

        public event Action StateChanged;
        public string PersistentId => string.IsNullOrWhiteSpace(persistentId) ? InventoryPersistentIds.FromHierarchy(this) : persistentId;
        public string StateKind => "spawner";
        public Scene StateScene => gameObject.scene;
        public bool IsPersistent => OnlyOnce;

        string IInventoryWorldState.CaptureState() => JsonUtility.ToJson(new InventorySpawnerSaveData { spawned = spawnedOnce });

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            InventorySpawnerSaveData saved;
            try { saved = JsonUtility.FromJson<InventorySpawnerSaveData>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            error = null;
            spawnedOnce |= saved != null && saved.spawned;
            return true;
        }

        public void Spawn()
        {
            Spawn(seed != 0 ? seed : unchecked(Environment.TickCount ^ GetEntityId().GetHashCode()));
        }

        public InventoryOperationResult Spawn(int actualSeed)
        {
            return SpawnAt(actualSeed, spawnOrigin != null ? spawnOrigin.position : transform.position);
        }

        public InventoryOperationResult Spawn(InventoryLootSpawnRequest request)
        {
            if (request == null || lootTable == null || request.tableId != lootTable.TableId)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The loot-table ID is not registered by this spawner.");
            int actualSeed = request.seed != 0 ? request.seed : unchecked(Environment.TickCount ^ GetEntityId().GetHashCode());
            return SpawnAt(actualSeed, request.position);
        }

        public InventoryOperationResult SpawnSerializedRequest(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "A serialized spawn request is required.");
            try { return Spawn(JsonUtility.FromJson<InventoryLootSpawnRequest>(json)); }
            catch (Exception exception)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, exception.Message);
            }
        }

        private InventoryOperationResult SpawnAt(int actualSeed, Vector3 centre)
        {
            if (OnlyOnce && spawnedOnce)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "This spawner only spawns once.");
            spawnedOnce = true;
            StateChanged?.Invoke();
            IReadOnlyList<InventoryLootRoll> rolls = itemEntries.Count > 0
                ? RollGenericEntries(actualSeed)
                : lootTable != null ? lootTable.RollForPlayer(actualSeed) : Array.Empty<InventoryLootRoll>();
            if (rolls.Count == 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The spawner produced no entries.");

            Transform origin = spawnOrigin != null ? spawnOrigin : transform;
            InventoryLootDelivery how = delivery == InventoryLootDelivery.LootableBody || delivery == InventoryLootDelivery.Automatic
                ? InventoryLootDelivery.SingularLootBag
                : delivery;
            return InventoryLootDeliveryService.Deliver(new InventoryLootDeliveryRequest
            {
                Rolls = rolls,
                Delivery = how,
                Origin = centre,
                Rotation = origin.rotation,
                Source = gameObject,
                BagPrefab = lootBagPrefab,
                Inventory = autoLootInventory,
                ScatterRadius = scatterRadius,
                Seed = actualSeed
            }).Result;
        }

        public IReadOnlyList<InventoryLootRoll> RollGenericEntries(int actualSeed)
        {
            var random = new System.Random(actualSeed);
            var rolls = new List<InventoryLootRoll>();
            foreach (InventoryWorldSpawnEntry entry in itemEntries)
            {
                if (entry?.Item == null || random.NextDouble() > entry.Chance) continue;
                int count = random.Next(entry.MinimumSpawnCount, entry.MaximumSpawnCount + 1);
                for (int i = 0; i < count; i++)
                    rolls.Add(new InventoryLootRoll(entry.Item,
                        random.Next(entry.MinimumQuantity, entry.MaximumQuantity + 1)));
            }
            return rolls;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(persistentId) && InventoryPersistentIds.CanAssignInEditor(this))
                persistentId = InventoryPersistentIds.New();
        }

        public string EditorPersistentId => persistentId;
        public void EditorSetPersistentId(string id) => persistentId = id;

        public void EditorConfigure(InventoryLootTable table, InventoryLootDelivery spawnDelivery,
            IEnumerable<InventoryWorldSpawnEntry> entries, InventoryWorldDropService drops,
            InventoryLootBag bagPrefab, InventoryV3Controller targetInventory, Transform origin,
            float radius, bool onStart = false, int deterministicSeed = 0)
        {
            lootTable = table;
            delivery = spawnDelivery;
            itemEntries = entries != null ? new List<InventoryWorldSpawnEntry>(entries) : new List<InventoryWorldSpawnEntry>();
            dropService = drops;
            lootBagPrefab = bagPrefab;
            autoLootInventory = targetInventory;
            spawnOrigin = origin;
            scatterRadius = Mathf.Max(0f, radius);
            spawnOnStart = onStart;
            seed = deterministicSeed;
        }

        public void EditorSetOnlyOnce(bool value) => onlyOnce = value;
#endif
    }
}
