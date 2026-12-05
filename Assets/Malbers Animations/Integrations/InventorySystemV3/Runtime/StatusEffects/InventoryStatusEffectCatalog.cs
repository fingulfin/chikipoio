using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Every status effect a project uses, so saves can restore them by ID and the Helper can list them.</summary>
    [CreateAssetMenu(fileName = "Status Effect Catalog", menuName = "Malbers/Inventory V3/Status Effect Catalog", order = 41)]
    public sealed class InventoryStatusEffectCatalog : ScriptableObject
    {
        [SerializeField] private List<InventoryStatusEffectDefinition> effects = new List<InventoryStatusEffectDefinition>();
        [Tooltip("Combinations of effects that do something extra (Soaked + Shocked = Electrocuted). Checked in this order: the first match wins.")]
        [SerializeField] private List<InventoryStatusReaction> reactions = new List<InventoryStatusReaction>();

        public IReadOnlyList<InventoryStatusEffectDefinition> Effects => effects;
        public IReadOnlyList<InventoryStatusReaction> Reactions => reactions ?? (reactions = new List<InventoryStatusReaction>());

        public InventoryStatusEffectDefinition GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (InventoryStatusEffectDefinition effect in effects)
                if (effect != null && effect.EffectId == id) return effect;
            return null;
        }

        public bool Contains(InventoryStatusEffectDefinition effect) => effect != null && effects.Contains(effect);

        public void SetReactions(IEnumerable<InventoryStatusReaction> values) =>
            reactions = new List<InventoryStatusReaction>((values ?? Enumerable.Empty<InventoryStatusReaction>()).Where(value => value != null).Distinct());

        public void SetEffects(IEnumerable<InventoryStatusEffectDefinition> values) =>
            effects = new List<InventoryStatusEffectDefinition>((values ?? Enumerable.Empty<InventoryStatusEffectDefinition>()).Where(value => value != null).Distinct());
    }
}
