using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName="Modify Combat", menuName="Malbers/Inventory V3/Actions/Modify Combat")]
    public sealed class InventoryCombatModifierAction : InventoryItemAction
    {
        [SerializeField] private InventoryCombatModifier modifier; [SerializeField] private float value;
        public override string Description=>$"Modify {modifier} by {value:g}";
        public override bool CanExecute(in InventoryItemActionContext context,out string reason){var receiver=InventoryActionReceiverUtility.Find<IInventoryCombatModifierReceiver>(context.Actor);if(receiver==null){reason=$"'{context.Actor?.name ?? "Actor"}' cannot receive combat modifiers.";return false;}return receiver.CanModifyCombat(modifier,value,out reason);}
        public override void Execute(in InventoryItemActionContext context)=>InventoryActionReceiverUtility.Find<IInventoryCombatModifierReceiver>(context.Actor)?.ModifyCombat(modifier,value);
#if UNITY_EDITOR
        public void EditorSetData(InventoryCombatModifier type,float amount){modifier=type;value=amount;}
#endif
    }
}
