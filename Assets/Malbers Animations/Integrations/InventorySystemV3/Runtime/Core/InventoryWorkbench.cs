using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Domain owner for crafting state: the single recipe book (learned, pinned, and seen recipes), the crafting
    /// service, every station's timed queue, and the optional progression provider. It also learns recipes the first
    /// time their trigger item is acquired, and ticks the queues. Screens read from it; they never keep their own copy
    /// of this state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryWorkbench : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryRecipeCatalog recipeCatalog;
        [Tooltip("Wallet charged by recipes with currency costs.")]
        [SerializeField] private InventoryCurrencyAccount currencyAccount;
        [Tooltip("Optional component implementing IInventoryCraftingProgression. Empty means no XP is tracked.")]
        [SerializeField] private MonoBehaviour progressionProvider;
        [Tooltip("Real Time keeps queues working while the game is closed. Play Time only counts time spent playing " +
                 "(it stops while Time.timeScale is 0).")]
        [SerializeField] private InventoryCraftClockMode clockMode = InventoryCraftClockMode.RealTime;
        [Tooltip("Announces finished orders. Optional.")]
        [SerializeField] private InventoryNotificationManager notifications;
        [Header("Item modification")]
        [SerializeField] private InventorySalvageProfile salvageProfile;
        [SerializeField] private InventoryRepairProfile repairProfile;
        [Tooltip("Empty uses the modification catalog's enhancement profile.")]
        [SerializeField] private InventoryEnhancementProfile enhancementProfile;
        [Tooltip("Asset or component implementing IInventoryModificationRules: gems, runes, rune words, enchantments, and " +
                 "enhancement. Usually the modification catalog.")]
        [SerializeField] private UnityEngine.Object modificationRules;

        private InventoryRecipeBook recipeBook;
        private readonly InventoryCraftingService crafting = new InventoryCraftingService();
        private readonly InventorySalvageService salvage = new InventorySalvageService();
        private readonly InventoryRepairService repair = new InventoryRepairService();
        private readonly InventoryEnhancementService enhancement = new InventoryEnhancementService();
        private readonly InventorySocketingService socketing = new InventorySocketingService();
        private readonly InventoryEnchantingService enchanting = new InventoryEnchantingService();
        private IInventoryModificationRules rulesOverride;
        private bool subscribed;
        private readonly Dictionary<string, InventoryCraftQueue> queues = new Dictionary<string, InventoryCraftQueue>(StringComparer.Ordinal);
        private readonly InventoryPlayTimeClock playClock = new InventoryPlayTimeClock();
        private readonly InventoryRealTimeClock realClock = new InventoryRealTimeClock();
        private IInventoryGameClock clockOverride;

        /// <summary>Raised when acquiring an item teaches recipes. Arguments: the item and the recipes learned.</summary>
        public event Action<InventoryItemDefinition, IReadOnlyList<InventoryRecipeDefinition>> RecipesLearnedFromPickup;

        /// <summary>The one authoritative recipe book. Created on first access so any caller order is safe.</summary>
        public InventoryRecipeBook RecipeBook => recipeBook ?? (recipeBook = new InventoryRecipeBook());
        public InventoryRecipeCatalog RecipeCatalog => recipeCatalog;
        public InventoryContainer Inventory => inventory != null ? inventory.Container : null;
        /// <summary>The player's inventory controller this workbench works on.</summary>
        public InventoryV3Controller Controller => inventory;
        public InventoryCraftingService Crafting => crafting;
        public InventoryCurrencyLedger Ledger => currencyAccount != null ? currencyAccount.Ledger : null;
        public IInventoryCraftingProgression Progression => progressionProvider as IInventoryCraftingProgression;
        public InventoryCraftClockMode ClockMode => clockMode;
        public InventorySalvageService Salvage => salvage;
        public InventoryRepairService Repair => repair;
        public InventorySalvageProfile SalvageProfile => salvageProfile;
        public InventoryRepairProfile RepairProfile => repairProfile;
        public InventoryEnhancementService Enhancement => enhancement;
        public InventorySocketingService Socketing => socketing;
        public InventoryEnchantingService Enchanting => enchanting;

        /// <summary>Raised when a limited enchantment runs out. Arguments: the item instance and the enchantment.</summary>
        public event Action<string, InventoryEnchantmentDefinition> EnchantmentExpired;

        /// <summary>
        /// Uses up an item's limited enchantment, for example once per hit. Returns the uses left (−1 when there is no
        /// limited enchantment). When it runs out it is removed and the player is told.
        /// </summary>
        public int TickEnchantmentUse(string instanceId, int uses = 1) => enchanting.TickUse(Inventory, instanceId, ModificationCatalog, uses);
        /// <summary>The modification catalog, when the rules come from one.</summary>
        public InventoryModificationCatalog ModificationCatalog => (rulesOverride ?? modificationRules as IInventoryModificationRules) as InventoryModificationCatalog;
        public InventoryEnhancementProfile EnhancementProfile =>
            enhancementProfile != null ? enhancementProfile : (modificationRules as InventoryModificationCatalog)?.Enhancement;
        public void SetEnhancementProfile(InventoryEnhancementProfile profile) => enhancementProfile = profile;
        /// <summary>The source of gem, rune, rune-word, enchantment, and enhancement bonuses, or null.</summary>
        public IInventoryModificationRules Rules => rulesOverride ?? modificationRules as IInventoryModificationRules;
        public UnityEngine.Object RulesAsset => modificationRules;

        public void SetItemProfiles(InventorySalvageProfile salvaging, InventoryRepairProfile repairing)
        {
            salvageProfile = salvaging;
            repairProfile = repairing;
        }

        /// <summary>Sets the modification rules asset (saved) or, at runtime, any <see cref="IInventoryModificationRules"/>.</summary>
        public void SetModificationRules(UnityEngine.Object asset) => modificationRules = asset;
        public void OverrideModificationRules(IInventoryModificationRules rules) => rulesOverride = rules;
        /// <summary>The clock the queues run on: an override if set, otherwise real time or play time.</summary>
        public IInventoryGameClock Clock => clockOverride ?? (clockMode == InventoryCraftClockMode.PlayTime ? playClock : (IInventoryGameClock)realClock);
        public InventoryPlayTimeClock PlayTime => playClock;
        public IEnumerable<InventoryCraftQueue> Queues => queues.Values;
        /// <summary>True while any station has queued units or outputs waiting to be collected.</summary>
        public bool HasQueuedWork => queues.Values.Any(queue => queue.HasWork);

        /// <summary>Raised when any queue changes: orders added, units finished, cancels, collects, or a load.</summary>
        public event Action QueuesChanged;
        /// <summary>Raised when a queued order finishes its last unit. Arguments: the station ID and the order.</summary>
        public event Action<string, InventoryCraftJob> OrderFinished;

        /// <summary>Runs the queues on a custom clock, such as a game's day-night time. Null restores the configured mode.</summary>
        public void SetClock(IInventoryGameClock clock) => clockOverride = clock;

        public void SetNotifications(InventoryNotificationManager manager) => notifications = manager;

        /// <summary>The queue for a station ID. With <paramref name="create"/>, a missing queue is created empty.</summary>
        public InventoryCraftQueue GetQueue(string stationId, bool create = true)
        {
            if (string.IsNullOrWhiteSpace(stationId)) return null;
            if (queues.TryGetValue(stationId, out InventoryCraftQueue queue) || !create) return queue;
            queue = new InventoryCraftQueue(stationId);
            Register(queue);
            return queue;
        }

        /// <summary>Queues units of a timed recipe at a station, paid from this workbench's inventory and wallet.</summary>
        public InventoryStationOperationResult Enqueue(InventoryCraftingStation station, InventoryRecipeDefinition recipe, int units,
            Predicate<string> isInstanceReserved = null)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            if (station == null || station.StationType == null || !station.StationType.SupportsQueue)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NotQueueable, "This station has no queue.");
            InventoryCraftQueue queue = GetQueue(station.StationId);
            queue.Tick(Clock.Now);
            return queue.Enqueue(CreateRequest(recipe, units, station.StationType, station.CurrentTier, false, isInstanceReserved),
                station.StationType.QueueSlots, Clock.Now);
        }

        public InventoryStationOperationResult Cancel(string stationId, string jobId)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            InventoryCraftQueue queue = GetQueue(stationId, false);
            return queue != null
                ? queue.Cancel(jobId, Inventory, Ledger)
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "That station has no queue.");
        }

        /// <summary>Moves a station's finished outputs into the inventory. Returns the number of items moved.</summary>
        public int CollectAll(string stationId)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            InventoryCraftQueue queue = GetQueue(stationId, false);
            return queue != null && Inventory != null ? queue.CollectAll(Inventory) : 0;
        }

        /// <summary>Advances every queue to the clock's current time, including time passed while the game was closed.</summary>
        public void TickQueues()
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            double now = Clock.Now;
            foreach (InventoryCraftQueue queue in queues.Values.ToList()) queue.Tick(now);
        }

        /// <summary>Validates saved queues without changing anything.</summary>
        public bool CanRestoreQueues(IEnumerable<InventoryStationQueueSaveData> saved, out string error)
        {
            error = string.Empty;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (InventoryStationQueueSaveData data in saved ?? Enumerable.Empty<InventoryStationQueueSaveData>())
            {
                if (!InventoryCraftQueue.TryCreate(data, inventory != null ? inventory.Catalog : null, recipeCatalog, out _, out error)) return false;
                if (!ids.Add(data.stationId))
                {
                    error = $"Station '{data.stationId}' is saved twice.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Replaces every queue with the saved ones, all or nothing. Call <see cref="TickQueues"/> afterwards to catch up.</summary>
        public bool TryRestoreQueues(IEnumerable<InventoryStationQueueSaveData> saved, double playTimeSeconds, out string error)
        {
            var restored = new List<InventoryCraftQueue>();
            foreach (InventoryStationQueueSaveData data in saved ?? Enumerable.Empty<InventoryStationQueueSaveData>())
            {
                if (!InventoryCraftQueue.TryCreate(data, inventory != null ? inventory.Catalog : null, recipeCatalog, out InventoryCraftQueue queue, out error))
                    return false;
                restored.Add(queue);
            }

            foreach (InventoryCraftQueue queue in queues.Values) Unregister(queue);
            queues.Clear();
            foreach (InventoryCraftQueue queue in restored) Register(queue);
            playClock.Now = Math.Max(0.0, playTimeSeconds);
            error = string.Empty;
            QueuesChanged?.Invoke();
            return true;
        }

        /// <summary>Saved state of every queue that has work.</summary>
        public List<InventoryStationQueueSaveData> CaptureQueues() =>
            queues.Values.Where(queue => queue.HasWork).OrderBy(queue => queue.StationId, StringComparer.Ordinal)
                .Select(queue => queue.Capture()).ToList();

        private void Register(InventoryCraftQueue queue)
        {
            queue.Progression = Progression;
            queue.Changed += RaiseQueuesChanged;
            queue.JobFinished += job => HandleJobFinished(queue.StationId, job);
            queues[queue.StationId] = queue;
        }

        private void Unregister(InventoryCraftQueue queue) => queue.Changed -= RaiseQueuesChanged;

        private void RaiseQueuesChanged() => QueuesChanged?.Invoke();

        private void HandleJobFinished(string stationId, InventoryCraftJob job)
        {
            OrderFinished?.Invoke(stationId, job);
            if (notifications != null && job.Recipe.Output != null)
                notifications.NotifyItem(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.crafting-finished", "Crafting finished"), job.Recipe.Output,
                    job.UnitsTotal * Math.Max(1, job.Recipe.OutputQuantity));
        }

        private void Update()
        {
            playClock.Advance(Time.deltaTime);
            if (queues.Count > 0) TickQueues();
        }

        public void Configure(InventoryV3Controller controller, InventoryRecipeCatalog catalog,
            InventoryCurrencyAccount account = null, MonoBehaviour progression = null)
        {
            Unsubscribe();
            inventory = controller;
            recipeCatalog = catalog;
            currencyAccount = account;
            progressionProvider = progression;
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>Learns every catalog recipe whose first-pickup item is <paramref name="item"/>. Returns the recipes learned.</summary>
        public IReadOnlyList<InventoryRecipeDefinition> LearnFromAcquisition(InventoryItemDefinition item)
        {
            var learned = new List<InventoryRecipeDefinition>();
            if (item == null || recipeCatalog == null) return learned;
            foreach (InventoryRecipeDefinition recipe in recipeCatalog.Recipes)
            {
                if (recipe != null && recipe.FirstPickupItem == item && RecipeBook.Learn(recipe)) learned.Add(recipe);
            }

            if (learned.Count > 0) RecipesLearnedFromPickup?.Invoke(item, learned);
            return learned;
        }

        /// <summary>Builds a craft request against this workbench's inventory, book, wallet, and progression.</summary>
        public InventoryCraftRequest CreateRequest(InventoryRecipeDefinition recipe, int quantity, InventoryStationType station = null,
            int stationTier = 1, bool perfect = false, Predicate<string> isInstanceReserved = null, System.Random random = null)
        {
            return new InventoryCraftRequest(recipe, RecipeBook, inventory != null ? inventory.Container : null, quantity, perfect,
                isInstanceReserved, Ledger, station, stationTier, random, Progression);
        }

        private void Awake() => enchanting.Expired += HandleEnchantmentExpired;

        private void HandleEnchantmentExpired(string instanceId, InventoryEnchantmentDefinition enchantment)
        {
            EnchantmentExpired?.Invoke(instanceId, enchantment);
            notifications?.Notify(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.enchantment-faded", "Enchantment faded"), InventoryLocalization.Format("inventory-v3.notify.enchantment-faded.body", "{0} has run out.", enchantment.DisplayName));
        }

        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (subscribed || inventory == null) return;
            inventory.ItemAdded += HandleItemAdded;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (inventory != null) inventory.ItemAdded -= HandleItemAdded;
            subscribed = false;
        }

        private void HandleItemAdded(InventoryItemDefinition item, int quantity)
        {
            if (quantity > 0) LearnFromAcquisition(item);
        }
    }
}
