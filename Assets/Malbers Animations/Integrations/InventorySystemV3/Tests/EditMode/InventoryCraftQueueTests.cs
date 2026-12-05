using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Timed station queues, driven by explicit clock readings.</summary>
    public sealed class InventoryCraftQueueTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryItemDefinition ore, coal, ingot;
        private InventoryCurrencyDefinition gold;
        private InventoryRecipeDefinition smelt;

        [SetUp]
        public void SetUp()
        {
            ore = Item("ore");
            coal = Item("coal");
            ingot = Item("ingot");
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
            smelt = Recipe("smelt", ingot, 4f, new InventoryRecipeIngredient(ore, 3), new InventoryRecipeIngredient(coal, 1));
            smelt.EditorSetWorkbench(null, craftPresentation: InventoryCraftPresentation.Timed,
                costs: new[] { new InventoryCurrencyPrice(gold, 10) }, secondsPerUnit: 4f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Enqueue_MovesIngredientsIntoTheStationAndCharges()
        {
            InventoryContainer inventory = Backpack(8, (ore, 7), (coal, 5));
            InventoryCurrencyLedger ledger = Ledger(100);
            var queue = new InventoryCraftQueue("smelter");

            InventoryStationOperationResult result = queue.Enqueue(Request(inventory, ledger, 2), 2, 0.0);

            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.GetTotalQuantity("ore"), Is.EqualTo(1));
            Assert.That(inventory.GetTotalQuantity("coal"), Is.EqualTo(3));
            Assert.That(queue.Held.GetTotalQuantity("ore"), Is.EqualTo(6), "Ingredients move into the station; they are not consumed yet.");
            Assert.That(queue.Held.GetTotalQuantity("coal"), Is.EqualTo(2));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(80));
            Assert.That(queue.Jobs.Single().UnitsTotal, Is.EqualTo(2));
            Assert.That(queue.Jobs.Single().SecondsRemaining, Is.EqualTo(8.0).Within(0.0001));
            Assert.That(queue.HasWork, Is.True);
        }

        [Test]
        public void Enqueue_RefusesWithoutChangingAnything()
        {
            InventoryContainer inventory = Backpack(8, (ore, 7), (coal, 5));
            InventoryCurrencyLedger ledger = Ledger(100);
            var queue = new InventoryCraftQueue("smelter");
            IReadOnlyList<InventorySlotSnapshot> before = inventory.Capture();

            Assert.That(queue.Enqueue(Request(inventory, ledger, 3), 2, 0.0).Reason, Is.EqualTo(InventoryStationBlockReason.MissingItems));
            Assert.That(queue.Enqueue(Request(inventory, Ledger(5), 1), 2, 0.0).Reason, Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(queue.Enqueue(Request(inventory, ledger, 1), 1, 0.0).Succeeded, Is.True);
            Assert.That(queue.Enqueue(Request(inventory, ledger, 1), 1, 0.0).Reason, Is.EqualTo(InventoryStationBlockReason.QueueFull));

            InventoryItemDefinition blade = Item("blade", 1, InventoryEquipmentSlot.MainHand, 100);
            InventoryRecipeDefinition upgrade = Recipe("upgrade", blade, 2f, new InventoryRecipeIngredient(blade, 1));
            upgrade.EditorSetWorkbench(null, keepInstance: true);
            InventoryContainer armoury = Backpack(4, (blade, 1));
            Assert.That(new InventoryCraftQueue("forge").Enqueue(
                    new InventoryCraftRequest(upgrade, Book(upgrade), armoury, 1), 4, 0.0).Reason,
                Is.EqualTo(InventoryStationBlockReason.NotQueueable), "Upgrades keep their instance, so they are crafted directly.");

            Assert.That(queue.Jobs.Count, Is.EqualTo(1));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(90), "Only the accepted order was charged.");
            Assert.That(inventory.GetTotalQuantity("ore"), Is.EqualTo(before.Where(slot => slot.Definition == ore).Sum(slot => slot.Quantity) - 3));
        }

        [Test]
        public void Tick_FinishesUnitsIntoTheTrayAndCancelRefundsTheRest()
        {
            InventoryContainer inventory = Backpack(8, (ore, 7), (coal, 5));
            InventoryCurrencyLedger ledger = Ledger(100);
            var queue = new InventoryCraftQueue("smelter");
            queue.Enqueue(Request(inventory, ledger, 2), 2, 100.0);
            InventoryCraftJob job = queue.Jobs.Single();
            int finished = 0;
            queue.JobFinished += _ => finished++;

            queue.Tick(103.0);
            Assert.That(job.UnitsDone, Is.Zero);
            Assert.That(job.UnitFraction, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(queue.Tray.OccupiedSlotCount, Is.Zero);

            queue.Tick(105.0);
            Assert.That(job.UnitsDone, Is.EqualTo(1));
            Assert.That(queue.Tray.GetTotalQuantity("ingot"), Is.EqualTo(1));
            Assert.That(queue.Held.GetTotalQuantity("ore"), Is.EqualTo(3), "A finished unit consumes only its own ingredients.");
            Assert.That(job.UnitFraction, Is.EqualTo(0.25f).Within(0.0001f), "Leftover time carries into the next unit.");

            Assert.That(queue.Cancel(job.JobId, inventory, ledger).Succeeded, Is.True);
            Assert.That(inventory.GetTotalQuantity("ore"), Is.EqualTo(4));
            Assert.That(inventory.GetTotalQuantity("coal"), Is.EqualTo(4));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(90), "Only the unfinished unit is refunded.");
            Assert.That(queue.Held.OccupiedSlotCount, Is.Zero);
            Assert.That(queue.Jobs, Is.Empty);
            Assert.That(finished, Is.Zero, "A cancelled order does not finish.");
            Assert.That(queue.HasWork, Is.True, "The finished ingot still waits in the tray.");

            Assert.That(queue.CollectAll(inventory), Is.EqualTo(1));
            Assert.That(inventory.GetTotalQuantity("ingot"), Is.EqualTo(1));
            Assert.That(queue.HasWork, Is.False);
        }

        [Test]
        public void Cancel_WithNoRoomToReturnIngredientsChangesNothing()
        {
            InventoryContainer inventory = Backpack(2, (ore, 3), (coal, 1));
            InventoryCurrencyLedger ledger = Ledger(100);
            var queue = new InventoryCraftQueue("smelter");
            Assert.That(queue.Enqueue(Request(inventory, ledger, 1), 2, 0.0).Succeeded, Is.True);
            inventory.Add(Item("rock"), 5);
            inventory.Add(Item("stick"), 5);

            InventoryStationOperationResult result = queue.Cancel(queue.Jobs[0].JobId, inventory, ledger);

            Assert.That(result.Reason, Is.EqualTo(InventoryStationBlockReason.InventoryFull));
            Assert.That(queue.Jobs.Count, Is.EqualTo(1), "The order stays queued with its ingredients.");
            Assert.That(queue.Held.GetTotalQuantity("ore"), Is.EqualTo(3));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(90));
        }

        [Test]
        public void FullTray_PausesTheQueueAndPausedTimeIsNotCounted()
        {
            InventoryItemDefinition bar = Item("bar", 1);
            InventoryRecipeDefinition quick = Recipe("quick", bar, 1f, new InventoryRecipeIngredient(ore, 1));
            quick.EditorSetWorkbench(null, craftPresentation: InventoryCraftPresentation.Timed, secondsPerUnit: 1f);
            InventoryContainer inventory = Backpack(8, (ore, 3));
            var queue = new InventoryCraftQueue("smelter", trayCapacity: 1);
            Assert.That(queue.Enqueue(new InventoryCraftRequest(quick, Book(quick), inventory, 3), 2, 0.0).Succeeded, Is.True);
            InventoryCraftJob job = queue.Jobs[0];

            queue.Tick(10.0);
            Assert.That(job.UnitsDone, Is.EqualTo(1));
            Assert.That(queue.IsPaused, Is.True, "The second unit is ready but the tray is full.");
            queue.Tick(20.0);
            Assert.That(job.UnitsDone, Is.EqualTo(1));

            Assert.That(queue.CollectAll(inventory), Is.EqualTo(1));
            Assert.That(queue.IsPaused, Is.False);
            queue.Tick(20.5);
            Assert.That(job.UnitsDone, Is.EqualTo(2), "The waiting unit lands as soon as there is room.");
            Assert.That(job.UnitFraction, Is.EqualTo(0.5f).Within(0.0001f), "The next unit starts from the resume, not from the pause.");
            queue.Tick(21.0);
            Assert.That(queue.IsPaused, Is.True);
            Assert.That(inventory.GetTotalQuantity("bar"), Is.EqualTo(1));
        }

        [Test]
        public void SavedQueues_RoundTripAndCatchUpOnTheNextTick()
        {
            InventoryContainer inventory = Backpack(8, (ore, 9), (coal, 3));
            InventoryCurrencyLedger ledger = Ledger(100);
            var queue = new InventoryCraftQueue("smelter");
            queue.Enqueue(Request(inventory, ledger, 3), 2, 1000.0);
            queue.Tick(1002.0);

            string json = JsonUtility.ToJson(queue.Capture());
            var saved = JsonUtility.FromJson<InventoryStationQueueSaveData>(json);
            InventoryItemCatalog items = ItemCatalog(ore, coal, ingot);
            InventoryRecipeCatalog recipes = RecipeCatalog(smelt);

            Assert.That(InventoryCraftQueue.TryCreate(saved, items, recipes, out InventoryCraftQueue restored, out string error), Is.True, error);
            Assert.That(restored.StationId, Is.EqualTo("smelter"));
            Assert.That(restored.Jobs.Single().UnitProgress, Is.EqualTo(2.0).Within(0.0001));
            Assert.That(restored.Jobs.Single().UnitCharges["gold"], Is.EqualTo(10));
            Assert.That(restored.Held.GetTotalQuantity("ore"), Is.EqualTo(9));

            // Ten seconds passed while the game was closed: 2 + 10 = 12 seconds of work finishes all three 4 s units.
            restored.Tick(1012.0);
            Assert.That(restored.Jobs, Is.Empty);
            Assert.That(restored.Tray.GetTotalQuantity("ingot"), Is.EqualTo(3));
            Assert.That(restored.Held.OccupiedSlotCount, Is.Zero);

            saved.jobs[0].recipeId = "missing";
            Assert.That(InventoryCraftQueue.TryCreate(saved, items, recipes, out _, out error), Is.False);
            Assert.That(error, Does.Contain("missing"));
        }

        [Test]
        public void PlayTimeClockOnlyMovesForward()
        {
            var clock = new InventoryPlayTimeClock();
            clock.Advance(2.5);
            clock.Advance(-4.0);
            Assert.That(clock.Now, Is.EqualTo(2.5));
            Assert.That(new InventoryRealTimeClock().Now, Is.GreaterThan(6.0e10), "Real time counts from the year 1 in seconds.");
        }

        private InventoryCraftRequest Request(InventoryContainer inventory, InventoryCurrencyLedger ledger, int units) =>
            new InventoryCraftRequest(smelt, Book(smelt), inventory, units, ledger: ledger);

        private InventoryContainer Backpack(int capacity, params (InventoryItemDefinition item, int quantity)[] contents)
        {
            var inventory = new InventoryContainer(capacity);
            foreach ((InventoryItemDefinition item, int quantity) in contents) inventory.Add(item, quantity);
            return inventory;
        }

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            if (balance > 0) ledger.Add("gold", balance);
            return ledger;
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

        private InventoryRecipeDefinition Recipe(string id, InventoryItemDefinition output, float seconds, params InventoryRecipeIngredient[] ingredients)
        {
            var recipe = Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>());
            recipe.EditorSetData(id, id, id, null, output, output, 1, ingredients, seconds, true);
            return recipe;
        }

        private InventoryRecipeBook Book(params InventoryRecipeDefinition[] recipes)
        {
            var book = new InventoryRecipeBook();
            Assert.That(book.TryRestore(recipes.Select(value => value.RecipeId), RecipeCatalog(recipes), out string error), Is.True, error);
            return book;
        }

        private InventoryRecipeCatalog RecipeCatalog(params InventoryRecipeDefinition[] recipes)
        {
            var catalog = Track(ScriptableObject.CreateInstance<InventoryRecipeCatalog>());
            catalog.EditorSetRecipes(recipes);
            return catalog;
        }

        private InventoryItemCatalog ItemCatalog(params InventoryItemDefinition[] items)
        {
            var catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            catalog.EditorSetItems(items);
            return catalog;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
