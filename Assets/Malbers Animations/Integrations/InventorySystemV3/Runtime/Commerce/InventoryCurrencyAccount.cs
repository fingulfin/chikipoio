using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryCurrencySeed
    {
        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField, Min(0)] private long balance;

        public InventoryCurrencySeed(InventoryCurrencyDefinition definition, long amount)
        {
            currency = definition;
            balance = Math.Max(0, amount);
        }

        public InventoryCurrencyDefinition Currency => currency;
        public long Balance => Math.Max(0, balance);
    }

    [Serializable]
    internal sealed class InventoryCurrencyAccountSaveData
    {
        public int schemaVersion = 1;
        public string accountId;
        public List<InventoryVendorCurrencySaveData> balances = new List<InventoryVendorCurrencySaveData>();
    }

    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class InventoryCurrencyAccount : MonoBehaviour, IInventoryWorldState
    {
        [SerializeField] private string accountId = "player";
        [Tooltip("On: the player's wallet, saved with the player and carried to every scene. Off: a wallet that belongs to this scene (for example a shared stash), saved with the scene.")]
        [SerializeField] private bool travelsWithPlayer = true;
        [SerializeField] private List<InventoryCurrencyDefinition> currencies = new List<InventoryCurrencyDefinition>();
        [SerializeField] private List<InventoryCurrencySeed> startingBalances = new List<InventoryCurrencySeed>();
        [SerializeField] private bool useCoordinatedPersistence = true;

        private InventoryCurrencyLedger ledger;
        private string savePath;
        private bool suppressSave;

        public InventoryCurrencyLedger Ledger => ledger;
        public string AccountId => accountId;
        public IReadOnlyList<InventoryCurrencyDefinition> Currencies => currencies;
        public bool TravelsWithPlayer => travelsWithPlayer;

        private static readonly List<InventoryCurrencyAccount> active = new List<InventoryCurrencyAccount>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        /// <summary>Every enabled wallet.</summary>
        public static IReadOnlyList<InventoryCurrencyAccount> All => active;

        /// <summary>The enabled player wallet (the first that travels with the player), for pickups in other scenes.</summary>
        public static InventoryCurrencyAccount Player
        {
            get
            {
                foreach (InventoryCurrencyAccount account in active)
                    if (account != null && account.travelsWithPlayer) return account;
                return null;
            }
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            InventoryWorldStateRegistry.Register(this);
        }

        private void OnDisable()
        {
            InventoryWorldStateRegistry.Unregister(this);
            active.Remove(this);
        }

        // A scene wallet is saved with its scene; the player's wallet is saved with the player.
        public event Action StateChanged;
        public string PersistentId => accountId;
        public string StateKind => "account";
        public UnityEngine.SceneManagement.Scene StateScene => gameObject.scene;
        public bool IsPersistent => !travelsWithPlayer && useCoordinatedPersistence && ledger != null;

        string IInventoryWorldState.CaptureState()
        {
            var saved = new InventoryAccountSnapshot { accountId = accountId };
            foreach (KeyValuePair<string, long> pair in ledger.CaptureBalances())
                saved.balances.Add(new InventoryNamedBalanceSaveData { id = pair.Key, amount = pair.Value });
            saved.balances.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return JsonUtility.ToJson(saved);
        }

        bool IInventoryWorldState.TryRestoreState(string json, InventoryItemCatalog catalog, out string error)
        {
            InventoryAccountSnapshot saved;
            try { saved = JsonUtility.FromJson<InventoryAccountSnapshot>(json); }
            catch (Exception exception) { error = exception.Message; return false; }
            var balances = new List<KeyValuePair<string, long>>();
            if (saved?.balances != null)
                foreach (InventoryNamedBalanceSaveData balance in saved.balances)
                    if (balance != null) balances.Add(new KeyValuePair<string, long>(balance.id, balance.amount));
            if (!CanRestoreBalances(balances) || !RestoreBalances(balances)) { error = $"Wallet '{accountId}' state is invalid."; return false; }
            error = null;
            return true;
        }

        private void Awake()
        {
            ledger = new InventoryCurrencyLedger(currencies);
            savePath = Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", $"currency-{accountId}.json");
            ledger.Changed += Save;
            if (useCoordinatedPersistence || !Load())
            {
                foreach (InventoryCurrencySeed seed in startingBalances)
                    if (seed?.Currency != null && seed.Balance > 0)
                        ledger.Add(seed.Currency.CurrencyId, seed.Balance, "Starting balance");
            }
        }

        private void OnDestroy()
        {
            if (ledger != null) ledger.Changed -= Save;
        }

        public void Save()
        {
            StateChanged?.Invoke();
            if (useCoordinatedPersistence || suppressSave || ledger == null) return;
            var data = new InventoryCurrencyAccountSaveData { accountId = accountId };
            foreach (KeyValuePair<string, long> pair in ledger.CaptureBalances())
                data.balances.Add(new InventoryVendorCurrencySaveData { currencyId = pair.Key, balance = pair.Value });
            AtomicJsonFile.WriteAllText(savePath, JsonUtility.ToJson(data, true));
        }

        public bool Load()
        {
            if (useCoordinatedPersistence) return false;
            if (ledger == null || string.IsNullOrEmpty(savePath) || !File.Exists(savePath)) return false;
            try
            {
                InventoryCurrencyAccountSaveData data = JsonUtility.FromJson<InventoryCurrencyAccountSaveData>(File.ReadAllText(savePath));
                if (data == null || data.schemaVersion != 1 || data.accountId != accountId) return false;
                var balances = new List<KeyValuePair<string, long>>();
                if (data.balances != null)
                    foreach (InventoryVendorCurrencySaveData balance in data.balances)
                        if (balance != null) balances.Add(new KeyValuePair<string, long>(balance.currencyId, balance.balance));
                suppressSave = true;
                bool valid = ledger.RestoreBalances(balances);
                suppressSave = false;
                return valid;
            }
            catch (Exception exception)
            {
                suppressSave = false;
                Debug.LogWarning($"[Inventory V3] Could not load currency account '{accountId}': {exception.Message}", this);
                return false;
            }
        }

        public IReadOnlyDictionary<string, long> CaptureBalances() => ledger?.CaptureBalances();

        public bool RestoreBalances(IEnumerable<KeyValuePair<string, long>> balances)
        {
            if (ledger == null) return false;
            suppressSave = true;
            bool result = ledger.RestoreBalances(balances);
            suppressSave = false;
            return result;
        }

        public bool CanRestoreBalances(IEnumerable<KeyValuePair<string, long>> balances)
        {
            return ledger != null && ledger.CanRestoreBalances(balances);
        }

#if UNITY_EDITOR
        public void EditorSetTravelsWithPlayer(bool value) => travelsWithPlayer = value;

        public void EditorConfigure(
            string stableAccountId,
            IEnumerable<InventoryCurrencyDefinition> definitions,
            IEnumerable<InventoryCurrencySeed> seeds)
        {
            accountId = stableAccountId;
            currencies = definitions != null
                ? new List<InventoryCurrencyDefinition>(definitions)
                : new List<InventoryCurrencyDefinition>();
            startingBalances = seeds != null
                ? new List<InventoryCurrencySeed>(seeds)
                : new List<InventoryCurrencySeed>();
        }
#endif
    }
}
