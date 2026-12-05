using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryLootEntryKind
    {
        Item,
        Currency
    }

    /// <summary>The ledger IDs of the four built-in demo currencies, which older loot and saves name by enum.</summary>
    public static class InventoryLegacyCurrencyIds
    {
        public const string Gold = "malbers.v3.currency.gold";
        public const string Silver = "malbers.v3.currency.silver";
        public const string Bronze = "malbers.v3.currency.bronze";
        public const string GuildToken = "malbers.v3.currency.guild-token";

        public static string For(InventoryCurrency currency)
        {
            switch (currency)
            {
                case InventoryCurrency.Silver: return Silver;
                case InventoryCurrency.Bronze: return Bronze;
                case InventoryCurrency.GuildToken: return GuildToken;
                default: return Gold;
            }
        }

        /// <summary>The enum for a ledger ID, when it is one of the four built-in currencies.</summary>
        public static bool TryGetLegacy(string currencyId, out InventoryCurrency currency)
        {
            switch (currencyId)
            {
                case Gold: currency = InventoryCurrency.Gold; return true;
                case Silver: currency = InventoryCurrency.Silver; return true;
                case Bronze: currency = InventoryCurrency.Bronze; return true;
                case GuildToken: currency = InventoryCurrency.GuildToken; return true;
                default: currency = InventoryCurrency.Gold; return false;
            }
        }
    }

    public sealed class InventoryLootEntry
    {
        public InventoryLootEntry(InventoryItemDefinition item, int quantity)
            : this(item, quantity, null)
        {
        }

        /// <summary>An item carrying rolled upgrades (enhancement, a gem, an enchantment). Taken as its own instance.</summary>
        public InventoryLootEntry(InventoryItemDefinition item, int quantity, InventoryItemModifications modifications)
        {
            Kind = InventoryLootEntryKind.Item;
            Item = item;
            Quantity = Math.Max(0, quantity);
            Modifications = InventoryItemModifications.OrNone(modifications);
            CurrencyId = string.Empty;
        }

        /// <summary>One of the four built-in currencies, by enum. Kept for older code; new loot uses a currency ID.</summary>
        public InventoryLootEntry(InventoryCurrency currency, int quantity)
            : this(InventoryLegacyCurrencyIds.For(currency), quantity, null)
        {
            IsLegacyCurrency = true;
        }

        public InventoryLootEntry(InventoryCurrencyDefinition currency, int quantity)
            : this(currency != null ? currency.CurrencyId : string.Empty, quantity, currency)
        {
        }

        public InventoryLootEntry(string currencyId, int quantity, InventoryCurrencyDefinition definition = null)
        {
            Kind = InventoryLootEntryKind.Currency;
            CurrencyId = currencyId ?? string.Empty;
            CurrencyDefinition = definition;
            InventoryLegacyCurrencyIds.TryGetLegacy(CurrencyId, out InventoryCurrency legacy);
            Currency = legacy;
            Quantity = Math.Max(0, quantity);
            Modifications = InventoryItemModifications.None;
        }

        public InventoryLootEntryKind Kind { get; }
        public InventoryItemDefinition Item { get; }
        /// <summary>The built-in currency for this ID (Gold when the ID is not one of the four). Prefer <see cref="CurrencyId"/>.</summary>
        public InventoryCurrency Currency { get; }
        /// <summary>The ledger ID of a currency entry. Empty for items.</summary>
        public string CurrencyId { get; }
        /// <summary>The currency asset, when the loot was rolled from one. May be null for entries restored from a save.</summary>
        public InventoryCurrencyDefinition CurrencyDefinition { get; internal set; }
        /// <summary>Rolled upgrades on an item entry. Never null.</summary>
        public InventoryItemModifications Modifications { get; }
        public int Quantity { get; internal set; }
        public bool IsEmpty => Quantity <= 0;
        /// <summary>Made from the old currency enum, so a caller's own enum-to-ID mapping still applies.</summary>
        public bool IsLegacyCurrency { get; }
    }

    public readonly struct InventoryLootSnapshot
    {
        public InventoryLootSnapshot(
            InventoryLootEntryKind kind,
            string itemId,
            InventoryCurrency currency,
            int quantity)
            : this(kind, itemId, kind == InventoryLootEntryKind.Currency ? InventoryLegacyCurrencyIds.For(currency) : string.Empty, quantity, null)
        {
        }

        public InventoryLootSnapshot(
            InventoryLootEntryKind kind,
            string itemId,
            string currencyId,
            int quantity,
            InventoryItemModifications modifications)
        {
            Kind = kind;
            ItemId = itemId;
            CurrencyId = currencyId ?? string.Empty;
            InventoryLegacyCurrencyIds.TryGetLegacy(CurrencyId, out InventoryCurrency legacy);
            Currency = legacy;
            Quantity = quantity;
            Modifications = InventoryItemModifications.OrNone(modifications);
        }

        public InventoryLootEntryKind Kind { get; }
        public string ItemId { get; }
        public InventoryCurrency Currency { get; }
        public string CurrencyId { get; }
        public int Quantity { get; }
        public InventoryItemModifications Modifications { get; }
    }

    public sealed class InventoryLootCollection
    {
        private readonly List<InventoryLootEntry> entries = new List<InventoryLootEntry>();

        public event Action Changed;

        public IReadOnlyList<InventoryLootEntry> Entries => entries;
        public bool IsEmpty => entries.TrueForAll(entry => entry.IsEmpty);

        /// <summary>How many entries still have something in them.</summary>
        public int RemainingCount
        {
            get
            {
                int count = 0;
                foreach (InventoryLootEntry entry in entries) if (!entry.IsEmpty) count++;
                return count;
            }
        }

        /// <summary>The rarest item left, or null when only currency (or nothing) is left.</summary>
        public InventoryItemRarity? BestRarity
        {
            get
            {
                InventoryItemRarity? best = null;
                foreach (InventoryLootEntry entry in entries)
                    if (!entry.IsEmpty && entry.Item != null && (best == null || entry.Item.Rarity > best.Value)) best = entry.Item.Rarity;
                return best;
            }
        }

        public void SetEntries(IEnumerable<InventoryLootEntry> lootEntries)
        {
            entries.Clear();
            if (lootEntries != null)
            {
                foreach (InventoryLootEntry entry in lootEntries)
                {
                    if (entry != null && !entry.IsEmpty)
                    {
                        entries.Add(entry);
                    }
                }
            }

            Changed?.Invoke();
        }

        public InventoryOperationResult Take(
            int index,
            InventoryContainer inventory,
            InventoryCurrencyWallet wallet)
        {
            if (index < 0 || index >= entries.Count || entries[index].IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Loot entry is unavailable.");
            }

            InventoryLootEntry entry = entries[index];
            int taken;
            if (entry.Kind == InventoryLootEntryKind.Currency)
            {
                if (wallet == null || !InventoryLegacyCurrencyIds.TryGetLegacy(entry.CurrencyId, out InventoryCurrency legacy) ||
                    !wallet.Add(legacy, entry.Quantity))
                {
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Currency could not be collected.");
                }

                taken = entry.Quantity;
            }
            else
            {
                InventoryOperationResult result = TakeItem(entry, inventory);
                if (!result.Succeeded)
                {
                    return result;
                }

                taken = result.QuantityChanged;
            }

            entry.Quantity -= taken;
            Changed?.Invoke();
            return InventoryOperationResult.Success(taken);
        }

        public InventoryOperationResult TakeAll(InventoryContainer inventory, InventoryCurrencyWallet wallet)
        {
            int totalTaken = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                InventoryOperationResult result = Take(i, inventory, wallet);
                if (result.Succeeded)
                {
                    totalTaken += result.QuantityChanged;
                }
            }

            return totalTaken > 0
                ? InventoryOperationResult.Success(totalTaken)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No loot could be collected.");
        }

        public InventoryOperationResult Take(
            int index,
            InventoryContainer inventory,
            InventoryCurrencyLedger wallet,
            Func<InventoryCurrency, string> currencyIdResolver)
        {
            if (index < 0 || index >= entries.Count || entries[index].IsEmpty)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Loot entry is unavailable.");
            }

            InventoryLootEntry entry = entries[index];
            if (entry.Kind != InventoryLootEntryKind.Currency)
            {
                return Take(index, inventory, (InventoryCurrencyWallet)null);
            }

            string mapped = entry.IsLegacyCurrency ? currencyIdResolver?.Invoke(entry.Currency) : null;
            string currencyId = !string.IsNullOrEmpty(mapped) ? mapped : entry.CurrencyId;
            if (wallet == null || string.IsNullOrWhiteSpace(currencyId) ||
                !wallet.Add(currencyId, entry.Quantity, "Loot collected"))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Currency could not be collected.");
            }

            int taken = entry.Quantity;
            entry.Quantity = 0;
            Changed?.Invoke();
            return InventoryOperationResult.Success(taken);
        }

        public InventoryOperationResult TakeAll(
            InventoryContainer inventory,
            InventoryCurrencyLedger wallet,
            Func<InventoryCurrency, string> currencyIdResolver)
        {
            int totalTaken = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                InventoryOperationResult result = Take(i, inventory, wallet, currencyIdResolver);
                if (result.Succeeded)
                {
                    totalTaken += result.QuantityChanged;
                }
            }

            return totalTaken > 0
                ? InventoryOperationResult.Success(totalTaken)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No loot could be collected.");
        }

        // An upgraded item is its own instance, so it goes in as one (keeping its upgrades); plain items stack as usual.
        private static InventoryOperationResult TakeItem(InventoryLootEntry entry, InventoryContainer inventory)
        {
            if (inventory == null || entry.Item == null)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Loot item is invalid.");
            }

            if (entry.Modifications.IsEmpty || entry.Item.Stackable)
            {
                return inventory.Add(entry.Item, entry.Quantity);
            }

            int added = 0;
            InventoryOperationResult last = InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Nothing was taken.");
            for (int i = 0; i < entry.Quantity; i++)
            {
                last = inventory.TryInsertExisting(new InventoryItemState(entry.Item, 1, entry.Item.MaxDurability, 0,
                    Guid.NewGuid().ToString("N"), entry.Modifications), out _);
                if (!last.Succeeded) break;
                added++;
            }

            return added > 0 ? InventoryOperationResult.Success(added) : last;
        }

        public void DiscardAll()
        {
            foreach (InventoryLootEntry entry in entries)
            {
                entry.Quantity = 0;
            }

            Changed?.Invoke();
        }

        public IEnumerable<InventoryLootSnapshot> Capture()
        {
            foreach (InventoryLootEntry entry in entries)
            {
                if (!entry.IsEmpty)
                {
                    yield return new InventoryLootSnapshot(
                        entry.Kind, entry.Item?.ItemId, entry.CurrencyId, entry.Quantity, entry.Modifications);
                }
            }
        }

        public bool TryRestore(
            IEnumerable<InventoryLootSnapshot> snapshots,
            InventoryItemCatalog catalog,
            out string error)
        {
            var restored = new List<InventoryLootEntry>();
            foreach (InventoryLootSnapshot snapshot in snapshots ?? Array.Empty<InventoryLootSnapshot>())
            {
                if (snapshot.Quantity <= 0)
                {
                    error = "Loot data contains an invalid quantity.";
                    return false;
                }

                if (snapshot.Kind == InventoryLootEntryKind.Currency)
                {
                    restored.Add(new InventoryLootEntry(snapshot.CurrencyId, snapshot.Quantity, FindCurrency(snapshot.CurrencyId)));
                }
                else if (catalog != null && catalog.TryGet(snapshot.ItemId, out InventoryItemDefinition item))
                {
                    restored.Add(new InventoryLootEntry(item, snapshot.Quantity, snapshot.Modifications));
                }
                else
                {
                    error = $"Loot data references unknown item ID '{snapshot.ItemId}'.";
                    return false;
                }
            }

            entries.Clear();
            entries.AddRange(restored);
            error = string.Empty;
            Changed?.Invoke();
            return true;
        }

        /// <summary>A currency asset by ID from the enabled wallets, so restored rows keep their icon and name.</summary>
        public static InventoryCurrencyDefinition FindCurrency(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId)) return null;
            foreach (InventoryCurrencyAccount account in InventoryCurrencyAccount.All)
            {
                if (account == null) continue;
                foreach (InventoryCurrencyDefinition currency in account.Currencies)
                    if (currency != null && currency.CurrencyId == currencyId) return currency;
            }
            return null;
        }
    }
}
