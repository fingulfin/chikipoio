using System;
using System.Collections.Generic;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryVendorTransactionKind
    {
        Purchase,
        Sale,
        Buyback
    }

    /// <summary>
    /// A trade that has happened at a vendor. Raised once, after the trade commits; never for a failed or
    /// rolled-back trade. Amounts are what moved: spent by the player for a purchase or buyback, received for a sale.
    /// </summary>
    public readonly struct InventoryVendorTransaction
    {
        public InventoryVendorTransaction(InventoryVendor vendor, InventoryVendorTransactionKind kind, InventoryItemDefinition item,
            int quantity, IReadOnlyList<KeyValuePair<string, long>> amounts, string instanceId = null)
        {
            Vendor = vendor;
            Kind = kind;
            Item = item;
            Quantity = quantity;
            Amounts = amounts ?? Array.Empty<KeyValuePair<string, long>>();
            InstanceId = instanceId ?? string.Empty;
        }

        public InventoryVendor Vendor { get; }
        public InventoryVendorTransactionKind Kind { get; }
        public InventoryItemDefinition Item { get; }
        public int Quantity { get; }
        /// <summary>Currency ID → amount, one per currency that moved.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Amounts { get; }
        /// <summary>The unique item's instance ID, or empty for stackable items.</summary>
        public string InstanceId { get; }

        /// <summary>The amount in one currency, or 0.</summary>
        public long AmountIn(string currencyId)
        {
            long total = 0;
            foreach (KeyValuePair<string, long> amount in Amounts) if (amount.Key == currencyId) total += amount.Value;
            return total;
        }

        /// <summary>Every currency added together. Useful for single-currency trades and UnityEvents.</summary>
        public long TotalAmount
        {
            get
            {
                long total = 0;
                foreach (KeyValuePair<string, long> amount in Amounts) total += amount.Value;
                return total;
            }
        }
    }

    /// <summary>A trade for the inspector: the item, how many, and the amount that moved (all currencies added together).</summary>
    [Serializable]
    public sealed class InventoryVendorTradeEvent : UnityEvent<InventoryItemDefinition, int, long>
    {
    }
}
