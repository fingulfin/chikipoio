using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Enchanting: validity and station rules, costs, overwrite confirmation, removal, limited uses, and expiry.</summary>
    public sealed class InventoryEnchantingTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventoryEnchantingService service = new InventoryEnchantingService();
        private InventoryItemDefinition sword, apple, dust;
        private InventoryEnchantmentDefinition frost, keen, guard;
        private InventoryStationType table, forge;
        private InventoryModificationCatalog catalog;
        private InventoryCurrencyDefinition gold;

        [SetUp]
        public void SetUp()
        {
            sword = Item("sword", InventoryItemCategory.Weapon, false);
            sword.EditorSetWorkbenchRules(enchant: true);
            apple = Item("apple", InventoryItemCategory.Consumable, true);
            dust = Item("dust", InventoryItemCategory.Resource, true);
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
            table = Station("table", InventoryStationTabs.Enchant);
            forge = Station("forge", InventoryStationTabs.Craft);
            frost = Enchantment("frost", "Frostbite", true, 1, new[] { InventoryItemCategory.Weapon },
                new[] { new InventoryRecipeIngredient(dust, 2) }, 30);
            keen = Enchantment("keen", "Keen Edge", false, 3, null, null, 0);
            guard = Enchantment("guard", "Guard", true, 1, new[] { InventoryItemCategory.Armour }, null, 0);
            catalog = Track(ScriptableObject.CreateInstance<InventoryModificationCatalog>());
            catalog.EditorSetEnchantments(new[] { frost, keen, guard });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Validity_ChecksTheItemTheEnchantmentAndTheStation()
        {
            InventoryContainer bag = Bag();
            bag.Add(apple, 1);
            InventoryCurrencyLedger ledger = Ledger(100);
            Assert.That(service.Preview(bag, 0, frost, ledger, table).CanExecute, Is.True, service.Preview(bag, 0, frost, ledger, table).ReasonText);
            Assert.That(service.Preview(bag, 0, guard, ledger, table).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible), "Armour only.");
            Assert.That(service.Preview(bag, 0, frost, ledger, forge).BlockReason, Is.EqualTo(InventoryStationBlockReason.WrongStation));
            Assert.That(service.Preview(bag, 0, frost, ledger, null).BlockReason, Is.EqualTo(InventoryStationBlockReason.WrongStation));
            Assert.That(service.Preview(bag, bag.FindFirst("apple"), frost, ledger, table).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));

            InventoryStationType special = Station("special", InventoryStationTabs.Enchant);
            keen.EditorSetData("keen", "Keen Edge", string.Empty, InventoryStatBlock.Of("Crit", 1f), false, 3, station: special);
            Assert.That(service.Preview(bag, 0, keen, ledger, table).ReasonText, Does.Contain("special"), "Some enchantments need their own station.");
            Assert.That(service.Preview(bag, 0, keen, ledger, special).CanExecute, Is.True);
        }

        [Test]
        public void Apply_ChargesAndReplacingNeedsConfirmation()
        {
            InventoryContainer bag = Bag();
            string id = bag.GetSlot(0).InstanceId;
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview first = service.Preview(bag, 0, frost, ledger, table, catalog);
            Assert.That(first.RequiresConfirmation, Is.False);
            Assert.That(service.Execute(bag, 0, frost, ledger, table, catalog).Succeeded, Is.True);
            Assert.That(Mods(bag, id).EnchantmentId, Is.EqualTo("frost"));
            Assert.That(Mods(bag, id).EnchantmentUsesRemaining, Is.Zero, "Permanent enchantments have no uses.");
            Assert.That(bag.GetTotalQuantity("dust"), Is.EqualTo(1));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(70));
            Assert.That(service.Preview(bag, 0, frost, ledger, table, catalog).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible),
                "It already has Frostbite.");

            InventoryItemOperationPreview replace = service.Preview(bag, 0, keen, ledger, table, catalog);
            Assert.That(replace.RequiresConfirmation, Is.True);
            Assert.That(replace.Warnings.Single(), Does.Contain("Replaces Frostbite"));
            Assert.That(service.Execute(bag, 0, keen, ledger, table, catalog).Succeeded, Is.True);
            Assert.That(Mods(bag, id).EnchantmentId, Is.EqualTo("keen"));
            Assert.That(Mods(bag, id).EnchantmentUsesRemaining, Is.EqualTo(3));

            Assert.That(service.PreviewRemove(bag, 0, catalog).Warnings.Single(), Does.Contain("Keen Edge will be lost"));
            Assert.That(service.ExecuteRemove(bag, 0, catalog).Succeeded, Is.True);
            Assert.That(Mods(bag, id).HasEnchantment, Is.False);
            Assert.That(service.PreviewRemove(bag, 0, catalog).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));
        }

        [Test]
        public void LimitedEnchantments_CountDownAndExpire()
        {
            InventoryContainer bag = Bag();
            string id = bag.GetSlot(0).InstanceId;
            service.Execute(bag, 0, keen, Ledger(0), table, catalog);
            var expired = new List<string>();
            service.Expired += (instance, enchantment) => expired.Add(instance + ":" + enchantment.EnchantmentId);

            Assert.That(service.TickUse(bag, id, catalog), Is.EqualTo(2));
            Assert.That(service.Preview(bag, 0, keen, Ledger(0), table, catalog).Facts, Has.Some.Contains("Refreshes to 3 uses"),
                "Reapplying a limited enchantment refreshes it.");
            Assert.That(service.TickUse(bag, id, catalog, 5), Is.Zero);
            Assert.That(Mods(bag, id).HasEnchantment, Is.False);
            Assert.That(expired, Is.EqualTo(new[] { id + ":keen" }));
            Assert.That(service.TickUse(bag, id, catalog), Is.EqualTo(-1));

            service.Execute(bag, 0, frost, Ledger(100), table, catalog);
            Assert.That(service.TickUse(bag, id, catalog), Is.EqualTo(-1), "Permanent enchantments never tick.");
            Assert.That(Mods(bag, id).EnchantmentId, Is.EqualTo("frost"));
        }

        [Test]
        public void Stats_IncludeTheEnchantment()
        {
            InventoryContainer bag = Bag();
            service.Execute(bag, 0, keen, Ledger(0), table, catalog);
            Assert.That(new InventoryInstanceStatService(catalog).Compute(bag.GetSlot(0)).GetStat("Crit"), Is.EqualTo(1f));
        }

        [Test]
        public void StartingEnchantment_EveryNewCopyHasIt()
        {
            InventoryItemDefinition lightning = Item("lightning", InventoryItemCategory.Weapon, false);
            lightning.EditorSetStartingEnchantment(keen);
            var bag = new InventoryContainer(4);
            bag.Add(lightning, 2);
            Assert.That(bag.GetSlot(0).Modifications.EnchantmentId, Is.EqualTo("keen"), "Works without Can Enchant.");
            Assert.That(bag.GetSlot(0).Modifications.EnchantmentUsesRemaining, Is.EqualTo(3), "Limited enchantments start full.");
            Assert.That(bag.GetSlot(1).Modifications.EnchantmentId, Is.EqualTo("keen"));
            Assert.That(new InventoryInstanceStatService(catalog).Compute(bag.GetSlot(0)).GetStat("Crit"), Is.EqualTo(1f));

            lightning.EditorSetStartingEnchantment(frost);
            bag.Add(lightning, 1);
            Assert.That(bag.GetSlot(2).Modifications.EnchantmentUsesRemaining, Is.Zero, "Permanent enchantments have no uses.");
            Assert.That(bag.GetSlot(0).Modifications.EnchantmentId, Is.EqualTo("keen"), "Copies already made keep theirs.");

            dust.EditorSetStartingEnchantment(frost);
            Assert.That(dust.StartingModifications.IsEmpty, Is.True, "Stackable items never carry one.");
        }

        [Test]
        public void StartingEnchantment_LootKeepsItUnlessItRollsAnother()
        {
            sword.EditorSetStartingEnchantment(keen);
            var none = new InventoryLootUpgrades(0f, 1, 1, 0f, 0f);
            Assert.That(none.Roll(sword, new System.Random(1), 1f, catalog).EnchantmentId, Is.EqualTo("keen"));
            var always = new InventoryLootUpgrades(0f, 1, 1, 0f, 1f, null, new[] { frost });
            Assert.That(always.Roll(sword, new System.Random(1), 1f, catalog).EnchantmentId, Is.EqualTo("frost"));
        }

        private InventoryContainer Bag()
        {
            var bag = new InventoryContainer(4);
            bag.Add(sword, 1);
            bag.Add(dust, 3);
            return bag;
        }

        private static InventoryItemModifications Mods(InventoryContainer bag, string id) => bag.GetSlot(bag.FindByInstanceId(id)).Modifications;

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            if (balance > 0) ledger.Add("gold", balance);
            return ledger;
        }

        private InventoryEnchantmentDefinition Enchantment(string id, string title, bool permanent, int uses,
            IEnumerable<InventoryItemCategory> categories, IEnumerable<InventoryRecipeIngredient> materials, long cost)
        {
            var enchantment = Track(ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>());
            enchantment.EditorSetData(id, title, string.Empty, InventoryStatBlock.Of("Crit", 1f), permanent, uses, categories, materials,
                cost > 0 ? new[] { new InventoryCurrencyPrice(gold, cost) } : null);
            return enchantment;
        }

        private InventoryStationType Station(string id, InventoryStationTabs tabs)
        {
            var station = Track(ScriptableObject.CreateInstance<InventoryStationType>());
            station.EditorSetData(id, id, tabs);
            return station;
        }

        private InventoryItemDefinition Item(string id, InventoryItemCategory category, bool stackable)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, category, InventoryItemRarity.Common, stackable, stackable ? 99 : 1, 1f, false, true,
                string.Empty, stackable ? InventoryEquipmentSlot.None : InventoryEquipmentSlot.MainHand, true, true, 0, 0, stackable ? 0 : 100);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
