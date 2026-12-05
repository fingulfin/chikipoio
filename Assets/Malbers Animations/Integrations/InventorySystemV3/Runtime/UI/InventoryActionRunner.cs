using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    public sealed class InventoryActionRunner : MonoBehaviour
    {
        [SerializeField] private GameObject actor;
        [SerializeField] private InventoryFeatureShowcaseController featureState;
        public GameObject Actor => actor != null ? actor : gameObject;

        public bool TryExecute(
            InventoryItemActionPhase phase,
            InventoryItemDefinition item,
            InventorySlotState slot,
            InventoryContainer inventory,
            int slotIndex,
            out string reason) => TryExecute(phase, item, slot, inventory, slotIndex, null, out reason);

        /// <summary>Checks every action, then runs them all. <paramref name="outcome"/> collects what they report back.</summary>
        public bool TryExecute(InventoryItemActionPhase phase, InventoryItemDefinition item, InventorySlotState slot,
            InventoryContainer inventory, int slotIndex, InventoryActionOutcome outcome, out string reason)
        {
            outcome ??= new InventoryActionOutcome();
            if (!TryCanExecute(phase, item, slot, inventory, slotIndex, outcome, out reason))
                return false;
            ExecutePreflighted(phase, item, slot, inventory, slotIndex, outcome);
            reason = string.Empty;
            return true;
        }

        public bool TryCanExecute(InventoryItemActionPhase phase, InventoryItemDefinition item,
            InventorySlotState slot, InventoryContainer inventory, int slotIndex, out string reason) =>
            TryCanExecute(phase, item, slot, inventory, slotIndex, null, out reason);

        public bool TryCanExecute(InventoryItemActionPhase phase, InventoryItemDefinition item,
            InventorySlotState slot, InventoryContainer inventory, int slotIndex, InventoryActionOutcome outcome, out string reason)
        {
            if (item == null)
            {
                reason = "An item is required.";
                return false;
            }

            InventoryItemActionContext context = ContextFor(item, slot, inventory, slotIndex, outcome ?? OutcomeFor(phase, item, slot));
            var actions = item.GetActions(phase);
            bool learnsImplicitRecipe = phase == InventoryItemActionPhase.Use && item.RecipeToLearn != null;
            if (learnsImplicitRecipe && (context.RecipeBook == null ||
                context.RecipeBook.IsLearned(item.RecipeToLearn.RecipeId)))
            {
                reason = context.RecipeBook == null ? "A recipe book is required." : $"'{item.RecipeToLearn.DisplayName}' is already learned.";
                return false;
            }
            for (int i = 0; i < actions.Count; i++)
            {
                InventoryItemAction action = actions[i];
                if (action != null && !action.CanExecute(context, out reason))
                {
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        public void ExecutePreflighted(InventoryItemActionPhase phase, InventoryItemDefinition item,
            InventorySlotState slot, InventoryContainer inventory, int slotIndex) =>
            ExecutePreflighted(phase, item, slot, inventory, slotIndex, null);

        public void ExecutePreflighted(InventoryItemActionPhase phase, InventoryItemDefinition item,
            InventorySlotState slot, InventoryContainer inventory, int slotIndex, InventoryActionOutcome outcome)
        {
            InventoryItemActionContext context = ContextFor(item, slot, inventory, slotIndex, outcome ?? OutcomeFor(phase, item, slot));
            if (phase == InventoryItemActionPhase.Use && item.RecipeToLearn != null)
                context.RecipeBook.Learn(item.RecipeToLearn);
            var actions = item.GetActions(phase);
            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i] == null) continue;
                try
                {
                    actions[i].Execute(context);
                }
                catch (System.Exception exception)
                {
                    // One broken action must not break the game. The rest of this chain is skipped, because later
                    // actions may depend on it.
                    Debug.LogError($"[Inventory V3] {item.DisplayName}: {phase} action '{actions[i].name}' failed, so the " +
                                   $"remaining {actions.Count - i - 1} {phase} actions were skipped.\n{exception}", actions[i]);
                    return;
                }
            }
        }

        /// <summary>The context actions see: the item and its slot, the actor, and the services found on their own.</summary>
        public InventoryItemActionContext ContextFor(InventoryItemDefinition item, InventorySlotState slot, InventoryContainer inventory,
            int slotIndex, InventoryActionOutcome outcome) =>
            new InventoryItemActionContext(item, slot, inventory, slotIndex, Actor,
                featureState != null ? featureState.RecipeBook : null,
                InventoryActionServices.For(GetComponent<InventoryV3Controller>(), Actor), outcome);

        /// <summary>A Use of the last of a consume-on-use stack frees its slot, so actions may count that space.</summary>
        public static InventoryActionOutcome OutcomeFor(InventoryItemActionPhase phase, InventoryItemDefinition item, InventorySlotState slot) =>
            new InventoryActionOutcome(phase == InventoryItemActionPhase.Use && item != null && item.ConsumeOnUse && slot != null && slot.Quantity <= 1);

#if UNITY_EDITOR
        public void EditorConfigure(GameObject actionActor, InventoryFeatureShowcaseController features)
        {
            actor = actionActor;
            featureState = features;
        }
#endif
    }
}
