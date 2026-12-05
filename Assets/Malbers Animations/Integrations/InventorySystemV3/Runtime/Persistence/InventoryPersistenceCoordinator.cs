using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventorySaveProtection
    {
        None,
        AuthenticatedPassphrase
    }

    public interface IInventorySaveKeyProvider
    {
        bool TryGetPassphrase(out string passphrase);
    }

    [Serializable]
    public sealed class InventoryNamedBalanceSaveData
    {
        public string id;
        public long amount;
    }

    [Serializable]
    public sealed class InventoryAccountSnapshot
    {
        public string accountId;
        public List<InventoryNamedBalanceSaveData> balances = new List<InventoryNamedBalanceSaveData>();
    }

    [Serializable]
    public sealed class InventoryVendorSnapshot
    {
        public string vendorId;
        public int[] stock;
        /// <summary>Which entry each stock value belongs to (see InventoryVendorStock.EntryKeys). Older saves have none.</summary>
        public string[] stockKeys;
        public List<InventoryNamedBalanceSaveData> balances = new List<InventoryNamedBalanceSaveData>();
        /// <summary>Recent sales the player can buy back. Optional: saves without it load with none.</summary>
        public List<InventoryBuybackSaveData> buyback = new List<InventoryBuybackSaveData>();
        /// <summary>When each entry last restocked, on the vendor's restock clock. Optional: without it timers restart on load.</summary>
        public double[] restockTimes;
        /// <summary>The vendor's play-time clock.</summary>
        public double playSeconds;
        /// <summary>Vendor add-on state (for example a reputation counter). Optional.</summary>
        public List<InventoryVendorExtensionSaveData> extensions = new List<InventoryVendorExtensionSaveData>();
    }

    [Serializable]
    public sealed class InventoryLootBagSnapshot
    {
        public string persistentId;
        public List<InventoryLootSaveData> entries = new List<InventoryLootSaveData>();
    }

    /// <summary>
    /// The player's state plus the world state of the scenes that are loaded right now, in one flat object. It is what
    /// <see cref="InventoryPersistenceCoordinator.PreviewSnapshot"/> returns and what the V2 importer fills in. Saves
    /// before schema 3 used it as the whole file.
    /// </summary>
    [Serializable]
    public sealed class InventoryWorldSnapshot
    {
        public int schemaVersion = InventoryPersistenceCoordinator.CurrentSchemaVersion;
        public string transactionId;
        public string commitMarker;
        public long utcTicks;
        public InventorySaveData player;
        public InventoryLoadoutSaveData loadout;
        public InventoryFeatureSaveData features;
        public List<string> learnedRecipeIds = new List<string>();
        public List<InventorySaveData> chests = new List<InventorySaveData>();
        public List<InventoryAccountSnapshot> accounts = new List<InventoryAccountSnapshot>();
        public List<InventoryVendorSnapshot> vendors = new List<InventoryVendorSnapshot>();
        public List<InventoryLootBagSnapshot> lootBags = new List<InventoryLootBagSnapshot>();
        public List<string> acquiredItemIds = new List<string>();
        public string inputBindingOverrides;
        /// <summary>Pinned and seen recipes. Added in schema 2; schema 1 saves load with an empty section.</summary>
        public InventoryWorkbenchSaveData workbench = new InventoryWorkbenchSaveData();
        /// <summary>The player's timed status effects. Optional: saves without it load with no effects.</summary>
        public List<InventoryStatusEffectSaveData> statusEffects = new List<InventoryStatusEffectSaveData>();
    }

    /// <summary>
    /// Saves and loads a playable Inventory V3 scene. The player's state (bag, equipment, hotbar, wallet, recipes,
    /// crafting queues, status effects) travels with the player to every scene. Each scene's objects (chests, shops,
    /// loot, pickups, spawners, dropped items) are saved in that scene's own section and restored whenever the scene is
    /// loaded again, including scenes loaded additively. Everything is one atomic file per save slot
    /// (<see cref="InventoryV3Saves"/>). A scene object that is not in the loaded scenes never blocks a load; its record
    /// is kept for when it comes back. Changes are saved shortly after they happen and always when a scene unloads, the
    /// canvas is disabled, the application pauses or quits.
    /// </summary>
    [DefaultExecutionOrder(650)]
    [DisallowMultipleComponent]
    public sealed class InventoryPersistenceCoordinator : MonoBehaviour
    {
        /// <summary>Schema of <see cref="InventoryWorldSnapshot"/>. The file itself uses <see cref="InventorySaveDocument.CurrentSchemaVersion"/>.</summary>
        public const int CurrentSchemaVersion = 2;
        public const int MinimumSupportedSchemaVersion = 1;
        /// <summary>Dropped items kept per scene; the oldest are removed first (RP-D5).</summary>
        public const int MaxDroppedItemsPerScene = 64;

        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryFeatureShowcaseController features;
        [SerializeField] private InventoryNotificationPresenter notifications;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryRecipeCatalog recipeCatalog;
        [Tooltip("Workbench whose station queues are saved. Empty uses the one on this object.")]
        [SerializeField] private InventoryWorkbench workbench;
        [Tooltip("The player's status receiver, whose timed effects are saved. Empty finds the receiver marked as the player.")]
        [SerializeField] private InventoryStatusReceiver statusReceiver;
        [Tooltip("The save file's name inside each save slot. See InventoryV3Saves for slots.")]
        [SerializeField] private string saveFileName = InventoryV3Saves.DefaultFileName;
        [SerializeField] private bool loadOnStart = true;
        [SerializeField] private bool autoSave = true;
        [InventoryShowIf(nameof(autoSave))]
        [SerializeField, Min(0.05f)] private float autoSaveDelay = 0.35f;
        [SerializeField] private InventorySaveProtection protection;
        [InventoryShowIf(nameof(protection), InventorySaveProtection.AuthenticatedPassphrase)]
        [SerializeField, Tooltip("Optional runtime component implementing IInventorySaveKeyProvider.")]
        private MonoBehaviour keyProvider;

        private bool dirty;
        private bool restoring;
        private float saveAt;
        private bool loaded;
        private double playSeconds;
        private InventorySaveDocument document;
        private readonly HashSet<IInventoryWorldState> restored = new HashSet<IInventoryWorldState>();
        private readonly List<IInventoryWorldState> pending = new List<IInventoryWorldState>();
        private readonly HashSet<SceneHandle> enteredScenes = new HashSet<SceneHandle>();
        private InventoryStatusReceiver attachedStatus;
        private string savePath;
        // The player's wallets, remembered so they are still saved if they disable before this does (scene unload).
        private readonly List<InventoryCurrencyAccount> playerAccounts = new List<InventoryCurrencyAccount>();

        /// <summary>
        /// The file this coordinator saves to: the slot that was active when it started or last loaded. Changing the
        /// active slot takes effect at the next Load (or the next scene), so the game in progress is never written into
        /// another slot.
        /// </summary>
        public string SavePath => savePath ??= InventoryV3Saves.PathFor(InventoryV3Saves.ActiveSlot, saveFileName);
        public bool SaveExists => File.Exists(SavePath);
        public InventoryPersistenceResult LastResult { get; private set; }
        /// <summary>The snapshot last written or loaded (player and loaded scenes), or null before the first save or load.</summary>
        public InventoryWorldSnapshot LastSnapshot { get; private set; }
        public string SaveFileName => saveFileName;
        public InventorySaveProtection Protection => protection;
        /// <summary>True when a key provider is assigned, so authenticated encryption can be turned on.</summary>
        public bool CanEncrypt => keyProvider is IInventorySaveKeyProvider;
        /// <summary>True once the player's state is in place (loaded, or started fresh).</summary>
        public bool IsReady => loaded;
        /// <summary>Total play time in this save, across every scene.</summary>
        public double PlaySeconds => playSeconds;
        /// <summary>The slot document as it stands in memory, including scenes that are not loaded.</summary>
        public InventorySaveDocument Document => document;

        /// <summary>Raised after a save is written.</summary>
        public event Action<InventoryPersistenceResult> Saved;
        /// <summary>Raised after the player's state is loaded or started fresh.</summary>
        public event Action PlayerRestored;
        /// <summary>Raised after a scene's objects get their saved state.</summary>
        public event Action<Scene> SceneStateRestored;
        /// <summary>Raised just before a save is written, for systems that want to save alongside it.</summary>
        public event Action BeforeSave;

        /// <summary>Turns encryption on or off for later saves and loads. Encryption needs a key provider.</summary>
        public bool SetProtection(InventorySaveProtection value)
        {
            if (value == InventorySaveProtection.AuthenticatedPassphrase && !CanEncrypt) return false;
            protection = value;
            return true;
        }

        /// <summary>The snapshot a save would write now for the player and the loaded scenes; null when the player is not ready.</summary>
        public InventoryWorldSnapshot PreviewSnapshot()
        {
            try { return CaptureSnapshot(); }
            catch (Exception) { return null; }
        }

        // ─── Lifecycle ──────────────────────────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            savePath = InventoryV3Saves.PathFor(InventoryV3Saves.ActiveSlot, saveFileName);
            if (inventory == null) inventory = GetComponent<InventoryV3Controller>();
            if (loadout == null) loadout = GetComponent<InventoryLoadoutController>();
            if (features == null) features = GetComponent<InventoryFeatureShowcaseController>();
            if (notifications == null) notifications = GetComponent<InventoryNotificationPresenter>();
            if (input == null) input = GetComponent<InventoryInputRouter>();
            if (workbench == null) workbench = GetComponent<InventoryWorkbench>();
        }

        private void OnEnable()
        {
            InventoryWorldStateRegistry.Registered += HandleRegistered;
            InventoryWorldStateRegistry.Unregistering += HandleUnregistering;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void Start()
        {
            if (loadOnStart && SaveExists) Load();
            else StartFresh();
            AttachChangeSignals();
            if (!SaveExists && autoSave) MarkDirty();
        }

        private void Update()
        {
            if (!loaded) return;
            playSeconds += Time.deltaTime;
            if (pending.Count > 0) RestorePending();
            if (autoSave && dirty && !restoring && Time.unscaledTime >= saveAt) Save();
        }

        private void OnDisable()
        {
            // A scene change, the canvas being turned off, or quitting: save now so nothing done since the last
            // autosave is lost. Objects that went away earlier were captured as they went.
            Flush();
            InventoryWorldStateRegistry.Registered -= HandleRegistered;
            InventoryWorldStateRegistry.Unregistering -= HandleUnregistering;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Flush();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Flush();
        }

        private void OnApplicationQuit() => Flush();

        private void OnDestroy()
        {
            DetachChangeSignals();
            foreach (IInventoryWorldState state in restored) if (state != null) state.StateChanged -= MarkDirty;
            restored.Clear();
        }

        /// <summary>Saves now if anything changed since the last save.</summary>
        public InventoryPersistenceResult Flush()
        {
            if (!loaded || !dirty || restoring) return LastResult;
            return Save();
        }

        public void MarkDirty()
        {
            if (restoring) return;
            dirty = true;
            saveAt = Time.unscaledTime + autoSaveDelay;
        }

        // ─── Save ───────────────────────────────────────────────────────────────────────────────────────────────

        public InventoryPersistenceResult Save()
        {
            if (!loaded)
                return LastResult = new InventoryPersistenceResult(false, "The save is not loaded yet, so saving now could overwrite it.");
            if (!TryResolvePassphrase(out string passphrase, out InventoryPersistenceResult keyFailure))
                return LastResult = keyFailure;
            try
            {
                BeforeSave?.Invoke();
                InventorySaveDocument toWrite = CaptureDocument();
                string json = JsonUtility.ToJson(toWrite, true);
                string path = SavePath;
                if (protection == InventorySaveProtection.AuthenticatedPassphrase)
                    InventoryEncryptedJsonFile.WriteAllText(path, json, passphrase);
                else
                    AtomicJsonFile.WriteAllText(path, json);
                LastSnapshot = CaptureSnapshot();
                dirty = false;
                LastResult = new InventoryPersistenceResult(true, path);
                Saved?.Invoke(LastResult);
                return LastResult;
            }
            catch (Exception exception)
            {
                return LastResult = new InventoryPersistenceResult(false, $"World save failed: {exception.Message}");
            }
        }

        private InventorySaveDocument CaptureDocument()
        {
            document ??= NewDocument();
            string transaction = Guid.NewGuid().ToString("N");
            document.schemaVersion = InventorySaveDocument.CurrentSchemaVersion;
            document.transactionId = transaction;
            document.commitMarker = transaction;
            document.utcTicks = DateTime.UtcNow.Ticks;
            document.playSeconds = playSeconds;
            document.player = CapturePlayer();

            var touched = new HashSet<InventorySceneSaveData>();
            foreach (IInventoryWorldState state in InventoryWorldStateRegistry.All.ToArray())
                if (state is UnityEngine.Object unity && unity != null && restored.Contains(state)) Capture(state, touched);
            foreach (InventorySceneSaveData section in touched) TrimDroppedItems(section);
            return document;
        }

        /// <summary>Writes one scene object's state into its scene's section (or removes it when it is gone).</summary>
        private void Capture(IInventoryWorldState state, HashSet<InventorySceneSaveData> touched = null)
        {
            Scene scene = state.StateScene;
            InventorySceneSaveData section = document.Scene(InventorySceneKeys.KeyFor(scene), true);
            section.sceneName = scene.name;
            section.playSecondsAtSave = playSeconds;
            touched?.Add(section);
            string id = state.PersistentId;
            if (string.IsNullOrWhiteSpace(id)) return;
            if (!state.IsPersistent)
            {
                section.records.RemoveAll(record => record != null && record.Matches(state.StateKind, id));
                return;
            }
            try { section.Put(state.StateKind, id, state.CaptureState()); }
            catch (Exception exception) { Debug.LogWarning($"[Inventory V3] Could not save '{id}': {exception.Message}"); }
        }

        private static void TrimDroppedItems(InventorySceneSaveData section)
        {
            List<InventoryWorldRecord> dropped = section.records.Where(record => record != null && record.kind == InventoryWorldItem.DroppedKind).ToList();
            if (dropped.Count <= MaxDroppedItemsPerScene) return;
            foreach (InventoryWorldRecord record in dropped.OrderBy(DroppedOrder).Take(dropped.Count - MaxDroppedItemsPerScene))
                section.records.Remove(record);
        }

        private static long DroppedOrder(InventoryWorldRecord record)
        {
            try { return JsonUtility.FromJson<InventoryDroppedItemSaveData>(record.json)?.droppedOrder ?? 0; }
            catch (Exception) { return 0; }
        }

        /// <summary>The player's own state. World lists stay empty: world objects live in their scenes' sections.</summary>
        private InventoryWorldSnapshot CapturePlayer()
        {
            if (inventory?.Container == null || loadout?.Equipment == null || loadout.Hotbar == null)
                throw new InvalidOperationException("Player inventory and loadout must be initialized before saving.");
            string transaction = Guid.NewGuid().ToString("N");
            var snapshot = new InventoryWorldSnapshot
            {
                schemaVersion = CurrentSchemaVersion,
                transactionId = transaction,
                commitMarker = transaction,
                utcTicks = DateTime.UtcNow.Ticks,
                player = InventorySaveService.CreateData(inventory.Container, "player"),
                loadout = InventoryLoadoutSaveService.CreateData(loadout.Equipment, loadout.Hotbar, loadout.Ammo?.Capture()),
                inputBindingOverrides = string.Empty
            };

            if (features?.RecipeBook != null)
            {
                snapshot.learnedRecipeIds.AddRange(features.RecipeBook.Capture().OrderBy(value => value, StringComparer.Ordinal));
                snapshot.workbench = InventoryWorkbenchSaveService.Capture(features.RecipeBook, workbench);
            }

            foreach (InventoryCurrencyAccount account in PlayerAccounts())
                snapshot.accounts.Add(new InventoryAccountSnapshot { accountId = account.AccountId, balances = ToBalances(account.CaptureBalances()) });
            if (notifications != null) snapshot.acquiredItemIds.AddRange(notifications.CaptureAcquiredItemIds().OrderBy(value => value, StringComparer.Ordinal));
            InventoryStatusReceiver status = PlayerStatus();
            if (status != null) snapshot.statusEffects.AddRange(status.Capture());
            SortSnapshot(snapshot);
            return snapshot;
        }

        /// <summary>The player plus the loaded scenes' chests, wallets, vendors and loot bags, as one flat snapshot.</summary>
        private InventoryWorldSnapshot CaptureSnapshot()
        {
            InventoryWorldSnapshot snapshot = CapturePlayer();
            snapshot.accounts.Clear();
            foreach (InventoryCurrencyAccount account in InventoryCurrencyAccount.All)
                if (account != null && account.Ledger != null)
                    snapshot.accounts.Add(new InventoryAccountSnapshot { accountId = account.AccountId, balances = ToBalances(account.CaptureBalances()) });
            foreach (IInventoryWorldState state in InventoryWorldStateRegistry.All)
            {
                if (!(state is UnityEngine.Object unity) || unity == null || !state.IsPersistent) continue;
                switch (state)
                {
                    case InventoryChest chest: snapshot.chests.Add(chest.CaptureState()); break;
                    case InventoryVendor vendor: snapshot.vendors.Add(vendor.CaptureSnapshot()); break;
                    case InventoryLootBag bag:
                        var saved = new InventoryLootBagSnapshot { persistentId = bag.PersistentId };
                        foreach (InventoryLootSnapshot loot in bag.CaptureState()) saved.entries.Add(InventoryLootSaveConversion.ToSave(loot));
                        snapshot.lootBags.Add(saved);
                        break;
                }
            }
            SortSnapshot(snapshot);
            return snapshot;
        }

        // ─── Load ───────────────────────────────────────────────────────────────────────────────────────────────

        public InventoryPersistenceResult Load()
        {
            // Switching slot: finish the game in progress in its own slot first. Loading the same slot again goes back
            // to its last save, so unsaved changes are dropped.
            string activePath = InventoryV3Saves.PathFor(InventoryV3Saves.ActiveSlot, saveFileName);
            if (loaded && dirty && activePath != savePath) Flush();
            savePath = activePath;
            if (!SaveExists) return LastResult = new InventoryPersistenceResult(false, "No coordinated V3 save exists.");
            if (!TryResolvePassphrase(out string passphrase, out InventoryPersistenceResult keyFailure))
                return LastResult = keyFailure;

            InventorySaveDocument loadedDocument = ReadDocument(SavePath, passphrase, out string readError);
            if (loadedDocument == null)
            {
                // Neither the file nor its backup can be read. Keep both for inspection and start this slot afresh.
                AtomicJsonFile.Quarantine(SavePath);
                AtomicJsonFile.Quarantine(SavePath + ".bak");
                Debug.LogWarning($"[Inventory V3] The save could not be read ({readError}). It was kept as a .corrupt file and the game starts fresh.");
                StartFresh();
                return LastResult = new InventoryPersistenceResult(false, $"World load failed without changing runtime state: {readError}");
            }

            try
            {
                InventoryPersistenceResult applied = ValidateAndApply(loadedDocument.player);
                if (!applied.Succeeded)
                {
                    // The player's section doesn't fit this build (for example an item was removed). Keep a copy of the
                    // file, start the player fresh, but keep every scene's saved state.
                    string copy = SavePath + ".rejected-" + DateTime.UtcNow.Ticks;
                    File.Copy(SavePath, copy, true);
                    Debug.LogWarning($"[Inventory V3] The saved player state was rejected ({applied.Message}). A copy was kept at {copy}.");
                    loadedDocument.player = null;
                }

                document = loadedDocument;
                playSeconds = Math.Max(0d, document.playSeconds);
                loaded = true;
                dirty = false;
                LoadSettings(applied.Succeeded ? loadedDocument.player?.inputBindingOverrides : null);
                PlayerRestored?.Invoke();
                RestoreAll();
                LastSnapshot = CaptureSnapshot();
                return LastResult = applied;
            }
            catch (Exception exception)
            {
                restoring = false;
                return LastResult = new InventoryPersistenceResult(false, $"World load failed without changing runtime state: {exception.Message}");
            }
        }

        /// <summary>Reads a save slot file (any schema), falling back to its backup. Null when neither can be read.</summary>
        private InventorySaveDocument ReadDocument(string path, string passphrase, out string error)
        {
            error = null;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    string json = protection == InventorySaveProtection.AuthenticatedPassphrase
                        ? InventoryEncryptedJsonFile.ReadAllText(candidate, passphrase)
                        : File.ReadAllText(candidate);
                    InventorySaveDocument parsed = ParseDocument(json);
                    if (parsed != null)
                    {
                        if (candidate != path) Debug.LogWarning("[Inventory V3] The save was unreadable, so its last good backup was loaded.");
                        return parsed;
                    }
                    error = "The save is incomplete or uses an unsupported schema.";
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                }
            }
            return null;
        }

        /// <summary>A save document from JSON. Saves before schema 3 (one flat snapshot) are upgraded in memory.</summary>
        public static InventorySaveDocument ParseDocument(string json)
        {
            InventorySaveDocument parsed = JsonUtility.FromJson<InventorySaveDocument>(json);
            if (parsed != null && parsed.schemaVersion >= InventorySaveDocument.CurrentSchemaVersion)
            {
                if (parsed.schemaVersion > InventorySaveDocument.CurrentSchemaVersion || string.IsNullOrWhiteSpace(parsed.transactionId) ||
                    parsed.commitMarker != parsed.transactionId || parsed.player == null)
                    return null;
                parsed.scenes ??= new List<InventorySceneSaveData>();
                return parsed;
            }

            InventoryWorldSnapshot legacy = JsonUtility.FromJson<InventoryWorldSnapshot>(json);
            if (legacy == null || legacy.schemaVersion < MinimumSupportedSchemaVersion || legacy.schemaVersion > CurrentSchemaVersion ||
                string.IsNullOrWhiteSpace(legacy.transactionId) || legacy.commitMarker != legacy.transactionId || legacy.player == null)
                return null;
            return UpgradeLegacy(legacy);
        }

        /// <summary>
        /// Schema 1 and 2 saved one flat snapshot. Its player state becomes the player section; its chests, vendors and
        /// loot bags go into a "legacy" section that the first scene holding all of them adopts.
        /// </summary>
        public static InventorySaveDocument UpgradeLegacy(InventoryWorldSnapshot legacy)
        {
            var legacyScene = new InventorySceneSaveData { sceneKey = InventorySaveDocument.LegacySceneKey, sceneName = "Saved before scene sections" };
            foreach (InventorySaveData chest in legacy.chests ?? new List<InventorySaveData>())
                if (chest != null) legacyScene.Put("chest", chest.containerId, JsonUtility.ToJson(chest));
            foreach (InventoryVendorSnapshot vendor in legacy.vendors ?? new List<InventoryVendorSnapshot>())
                if (vendor != null) legacyScene.Put("vendor", vendor.vendorId, JsonUtility.ToJson(vendor));
            foreach (InventoryLootBagSnapshot bag in legacy.lootBags ?? new List<InventoryLootBagSnapshot>())
                if (bag != null) legacyScene.Put("loot-bag", bag.persistentId, JsonUtility.ToJson(bag));
            legacy.chests = new List<InventorySaveData>();
            legacy.vendors = new List<InventoryVendorSnapshot>();
            legacy.lootBags = new List<InventoryLootBagSnapshot>();
            var upgraded = new InventorySaveDocument
            {
                transactionId = legacy.transactionId,
                commitMarker = legacy.transactionId,
                utcTicks = legacy.utcTicks,
                player = legacy
            };
            if (legacyScene.records.Count > 0) upgraded.scenes.Add(legacyScene);
            return upgraded;
        }

        private void StartFresh()
        {
            document = NewDocument();
            playSeconds = 0d;
            loaded = true;
            LoadSettings(null);
            PlayerRestored?.Invoke();
            RestoreAll();
        }

        private static InventorySaveDocument NewDocument() => new InventorySaveDocument();

        public InventoryPersistenceResult DeleteSave()
        {
            try
            {
                foreach (string file in new[] { SavePath, SavePath + ".bak", SavePath + ".tmp" })
                    if (File.Exists(file)) File.Delete(file);
                document = NewDocument();
                dirty = false;
                return LastResult = new InventoryPersistenceResult(true, "Coordinated save deleted.");
            }
            catch (Exception exception)
            {
                return LastResult = new InventoryPersistenceResult(false, $"Could not delete save: {exception.Message}");
            }
        }

        public InventoryPersistenceResult ResetAndSave()
        {
            restoring = true;
            inventory?.ResetToSeed();
            loadout?.ResetToDefaults();
            features?.ResetAllToDemo();
            restoring = false;
            return Save();
        }

        /// <summary>
        /// Validates and applies a snapshot built outside the save file (for example by the Inventory V2 save importer),
        /// then saves it. Nothing changes if it does not validate or apply. Build it from <see cref="PreviewSnapshot"/>
        /// so it matches this scene. World objects it names that are not loaded are skipped.
        /// </summary>
        public InventoryPersistenceResult ApplyImportedSnapshot(InventoryWorldSnapshot snapshot)
        {
            try
            {
                InventoryPersistenceResult applied = ValidateAndApply(snapshot);
                if (!applied.Succeeded) return LastResult = applied;
                loaded = true;
                document ??= NewDocument();
                return Save();
            }
            catch (Exception exception)
            {
                restoring = false;
                return LastResult = new InventoryPersistenceResult(false, $"Import failed without changing runtime state: {exception.Message}");
            }
        }

        // ─── Scene objects ──────────────────────────────────────────────────────────────────────────────────────

        private void HandleRegistered(IInventoryWorldState state)
        {
            if (loaded && state != null && !pending.Contains(state)) pending.Add(state);
        }

        private void HandleUnregistering(IInventoryWorldState state)
        {
            pending.Remove(state);
            if (!loaded || document == null || !restored.Remove(state)) return;
            // Only objects that got their saved state are captured: an object removed before that would otherwise
            // overwrite its saved state with its starting state.
            state.StateChanged -= MarkDirty;
            Capture(state);
            MarkDirty();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (loaded) RestorePending();
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            enteredScenes.Remove(scene.handle);
            // A level unloaded next to this scene: its objects were captured as they went; write them now.
            if (loaded && dirty) Flush();
        }

        /// <summary>Gives every registered scene object its saved state (after a load).</summary>
        private void RestoreAll()
        {
            foreach (IInventoryWorldState state in restored) if (state != null) state.StateChanged -= MarkDirty;
            restored.Clear();
            enteredScenes.Clear();
            pending.Clear();
            pending.AddRange(InventoryWorldStateRegistry.All);
            RestorePending();
        }

        private void RestorePending()
        {
            var scenes = new List<Scene>();
            // Every loaded scene is entered, including ones with no saved objects of their own, so their dropped
            // items come back.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loadedScene = SceneManager.GetSceneAt(i);
                if (loadedScene.isLoaded && EnterScene(loadedScene)) scenes.Add(loadedScene);
            }
            if (pending.Count == 0)
            {
                foreach (Scene scene in scenes) SceneStateRestored?.Invoke(scene);
                return;
            }
            IInventoryWorldState[] batch = pending.ToArray();
            pending.Clear();
            restoring = true;
            try
            {
                foreach (IInventoryWorldState state in batch)
                {
                    if (!(state is UnityEngine.Object unity) || unity == null || restored.Contains(state)) continue;
                    Scene scene = state.StateScene;
                    if (EnterScene(scene)) scenes.Add(scene);
                    Restore(state);
                }
            }
            finally
            {
                restoring = false;
            }
            // Dropped items recreated by EnterScene registered as they were made.
            if (pending.Count > 0) RestorePending();
            foreach (Scene scene in scenes) SceneStateRestored?.Invoke(scene);
        }

        /// <summary>First time this coordinator sees a scene: adopt the legacy section, recreate dropped items.</summary>
        private bool EnterScene(Scene scene)
        {
            if (!scene.IsValid() || !enteredScenes.Add(scene.handle)) return false;
            string key = InventorySceneKeys.KeyFor(scene);
            InventorySceneSaveData section = document.Scene(key);
            if (section == null) section = AdoptLegacy(scene, key);
            if (section == null) return true;

            var present = new HashSet<string>(InventoryWorldStateRegistry.InScene(scene).Select(state => state.StateKind + "\n" + state.PersistentId));
            foreach (InventoryWorldRecord record in section.records.ToArray())
            {
                if (record == null || present.Contains(record.kind + "\n" + record.id)) continue;
                if (record.kind != InventoryWorldItem.DroppedKind)
                {
                    // Other runtime objects (dropped loot bags, dropped coins) recreate themselves.
                    if (InventoryWorldStateRegistry.TryGetDroppedKind(record.kind, out var respawn) &&
                        !respawn(record.id, record.json, inventory != null ? inventory.Catalog : null, scene))
                        section.records.Remove(record);
                    continue;
                }
                InventoryDroppedItemSaveData saved = null;
                try { saved = JsonUtility.FromJson<InventoryDroppedItemSaveData>(record.json); }
                catch (Exception) { }
                if (InventoryWorldItem.SpawnDropped(record.id, saved, inventory != null ? inventory.Catalog : null, scene) == null)
                    section.records.Remove(record);
            }
            return true;
        }

        /// <summary>The legacy section goes to the first scene that holds every object it names.</summary>
        private InventorySceneSaveData AdoptLegacy(Scene scene, string key)
        {
            InventorySceneSaveData legacy = document.Scene(InventorySaveDocument.LegacySceneKey);
            if (legacy == null || legacy.records.Count == 0) return null;
            var present = new HashSet<string>(InventoryWorldStateRegistry.InScene(scene).Select(state => state.StateKind + "\n" + state.PersistentId));
            if (!legacy.records.All(record => record != null && present.Contains(record.kind + "\n" + record.id))) return null;
            legacy.sceneKey = key;
            legacy.sceneName = scene.name;
            return legacy;
        }

        private void Restore(IInventoryWorldState state)
        {
            InventorySceneSaveData section = document.Scene(InventorySceneKeys.KeyFor(state.StateScene));
            InventoryWorldRecord record = section?.Find(state.StateKind, state.PersistentId);
            if (record != null && !state.TryRestoreState(record.json, inventory != null ? inventory.Catalog : null, out string error))
                Debug.LogWarning($"[Inventory V3] Saved state of '{state.PersistentId}' ({state.StateKind}) was not applied: {error}. It starts fresh.");
            if (record != null && section.playSecondsAtSave > 0d && state is IInventoryPlayTimeAware timed)
                timed.AdvancePlayTime(playSeconds - section.playSecondsAtSave);
            // Restoring can hide or remove an object (a collected pickup); it is captured again if it comes back.
            if (state is UnityEngine.Object unity && unity == null || !InventoryWorldStateRegistry.All.Contains(state)) return;
            restored.Add(state);
            state.StateChanged += MarkDirty;
        }

        // ─── Player state ───────────────────────────────────────────────────────────────────────────────────────

        private InventoryPersistenceResult ValidateAndApply(InventoryWorldSnapshot snapshot)
        {
            InventoryPersistenceResult validation = ValidateSnapshot(snapshot);
            if (!validation.Succeeded) return validation;

            InventoryWorldSnapshot rollback = CaptureSnapshot();
            restoring = true;
            InventoryPersistenceResult applied = ApplySnapshot(snapshot);
            if (!applied.Succeeded) ApplySnapshot(rollback);
            restoring = false;
            // Offline progress only after the whole snapshot has committed.
            if (applied.Succeeded && workbench != null) workbench.TickQueues();
            if (applied.Succeeded) LastSnapshot = snapshot;
            dirty = false;
            return applied;
        }

        // The legacy feature section is never written by this coordinator, but JsonUtility always rebuilds it as an empty
        // object (schema 0). Only a section with a schema version came from an older save and must be applied.
        private static bool HasLegacyFeatures(InventoryWorldSnapshot snapshot) =>
            snapshot?.features != null && snapshot.features.schemaVersion > 0;

        private InventoryPersistenceResult ValidateSnapshot(InventoryWorldSnapshot snapshot)
        {
            if (snapshot == null || snapshot.schemaVersion < MinimumSupportedSchemaVersion || snapshot.schemaVersion > CurrentSchemaVersion ||
                string.IsNullOrWhiteSpace(snapshot.transactionId) || snapshot.commitMarker != snapshot.transactionId)
                return new InventoryPersistenceResult(false, "World save is incomplete, uncommitted, or uses an unsupported schema.");
            if (snapshot.player == null || snapshot.loadout == null)
                return new InventoryPersistenceResult(false, "World save is missing player state.");

            var playerProbe = new InventoryContainer(inventory.Container.Capacity);
            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(JsonUtility.ToJson(snapshot.player), playerProbe, inventory.Catalog);
            if (!result.Succeeded) return result;
            var equipmentProbe = new EquipmentLoadout(loadout.Equipment.Profile);
            var hotbarProbe = new HotbarBindings(loadout.Hotbar.Capacity);
            result = InventoryLoadoutSaveService.TryApplyJson(JsonUtility.ToJson(snapshot.loadout), equipmentProbe,
                hotbarProbe, inventory.Catalog, playerProbe);
            if (!result.Succeeded) return result;
            if (HasLegacyFeatures(snapshot) && features != null)
            {
                result = InventoryFeatureSaveService.TryApplyJson(JsonUtility.ToJson(snapshot.features),
                    new InventoryContainer(features.Chest.Capacity), new InventoryCurrencyWallet(), new InventoryRecipeBook(),
                    new InventoryLootCollection(), inventory.Catalog, recipeCatalog);
                if (!result.Succeeded) return result;
            }
            else if (features?.RecipeBook != null &&
                     !new InventoryRecipeBook().TryRestore(snapshot.learnedRecipeIds, recipeCatalog, out string recipeError))
            {
                return new InventoryPersistenceResult(false, recipeError);
            }

            if (features?.RecipeBook != null)
            {
                result = InventoryWorkbenchSaveService.Validate(snapshot.workbench, recipeCatalog, workbench);
                if (!result.Succeeded) return result;
            }

            // World objects that are not loaded are skipped, never a reason to reject the save.
            Dictionary<string, InventoryChest> chests = Present<InventoryChest>(value => value.PersistentId);
            foreach (InventorySaveData saved in snapshot.chests ?? new List<InventorySaveData>())
            {
                if (saved == null || !chests.TryGetValue(saved.containerId, out InventoryChest chest)) continue;
                result = InventorySaveService.TryApplyJson(JsonUtility.ToJson(saved), new InventoryContainer(chest.Container.Capacity), inventory.Catalog);
                if (!result.Succeeded) return result;
            }
            Dictionary<string, InventoryCurrencyAccount> accounts = Accounts();
            foreach (InventoryAccountSnapshot saved in snapshot.accounts ?? new List<InventoryAccountSnapshot>())
                if (saved != null && accounts.TryGetValue(saved.accountId, out InventoryCurrencyAccount account) && !account.CanRestoreBalances(FromBalances(saved.balances)))
                    return new InventoryPersistenceResult(false, $"Currency account '{saved.accountId}' is invalid.");
            Dictionary<string, InventoryVendor> vendors = Present<InventoryVendor>(value => value.VendorId);
            foreach (InventoryVendorSnapshot saved in snapshot.vendors ?? new List<InventoryVendorSnapshot>())
            {
                if (saved == null || !vendors.TryGetValue(saved.vendorId, out InventoryVendor vendor)) continue;
                if (!vendor.CanRestoreState(saved.stock, FromBalances(saved.balances)))
                    return new InventoryPersistenceResult(false, $"Vendor '{saved.vendorId}' is invalid.");
                if (!vendor.CanRestoreBuyback(saved.buyback, inventory.Catalog, out string buybackError))
                    return new InventoryPersistenceResult(false, $"Vendor '{saved.vendorId}': {buybackError}");
            }
            Dictionary<string, InventoryLootBag> bags = Present<InventoryLootBag>(value => value.PersistentId);
            foreach (InventoryLootBagSnapshot saved in snapshot.lootBags ?? new List<InventoryLootBagSnapshot>())
            {
                if (saved == null || !bags.ContainsKey(saved.persistentId)) continue;
                var probe = new InventoryLootCollection();
                if (!probe.TryRestore(InventoryLootSaveConversion.FromSave(saved.entries), inventory.Catalog, out string error))
                    return new InventoryPersistenceResult(false, error);
            }
            return new InventoryPersistenceResult(true, "World snapshot validated.");
        }

        private InventoryPersistenceResult ApplySnapshot(InventoryWorldSnapshot snapshot)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Restore);
            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(JsonUtility.ToJson(snapshot.player), inventory.Container, inventory.Catalog);
            if (!result.Succeeded) return result;
            result = InventoryLoadoutSaveService.TryApplyJson(JsonUtility.ToJson(snapshot.loadout), loadout.Equipment,
                loadout.Hotbar, inventory.Catalog, inventory.Container);
            if (!result.Succeeded) return result;
            loadout.Ammo?.Restore(snapshot.loadout?.activeAmmo, inventory.Catalog);
            if (HasLegacyFeatures(snapshot) && features != null)
            {
                result = InventoryFeatureSaveService.TryApplyJson(JsonUtility.ToJson(snapshot.features), features.Chest,
                    features.Wallet, features.RecipeBook, features.Loot, inventory.Catalog, recipeCatalog);
                if (!result.Succeeded) return result;
            }
            else if (features?.RecipeBook != null &&
                     !features.RecipeBook.TryRestore(snapshot.learnedRecipeIds, recipeCatalog, out string recipeError))
            {
                return new InventoryPersistenceResult(false, recipeError);
            }

            // Recipes learned by default are always known, including ones added after this save was made.
            features?.RecipeBook?.LearnDefaults(recipeCatalog);

            if (features?.RecipeBook != null)
            {
                result = InventoryWorkbenchSaveService.Apply(snapshot.workbench, features.RecipeBook, recipeCatalog, workbench);
                if (!result.Succeeded) return result;
            }
            Dictionary<string, InventoryChest> chests = Present<InventoryChest>(value => value.PersistentId);
            foreach (InventorySaveData saved in snapshot.chests ?? new List<InventorySaveData>())
                if (saved != null && chests.TryGetValue(saved.containerId, out InventoryChest chest))
                {
                    result = chest.RestoreState(saved, inventory.Catalog);
                    if (!result.Succeeded) return result;
                }
            Dictionary<string, InventoryCurrencyAccount> accounts = Accounts();
            foreach (InventoryAccountSnapshot saved in snapshot.accounts ?? new List<InventoryAccountSnapshot>())
                if (saved != null && accounts.TryGetValue(saved.accountId, out InventoryCurrencyAccount account) && !account.RestoreBalances(FromBalances(saved.balances)))
                    return new InventoryPersistenceResult(false, "Currency restore failed.");
            Dictionary<string, InventoryVendor> vendors = Present<InventoryVendor>(value => value.VendorId);
            foreach (InventoryVendorSnapshot saved in snapshot.vendors ?? new List<InventoryVendorSnapshot>())
                if (saved != null && vendors.TryGetValue(saved.vendorId, out InventoryVendor vendor) && !vendor.TryRestoreSnapshot(saved, inventory.Catalog, out _))
                    return new InventoryPersistenceResult(false, "Vendor restore failed.");
            Dictionary<string, InventoryLootBag> bags = Present<InventoryLootBag>(value => value.PersistentId);
            foreach (InventoryLootBagSnapshot saved in snapshot.lootBags ?? new List<InventoryLootBagSnapshot>())
                if (saved != null && bags.TryGetValue(saved.persistentId, out InventoryLootBag bag) &&
                    !bag.RestoreState(InventoryLootSaveConversion.FromSave(saved.entries), inventory.Catalog))
                    return new InventoryPersistenceResult(false, "Loot restore failed.");
            if (notifications != null && !notifications.RestoreAcquiredItemIds(snapshot.acquiredItemIds)) return new InventoryPersistenceResult(false, "Acquisition history restore failed.");
            InventoryStatusReceiver restoredStatus = PlayerStatus();
            if (restoredStatus != null) restoredStatus.Restore(snapshot.statusEffects);
            return new InventoryPersistenceResult(true, "Coordinated world state loaded.");
        }

        // ─── Settings (per device, not per slot) ────────────────────────────────────────────────────────────────

        /// <summary>
        /// Control rebinds live in the shared controls file, written by the input router on every change. Saves from
        /// before settings.json carried them in the save itself; those are imported once, when nothing newer exists.
        /// </summary>
        private void LoadSettings(string legacyOverrides)
        {
            if (input == null || string.IsNullOrWhiteSpace(legacyOverrides)) return;
            input.EnsureInitialized();
            input.ImportLegacySaveOverrides(legacyOverrides);
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private InventoryStatusReceiver PlayerStatus()
        {
            if (statusReceiver != null) return statusReceiver;
            foreach (InventoryStatusReceiver receiver in InventoryStatusReceiver.All)
                if (receiver != null && receiver.IsPlayer) return statusReceiver = receiver;
            return null;
        }

        private void AttachChangeSignals()
        {
            attachedStatus = PlayerStatus();
            if (attachedStatus != null) attachedStatus.Changed += MarkDirty;
            if (inventory?.Container != null) inventory.Container.Changed += MarkDirty;
            if (loadout?.Equipment != null) loadout.Equipment.Changed += MarkDirty;
            if (loadout?.Hotbar != null) loadout.Hotbar.Changed += MarkDirty;
            foreach (InventoryCurrencyAccount account in PlayerAccounts()) account.Ledger.Changed += MarkDirty;
            if (features?.RecipeBook != null) features.RecipeBook.Changed += MarkDirty;
            if (workbench != null) workbench.QueuesChanged += MarkDirty;
        }

        private void DetachChangeSignals()
        {
            if (attachedStatus != null) attachedStatus.Changed -= MarkDirty;
            if (inventory?.Container != null) inventory.Container.Changed -= MarkDirty;
            if (loadout?.Equipment != null) loadout.Equipment.Changed -= MarkDirty;
            if (loadout?.Hotbar != null) loadout.Hotbar.Changed -= MarkDirty;
            foreach (InventoryCurrencyAccount account in InventoryCurrencyAccount.All)
                if (account != null && account.Ledger != null) account.Ledger.Changed -= MarkDirty;
            if (features?.RecipeBook != null) features.RecipeBook.Changed -= MarkDirty;
            if (workbench != null) workbench.QueuesChanged -= MarkDirty;
        }

        private bool TryResolvePassphrase(out string passphrase, out InventoryPersistenceResult failure)
        {
            passphrase = string.Empty;
            failure = default;
            if (protection == InventorySaveProtection.None) return true;
            if (keyProvider is IInventorySaveKeyProvider provider && provider.TryGetPassphrase(out passphrase) && !string.IsNullOrEmpty(passphrase)) return true;
            failure = new InventoryPersistenceResult(false, "Authenticated save protection requires a runtime passphrase provider.");
            return false;
        }

        private static Dictionary<string, T> Present<T>(Func<T, string> id) where T : UnityEngine.Object
        {
            var result = new Dictionary<string, T>(StringComparer.Ordinal);
            foreach (IInventoryWorldState state in InventoryWorldStateRegistry.All)
                if (state is T value && value != null)
                {
                    string key = id(value);
                    if (!string.IsNullOrWhiteSpace(key) && !result.ContainsKey(key)) result.Add(key, value);
                }
            return result;
        }

        /// <summary>The player's wallets: the enabled ones plus the ones seen before, one per account ID.</summary>
        private List<InventoryCurrencyAccount> PlayerAccounts()
        {
            foreach (InventoryCurrencyAccount account in InventoryCurrencyAccount.All)
                if (account != null && account.TravelsWithPlayer && !playerAccounts.Contains(account)) playerAccounts.Add(account);
            playerAccounts.RemoveAll(account => account == null || account.Ledger == null);
            var result = new List<InventoryCurrencyAccount>();
            foreach (InventoryCurrencyAccount account in playerAccounts)
                if (result.All(value => value.AccountId != account.AccountId)) result.Add(account);
            return result;
        }

        private static Dictionary<string, InventoryCurrencyAccount> Accounts()
        {
            var result = new Dictionary<string, InventoryCurrencyAccount>(StringComparer.Ordinal);
            foreach (InventoryCurrencyAccount account in InventoryCurrencyAccount.All)
                if (account != null && !string.IsNullOrWhiteSpace(account.AccountId) && !result.ContainsKey(account.AccountId))
                    result.Add(account.AccountId, account);
            return result;
        }

        private static List<InventoryNamedBalanceSaveData> ToBalances(IReadOnlyDictionary<string, long> source)
        {
            var result = new List<InventoryNamedBalanceSaveData>();
            if (source != null) foreach (KeyValuePair<string, long> value in source.OrderBy(value => value.Key, StringComparer.Ordinal)) result.Add(new InventoryNamedBalanceSaveData { id = value.Key, amount = value.Value });
            return result;
        }

        private static IEnumerable<KeyValuePair<string, long>> FromBalances(IEnumerable<InventoryNamedBalanceSaveData> source)
        {
            if (source == null) yield break;
            foreach (InventoryNamedBalanceSaveData value in source) if (value != null) yield return new KeyValuePair<string, long>(value.id, value.amount);
        }

        private static void SortSnapshot(InventoryWorldSnapshot snapshot)
        {
            snapshot.chests.Sort((a, b) => string.CompareOrdinal(a?.containerId, b?.containerId));
            snapshot.accounts.Sort((a, b) => string.CompareOrdinal(a?.accountId, b?.accountId));
            snapshot.vendors.Sort((a, b) => string.CompareOrdinal(a?.vendorId, b?.vendorId));
            snapshot.lootBags.Sort((a, b) => string.CompareOrdinal(a?.persistentId, b?.persistentId));
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller player, InventoryLoadoutController playerLoadout,
            InventoryFeatureShowcaseController featureController, InventoryNotificationPresenter notificationPresenter,
            InventoryInputRouter inputRouter, InventoryRecipeCatalog recipes)
        {
            inventory = player;
            loadout = playerLoadout;
            features = featureController;
            notifications = notificationPresenter;
            input = inputRouter;
            recipeCatalog = recipes;
        }

        public void EditorSetSaveFileName(string fileName) => saveFileName = fileName;
#endif
    }
}
