using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Reverse lookups over the item and recipe catalogs, for tooltips: which items cure a status effect, and which
    /// recipes make an item. Built on first use and rebuilt when a different catalog is asked for; no allocation after.
    /// </summary>
    public static class InventoryContentIndex
    {
        private static InventoryItemCatalog curesCatalog;
        private static int curesCount = -1;
        private static readonly List<(InventoryItemDefinition Item, InventoryRemoveStatusEffectAction Action)> cures =
            new List<(InventoryItemDefinition, InventoryRemoveStatusEffectAction)>();

        private static InventoryRecipeCatalog recipesCatalog;
        private static int recipesCount = -1;
        private static readonly Dictionary<InventoryItemDefinition, List<InventoryRecipeDefinition>> producers =
            new Dictionary<InventoryItemDefinition, List<InventoryRecipeDefinition>>();
        private static readonly List<InventoryRecipeDefinition> none = new List<InventoryRecipeDefinition>();

        /// <summary>Adds to <paramref name="into"/> every item in <paramref name="catalog"/> whose Use removes <paramref name="effect"/>.</summary>
        public static int CuresFor(InventoryItemCatalog catalog, InventoryStatusEffectDefinition effect, List<InventoryItemDefinition> into)
        {
            if (catalog == null || effect == null || into == null) return 0;
            EnsureCures(catalog);
            int before = into.Count;
            foreach ((InventoryItemDefinition item, InventoryRemoveStatusEffectAction action) in cures)
            {
                if (into.Contains(item) || !Removes(action, effect)) continue;
                into.Add(item);
            }
            return into.Count - before;
        }

        /// <summary>Every recipe in <paramref name="catalog"/> whose result is <paramref name="item"/>.</summary>
        public static IReadOnlyList<InventoryRecipeDefinition> RecipesMaking(InventoryRecipeCatalog catalog, InventoryItemDefinition item)
        {
            if (catalog == null || item == null) return none;
            EnsureRecipes(catalog);
            return producers.TryGetValue(item, out List<InventoryRecipeDefinition> list) ? list : none;
        }

        /// <summary>Forgets both indexes (after catalogs change in the editor).</summary>
        public static void Clear()
        {
            curesCatalog = null;
            recipesCatalog = null;
            curesCount = recipesCount = -1;
            cures.Clear();
            producers.Clear();
        }

        private static bool Removes(InventoryRemoveStatusEffectAction action, InventoryStatusEffectDefinition effect)
        {
            foreach (InventoryStatusEffectDefinition value in action.Effects)
                if (value != null && (value == effect || value.EffectId == effect.EffectId)) return true;
            foreach (string tag in action.Tags)
                if (effect.HasTag(tag)) return true;
            return false;
        }

        private static void EnsureCures(InventoryItemCatalog catalog)
        {
            if (catalog == curesCatalog && catalog.Items.Count == curesCount) return;
            curesCatalog = catalog;
            curesCount = catalog.Items.Count;
            cures.Clear();
            foreach (InventoryItemDefinition item in catalog.Items)
            {
                if (item == null) continue;
                foreach (InventoryItemAction action in item.GetActions(InventoryItemActionPhase.Use))
                    if (action is InventoryRemoveStatusEffectAction remove) cures.Add((item, remove));
            }
        }

        private static void EnsureRecipes(InventoryRecipeCatalog catalog)
        {
            if (catalog == recipesCatalog && catalog.Recipes.Count == recipesCount) return;
            recipesCatalog = catalog;
            recipesCount = catalog.Recipes.Count;
            producers.Clear();
            foreach (InventoryRecipeDefinition recipe in catalog.Recipes)
            {
                if (recipe == null || recipe.Output == null) continue;
                if (!producers.TryGetValue(recipe.Output, out List<InventoryRecipeDefinition> list))
                    producers[recipe.Output] = list = new List<InventoryRecipeDefinition>();
                list.Add(recipe);
            }
        }
    }
}
