using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryCraftingService
    {
        public int GetMaximumCraftable(
            InventoryRecipeDefinition recipe,
            InventoryRecipeBook recipeBook,
            InventoryContainer inventory)
        {
            return GetMaximumCraftable(recipe, recipeBook, inventory, null);
        }

        /// <param name="isInstanceReserved">
        /// Returns true for physical instances that must never be used as ingredients, such as equipped items
        /// (they remain in the container while bound to the loadout). Null allows every instance.
        /// </param>
        public int GetMaximumCraftable(
            InventoryRecipeDefinition recipe,
            InventoryRecipeBook recipeBook,
            InventoryContainer inventory,
            Predicate<string> isInstanceReserved)
        {
            if (recipe == null || recipeBook == null || inventory == null || !recipeBook.IsLearned(recipe.RecipeId))
            {
                return 0;
            }

            int maximum = int.MaxValue;
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item == null)
                {
                    return 0;
                }

                maximum = Math.Min(
                    maximum,
                    inventory.GetTotalQuantity(ingredient.Item.ItemId, isInstanceReserved) / ingredient.Quantity);
            }

            if (maximum == int.MaxValue)
            {
                return 0;
            }

            // Output capacity is not monotonic in quantity (consuming a whole stack can free the slot the output
            // needs), so search downward rather than bisecting.
            for (int quantity = maximum; quantity > 0; quantity--)
            {
                if (CanApply(recipe, inventory, quantity, false, isInstanceReserved, out _))
                {
                    return quantity;
                }
            }

            return 0;
        }

        public InventoryOperationResult Craft(
            InventoryRecipeDefinition recipe,
            InventoryRecipeBook recipeBook,
            InventoryContainer inventory,
            int quantity,
            bool perfect)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            return Craft(recipe, recipeBook, inventory, quantity, perfect, null);
        }

        /// <param name="isInstanceReserved">
        /// Returns true for physical instances that must never be consumed, such as equipped items. Null allows
        /// every instance.
        /// </param>
        public InventoryOperationResult Craft(
            InventoryRecipeDefinition recipe,
            InventoryRecipeBook recipeBook,
            InventoryContainer inventory,
            int quantity,
            bool perfect,
            Predicate<string> isInstanceReserved)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            if (recipe == null || recipeBook == null || inventory == null || quantity <= 0)
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidQuantity, "A valid crafting request is required.");
            }

            if (!recipeBook.IsLearned(recipe.RecipeId))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The recipe has not been learned.");
            }

            if (!CanApply(recipe, inventory, quantity, perfect, isInstanceReserved, out InventoryContainer working))
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.MissingItem, "Ingredients or output capacity are insufficient.");
            }

            if (!inventory.TryRestore(working.Capture(), out string error))
            {
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, error);
            }

            return InventoryOperationResult.Success(quantity * recipe.OutputQuantity);
        }

        // ─── Station crafting ────────────────────────────────────────────────────────────────────────────────────
        // Request-based crafting adds stations and tiers, currency costs, byproducts, upgrade recipes that keep the
        // ingredient's instance, and an optional progression provider. The overloads above keep their behaviour.

        /// <summary>Describes what a craft would do without changing anything.</summary>
        public InventoryCraftPreview Preview(in InventoryCraftRequest request)
        {
            var preview = new InventoryCraftPreview(request);
            InventoryRecipeDefinition recipe = request.Recipe;
            if (recipe == null || request.RecipeBook == null || request.Inventory == null || request.Quantity <= 0)
            {
                preview.BlockReason = InventoryStationBlockReason.InvalidRequest;
                preview.ReasonText = "A recipe, recipe book, inventory, and a positive quantity are required.";
                return preview;
            }

            int quantity = request.Quantity;
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item == null) continue;
                preview.Ingredients.Add(new InventoryIngredientStatus(ingredient.Item,
                    request.Inventory.GetTotalQuantity(ingredient.Item.ItemId, request.IsInstanceReserved),
                    ingredient.Quantity * quantity));
            }

            foreach (InventoryCurrencyPrice cost in recipe.CurrencyCosts)
            {
                if (cost?.Currency == null || cost.Amount <= 0) continue;
                long balance = request.Ledger != null ? request.Ledger.GetBalance(cost.Currency.CurrencyId) : 0;
                preview.CurrencyCosts.Add(new InventoryCurrencyCostStatus(cost.Currency, cost.Amount * quantity, balance));
            }

            InventoryItemDefinition output = request.Perfect ? recipe.PerfectOutput : recipe.Output;
            if (output != null)
            {
                int produced = recipe.PreserveInstance ? 1 : recipe.OutputQuantity * quantity;
                preview.Outputs.Add(new InventoryOutputPreview(output, produced, produced, 1f, false));
            }

            foreach (InventoryRecipeByproduct byproduct in recipe.Byproducts)
            {
                if (byproduct?.Item == null || byproduct.Chance <= 0f) continue;
                preview.Outputs.Add(new InventoryOutputPreview(byproduct.Item, byproduct.MinimumQuantity,
                    byproduct.MaximumQuantity, ByproductChance(byproduct.Chance, QualityBonus(request)), true));
            }

            if (preview.Outputs.Any(value => value.IsByproduct))
                preview.Warnings.Add("Byproducts that do not fit in the inventory are not added.");

            preview.Duration = recipe.Presentation == InventoryCraftPresentation.Timed
                ? recipe.TimedDuration * quantity
                : recipe.CookDuration;
            preview.Xp = request.Progression != null && !string.IsNullOrWhiteSpace(recipe.ProgressionDisciplineId)
                ? recipe.ProgressionXp * quantity
                : 0;
            preview.MaximumCraftable = GetMaximumCraftable(request);

            if (!Evaluate(request, out InventoryStationBlockReason reason, out string text))
            {
                preview.BlockReason = reason;
                preview.ReasonText = text;
            }
            else if (!TryBuild(request, null, out _, out _, out string buildError))
            {
                preview.BlockReason = InventoryStationBlockReason.InventoryFull;
                preview.ReasonText = buildError;
            }

            return preview;
        }

        /// <summary>Largest quantity that can be crafted now, including station, currency, and capacity limits.</summary>
        public int GetMaximumCraftable(in InventoryCraftRequest request)
        {
            InventoryRecipeDefinition recipe = request.Recipe;
            if (recipe == null || request.RecipeBook == null || request.Inventory == null ||
                !request.RecipeBook.IsLearned(recipe.RecipeId) || !recipe.IsAvailableAt(request.Station, request.StationTier))
            {
                return 0;
            }

            if (recipe.PreserveInstance)
            {
                InventoryCraftRequest single = request.WithQuantity(1);
                return Evaluate(single, out _, out _) && TryBuild(single, null, out _, out _, out _) ? 1 : 0;
            }

            long maximum = int.MaxValue;
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item == null) return 0;
                maximum = Math.Min(maximum,
                    request.Inventory.GetTotalQuantity(ingredient.Item.ItemId, request.IsInstanceReserved) / ingredient.Quantity);
            }

            foreach (KeyValuePair<string, long> cost in SumCosts(recipe, 1))
            {
                if (request.Ledger == null) return 0;
                maximum = Math.Min(maximum, request.Ledger.GetBalance(cost.Key) / cost.Value);
            }

            if (maximum >= int.MaxValue) return 0;

            // Output capacity is not monotonic in quantity, so search downward rather than bisecting.
            for (int quantity = (int)maximum; quantity > 0; quantity--)
            {
                if (TryBuild(request.WithQuantity(quantity), null, out _, out _, out _)) return quantity;
            }

            return 0;
        }

        /// <summary>Crafts atomically: ingredients, currency, outputs, and byproducts commit together or not at all.</summary>
        public InventoryStationOperationResult Craft(in InventoryCraftRequest request)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(InventoryChangeReason.Craft);
            if (!Evaluate(request, out InventoryStationBlockReason reason, out string text))
                return InventoryStationOperationResult.Failure(reason, text);

            Random random = request.Random ?? new Random();
            if (!TryBuild(request, random, out InventoryStationTransaction transaction, out InventoryStationOperationResult built,
                    out string buildError))
            {
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, buildError);
            }

            if (!transaction.TryCommit("Crafted " + request.Recipe.DisplayName, out string commitError))
                return InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, commitError);

            InventoryRecipeDefinition recipe = request.Recipe;
            if (request.Progression != null && !string.IsNullOrWhiteSpace(recipe.ProgressionDisciplineId) && recipe.ProgressionXp > 0)
                request.Progression.AwardXp(recipe.ProgressionDisciplineId, recipe.ProgressionXp * request.Quantity);

            return built;
        }

        /// <summary>The learned, station, tier, ingredient, and currency checks shared by instant and queued crafting.</summary>
        internal static bool CanStart(in InventoryCraftRequest request, out InventoryStationBlockReason reason, out string text) =>
            Evaluate(request, out reason, out text);

        private static bool Evaluate(in InventoryCraftRequest request, out InventoryStationBlockReason reason, out string text)
        {
            InventoryRecipeDefinition recipe = request.Recipe;
            reason = InventoryStationBlockReason.None;
            text = string.Empty;
            if (recipe == null || request.RecipeBook == null || request.Inventory == null || request.Quantity <= 0)
            {
                reason = InventoryStationBlockReason.InvalidRequest;
                text = "A recipe, recipe book, inventory, and a positive quantity are required.";
                return false;
            }

            if (!request.RecipeBook.IsLearned(recipe.RecipeId))
            {
                reason = InventoryStationBlockReason.NotLearned;
                text = "The recipe has not been learned.";
                return false;
            }

            if (!recipe.IsAvailableAt(request.Station, request.StationTier))
            {
                bool stationListed = request.Station != null && request.Station.Offers(InventoryStationTabs.Craft) &&
                                     (recipe.StationTypes.All(type => type == null) || recipe.StationTypes.Contains(request.Station));
                reason = stationListed ? InventoryStationBlockReason.StationTier : InventoryStationBlockReason.WrongStation;
                text = stationListed
                    ? $"Requires a tier {recipe.MinimumStationTier} station."
                    : "This recipe cannot be crafted here.";
                return false;
            }

            if (recipe.PreserveInstance && request.Quantity != 1)
            {
                reason = InventoryStationBlockReason.InvalidRequest;
                text = "Upgrade recipes craft one item at a time.";
                return false;
            }

            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item == null)
                {
                    reason = InventoryStationBlockReason.InvalidRequest;
                    text = "The recipe has an ingredient with no item.";
                    return false;
                }

                int have = request.Inventory.GetTotalQuantity(ingredient.Item.ItemId, request.IsInstanceReserved);
                if (have < ingredient.Quantity * request.Quantity)
                {
                    reason = InventoryStationBlockReason.MissingItems;
                    text = $"Missing {ingredient.Quantity * request.Quantity - have} {ingredient.Item.DisplayName}.";
                    return false;
                }
            }

            foreach (KeyValuePair<string, long> cost in SumCosts(recipe, request.Quantity))
            {
                if (request.Ledger == null || !request.Ledger.CanAfford(cost.Key, cost.Value))
                {
                    reason = InventoryStationBlockReason.Currency;
                    text = request.Ledger == null ? "This recipe costs currency, but no wallet is available." : $"Not enough '{cost.Key}'.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Applies the craft to a working copy. With a random source, byproducts are rolled and added where they fit;
        /// without one (previews and maximum checks) only guaranteed changes are applied.
        /// </summary>
        private static bool TryBuild(in InventoryCraftRequest request, Random random, out InventoryStationTransaction transaction,
            out InventoryStationOperationResult result, out string error)
        {
            InventoryRecipeDefinition recipe = request.Recipe;
            transaction = new InventoryStationTransaction(request.Inventory, request.Ledger);
            result = InventoryStationOperationResult.Success();
            error = string.Empty;
            InventoryContainer working = transaction.Working;
            InventoryItemState preserved = default;
            bool hasPreserved = false;

            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                int remaining = ingredient.Quantity * request.Quantity;
                if (recipe.PreserveInstance && !hasPreserved &&
                    TryTakeInstance(working, ingredient.Item.ItemId, request.IsInstanceReserved, out preserved))
                {
                    hasPreserved = true;
                    remaining--;
                }

                if (remaining > 0 && !working.Remove(ingredient.Item.ItemId, remaining, request.IsInstanceReserved).Succeeded)
                {
                    error = "Ingredients are no longer available.";
                    return false;
                }
            }

            InventoryItemDefinition output = request.Perfect ? recipe.PerfectOutput : recipe.Output;
            if (output == null)
            {
                error = "The recipe has no output.";
                return false;
            }

            if (recipe.PreserveInstance)
            {
                if (!hasPreserved || output.Stackable)
                {
                    error = "Upgrade recipes need a non-stackable ingredient instance and a non-stackable output.";
                    return false;
                }

                int durability = CarryDurability(preserved, output);
                var upgraded = new InventoryItemState(output, 1, durability, preserved.AcquiredOrder, preserved.InstanceId,
                    preserved.Modifications);
                if (!working.TryInsertExisting(upgraded, out _).Succeeded)
                {
                    error = "There is no room for the upgraded item.";
                    return false;
                }

                result.PreservedInstanceId = preserved.InstanceId;
                result.Produced.Add(new InventoryProducedItem(output, 1, false));
            }
            else
            {
                int produced = recipe.OutputQuantity * request.Quantity;
                if (working.GetAddableQuantity(output) < produced || working.Add(output, produced).QuantityChanged != produced)
                {
                    error = "Ingredients or output capacity are insufficient.";
                    return false;
                }

                result.Produced.Add(new InventoryProducedItem(output, produced, false));
            }

            foreach (KeyValuePair<string, long> cost in SumCosts(recipe, request.Quantity))
                transaction.AddCharge(cost.Key, cost.Value);

            if (random != null) RollByproducts(recipe, request.Quantity, random, working, result, QualityBonus(request));
            return true;
        }

        /// <summary>The progression provider's quality bonus for the recipe's discipline, or 0.</summary>
        internal static float QualityBonus(in InventoryCraftRequest request) =>
            request.Progression != null && request.Recipe != null && !string.IsNullOrWhiteSpace(request.Recipe.ProgressionDisciplineId)
                ? Math.Max(0f, request.Progression.GetQualityBonus(request.Recipe.ProgressionDisciplineId))
                : 0f;

        /// <summary>
        /// Percentage points (0.1 is ten) added to every byproduct chance, for example from a Scholar status effect. Set by
        /// the status system when play starts; null adds nothing.
        /// </summary>
        public static Func<float> ExtraByproductChance { get; set; }

        /// <summary>A byproduct's chance after the quality bonus and any extra chance, capped at certain.</summary>
        public static float ByproductChance(float chance, float qualityBonus)
        {
            float extra = ExtraByproductChance != null ? Math.Max(0f, ExtraByproductChance()) : 0f;
            return Math.Min(1f, chance * (1f + Math.Max(0f, qualityBonus)) + extra);
        }

        internal static void RollByproducts(InventoryRecipeDefinition recipe, int quantity, Random random,
            InventoryContainer working, InventoryStationOperationResult result, float qualityBonus = 0f)
        {
            var rolled = new List<KeyValuePair<InventoryItemDefinition, int>>();
            foreach (InventoryRecipeByproduct byproduct in recipe.Byproducts)
            {
                if (byproduct?.Item == null || byproduct.Chance <= 0f) continue;
                int total = 0;
                for (int unit = 0; unit < quantity; unit++)
                {
                    if (random.NextDouble() < ByproductChance(byproduct.Chance, qualityBonus))
                        total += random.Next(byproduct.MinimumQuantity, byproduct.MaximumQuantity + 1);
                }

                if (total > 0) rolled.Add(new KeyValuePair<InventoryItemDefinition, int>(byproduct.Item, total));
            }

            foreach (KeyValuePair<InventoryItemDefinition, int> entry in rolled)
            {
                int fits = Math.Min(entry.Value, working.GetAddableQuantity(entry.Key));
                int added = fits > 0 ? working.Add(entry.Key, fits).QuantityChanged : 0;
                if (added > 0) result.Produced.Add(new InventoryProducedItem(entry.Key, added, true));
                if (added < entry.Value) result.SkippedByproducts.Add(new InventoryProducedItem(entry.Key, entry.Value - added, true));
            }
        }

        private static bool TryTakeInstance(InventoryContainer working, string itemId, Predicate<string> isReserved,
            out InventoryItemState state)
        {
            state = default;
            for (int i = working.Capacity - 1; i >= 0; i--)
            {
                InventorySlotState slot = working.GetSlot(i);
                if (slot == null || slot.IsEmpty || string.IsNullOrEmpty(slot.InstanceId) ||
                    !string.Equals(slot.Definition.ItemId, itemId, StringComparison.Ordinal) ||
                    (isReserved != null && isReserved(slot.InstanceId)))
                {
                    continue;
                }

                state = InventoryItemState.FromSlot(slot);
                return working.RemoveInstance(slot.InstanceId).Succeeded;
            }

            return false;
        }

        /// <summary>
        /// Durability for an upgraded instance: the same fraction of the new maximum as the ingredient had of its own
        /// (60 / 100 becomes 72 / 120). An ingredient without durability yields a fully repaired output.
        /// </summary>
        public static int CarryDurability(InventoryItemState ingredient, InventoryItemDefinition output)
        {
            if (output == null || !output.UsesDurability) return 0;
            int previousMaximum = ingredient.Definition != null ? ingredient.Definition.MaxDurability : 0;
            if (previousMaximum <= 0) return output.MaxDurability;
            double fraction = Math.Max(0, Math.Min(ingredient.Durability, previousMaximum)) / (double)previousMaximum;
            return (int)Math.Round(fraction * output.MaxDurability, MidpointRounding.AwayFromZero);
        }

        private static IEnumerable<KeyValuePair<string, long>> SumCosts(InventoryRecipeDefinition recipe, int quantity)
        {
            var sums = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (InventoryCurrencyPrice cost in recipe.CurrencyCosts)
            {
                if (cost?.Currency == null || cost.Amount <= 0 || string.IsNullOrWhiteSpace(cost.Currency.CurrencyId)) continue;
                sums.TryGetValue(cost.Currency.CurrencyId, out long current);
                sums[cost.Currency.CurrencyId] = checked(current + cost.Amount * quantity);
            }

            return sums;
        }

        private static bool CanApply(
            InventoryRecipeDefinition recipe,
            InventoryContainer inventory,
            int quantity,
            bool perfect,
            Predicate<string> isInstanceReserved,
            out InventoryContainer working)
        {
            working = inventory.CreateWorkingCopy();
            foreach (InventoryRecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient?.Item == null ||
                    !working.Remove(ingredient.Item.ItemId, ingredient.Quantity * quantity, isInstanceReserved).Succeeded)
                {
                    return false;
                }
            }

            InventoryItemDefinition output = perfect ? recipe.PerfectOutput : recipe.Output;
            int outputQuantity = recipe.OutputQuantity * quantity;
            return output != null && working.GetAddableQuantity(output) >= outputQuantity &&
                   working.Add(output, outputQuantity).QuantityChanged == outputQuantity;
        }
    }
}
