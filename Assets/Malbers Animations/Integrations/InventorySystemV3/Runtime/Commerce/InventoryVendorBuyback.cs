using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Something the player sold to a vendor and can buy back: the exact item, and what they were paid.</summary>
    public sealed class InventoryBuybackRecord
    {
        public InventoryBuybackRecord(InventoryItemState item, string currencyId, long unitPaid, long soldAtUtcTicks)
        {
            Item = item;
            CurrencyId = currencyId ?? string.Empty;
            UnitPaid = Math.Max(0, unitPaid);
            SoldAtUtcTicks = soldAtUtcTicks;
        }

        /// <summary>The item exactly as sold: instance ID, durability, enhancement, gems, runes, enchantment.</summary>
        public InventoryItemState Item { get; }
        public int Quantity => Item.Quantity;
        public string CurrencyId { get; }
        /// <summary>What the vendor paid for one item. Buying back costs the same (SH-D2).</summary>
        public long UnitPaid { get; }
        /// <summary>What buying all of it back costs. Zero when that would overflow (the record can't be bought back).</summary>
        public long TotalPaid
        {
            get
            {
                try { return checked(UnitPaid * Quantity); }
                catch (OverflowException) { return 0; }
            }
        }
        /// <summary>When it was sold, in UTC ticks (for "sold 2 min ago").</summary>
        public long SoldAtUtcTicks { get; }
    }

    [Serializable]
    public sealed class InventoryBuybackSaveData
    {
        public InventorySlotSaveData item = new InventorySlotSaveData();
        public string currencyId;
        public long unitPaid;
        public long soldAtUtcTicks;
    }

    /// <summary>
    /// A vendor's buyback list: the most recent sales, newest first, capped (oldest dropped first). Pure data; the
    /// vendor does the trading and saving.
    /// </summary>
    public sealed class InventoryVendorBuyback
    {
        public const int DefaultCapacity = 10;
        private readonly List<InventoryBuybackRecord> records = new List<InventoryBuybackRecord>();

        public InventoryVendorBuyback(int capacity = DefaultCapacity) => Capacity = Math.Max(1, capacity);

        public event Action Changed;
        public int Capacity { get; }
        public int Count => records.Count;
        /// <summary>Newest first.</summary>
        public IReadOnlyList<InventoryBuybackRecord> Records => records;
        public InventoryBuybackRecord Get(int index) => index >= 0 && index < records.Count ? records[index] : null;

        public void Add(InventoryBuybackRecord record)
        {
            if (record == null || record.Item.IsEmpty) return;
            records.Insert(0, record);
            while (records.Count > Capacity) records.RemoveAt(records.Count - 1);
            Changed?.Invoke();
        }

        public bool RemoveAt(int index)
        {
            if (index < 0 || index >= records.Count) return false;
            records.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            if (records.Count == 0) return;
            records.Clear();
            Changed?.Invoke();
        }

        public List<InventoryBuybackSaveData> Capture()
        {
            var data = new List<InventoryBuybackSaveData>(records.Count);
            foreach (InventoryBuybackRecord record in records)
            {
                InventoryItemState item = record.Item;
                data.Add(new InventoryBuybackSaveData
                {
                    item = new InventorySlotSaveData
                    {
                        slotIndex = -1,
                        itemId = item.Definition.ItemId,
                        quantity = item.Quantity,
                        durability = item.Durability,
                        acquiredOrder = item.AcquiredOrder,
                        instanceId = item.InstanceId,
                        enhancementLevel = item.Modifications.EnhancementLevel,
                        gemIds = new List<string>(item.Modifications.GemIds),
                        runeIds = new List<string>(item.Modifications.RuneIds),
                        enchantmentId = item.Modifications.EnchantmentId,
                        enchantmentUses = item.Modifications.EnchantmentUsesRemaining
                    },
                    currencyId = record.CurrencyId,
                    unitPaid = record.UnitPaid,
                    soldAtUtcTicks = record.SoldAtUtcTicks
                });
            }
            return data;
        }

        /// <summary>Checks saved records without changing anything. Null or empty is valid (older saves have none).</summary>
        public bool CanRestore(IReadOnlyList<InventoryBuybackSaveData> saved, InventoryItemCatalog catalog, out string error) =>
            TryBuild(saved, catalog, out _, out error);

        public bool Restore(IReadOnlyList<InventoryBuybackSaveData> saved, InventoryItemCatalog catalog, bool notify = true)
        {
            if (!TryBuild(saved, catalog, out List<InventoryBuybackRecord> built, out _)) return false;
            records.Clear();
            records.AddRange(built);
            if (notify) Changed?.Invoke();
            return true;
        }

        private bool TryBuild(IReadOnlyList<InventoryBuybackSaveData> saved, InventoryItemCatalog catalog,
            out List<InventoryBuybackRecord> built, out string error)
        {
            built = new List<InventoryBuybackRecord>();
            error = null;
            if (saved == null) return true;
            foreach (InventoryBuybackSaveData entry in saved)
            {
                if (built.Count >= Capacity) break;
                if (entry?.item == null || string.IsNullOrEmpty(entry.item.itemId) || entry.item.quantity <= 0 || entry.unitPaid < 0)
                {
                    error = "A buyback record is incomplete.";
                    return false;
                }
                if (catalog == null || !catalog.TryGet(entry.item.itemId, out InventoryItemDefinition definition))
                {
                    error = $"Buyback item '{entry.item.itemId}' is not in the item catalog.";
                    return false;
                }
                if (!definition.Stackable && (entry.item.quantity != 1 || string.IsNullOrEmpty(entry.item.instanceId)))
                {
                    error = $"Buyback item '{entry.item.itemId}' is unique but has no single instance.";
                    return false;
                }
                var modifications = new InventoryItemModifications(entry.item.enhancementLevel, entry.item.gemIds, entry.item.runeIds,
                    entry.item.enchantmentId, entry.item.enchantmentUses);
                var state = new InventoryItemState(definition, entry.item.quantity, entry.item.durability, entry.item.acquiredOrder,
                    entry.item.instanceId, modifications.IsEmpty ? InventoryItemModifications.None : modifications);
                built.Add(new InventoryBuybackRecord(state, entry.currencyId, entry.unitPaid, entry.soldAtUtcTicks));
            }
            return true;
        }
    }
}
