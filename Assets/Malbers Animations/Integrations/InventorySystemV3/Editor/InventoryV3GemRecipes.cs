using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Builds the gem combine chain as ordinary recipes: three of a gem make one of the gem it upgrades to. Recipes are
    /// explicit items and quantities, so they craft, preview, and save like any other recipe.
    /// </summary>
    public static class InventoryV3GemRecipes
    {
        public const int GemsPerCombine = 3;

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Generate Gem Combine Recipes")]
        private static void GenerateFromMenu()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);
            var station = AssetDatabase.LoadAssetAtPath<InventoryStationType>(InventoryV3StationWindowSetup.ForgePath);
            List<InventoryRecipeDefinition> recipes = GenerateAssets(catalog, station, InventoryV3StationWindowSetup.RecipeFolder);
            Debug.Log($"[Inventory V3] Generated {recipes.Count} gem combine recipe(s). Add them to your recipe catalog to use them.");
        }

        /// <summary>The recipe that combines <paramref name="gem"/>, or null for the top of its chain.</summary>
        public static bool Combines(InventorySocketableDefinition gem) =>
            gem != null && gem.Kind == InventorySocketableKind.Gem && gem.Item != null && gem.UpgradesTo != null && gem.UpgradesTo.Item != null;

        /// <summary>In-memory recipes for every gem that upgrades. Callers own (and destroy) the returned instances.</summary>
        public static List<InventoryRecipeDefinition> BuildChain(IEnumerable<InventorySocketableDefinition> gems, InventoryStationType station)
        {
            var recipes = new List<InventoryRecipeDefinition>();
            foreach (InventorySocketableDefinition gem in (gems ?? Enumerable.Empty<InventorySocketableDefinition>()).Where(Combines))
            {
                var recipe = ScriptableObject.CreateInstance<InventoryRecipeDefinition>();
                Fill(recipe, gem, station);
                recipes.Add(recipe);
            }

            return recipes;
        }

        /// <summary>Creates or updates one recipe asset per gem that upgrades.</summary>
        public static List<InventoryRecipeDefinition> GenerateAssets(InventoryModificationCatalog catalog, InventoryStationType station, string folder)
        {
            var recipes = new List<InventoryRecipeDefinition>();
            if (catalog == null || string.IsNullOrEmpty(folder)) return recipes;
            foreach (InventorySocketableDefinition gem in catalog.Socketables.Where(Combines))
            {
                string path = $"{folder}/Combine{Sanitize(gem.UpgradesTo.DisplayName)}Recipe.asset";
                var recipe = AssetDatabase.LoadAssetAtPath<InventoryRecipeDefinition>(path);
                if (recipe == null)
                {
                    recipe = ScriptableObject.CreateInstance<InventoryRecipeDefinition>();
                    AssetDatabase.CreateAsset(recipe, path);
                }

                Fill(recipe, gem, station);
                EditorUtility.SetDirty(recipe);
                recipes.Add(recipe);
            }

            AssetDatabase.SaveAssets();
            return recipes;
        }

        private static void Fill(InventoryRecipeDefinition recipe, InventorySocketableDefinition gem, InventoryStationType station)
        {
            InventoryItemDefinition output = gem.UpgradesTo.Item;
            recipe.EditorSetData("gem-combine." + gem.SocketableId, $"Combine {output.DisplayName}",
                $"Fuse {GemsPerCombine} {gem.DisplayName} into one {output.DisplayName}.", output.Icon, output, output, 1,
                new[] { new InventoryRecipeIngredient(gem.Item, GemsPerCombine) }, 1f, true);
            recipe.EditorSetPresentation(output.Rarity, InventoryRecipeDifficulty.Normal, InventoryCookingPolicy.OneWayTiming);
            recipe.EditorSetWorkbench(station != null ? new[] { station } : null, 1, InventoryCraftPresentation.Instant);
        }

        private static string Sanitize(string value) => new string((value ?? "Gem").Where(char.IsLetterOrDigit).ToArray());
    }
}
