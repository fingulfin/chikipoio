using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Which way a trade goes, from the player's side.</summary>
    public enum InventoryPriceDirection
    {
        Buy,
        Sell,
        Buyback
    }

    /// <summary>One line of a price breakdown: a percentage of the base price, or a flat amount per item.</summary>
    public readonly struct InventoryPriceAdjustment
    {
        public InventoryPriceAdjustment(string label, string source, float percent, long flat, long amount)
        {
            Label = label ?? string.Empty;
            Source = source ?? string.Empty;
            Percent = percent;
            Flat = flat;
            Amount = amount;
        }

        /// <summary>Player-facing text, for example "Durability 40%".</summary>
        public string Label { get; }
        /// <summary>Stable key of the modifier that added it, for example "vendor-rates". Not shown to players.</summary>
        public string Source { get; }
        /// <summary>Percentage of the base price (−45 means 45% less). Zero for a flat adjustment.</summary>
        public float Percent { get; }
        /// <summary>Flat amount per item. Zero for a percentage adjustment.</summary>
        public long Flat { get; }
        /// <summary>What this line changes the price of one item by, rounded for display.</summary>
        public long Amount { get; }
        public bool IsPercent => Flat == 0;
    }

    /// <summary>What a price is being worked out for.</summary>
    public readonly struct InventoryPriceQuery
    {
        public InventoryPriceQuery(InventoryVendor vendor, InventoryItemDefinition item, InventoryPriceDirection direction,
            string currencyId, int quantity = 1, int entryIndex = -1, InventoryItemState instance = default)
        {
            Vendor = vendor;
            Item = item;
            Direction = direction;
            CurrencyId = currencyId ?? string.Empty;
            Quantity = Math.Max(1, quantity);
            EntryIndex = entryIndex;
            Instance = instance;
        }

        /// <summary>The vendor trading. Null when a price is worked out without one (tests, tools).</summary>
        public InventoryVendor Vendor { get; }
        public InventoryItemDefinition Item { get; }
        public InventoryPriceDirection Direction { get; }
        public string CurrencyId { get; }
        public int Quantity { get; }
        /// <summary>The vendor stock entry for a buy, or -1.</summary>
        public int EntryIndex { get; }
        /// <summary>The exact item for a sale (durability, enhancement, gems, enchantment). Empty for a buy.</summary>
        public InventoryItemState Instance { get; }
        public bool HasInstance => !Instance.IsEmpty;
    }

    /// <summary>
    /// Changes a price. Modifiers add percentages or flat amounts to the quote, or block the trade. They never round:
    /// the pipeline rounds once, at the end. Put one on a vendor's GameObject, or register it with
    /// <see cref="InventoryVendorPricing.RegisterGlobal"/> to affect every vendor.
    /// </summary>
    public interface IInventoryPriceModifier
    {
        /// <summary>Lower runs first. Built in: item condition 50, vendor rates 100, QuestForge reputation 200.</summary>
        int Order { get; }
        void Apply(in InventoryPriceQuery query, InventoryPriceQuote quote);
    }

    /// <summary>
    /// A worked-out price. Everything that shows or charges a vendor price reads one of these, so what the player
    /// sees is what the player pays. Percentages add together and apply to the base price; flat amounts are added
    /// after. Buy prices round up and sell prices round down, once, and a buy price above 0 never becomes 0.
    /// </summary>
    public sealed class InventoryPriceQuote
    {
        private readonly List<InventoryPriceAdjustment> adjustments = new List<InventoryPriceAdjustment>();
        // Each adjustment's exact effect on one item, before rounding (for sharing out the rounding in the breakdown).
        private readonly List<decimal> exact = new List<decimal>();
        private decimal percentTotal;
        private long flatTotal;

        public InventoryPriceQuote(InventoryPriceDirection direction, string currencyId, long unitBase, int quantity = 1)
        {
            Direction = direction;
            CurrencyId = currencyId ?? string.Empty;
            UnitBase = Math.Max(0, unitBase);
            Quantity = Math.Max(1, quantity);
            Resolve();
        }

        public InventoryPriceDirection Direction { get; }
        public string CurrencyId { get; }
        public int Quantity { get; }
        /// <summary>The price of one item before any adjustment.</summary>
        public long UnitBase { get; }
        /// <summary>The price of one item after every adjustment and rounding.</summary>
        public long UnitPrice { get; private set; }
        /// <summary><see cref="UnitPrice"/> × <see cref="Quantity"/>. Zero when that would overflow; see <see cref="Overflowed"/>.</summary>
        public long Total { get; private set; }
        public bool Overflowed { get; private set; }
        public IReadOnlyList<InventoryPriceAdjustment> Adjustments => adjustments;
        public bool HasAdjustments => adjustments.Count > 0;
        /// <summary>True when the adjustments changed the price of one item.</summary>
        public bool IsAdjusted => UnitPrice != UnitBase;
        /// <summary>Why the trade isn't allowed, or null.</summary>
        public string BlockReason { get; private set; }
        public bool IsBlocked => BlockReason != null;

        /// <summary>Adds a percentage of the base price (−45 is 45% less).</summary>
        public void AddPercent(string label, float percent, string source = null)
        {
            if (float.IsNaN(percent) || float.IsInfinity(percent) || Math.Abs(percent) < 0.0001f) return;
            decimal value = Math.Round((decimal)percent, 4);
            percentTotal += value;
            decimal effect = UnitBase * value / 100m;
            exact.Add(effect);
            adjustments.Add(new InventoryPriceAdjustment(label, source, (float)value, 0, (long)Math.Round(effect, MidpointRounding.AwayFromZero)));
            Resolve();
        }

        /// <summary>Adds a flat amount to the price of one item.</summary>
        public void AddFlat(string label, long amount, string source = null)
        {
            if (amount == 0) return;
            flatTotal = checked(flatTotal + amount);
            exact.Add(amount);
            adjustments.Add(new InventoryPriceAdjustment(label, source, 0f, amount, amount));
            Resolve();
        }

        /// <summary>Stops the trade. The first reason given is kept.</summary>
        public void Block(string reason)
        {
            if (BlockReason == null) BlockReason = string.IsNullOrEmpty(reason) ? "Unavailable" : reason;
        }

        private void Resolve()
        {
            decimal unit = UnitBase * (1m + percentTotal / 100m) + flatTotal;
            if (unit < 0m) unit = 0m;
            decimal rounded = Direction == InventoryPriceDirection.Sell ? Math.Floor(unit) : Math.Ceiling(unit);
            long price = rounded > long.MaxValue ? long.MaxValue : (long)rounded;
            if (Direction != InventoryPriceDirection.Sell && UnitBase > 0 && price < 1) price = 1;
            UnitPrice = price;
            ShareOutRounding();
            try
            {
                Total = checked(price * Quantity);
                Overflowed = false;
            }
            catch (OverflowException)
            {
                Total = 0;
                Overflowed = true;
            }
        }

        // The breakdown's lines add up exactly to the price: each line starts rounded down, and the coins left over go to the
        // lines closest to rounding up (largest remainder). Anything the clamps take (a price floored at 0, or kept at 1) goes
        // to the last line.
        private void ShareOutRounding()
        {
            if (adjustments.Count == 0) return;
            long target = UnitPrice - UnitBase;
            var amounts = new long[adjustments.Count];
            long sum = 0;
            for (int i = 0; i < amounts.Length; i++)
            {
                amounts[i] = (long)Math.Floor(exact[i]);
                sum += amounts[i];
            }
            long left = target - sum;
            if (left > 0 && left <= amounts.Length)
            {
                var order = new List<int>();
                for (int i = 0; i < amounts.Length; i++) order.Add(i);
                order.Sort((a, b) =>
                {
                    int byRemainder = (exact[b] - Math.Floor(exact[b])).CompareTo(exact[a] - Math.Floor(exact[a]));
                    return byRemainder != 0 ? byRemainder : a.CompareTo(b);
                });
                for (int i = 0; i < left; i++) amounts[order[i]]++;
            }
            else if (left != 0) amounts[amounts.Length - 1] += left;
            for (int i = 0; i < amounts.Length; i++)
            {
                InventoryPriceAdjustment value = adjustments[i];
                adjustments[i] = new InventoryPriceAdjustment(value.Label, value.Source, value.Percent, value.Flat, amounts[i]);
            }
        }
    }

    /// <summary>
    /// Runs the price modifiers. <see cref="InventoryVendor"/> calls it; nothing else should work out a vendor price.
    /// </summary>
    public static class InventoryVendorPricing
    {
        private static readonly List<IInventoryPriceModifier> globals = new List<IInventoryPriceModifier>();

        // Play mode without a domain reload keeps statics: modifiers register again when their objects enable.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => globals.Clear();

        /// <summary>Adds a modifier that applies to every vendor. Adding the same one twice does nothing.</summary>
        public static void RegisterGlobal(IInventoryPriceModifier modifier)
        {
            if (modifier != null && !globals.Contains(modifier)) globals.Add(modifier);
        }

        public static void UnregisterGlobal(IInventoryPriceModifier modifier) => globals.Remove(modifier);

        /// <summary>Works out a quote from a base price and the given modifiers (plus the global ones), lowest order first.</summary>
        public static InventoryPriceQuote Quote(in InventoryPriceQuery query, long unitBase, IEnumerable<IInventoryPriceModifier> modifiers)
        {
            var quote = new InventoryPriceQuote(query.Direction, query.CurrencyId, unitBase, query.Quantity);
            // Buyback returns what the player was paid; it never goes through modifiers (SH-D2).
            if (query.Direction == InventoryPriceDirection.Buyback) return quote;

            var ordered = new List<IInventoryPriceModifier>();
            if (modifiers != null) foreach (IInventoryPriceModifier modifier in modifiers) if (modifier != null && !ordered.Contains(modifier)) ordered.Add(modifier);
            foreach (IInventoryPriceModifier modifier in globals) if (modifier != null && !ordered.Contains(modifier)) ordered.Add(modifier);
            // Stable sort: equal orders keep the order they were given in.
            var indexed = new List<KeyValuePair<int, IInventoryPriceModifier>>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++) indexed.Add(new KeyValuePair<int, IInventoryPriceModifier>(i, ordered[i]));
            indexed.Sort((a, b) =>
            {
                int byOrder = a.Value.Order.CompareTo(b.Value.Order);
                return byOrder != 0 ? byOrder : a.Key.CompareTo(b.Key);
            });
            foreach (KeyValuePair<int, IInventoryPriceModifier> pair in indexed) pair.Value.Apply(in query, quote);
            return quote;
        }
    }
}
