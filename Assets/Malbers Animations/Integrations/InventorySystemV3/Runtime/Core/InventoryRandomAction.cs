using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action with luck in it: <b>Chance</b> runs its actions some of the time (a cursed potion poisons 30% of the
    /// time); <b>Pick one</b> runs one of several by weight (a mystery potion). Every possible outcome is checked before the
    /// roll, so an item is never used up on a roll that couldn't happen.
    /// </summary>
    [CreateAssetMenu(fileName = "Random", menuName = "Malbers/Inventory V3/Actions/Random", order = 63)]
    public sealed class InventoryRandomAction : InventoryItemAction
    {
        public enum Mode { Chance, PickOne }

        [Serializable]
        public sealed class Outcome
        {
            public InventoryItemAction action;
            [Min(0f)] public float weight = 1f;
        }

        [SerializeField] private Mode mode = Mode.Chance;
        [Tooltip("How often the actions run.")]
        [InventoryShowIf(nameof(mode), Mode.Chance)]
        [SerializeField, Range(0f, 100f)] private float chancePercent = 30f;
        [Tooltip("Run together when the chance hits.")]
        [InventoryShowIf(nameof(mode), Mode.Chance)]
        [SerializeField] private List<InventoryItemAction> actions = new List<InventoryItemAction>();
        [Tooltip("One of these runs, picked by weight.")]
        [InventoryShowIf(nameof(mode), Mode.PickOne)]
        [SerializeField] private List<Outcome> outcomes = new List<Outcome>();

        // Random actions running right now, so one that contains itself stops instead of recursing.
        private static readonly List<InventoryRandomAction> running = new List<InventoryRandomAction>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => running.Clear();

        /// <summary>Replaces the dice (tests); returns a number in [0, 1).</summary>
        public static Func<float> Roll = () => UnityEngine.Random.value;

        public Mode RandomMode => mode;
        public float ChancePercent => Mathf.Clamp(chancePercent, 0f, 100f);

        private IEnumerable<InventoryItemAction> Reachable => mode == Mode.Chance
            ? actions.Where(value => value != null)
            : outcomes.Where(value => value != null && value.action != null && value.weight > 0f).Select(value => value.action);

        public override string Description
        {
            get
            {
                if (mode == Mode.Chance)
                {
                    string inner = string.Join("; ", actions.Where(value => value != null).Select(value => value.Description.TrimEnd('.')));
                    return InventoryLocalization.Format("inventory-v3.action.random.chance", "{0:0.#}%: {1}.", ChancePercent,
                        inner.Length > 0 ? inner : InventoryLocalization.Get("inventory-v3.action.random.nothing", "nothing yet"));
                }
                List<Outcome> live = outcomes.Where(value => value != null && value.action != null && value.weight > 0f).ToList();
                float total = live.Sum(value => value.weight);
                if (live.Count == 0) return InventoryLocalization.Get("inventory-v3.action.random.none", "Picks one of nothing yet.");
                return InventoryLocalization.Format("inventory-v3.action.random.pick", "One of: {0}.",
                    string.Join(", ", live.Select(value => $"{value.action.Description.TrimEnd('.')} ({value.weight / total * 100f:0.#}%)")));
            }
        }

        public override string SetupProblem => !Reachable.Any() ? "Add at least one action." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (!Enter(out reason)) return false;
            try
            {
                if (!Reachable.Any()) { reason = "Add at least one action."; return false; }
                foreach (InventoryItemAction action in Reachable)
                    if (!action.CanExecute(context, out reason)) return false;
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
                Debug.LogError($"[Inventory V3] Random action '{name}' was stopped: {reason}", this);
                return;
            }
            try
            {
                if (mode == Mode.Chance)
                {
                    if (Roll() * 100f >= ChancePercent) return;
                    foreach (InventoryItemAction action in actions)
                        if (action != null) action.Execute(context);
                    return;
                }
                InventoryItemAction picked = Pick();
                if (picked != null) picked.Execute(context);
            }
            finally
            {
                running.Remove(this);
            }
        }

        private InventoryItemAction Pick()
        {
            List<Outcome> live = outcomes.Where(value => value != null && value.action != null && value.weight > 0f).ToList();
            float total = live.Sum(value => value.weight);
            if (total <= 0f) return null;
            float roll = Roll() * total;
            foreach (Outcome value in live)
            {
                if (roll < value.weight) return value.action;
                roll -= value.weight;
            }
            return live[live.Count - 1].action;
        }

        private bool Enter(out string reason)
        {
            if (running.Contains(this))
            {
                reason = $"'{name}' contains itself, directly or through another action.";
                return false;
            }
            if (running.Count >= InventoryActionSequence.MaxDepth)
            {
                reason = $"random actions are nested more than {InventoryActionSequence.MaxDepth} deep.";
                return false;
            }
            running.Add(this);
            reason = string.Empty;
            return true;
        }

#if UNITY_EDITOR
        public void EditorSetChance(float percent, IEnumerable<InventoryItemAction> value)
        {
            mode = Mode.Chance;
            chancePercent = Mathf.Clamp(percent, 0f, 100f);
            actions = new List<InventoryItemAction>(value ?? Array.Empty<InventoryItemAction>());
        }

        public void EditorSetPickOne(IEnumerable<(InventoryItemAction action, float weight)> value)
        {
            mode = Mode.PickOne;
            outcomes = (value ?? Array.Empty<(InventoryItemAction, float)>()).Select(pair => new Outcome { action = pair.action, weight = pair.weight }).ToList();
        }
#endif
    }
}
