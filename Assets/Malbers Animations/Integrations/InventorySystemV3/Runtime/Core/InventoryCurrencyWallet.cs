using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryCurrency
    {
        Gold,
        Silver,
        Bronze,
        GuildToken
    }

    public sealed class InventoryCurrencyWallet
    {
        private readonly long[] balances = new long[Enum.GetValues(typeof(InventoryCurrency)).Length];

        public event Action Changed;

        public long GetBalance(InventoryCurrency currency)
        {
            return IsValid(currency) ? balances[(int)currency] : 0;
        }

        public bool CanAfford(InventoryCurrency currency, long amount)
        {
            return amount >= 0 && GetBalance(currency) >= amount;
        }

        public bool Add(InventoryCurrency currency, long amount)
        {
            if (!IsValid(currency) || amount <= 0 || balances[(int)currency] > long.MaxValue - amount)
            {
                return false;
            }

            balances[(int)currency] += amount;
            Changed?.Invoke();
            return true;
        }

        public bool TrySpend(InventoryCurrency currency, long amount)
        {
            if (!IsValid(currency) || amount <= 0 || balances[(int)currency] < amount)
            {
                return false;
            }

            balances[(int)currency] -= amount;
            Changed?.Invoke();
            return true;
        }

        public IEnumerable<InventoryCurrencyBalance> Capture()
        {
            for (int i = 0; i < balances.Length; i++)
            {
                yield return new InventoryCurrencyBalance((InventoryCurrency)i, balances[i]);
            }
        }

        public bool TryRestore(IEnumerable<InventoryCurrencyBalance> restoredBalances, out string error)
        {
            var restored = new long[balances.Length];
            var used = new HashSet<InventoryCurrency>();
            foreach (InventoryCurrencyBalance balance in restoredBalances ?? Array.Empty<InventoryCurrencyBalance>())
            {
                if (!IsValid(balance.Currency) || !used.Add(balance.Currency) || balance.Amount < 0)
                {
                    error = "Wallet data contains an invalid or duplicate currency balance.";
                    return false;
                }

                restored[(int)balance.Currency] = balance.Amount;
            }

            Array.Copy(restored, balances, balances.Length);
            error = string.Empty;
            Changed?.Invoke();
            return true;
        }

        private static bool IsValid(InventoryCurrency currency)
        {
            int value = (int)currency;
            return value >= 0 && value < Enum.GetValues(typeof(InventoryCurrency)).Length;
        }
    }

    public readonly struct InventoryCurrencyBalance
    {
        public InventoryCurrencyBalance(InventoryCurrency currency, long amount)
        {
            Currency = currency;
            Amount = amount;
        }

        public InventoryCurrency Currency { get; }
        public long Amount { get; }
    }

    public static class InventoryCurrencyRules
    {
        public static long ConvertGoldPrice(int goldPrice, InventoryCurrency currency)
        {
            int safeGold = Math.Max(0, goldPrice);
            switch (currency)
            {
                case InventoryCurrency.Silver: return safeGold * 10L;
                case InventoryCurrency.Bronze: return safeGold * 40L;
                case InventoryCurrency.GuildToken: return Math.Max(1, (safeGold + 59L) / 60L);
                default: return safeGold;
            }
        }
    }
}
