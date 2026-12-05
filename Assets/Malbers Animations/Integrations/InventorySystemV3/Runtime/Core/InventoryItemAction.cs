using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// When an item's actions run. New phases are only ever added at the end, so saved items keep their meaning.
    /// Acquire: the item came into the bag (picked up, looted, bought, crafted, rewarded, taken from a chest).
    /// Sell, Buy, Craft: it was sold, bought, or crafted. Break: its durability ran out (Remove runs after it).
    /// Remove: it left the bag other than by being used, dropped or sold on purpose (deleted, broken, stored in a chest,
    /// taken by a quest). An equipped item that leaves the bag is always unequipped first, running its Unequip actions.
    /// </summary>
    public enum InventoryItemActionPhase { Use, Equip, Unequip, Drop, Remove, Acquire, Sell, Buy, Craft, Break }

    /// <summary>Why items came into or left the bag. Set with <see cref="InventoryChangeReasons.Begin"/>.</summary>
    public enum InventoryChangeReason
    {
        /// <summary>Not stated. Treated as an acquisition when items arrive.</summary>
        Other,
        WorldPickup,
        Loot,
        ChestWithdraw,
        ChestDeposit,
        Purchase,
        Sell,
        Craft,
        CraftConsume,
        QuestReward,
        QuestRemoval,
        Use,
        Drop,
        Delete,
        Break,
        /// <summary>Loading a save or setting up the starting items. Never an acquisition.</summary>
        Restore,
        /// <summary>Taken apart (salvage) or used to modify another item (a gem socketed).</summary>
        Consumed
    }

    /// <summary>One change to the bag: an item arrived (Quantity above 0) or left (below 0), and why.</summary>
    public readonly struct InventoryItemChange
    {
        public InventoryItemChange(InventoryItemDefinition item, int quantity, string instanceId, InventoryChangeReason reason)
        { Item = item; Quantity = quantity; InstanceId = instanceId ?? string.Empty; Reason = reason; }
        public InventoryItemDefinition Item { get; }
        public int Quantity { get; }
        /// <summary>The unique copy that arrived or left; empty for stackable items.</summary>
        public string InstanceId { get; }
        public InventoryChangeReason Reason { get; }
        public bool Added => Quantity > 0;

        /// <summary>True when an arrival counts as the player acquiring the item (not a load, not a return from equipping).</summary>
        public bool IsAcquisition => Quantity > 0 && Reason != InventoryChangeReason.Restore;
    }

    /// <summary>
    /// The reason for bag changes happening now. Wrap an operation so everything it adds or removes is tagged:
    /// <c>using (InventoryChangeReasons.Begin(InventoryChangeReason.Purchase)) { ... }</c>. Scopes nest; the innermost wins.
    /// </summary>
    public static class InventoryChangeReasons
    {
        private static readonly System.Collections.Generic.List<InventoryChangeReason> stack = new System.Collections.Generic.List<InventoryChangeReason>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => stack.Clear();

        public static InventoryChangeReason Current => stack.Count > 0 ? stack[stack.Count - 1] : InventoryChangeReason.Other;

        public static Scope Begin(InventoryChangeReason reason)
        {
            stack.Add(reason);
            return new Scope(stack.Count);
        }

        public readonly struct Scope : System.IDisposable
        {
            private readonly int depth;
            internal Scope(int depth) => this.depth = depth;

            public void Dispose()
            {
                if (depth > 0 && stack.Count >= depth) stack.RemoveRange(depth - 1, stack.Count - depth + 1);
            }
        }
    }
    public readonly struct InventoryItemActionContext
    {
        public InventoryItemActionContext(InventoryItemDefinition item, InventorySlotState slot,
            InventoryContainer inventory, int slotIndex, GameObject actor, InventoryRecipeBook recipeBook)
            : this(item, slot, inventory, slotIndex, actor, recipeBook, null, null) { }

        public InventoryItemActionContext(InventoryItemDefinition item, InventorySlotState slot,
            InventoryContainer inventory, int slotIndex, GameObject actor, InventoryRecipeBook recipeBook,
            InventoryActionServices services, InventoryActionOutcome outcome)
        {
            Item = item; Slot = slot; Inventory = inventory; SlotIndex = slotIndex; Actor = actor; RecipeBook = recipeBook;
            this.services = services;
            Outcome = outcome ?? new InventoryActionOutcome();
        }

        private readonly InventoryActionServices services;
        public InventoryItemDefinition Item { get; }
        public InventorySlotState Slot { get; }
        public InventoryContainer Inventory { get; }
        public int SlotIndex { get; }
        public GameObject Actor { get; }
        public InventoryRecipeBook RecipeBook { get; }
        /// <summary>The player's inventory, wallet and loadout, found on their own (never null).</summary>
        public InventoryActionServices Services => services ?? InventoryActionServices.For(null, Actor);
        /// <summary>What the actions report back to the use step (rewards, a replaced item, a target to choose).</summary>
        public InventoryActionOutcome Outcome { get; }
    }
    public abstract class InventoryItemAction : ScriptableObject
    {
        public virtual string Description => name;
        /// <summary>What's missing for it to work (no currency chosen, no prefab), or null when it's set up. Shown by Health.</summary>
        public virtual string SetupProblem => null;
        public virtual bool CanExecute(in InventoryItemActionContext context, out string reason)
        { reason = string.Empty; return context.Item != null; }
        public abstract void Execute(in InventoryItemActionContext context);
    }
    public enum InventoryStatOperation { Add, Set, RestoreToMaximum }
    public interface IInventoryStatReceiver
    {
        bool CanModifyStat(string statId, InventoryStatOperation operation, float value, out string reason);
        void ModifyStat(string statId, InventoryStatOperation operation, float value);
    }
    public enum InventoryCombatModifier { Damage, CriticalChance, CriticalMultiplier }
    public interface IInventoryCombatModifierReceiver
    {
        bool CanModifyCombat(InventoryCombatModifier modifier, float value, out string reason);
        void ModifyCombat(InventoryCombatModifier modifier, float value);
    }
    internal static class InventoryActionReceiverUtility
    {
        public static T Find<T>(GameObject actor) where T : class
        {
            if (actor == null) return null;
            foreach (MonoBehaviour behaviour in actor.GetComponentsInParent<MonoBehaviour>(true)) if (behaviour is T value) return value;
            foreach (MonoBehaviour behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true)) if (behaviour is T value) return value;
            return null;
        }
    }
}
