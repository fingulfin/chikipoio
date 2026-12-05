#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// A turn-in: when the quest completes, takes these items and this money from the player, all or nothing. Add it to
    /// a quest's rewards next to an Inventory V3 Has Items / Has Currency objective so the player must have them first.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory V3 Quest Delivery", menuName = "Malbers/Inventory V3/QuestForge Delivery (Take Items)")]
    public sealed class InventoryQuestForgeDelivery : QuestRewardBase, IQuestRewardResultProvider
    {
        [SerializeField] private List<InventoryQuestItemReward> itemsToTake = new List<InventoryQuestItemReward>();
        [SerializeField] private List<InventoryQuestCurrencyReward> currencyToTake = new List<InventoryQuestCurrencyReward>();

        public override void GrantReward(QuestInstance questInstance, QuestManager manager) => TryGrantReward(questInstance, manager);

        public QuestRewardGrantResult TryGrantReward(QuestInstance questInstance, QuestManager manager)
        {
            InventoryQuestRewardService service = InventoryQuestRewardService.Resolve();
            if (service == null)
            {
                const string unavailable = "Inventory V3 is not in the scene, so nothing could be handed over.";
                InvokeFailureEvent(unavailable);
                return QuestRewardGrantResult.RetryableFailure(unavailable);
            }

            InventoryOperationResult result = service.TakeAtomic(itemsToTake, currencyToTake);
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
            foreach (InventoryQuestItemReward entry in itemsToTake) if (entry?.Item != null) parts.Add($"-{entry.Quantity} {entry.Item.DisplayName}");
            foreach (InventoryQuestCurrencyReward entry in currencyToTake) if (entry?.Currency != null) parts.Add($"-{entry.Amount} {entry.Currency.DisplayName}");
            return string.Join(", ", parts);
        }

        public override bool CanGrantReward(QuestInstance questInstance, QuestManager manager)
        {
            InventoryQuestRewardService service = InventoryQuestRewardService.Resolve();
            return service != null && service.TakeAtomicPreview(itemsToTake, currencyToTake).Succeeded;
        }

#if UNITY_EDITOR
        public void EditorConfigure(IEnumerable<InventoryQuestItemReward> items, IEnumerable<InventoryQuestCurrencyReward> currencies)
        {
            itemsToTake = items != null ? new List<InventoryQuestItemReward>(items) : new List<InventoryQuestItemReward>();
            currencyToTake = currencies != null ? new List<InventoryQuestCurrencyReward>(currencies) : new List<InventoryQuestCurrencyReward>();
        }
#endif
    }
}
#endif
