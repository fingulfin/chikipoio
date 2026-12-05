using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Workbench domain: station and tier availability, previews, currency costs, byproducts, upgrade recipes,
    /// progression, pinned/seen recipes, workbench persistence, and first-pickup learning.
    /// </summary>
    public sealed class InventoryWorkbenchTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventoryCraftingService crafting = new InventoryCraftingService();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void StationAvailability_FollowsStationTypesAndTiers()
        {
            InventoryStationType forge = Station("forge", InventoryStationTabs.Craft | InventoryStationTabs.Enhance);
            InventoryStationType campfire = Station("campfire", InventoryStationTabs.Craft);
            InventoryStationType repairBench = Station("repair", InventoryStationTabs.Repair);
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot");
            InventoryRecipeDefinition anywhere = Recipe("anywhere", ingot, new InventoryRecipeIngredient(ore, 1));
            InventoryRecipeDefinition forged = Recipe("forged", ingot, new InventoryRecipeIngredient(ore, 1));
            forged.EditorSetWorkbench(new[] { forge }, minimumTier: 2);

            Assert.That(anywhere.IsAvailableAt(null, 1), Is.True, "Recipes with no station types keep working on the cooking screen.");
            Assert.That(anywhere.IsAvailableAt(campfire, 1), Is.True);
            Assert.That(anywhere.IsAvailableAt(repairBench, 5), Is.False, "Stations that do not offer crafting cannot craft.");
            Assert.That(forged.IsAvailableAt(null, 9), Is.False);
            Assert.That(forged.IsAvailableAt(campfire, 9), Is.False);
            Assert.That(forged.IsAvailableAt(forge, 1), Is.False);
            Assert.That(forged.IsAvailableAt(forge, 2), Is.True);

            var inventory = new InventoryContainer(4);
            inventory.Add(ore, 3);
            InventoryRecipeBook book = Book(forged);
            Assert.That(crafting.Preview(new InventoryCraftRequest(forged, book, inventory, 1, station: campfire)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.WrongStation));
            Assert.That(crafting.Preview(new InventoryCraftRequest(forged, book, inventory, 1, station: forge, stationTier: 1)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.StationTier));
            Assert.That(crafting.Craft(new InventoryCraftRequest(forged, book, inventory, 1, station: forge, stationTier: 2)).Succeeded, Is.True);
        }

        [Test]
        public void Preview_DescribesTheCraftWithoutChangingAnything()
        {
            InventoryItemDefinition ore = Item("ore"), coal = Item("coal"), ingot = Item("ingot"), slag = Item("slag");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 3), new InventoryRecipeIngredient(coal, 1));
            recipe.EditorSetWorkbench(null, craftPresentation: InventoryCraftPresentation.Timed,
                extraOutputs: new[] { new InventoryRecipeByproduct(slag, 1, 2, 0.25f) }, secondsPerUnit: 4f);
            var inventory = new InventoryContainer(6);
            inventory.Add(ore, 7);
            inventory.Add(coal, 5);
            IReadOnlyList<InventorySlotSnapshot> before = inventory.Capture();

            InventoryCraftPreview preview = crafting.Preview(new InventoryCraftRequest(recipe, Book(recipe), inventory, 3));

            Assert.That(preview.CanCraft, Is.False);
            Assert.That(preview.BlockReason, Is.EqualTo(InventoryStationBlockReason.MissingItems));
            Assert.That(preview.ReasonText, Does.Contain("Missing 2"));
            Assert.That(preview.Ingredients.Select(value => (value.Have, value.Need)), Is.EqualTo(new[] { (7, 9), (5, 3) }));
            Assert.That(preview.Ingredients[0].IsShort, Is.True);
            Assert.That(preview.MaximumCraftable, Is.EqualTo(2));
            Assert.That(preview.Duration, Is.EqualTo(12f).Within(0.001f));
            Assert.That(preview.Outputs.Count(value => value.IsByproduct), Is.EqualTo(1));
            Assert.That(preview.Warnings, Is.Not.Empty);
            Assert.That(preview.Xp, Is.Zero, "No progression provider means no XP.");
            AssertUnchanged(before, inventory);
        }

        [Test]
        public void Preview_ReportsEachBlockReason()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot"), filler = Item("filler", 1);
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 1));
            recipe.EditorSetWorkbench(null, costs: new[] { new InventoryCurrencyPrice(gold, 10) });
            InventoryCurrencyLedger ledger = Ledger(gold, 5);
            var inventory = new InventoryContainer(2);
            inventory.Add(ore, 2);

            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, new InventoryRecipeBook(), inventory, 1, ledger: ledger)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.NotLearned));
            InventoryRecipeBook book = Book(recipe);
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 0)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.InvalidRequest));
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 1, ledger: ledger)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 1)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.Currency), "A priced recipe needs a wallet.");

            ledger.Add("gold", 100);
            inventory.Add(filler, 1);
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 1, ledger: ledger)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.InventoryFull), "Ore stays (2 − 1) and the filler occupies the other slot.");
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 2, ledger: ledger)).CanCraft, Is.True,
                "Using every ore frees its slot for the output.");
        }

        [Test]
        public void CurrencyCosts_AreChargedWithTheCraftAndNeverWithoutIt()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot");
            InventoryCurrencyDefinition gold = Currency("gold");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 1));
            // Two prices in the same currency are summed before affordability is checked.
            recipe.EditorSetWorkbench(null, costs: new[] { new InventoryCurrencyPrice(gold, 15), new InventoryCurrencyPrice(gold, 10) });
            InventoryCurrencyLedger ledger = Ledger(gold, 60);
            var inventory = new InventoryContainer(4);
            inventory.Add(ore, 5);
            InventoryRecipeBook book = Book(recipe);

            Assert.That(crafting.GetMaximumCraftable(new InventoryCraftRequest(recipe, book, inventory, 1, ledger: ledger)), Is.EqualTo(2),
                "60 gold covers two crafts at 25 each, even though there is ore for five.");

            InventoryStationOperationResult result = crafting.Craft(new InventoryCraftRequest(recipe, book, inventory, 2, ledger: ledger));
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(10));
            Assert.That(inventory.GetTotalQuantity("ingot"), Is.EqualTo(2));

            IReadOnlyList<InventorySlotSnapshot> before = inventory.Capture();
            InventoryStationOperationResult refused = crafting.Craft(new InventoryCraftRequest(recipe, book, inventory, 1, ledger: ledger));
            Assert.That(refused.Succeeded, Is.False);
            Assert.That(refused.Reason, Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(10));
            AssertUnchanged(before, inventory);
        }

        [Test]
        public void Byproducts_AreRolledPerUnitAndSkippedWhenTheyDoNotFit()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot"), slag = Item("slag"), gem = Item("gem");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 1));
            recipe.EditorSetWorkbench(null, extraOutputs: new[]
            {
                new InventoryRecipeByproduct(slag, 1, 1, 1f),
                new InventoryRecipeByproduct(gem, 1, 1, 0f)
            });
            InventoryRecipeBook book = Book(recipe);
            var roomy = new InventoryContainer(4);
            roomy.Add(ore, 3);

            InventoryStationOperationResult result = crafting.Craft(new InventoryCraftRequest(recipe, book, roomy, 3, random: new System.Random(7)));
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(roomy.GetTotalQuantity("slag"), Is.EqualTo(3), "A certain byproduct appears once per unit.");
            Assert.That(roomy.GetTotalQuantity("gem"), Is.Zero);
            Assert.That(result.Produced.Single(value => value.IsByproduct).Quantity, Is.EqualTo(3));

            var tight = new InventoryContainer(1);
            tight.Add(ore, 2);
            InventoryStationOperationResult crowded = crafting.Craft(new InventoryCraftRequest(recipe, book, tight, 2, random: new System.Random(7)));
            Assert.That(crowded.Succeeded, Is.True, "A byproduct that does not fit never blocks the craft.");
            Assert.That(tight.GetTotalQuantity("ingot"), Is.EqualTo(2));
            Assert.That(crowded.SkippedByproducts.Single().Quantity, Is.EqualTo(2));
        }

        [Test]
        public void UpgradeRecipes_KeepTheIngredientsInstanceAndNeverUseEquippedItems()
        {
            InventoryItemDefinition sword = Item("sword", 1, InventoryEquipmentSlot.MainHand, 100);
            InventoryItemDefinition fineSword = Item("fine-sword", 1, InventoryEquipmentSlot.MainHand, 120);
            InventoryItemDefinition whetstone = Item("whetstone");
            InventoryRecipeDefinition upgrade = Recipe("hone", fineSword,
                new InventoryRecipeIngredient(sword, 1), new InventoryRecipeIngredient(whetstone, 1));
            upgrade.EditorSetWorkbench(null, keepInstance: true);
            InventoryRecipeBook book = Book(upgrade);
            var inventory = new InventoryContainer(4);
            inventory.Add(sword, 1);
            inventory.Add(sword, 1);
            inventory.Add(whetstone, 3);
            string worn = inventory.GetSlot(0).InstanceId;
            string equipped = inventory.GetSlot(1).InstanceId;
            inventory.ChangeDurabilityAt(0, -40);
            var loadout = new EquipmentLoadout();
            loadout.Equip(sword, equipped, sword.EquipmentSlotId);

            Assert.That(crafting.Preview(new InventoryCraftRequest(upgrade, book, inventory, 2, isInstanceReserved: loadout.IsInstanceEquipped)).BlockReason,
                Is.EqualTo(InventoryStationBlockReason.InvalidRequest), "Upgrades craft one at a time.");

            InventoryStationOperationResult result = crafting.Craft(
                new InventoryCraftRequest(upgrade, book, inventory, 1, isInstanceReserved: loadout.IsInstanceEquipped));

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(result.PreservedInstanceId, Is.EqualTo(worn));
            Assert.That(inventory.TryGetByInstanceId(worn, out _, out InventorySlotState upgraded), Is.True);
            Assert.That(upgraded.Definition, Is.SameAs(fineSword));
            Assert.That(upgraded.Durability, Is.EqualTo(72), "Durability keeps its percentage: 60 / 100 becomes 72 / 120.");
            Assert.That(InventoryCraftingService.CarryDurability(new InventoryItemState(sword, 1, 0, 0, "a"), fineSword), Is.Zero);
            Assert.That(InventoryCraftingService.CarryDurability(new InventoryItemState(sword, 1, 100, 0, "a"), fineSword), Is.EqualTo(120));
            Assert.That(InventoryCraftingService.CarryDurability(new InventoryItemState(whetstone, 1, 0, 0, "a"), fineSword), Is.EqualTo(120),
                "An ingredient without durability produces a fully repaired item.");
            Assert.That(inventory.TryGetByInstanceId(equipped, out _, out InventorySlotState kept), Is.True);
            Assert.That(kept.Definition, Is.SameAs(sword), "The equipped sword is untouched.");
            Assert.That(inventory.GetTotalQuantity("whetstone"), Is.EqualTo(2));
            Assert.That(crafting.GetMaximumCraftable(new InventoryCraftRequest(upgrade, book, inventory, 1, isInstanceReserved: loadout.IsInstanceEquipped)),
                Is.Zero, "Only the equipped sword is left.");
        }

        [Test]
        public void Progression_ReceivesXpOnlyWhenAProviderIsPresent()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 1));
            recipe.EditorSetWorkbench(null, disciplineId: "smithing", xp: 6);
            InventoryRecipeBook book = Book(recipe);
            var inventory = new InventoryContainer(4);
            inventory.Add(ore, 5);
            var progression = new FakeProgression();

            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 2, progression: progression)).Xp, Is.EqualTo(12));
            Assert.That(crafting.Craft(new InventoryCraftRequest(recipe, book, inventory, 2, progression: progression)).Succeeded, Is.True);
            Assert.That(progression.Awarded, Is.EqualTo(new[] { ("smithing", 12) }));
            Assert.That(crafting.Craft(new InventoryCraftRequest(recipe, book, inventory, 1)).Succeeded, Is.True, "No provider is fine.");
        }

        [Test]
        public void RecipeBookMarks_TrackPinnedAndSeenRecipesAndRestoreAllOrNothing()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot");
            InventoryRecipeDefinition a = Recipe("a", ingot, new InventoryRecipeIngredient(ore, 1));
            InventoryRecipeDefinition b = Recipe("b", ingot, new InventoryRecipeIngredient(ore, 2));
            InventoryRecipeCatalog catalog = Catalog(a, b);
            var book = new InventoryRecipeBook();
            int changes = 0;
            book.Changed += () => changes++;

            book.Learn(a);
            Assert.That(book.IsNew("a"), Is.True);
            Assert.That(book.MarkSeen(a), Is.True);
            Assert.That(book.MarkSeen(a), Is.False, "Marking twice changes nothing.");
            Assert.That(book.IsNew("a"), Is.False);
            Assert.That(book.SetPinned(b, true), Is.True, "Recipes can be pinned before they are learned.");
            Assert.That(book.IsPinned("b"), Is.True);
            Assert.That(changes, Is.EqualTo(3));

            Assert.That(book.TryRestoreMarks(new[] { "a", "unknown" }, new[] { "b" }, catalog, out string error), Is.False);
            Assert.That(error, Does.Contain("unknown"));
            Assert.That(book.IsPinned("b"), Is.True, "A rejected restore leaves the marks unchanged.");
            Assert.That(book.IsSeen("a"), Is.True);

            Assert.That(book.TryRestoreMarks(new[] { "a" }, null, catalog, out error), Is.True, error);
            Assert.That(book.IsPinned("a") && !book.IsPinned("b") && !book.IsSeen("a"), Is.True);
        }

        [Test]
        public void WorkbenchSave_RoundTripsAndLoadsOlderSnapshotsAsEmpty()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot");
            InventoryRecipeDefinition a = Recipe("a", ingot, new InventoryRecipeIngredient(ore, 1));
            InventoryRecipeDefinition b = Recipe("b", ingot, new InventoryRecipeIngredient(ore, 2));
            InventoryRecipeCatalog catalog = Catalog(a, b);
            var book = new InventoryRecipeBook();
            book.SetPinned(b, true);
            book.SetPinned(a, true);
            book.MarkSeen(a);

            string json = JsonUtility.ToJson(InventoryWorkbenchSaveService.Capture(book));
            var restored = new InventoryRecipeBook();
            InventoryWorkbenchSaveData data = JsonUtility.FromJson<InventoryWorkbenchSaveData>(json);
            Assert.That(data.pinnedRecipeIds, Is.EqualTo(new[] { "a", "b" }), "Saved IDs are sorted for stable files.");
            Assert.That(InventoryWorkbenchSaveService.Validate(data, catalog).Succeeded, Is.True);
            Assert.That(InventoryWorkbenchSaveService.Apply(data, restored, catalog).Succeeded, Is.True);
            Assert.That(restored.IsPinned("a") && restored.IsPinned("b") && restored.IsSeen("a"), Is.True);

            data.seenRecipeIds.Add("missing");
            Assert.That(InventoryWorkbenchSaveService.Validate(data, catalog).Succeeded, Is.False);

            InventoryWorldSnapshot legacy = JsonUtility.FromJson<InventoryWorldSnapshot>("{\"schemaVersion\":1}");
            Assert.That(legacy.workbench, Is.Not.Null);
            Assert.That(legacy.workbench.pinnedRecipeIds, Is.Empty);
            Assert.That(InventoryWorkbenchSaveService.Validate(legacy.workbench, catalog).Succeeded, Is.True);
            Assert.That(InventoryWorkbenchSaveService.Apply(legacy.workbench, restored, catalog).Succeeded, Is.True);
            Assert.That(restored.PinnedCount, Is.Zero, "A schema 1 save has no pins.");
            Assert.That(InventoryPersistenceCoordinator.MinimumSupportedSchemaVersion, Is.EqualTo(1));
            Assert.That(InventoryPersistenceCoordinator.CurrentSchemaVersion, Is.EqualTo(2));
            Assert.That(new InventoryWorldSnapshot().schemaVersion, Is.EqualTo(InventoryPersistenceCoordinator.CurrentSchemaVersion));
        }

        [Test]
        public void Workbench_LearnsRecipesTheFirstTimeTheirTriggerItemIsAcquired()
        {
            InventoryItemDefinition ash = Item("ash"), bow = Item("bow");
            InventoryRecipeDefinition recipe = Recipe("ash-bow", bow, new InventoryRecipeIngredient(ash, 2));
            recipe.EditorSetWorkbench(null, learnOnPickup: ash);
            InventoryRecipeDefinition other = Recipe("other", bow, new InventoryRecipeIngredient(ash, 5));
            var go = Track(new GameObject("Workbench"));
            var workbench = go.AddComponent<InventoryWorkbench>();
            workbench.Configure(null, Catalog(recipe, other));
            var learnedEvents = new List<InventoryRecipeDefinition>();
            workbench.RecipesLearnedFromPickup += (item, recipes) => learnedEvents.AddRange(recipes);

            Assert.That(workbench.LearnFromAcquisition(ash), Is.EqualTo(new[] { recipe }));
            Assert.That(workbench.RecipeBook.IsLearned("ash-bow"), Is.True);
            Assert.That(workbench.RecipeBook.IsLearned("other"), Is.False);
            Assert.That(workbench.LearnFromAcquisition(ash), Is.Empty, "Learning happens once.");
            Assert.That(learnedEvents, Is.EqualTo(new[] { recipe }));
            Assert.That(workbench.RecipeBook, Is.SameAs(workbench.RecipeBook), "One authoritative book.");
        }

        [Test]
        public void LearnedByDefaultRecipes_AreKnownWhateverTheSaveSays()
        {
            InventoryItemDefinition ore = Item("ore"), bar = Item("bar");
            InventoryRecipeDefinition known = Recipe("known", bar, new InventoryRecipeIngredient(ore, 1));
            InventoryRecipeDefinition taught = Recipe("taught", bar, new InventoryRecipeIngredient(ore, 2));
            taught.EditorSetData("taught", "taught", "taught", null, bar, bar, 1, new[] { new InventoryRecipeIngredient(ore, 2) }, 1f, false);
            InventoryRecipeCatalog catalog = Catalog(known, taught);
            var book = new InventoryRecipeBook();
            int learnedEvents = 0;
            book.Learned += _ => learnedEvents++;

            // An older save knew nothing; the default recipe was added to the game later.
            Assert.That(book.TryRestore(new string[0], catalog, out string error), Is.True, error);
            Assert.That(book.LearnDefaults(catalog), Is.EqualTo(1));
            Assert.That(book.IsLearned("known"), Is.True);
            Assert.That(book.IsLearned("taught"), Is.False, "Recipes that must be taught stay unknown.");
            Assert.That(learnedEvents, Is.Zero, "Defaults are silent: no \"recipe learned\" toast on load.");
            Assert.That(book.LearnDefaults(catalog), Is.Zero);
        }

        [Test]
        public void QualityBonus_RaisesByproductChancesOnlyWithAProvider()
        {
            InventoryItemDefinition ore = Item("ore"), ingot = Item("ingot"), slag = Item("slag");
            InventoryRecipeDefinition recipe = Recipe("smelt", ingot, new InventoryRecipeIngredient(ore, 1));
            recipe.EditorSetWorkbench(null, extraOutputs: new[] { new InventoryRecipeByproduct(slag, 1, 1, 0.5f) }, disciplineId: "smithing", xp: 1);
            var inventory = new InventoryContainer(6);
            inventory.Add(ore, 10);
            InventoryRecipeBook book = Book(recipe);
            var skilled = new FakeProgression { Quality = 1f };

            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 1)).Outputs.Single(value => value.IsByproduct).Chance,
                Is.EqualTo(0.5f), "No provider: the authored chance.");
            Assert.That(crafting.Preview(new InventoryCraftRequest(recipe, book, inventory, 1, progression: skilled)).Outputs
                .Single(value => value.IsByproduct).Chance, Is.EqualTo(1f), "+100% quality doubles it, capped at certain.");
            for (int i = 0; i < 5; i++)
                crafting.Craft(new InventoryCraftRequest(recipe, book, inventory, 1, random: new System.Random(i), progression: skilled));
            Assert.That(inventory.GetTotalQuantity("slag"), Is.EqualTo(5), "Certain byproducts always drop.");
            Assert.That(InventoryCraftingService.ByproductChance(0.3f, 0.5f), Is.EqualTo(0.45f).Within(0.0001f));
        }

        private static void AssertUnchanged(IReadOnlyList<InventorySlotSnapshot> before, InventoryContainer inventory)
        {
            IReadOnlyList<InventorySlotSnapshot> after = inventory.Capture();
            Assert.That(after.Count, Is.EqualTo(before.Count));
            for (int i = 0; i < before.Count; i++)
            {
                Assert.That(after[i].Definition, Is.SameAs(before[i].Definition), $"slot {i}");
                Assert.That(after[i].Quantity, Is.EqualTo(before[i].Quantity), $"slot {i}");
                Assert.That(after[i].InstanceId, Is.EqualTo(before[i].InstanceId), $"slot {i}");
            }
        }

        private InventoryStationType Station(string id, InventoryStationTabs tabs)
        {
            var station = Track(ScriptableObject.CreateInstance<InventoryStationType>());
            station.EditorSetData(id, id, tabs);
            return station;
        }

        private InventoryItemDefinition Item(string id, int stackLimit = 99,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None, int durability = 0)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            bool stackable = durability == 0 && equipmentSlot == InventoryEquipmentSlot.None;
            item.EditorSetData(id, id, id, null, InventoryItemCategory.General, InventoryItemRarity.Common, stackable,
                stackLimit, 1f, false, true, string.Empty, equipmentSlot, true, true, 0, 0, durability);
            return item;
        }

        private InventoryRecipeDefinition Recipe(string id, InventoryItemDefinition output, params InventoryRecipeIngredient[] ingredients)
        {
            var recipe = Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>());
            recipe.EditorSetData(id, id, id, null, output, output, 1, ingredients, 1f, true);
            return recipe;
        }

        private InventoryRecipeCatalog Catalog(params InventoryRecipeDefinition[] recipes)
        {
            var catalog = Track(ScriptableObject.CreateInstance<InventoryRecipeCatalog>());
            catalog.EditorSetRecipes(recipes);
            return catalog;
        }

        private InventoryRecipeBook Book(params InventoryRecipeDefinition[] recipes)
        {
            var book = new InventoryRecipeBook();
            Assert.That(book.TryRestore(recipes.Select(value => value.RecipeId), Catalog(recipes), out string error), Is.True, error);
            return book;
        }

        private InventoryCurrencyDefinition Currency(string id)
        {
            var currency = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            currency.EditorSetData(id, id, null, 100000, 1f);
            return currency;
        }

        private static InventoryCurrencyLedger Ledger(InventoryCurrencyDefinition currency, long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { currency });
            if (balance > 0) ledger.Add(currency.CurrencyId, balance);
            return ledger;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private sealed class FakeProgression : IInventoryCraftingProgression
        {
            public readonly List<(string, int)> Awarded = new List<(string, int)>();
            public int GetLevel(string disciplineId) => 1;
            public void AwardXp(string disciplineId, int xp) => Awarded.Add((disciplineId, xp));
            public float Quality;
            public float GetQualityBonus(string disciplineId) => Quality;
        }
    }
}
