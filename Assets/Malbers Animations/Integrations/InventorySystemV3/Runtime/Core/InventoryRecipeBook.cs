using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryRecipeBook
    {
        private readonly HashSet<string> learnedRecipeIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> pinnedRecipeIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> seenRecipeIds = new HashSet<string>(StringComparer.Ordinal);

        public event Action Changed;
        public event Action<InventoryRecipeDefinition> Learned;

        public int Count => learnedRecipeIds.Count;

        public bool IsLearned(string recipeId)
        {
            return !string.IsNullOrWhiteSpace(recipeId) && learnedRecipeIds.Contains(recipeId);
        }

        public bool Learn(InventoryRecipeDefinition recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.RecipeId) || !learnedRecipeIds.Add(recipe.RecipeId))
            {
                return false;
            }

            Changed?.Invoke();
            Learned?.Invoke(recipe);
            return true;
        }

        /// <summary>
        /// Learns every catalog recipe marked learned by default, without raising <see cref="Learned"/>. Loading calls it
        /// after restoring a save, so default recipes are always known, including ones added after the save was made.
        /// Returns the number added.
        /// </summary>
        public int LearnDefaults(InventoryRecipeCatalog catalog)
        {
            if (catalog == null) return 0;
            int added = 0;
            foreach (InventoryRecipeDefinition recipe in catalog.Recipes)
            {
                if (recipe != null && recipe.LearnedByDefault && !string.IsNullOrWhiteSpace(recipe.RecipeId) &&
                    learnedRecipeIds.Add(recipe.RecipeId))
                {
                    added++;
                }
            }

            if (added > 0) Changed?.Invoke();
            return added;
        }

        public IEnumerable<string> Capture()
        {
            return learnedRecipeIds;
        }

        /// <summary>Recipes the player pinned to the HUD tracker. Pins do not require the recipe to be learned.</summary>
        public IEnumerable<string> PinnedRecipeIds => pinnedRecipeIds;
        public IEnumerable<string> SeenRecipeIds => seenRecipeIds;
        public int PinnedCount => pinnedRecipeIds.Count;

        public bool IsPinned(string recipeId) => !string.IsNullOrWhiteSpace(recipeId) && pinnedRecipeIds.Contains(recipeId);
        public bool IsSeen(string recipeId) => !string.IsNullOrWhiteSpace(recipeId) && seenRecipeIds.Contains(recipeId);

        /// <summary>A learned recipe the player has not looked at yet.</summary>
        public bool IsNew(string recipeId) => IsLearned(recipeId) && !IsSeen(recipeId);

        public bool SetPinned(InventoryRecipeDefinition recipe, bool pinned)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.RecipeId)) return false;
            bool changed = pinned ? pinnedRecipeIds.Add(recipe.RecipeId) : pinnedRecipeIds.Remove(recipe.RecipeId);
            if (changed) Changed?.Invoke();
            return changed;
        }

        public bool MarkSeen(InventoryRecipeDefinition recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.RecipeId) || !seenRecipeIds.Add(recipe.RecipeId)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>All-or-nothing restore of pinned and seen recipes. Unknown or duplicate IDs are rejected.</summary>
        public bool TryRestoreMarks(IEnumerable<string> pinned, IEnumerable<string> seen, InventoryRecipeCatalog catalog, out string error)
        {
            if (!CanRestoreMarks(pinned, seen, catalog, out HashSet<string> nextPinned, out HashSet<string> nextSeen, out error)) return false;
            pinnedRecipeIds.Clear();
            pinnedRecipeIds.UnionWith(nextPinned);
            seenRecipeIds.Clear();
            seenRecipeIds.UnionWith(nextSeen);
            Changed?.Invoke();
            return true;
        }

        public bool CanRestoreMarks(IEnumerable<string> pinned, IEnumerable<string> seen, InventoryRecipeCatalog catalog, out string error)
        {
            return CanRestoreMarks(pinned, seen, catalog, out _, out _, out error);
        }

        private static bool CanRestoreMarks(IEnumerable<string> pinned, IEnumerable<string> seen, InventoryRecipeCatalog catalog,
            out HashSet<string> nextPinned, out HashSet<string> nextSeen, out string error)
        {
            nextPinned = new HashSet<string>(StringComparer.Ordinal);
            nextSeen = new HashSet<string>(StringComparer.Ordinal);
            if (catalog == null)
            {
                error = "Recipe catalog is required.";
                return false;
            }

            foreach ((IEnumerable<string> source, HashSet<string> target, string label) in new[]
                     { (pinned, nextPinned, "pinned"), (seen, nextSeen, "seen") })
            {
                foreach (string recipeId in source ?? Array.Empty<string>())
                {
                    if (!catalog.TryGet(recipeId, out _) || !target.Add(recipeId))
                    {
                        error = $"The {label} recipe list contains unknown or duplicate recipe ID '{recipeId}'.";
                        return false;
                    }
                }
            }

            error = string.Empty;
            return true;
        }

        public bool TryRestore(IEnumerable<string> recipeIds, InventoryRecipeCatalog catalog, out string error)
        {
            if (catalog == null)
            {
                error = "Recipe catalog is required.";
                return false;
            }

            var restored = new HashSet<string>(StringComparer.Ordinal);
            foreach (string recipeId in recipeIds ?? Array.Empty<string>())
            {
                if (!catalog.TryGet(recipeId, out _) || !restored.Add(recipeId))
                {
                    error = $"Recipe book contains unknown or duplicate recipe ID '{recipeId}'.";
                    return false;
                }
            }

            learnedRecipeIds.Clear();
            learnedRecipeIds.UnionWith(restored);
            error = string.Empty;
            Changed?.Invoke();
            return true;
        }
    }
}
