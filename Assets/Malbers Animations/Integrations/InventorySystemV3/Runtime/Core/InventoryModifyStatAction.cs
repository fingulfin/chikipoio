using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName="Modify Inventory Stat", menuName="Malbers/Inventory V3/Actions/Modify Stat")]
    public sealed class InventoryModifyStatAction : InventoryItemAction
    {
        [SerializeField] private string statId="Health"; [SerializeField] private InventoryStatOperation operation; [InventoryShowIf(nameof(operation), InventoryStatOperation.RestoreToMaximum, Not = true), SerializeField] private float value=10f;
        public override string Description => operation == InventoryStatOperation.RestoreToMaximum ? $"Restore {statId} to maximum" : $"{operation} {value:g} {statId}";
        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        { var receiver=InventoryActionReceiverUtility.Find<IInventoryStatReceiver>(context.Actor); if(receiver==null){reason=$"'{context.Actor?.name ?? "Actor"}' cannot receive stat changes.";return false;} return receiver.CanModifyStat(statId,operation,value,out reason); }
        public override void Execute(in InventoryItemActionContext context)=>InventoryActionReceiverUtility.Find<IInventoryStatReceiver>(context.Actor)?.ModifyStat(statId,operation,value);
#if UNITY_EDITOR
        public void EditorSetData(string id, InventoryStatOperation mode, float amount){statId=id;operation=mode;value=amount;}
#endif
    }
}
