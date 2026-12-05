using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName="Learn Inventory Recipe", menuName="Malbers/Inventory V3/Actions/Learn Recipe")]
    public sealed class InventoryLearnRecipeAction : InventoryItemAction
    {
        [SerializeField] private InventoryRecipeDefinition recipe;
        public override string Description => recipe != null ? $"Learn {recipe.DisplayName}" : "Learn the item's recipe";
        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            InventoryRecipeDefinition target = recipe != null ? recipe : context.Item?.RecipeToLearn;
            if (context.RecipeBook == null || target == null) { reason="A recipe book and recipe are required."; return false; }
            if (context.RecipeBook.IsLearned(target.RecipeId)) { reason=$"'{target.DisplayName}' is already learned."; return false; }
            reason=string.Empty; return true;
        }
        public override void Execute(in InventoryItemActionContext context) => context.RecipeBook.Learn(recipe != null ? recipe : context.Item.RecipeToLearn);
    }
}
