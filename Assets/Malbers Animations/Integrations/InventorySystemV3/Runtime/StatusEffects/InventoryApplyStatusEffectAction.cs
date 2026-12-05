using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that applies status effects to whoever uses the item (for example a stew that makes you Well Fed, or
    /// raw meat with a chance of Poisoned). Add it to an item's Use Actions.
    /// </summary>
    [CreateAssetMenu(fileName = "Apply Status Effect", menuName = "Malbers/Inventory V3/Actions/Apply Status Effect", order = 60)]
    public sealed class InventoryApplyStatusEffectAction : InventoryItemAction
    {
        [SerializeField] private List<InventoryStatusEffectApplication> effects = new List<InventoryStatusEffectApplication>();

        public IReadOnlyList<InventoryStatusEffectApplication> Effects => effects;

        public override string Description => InventoryStatusEffectApplication.DescribeOnUse(effects);

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (context.Actor == null) { reason = "Nobody is using the item."; return false; }
            if (effects.Count == 0 || effects.TrueForAll(value => value?.effect == null)) { reason = "Choose at least one status effect."; return false; }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context) =>
            InventoryStatusEffects.ApplyAll(context.Actor, effects, context.Item != null ? "used:" + context.Item.ItemId : null);

        public void SetEffects(IEnumerable<InventoryStatusEffectApplication> values) =>
            effects = new List<InventoryStatusEffectApplication>(values ?? System.Array.Empty<InventoryStatusEffectApplication>());
    }
}
