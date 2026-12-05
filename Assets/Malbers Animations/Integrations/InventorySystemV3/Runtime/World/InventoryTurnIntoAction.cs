using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that turns the used item into another: a drunk potion leaves an Empty Bottle, an Unidentified Sword
    /// becomes a random sword (a loot table). When the last one is used, the new item takes its slot. With Keep upgrades, a
    /// piece of gear keeps its wear, enhancement, gems, runes and enchantment where the new item can take them.
    /// The item must be consume on use (the old one goes as the new one arrives).
    /// </summary>
    [CreateAssetMenu(fileName = "Turn Into", menuName = "Malbers/Inventory V3/Actions/Turn Into", order = 66)]
    public sealed class InventoryTurnIntoAction : InventoryItemAction
    {
        [Tooltip("What it becomes.")]
        [SerializeField] private InventoryItemDefinition result;
        [InventoryShowIf(nameof(result))]
        [SerializeField, Min(1)] private int quantity = 1;
        [Tooltip("Or: roll this table and become the first item it gives (an Unidentified Sword).")]
        [InventoryShowIf(nameof(result), InventoryShowWhen.NotSet)]
        [SerializeField] private InventoryLootTable lootTable;
        [Tooltip("Gear only: keep wear, enhancement, gems, runes and enchantment where the new item can take them.")]
        [SerializeField] private bool keepUpgrades;

        public InventoryItemDefinition Result => result;
        public InventoryLootTable LootTable => lootTable;
        public bool KeepUpgrades => keepUpgrades;

        public override string Description => result != null
            ? InventoryLocalization.Format("inventory-v3.action.turn", "Turns into {0}.", quantity > 1 ? $"{quantity} {result.DisplayName}" : result.DisplayName)
            : lootTable != null
                ? InventoryLocalization.Format("inventory-v3.action.turn.roll", "Turns into something from {0}.", lootTable.name)
                : InventoryLocalization.Get("inventory-v3.action.turn.none", "Turns into another item (choose one).");

        public override string SetupProblem => result == null && lootTable == null ? "Choose what it turns into." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (result == null && lootTable == null) { reason = "Choose what it turns into."; return false; }
            if (context.Item != null && !context.Item.ConsumeOnUse) { reason = "Turn into needs the item to be Consume on use."; return false; }
            InventoryContainer bag = context.Inventory;
            if (bag == null) { reason = "There's no bag."; return false; }
            if (result == null) { reason = string.Empty; return true; }

            InventoryContainer copy = bag.CreateWorkingCopy();
            InventoryOperationResult placed = context.Outcome.WillFreeSlot && context.SlotIndex >= 0
                ? copy.ReplaceAt(context.SlotIndex, NewState(context, result, Quantity(result), out _))
                : copy.Add(result, Quantity(result));
            if (placed.Succeeded && placed.QuantityChanged >= Quantity(result)) { reason = string.Empty; return true; }
            reason = placed.Code == InventoryOperationCode.TooHeavy
                ? InventoryLocalization.Get("inventory-v3.action.turn.heavy", "Too heavy to carry what it becomes")
                : InventoryLocalization.Format("inventory-v3.action.turn.room", "Not enough room for {0}", result.DisplayName);
            return false;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventoryContainer bag = context.Inventory;
            if (bag == null || context.Item == null) return;
            InventoryItemDefinition becomes = result;
            int count = result != null ? Quantity(result) : 0;
            InventoryItemModifications rolledMods = InventoryItemModifications.None;
            if (becomes == null && lootTable != null)
            {
                InventoryLootRoll first = lootTable.RollForPlayer(UnityEngine.Random.Range(int.MinValue, int.MaxValue))
                    .FirstOrDefault(roll => !roll.IsCurrency && roll.Item != null && roll.Quantity > 0);
                if (first.Item == null) return;
                becomes = first.Item;
                count = Math.Min(first.Quantity, becomes.StackLimit);
                rolledMods = first.Modifications;
            }
            if (becomes == null) return;

            InventoryItemState state = NewState(context, becomes, count, out List<string> lost, rolledMods);
            bool inPlace = context.Outcome.WillFreeSlot && context.SlotIndex >= 0 &&
                           bag.ReplaceAt(context.SlotIndex, state).Succeeded;
            if (inPlace) context.Outcome.MarkReplaced();
            else
            {
                InventoryOperationResult added = state.Definition.Stackable || state.Modifications.IsEmpty
                    ? bag.Add(becomes, count)
                    : bag.TryInsertExisting(state, out _);
                if (!added.Succeeded)
                {
                    // Only a loot roll can get here (fixed results are checked first): it lands at the player's feet.
                    Transform player = InventoryLootRuntime.PlayerTransform;
                    InventoryLootDeliveryService.DropOne(new InventoryLootRoll(becomes, count, state.Modifications),
                        player != null ? player.position : context.Actor != null ? context.Actor.transform.position : Vector3.zero, context.Actor);
                    context.Outcome.AddProblem(InventoryLocalization.Format("inventory-v3.action.give.dropped", "{0} {1} dropped at your feet: bag full", count, becomes.DisplayName));
                }
            }
            context.Outcome.AddReward($"{context.Item.DisplayName} → {(count > 1 ? count + " " : string.Empty)}{becomes.DisplayName}");
            if (lost.Count > 0)
                context.Outcome.AddProblem(InventoryLocalization.Format("inventory-v3.action.turn.lost", "Lost: {0}", string.Join(", ", lost)));
        }

        private int Quantity(InventoryItemDefinition item) => Mathf.Clamp(quantity, 1, item.StackLimit);

        /// <summary>The new item's state: full durability and its starting upgrades, or (Keep upgrades) the old item's where they fit.</summary>
        private InventoryItemState NewState(in InventoryItemActionContext context, InventoryItemDefinition becomes, int count, out List<string> lost,
            InventoryItemModifications rolled = null)
        {
            lost = new List<string>();
            InventorySlotState old = context.Slot;
            InventoryItemModifications mods = rolled != null && !rolled.IsEmpty ? rolled : becomes.StartingModifications;
            int durability = becomes.MaxDurability;
            if (keepUpgrades && old != null && !old.IsEmpty && !becomes.Stackable && !old.Definition.Stackable)
            {
                if (old.Definition.UsesDurability && becomes.UsesDurability && old.Definition.MaxDurability > 0)
                    durability = Mathf.RoundToInt(becomes.MaxDurability * (old.Durability / (float)old.Definition.MaxDurability));
                mods = Carry(old.Modifications, becomes, mods, lost);
            }
            return new InventoryItemState(becomes, count, durability, 0,
                becomes.Stackable ? string.Empty : Guid.NewGuid().ToString("N"), becomes.Stackable ? InventoryItemModifications.None : mods);
        }

        private static InventoryItemModifications Carry(InventoryItemModifications from, InventoryItemDefinition to, InventoryItemModifications fallback,
            List<string> lost)
        {
            from = InventoryItemModifications.OrNone(from);
            if (from.IsEmpty) return fallback;
            int level = Math.Min(from.EnhancementLevel, to.MaxEnhancementLevel);
            if (level < from.EnhancementLevel) lost.Add("+" + from.EnhancementLevel);
            var gems = from.GemIds.Take(to.SocketCount).ToList();
            if (from.GemIds.Skip(to.SocketCount).Any(id => !string.IsNullOrEmpty(id))) lost.Add("gems");
            var runes = from.RuneIds.Take(to.RuneSlotCount).ToList();
            if (from.RuneIds.Count > to.RuneSlotCount) lost.Add("runes");
            string enchantment = from.HasEnchantment && to.CanEnchant ? from.EnchantmentId : fallback.EnchantmentId;
            int uses = from.HasEnchantment && to.CanEnchant ? from.EnchantmentUsesRemaining : fallback.EnchantmentUsesRemaining;
            if (from.HasEnchantment && !to.CanEnchant) lost.Add("enchantment");
            return new InventoryItemModifications(level, gems, runes, enchantment, uses);
        }

#if UNITY_EDITOR
        public void EditorSet(InventoryItemDefinition becomes, int count = 1, bool keep = false, InventoryLootTable table = null)
        {
            result = becomes;
            quantity = Math.Max(1, count);
            keepUpgrades = keep;
            lootTable = table;
        }
#endif
    }
}
