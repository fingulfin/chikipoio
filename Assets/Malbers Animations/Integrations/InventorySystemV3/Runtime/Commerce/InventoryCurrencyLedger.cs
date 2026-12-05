using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryCurrencyTransaction
    {
        public string currencyId;
        public long delta;
        public long balanceAfter;
        public long utcTicks;
        public string reason;
    }

    /// <summary>Why <see cref="InventoryCurrencyLedger.PreviewExchange"/> refused an exchange.</summary>
    public enum InventoryExchangeBlocker
    {
        None,
        InvalidCurrency,
        NotEnough,
        TooSmall,
        OverCap
    }

    public sealed class InventoryCurrencyLedger
    {
        private readonly Dictionary<string, InventoryCurrencyDefinition> definitions =
            new Dictionary<string, InventoryCurrencyDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> balances = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly List<InventoryCurrencyTransaction> history = new List<InventoryCurrencyTransaction>();

        public event Action Changed;
        public IReadOnlyList<InventoryCurrencyTransaction> History => history;

        public InventoryCurrencyLedger(IEnumerable<InventoryCurrencyDefinition> currencies)
        {
            foreach (InventoryCurrencyDefinition currency in currencies ?? Array.Empty<InventoryCurrencyDefinition>())
            {
                if (currency != null && !string.IsNullOrWhiteSpace(currency.CurrencyId))
                {
                    definitions[currency.CurrencyId] = currency;
                    balances[currency.CurrencyId] = 0;
                }
            }
        }

        public long GetBalance(string currencyId)
        {
            return currencyId != null && balances.TryGetValue(currencyId, out long value) ? value : 0;
        }

        public bool CanAfford(string currencyId, long amount)
        {
            return amount >= 0 && GetBalance(currencyId) >= amount;
        }

        public bool Add(string currencyId, long amount, string reason = null)
        {
            if (amount <= 0 || !definitions.TryGetValue(currencyId, out InventoryCurrencyDefinition currency))
            {
                return false;
            }

            long current = GetBalance(currencyId);
            long maximum = currency.MaximumBalance;
            long sum;
            try
            {
                sum = checked(current + amount);
            }
            catch (OverflowException)
            {
                sum = long.MaxValue;
            }
            long next = maximum > 0 ? Math.Min(maximum, sum) : sum;
            if (next == current) return false;
            balances[currencyId] = next;
            Record(currencyId, next - current, next, reason);
            Changed?.Invoke();
            return true;
        }

        public bool Spend(string currencyId, long amount, string reason = null)
        {
            if (amount <= 0 || !CanAfford(currencyId, amount)) return false;
            long next = balances[currencyId] - amount;
            balances[currencyId] = next;
            Record(currencyId, -amount, next, reason);
            Changed?.Invoke();
            return true;
        }

        public bool Exchange(string fromId, string toId, long fromAmount, string reason = "Currency exchange")
        {
            if (!PreviewExchange(fromId, toId, fromAmount, out long received, out _)) return false;
            Spend(fromId, fromAmount, reason);
            Add(toId, received, reason);
            return true;
        }

        /// <summary>
        /// Works out an exchange with the same maths as <see cref="Exchange"/> (decimal, rounded down) without making it.
        /// Returns false with the reason when Exchange would refuse: an unknown or identical currency, too few to pay,
        /// too few to receive anything, or a receiving balance that would pass its cap.
        /// </summary>
        public bool PreviewExchange(string fromId, string toId, long fromAmount, out long received, out InventoryExchangeBlocker blocker)
        {
            received = 0;
            blocker = InventoryExchangeBlocker.None;
            if (fromId == null || toId == null || string.Equals(fromId, toId, StringComparison.Ordinal) ||
                !definitions.TryGetValue(fromId, out InventoryCurrencyDefinition from) ||
                !definitions.TryGetValue(toId, out InventoryCurrencyDefinition to))
            {
                blocker = InventoryExchangeBlocker.InvalidCurrency;
                return false;
            }
            if (fromAmount <= 0 || !CanAfford(fromId, fromAmount))
            {
                blocker = InventoryExchangeBlocker.NotEnough;
                return false;
            }

            decimal receivedValue = fromAmount * (decimal)from.GoldExchangeRate / (decimal)to.GoldExchangeRate;
            received = receivedValue >= long.MaxValue ? long.MaxValue : (long)decimal.Floor(receivedValue);
            if (received <= 0)
            {
                received = 0;
                blocker = InventoryExchangeBlocker.TooSmall;
                return false;
            }
            long toMax = to.MaximumBalance;
            if (toMax > 0 && GetBalance(toId) + received > toMax)
            {
                blocker = InventoryExchangeBlocker.OverCap;
                return false;
            }
            return true;
        }

        /// <summary>The currencies this ledger holds.</summary>
        public InventoryCurrencyDefinition FindDefinition(string currencyId) =>
            currencyId != null && definitions.TryGetValue(currencyId, out InventoryCurrencyDefinition value) ? value : null;

        public bool RestoreBalances(IEnumerable<KeyValuePair<string, long>> restored)
        {
            if (!TryBuildRestoredBalances(restored, out Dictionary<string, long> next)) return false;
            balances.Clear();
            foreach (KeyValuePair<string, long> pair in next) balances.Add(pair.Key, pair.Value);
            Changed?.Invoke();
            return true;
        }

        public bool CanRestoreBalances(IEnumerable<KeyValuePair<string, long>> restored)
        {
            return TryBuildRestoredBalances(restored, out _);
        }

        private bool TryBuildRestoredBalances(IEnumerable<KeyValuePair<string, long>> restored, out Dictionary<string, long> next)
        {
            next = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (string id in definitions.Keys) next[id] = 0;
            foreach (KeyValuePair<string, long> pair in restored ?? Array.Empty<KeyValuePair<string, long>>())
            {
                if (!definitions.TryGetValue(pair.Key, out InventoryCurrencyDefinition definition) || pair.Value < 0 ||
                    (definition.MaximumBalance > 0 && pair.Value > definition.MaximumBalance))
                {
                    return false;
                }
                next[pair.Key] = pair.Value;
            }
            return true;
        }

        public IReadOnlyDictionary<string, long> CaptureBalances()
        {
            return new Dictionary<string, long>(balances, StringComparer.Ordinal);
        }

        private void Record(string id, long delta, long balance, string reason)
        {
            history.Add(new InventoryCurrencyTransaction
            {
                currencyId = id,
                delta = delta,
                balanceAfter = balance,
                utcTicks = DateTime.UtcNow.Ticks,
                reason = reason ?? string.Empty
            });
        }
    }
}
