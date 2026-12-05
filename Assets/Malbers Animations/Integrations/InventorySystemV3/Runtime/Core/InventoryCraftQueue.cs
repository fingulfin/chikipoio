using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>One queued order: a number of units of a recipe, crafted one after another.</summary>
    public sealed class InventoryCraftJob
    {
        private readonly Dictionary<string, long> unitCharges;

        internal InventoryCraftJob(string jobId, InventoryRecipeDefinition recipe, int unitsTotal, float unitSeconds,
            IEnumerable<KeyValuePair<string, long>> charges)
        {
            JobId = string.IsNullOrWhiteSpace(jobId) ? Guid.NewGuid().ToString("N") : jobId;
            Recipe = recipe;
            UnitsTotal = Math.Max(1, unitsTotal);
            UnitSeconds = Math.Max(0f, unitSeconds);
            unitCharges = new Dictionary<string, long>(StringComparer.Ordinal);
            if (charges != null)
                foreach (KeyValuePair<string, long> charge in charges)
                    if (!string.IsNullOrWhiteSpace(charge.Key) && charge.Value > 0) unitCharges[charge.Key] = charge.Value;
        }

        public string JobId { get; }
        public InventoryRecipeDefinition Recipe { get; }
        public int UnitsTotal { get; }
        public int UnitsDone { get; internal set; }
        public int UnitsRemaining => UnitsTotal - UnitsDone;
        /// <summary>Seconds each unit takes.</summary>
        public float UnitSeconds { get; }
        /// <summary>Seconds spent on the unit in progress.</summary>
        public double UnitProgress { get; internal set; }
        /// <summary>Currency charged per unit when queued, refunded per unfinished unit on cancel.</summary>
        public IReadOnlyDictionary<string, long> UnitCharges => unitCharges;
        public float UnitFraction => UnitSeconds <= 0f ? 1f : (float)Math.Min(1.0, UnitProgress / UnitSeconds);
        public double SecondsRemaining => Math.Max(0.0, UnitsRemaining * (double)UnitSeconds - UnitProgress);
    }

    /// <summary>
    /// A station's timed crafting queue. Queuing moves the ingredients into the station's <see cref="Held"/> container and
    /// charges currency; each finished unit consumes its held ingredients and puts the output in the <see cref="Tray"/>.
    /// Cancelling moves unfinished units' ingredients back and refunds their currency. A full tray pauses the queue until
    /// something is collected; paused time is not counted. Time comes from the caller, so any clock works.
    /// Every operation is all-or-nothing: the player never loses items or currency without a result, a refund, or a tray entry.
    /// </summary>
    public sealed class InventoryCraftQueue
    {
        public const int DefaultTrayCapacity = 8;
        public const int DefaultHeldCapacity = 32;

        private readonly List<InventoryCraftJob> jobs = new List<InventoryCraftJob>();

        public InventoryCraftQueue(string stationId, int trayCapacity = DefaultTrayCapacity, int heldCapacity = DefaultHeldCapacity)
        {
            StationId = stationId ?? string.Empty;
            Tray = new InventoryContainer(Math.Max(1, trayCapacity));
            Held = new InventoryContainer(Math.Max(1, heldCapacity));
        }

        public string StationId { get; }
        /// <summary>Ingredients of queued units, owned by the station until they are used or returned.</summary>
        public InventoryContainer Held { get; }
        /// <summary>Finished outputs waiting to be collected.</summary>
        public InventoryContainer Tray { get; }
        public IReadOnlyList<InventoryCraftJob> Jobs => jobs;
        /// <summary>The clock reading of the last tick.</summary>
        public double LastTick { get; private set; }
        /// <summary>True while a finished unit is waiting for room in the tray.</summary>
        public bool IsPaused { get; private set; }
        /// <summary>True while units are queued or outputs wait in the tray.</summary>
        public bool HasWork => jobs.Count > 0 || Tray.OccupiedSlotCount > 0;
        public int TrayItemCount => Tray.Slots.Where(slot => !slot.IsEmpty).Sum(slot => slot.Quantity);
        /// <summary>Rolls byproducts. Replace it for deterministic results.</summary>
        public Random Random { get; set; } = new Random();
        public IInventoryCraftingProgression Progression { get; set; }

        public event Action Changed;
        public event Action<InventoryCraftJob, InventoryStationOperationResult> UnitCompleted;
        public event Action<InventoryCraftJob> JobFinished;

        /// <summary>
        /// Queues <see cref="InventoryCraftRequest.Quantity"/> units. The request's inventory and ledger pay; the station
        /// and tier checks are the same as instant crafting. Upgrade recipes that keep their ingredient cannot be queued.
        /// </summary>
        public InventoryStationOperationResult Enqueue(in InventoryCraftRequest request, int maximumJobs, double now)
        {
            if (!InventoryCraftingService.CanStart(request, out InventoryStationBlockReason reason, out string text))
                return InventoryStationOperationResult.Failure(reason, text);

            InventoryRecipeDefinition recipe = request.Recipe;
            if (recipe.PreserveInstance)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.NotQueueable, "Upgrade recipes cannot be queued.");
            if (recipe.Output == null)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "The recipe has no output.");
            if (jobs.Count >= Math.Max(1, maximumJobs))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.QueueFull, "The queue is full.");

            var transaction = new InventoryStationTransaction(request.Inventory, request.Ledger);
            InventoryContainer held = Held.CreateWorkingCopy();
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (!TryMove(transaction.Working, held, ingredient.Item.ItemId, ingredient.Quantity * request.Quantity, request.IsInstanceReserved))
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, "The station cannot hold these ingredients.");
            }

            List<KeyValuePair<string, long>> unitCharges = UnitCosts(recipe).ToList();
            foreach (KeyValuePair<string, long> charge in unitCharges) transaction.AddCharge(charge.Key, charge.Value * request.Quantity);

            IReadOnlyList<InventorySlotSnapshot> backpackBefore = request.Inventory.Capture();
            if (!transaction.TryCommit("Queued " + recipe.DisplayName, out string commitError))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, commitError);
            if (!Held.TryRestore(held.Capture(), out string heldError))
            {
                request.Inventory.TryRestore(backpackBefore, out _);
                foreach (KeyValuePair<string, long> charge in transaction.Charges) request.Ledger?.Add(charge.Key, charge.Value, "Queue rollback");
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, heldError);
            }

            if (jobs.Count == 0)
            {
                LastTick = now;
                IsPaused = false;
            }

            jobs.Add(new InventoryCraftJob(null, recipe, request.Quantity, recipe.TimedDuration, unitCharges));
            Changed?.Invoke();
            return InventoryStationOperationResult.Success($"Queued {request.Quantity} {recipe.DisplayName}.");
        }

        /// <summary>Advances the front job by the time since the last tick, finishing as many units as fit in the tray.</summary>
        public void Tick(double now)
        {
            double elapsed = Math.Max(0.0, now - LastTick);
            LastTick = now;
            bool changed = false;
            while (jobs.Count > 0)
            {
                InventoryCraftJob job = jobs[0];
                double needed = Math.Max(0.0, job.UnitSeconds - job.UnitProgress);
                if (elapsed < needed)
                {
                    if (!IsPaused) job.UnitProgress += elapsed;
                    break;
                }

                elapsed -= needed;
                job.UnitProgress = job.UnitSeconds;
                if (!TryCompleteUnit(job))
                {
                    changed |= !IsPaused;
                    IsPaused = true;
                    break;
                }

                IsPaused = false;
                changed = true;
            }

            if (changed) Changed?.Invoke();
        }

        /// <summary>Returns the unfinished units' ingredients to <paramref name="inventory"/> and refunds their currency.</summary>
        public InventoryStationOperationResult Cancel(string jobId, InventoryContainer inventory, InventoryCurrencyLedger ledger)
        {
            int index = jobs.FindIndex(job => job.JobId == jobId);
            if (index < 0 || inventory == null)
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "That order is not queued here.");

            InventoryCraftJob cancelled = jobs[index];
            int units = cancelled.UnitsRemaining;
            InventoryContainer backpack = inventory.CreateWorkingCopy();
            InventoryContainer held = Held.CreateWorkingCopy();
            foreach (InventoryRecipeIngredient ingredient in cancelled.Recipe.Ingredients)
            {
                if (ingredient?.Item == null) continue;
                if (!TryMove(held, backpack, ingredient.Item.ItemId, ingredient.Quantity * units, null))
                    return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull,
                        "There is no room in the inventory for the returned ingredients.");
            }

            IReadOnlyList<InventorySlotSnapshot> before = inventory.Capture();
            if (!inventory.TryRestore(backpack.Capture(), out string error))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, error);
            if (!Held.TryRestore(held.Capture(), out error))
            {
                inventory.TryRestore(before, out _);
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, error);
            }

            foreach (KeyValuePair<string, long> charge in cancelled.UnitCharges)
                ledger?.Add(charge.Key, charge.Value * units, "Cancelled " + cancelled.Recipe.DisplayName);
            jobs.RemoveAt(index);
            if (index == 0) IsPaused = false;
            Changed?.Invoke();
            return InventoryStationOperationResult.Success($"Cancelled {units} {cancelled.Recipe.DisplayName}.");
        }

        /// <summary>Moves one tray slot into <paramref name="inventory"/>, as much as fits.</summary>
        public InventoryOperationResult Collect(int traySlot, InventoryContainer inventory)
        {
            InventorySlotState slot = Tray.GetSlot(traySlot);
            if (inventory == null || slot == null || slot.IsEmpty)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Nothing to collect.");

            InventoryItemState state = InventoryItemState.FromSlot(slot);
            int fits = state.Definition.Stackable ? Math.Min(state.Quantity, inventory.GetAddableQuantity(state.Definition)) : state.Quantity;
            if (fits <= 0) return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "No inventory space is available.");

            var moving = new InventoryItemState(state.Definition, fits, state.Durability, state.AcquiredOrder, state.InstanceId, state.Modifications);
            InventoryOperationResult inserted = inventory.TryInsertExisting(moving, out _);
            if (!inserted.Succeeded && inserted.QuantityChanged <= 0) return inserted;
            Tray.RemoveAt(traySlot, inserted.QuantityChanged);
            IsPaused = false;
            Changed?.Invoke();
            return inserted;
        }

        /// <summary>Collects every tray slot that fits. Returns the number of items moved.</summary>
        public int CollectAll(InventoryContainer inventory)
        {
            int moved = 0;
            for (int i = 0; i < Tray.Capacity; i++)
            {
                InventorySlotState slot = Tray.GetSlot(i);
                if (slot == null || slot.IsEmpty) continue;
                InventoryOperationResult result = Collect(i, inventory);
                if (result.QuantityChanged > 0) moved += result.QuantityChanged;
            }

            return moved;
        }

        private bool TryCompleteUnit(InventoryCraftJob job)
        {
            InventoryRecipeDefinition recipe = job.Recipe;
            InventoryContainer held = Held.CreateWorkingCopy();
            InventoryContainer tray = Tray.CreateWorkingCopy();
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item != null && !held.Remove(ingredient.Item.ItemId, ingredient.Quantity).Succeeded) return false;
            }

            int produced = Math.Max(1, recipe.OutputQuantity);
            if (tray.GetAddableQuantity(recipe.Output) < produced || tray.Add(recipe.Output, produced).QuantityChanged != produced) return false;
            InventoryStationOperationResult result = InventoryStationOperationResult.Success();
            result.Produced.Add(new InventoryProducedItem(recipe.Output, produced, false));
            float bonus = Progression != null && !string.IsNullOrWhiteSpace(recipe.ProgressionDisciplineId)
                ? Math.Max(0f, Progression.GetQualityBonus(recipe.ProgressionDisciplineId))
                : 0f;
            InventoryCraftingService.RollByproducts(recipe, 1, Random ?? new Random(), tray, result, bonus);

            if (!Held.TryRestore(held.Capture(), out _)) return false;
            Tray.TryRestore(tray.Capture(), out _);
            job.UnitsDone++;
            job.UnitProgress = 0.0;
            if (Progression != null && !string.IsNullOrWhiteSpace(recipe.ProgressionDisciplineId) && recipe.ProgressionXp > 0)
                Progression.AwardXp(recipe.ProgressionDisciplineId, recipe.ProgressionXp);
            UnitCompleted?.Invoke(job, result);
            if (job.UnitsRemaining <= 0)
            {
                jobs.Remove(job);
                JobFinished?.Invoke(job);
            }

            return true;
        }

        /// <summary>Moves items from one container to another, keeping each item's instance, durability, and order.</summary>
        internal static bool TryMove(InventoryContainer from, InventoryContainer to, string itemId, int quantity, Predicate<string> isReserved)
        {
            int remaining = quantity;
            for (int i = from.Capacity - 1; i >= 0 && remaining > 0; i--)
            {
                InventorySlotState slot = from.GetSlot(i);
                if (slot == null || slot.IsEmpty || !string.Equals(slot.Definition.ItemId, itemId, StringComparison.Ordinal) ||
                    (isReserved != null && !string.IsNullOrEmpty(slot.InstanceId) && isReserved(slot.InstanceId)))
                {
                    continue;
                }

                InventoryItemState state = InventoryItemState.FromSlot(slot);
                int take = Math.Min(remaining, state.Quantity);
                var moving = new InventoryItemState(state.Definition, take, state.Durability, state.AcquiredOrder, state.InstanceId,
                    state.Modifications);
                if (!from.RemoveAt(i, take).Succeeded) return false;
                if (to.TryInsertExisting(moving, out _).QuantityChanged != take) return false;
                remaining -= take;
            }

            return remaining == 0;
        }

        private static IEnumerable<KeyValuePair<string, long>> UnitCosts(InventoryRecipeDefinition recipe)
        {
            return recipe.CurrencyCosts
                .Where(cost => cost?.Currency != null && cost.Amount > 0)
                .GroupBy(cost => cost.Currency.CurrencyId, StringComparer.Ordinal)
                .Select(group => new KeyValuePair<string, long>(group.Key, group.Sum(cost => (long)cost.Amount)));
        }

        // ─── Persistence ────────────────────────────────────────────────────────────────────────────────────────

        public InventoryStationQueueSaveData Capture()
        {
            var data = new InventoryStationQueueSaveData
            {
                stationId = StationId,
                lastTick = LastTick,
                paused = IsPaused,
                held = InventorySaveService.CreateData(Held, StationId + ":held"),
                tray = InventorySaveService.CreateData(Tray, StationId + ":tray")
            };
            foreach (InventoryCraftJob job in jobs)
            {
                var saved = new InventoryCraftJobSaveData
                {
                    jobId = job.JobId,
                    recipeId = job.Recipe.RecipeId,
                    unitsTotal = job.UnitsTotal,
                    unitsDone = job.UnitsDone,
                    unitSeconds = job.UnitSeconds,
                    unitProgress = job.UnitProgress
                };
                foreach (KeyValuePair<string, long> charge in job.UnitCharges)
                    saved.unitCharges.Add(new InventoryCurrencyChargeSaveData { currencyId = charge.Key, amount = charge.Value });
                data.jobs.Add(saved);
            }

            return data;
        }

        /// <summary>Builds a queue from saved data, or reports why the data is invalid. Nothing live is changed.</summary>
        public static bool TryCreate(InventoryStationQueueSaveData data, InventoryItemCatalog items, InventoryRecipeCatalog recipes,
            out InventoryCraftQueue queue, out string error)
        {
            queue = null;
            if (data == null || string.IsNullOrWhiteSpace(data.stationId) || data.held == null || data.tray == null)
            {
                error = "A saved station queue is incomplete.";
                return false;
            }

            var created = new InventoryCraftQueue(data.stationId, data.tray.capacity, data.held.capacity);
            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(JsonUtility.ToJson(data.held), created.Held, items);
            if (result.Succeeded) result = InventorySaveService.TryApplyJson(JsonUtility.ToJson(data.tray), created.Tray, items);
            if (!result.Succeeded)
            {
                error = $"Station '{data.stationId}': {result.Message}";
                return false;
            }

            foreach (InventoryCraftJobSaveData saved in data.jobs ?? new List<InventoryCraftJobSaveData>())
            {
                if (saved == null || recipes == null || !recipes.TryGet(saved.recipeId, out InventoryRecipeDefinition recipe) || recipe.Output == null)
                {
                    error = $"Station '{data.stationId}' queues an unknown recipe '{saved?.recipeId}'.";
                    return false;
                }

                if (saved.unitsTotal < 1 || saved.unitsDone < 0 || saved.unitsDone >= saved.unitsTotal || saved.unitSeconds < 0f ||
                    saved.unitProgress < 0.0)
                {
                    error = $"Station '{data.stationId}' has an invalid order for '{saved.recipeId}'.";
                    return false;
                }

                var job = new InventoryCraftJob(saved.jobId, recipe, saved.unitsTotal, saved.unitSeconds,
                    (saved.unitCharges ?? new List<InventoryCurrencyChargeSaveData>())
                    .Where(charge => charge != null)
                    .Select(charge => new KeyValuePair<string, long>(charge.currencyId, charge.amount)))
                {
                    UnitsDone = saved.unitsDone,
                    UnitProgress = Math.Min(saved.unitProgress, (double)saved.unitSeconds)
                };
                created.jobs.Add(job);
            }

            created.LastTick = data.lastTick;
            created.IsPaused = data.paused && created.jobs.Count > 0;
            queue = created;
            error = string.Empty;
            return true;
        }
    }
}
