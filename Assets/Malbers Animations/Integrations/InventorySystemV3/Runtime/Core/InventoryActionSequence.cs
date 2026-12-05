using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName = "Inventory Action Sequence", menuName = "Malbers/Inventory V3/Actions/Sequence")]
    public sealed class InventoryActionSequence : InventoryItemAction
    {
        /// <summary>How deeply sequences may contain sequences.</summary>
        public const int MaxDepth = 16;

        [SerializeField] private List<InventoryItemAction> actions = new();

        // Sequences running right now, so one that contains itself (directly or through others) stops instead of
        // recursing until the stack overflows.
        private static readonly List<InventoryActionSequence> running = new List<InventoryActionSequence>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => running.Clear();

        public override string Description => actions.Count == 0 ? "Empty action sequence" : $"Run {actions.Count} item actions";

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (!Enter(out reason)) return false;
            try
            {
                foreach (InventoryItemAction action in actions)
                    if (action != null && !action.CanExecute(context, out reason)) return false;
                reason = string.Empty;
                return true;
            }
            finally
            {
                running.Remove(this);
            }
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            if (!Enter(out string reason))
            {
                Debug.LogError($"[Inventory V3] Action sequence '{name}' was stopped: {reason}", this);
                return;
            }
            try
            {
                foreach (InventoryItemAction action in actions)
                    if (action != null) action.Execute(context);
            }
            finally
            {
                running.Remove(this);
            }
        }

        private bool Enter(out string reason)
        {
            if (running.Contains(this))
            {
                reason = $"'{name}' contains itself, directly or through another sequence.";
                return false;
            }
            if (running.Count >= MaxDepth)
            {
                reason = $"sequences are nested more than {MaxDepth} deep.";
                return false;
            }
            running.Add(this);
            reason = string.Empty;
            return true;
        }

#if UNITY_EDITOR
        public void EditorSetActions(IEnumerable<InventoryItemAction> value) => actions = new List<InventoryItemAction>(value);
#endif
    }
}
