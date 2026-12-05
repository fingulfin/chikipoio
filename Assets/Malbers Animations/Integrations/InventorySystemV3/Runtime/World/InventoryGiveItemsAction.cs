using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that gives items: fixed rows (a supply crate gives 3 Iron Ore and 2 Bandage) and/or a loot table roll
    /// (currency rows pay the wallet, upgrades are kept). Fixed rows must fit or the use is refused, so the crate stays. A
    /// loot roll can't be checked in advance: whatever doesn't fit lands at the player's feet.
    /// </summary>
    [CreateAssetMenu(fileName = "Give Items", menuName = "Malbers/Inventory V3/Actions/Give Items", order = 65)]
    public sealed class InventoryGiveItemsAction : InventoryItemAction
    {
        [Tooltip("Always given. The use is refused when they don't fit.")]
        [SerializeField] private List<InventorySeedEntry> items = new List<InventorySeedEntry>();
        [Tooltip("Also rolled each use. What doesn't fit drops at the player's feet.")]
        [SerializeField] private InventoryLootTable lootTable;

        public IReadOnlyList<InventorySeedEntry> Items => items;
        public InventoryLootTable LootTable => lootTable;

        private IEnumerable<InventorySeedEntry> Rows => items.Where(row => row != null && row.Item != null);

        public override string Description
        {
            get
            {
                var parts = Rows.Select(row => $"{row.Quantity} {row.Item.DisplayName}").ToList();
                string given = parts.Count > 0 ? string.Join(", ", parts) : null;
                if (given != null && lootTable != null)
                    return InventoryLocalization.Format("inventory-v3.action.give.both", "Gives {0} and rolls {1}.", given, lootTable.name);
                if (given != null) return InventoryLocalization.Format("inventory-v3.action.give", "Gives {0}.", given);
                if (lootTable != null) return InventoryLocalization.Format("inventory-v3.action.give.roll", "Rolls {0}.", lootTable.name);
                return InventoryLocalization.Get("inventory-v3.action.give.none", "Gives nothing yet.");
            }
        }

        public override string SetupProblem => !Rows.Any() && lootTable == null ? "Add an item or a loot table." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (!Rows.Any() && lootTable == null) { reason = "Add an item or a loot table."; return false; }
            InventoryContainer bag = context.Inventory;
            if (bag == null) { reason = "There's no bag to put them in."; return false; }
            if (!Rows.Any()) { reason = string.Empty; return true; }

            // Try it on a copy of the bag, with the used item already gone when this use empties its slot.
            InventoryContainer copy = bag.CreateWorkingCopy();
            if (context.Outcome.WillFreeSlot && context.SlotIndex >= 0) copy.RemoveAt(context.SlotIndex, 1);
            int slotsShort = 0;
            bool tooHeavy = false;
            foreach (InventorySeedEntry row in Rows)
            {
                InventoryOperationResult added = copy.Add(row.Item, row.Quantity);
                int left = row.Quantity - (added.Succeeded ? added.QuantityChanged : 0);
                if (left <= 0) continue;
                if (added.Code == InventoryOperationCode.TooHeavy || copy.WeightAllowance(row.Item, left) < left) tooHeavy = true;
                else slotsShort += Mathf.CeilToInt(left / (float)row.Item.StackLimit);
            }
            if (tooHeavy)
            {
                reason = InventoryLocalization.Get("inventory-v3.action.give.heavy", "Too heavy to carry it all");
                return false;
            }
            if (slotsShort > 0)
            {
                reason = InventoryLocalization.Format("inventory-v3.action.give.room",
                    slotsShort == 1 ? "Not enough room: needs {0} free slot" : "Not enough room: needs {0} free slots", slotsShort);
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventoryContainer bag = context.Inventory;
            if (bag == null) return;
            foreach (InventorySeedEntry row in Rows)
            {
                InventoryOperationResult added = bag.Add(row.Item, row.Quantity);
                if (added.Succeeded) context.Outcome.AddReward($"+{added.QuantityChanged} {row.Item.DisplayName}");
            }
            if (lootTable != null) Deliver(context, lootTable.RollForPlayer(UnityEngine.Random.Range(int.MinValue, int.MaxValue)));
        }

        private static void Deliver(in InventoryItemActionContext context, IReadOnlyList<InventoryLootRoll> rolls)
        {
            InventoryContainer bag = context.Inventory;
            InventoryCurrencyLedger ledger = context.Services.Ledger;
            Transform player = InventoryLootRuntime.PlayerTransform;
            Vector3 feet = player != null ? player.position : context.Actor != null ? context.Actor.transform.position : Vector3.zero;
            var dropped = new Dictionary<string, int>();
            foreach (InventoryLootRoll roll in rolls)
            {
                if (roll.IsCurrency)
                {
                    if (roll.Currency == null || roll.Quantity <= 0) continue;
                    if (ledger != null && ledger.Add(roll.Currency.CurrencyId, roll.Quantity, context.Item != null ? context.Item.DisplayName : "Loot"))
                        context.Outcome.AddReward($"+{roll.Quantity:N0} {roll.Currency.DisplayName}");
                    else
                        InventoryLootDeliveryService.DropOne(roll, feet, context.Actor);
                    continue;
                }
                if (roll.Item == null || roll.Quantity <= 0) continue;
                int given = 0;
                if (roll.Modifications.IsEmpty || roll.Item.Stackable)
                {
                    InventoryOperationResult added = bag.Add(roll.Item, roll.Quantity);
                    given = added.Succeeded ? added.QuantityChanged : 0;
                }
                else
                {
                    for (int i = 0; i < roll.Quantity; i++)
                    {
                        InventoryOperationResult added = bag.TryInsertExisting(new InventoryItemState(roll.Item, 1, roll.Item.MaxDurability, 0,
                            Guid.NewGuid().ToString("N"), roll.Modifications), out _);
                        if (!added.Succeeded) break;
                        given++;
                    }
                }
                if (given > 0) context.Outcome.AddReward($"+{given} {Label(roll)}");
                int left = roll.Quantity - given;
                if (left <= 0) continue;
                InventoryLootDeliveryService.DropOne(new InventoryLootRoll(roll.Item, left, roll.Modifications), feet, context.Actor);
                dropped[roll.Item.DisplayName] = (dropped.TryGetValue(roll.Item.DisplayName, out int count) ? count : 0) + left;
            }
            foreach (KeyValuePair<string, int> pair in dropped)
                context.Outcome.AddProblem(InventoryLocalization.Format("inventory-v3.action.give.dropped", "{0} {1} dropped at your feet: bag full", pair.Value, pair.Key));
        }

        private static string Label(InventoryLootRoll roll)
        {
            string label = roll.Item.DisplayName;
            if (roll.Modifications.EnhancementLevel > 0) label += " +" + roll.Modifications.EnhancementLevel;
            return label;
        }

#if UNITY_EDITOR
        public void EditorSet(IEnumerable<InventorySeedEntry> rows, InventoryLootTable table = null)
        {
            items = new List<InventorySeedEntry>(rows ?? Array.Empty<InventorySeedEntry>());
            lootTable = table;
        }
#endif
    }
}
