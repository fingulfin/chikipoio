using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryQuestItemReward
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;
        public InventoryItemDefinition Item => item;
        public int Quantity => Mathf.Max(1, quantity);

        public InventoryQuestItemReward(InventoryItemDefinition definition, int amount)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
        }
    }

    [Serializable]
    public sealed class InventoryQuestCurrencyReward
    {
        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField, Min(1)] private long amount = 1;
        public InventoryCurrencyDefinition Currency => currency;
        public long Amount => Math.Max(1, amount);

        public InventoryQuestCurrencyReward(InventoryCurrencyDefinition definition, long value)
        {
            currency = definition;
            amount = Math.Max(1, value);
        }
    }

    [DisallowMultipleComponent]
    public sealed class InventoryQuestRewardService : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryCurrencyAccount currencyAccount;

        /// <summary>
        /// The reward service to use: the one in the scene, or one added to the player when there is none, so quest
        /// rewards work without any extra setup.
        /// </summary>
        public static InventoryQuestRewardService Resolve()
        {
            InventoryQuestRewardService service = FindAnyObjectByType<InventoryQuestRewardService>();
            if (service != null) return service;
            InventoryV3Controller player = InventoryV3Controller.Player;
            return player != null ? player.gameObject.AddComponent<InventoryQuestRewardService>() : null;
        }

        private InventoryV3Controller Inventory => inventory != null ? inventory : InventoryV3Controller.Player;
        private InventoryCurrencyAccount Wallet => currencyAccount != null ? currencyAccount : InventoryCurrencyAccount.Player;

        public InventoryOperationResult GrantAtomicPreview(IReadOnlyList<InventoryQuestItemReward> itemRewards,
            IReadOnlyList<InventoryQuestCurrencyReward> currencyRewards)
        {
            bool paysCurrency = currencyRewards != null && currencyRewards.Count > 0;
            InventoryV3Controller player = Inventory;
            InventoryCurrencyAccount wallet = Wallet;
            if (player == null || player.Container == null || (paysCurrency && (wallet == null || wallet.Ledger == null)))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Quest reward services are unavailable.");
            InventoryContainer inventoryProbe = player.Container.CreateWorkingCopy();
            foreach (InventoryQuestItemReward reward in itemRewards ?? Array.Empty<InventoryQuestItemReward>())
            {
                if (reward?.Item == null) return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "Quest item reward is invalid.");
                if (inventoryProbe.WeightAllowance(reward.Item, reward.Quantity) < reward.Quantity)
                    return InventoryOperationResult.Failure(InventoryOperationCode.TooHeavy,
                        InventoryLocalization.Format("inventory-v3.quest.too-heavy", "Too heavy: you can't carry {0} x{1} as well.", reward.Item.DisplayName, reward.Quantity));
                InventoryOperationResult added = inventoryProbe.Add(reward.Item, reward.Quantity);
                if (!added.Succeeded || added.QuantityChanged != reward.Quantity)
                    return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull,
                        InventoryLocalization.Format("inventory-v3.quest.no-room", "Not enough room for {0} x{1}.", reward.Item.DisplayName, reward.Quantity));
            }
            if (!paysCurrency) return InventoryOperationResult.Success(0);
            var projected = new Dictionary<string, long>(wallet.CaptureBalances(), StringComparer.Ordinal);
            foreach (InventoryQuestCurrencyReward reward in currencyRewards)
            {
                if (reward?.Currency == null) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Quest currency reward is invalid.");
                projected.TryGetValue(reward.Currency.CurrencyId, out long current);
                try { projected[reward.Currency.CurrencyId] = checked(current + reward.Amount); }
                catch (OverflowException) { return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Quest currency reward exceeds its supported range."); }
            }
            return wallet.CanRestoreBalances(projected)
                ? InventoryOperationResult.Success(0)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Quest currency reward exceeds a balance limit.");
        }

        public InventoryOperationResult GrantAtomic(IReadOnlyList<InventoryQuestItemReward> itemRewards,
            IReadOnlyList<InventoryQuestCurrencyReward> currencyRewards)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.QuestReward);
            InventoryOperationResult preview = GrantAtomicPreview(itemRewards, currencyRewards);
            if (!preview.Succeeded) return preview;
            InventoryOperationResult granted = Commit(itemRewards, currencyRewards, 1, "Quest reward transaction was rolled back.");
            if (granted.Succeeded) InventoryNotificationManager.Instance?.NotifyQuestReward(Describe(itemRewards, currencyRewards));
            return granted;
        }

        /// <summary>"Iron Ore x3, 50 Gold": the rewards as one line.</summary>
        public static string Describe(IReadOnlyList<InventoryQuestItemReward> items, IReadOnlyList<InventoryQuestCurrencyReward> currencies)
        {
            var parts = new List<string>();
            foreach (InventoryQuestItemReward entry in items ?? Array.Empty<InventoryQuestItemReward>())
                if (entry?.Item != null) parts.Add($"{entry.Item.DisplayName} x{entry.Quantity}");
            foreach (InventoryQuestCurrencyReward entry in currencies ?? Array.Empty<InventoryQuestCurrencyReward>())
                if (entry?.Currency != null) parts.Add($"{entry.Amount} {entry.Currency.DisplayName}");
            return string.Join(", ", parts);
        }

        /// <summary>
        /// Checks that the player can hand over these items and this money (a delivery or turn-in quest), without taking
        /// anything. Equipped items count; they are unequipped when taken.
        /// </summary>
        public InventoryOperationResult TakeAtomicPreview(IReadOnlyList<InventoryQuestItemReward> items,
            IReadOnlyList<InventoryQuestCurrencyReward> currencies)
        {
            InventoryV3Controller player = Inventory;
            InventoryCurrencyAccount wallet = Wallet;
            bool takesCurrency = currencies != null && currencies.Count > 0;
            if (player == null || player.Container == null || (takesCurrency && (wallet == null || wallet.Ledger == null)))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Quest delivery services are unavailable.");
            foreach (var group in (items ?? Array.Empty<InventoryQuestItemReward>()).Where(value => value?.Item != null).GroupBy(value => value.Item))
            {
                int needed = group.Sum(value => value.Quantity);
                int owned = player.Container.GetTotalQuantity(group.Key.ItemId);
                if (owned < needed)
                    return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem,
                        InventoryLocalization.Format("inventory-v3.quest.missing-items", "Needs {0} x{1} (you have {2}).", group.Key.DisplayName, needed, owned));
            }
            if (!takesCurrency) return InventoryOperationResult.Success(0);
            foreach (var group in currencies.Where(value => value?.Currency != null).GroupBy(value => value.Currency))
            {
                long needed = group.Sum(value => value.Amount);
                long owned = wallet.Ledger.GetBalance(group.Key.CurrencyId);
                if (owned < needed)
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange,
                        InventoryLocalization.Format("inventory-v3.quest.missing-currency", "Needs {0} {1} (you have {2}).", needed, group.Key.DisplayName, owned));
            }
            return InventoryOperationResult.Success(0);
        }

        /// <summary>Takes items and money from the player for a quest, all or nothing.</summary>
        public InventoryOperationResult TakeAtomic(IReadOnlyList<InventoryQuestItemReward> items, IReadOnlyList<InventoryQuestCurrencyReward> currencies)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.QuestRemoval);
            InventoryOperationResult preview = TakeAtomicPreview(items, currencies);
            if (!preview.Succeeded) return preview;
            return Commit(items, currencies, -1, "Quest delivery was rolled back.");
        }

        /// <summary>Adds (direction 1) or removes (direction -1) everything, rolling back if any part fails.</summary>
        private InventoryOperationResult Commit(IReadOnlyList<InventoryQuestItemReward> items, IReadOnlyList<InventoryQuestCurrencyReward> currencies,
            int direction, string rollbackMessage)
        {
            InventoryV3Controller player = Inventory;
            InventoryCurrencyAccount wallet = Wallet;
            bool touchesCurrency = currencies != null && currencies.Count > 0;
            IReadOnlyList<InventorySlotSnapshot> inventoryBefore = player.Container.Capture();
            IReadOnlyDictionary<string, long> balancesBefore = touchesCurrency ? wallet.CaptureBalances() : null;
            var projected = touchesCurrency ? new Dictionary<string, long>(balancesBefore, StringComparer.Ordinal) : null;
            if (touchesCurrency)
                foreach (InventoryQuestCurrencyReward entry in currencies)
                {
                    projected.TryGetValue(entry.Currency.CurrencyId, out long current);
                    projected[entry.Currency.CurrencyId] = current + direction * entry.Amount;
                }

            int total = 0;
            foreach (InventoryQuestItemReward entry in items ?? Array.Empty<InventoryQuestItemReward>())
            {
                InventoryOperationResult changed = direction > 0 ? player.AddItem(entry.Item, entry.Quantity) : player.RemoveItem(entry.Item, entry.Quantity);
                if (!changed.Succeeded || changed.QuantityChanged != entry.Quantity)
                {
                    RollBack(player, wallet, inventoryBefore, balancesBefore);
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, rollbackMessage);
                }
                total += changed.QuantityChanged;
            }
            if (touchesCurrency && !wallet.RestoreBalances(projected))
            {
                RollBack(player, wallet, inventoryBefore, balancesBefore);
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, rollbackMessage);
            }
            return InventoryOperationResult.Success(total);
        }

        private static void RollBack(InventoryV3Controller player, InventoryCurrencyAccount wallet,
            IReadOnlyList<InventorySlotSnapshot> inventoryBefore, IReadOnlyDictionary<string, long> balancesBefore)
        {
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Restore)) player.Container.TryRestore(inventoryBefore, out _);
            if (balancesBefore != null) wallet.RestoreBalances(balancesBefore);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller playerInventory, InventoryCurrencyAccount account)
        {
            inventory = playerInventory;
            currencyAccount = account;
        }
#endif
    }
}
