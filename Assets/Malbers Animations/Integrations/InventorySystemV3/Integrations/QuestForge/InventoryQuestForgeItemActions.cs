using UnityEngine;
#if MALBERS_QUESTFORGE
using System.Reflection;
using MalbersAnimations.QuestForge;
#endif

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// A use action that starts a QuestForge quest: reading a Sealed Letter starts "The Sealed Letter". Refused, and the
    /// letter kept, when the quest is already under way, already done (unless Allow repeat is on), or its prerequisites
    /// aren't met. QuestForge itself is only called, never changed.
    /// Always compiled, so items that use it never get a missing script in projects without QuestForge; there it refuses
    /// with "needs QuestForge".
    /// </summary>
#if MALBERS_QUESTFORGE
    [CreateAssetMenu(fileName = "Start Quest", menuName = "Malbers/Inventory V3/Actions/Start Quest (QuestForge)", order = 71)]
#endif
    public sealed class InventoryStartQuestAction : InventoryItemAction
    {
        [Tooltip("The QuestForge quest to start. Empty uses the Quest ID instead.")]
        [SerializeField] private ScriptableObject quest;
        [Tooltip("Used when no quest asset is set: a quest in the scene's QuestManager with this ID (quests made at runtime).")]
        [SerializeField] private string questId;
        [Tooltip("Start it again after it's been completed (the quest must be repeatable too).")]
        [SerializeField] private bool allowRepeat;

        public string QuestId => questId;

#if MALBERS_QUESTFORGE
        private static readonly MethodInfo CanStart = typeof(QuestManager).GetMethod("CanStartQuest", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>The quest asset, or the scene's quest with <see cref="QuestId"/>.</summary>
        public Quest Quest
        {
            get
            {
                if (quest is Quest asset) return asset;
                if (string.IsNullOrEmpty(questId) || QuestManager.Instance == null) return null;
                return QuestManager.Instance.allQuests.Find(value => value != null && value.QuestID == questId);
            }
        }

        public override string Description => Quest == null
            ? (string.IsNullOrEmpty(questId)
                ? InventoryLocalization.Get("inventory-v3.action.quest.none", "Starts a quest (choose one).")
                : InventoryLocalization.Get("inventory-v3.action.quest.some", "Starts a quest."))
            : InventoryLocalization.Format("inventory-v3.action.quest", "Starts {0}.", Quest.questName);

        public override string SetupProblem => quest == null && string.IsNullOrEmpty(questId) ? "Choose the quest to start."
            : quest != null && !(quest is Quest) ? "That isn't a QuestForge quest." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            QuestManager manager = QuestManager.Instance;
            Quest target = Quest;
            if (quest == null && string.IsNullOrEmpty(questId)) { reason = "Choose the quest to start."; return false; }
            if (manager == null || target == null) { reason = InventoryLocalization.Get("inventory-v3.action.quest.no-manager", "Quests aren't running here"); return false; }
            if (manager.IsQuestActive(target.QuestID))
            {
                reason = InventoryLocalization.Format("inventory-v3.action.quest.active", "{0} is already under way", target.questName);
                return false;
            }
            if (manager.IsQuestCompleted(target.QuestID) && !allowRepeat)
            {
                reason = InventoryLocalization.Format("inventory-v3.action.quest.done", "You've already done {0}", target.questName);
                return false;
            }
            if (CanStart != null && !(bool)CanStart.Invoke(manager, new object[] { target }))
            {
                reason = InventoryLocalization.Format("inventory-v3.action.quest.locked", "You can't start {0} yet", target.questName);
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            QuestManager manager = QuestManager.Instance;
            Quest target = Quest;
            if (target == null || manager == null) return;
            if (manager.StartQuest(target.QuestID))
                context.Outcome.AddReward(InventoryLocalization.Format("inventory-v3.action.quest.started", "Quest started: {0}", target.questName));
            else
                context.Outcome.AddProblem(InventoryLocalization.Format("inventory-v3.action.quest.failed", "Couldn't start {0}", target.questName));
        }
#else
        public override string Description => InventoryLocalization.Get("inventory-v3.action.quest.needs-questforge", "Starts a quest (needs QuestForge).");

        public override string SetupProblem => null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            reason = InventoryLocalization.Get("inventory-v3.action.quest.needs-questforge-reason", "Reading this starts a quest, which needs QuestForge");
            return false;
        }

        public override void Execute(in InventoryItemActionContext context) { }
#endif

#if UNITY_EDITOR
        public void EditorSet(string id, bool repeat = false)
        {
            quest = null;
            questId = id;
            allowRepeat = repeat;
        }

#if MALBERS_QUESTFORGE
        public void EditorSet(Quest value, bool repeat = false)
        {
            quest = value;
            questId = value != null ? value.QuestID : string.Empty;
            allowRepeat = repeat;
        }
#endif
#endif
    }
}

