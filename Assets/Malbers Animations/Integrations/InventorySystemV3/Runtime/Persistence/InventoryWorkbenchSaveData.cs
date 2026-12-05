using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Workbench section of the coordinated world snapshot. Learned recipes stay in their own section.</summary>
    [Serializable]
    public sealed class InventoryWorkbenchSaveData
    {
        public List<string> pinnedRecipeIds = new List<string>();
        public List<string> seenRecipeIds = new List<string>();
        /// <summary>Every station's timed queue, held ingredients, and output tray.</summary>
        public List<InventoryStationQueueSaveData> stations = new List<InventoryStationQueueSaveData>();
        /// <summary>The play-time clock, for workbenches whose queues run on play time.</summary>
        public double playTimeSeconds;
    }

    [Serializable]
    public sealed class InventoryStationQueueSaveData
    {
        public string stationId;
        public double lastTick;
        public bool paused;
        public List<InventoryCraftJobSaveData> jobs = new List<InventoryCraftJobSaveData>();
        public InventorySaveData held;
        public InventorySaveData tray;
    }

    [Serializable]
    public sealed class InventoryCraftJobSaveData
    {
        public string jobId;
        public string recipeId;
        public int unitsTotal;
        public int unitsDone;
        public float unitSeconds;
        public double unitProgress;
        public List<InventoryCurrencyChargeSaveData> unitCharges = new List<InventoryCurrencyChargeSaveData>();
    }

    [Serializable]
    public sealed class InventoryCurrencyChargeSaveData
    {
        public string currencyId;
        public long amount;
    }

    /// <summary>Capture, validation, and all-or-nothing restore of workbench state.</summary>
    public static class InventoryWorkbenchSaveService
    {
        /// <summary>Pins, seen marks, and, with a workbench, every station queue and the play-time clock.</summary>
        public static InventoryWorkbenchSaveData Capture(InventoryRecipeBook book, InventoryWorkbench workbench)
        {
            InventoryWorkbenchSaveData data = Capture(book);
            if (workbench == null) return data;
            data.stations.AddRange(workbench.CaptureQueues());
            data.playTimeSeconds = workbench.PlayTime.Now;
            return data;
        }

        public static InventoryWorkbenchSaveData Capture(InventoryRecipeBook book)
        {
            var data = new InventoryWorkbenchSaveData();
            if (book == null) return data;
            data.pinnedRecipeIds.AddRange(book.PinnedRecipeIds.OrderBy(value => value, StringComparer.Ordinal));
            data.seenRecipeIds.AddRange(book.SeenRecipeIds.OrderBy(value => value, StringComparer.Ordinal));
            return data;
        }

        /// <summary>Validates without changing anything. A missing section (older saves) is valid and means empty.</summary>
        /// <summary>Also validates saved station queues against the workbench's item and recipe catalogs.</summary>
        public static InventoryPersistenceResult Validate(InventoryWorkbenchSaveData data, InventoryRecipeCatalog catalog, InventoryWorkbench workbench)
        {
            InventoryPersistenceResult result = Validate(data, catalog);
            if (!result.Succeeded || data == null || workbench == null) return result;
            return workbench.CanRestoreQueues(data.stations, out string error)
                ? result
                : new InventoryPersistenceResult(false, error);
        }

        public static InventoryPersistenceResult Validate(InventoryWorkbenchSaveData data, InventoryRecipeCatalog catalog)
        {
            if (data == null) return new InventoryPersistenceResult(true, "No workbench state saved.");
            return new InventoryRecipeBook().CanRestoreMarks(data.pinnedRecipeIds, data.seenRecipeIds, catalog, out string error)
                ? new InventoryPersistenceResult(true, "Workbench state validated.")
                : new InventoryPersistenceResult(false, error);
        }

        /// <summary>Restores pinned and seen recipes. A missing section clears them.</summary>
        /// <summary>
        /// Also replaces station queues (a missing section empties them). Offline progress is not applied here: call
        /// <see cref="InventoryWorkbench.TickQueues"/> once the whole snapshot has committed.
        /// </summary>
        public static InventoryPersistenceResult Apply(InventoryWorkbenchSaveData data, InventoryRecipeBook book,
            InventoryRecipeCatalog catalog, InventoryWorkbench workbench)
        {
            InventoryPersistenceResult result = Apply(data, book, catalog);
            if (!result.Succeeded || workbench == null) return result;
            return workbench.TryRestoreQueues(data?.stations, data?.playTimeSeconds ?? 0.0, out string error)
                ? result
                : new InventoryPersistenceResult(false, error);
        }

        public static InventoryPersistenceResult Apply(InventoryWorkbenchSaveData data, InventoryRecipeBook book, InventoryRecipeCatalog catalog)
        {
            if (book == null) return new InventoryPersistenceResult(false, "A recipe book is required.");
            bool restored = book.TryRestoreMarks(data?.pinnedRecipeIds, data?.seenRecipeIds, catalog, out string error);
            return new InventoryPersistenceResult(restored, restored ? "Workbench state restored." : error);
        }
    }
}
