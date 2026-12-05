using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName="Change Durability", menuName="Malbers/Inventory V3/Actions/Change Durability")]
    public sealed class InventoryDurabilityAction : InventoryItemAction
    {
        [SerializeField] private int amount=-1;
        public override string Description=>$"Change durability by {amount}";
        public override bool CanExecute(in InventoryItemActionContext context,out string reason){if(context.Inventory==null||context.Slot==null||context.Slot.IsEmpty||!context.Item.UsesDurability||context.SlotIndex<0){reason="A durable inventory slot is required.";return false;}reason=string.Empty;return true;}
        public override void Execute(in InventoryItemActionContext context)=>context.Inventory.ChangeDurabilityAt(context.SlotIndex,amount);
#if UNITY_EDITOR
        public void EditorSetAmount(int value)=>amount=value;
#endif
    }
}
