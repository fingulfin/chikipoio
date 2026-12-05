using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Covers crafting paths that had no direct tests before the Workbench work began: maximum craftable,
    /// output capacity, perfect output, unlearned recipes, recipe learning, recipe-book restore validation,
    /// and the rule that equipped instances are never consumed as ingredients.
    /// </summary>
    public sealed class InventoryCraftingCoverageTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object createdObject in createdObjects)
            {
                Object.DestroyImmediate(createdObject);
            }
            createdObjects.Clear();
        }

        [Test]
        public void GetMaximumCraftable_IsBoundedByTheScarcestIngredient()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition wood = CreateItem("wood", "Wood", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 2), new InventoryRecipeIngredient(wood, 1));
            InventoryRecipeBook book = CreateLearnedBook(recipe);
            var inventory = new InventoryContainer(4);
            inventory.Add(apple, 7);
            inventory.Add(wood, 5);

            int maximum = new InventoryCraftingService().GetMaximumCraftable(recipe, book, inventory);

            Assert.That(maximum, Is.EqualTo(3));
        }

        [Test]
        public void GetMaximumCraftable_IsZeroForAnUnlearnedRecipe()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            var inventory = new InventoryContainer(4);
            inventory.Add(apple, 5);

            int maximum = new InventoryCraftingService().GetMaximumCraftable(recipe, new InventoryRecipeBook(), inventory);

            Assert.That(maximum, Is.Zero);
        }

        [Test]
        public void GetMaximumCraftable_AccountsForOutputCapacity()
        {
            // Two slots: apples (stack limit 20) and a full stone slot. Crafting consumes one apple per output,
            // so the apple slot is only freed when every apple is used; output stacks to 3.
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition stone = CreateItem("stone", "Stone", true, 1);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 3);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            InventoryRecipeBook book = CreateLearnedBook(recipe);
            var inventory = new InventoryContainer(2);
            inventory.Add(apple, 5);
            inventory.Add(stone, 1);

            int maximum = new InventoryCraftingService().GetMaximumCraftable(recipe, book, inventory);

            Assert.That(maximum, Is.Zero,
                "Crafting 1-4 leaves apples occupying the only other slot; crafting 5 frees it but exceeds the output stack of 3.");
        }

        [Test]
        public void Craft_RefusesWhenOutputDoesNotFit_AndLeavesInventoryUnchanged()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition stone = CreateItem("stone", "Stone", true, 1);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            InventoryRecipeBook book = CreateLearnedBook(recipe);
            var inventory = new InventoryContainer(2);
            inventory.Add(apple, 5);
            inventory.Add(stone, 1);

            InventoryOperationResult result = new InventoryCraftingService().Craft(recipe, book, inventory, 1, false);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(5));
            Assert.That(inventory.GetTotalQuantity("stone"), Is.EqualTo(1));
            Assert.That(inventory.GetTotalQuantity("baked"), Is.Zero);
        }

        [Test]
        public void Craft_PerfectResultAddsThePerfectOutput()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryItemDefinition golden = CreateItem("golden", "Golden Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, golden,
                new InventoryRecipeIngredient(apple, 1));
            InventoryRecipeBook book = CreateLearnedBook(recipe);
            var inventory = new InventoryContainer(4);
            inventory.Add(apple, 2);

            InventoryOperationResult result = new InventoryCraftingService().Craft(recipe, book, inventory, 2, true);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.GetTotalQuantity("golden"), Is.EqualTo(2));
            Assert.That(inventory.GetTotalQuantity("baked"), Is.Zero);
            Assert.That(inventory.GetTotalQuantity("apple"), Is.Zero);
        }

        [Test]
        public void Craft_RefusesAnUnlearnedRecipe_AndConsumesNothing()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            var inventory = new InventoryContainer(4);
            inventory.Add(apple, 3);

            InventoryOperationResult result =
                new InventoryCraftingService().Craft(recipe, new InventoryRecipeBook(), inventory, 1, false);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.MissingItem));
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(3));
        }

        [Test]
        public void LearnRecipeAction_LearnsTheItemsRecipeOnce()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            InventoryItemDefinition scroll = CreateItem("scroll", "Baked Apple Recipe", true, 5);
            scroll.EditorSetRecipeToLearn(recipe);
            InventoryLearnRecipeAction action = ScriptableObject.CreateInstance<InventoryLearnRecipeAction>();
            createdObjects.Add(action);
            var book = new InventoryRecipeBook();
            int learnedEvents = 0;
            book.Learned += _ => learnedEvents++;
            var context = new InventoryItemActionContext(scroll, null, new InventoryContainer(2), 0, null, book);

            Assert.That(action.CanExecute(context, out string reason), Is.True, reason);
            action.Execute(context);

            Assert.That(book.IsLearned(recipe.RecipeId), Is.True);
            Assert.That(learnedEvents, Is.EqualTo(1));
            Assert.That(action.CanExecute(context, out reason), Is.False, "An already-learned recipe cannot be learned again.");
            Assert.That(action.CanExecute(
                new InventoryItemActionContext(scroll, null, null, 0, null, null), out _), Is.False,
                "Learning requires a recipe book.");
        }

        [Test]
        public void RecipeBookRestore_RejectsUnknownIdsWithoutChangingState()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked, baked,
                new InventoryRecipeIngredient(apple, 1));
            InventoryRecipeCatalog catalog = CreateCatalog(recipe);
            var book = new InventoryRecipeBook();
            Assert.That(book.TryRestore(new[] { recipe.RecipeId }, catalog, out string error), Is.True, error);
            int changedEvents = 0;
            book.Changed += () => changedEvents++;

            bool unknownRestored = book.TryRestore(new[] { recipe.RecipeId, "missing-recipe" }, catalog, out error);
            bool duplicateRestored = book.TryRestore(new[] { recipe.RecipeId, recipe.RecipeId }, catalog, out _);

            Assert.That(unknownRestored, Is.False);
            Assert.That(error, Does.Contain("missing-recipe"));
            Assert.That(duplicateRestored, Is.False);
            Assert.That(book.Count, Is.EqualTo(1));
            Assert.That(book.IsLearned(recipe.RecipeId), Is.True);
            Assert.That(changedEvents, Is.Zero);
        }

        [Test]
        public void Craft_NeverConsumesAnEquippedIngredientInstance()
        {
            InventoryItemDefinition sword = CreateItem(
                "sword", "Sword", false, 1, InventoryEquipmentSlot.MainHand, durability: 100);
            InventoryItemDefinition reforged = CreateItem("reforged", "Reforged Sword", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("reforge", reforged, reforged,
                new InventoryRecipeIngredient(sword, 1));
            InventoryRecipeBook book = CreateLearnedBook(recipe);
            var inventory = new InventoryContainer(4);
            inventory.Add(sword, 1);
            inventory.Add(sword, 1);
            string spareId = inventory.GetSlot(0).InstanceId;
            string equippedId = inventory.GetSlot(1).InstanceId;
            var loadout = new EquipmentLoadout();
            Assert.That(loadout.Equip(sword, equippedId, sword.EquipmentSlotId).Succeeded, Is.True);
            var crafting = new InventoryCraftingService();

            Assert.That(crafting.GetMaximumCraftable(recipe, book, inventory, loadout.IsInstanceEquipped), Is.EqualTo(1));
            InventoryOperationResult result = crafting.Craft(recipe, book, inventory, 1, false, loadout.IsInstanceEquipped);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.FindByInstanceId(equippedId), Is.GreaterThanOrEqualTo(0),
                "The equipped sword must never be consumed as an ingredient.");
            Assert.That(inventory.FindByInstanceId(spareId), Is.LessThan(0));
            Assert.That(crafting.Craft(recipe, book, inventory, 1, false, loadout.IsInstanceEquipped).Succeeded, Is.False,
                "Only the equipped sword remains, so a second craft must be refused.");
            Assert.That(inventory.FindByInstanceId(equippedId), Is.GreaterThanOrEqualTo(0));
        }

        private InventoryRecipeCatalog CreateCatalog(params InventoryRecipeDefinition[] recipes)
        {
            InventoryRecipeCatalog catalog = ScriptableObject.CreateInstance<InventoryRecipeCatalog>();
            catalog.EditorSetRecipes(recipes);
            createdObjects.Add(catalog);
            return catalog;
        }

        private InventoryRecipeBook CreateLearnedBook(params InventoryRecipeDefinition[] recipes)
        {
            InventoryRecipeCatalog catalog = CreateCatalog(recipes);
            var book = new InventoryRecipeBook();
            var ids = new List<string>();
            foreach (InventoryRecipeDefinition recipe in recipes) ids.Add(recipe.RecipeId);
            Assert.That(book.TryRestore(ids, catalog, out string error), Is.True, error);
            return book;
        }

        private InventoryItemDefinition CreateItem(
            string id,
            string displayName,
            bool stackable,
            int stackLimit,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None,
            int durability = 0)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                id, displayName, displayName + " description", null, InventoryItemCategory.General,
                InventoryItemRarity.Common, stackable, stackLimit, 1f, false, true, string.Empty, equipmentSlot,
                true, true, 0, 0, durability);
            createdObjects.Add(item);
            return item;
        }

        private InventoryRecipeDefinition CreateRecipe(
            string id,
            InventoryItemDefinition output,
            InventoryItemDefinition perfectOutput,
            params InventoryRecipeIngredient[] ingredients)
        {
            InventoryRecipeDefinition recipe = ScriptableObject.CreateInstance<InventoryRecipeDefinition>();
            recipe.EditorSetData(id, id, id + " description", null, output, perfectOutput, 1, ingredients, 1f, true);
            createdObjects.Add(recipe);
            return recipe;
        }
    }
}
