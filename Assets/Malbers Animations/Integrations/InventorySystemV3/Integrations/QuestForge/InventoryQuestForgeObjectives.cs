#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Base for objectives that look at the player's Inventory V3 state as it is right now ("have 5 Iron Ore",
    /// "have 100 gold", "have the Lantern equipped"). They complete while the condition holds, so they suit turn-in
    /// quests: pair one with an Inventory V3 Quest Delivery reward to take the items when the quest completes.
    /// Progress is checked automatically whenever the value changes (see <see cref="InventoryQuestForgeObjectiveWatcher"/>).
    /// </summary>
    [System.Serializable]
    public abstract class InventoryQuestObjective : QuestObjective
    {
        /// <summary>The value the objective is measured by right now (items held, balance, 1 when equipped).</summary>
        public abstract long CurrentValue { get; }
        /// <summary>The value needed.</summary>
        public abstract long RequiredValue { get; }
        /// <summary>What to call the target in progress text when no description is set.</summary>
        protected abstract string TargetName { get; }

        private string ForcedFlag => "inventory-v3.forced." + objectiveId;

        public override bool CheckCompletion(QuestProgress progress) =>
            (progress != null && progress.GetFlag(ForcedFlag)) || CurrentValue >= RequiredValue;

        /// <summary>Nothing is handed to the player; the objective is simply marked done.</summary>
        public override bool ForceComplete(QuestProgress progress)
        {
            if (progress == null) return false;
            progress.SetFlag(ForcedFlag, true);
            return true;
        }

        public override void Initialize(QuestProgress progress) { }

        public override void ResetProgress(QuestProgress progress) => progress?.SetFlag(ForcedFlag, false);

        public override string GetProgressText(QuestProgress progress)
        {
            string label = string.IsNullOrWhiteSpace(description) ? TargetName : description;
            return $"{label}: {System.Math.Min(CurrentValue, RequiredValue)}/{RequiredValue}";
        }

        protected static InventoryV3Controller Player => InventoryV3Controller.Player;
    }

    /// <summary>Complete while the player carries at least this many of an item (equipped ones count).</summary>
    [System.Serializable]
    public sealed class InventoryHasItemsObjective : InventoryQuestObjective
    {
        public InventoryItemDefinition item;
        [Min(1)] public int requiredAmount = 1;

        public InventoryHasItemsObjective()
        {
            objectiveId = System.Guid.NewGuid().ToString();
            description = "";
        }

        public override long CurrentValue
        {
            get
            {
                InventoryV3Controller player = Player;
                return item == null || player == null || player.Container == null ? 0 : player.Container.GetTotalQuantity(item.ItemId);
            }
        }
        public override long RequiredValue => Mathf.Max(1, requiredAmount);
        protected override string TargetName => item != null ? $"Have {item.DisplayName}" : "Have (no item set)";
    }

    /// <summary>Complete while the player's wallet holds at least this much of a currency.</summary>
    [System.Serializable]
    public sealed class InventoryHasCurrencyObjective : InventoryQuestObjective
    {
        public InventoryCurrencyDefinition currency;
        [Min(1)] public long requiredAmount = 1;

        public InventoryHasCurrencyObjective()
        {
            objectiveId = System.Guid.NewGuid().ToString();
            description = "";
        }

        public override long CurrentValue
        {
            get
            {
                InventoryCurrencyAccount wallet = InventoryCurrencyAccount.Player;
                return currency == null || wallet == null || wallet.Ledger == null ? 0 : wallet.Ledger.GetBalance(currency.CurrencyId);
            }
        }
        public override long RequiredValue => System.Math.Max(1, requiredAmount);
        protected override string TargetName => currency != null ? $"Have {currency.DisplayName}" : "Have (no currency set)";
    }

    /// <summary>Complete while the player has the item equipped in any slot.</summary>
    [System.Serializable]
    public sealed class InventoryIsEquippedObjective : InventoryQuestObjective
    {
        public InventoryItemDefinition item;

        public InventoryIsEquippedObjective()
        {
            objectiveId = System.Guid.NewGuid().ToString();
            description = "";
        }

        public override long CurrentValue
        {
            get
            {
                InventoryV3Controller player = Player;
                InventoryLoadoutController loadout = player != null ? player.GetComponent<InventoryLoadoutController>() : null;
                return item != null && loadout != null && loadout.Equipment != null && loadout.Equipment.IsEquipped(item.ItemId) ? 1 : 0;
            }
        }
        public override long RequiredValue => 1;
        protected override string TargetName => item != null ? $"Equip {item.DisplayName}" : "Equip (no item set)";

        public override string GetProgressText(QuestProgress progress)
        {
            string label = string.IsNullOrWhiteSpace(description) ? TargetName : description;
            return CheckCompletion(progress) ? $"{label} (done)" : label;
        }
    }

    /// <summary>
    /// Re-checks active quests that use Inventory V3 objectives whenever one of their values changes, so a quest
    /// completes the moment the player has what it needs. Created automatically; nothing to add to a scene.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class InventoryQuestForgeObjectiveWatcher : MonoBehaviour
    {
        private const float Interval = 0.2f;
        private readonly Dictionary<string, long> lastValues = new Dictionary<string, long>();
        private readonly List<string> toRefresh = new List<string>();
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var host = new GameObject("Inventory V3 Quest Objective Watcher") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<InventoryQuestForgeObjectiveWatcher>();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + Interval;
            Check();
        }

        /// <summary>Re-checks now instead of within the next fifth of a second.</summary>
        public void Check()
        {
            QuestManager manager = QuestManager.Instance;
            if (manager == null) return;
            toRefresh.Clear();
            foreach (QuestInstance instance in manager.GetActiveQuests())
            {
                if (instance?.quest?.objectives == null) continue;
                bool changed = false;
                foreach (QuestObjective objective in instance.quest.objectives)
                {
                    if (!(objective is InventoryQuestObjective inventoryObjective)) continue;
                    string key = instance.quest.QuestID + "|" + objective.objectiveId;
                    long value = inventoryObjective.CurrentValue;
                    if (!lastValues.TryGetValue(key, out long last) || last != value) changed = true;
                    lastValues[key] = value;
                }
                if (changed) toRefresh.Add(instance.quest.QuestID);
            }
            foreach (string questId in toRefresh) manager.RefreshQuestProgress(questId);
        }
    }
}
#endif