#if MALBERS_QUESTFORGE
namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Complete once the player has used an item this many times while the quest is active ("Use the Healing Herb 3
    /// times"). Counts uses from the bag, the hotbar and pick mode. Saved with the quest's progress.
    /// </summary>
    [System.Serializable]
    public sealed class InventoryUsedItemObjective : QuestObjective
    {
        public InventoryItemDefinition item;
        [Min(1)] public int requiredUses = 1;

        public InventoryUsedItemObjective()
        {
            objectiveId = System.Guid.NewGuid().ToString();
            description = "";
        }

        private string Key => "inventory-v3.used." + objectiveId;
        private string ForcedFlag => "inventory-v3.forced." + objectiveId;

        public int Uses(QuestProgress progress) => progress != null ? progress.GetItemCount(Key) : 0;

        public override bool CheckCompletion(QuestProgress progress) =>
            progress != null && (progress.GetFlag(ForcedFlag) || Uses(progress) >= Mathf.Max(1, requiredUses));

        public override bool ForceComplete(QuestProgress progress)
        {
            if (progress == null) return false;
            progress.SetFlag(ForcedFlag, true);
            return true;
        }

        public override void Initialize(QuestProgress progress) { }

        public override void ResetProgress(QuestProgress progress)
        {
            if (progress == null) return;
            progress.SetItemCount(Key, 0);
            progress.SetFlag(ForcedFlag, false);
        }

        public override string GetProgressText(QuestProgress progress)
        {
            string label = !string.IsNullOrWhiteSpace(description) ? description
                : item != null ? $"Use {item.DisplayName}" : "Use (no item set)";
            return $"{label}: {Mathf.Min(Uses(progress), Mathf.Max(1, requiredUses))}/{Mathf.Max(1, requiredUses)}";
        }

        /// <summary>Counts one use for every active quest with this kind of objective for the item.</summary>
        internal void Count(QuestProgress progress)
        {
            if (progress != null && Uses(progress) < Mathf.Max(1, requiredUses)) progress.AddItem(Key, 1);
        }
    }

    /// <summary>Feeds item uses to Use item objectives. Registered on its own; nothing to set up.</summary>
    internal static class InventoryUsedItemObjectiveCounter
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            InventoryItemEvents.Used -= HandleUsed;
            InventoryItemEvents.Used += HandleUsed;
        }

        private static void HandleUsed(InventoryItemDefinition used, GameObject actor)
        {
            QuestManager manager = QuestManager.Instance;
            if (manager == null || used == null) return;
            var counted = new System.Collections.Generic.List<string>();
            foreach (QuestInstance instance in manager.GetActiveQuests().ToArray())
            {
                if (instance?.quest?.objectives == null) continue;
                bool any = false;
                foreach (QuestObjective objective in instance.quest.objectives)
                    if (objective is InventoryUsedItemObjective useObjective && useObjective.item == used)
                    {
                        useObjective.Count(instance.progress);
                        any = true;
                    }
                if (any) counted.Add(instance.quest.QuestID);
            }
            // Refreshed after counting: completing a quest changes the active list.
            foreach (string questId in counted) manager.RefreshQuestProgress(questId);
        }
    }
}
#endif
