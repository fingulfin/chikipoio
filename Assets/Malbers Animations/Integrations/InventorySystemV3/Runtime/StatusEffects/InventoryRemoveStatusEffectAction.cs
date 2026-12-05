using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that removes status effects from whoever uses the item: named effects, or every effect with a tag (for
    /// example Holy Water lifts every Curse, an antidote cures every Poison). Effects an equipped item grants stay off
    /// until that item is taken off. Add it to an item's Use Actions.
    /// </summary>
    [CreateAssetMenu(fileName = "Remove Status Effect", menuName = "Malbers/Inventory V3/Actions/Remove Status Effect", order = 61)]
    public sealed class InventoryRemoveStatusEffectAction : InventoryItemAction
    {
        [Tooltip("Effects to remove.")]
        [SerializeField] private List<InventoryStatusEffectDefinition> effects = new List<InventoryStatusEffectDefinition>();
        [Tooltip("Also remove every effect with one of these tags (for example Curse or Poison).")]
        [SerializeField] private List<string> tags = new List<string>();

        public IReadOnlyList<InventoryStatusEffectDefinition> Effects => effects;
        public IReadOnlyList<string> Tags => tags;

        public override string Description
        {
            get
            {
                var names = new List<string>();
                foreach (InventoryStatusEffectDefinition effect in effects)
                    if (effect != null) names.Add(effect.DisplayName);
                foreach (string tag in tags)
                    if (!string.IsNullOrWhiteSpace(tag))
                        names.Add(InventoryLocalization.Format("inventory-v3.status.tag-effects", "{0} effects", tag));
                return names.Count == 0
                    ? InventoryLocalization.Get("inventory-v3.status.remove-none", "Removes nothing yet.")
                    : InventoryLocalization.Format("inventory-v3.status.remove", "Removes {0}.", string.Join(", ", names));
            }
        }

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (context.Actor == null) { reason = "Nobody is using the item."; return false; }
            if (effects.TrueForAll(value => value == null) && tags.TrueForAll(string.IsNullOrWhiteSpace))
            {
                reason = "Choose an effect or a tag to remove.";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context) => RemoveFrom(context.Actor);

        /// <summary>Removes the effects from <paramref name="target"/>. Returns how many were removed.</summary>
        public int RemoveFrom(GameObject target)
        {
            GameObject root = InventoryStatusEffects.ResolveRoot(target);
            InventoryStatusReceiver receiver = root != null ? root.GetComponent<InventoryStatusReceiver>() : null;
            if (receiver == null) return 0;
            int removed = 0;
            foreach (InventoryStatusEffectDefinition effect in effects)
                if (effect != null) removed += receiver.RemoveMatching(effect, null);
            foreach (string tag in tags)
                if (!string.IsNullOrWhiteSpace(tag)) removed += receiver.RemoveMatching(null, tag);
            return removed;
        }

        public void SetTargets(IEnumerable<InventoryStatusEffectDefinition> values, IEnumerable<string> tagValues)
        {
            effects = new List<InventoryStatusEffectDefinition>(values ?? System.Array.Empty<InventoryStatusEffectDefinition>());
            tags = new List<string>(tagValues ?? System.Array.Empty<string>());
        }
    }
}
