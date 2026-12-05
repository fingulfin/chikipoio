#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    [CreateAssetMenu(fileName = "Inventory V3 Quest Reward", menuName = "Malbers/Inventory V3/QuestForge Reward")]
    public sealed class InventoryQuestForgeReward : QuestRewardBase, IQuestRewardResultProvider
    {
        [SerializeField] private List<InventoryQuestItemReward> itemRewards = new List<InventoryQuestItemReward>();
        [SerializeField] private List<InventoryQuestCurrencyReward> currencyRewards = new List<InventoryQuestCurrencyReward>();

        public override void GrantReward(QuestInstance questInstance, QuestManager manager)
        {
            TryGrantReward(questInstance, manager);
        }

        public QuestRewardGrantResult TryGrantReward(QuestInstance questInstance, QuestManager manager)
        {
            InventoryQuestRewardService service = InventoryQuestRewardService.Resolve();
            if (service == null)
            {
                const string unavailable = "Inventory V3 reward service is unavailable.";
                InvokeFailureEvent(unavailable);
                return QuestRewardGrantResult.RetryableFailure(unavailable);
            }

            InventoryOperationResult result = service.GrantAtomic(itemRewards, currencyRewards);
            if (result.Succeeded)
            {
                InvokeSuccessEvent(GetPreviewText());
                return QuestRewardGrantResult.Success(result.Message);
            }

            InvokeFailureEvent(result.Message);
            return QuestRewardGrantResult.RetryableFailure(result.Message);
        }

        public override string GetPreviewText()
        {
            var parts = new List<string>();
            foreach (InventoryQuestItemReward reward in itemRewards) if (reward?.Item != null) parts.Add($"{reward.Item.DisplayName} x{reward.Quantity}");
            foreach (InventoryQuestCurrencyReward reward in currencyRewards) if (reward?.Currency != null) parts.Add($"{reward.Amount} {reward.Currency.DisplayName}");
            return string.Join(", ", parts);
        }

        public override bool CanGrantReward(QuestInstance questInstance, QuestManager manager)
        {
            InventoryQuestRewardService service = InventoryQuestRewardService.Resolve();
            return service != null && service.GrantAtomicPreview(itemRewards, currencyRewards).Succeeded;
        }

        /// <summary>Sets what the reward grants. Used for rewards made at runtime (the QuestForge demo) and by editor tools.</summary>
        public void Configure(IEnumerable<InventoryQuestItemReward> items, IEnumerable<InventoryQuestCurrencyReward> currencies)
        {
            itemRewards = items != null ? new List<InventoryQuestItemReward>(items) : new List<InventoryQuestItemReward>();
            currencyRewards = currencies != null ? new List<InventoryQuestCurrencyReward>(currencies) : new List<InventoryQuestCurrencyReward>();
        }

#if UNITY_EDITOR
        public void EditorConfigure(IEnumerable<InventoryQuestItemReward> items,
            IEnumerable<InventoryQuestCurrencyReward> currencies) => Configure(items, currencies);
#endif
    }
}
#endif
