using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName = "Inventory Recipe Catalog", menuName = "Malbers/Inventory V3/Recipe Catalog")]
    public sealed class InventoryRecipeCatalog : ScriptableObject
    {
        [SerializeField] private List<InventoryRecipeDefinition> recipes = new List<InventoryRecipeDefinition>();
        private readonly Dictionary<string, InventoryRecipeDefinition> byId =
            new Dictionary<string, InventoryRecipeDefinition>(StringComparer.Ordinal);

        public IReadOnlyList<InventoryRecipeDefinition> Recipes => recipes;

        private void OnEnable()
        {
            RebuildIndex();
        }

        public bool TryGet(string recipeId, out InventoryRecipeDefinition recipe)
        {
            if (byId.Count != recipes.Count)
            {
                RebuildIndex();
            }

            return byId.TryGetValue(recipeId ?? string.Empty, out recipe);
        }

        public void RebuildIndex()
        {
            byId.Clear();
            foreach (InventoryRecipeDefinition recipe in recipes)
            {
                if (recipe == null || string.IsNullOrWhiteSpace(recipe.RecipeId) || byId.ContainsKey(recipe.RecipeId))
                {
                    continue;
                }

                byId.Add(recipe.RecipeId, recipe);
            }
        }

#if UNITY_EDITOR
        public void EditorSetRecipes(IEnumerable<InventoryRecipeDefinition> definitions)
        {
            recipes = definitions != null
                ? new List<InventoryRecipeDefinition>(definitions)
                : new List<InventoryRecipeDefinition>();
            RebuildIndex();
        }
#endif
    }
}
