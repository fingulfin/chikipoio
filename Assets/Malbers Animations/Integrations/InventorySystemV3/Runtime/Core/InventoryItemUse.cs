using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Where an item was used from. The bag shows a refusal on its Unavailable line; the others get a notification.</summary>
    public enum InventoryUseSource { Bag, Hotbar, Other }

    /// <summary>What happened when an item was used.</summary>
    public enum InventoryItemUseStatus
    {
        /// <summary>Its actions ran and it was used up if it is consume on use.</summary>
        Used,
        /// <summary>An action refused, so nothing happened and nothing was used up.</summary>
        Refused,
        /// <summary>It is waiting for the player to choose the item it works on (pick mode). Nothing is used up yet.</summary>
        ChoosingTarget
    }

    public readonly struct InventoryItemUseResult
    {
        public InventoryItemUseResult(InventoryItemUseStatus status, string reason = null)
        {
            Status = status;
            Reason = reason ?? string.Empty;
        }

        public InventoryItemUseStatus Status { get; }
        public string Reason { get; }
        public bool Used => Status == InventoryItemUseStatus.Used;
    }

    /// <summary>
    /// What an action can reach without any wiring: the player's inventory, wallet and loadout. Found from the one using
    /// the item, falling back to the scene's player inventory and wallet.
    /// </summary>
    public sealed class InventoryActionServices
    {
        private InventoryActionServices(InventoryV3Controller inventory, InventoryCurrencyAccount wallet, InventoryLoadoutController loadout)
        {
            Inventory = inventory;
            Wallet = wallet;
            Loadout = loadout;
        }

        /// <summary>The player's inventory (its bag is <c>Inventory.Container</c>).</summary>
        public InventoryV3Controller Inventory { get; }
        /// <summary>The player's wallet, or null when the scene has none.</summary>
        public InventoryCurrencyAccount Wallet { get; }
        public InventoryCurrencyLedger Ledger => Wallet != null ? Wallet.Ledger : null;
        public InventoryLoadoutController Loadout { get; }

        /// <summary>Finds the services for an inventory (the one running the actions) or, failing that, for the actor.</summary>
        public static InventoryActionServices For(InventoryV3Controller inventory, GameObject actor)
        {
            if (inventory == null && actor != null) inventory = actor.GetComponentInParent<InventoryV3Controller>();
            if (inventory == null) inventory = InventoryV3Controller.Player;
            InventoryCurrencyAccount wallet = inventory != null ? inventory.GetComponentInParent<InventoryCurrencyAccount>() : null;
            if (wallet == null && inventory != null) wallet = inventory.GetComponentInChildren<InventoryCurrencyAccount>(true);
            if (wallet == null) wallet = InventoryCurrencyAccount.Player;
            InventoryLoadoutController loadout = inventory != null ? inventory.GetComponent<InventoryLoadoutController>() : null;
            return new InventoryActionServices(inventory, wallet, loadout);
        }
    }

    /// <summary>
    /// What a use's actions report back to the use step: a replaced item (so it is not used up again), a target still to be
    /// chosen, and the lines of the "what you got" summary. One per use, shared by every action in it.
    /// </summary>
    public sealed class InventoryActionOutcome
    {
        private readonly List<string> rewards = new List<string>();
        private readonly List<string> problems = new List<string>();

        public InventoryActionOutcome(bool willFreeSlot = false) => WillFreeSlot = willFreeSlot;

        /// <summary>True when using the item empties its slot (the last of a consume-on-use stack), so space checks may count it.</summary>
        public bool WillFreeSlot { get; }
        /// <summary>An action already turned the used item into something else; the use step doesn't use it up again.</summary>
        public bool ItemReplaced { get; private set; }
        /// <summary>The action that still needs the player to choose an item (pick mode), or null.</summary>
        public IInventoryTargetedAction PendingTarget { get; private set; }
        public IReadOnlyList<string> Rewards => rewards;
        /// <summary>Things that went partly wrong (loot that didn't fit and was dropped), shown in the loss colour.</summary>
        public IReadOnlyList<string> Problems => problems;

        /// <summary>The item the player chose in pick mode (a scroll's target), or null.</summary>
        public InventorySlotState ChosenTarget { get; private set; }
        public int ChosenTargetIndex { get; private set; } = -1;

        public void MarkReplaced() => ItemReplaced = true;
        public void Choose(InventorySlotState target, int index)
        {
            ChosenTarget = target;
            ChosenTargetIndex = index;
        }
        public void RequestTarget(IInventoryTargetedAction action) => PendingTarget = action;
        public void AddReward(string line) { if (!string.IsNullOrWhiteSpace(line)) rewards.Add(line); }
        public void AddProblem(string line) { if (!string.IsNullOrWhiteSpace(line)) problems.Add(line); }

        /// <summary>An item this use upgraded, with the reward line that describes it (left out when a popup shows it).</summary>
        public readonly struct Upgrade
        {
            public Upgrade(InventoryUpgradeReport report, string rewardLine)
            {
                Report = report;
                RewardLine = rewardLine;
            }

            public InventoryUpgradeReport Report { get; }
            public string RewardLine { get; }
        }

        private readonly List<Upgrade> upgrades = new List<Upgrade>();
        /// <summary>Items this use enhanced, enchanted or socketed.</summary>
        public IReadOnlyList<Upgrade> Upgrades => upgrades;

        /// <summary>Records an upgrade and its reward line. The line shows in the toast unless the upgrade popup shows the report.</summary>
        public void AddUpgrade(InventoryUpgradeReport report, string rewardLine)
        {
            AddReward(rewardLine);
            if (report != null) upgrades.Add(new Upgrade(report, rewardLine));
        }

        internal void RemoveReward(string line) => rewards.Remove(line);
    }

    /// <summary>An action that works on another item the player chooses (enchant scroll, whetstone, repair kit, gem).</summary>
    public interface IInventoryTargetedAction
    {
        /// <summary>The verb on the confirm button ("Enchant", "Sharpen").</summary>
        string Verb { get; }
        /// <summary>True when the player chooses the target (pick mode); false when it always works on a fixed target (an equipped slot).</summary>
        bool NeedsPick { get; }
        /// <summary>True when this slot can take it; otherwise <paramref name="reason"/> says why ("Bows can't take Frostbite").</summary>
        bool IsValidTarget(in InventoryItemActionContext context, InventorySlotState target, out string reason);
        /// <summary>What would change, as (label, now, after) rows for the pick mode's WILL CHANGE list.</summary>
        IReadOnlyList<InventoryTargetChange> Preview(in InventoryItemActionContext context, InventorySlotState target);
        /// <summary>A confirmation to ask before doing it (replacing an enchantment), or null.</summary>
        string ConfirmationFor(in InventoryItemActionContext context, InventorySlotState target);
        /// <summary>Applies it to the chosen slot. Returns false (with a reason) when it couldn't.</summary>
        bool ExecuteOn(in InventoryItemActionContext context, InventorySlotState target, out string reason);
    }

    /// <summary>A used item waiting for the player to choose the item it works on. Confirm or cancel it once.</summary>
    public sealed class InventoryTargetRequest
    {
        public InventoryTargetRequest(InventoryV3Controller inventory, InventoryItemDefinition item, string instanceId,
            IInventoryTargetedAction action, InventoryUseSource source)
        {
            Inventory = inventory;
            Item = item;
            InstanceId = instanceId;
            Action = action;
            Source = source;
        }

        public InventoryV3Controller Inventory { get; }
        /// <summary>The item being used (the scroll).</summary>
        public InventoryItemDefinition Item { get; }
        /// <summary>The used stack's instance, for non-stackable items; empty for stacks (found by item).</summary>
        public string InstanceId { get; }
        public IInventoryTargetedAction Action { get; }
        public InventoryUseSource Source { get; }
        public bool Done { get; internal set; }
    }

    public readonly struct InventoryTargetChange
    {
        public InventoryTargetChange(string label, string before, string after, bool lost = false)
        {
            Label = label;
            Before = before;
            After = after;
            Lost = lost;
        }

        public string Label { get; }
        public string Before { get; }
        public string After { get; }
        /// <summary>The value is lost (drawn struck through in the loss colour).</summary>
        public bool Lost { get; }
    }

    /// <summary>Raised for every use of an item, from the bag, the hotbar or a sequence. The Item Used Listener hears it.</summary>
    public static class InventoryItemEvents
    {
        public static event Action<InventoryItemDefinition, GameObject> Used;

        public static void RaiseUsed(InventoryItemDefinition item, GameObject actor)
        {
            if (item == null) return;
            Action<InventoryItemDefinition, GameObject> handlers = Used;
            if (handlers == null) return;
            foreach (Action<InventoryItemDefinition, GameObject> handler in handlers.GetInvocationList())
            {
                try { handler(item, actor); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Used = null;
    }
}
