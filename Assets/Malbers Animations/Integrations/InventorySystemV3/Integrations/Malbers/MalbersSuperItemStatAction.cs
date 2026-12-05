using System.Linq;
using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>How the action changes the resolved Super Item stat.</summary>
    public enum InventorySuperItemStatOp { Modify, Set, RestoreToMaximum, Enable, Disable }

    /// <summary>Which equipped Super Item the action targets.</summary>
    public enum InventorySuperItemTarget { ThisItem, ActiveMainHand }

    /// <summary>
    /// Buffs or debuffs a stat on the character's equipped Super Item (e.g. a weapon's damage, charge, or
    /// durability). Best used while the item is already equipped — on the item's own Use/Equip actions, or on a
    /// consumable that targets the active weapon. Requires the Malbers Super Item system.
    /// </summary>
    [CreateAssetMenu(fileName = "Super Item Stat", menuName = "Malbers/Inventory V3/Actions/Super Item Stat")]
    public sealed class MalbersSuperItemStatAction : InventoryItemAction
    {
        [SerializeField] private StatID stat;
        [SerializeField] private InventorySuperItemStatOp operation = InventorySuperItemStatOp.Modify;
        [InventoryShowIf(nameof(operation), InventorySuperItemStatOp.Modify, InventorySuperItemStatOp.Set)]
        [SerializeField] private float value = 10f;
        [Tooltip("This Item resolves the Super Item created for this action's item; Active Main Hand targets the currently equipped weapon.")]
        [SerializeField] private InventorySuperItemTarget target = InventorySuperItemTarget.ThisItem;

        public override string Description
        {
            get
            {
                if (stat == null) return "Modify an equipped item stat";
                switch (operation)
                {
                    case InventorySuperItemStatOp.RestoreToMaximum: return $"Restore {stat.name} to maximum on the equipped item";
                    case InventorySuperItemStatOp.Enable: return $"Enable {stat.name} on the equipped item";
                    case InventorySuperItemStatOp.Disable: return $"Disable {stat.name} on the equipped item";
                    case InventorySuperItemStatOp.Set: return $"Set {stat.name} to {value:g} on the equipped item";
                    default: return $"{(value >= 0 ? "Buff" : "Debuff")} {stat.name} by {value:g} on the equipped item";
                }
            }
        }

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (stat == null) { reason = "Assign the item stat to change."; return false; }
            SuperItem item = ResolveSuperItem(context);
            if (item == null) { reason = "No equipped Super Item was found for this action."; return false; }
            if (item.Stat_Get(stat) == null) { reason = $"'{item.name}' has no '{stat.name}' stat."; return false; }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            SuperItem item = ResolveSuperItem(context);
            IMStat resolved = item != null ? item.Stat_Get(stat) : null;
            if (resolved == null) return;
            switch (operation)
            {
                case InventorySuperItemStatOp.Set: resolved.SetValue(value); break;
                case InventorySuperItemStatOp.RestoreToMaximum: resolved.Reset_to_Max(); break;
                case InventorySuperItemStatOp.Enable: resolved.SetActive(true); break;
                case InventorySuperItemStatOp.Disable: resolved.SetActive(false); break;
                default: resolved.Modify(value); break;
            }
        }

        private SuperItem ResolveSuperItem(in InventoryItemActionContext context)
        {
            if (context.Actor == null) return null;
            if (target == InventorySuperItemTarget.ActiveMainHand)
            {
                SuperItemManager manager = FindComponent<SuperItemManager>(context.Actor);
                return manager != null ? ActiveItem(manager) : null;
            }
            MalbersSuperItemBridge bridge = FindComponent<MalbersSuperItemBridge>(context.Actor);
            string instanceId = context.Slot != null ? context.Slot.InstanceId : null;
            string itemId = context.Item != null ? context.Item.ItemId : null;
            return bridge != null && bridge.TryGetSuperItem(instanceId, itemId, out SuperItem resolved) ? resolved : null;
        }

        private static SuperItem ActiveItem(SuperItemManager manager)
        {
            if (manager.EquipPoints == null) return null;
            SuperItem rightHand = null;
            SuperItem any = null;
            foreach (SEquipPoint point in manager.EquipPoints)
            {
                if (point == null || point.Item == null || !point.Item.IsEquipped) continue;
                any = point.Item;
                if (point.Side == WeaponSide.Right) { rightHand = point.Item; break; }
            }
            return rightHand != null ? rightHand : any;
        }

        private static T FindComponent<T>(GameObject actor) where T : Component
        {
            T found = actor.GetComponentInParent<T>();
            return found != null ? found : actor.GetComponentInChildren<T>(true);
        }

#if UNITY_EDITOR
        public void EditorConfigure(StatID id, InventorySuperItemStatOp op, float amount, InventorySuperItemTarget who)
        {
            stat = id;
            operation = op;
            value = amount;
            target = who;
        }
#endif
    }
}
