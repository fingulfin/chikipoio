using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryVendorStock
    {
        private readonly InventoryVendorDefinition definition;
        private readonly int[] remainingStock;
        private readonly double[] lastRestock;

        public event Action Changed;

        public InventoryVendorStock(InventoryVendorDefinition vendor)
        {
            definition = vendor ?? throw new ArgumentNullException(nameof(vendor));
            remainingStock = new int[vendor.Stock.Count];
            lastRestock = new double[vendor.Stock.Count];
            for (int i = 0; i < remainingStock.Length; i++) remainingStock[i] = vendor.Stock[i].InitialStock;
        }

        // ─── Restock ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Raised once per restock that changed any stock.</summary>
        public event Action Restocked;

        /// <summary>Starts every timed entry's clock at <paramref name="now"/>.</summary>
        public void StartRestockClock(double now)
        {
            for (int i = 0; i < lastRestock.Length; i++) lastRestock[i] = now;
        }

        /// <summary>
        /// Refills timed entries whose interval has passed since their last restock, catching up on missed intervals
        /// (never above the initial stock). Returns true when any stock changed.
        /// </summary>
        public bool Tick(double now)
        {
            bool changed = false;
            for (int i = 0; i < remainingStock.Length; i++)
            {
                InventoryVendorEntryDefinition entry = definition.Stock[i];
                if (entry == null || !entry.Restocks || entry.Restock != InventoryRestockRule.Every) continue;
                double interval = entry.RestockIntervalSeconds;
                if (now < lastRestock[i]) lastRestock[i] = now; // A clock that went back (a load) restarts the timer.
                long periods = (long)Math.Floor((now - lastRestock[i]) / interval);
                if (periods <= 0) continue;
                lastRestock[i] += periods * interval;
                changed |= Refill(i, entry, periods);
            }
            if (changed) RaiseRestocked();
            return changed;
        }

        /// <summary>Refills every Manual and Every entry now and restarts their timers. Returns true when any stock changed.</summary>
        public bool RestockNow(double now)
        {
            bool changed = false;
            for (int i = 0; i < remainingStock.Length; i++)
            {
                InventoryVendorEntryDefinition entry = definition.Stock[i];
                if (entry == null || !entry.Restocks) continue;
                lastRestock[i] = now;
                changed |= Refill(i, entry, 1);
            }
            if (changed) RaiseRestocked();
            return changed;
        }

        /// <summary>Seconds until a timed, not-full entry refills; -1 when it isn't waiting on a timer.</summary>
        public double SecondsUntilRestock(int index, double now)
        {
            if (index < 0 || index >= remainingStock.Length) return -1;
            InventoryVendorEntryDefinition entry = definition.Stock[index];
            if (entry == null || !entry.Restocks || entry.Restock != InventoryRestockRule.Every || remainingStock[index] >= entry.InitialStock) return -1;
            return Math.Max(0, lastRestock[index] + entry.RestockIntervalSeconds - now);
        }

        private bool Refill(int index, InventoryVendorEntryDefinition entry, long periods)
        {
            int before = remainingStock[index];
            if (before >= entry.InitialStock) return false;
            long target = entry.RestockMode == InventoryRestockMode.RefillToInitial
                ? entry.InitialStock
                : Math.Min(entry.InitialStock, before + entry.RestockAmount * periods);
            remainingStock[index] = (int)target;
            return remainingStock[index] != before;
        }

        private void RaiseRestocked()
        {
            Changed?.Invoke();
            Restocked?.Invoke();
        }

        public double[] CaptureRestockTimes() => (double[])lastRestock.Clone();

        /// <summary>Restores saved restock times. Null or a length that doesn't match (an older save, a changed vendor) keeps the current times.</summary>
        public bool RestoreRestockTimes(IReadOnlyList<double> times)
        {
            if (times == null || times.Count != lastRestock.Length) return false;
            for (int i = 0; i < times.Count; i++)
                lastRestock[i] = double.IsNaN(times[i]) || double.IsInfinity(times[i]) ? 0 : times[i];
            return true;
        }

        public InventoryVendorDefinition Definition => definition;

        /// <summary>
        /// Works out the price of one item of an entry in a currency (entry index, currency ID). The owning
        /// <see cref="InventoryVendor"/> sets this to its price quote so checks and charges match what the UI shows.
        /// When unset, the entry's listed price is used.
        /// </summary>
        public Func<int, string, long> UnitPriceResolver { get; set; }

        /// <summary>The price of one item of an entry in a currency, as it will be charged.</summary>
        public long UnitPrice(int index, InventoryCurrencyPrice price)
        {
            if (price?.Currency == null) return 0;
            return UnitPriceResolver != null ? Math.Max(0, UnitPriceResolver(index, price.Currency.CurrencyId)) : price.Amount;
        }
        public int GetRemainingStock(int index) => index >= 0 && index < remainingStock.Length ? remainingStock[index] : 0;

        /// <summary>
        /// Runs every check <see cref="Purchase"/> makes, without changing anything. On failure,
        /// <paramref name="blocker"/> is exactly the result Purchase would return, and
        /// <paramref name="blockingCurrencyId"/> names the currency that is short when the wallet is the reason.
        /// </summary>
        public bool CanPurchase(
            int index,
            int quantity,
            string selectedCurrencyId,
            InventoryCurrencyLedger wallet,
            InventoryContainer inventory,
            out InventoryOperationResult blocker,
            out string blockingCurrencyId)
        {
            blocker = Check(index, quantity, selectedCurrencyId, wallet, inventory, out _, out blockingCurrencyId);
            return blocker.Succeeded;
        }

        public InventoryOperationResult Purchase(
            int index,
            int quantity,
            string selectedCurrencyId,
            InventoryCurrencyLedger wallet,
            InventoryContainer inventory) => Purchase(index, quantity, selectedCurrencyId, wallet, inventory, out _);

        /// <summary>Makes a purchase and reports what was charged per currency (empty on failure).</summary>
        public InventoryOperationResult Purchase(
            int index,
            int quantity,
            string selectedCurrencyId,
            InventoryCurrencyLedger wallet,
            InventoryContainer inventory,
            out IReadOnlyList<KeyValuePair<string, long>> charged)
        {
            charged = Array.Empty<KeyValuePair<string, long>>();
            InventoryOperationResult check = Check(index, quantity, selectedCurrencyId, wallet, inventory,
                out List<KeyValuePair<string, long>> charges, out _);
            if (!check.Succeeded) return check;
            InventoryVendorEntryDefinition entry = definition.Stock[index];
            foreach (KeyValuePair<string, long> charge in charges)
            {
                wallet.Spend(charge.Key, charge.Value, $"Purchase {entry.Item.DisplayName}");
            }

            InventoryOperationResult add = inventory.Add(entry.Item, quantity);
            if (!add.Succeeded)
            {
                foreach (KeyValuePair<string, long> charge in charges) wallet.Add(charge.Key, charge.Value, "Purchase rollback");
                return add;
            }

            if (remainingStock[index] >= 0) remainingStock[index] -= quantity;
            charged = charges;
            Changed?.Invoke();
            return add;
        }

        private InventoryOperationResult Check(
            int index,
            int quantity,
            string selectedCurrencyId,
            InventoryCurrencyLedger wallet,
            InventoryContainer inventory,
            out List<KeyValuePair<string, long>> charges,
            out string blockingCurrencyId)
        {
            charges = new List<KeyValuePair<string, long>>();
            blockingCurrencyId = null;
            if (index < 0 || index >= definition.Stock.Count || quantity <= 0 || wallet == null || inventory == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Purchase request is invalid.");
            }

            InventoryVendorEntryDefinition entry = definition.Stock[index];
            if (entry?.Item == null || (remainingStock[index] >= 0 && remainingStock[index] < quantity))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Vendor stock is insufficient.");
            }

            if (inventory.GetAddableQuantity(entry.Item) < quantity)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "Inventory capacity is insufficient.");
            }

            foreach (InventoryCurrencyPrice price in entry.Prices)
            {
                if (price?.Currency == null) continue;
                long total;
                try
                {
                    total = checked(UnitPrice(index, price) * quantity);
                }
                catch (OverflowException)
                {
                    return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "Purchase price overflowed.");
                }
                if (entry.RequirementMode == InventoryCurrencyRequirementMode.Any &&
                    !string.Equals(price.Currency.CurrencyId, selectedCurrencyId, StringComparison.Ordinal)) continue;
                charges.Add(new KeyValuePair<string, long>(price.Currency.CurrencyId, total));
            }

            if (charges.Count == 0)
            {
                blockingCurrencyId = selectedCurrencyId;
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The selected currencies are insufficient.");
            }

            foreach (KeyValuePair<string, long> charge in charges)
            {
                if (wallet.CanAfford(charge.Key, charge.Value)) continue;
                blockingCurrencyId = charge.Key;
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "The selected currencies are insufficient.");
            }

            return InventoryOperationResult.Success(quantity);
        }

        /// <summary>Puts bought stock back (a rolled-back cart). Unlimited entries are unchanged.</summary>
        internal void ReturnStock(int index, int quantity)
        {
            if (index < 0 || index >= remainingStock.Length || quantity <= 0 || remainingStock[index] < 0) return;
            remainingStock[index] += quantity;
            Changed?.Invoke();
        }

        /// <summary>
        /// A stable key per entry: the item's ID, plus a count when the same item is listed more than once
        /// ("iron-ore#0"). Saves use these, so reordering a shop's stock never mixes up what was left.
        /// </summary>
        public string[] EntryKeys()
        {
            var keys = new string[remainingStock.Length];
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < keys.Length; i++)
            {
                string id = definition.Stock[i]?.Item != null ? definition.Stock[i].Item.ItemId : string.Empty;
                if (string.IsNullOrEmpty(id)) id = "entry";
                seen.TryGetValue(id, out int count);
                seen[id] = count + 1;
                keys[i] = id + "#" + count;
            }
            return keys;
        }

        /// <summary>
        /// Puts values saved under <paramref name="savedKeys"/> into today's entry order. Entries added since keep
        /// <paramref name="current"/>; removed ones are dropped. A save without keys (older) is used by position as before.
        /// </summary>
        public T[] MapToEntries<T>(IReadOnlyList<string> savedKeys, IReadOnlyList<T> saved, T[] current)
        {
            if (saved == null) return null;
            if (savedKeys == null || savedKeys.Count != saved.Count)
            {
                var byPosition = new T[saved.Count];
                for (int i = 0; i < saved.Count; i++) byPosition[i] = saved[i];
                return byPosition;
            }
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < savedKeys.Count; i++) if (savedKeys[i] != null) index[savedKeys[i]] = i;
            T[] result = (T[])current.Clone();
            string[] keys = EntryKeys();
            for (int i = 0; i < keys.Length && i < result.Length; i++)
                if (index.TryGetValue(keys[i], out int from)) result[i] = saved[from];
            return result;
        }

        public int[] CaptureStock()
        {
            return (int[])remainingStock.Clone();
        }

        public bool RestoreStock(IReadOnlyList<int> stock)
        {
            if (!CanRestoreStock(stock)) return false;
            for (int i = 0; i < stock.Count; i++) remainingStock[i] = stock[i];
            Changed?.Invoke();
            return true;
        }

        public bool CanRestoreStock(IReadOnlyList<int> stock)
        {
            if (stock == null || stock.Count != remainingStock.Length) return false;
            for (int i = 0; i < stock.Count; i++) if (stock[i] < -1) return false;
            return true;
        }
    }
}
