using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Gem sockets, rune placement and rune words, and the gem combine chain.</summary>
    public sealed class InventorySocketingTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventorySocketingService service = new InventorySocketingService();
        private InventoryItemDefinition sword, ring, chippedItem, rubyItem, perfectItem, elItem, ithItem;
        private InventorySocketableDefinition chipped, ruby, perfect, el, ith;
        private InventoryRuneWordDefinition steel;
        private InventoryModificationCatalog catalog;
        private InventoryCurrencyDefinition gold;

        [SetUp]
        public void SetUp()
        {
            sword = Gear("sword", InventoryEquipmentSlot.MainHand);
            sword.EditorSetWorkbenchRules(sockets: 2, runeSlots: 3);
            ring = Gear("ring", InventoryEquipmentSlot.Accessory);
            ring.EditorSetWorkbenchRules(sockets: 0, runeSlots: 2);
            chippedItem = Resource("chipped-ruby");
            rubyItem = Resource("ruby");
            perfectItem = Resource("perfect-ruby");
            elItem = Resource("el");
            ithItem = Resource("ith");
            perfect = Socketable("gem.perfect-ruby", InventorySocketableKind.Gem, perfectItem, InventoryStatBlock.Of("Fire", 9f), null);
            ruby = Socketable("gem.ruby", InventorySocketableKind.Gem, rubyItem, InventoryStatBlock.Of("Fire", 3f), perfect);
            chipped = Socketable("gem.chipped-ruby", InventorySocketableKind.Gem, chippedItem, InventoryStatBlock.Of("Fire", 1f), ruby);
            el = Socketable("rune.el", InventorySocketableKind.Rune, elItem, InventoryStatBlock.Of("Light", 1f), null);
            ith = Socketable("rune.ith", InventorySocketableKind.Rune, ithItem, InventoryStatBlock.Of("Speed", 1f), null);
            steel = Track(ScriptableObject.CreateInstance<InventoryRuneWordDefinition>());
            steel.EditorSetData("word.steel", "Steel", new[] { el, ith }, InventoryStatBlock.Of("Damage", 5f), new[] { sword.EquipmentSlotId });
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
            catalog = Track(ScriptableObject.CreateInstance<InventoryModificationCatalog>());
            catalog.EditorSetSockets(new[] { chipped, ruby, perfect, el, ith }, new[] { steel }, gold, 25);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Gems_SocketFreelyAndUnsocketForTheFee()
        {
            InventoryContainer bag = Bag(sword, (chippedItem, 2));
            string id = bag.GetSlot(0).InstanceId;
            InventoryCurrencyLedger ledger = Ledger(30);

            InventorySocketChoice socket = service.Choices(bag, 0, catalog).Single();
            Assert.That(socket.Action, Is.EqualTo(InventorySocketAction.SocketGem));
            Assert.That(socket.Socket, Is.Zero);
            Assert.That(service.Execute(bag, 0, socket, catalog, ledger).Succeeded, Is.True);
            Assert.That(bag.GetTotalQuantity("chipped-ruby"), Is.EqualTo(1));
            Assert.That(Mods(bag, id).GemIds, Is.EqualTo(new[] { "gem.chipped-ruby" }));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(30), "Socketing is free.");

            List<InventorySocketChoice> choices = service.Choices(bag, 0, catalog);
            Assert.That(choices.Select(choice => (choice.Action, choice.Socket)), Is.EquivalentTo(new[]
                { (InventorySocketAction.SocketGem, 1), (InventorySocketAction.RemoveGem, 0) }));
            InventorySocketChoice remove = choices.Single(choice => choice.Action == InventorySocketAction.RemoveGem);
            InventoryItemOperationPreview preview = service.Preview(bag, 0, remove, catalog, ledger);
            Assert.That(preview.Costs.Single().Amount, Is.EqualTo(25));
            Assert.That(preview.Outputs.Single().Item, Is.EqualTo(chippedItem));

            Assert.That(service.Execute(bag, 0, remove, catalog, ledger).Succeeded, Is.True);
            Assert.That(bag.GetTotalQuantity("chipped-ruby"), Is.EqualTo(2), "The gem comes back.");
            Assert.That(Mods(bag, id).GemCount, Is.Zero);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(5));

            service.Execute(bag, 0, service.Choices(bag, 0, catalog).First(), catalog, ledger);
            InventorySocketChoice removeAgain = service.Choices(bag, 0, catalog).Single(choice => choice.Action == InventorySocketAction.RemoveGem);
            Assert.That(service.Execute(bag, 0, removeAgain, catalog, ledger).Reason, Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(Mods(bag, id).GemCount, Is.EqualTo(1), "A failed removal changes nothing.");
        }

        [Test]
        public void Runes_ArePermanentAndSpellWordsInExactOrder()
        {
            InventoryContainer bag = Bag(sword, (elItem, 1), (ithItem, 1));
            string id = bag.GetSlot(0).InstanceId;

            InventorySocketChoice placeEl = service.Choices(bag, 0, catalog).Single(choice => choice.Socketable == el);
            InventoryItemOperationPreview first = service.Preview(bag, 0, placeEl, catalog, null);
            Assert.That(first.RequiresConfirmation, Is.True, "Runes cannot be removed.");
            Assert.That(first.Warnings.Single(), Does.Contain("permanent"));
            Assert.That(first.Facts, Has.Some.Contains("Could become Steel"));
            Assert.That(service.Execute(bag, 0, placeEl, catalog, null).Succeeded, Is.True);
            Assert.That(service.Choices(bag, 0, catalog).Any(choice => choice.Action == InventorySocketAction.RemoveGem), Is.False,
                "Runes never appear as removable.");

            InventorySocketChoice placeIth = service.Choices(bag, 0, catalog).Single(choice => choice.Socketable == ith);
            Assert.That(service.Preview(bag, 0, placeIth, catalog, null).Facts, Has.Some.Contains("Spells Steel"));
            InventoryStationOperationResult result = service.Execute(bag, 0, placeIth, catalog, null);
            Assert.That(result.Message, Does.Contain("Steel"));
            Assert.That(Mods(bag, id).RuneIds, Is.EqualTo(new[] { "rune.el", "rune.ith" }));
            Assert.That(catalog.GetRuneWord(sword, Mods(bag, id).RuneIds), Is.SameAs(steel));
            Assert.That(InventoryItemPresentation.DisplayName(bag.GetSlot(0), catalog), Is.EqualTo("sword · Steel"));

            InventoryStatTotals stats = new InventoryInstanceStatService(catalog).Compute(bag.GetSlot(0));
            Assert.That(stats.GetStat("Damage"), Is.EqualTo(5f), "The word bonus.");
            Assert.That(stats.GetStat("Light") + stats.GetStat("Speed"), Is.EqualTo(2f), "Plus each rune's own bonus.");

            Assert.That(catalog.GetRuneWord(sword, new[] { "rune.ith", "rune.el" }), Is.Null, "Order matters.");
            Assert.That(catalog.GetRuneWord(sword, new[] { "rune.el" }), Is.Null, "A partial word gives nothing.");
            Assert.That(catalog.GetRuneWord(ring, new[] { "rune.el", "rune.ith" }), Is.Null, "Steel only works on main-hand items.");
        }

        [Test]
        public void FullSlots_OfferNoPlacement()
        {
            ring.EditorSetWorkbenchRules(sockets: 0, runeSlots: 1);
            InventoryContainer bag = Bag(ring, (elItem, 2));
            service.Execute(bag, 0, service.Choices(bag, 0, catalog).Single(), catalog, null);
            Assert.That(service.Choices(bag, 0, catalog), Is.Empty, "No free rune slot and no gem sockets.");
            var forced = new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, el);
            Assert.That(service.Preview(bag, 0, forced, catalog, null).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));
        }

        [Test]
        public void GemChain_CombinesThreeIntoTheNextTier()
        {
            List<InventoryRecipeDefinition> recipes = InventoryV3GemRecipes.BuildChain(catalog.Socketables, null);
            recipes.ForEach(recipe => Track(recipe));
            Assert.That(recipes.Select(recipe => recipe.Output), Is.EqualTo(new[] { rubyItem, perfectItem }), "Perfect is the top of the chain.");
            Assert.That(recipes[0].Ingredients.Single().Quantity, Is.EqualTo(InventoryV3GemRecipes.GemsPerCombine));

            var recipeCatalog = Track(ScriptableObject.CreateInstance<InventoryRecipeCatalog>());
            recipeCatalog.EditorSetRecipes(recipes);
            var book = new InventoryRecipeBook();
            book.LearnDefaults(recipeCatalog);
            var bag = new InventoryContainer(4);
            bag.Add(chippedItem, 9);
            var crafting = new InventoryCraftingService();
            Assert.That(crafting.Craft(new InventoryCraftRequest(recipes[0], book, bag, 3)).Succeeded, Is.True);
            Assert.That(crafting.Craft(new InventoryCraftRequest(recipes[1], book, bag, 1)).Succeeded, Is.True);
            Assert.That(bag.GetTotalQuantity("perfect-ruby"), Is.EqualTo(1));
            Assert.That(bag.GetTotalQuantity("chipped-ruby") + bag.GetTotalQuantity("ruby"), Is.Zero);
        }

        private InventoryContainer Bag(InventoryItemDefinition gear, params (InventoryItemDefinition item, int quantity)[] extras)
        {
            var bag = new InventoryContainer(6);
            bag.Add(gear, 1);
            foreach ((InventoryItemDefinition item, int quantity) in extras) bag.Add(item, quantity);
            return bag;
        }

        private static InventoryItemModifications Mods(InventoryContainer bag, string id) => bag.GetSlot(bag.FindByInstanceId(id)).Modifications;

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            ledger.Add("gold", balance);
            return ledger;
        }

        private InventorySocketableDefinition Socketable(string id, InventorySocketableKind kind, InventoryItemDefinition item,
            InventoryStatBlock stats, InventorySocketableDefinition upgrade)
        {
            var socketable = Track(ScriptableObject.CreateInstance<InventorySocketableDefinition>());
            socketable.EditorSetData(id, kind, item, stats, null, InventoryGemTier.Normal, upgrade);
            return socketable;
        }

        private InventoryItemDefinition Gear(string id, InventoryEquipmentSlot slot)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, false, 1, 1f, false, true,
                string.Empty, slot, true, true, 0, 0, 100);
            return item;
        }

        private InventoryItemDefinition Resource(string id)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 99, 0.1f, false, true,
                string.Empty);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
