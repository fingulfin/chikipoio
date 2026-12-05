using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryCurrencyCollectedEvent : UnityEvent<InventoryCurrencyDefinition, long> { }

    /// <summary>Coins dropped as loot, as saved with their scene.</summary>
    [Serializable]
    public sealed class InventoryDroppedCurrencySaveData
    {
        public string currencyId;
        public long amount;
        public Vector3 position;
    }

    /// <summary>V3 equivalent of the V2 trigger-based CurrencyInteractable.</summary>
    [DisallowMultipleComponent]
    public sealed class InventoryCurrencyPickup : MonoBehaviour, IInventoryWorldState
    {
        [Tooltip("Unique in its scene. Generated automatically; the scene remembers whether this pickup was collected.")]
        [SerializeField] private string persistentId;
        [Tooltip("The wallet the money goes into. Empty uses the player's wallet.")]
        [SerializeField] private InventoryCurrencyAccount account;
        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField, Min(1)] private long amount = 1;
        [SerializeField] private bool destroyOnCollect;
        [SerializeField] private InventoryFeatureShowcaseController featureShowcase;
        [SerializeField] private InventoryCurrencyCollectedEvent onCollected = new InventoryCurrencyCollectedEvent();

        private bool collected;
        // Coins dropped as loot at runtime: saved as dropped coins, and only the player collects them.
        private bool dropped;

        public const string DroppedKind = "dropped-currency";

        /// <summary>Raised by any pickup once its currency is added, before it hides. HUD effects listen to this.</summary>
        public static event Action<InventoryCurrencyPickup> AnyCollected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AnyCollected = null;

        public InventoryCurrencyDefinition Currency => currency;
        public long Amount => Math.Max(1, amount);
        public bool Collected => collected;

        private InventoryCurrencyAccount Account => account != null ? account : InventoryCurrencyAccount.Player;

        private void OnEnable() => InventoryWorldStateRegistry.Register(this);

        private void OnDisable() => InventoryWorldStateRegistry.Unregister(this);

        private void OnTriggerEnter(Collider other)
        {
            Transform root = other != null ? other.transform.root : null;
            if (root == null || !root.CompareTag("Animal")) return;
            if (dropped)
            {
                // Only the player's body collects dropped coins: not the large trigger volumes a character carries
                // (interaction and sensor spheres), which would collect them from metres away.
                if (other.isTrigger) return;
                // Enemies walking over dropped loot must not pick it up for the player.
                Transform player = InventoryLootRuntime.PlayerTransform;
                if (player != null && player.root != root) return;
            }
            Collect();
        }

        /// <summary>Makes this a coin dropped as loot: it goes to the player's wallet, is saved, and is removed once collected.</summary>
        public void ConfigureDropped(InventoryCurrencyDefinition value, long total)
        {
            currency = value;
            amount = Math.Max(1, total);
            destroyOnCollect = true;
            dropped = true;
            persistentId = "dropcoin-" + InventoryPersistentIds.New();
        }

        public bool IsDropped => dropped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterRespawner() =>
            InventoryWorldStateRegistry.RegisterDroppedKind(DroppedKind, (id, json, catalog, scene) =>
            {
                InventoryDroppedCurrencySaveData saved;
                try { saved = JsonUtility.FromJson<InventoryDroppedCurrencySaveData>(json); }
                catch (Exception) { return false; }
                InventoryCurrencyDefinition definition = saved != null ? InventoryLootCollection.FindCurrency(saved.currencyId) : null;
                if (definition == null || saved.amount <= 0) return false;
                InventoryCurrencyPickup coin = InventoryLootDeliveryService.CreateCoin(definition, saved.amount, saved.position);
                if (coin == null) return false;
                if (scene.IsValid() && scene.isLoaded && coin.gameObject.scene != scene) SceneManager.MoveGameObjectToScene(coin.gameObject, scene);
                coin.persistentId = id;
                return true;
            });

        public bool Collect()
        {
            InventoryCurrencyAccount wallet = Account;
            if (collected || wallet == null || wallet.Ledger == null || currency == null ||
                !wallet.Ledger.Add(currency.CurrencyId, Amount, $"Collected {currency.DisplayName}"))
            {
                return false;
            }

            collected = true;
            StateChanged?.Invoke();
            InventoryFeatureShowcaseController screens = featureShowcase != null ? featureShowcase : dropped ? InventoryLootRuntime.Showcase : null;
            if (screens != null) screens.ReportCurrencyCollected(currency, Amount);
            InventoryWorldEffects.CurrencyCollected(transform.position);
            onCollected.Invoke(currency, Amount);
            AnyCollected?.Invoke(this);
            Hide();
            return true;
        }

        private void Hide()
        {
            if (destroyOnCollect) Destroy(gameObject);
            else gameObject.SetActive(false);
        }

        // ─── Saved with its scene by the persistence coordinator ────────────────────────────────────────────────

        public event Action StateChanged;
        public string PersistentId => string.IsNullOrWhiteSpace(persistentId) ? InventoryPersistentIds.FromHierarchy(this) : persistentId;
        public string StateKind => dropped ? DroppedKind : "pickup";
        public Scene StateScene => gameObject.scene;
        // A dropped coin that was collected is gone: its record is removed rather than kept.
        public bool IsPersistent => !dropped || !collected;

        string IInventoryWorldState.CaptureState() => dropped
            ? JsonUtility.ToJson(new InventoryDroppedCurrencySaveData { currencyId = currency != null ? currency.CurrencyId : null, amount = Amount, position = transform.position })
            : JsonUtility.ToJson(new InventoryPickupSaveData { collected = collected, quantity = collected ? 0 : 1 });

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            if (dropped) { error = null; return true; }
            InventoryPickupSaveData saved;
            try { saved = JsonUtility.FromJson<InventoryPickupSaveData>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            error = null;
            if (saved != null && saved.collected && !collected)
            {
                collected = true;
                Hide();
            }
            return true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(persistentId) && InventoryPersistentIds.CanAssignInEditor(this))
                persistentId = InventoryPersistentIds.New();
        }

        public string EditorPersistentId => persistentId;
        public void EditorSetPersistentId(string id) => persistentId = id;

        public void EditorConfigure(
            InventoryCurrencyAccount playerAccount,
            InventoryCurrencyDefinition currencyDefinition,
            long pickupAmount,
            InventoryFeatureShowcaseController showcase,
            bool destroyAfterCollect)
        {
            account = playerAccount;
            currency = currencyDefinition;
            amount = Math.Max(1, pickupAmount);
            featureShowcase = showcase;
            destroyOnCollect = destroyAfterCollect;
        }
#endif
    }
}
