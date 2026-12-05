using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// One atomic station change across a container and a currency ledger. Item changes are made on
    /// <see cref="Working"/>, a copy of the container; <see cref="TryCommit"/> checks every currency charge (summed per
    /// currency), replaces the container contents, then spends. If any spend fails, earlier spends are refunded and the
    /// container is restored, so a failed commit leaves both unchanged.
    /// </summary>
    public sealed class InventoryStationTransaction
    {
        private readonly InventoryContainer inventory;
        private readonly InventoryCurrencyLedger ledger;
        private readonly Dictionary<string, long> charges = new Dictionary<string, long>(StringComparer.Ordinal);

        public InventoryStationTransaction(InventoryContainer inventory, InventoryCurrencyLedger ledger = null)
        {
            this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            this.ledger = ledger;
            Working = inventory.CreateWorkingCopy();
        }

        public InventoryContainer Working { get; }
        public IReadOnlyDictionary<string, long> Charges => charges;

        public void AddCharge(string currencyId, long amount)
        {
            if (string.IsNullOrWhiteSpace(currencyId) || amount <= 0) return;
            charges.TryGetValue(currencyId, out long current);
            charges[currencyId] = checked(current + amount);
        }

        /// <summary>True when the ledger can pay every charge. The first unaffordable currency is reported.</summary>
        public bool CanAffordCharges(out string shortCurrencyId)
        {
            shortCurrencyId = null;
            if (charges.Count == 0) return true;
            foreach (KeyValuePair<string, long> charge in charges)
            {
                if (ledger == null || !ledger.CanAfford(charge.Key, charge.Value))
                {
                    shortCurrencyId = charge.Key;
                    return false;
                }
            }

            return true;
        }

        public bool TryCommit(string reason, out string error)
        {
            if (!CanAffordCharges(out string shortCurrency))
            {
                error = $"Not enough '{shortCurrency}'.";
                return false;
            }

            IReadOnlyList<InventorySlotSnapshot> before = inventory.Capture();
            if (!inventory.TryRestore(Working.Capture(), out error)) return false;

            var spent = new List<KeyValuePair<string, long>>();
            foreach (KeyValuePair<string, long> charge in charges)
            {
                if (ledger.Spend(charge.Key, charge.Value, reason))
                {
                    spent.Add(charge);
                    continue;
                }

                foreach (KeyValuePair<string, long> refund in spent) ledger.Add(refund.Key, refund.Value, reason + " (rollback)");
                inventory.TryRestore(before, out _);
                error = $"Could not charge '{charge.Key}'. No changes were made.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
