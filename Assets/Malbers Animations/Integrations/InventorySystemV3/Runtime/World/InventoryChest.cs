using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryChest : MonoBehaviour, IInventoryWorldState
    {
        [Tooltip("Unique in its scene. Generated automatically; saved chest contents are found again by it.")]
        [SerializeField] private string chestId;
        [SerializeField, Min(1)] private int capacity = 20;
        [SerializeField] private InventoryItemCatalog catalog;
        [SerializeField] private InventoryChestCoordinator coordinator;
        [Tooltip("Optional. The chest opens only while the player carries this item, and its prompt names it.")]
        [SerializeField] private InventoryItemDefinition requiredKey;
        [InventoryShowIf(nameof(useCoordinatedPersistence), InventoryShowWhen.NotSet)]
        [SerializeField] private bool loadOnAwake = true;
        [SerializeField] private bool useCoordinatedPersistence = true;
        [SerializeField] private List<InventorySeedEntry> startingItems = new List<InventorySeedEntry>();
        [SerializeField] private UnityEvent onOpened = new UnityEvent();
        [SerializeField] private UnityEvent onClosed = new UnityEvent();

        private InventoryContainer container;
        private InventorySaveService persistence;

        public string ChestId => chestId;
        public InventoryContainer Container => container;
        public InventoryItemDefinition RequiredKey => requiredKey;

        /// <summary>True when this chest needs a key that <paramref name="player"/> does not carry.</summary>
        public bool IsLocked(InventoryContainer player) =>
            requiredKey != null && (player == null || player.GetTotalQuantity(requiredKey.ItemId) <= 0);

        /// <summary>Sets or clears the key. Use in setup code; saves do not store it.</summary>
        public void SetRequiredKey(InventoryItemDefinition key) => requiredKey = key;

        private void Awake()
        {
            container = new InventoryContainer(capacity);
            persistence = new InventorySaveService(
                Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", $"chest-{string.Join("_", PersistentId.Split(Path.GetInvalidFileNameChars()))}.json"),
                PersistentId);
            container.Changed += HandleChanged;
            bool loaded = !useCoordinatedPersistence && loadOnAwake && catalog != null && persistence.Load(container, catalog).Succeeded;
            if (!loaded)
            {
                foreach (InventorySeedEntry seed in startingItems)
                    if (seed?.Item != null) container.Add(seed.Item, seed.Quantity);
            }
        }

        private void OnEnable()
        {
            InventoryChestRegistry.Register(this);
            InventoryWorldStateRegistry.Register(this);
        }

        private void OnDisable()
        {
            InventoryWorldStateRegistry.Unregister(this);
            InventoryChestRegistry.Unregister(this);
        }

        private void OnDestroy()
        {
            if (container != null) container.Changed -= HandleChanged;
        }

        public void Open()
        {
            InventoryContainer player = coordinator != null && coordinator.PlayerInventory != null ? coordinator.PlayerInventory.Container : null;
            if (IsLocked(player))
            {
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                    InventoryLocalization.Get("inventory-v3.chest.locked", "Locked"),
                    InventoryLocalization.Format("inventory-v3.chest.needs", "Needs {0}", requiredKey.DisplayName));
                return;
            }
            coordinator?.Open(this);
            onOpened.Invoke();
        }

        public void Close()
        {
            coordinator?.Close(this);
            onClosed.Invoke();
        }

        public InventoryOperationResult Deposit(InventoryContainer playerInventory, int playerSlot, int quantity = 0)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestDeposit);
            return InventoryTransferService.Transfer(playerInventory, container, playerSlot, quantity);
        }

        public InventoryOperationResult Withdraw(InventoryContainer playerInventory, int chestSlot, int quantity = 0)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.ChestWithdraw);
            return InventoryTransferService.Transfer(container, playerInventory, chestSlot, quantity);
        }

        public bool Save()
        {
            if (useCoordinatedPersistence) return true;
            return persistence != null && persistence.Save(container).Succeeded;
        }

        private void HandleChanged()
        {
            Save();
            StateChanged?.Invoke();
        }

        // Saved with its scene by the persistence coordinator.
        public event Action StateChanged;
        public string PersistentId => string.IsNullOrWhiteSpace(chestId) ? InventoryPersistentIds.FromHierarchy(this) : chestId;
        public string StateKind => "chest";
        public Scene StateScene => gameObject.scene;
        public bool IsPersistent => useCoordinatedPersistence && container != null;
        string IInventoryWorldState.CaptureState() => JsonUtility.ToJson(CaptureState());

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog itemCatalog, out string error)
        {
            InventorySaveData data;
            try { data = JsonUtility.FromJson<InventorySaveData>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            InventoryPersistenceResult probe = InventorySaveService.TryApplyJson(json, new InventoryContainer(container.Capacity), itemCatalog ?? catalog);
            if (!probe.Succeeded) { error = probe.Message; return false; }
            InventoryPersistenceResult result = RestoreState(data, itemCatalog);
            error = result.Succeeded ? null : result.Message;
            return result.Succeeded;
        }

        public InventorySaveData CaptureState() => InventorySaveService.CreateData(container, PersistentId);

        public InventoryPersistenceResult RestoreState(InventorySaveData data) => RestoreState(data, null);

        public InventoryPersistenceResult RestoreState(InventorySaveData data, InventoryItemCatalog itemCatalog)
        {
            return data == null
                ? new InventoryPersistenceResult(false, $"Chest '{PersistentId}' state is missing.")
                : InventorySaveService.TryApplyJson(JsonUtility.ToJson(data), container, itemCatalog ?? catalog);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            if (InventoryPersistentIds.CanAssignInEditor(this)) chestId = InventoryPersistentIds.New();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(chestId) && InventoryPersistentIds.CanAssignInEditor(this)) chestId = InventoryPersistentIds.New();
        }

        public void EditorSetPersistentId(string id) => chestId = id;

        public void EditorConfigure(
            string stableId,
            int slotCapacity,
            InventoryItemCatalog itemCatalog,
            InventoryChestCoordinator chestCoordinator,
            IEnumerable<InventorySeedEntry> seeds = null)
        {
            chestId = stableId;
            capacity = Mathf.Max(1, slotCapacity);
            catalog = itemCatalog;
            coordinator = chestCoordinator;
            startingItems = seeds != null ? new List<InventorySeedEntry>(seeds) : new List<InventorySeedEntry>();
        }
#endif
    }
}
