using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Why the ammo a weapon fires changed.</summary>
    public enum InventoryAmmoSwitchReason
    {
        /// <summary>The player chose it (Nock, Next ammo).</summary>
        Chosen,
        /// <summary>The chosen ammo ran out, so the next ammo of the same kind in the bag took over.</summary>
        RanOut,
        /// <summary>Loaded from a save.</summary>
        Restored
    }

    /// <summary>
    /// Which ammo item a ranged weapon fires, per kind of ammo. The player chooses (Nock, Next ammo); with no choice,
    /// or when the choice runs out, the first ammo of that kind in the bag is used, in bag order. Choosing never moves
    /// or changes any item: the bag stays the only record of how many arrows there are.
    /// </summary>
    public sealed class InventoryAmmoSelection
    {
        private readonly InventoryContainer container;
        private readonly Dictionary<InventoryAmmoType, InventoryItemDefinition> chosen = new Dictionary<InventoryAmmoType, InventoryItemDefinition>();
        private readonly Dictionary<InventoryAmmoType, InventoryItemDefinition> lastActive = new Dictionary<InventoryAmmoType, InventoryItemDefinition>();
        private readonly List<InventoryAmmoType> scratch = new List<InventoryAmmoType>();

        /// <summary>Raised when the ammo a kind fires changes: the kind, the new ammo (null when none is left), and why.</summary>
        public event Action<InventoryAmmoType, InventoryItemDefinition, InventoryAmmoSwitchReason> ActiveChanged;

        public InventoryAmmoSelection(InventoryContainer bag)
        {
            container = bag;
            if (container != null) container.Changed += HandleBagChanged;
        }

        /// <summary>Stops listening to the bag.</summary>
        public void Dispose()
        {
            if (container != null) container.Changed -= HandleBagChanged;
        }

        /// <summary>The ammo items of a kind in the bag, once each, in bag order.</summary>
        public List<InventoryItemDefinition> Matching(InventoryAmmoType type)
        {
            var result = new List<InventoryItemDefinition>();
            if (type == null || container == null) return result;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty || slot.Definition.AmmoType != type || result.Contains(slot.Definition)) continue;
                result.Add(slot.Definition);
            }
            return result;
        }

        /// <summary>The ammo a weapon of this kind fires now: the chosen one while any is left, else the first in the bag. Null when there is none.</summary>
        public InventoryItemDefinition GetActive(InventoryAmmoType type)
        {
            if (type == null || container == null) return null;
            if (chosen.TryGetValue(type, out InventoryItemDefinition item) && item != null && container.GetTotalQuantity(item.ItemId) > 0) return item;
            // The first of its kind in bag order (no list: the HUD asks every frame).
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot != null && !slot.IsEmpty && slot.Definition.AmmoType == type) return slot.Definition;
            }
            return null;
        }

        /// <summary>How many of the active ammo are in the bag.</summary>
        public int CountActive(InventoryAmmoType type)
        {
            InventoryItemDefinition active = GetActive(type);
            return active != null ? container.GetTotalQuantity(active.ItemId) : 0;
        }

        /// <summary>How many of every ammo of this kind are in the bag.</summary>
        public int CountAll(InventoryAmmoType type)
        {
            int total = 0;
            foreach (InventoryItemDefinition item in Matching(type)) total += container.GetTotalQuantity(item.ItemId);
            return total;
        }

        /// <summary>True when this is the ammo its kind fires now.</summary>
        public bool IsActive(InventoryItemDefinition item) => item != null && item.AmmoType != null && GetActive(item.AmmoType) == item;

        /// <summary>The player chooses this ammo for its kind (Nock). False when it isn't ammo or none is in the bag.</summary>
        public bool SetActive(InventoryItemDefinition item) => SetActive(item, InventoryAmmoSwitchReason.Chosen);

        private bool SetActive(InventoryItemDefinition item, InventoryAmmoSwitchReason reason)
        {
            if (item == null || item.AmmoType == null || container == null || container.GetTotalQuantity(item.ItemId) <= 0) return false;
            chosen[item.AmmoType] = item;
            Publish(item.AmmoType, reason);
            return true;
        }

        /// <summary>Switches a kind to its next ammo in the bag (Next ammo). Returns the new ammo, or null when there is none.</summary>
        public InventoryItemDefinition Next(InventoryAmmoType type)
        {
            List<InventoryItemDefinition> matching = Matching(type);
            if (matching.Count == 0) return null;
            int index = matching.IndexOf(GetActive(type));
            InventoryItemDefinition next = matching[(index + 1) % matching.Count];
            SetActive(next, InventoryAmmoSwitchReason.Chosen);
            return next;
        }

        /// <summary>The chosen ammo item IDs, for saving.</summary>
        public List<string> Capture()
        {
            var ids = new List<string>();
            foreach (KeyValuePair<InventoryAmmoType, InventoryItemDefinition> pair in chosen)
                if (pair.Key != null && pair.Value != null) ids.Add(pair.Value.ItemId);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Restores the chosen ammo from saved item IDs. Unknown or non-ammo IDs are skipped.</summary>
        public void Restore(IEnumerable<string> itemIds, InventoryItemCatalog catalog)
        {
            chosen.Clear();
            if (itemIds != null && catalog != null)
                foreach (string id in itemIds)
                    if (!string.IsNullOrEmpty(id) && catalog.TryGet(id, out InventoryItemDefinition item) && item.AmmoType != null)
                        chosen[item.AmmoType] = item;
            scratch.Clear();
            scratch.AddRange(chosen.Keys);
            foreach (InventoryAmmoType type in lastActive.Keys) if (!scratch.Contains(type)) scratch.Add(type);
            foreach (InventoryAmmoType type in scratch) Publish(type, InventoryAmmoSwitchReason.Restored);
        }

        /// <summary>Starts watching a kind, so its ammo running out is announced even before anything was chosen.</summary>
        public void Track(InventoryAmmoType type)
        {
            if (type != null && !lastActive.ContainsKey(type)) lastActive[type] = GetActive(type);
        }

        private void Publish(InventoryAmmoType type, InventoryAmmoSwitchReason reason)
        {
            InventoryItemDefinition active = GetActive(type);
            lastActive[type] = active;
            ActiveChanged?.Invoke(type, active, reason);
        }

        // Ammo coming and going can change what a kind fires: announce it, and keep a switch made because the
        // chosen ammo ran out, so arrows picked up later don't take the choice back.
        private void HandleBagChanged()
        {
            scratch.Clear();
            scratch.AddRange(lastActive.Keys);
            foreach (InventoryAmmoType type in scratch)
            {
                InventoryItemDefinition before = lastActive[type];
                InventoryItemDefinition now = GetActive(type);
                if (now == before) continue;
                bool ranOut = before != null && container.GetTotalQuantity(before.ItemId) <= 0;
                if (ranOut && now != null) chosen[type] = now;
                lastActive[type] = now;
                ActiveChanged?.Invoke(type, now, ranOut ? InventoryAmmoSwitchReason.RanOut : InventoryAmmoSwitchReason.Chosen);
            }
        }
    }
}
