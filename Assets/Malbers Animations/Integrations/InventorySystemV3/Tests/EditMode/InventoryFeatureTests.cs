using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryFeatureTests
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
        public void SplitStack_CreatesASecondStackWithoutChangingTotal()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            var inventory = new InventoryContainer(3);
            inventory.Add(apple, 12);

            InventoryOperationResult result = inventory.SplitStack(0, 1, 5);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(inventory.GetSlot(0).Quantity, Is.EqualTo(7));
            Assert.That(inventory.GetSlot(1).Quantity, Is.EqualTo(5));
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(12));
        }

        [Test]
        public void Sort_RarityDescendingPreservesDurability()
        {
            InventoryItemDefinition common = CreateItem("common", "Common", false, 1);
            InventoryItemDefinition rare = CreateItem(
                "rare", "Rare", false, 1, InventoryEquipmentSlot.MainHand, true, 10, 5, 100,
                InventoryItemRarity.Rare);
            var inventory = new InventoryContainer(3);
            inventory.Add(common, 1);
            inventory.Add(rare, 1);
            inventory.ChangeDurabilityAt(1, -25);

            inventory.Sort(InventorySortMode.RarityDescending);

            Assert.That(inventory.GetSlot(0).Definition, Is.SameAs(rare));
            Assert.That(inventory.GetSlot(0).Durability, Is.EqualTo(75));
        }

        [Test]
        public void LegacyInventorySave_DefaultsDurabilityToMaximum()
        {
            InventoryItemDefinition sword = CreateItem(
                "sword", "Sword", false, 1, InventoryEquipmentSlot.MainHand, true, 10, 5, 100);
            InventoryItemCatalog catalog = CreateItemCatalog(sword);
            var data = new InventorySaveData
            {
                schemaVersion = 1,
                containerId = "legacy",
                capacity = 2,
                slots = new List<InventorySlotSaveData>
                {
                    new InventorySlotSaveData { slotIndex = 0, itemId = "sword", quantity = 1 }
                }
            };
            var inventory = new InventoryContainer(2);

            InventoryPersistenceResult result = InventorySaveService.TryApplyJson(
                JsonUtility.ToJson(data), inventory, catalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.GetSlot(0).Durability, Is.EqualTo(100));
        }

        [Test]
        public void Transfer_MovesOnlyWhatTheDestinationCanHold()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 10);
            var source = new InventoryContainer(2);
            var destination = new InventoryContainer(1);
            source.Add(ore, 8);
            destination.Add(ore, 7);

            InventoryOperationResult result = InventoryTransferService.Transfer(source, destination, 0, 8);

            Assert.That(result.Code, Is.EqualTo(InventoryOperationCode.Partial));
            Assert.That(result.QuantityChanged, Is.EqualTo(3));
            Assert.That(source.GetTotalQuantity("ore"), Is.EqualTo(5));
            Assert.That(destination.GetTotalQuantity("ore"), Is.EqualTo(10));
        }

        [Test]
        public void Transfer_PreservesInstanceIdentityAndDurabilityForNonStackable()
        {
            InventoryItemDefinition sword = CreateItem(
                "sword", "Sword", false, 1, InventoryEquipmentSlot.MainHand, true, 0, 0, 100);
            var source = new InventoryContainer(2);
            var destination = new InventoryContainer(2);
            source.Add(sword, 1);
            source.ChangeDurabilityAt(0, -58); // 100 → 42, simulate wear
            string id = source.GetSlot(0).InstanceId;

            InventoryOperationResult result = InventoryTransferService.Transfer(source, destination, 0, 1);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(source.ContainsInstance(id), Is.False);
            Assert.That(destination.ContainsInstance(id), Is.True);
            Assert.That(destination.GetSlot(destination.FindByInstanceId(id)).Durability, Is.EqualTo(42));
        }

        [Test]
        public void WorldItem_RepickupPreservesInstanceIdAndDamagedDurability()
        {
            InventoryItemDefinition sword = CreateItem(
                "sword", "Sword", false, 1, InventoryEquipmentSlot.MainHand, true, 0, 0, 100);
            var inventory = new InventoryContainer(4);
            inventory.Add(sword, 1);
            inventory.ChangeDurabilityAt(0, -82); // 100 → 18
            InventorySlotState original = inventory.GetSlot(0);
            string id = original.InstanceId;

            // Simulate a drop: capture the exact state, then remove from the bag.
            InventoryItemState dropped = InventoryItemState.FromSlot(original);
            inventory.RemoveInstance(id);
            Assert.That(inventory.ContainsInstance(id), Is.False);

            // Simulate the re-pickup path that InventoryWorldItem now uses.
            InventoryOperationResult result = inventory.TryInsertExisting(dropped, out int slotIndex);

            Assert.That(result.Succeeded, Is.True);
            Assert.That(inventory.GetSlot(slotIndex).InstanceId, Is.EqualTo(id));
            Assert.That(inventory.GetSlot(slotIndex).Durability, Is.EqualTo(18));
        }

        [Test]
        public void Wallet_SpendCannotOverdraw()
        {
            var wallet = new InventoryCurrencyWallet();
            wallet.Add(InventoryCurrency.Gold, 50);

            Assert.That(wallet.TrySpend(InventoryCurrency.Gold, 51), Is.False);
            Assert.That(wallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(50));
            Assert.That(wallet.TrySpend(InventoryCurrency.Gold, 20), Is.True);
            Assert.That(wallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(30));
        }

        [Test]
        public void VendorPurchase_IsExactAndChargesSelectedCurrency()
        {
            InventoryItemDefinition potion = CreateItem("potion", "Potion", true, 10, buyPrice: 25, sellPrice: 12);
            var wallet = new InventoryCurrencyWallet();
            wallet.Add(InventoryCurrency.Silver, 1000);
            var inventory = new InventoryContainer(3);

            InventoryVendorOperationResult result = new InventoryVendorService().Purchase(
                potion, 2, InventoryCurrency.Silver, wallet, inventory);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.GetTotalQuantity("potion"), Is.EqualTo(2));
            Assert.That(wallet.GetBalance(InventoryCurrency.Silver), Is.EqualTo(500));
        }

        [Test]
        public void VendorPurchase_DoesNotChargeWhenInventoryIsFull()
        {
            InventoryItemDefinition sword = CreateItem("sword", "Sword", false, 1, buyPrice: 100, sellPrice: 40);
            InventoryItemDefinition axe = CreateItem("axe", "Axe", false, 1);
            var wallet = new InventoryCurrencyWallet();
            wallet.Add(InventoryCurrency.Gold, 500);
            var inventory = new InventoryContainer(1);
            inventory.Add(axe, 1);

            InventoryVendorOperationResult result = new InventoryVendorService().Purchase(
                sword, 1, InventoryCurrency.Gold, wallet, inventory);

            Assert.That(result.Code, Is.EqualTo(InventoryVendorOperationCode.InventoryFull));
            Assert.That(wallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(500));
        }

        [Test]
        public void VendorSell_RejectsProtectedItem()
        {
            InventoryItemDefinition key = CreateItem("key", "Key", false, 1, sellable: false);
            var wallet = new InventoryCurrencyWallet();
            var inventory = new InventoryContainer(2);
            inventory.Add(key, 1);

            InventoryVendorOperationResult result = new InventoryVendorService().Sell(
                key, 1, InventoryCurrency.Gold, wallet, inventory);

            Assert.That(result.Code, Is.EqualTo(InventoryVendorOperationCode.NotSellable));
            Assert.That(inventory.GetTotalQuantity("key"), Is.EqualTo(1));
        }

        [Test]
        public void Crafting_ConsumesIngredientsAndAddsOutputAtomically()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition wood = CreateItem("wood", "Wood", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked,
                new InventoryRecipeIngredient(apple, 2), new InventoryRecipeIngredient(wood, 1));
            InventoryRecipeCatalog catalog = CreateRecipeCatalog(recipe);
            var book = new InventoryRecipeBook();
            book.TryRestore(new[] { recipe.RecipeId }, catalog, out _);
            var inventory = new InventoryContainer(4);
            inventory.Add(apple, 6);
            inventory.Add(wood, 3);

            InventoryOperationResult result = new InventoryCraftingService().Craft(recipe, book, inventory, 2, false);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(2));
            Assert.That(inventory.GetTotalQuantity("wood"), Is.EqualTo(1));
            Assert.That(inventory.GetTotalQuantity("baked"), Is.EqualTo(2));
        }

        [Test]
        public void FailedCraft_DoesNotConsumeIngredients()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Apple", true, 20);
            InventoryItemDefinition wood = CreateItem("wood", "Wood", true, 20);
            InventoryItemDefinition baked = CreateItem("baked", "Baked Apple", true, 20);
            InventoryRecipeDefinition recipe = CreateRecipe("baked-recipe", baked,
                new InventoryRecipeIngredient(apple, 2), new InventoryRecipeIngredient(wood, 1));
            InventoryRecipeCatalog catalog = CreateRecipeCatalog(recipe);
            var book = new InventoryRecipeBook();
            book.TryRestore(new[] { recipe.RecipeId }, catalog, out _);
            var inventory = new InventoryContainer(3);
            inventory.Add(apple, 2);

            InventoryOperationResult result = new InventoryCraftingService().Craft(recipe, book, inventory, 1, false);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(inventory.GetTotalQuantity("apple"), Is.EqualTo(2));
        }

        [Test]
        public void LootCollection_TakesCurrencyAndItemsIndependently()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 20);
            var loot = new InventoryLootCollection();
            loot.SetEntries(new[]
            {
                new InventoryLootEntry(InventoryCurrency.Gold, 20),
                new InventoryLootEntry(ore, 5)
            });
            var wallet = new InventoryCurrencyWallet();
            var inventory = new InventoryContainer(2);

            Assert.That(loot.Take(0, inventory, wallet).Succeeded, Is.True);
            Assert.That(loot.Take(1, inventory, wallet).Succeeded, Is.True);
            Assert.That(wallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(20));
            Assert.That(inventory.GetTotalQuantity("ore"), Is.EqualTo(5));
            Assert.That(loot.IsEmpty, Is.True);
        }

        [Test]
        public void LootCollection_DynamicWalletUsesTheSameBalanceAsVendorsAndPickups()
        {
            InventoryCurrencyDefinition gold = CreateCurrency("gold", "Gold");
            var wallet = new InventoryCurrencyLedger(new[] { gold });
            var loot = new InventoryLootCollection();
            loot.SetEntries(new[] { new InventoryLootEntry(InventoryCurrency.Gold, 35) });

            InventoryOperationResult result = loot.Take(
                0, new InventoryContainer(1), wallet,
                currency => currency == InventoryCurrency.Gold ? gold.CurrencyId : string.Empty);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(wallet.GetBalance(gold.CurrencyId), Is.EqualTo(35));
            Assert.That(loot.IsEmpty, Is.True);
        }

        [Test]
        public void Notifications_RespectCapacityAndExpire()
        {
            var feed = new InventoryNotificationFeed(2);
            int opened = 0;
            int closed = 0;
            feed.Opened += _ => opened++;
            feed.Closed += _ => closed++;
            feed.Push(InventoryNotificationKind.Success, "One", "Body", 1f);
            feed.Push(InventoryNotificationKind.Success, "Two", "Body", 1f);
            feed.Push(InventoryNotificationKind.Warning, "Three", "Body", 1f);

            Assert.That(feed.Entries.Count, Is.EqualTo(2));
            Assert.That(feed.Entries[0].Title, Is.EqualTo("Two"));
            Assert.That(feed.QueuedCount, Is.EqualTo(1));
            feed.Tick(1.1f);
            Assert.That(feed.Entries.Count, Is.EqualTo(1));
            Assert.That(feed.Entries[0].Title, Is.EqualTo("Three"));
            feed.Tick(1.1f);
            Assert.That(feed.Entries, Is.Empty);
            Assert.That(opened, Is.EqualTo(3));
            Assert.That(closed, Is.EqualTo(3));
        }

        [Test]
        public void Notifications_QueuedEntryReceivesItsFullVisibleLifetime()
        {
            var feed = new InventoryNotificationFeed(1, 4, InventoryNotificationOverflowPolicy.DropOldestPending,
                4f, 0f, false, 1f);
            feed.Push(InventoryNotificationKind.Success, "First", "Body", 1f);
            feed.Push(InventoryNotificationKind.Success, "Second", "Body", 2f);

            feed.Tick(1.1f);

            Assert.That(feed.Entries.Count, Is.EqualTo(1));
            Assert.That(feed.Entries[0].Title, Is.EqualTo("Second"));
            Assert.That(feed.Entries[0].RemainingSeconds, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void Notifications_CoalesceMatchingItemQuantities()
        {
            var feed = new InventoryNotificationFeed(1, 4, InventoryNotificationOverflowPolicy.DropOldestPending,
                4f, 0f, true, 2f);
            feed.Publish(new InventoryNotificationRequest(InventoryNotificationKind.Success, "ORE", "Iron Ore")
                { CoalesceKey = "item:ore", Quantity = 3 });
            feed.Publish(new InventoryNotificationRequest(InventoryNotificationKind.Success, "ORE", "Iron Ore")
                { CoalesceKey = "item:ore", Quantity = 5 });

            Assert.That(feed.Entries.Count, Is.EqualTo(1));
            Assert.That(feed.Entries[0].Quantity, Is.EqualTo(8));
            Assert.That(feed.Entries[0].DisplayBody, Does.Contain("×8"));
        }

        [Test]
        public void Notifications_DropOldestPendingKeepsVisibleEntryStable()
        {
            var feed = new InventoryNotificationFeed(1, 1, InventoryNotificationOverflowPolicy.DropOldestPending,
                4f, 0f, false, 1f);
            string dropped = string.Empty;
            feed.Dropped += entry => dropped = entry.Title;
            feed.Push(InventoryNotificationKind.Success, "Visible", "Body");
            feed.Push(InventoryNotificationKind.Success, "Old Pending", "Body");
            feed.Push(InventoryNotificationKind.Success, "New Pending", "Body");

            Assert.That(feed.Entries[0].Title, Is.EqualTo("Visible"));
            Assert.That(feed.QueuedCount, Is.EqualTo(1));
            Assert.That(dropped, Is.EqualTo("Old Pending"));
        }

        [Test]
        public void InteractionLock_IsExplicitAndIdempotent()
        {
            var interactionLock = new InventoryInteractionLock();

            Assert.That(interactionLock.Lock("Busy"), Is.True);
            Assert.That(interactionLock.Lock("Other"), Is.False);
            Assert.That(interactionLock.Reason, Is.EqualTo("Busy"));
            Assert.That(interactionLock.Unlock(), Is.True);
            Assert.That(interactionLock.IsLocked, Is.False);
        }

        [Test]
        public void FeatureSave_RoundTripsChestWalletRecipesAndLoot()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 20);
            InventoryItemDefinition output = CreateItem("output", "Output", true, 20);
            InventoryItemCatalog itemCatalog = CreateItemCatalog(ore, output);
            InventoryRecipeDefinition recipe = CreateRecipe("recipe", output, new InventoryRecipeIngredient(ore, 1));
            InventoryRecipeCatalog recipeCatalog = CreateRecipeCatalog(recipe);
            var chest = new InventoryContainer(4);
            chest.Add(ore, 7);
            var wallet = new InventoryCurrencyWallet();
            wallet.Add(InventoryCurrency.Gold, 90);
            var book = new InventoryRecipeBook();
            book.TryRestore(new[] { recipe.RecipeId }, recipeCatalog, out _);
            var loot = new InventoryLootCollection();
            loot.SetEntries(new[] { new InventoryLootEntry(ore, 3) });
            string json = JsonUtility.ToJson(InventoryFeatureSaveService.CreateData(chest, wallet, book, loot));
            var restoredChest = new InventoryContainer(4);
            var restoredWallet = new InventoryCurrencyWallet();
            var restoredBook = new InventoryRecipeBook();
            var restoredLoot = new InventoryLootCollection();

            InventoryPersistenceResult result = InventoryFeatureSaveService.TryApplyJson(
                json, restoredChest, restoredWallet, restoredBook, restoredLoot, itemCatalog, recipeCatalog);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(restoredChest.GetTotalQuantity("ore"), Is.EqualTo(7));
            Assert.That(restoredWallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(90));
            Assert.That(restoredBook.IsLearned(recipe.RecipeId), Is.True);
            Assert.That(restoredLoot.Entries[0].Quantity, Is.EqualTo(3));
        }

        [Test]
        public void CorruptFeatureSave_DoesNotMutateExistingState()
        {
            InventoryItemDefinition ore = CreateItem("ore", "Ore", true, 20);
            InventoryItemCatalog itemCatalog = CreateItemCatalog(ore);
            InventoryRecipeCatalog recipeCatalog = CreateRecipeCatalog();
            var chest = new InventoryContainer(2);
            chest.Add(ore, 4);
            var wallet = new InventoryCurrencyWallet();
            wallet.Add(InventoryCurrency.Gold, 10);
            var book = new InventoryRecipeBook();
            var loot = new InventoryLootCollection();

            InventoryPersistenceResult result = InventoryFeatureSaveService.TryApplyJson(
                "{broken", chest, wallet, book, loot, itemCatalog, recipeCatalog);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(chest.GetTotalQuantity("ore"), Is.EqualTo(4));
            Assert.That(wallet.GetBalance(InventoryCurrency.Gold), Is.EqualTo(10));
        }

        private InventoryItemDefinition CreateItem(
            string id,
            string displayName,
            bool stackable,
            int stackLimit,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None,
            bool sellable = true,
            int buyPrice = 0,
            int sellPrice = 0,
            int durability = 0,
            InventoryItemRarity rarity = InventoryItemRarity.Common)
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(
                id, displayName, displayName + " description", null, InventoryItemCategory.General, rarity,
                stackable, stackLimit, 1f, false, true, string.Empty, equipmentSlot,
                true, sellable, buyPrice, sellPrice, durability);
            createdObjects.Add(item);
            return item;
        }

        private InventoryRecipeDefinition CreateRecipe(
            string id,
            InventoryItemDefinition output,
            params InventoryRecipeIngredient[] ingredients)
        {
            InventoryRecipeDefinition recipe = ScriptableObject.CreateInstance<InventoryRecipeDefinition>();
            recipe.EditorSetData(id, id, id + " description", null, output, output, 1, ingredients, 1f, true);
            createdObjects.Add(recipe);
            return recipe;
        }

        private InventoryItemCatalog CreateItemCatalog(params InventoryItemDefinition[] items)
        {
            InventoryItemCatalog catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            catalog.EditorSetItems(items);
            createdObjects.Add(catalog);
            return catalog;
        }

        private InventoryRecipeCatalog CreateRecipeCatalog(params InventoryRecipeDefinition[] recipes)
        {
            InventoryRecipeCatalog catalog = ScriptableObject.CreateInstance<InventoryRecipeCatalog>();
            catalog.EditorSetRecipes(recipes);
            createdObjects.Add(catalog);
            return catalog;
        }

        private InventoryCurrencyDefinition CreateCurrency(string id, string displayName)
        {
            InventoryCurrencyDefinition currency = ScriptableObject.CreateInstance<InventoryCurrencyDefinition>();
            currency.EditorSetData(id, displayName, null, 100000, 1f);
            createdObjects.Add(currency);
            return currency;
        }
    }
}
