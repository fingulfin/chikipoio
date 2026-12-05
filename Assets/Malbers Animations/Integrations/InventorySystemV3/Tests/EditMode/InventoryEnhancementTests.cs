using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Enhancement: each failure mode, protection, the level cap, milestones, and the stats it adds.</summary>
    public sealed class InventoryEnhancementTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventoryEnhancementService service = new InventoryEnhancementService();
        private InventoryItemDefinition sword, ore, charm;
        private InventoryCurrencyDefinition gold;

        [SetUp]
        public void SetUp()
        {
            sword = Item("sword", false);
            sword.EditorSetWorkbenchRules(enhance: true, maxLevel: 4, stats: InventoryStatBlock.Of("Strength", 10f));
            ore = Item("ore", true);
            charm = Item("charm", true);
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Success_RaisesTheLevelAndUsesTheCosts()
        {
            InventoryEnhancementProfile profile = Profile(Step(1, 1f, InventoryEnhancementFailure.Nothing));
            (InventoryContainer bag, string id) = Bag(0);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview preview = service.Preview(bag, 0, profile, ledger);
            Assert.That(preview.CanExecute, Is.True, preview.ReasonText);
            Assert.That(preview.RequiresConfirmation, Is.False, "A certain upgrade needs no confirmation.");
            InventoryStationOperationResult result = service.Execute(bag, 0, profile, ledger, false, new System.Random(1));
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Upgraded));
            Assert.That(Level(bag, id), Is.EqualTo(1));
            Assert.That(bag.GetTotalQuantity("ore"), Is.EqualTo(3));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(90));
            Assert.That(bag.FindByInstanceId(id), Is.Not.EqualTo(-1), "The instance ID never changes.");
        }

        [Test]
        public void SoftFailure_KeepsTheLevelButUsesTheMaterials()
        {
            InventoryEnhancementProfile profile = Profile(Step(3, 0f, InventoryEnhancementFailure.Nothing));
            (InventoryContainer bag, string id) = Bag(2);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview preview = service.Preview(bag, 0, profile, ledger);
            Assert.That(preview.RequiresConfirmation, Is.False);
            Assert.That(preview.Facts, Has.Some.Contains("stays +2"));
            InventoryStationOperationResult result = service.Execute(bag, 0, profile, ledger);
            Assert.That(result.Succeeded, Is.True, "A completed roll is a successful operation, whatever it rolls.");
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Kept));
            Assert.That(Level(bag, id), Is.EqualTo(2));
            Assert.That(bag.GetTotalQuantity("ore"), Is.EqualTo(3));
        }

        [Test]
        public void DropFailure_DropsOneLevelUnlessProtected()
        {
            InventoryEnhancementProfile profile = Profile(Step(4, 0f, InventoryEnhancementFailure.DropOne));
            (InventoryContainer bag, string id) = Bag(3);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview risky = service.Preview(bag, 0, profile, ledger);
            Assert.That(risky.RequiresConfirmation, Is.True);
            Assert.That(risky.Warnings.Single(), Does.Contain("drops it to +2"));
            Assert.That(service.Preview(bag, 0, profile, ledger, true).BlockReason, Is.EqualTo(InventoryStationBlockReason.MissingItems),
                "Protection needs the charm.");

            bag.Add(charm, 1);
            InventoryItemOperationPreview guarded = service.Preview(bag, 0, profile, ledger, true);
            Assert.That(guarded.RequiresConfirmation, Is.False, "Protected attempts cannot lose anything.");
            InventoryStationOperationResult kept = service.Execute(bag, 0, profile, ledger, true);
            Assert.That(kept.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Kept));
            Assert.That(kept.ProtectionUsed, Is.True);
            Assert.That(bag.GetTotalQuantity("charm"), Is.Zero, "The charm is used when it saves the item.");
            Assert.That(Level(bag, id), Is.EqualTo(3));

            InventoryStationOperationResult dropped = service.Execute(bag, 0, profile, ledger);
            Assert.That(dropped.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Dropped));
            Assert.That(dropped.ResultingLevel, Is.EqualTo(2));
            Assert.That(Level(bag, id), Is.EqualTo(2));
        }

        [Test]
        public void CharmIsKeptWhenTheRollSucceeds()
        {
            InventoryEnhancementProfile profile = Profile(Step(1, 1f, InventoryEnhancementFailure.DropOne));
            (InventoryContainer bag, _) = Bag(0);
            bag.Add(charm, 1);
            InventoryStationOperationResult result = service.Execute(bag, 0, profile, Ledger(100), true);
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Upgraded));
            Assert.That(result.ProtectionUsed, Is.False);
            Assert.That(bag.GetTotalQuantity("charm"), Is.EqualTo(1));
        }

        [Test]
        public void DestroyFailure_RemovesTheItemUnlessProtected()
        {
            InventoryEnhancementProfile profile = Profile(Step(2, 0f, InventoryEnhancementFailure.Destroy));
            (InventoryContainer bag, string id) = Bag(1);
            InventoryItemOperationPreview preview = service.Preview(bag, 0, profile, Ledger(100));
            Assert.That(preview.Warnings.Single(), Does.Contain("destroys"));
            InventoryStationOperationResult result = service.Execute(bag, 0, profile, Ledger(100));
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Destroyed));
            Assert.That(bag.ContainsInstance(id), Is.False);
        }

        [Test]
        public void CapAndMissingStepsBlockWithoutChangingAnything()
        {
            InventoryEnhancementProfile profile = Profile(Step(1, 1f, InventoryEnhancementFailure.Nothing));
            (InventoryContainer capped, _) = Bag(4);
            Assert.That(service.Preview(capped, 0, profile, Ledger(100)).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible),
                "+4 is the sword's maximum.");
            (InventoryContainer bag, string id) = Bag(1);
            Assert.That(service.Execute(bag, 0, profile, Ledger(100)).Reason, Is.EqualTo(InventoryStationBlockReason.NotEligible), "No step reaches +2.");
            Assert.That(Level(bag, id), Is.EqualTo(1));
            InventoryCurrencyLedger poor = Ledger(5);
            (InventoryContainer broke, _) = Bag(0);
            Assert.That(service.Execute(broke, 0, profile, poor).Reason, Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(broke.GetTotalQuantity("ore"), Is.EqualTo(4));
            Assert.That(poor.GetBalance("gold"), Is.EqualTo(5));
        }

        [Test]
        public void Milestones_AndFlatBonuses_FeedTheStatLayer()
        {
            InventoryEnhancementProfile profile = Profile(Step(1, 1f, InventoryEnhancementFailure.Nothing));
            profile.EditorSetData(gold, profile.Steps, charm, 0.1f, new[] { 3, 6 }, 0.05f, InventoryStatBlock.Of("Power", 2f));
            var catalog = Track(ScriptableObject.CreateInstance<InventoryModificationCatalog>());
            catalog.EditorSetEnhancement(profile);
            var stats = new InventoryInstanceStatService(catalog);

            Assert.That(profile.MilestonesReached(3), Is.EqualTo(1));
            Assert.That(stats.Compute(sword, 100, InventoryItemModifications.None.WithEnhancementLevel(3)).GetStat("Strength"),
                Is.EqualTo(10f * 1.3f + 10f * 0.05f).Within(0.001f), "Base × (1 + 3 × 0.1) plus one milestone.");
            Assert.That(stats.Compute(sword, 100, InventoryItemModifications.None.WithEnhancementLevel(2)).GetStat("Strength"),
                Is.EqualTo(12f).Within(0.001f));

            InventoryItemDefinition ring = Item("ring", false);
            ring.EditorSetWorkbenchRules(enhance: true, maxLevel: 5);
            Assert.That(stats.Compute(ring, 100, InventoryItemModifications.None.WithEnhancementLevel(4)).GetStat("Power"), Is.EqualTo(8f),
                "Items without base stats get the flat bonus per level.");
        }

        private InventoryEnhancementStep Step(int level, float chance, InventoryEnhancementFailure failure) => new InventoryEnhancementStep
        {
            level = level,
            successChance = chance,
            failure = failure,
            cost = 10,
            materials = new List<InventoryRecipeIngredient> { new InventoryRecipeIngredient(ore, 1) }
        };

        private InventoryEnhancementProfile Profile(params InventoryEnhancementStep[] steps)
        {
            var profile = Track(ScriptableObject.CreateInstance<InventoryEnhancementProfile>());
            profile.EditorSetData(gold, steps, charm);
            return profile;
        }

        private (InventoryContainer bag, string id) Bag(int level)
        {
            var bag = new InventoryContainer(6);
            bag.Add(sword, 1);
            bag.Add(ore, 4);
            string id = bag.GetSlot(0).InstanceId;
            if (level > 0) bag.SetModifications(id, InventoryItemModifications.None.WithEnhancementLevel(level));
            return (bag, id);
        }

        private static int Level(InventoryContainer bag, string id) => bag.GetSlot(bag.FindByInstanceId(id)).Modifications.EnhancementLevel;

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            ledger.Add("gold", balance);
            return ledger;
        }

        private InventoryItemDefinition Item(string id, bool stackable)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, stackable ? InventoryItemCategory.Resource : InventoryItemCategory.Weapon,
                InventoryItemRarity.Common, stackable, stackable ? 99 : 1, 1f, false, true, string.Empty,
                stackable ? InventoryEquipmentSlot.None : InventoryEquipmentSlot.MainHand, true, true, 0, 0, stackable ? 0 : 100);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
