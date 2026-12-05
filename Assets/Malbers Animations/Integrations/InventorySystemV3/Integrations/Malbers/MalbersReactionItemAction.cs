using MalbersAnimations.Reactions;
using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    [CreateAssetMenu(fileName="Malbers Reaction Item Action",menuName="Malbers/Inventory V3/Actions/Malbers Reaction2")]
    public sealed class MalbersReactionItemAction : InventoryItemAction
    {
        [SerializeField] private Reaction2 reaction; [SerializeField,TextArea] private string description="Run Malbers Reaction2";
        public override string Description=>description;
        public override bool CanExecute(in InventoryItemActionContext context,out string reason){if(context.Actor==null||!reaction.IsValid){reason=context.Actor==null?"An action actor is required.":"Reaction2 has no reactions.";return false;}reaction.VerifyComponent(context.Actor.transform);reason=string.Empty;return true;}
        public override void Execute(in InventoryItemActionContext context)=>reaction.TryReact(context.Actor);
    }
}
