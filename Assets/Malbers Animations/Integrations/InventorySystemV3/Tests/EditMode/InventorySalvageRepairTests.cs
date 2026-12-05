using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Salvage and repair: eligibility, yields, returned gems, warnings, bulk salvage, and repair costs.</summary>
    public sealed class InventorySalvageRepairTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventorySalvageService salvage = new InventorySalvageService();
        private readonly InventoryRepairService repair = new InventoryRepairService();
        private InventoryItemDefinition ore, leather, ruby, whetstone;
        private InventoryCurrencyDefinition gold;
        private InventorySalvageProfile salvageProfile;
        private InventoryRepairProfile repairProfile;

        [SetUp]
        public void SetUp()
        {
            ore = Item("ore", InventoryItemCategory.Resource);
            leather = Item("leather", InventoryItemCategory.Resource);
            ruby = Item("ruby", InventoryItemCategory.Resource);
            whetstone = Item("whetstone", InventoryItemCategory.Resource);
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
            salvageProfile = Track(ScriptableObject.CreateInstance<InventorySalvageProfile>());
            salvageProfile.EditorSetData(new[]
            {
                new InventorySalvageProfile.RarityYields { rarity = InventoryItemRarity.Common, yields = new List<InventorySalvageYield>
                    { new InventorySalvageYield(ore, 2, 2), new InventorySalvageYield(leather, 1, 1, 0.5f) } },
                new InventorySalvageProfile.RarityYields { rarity = InventoryItemRarity.Rare, yields = new List<InventorySalvageYield>
                    { new InventorySalvageYield(ore, 5, 6) } }
            }, 0.1f, true, InventoryItemRarity.Uncommon);
            repairProfile = Track(ScriptableObject.CreateInstance<InventoryRepairProfile>());
            repairProfile.EditorSetData(gold, new[] { new InventoryRepairProfile.RarityRate { rarity = InventoryItemRarity.Common, costPerPoint = 0.5f } },
                2f, new[] { new InventoryRecipeIngredient(whetstone, 1) });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Salvage_OnlyTakesEligibleItems()
        {
            InventoryItemDefinition sword = Gear("sword"), key = Gear("key", category: InventoryItemCategory.KeyItem);
            InventoryItemDefinition heirloom = Gear("heirloom");
            heirloom.EditorSetWorkbenchRules(canSalvage: false);
            InventoryContainer bag = Bag(sword, key, heirloom);
            string swordId = bag.GetSlot(0).InstanceId;

            Assert.That(salvage.Preview(bag, 0, salvageProfile).CanExecute, Is.True);
            Assert.That(salvage.Preview(bag, 0, salvageProfile, id => id == swordId).BlockReason, Is.EqualTo(InventoryStationBlockReason.Equipped));
            Assert.That(salvage.Preview(bag, 1, salvageProfile).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible), "Key items are never salvaged.");
            Assert.That(salvage.Preview(bag, 2, salvageProfile).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));
            Assert.That(salvage.Preview(bag, 5, salvageProfile).BlockReason, Is.EqualTo(InventoryStationBlockReason.InvalidRequest));
            InventoryItemDefinition legend = Gear("legend", InventoryItemRarity.Legendary);
            Assert.That(salvage.Preview(Bag(legend), 0, salvageProfile).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible),
                "No yields for its rarity.");
        }

        [Test]
        public void Salvage_ScalesByEnhancementReturnsGemsAndWarnsAboutRunes()
        {
            InventoryItemDefinition sword = Gear("sword");
            sword.EditorSetWorkbenchRules(sockets: 1, runeSlots: 1, enhance: true, enchant: true);
            InventoryContainer bag = Bag(sword);
            string id = bag.GetSlot(0).InstanceId;
            bag.SetModifications(id, InventoryItemModifications.None.WithEnhancementLevel(5).WithGem(0, "gem.ruby")
                .WithRuneAdded("rune.el").WithEnchantment("ench.frost", 0));
            var rules = new GemRules(ruby);

            InventoryItemOperationPreview preview = salvage.Preview(bag, 0, salvageProfile, null, rules);
            Assert.That(preview.CanExecute, Is.True, preview.ReasonText);
            Assert.That(preview.Outputs.First(output => output.Item == ore).MinimumQuantity, Is.EqualTo(3), "+5 at 10% per level turns 2 into 3.");
            Assert.That(preview.Outputs.Any(output => output.Item == ruby), Is.True, "Socketed gems come back.");
            Assert.That(preview.Warnings, Has.Some.Contains("Runes destroyed").And.Some.Contains("Enchantment lost"));
            Assert.That(preview.RequiresConfirmation, Is.True);

            InventoryStationOperationResult result = salvage.Execute(bag, 0, salvageProfile, null, rules, new System.Random(7));
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(bag.ContainsInstance(id), Is.False);
            Assert.That(bag.GetTotalQuantity("ore"), Is.EqualTo(3));
            Assert.That(bag.GetTotalQuantity("ruby"), Is.EqualTo(1));
        }

        [Test]
        public void Salvage_WithNoRoomChangesNothing()
        {
            InventoryItemDefinition sword = Gear("sword");
            var bag = new InventoryContainer(1);
            bag.Add(sword, 1);
            IReadOnlyList<InventorySlotSnapshot> before = bag.Capture();

            InventoryItemOperationPreview preview = salvage.Preview(bag, 0, salvageProfile);
            Assert.That(preview.BlockReason, Is.EqualTo(InventoryStationBlockReason.InventoryFull), "Ore and leather need two slots.");
            Assert.That(salvage.Execute(bag, 0, salvageProfile).Succeeded, Is.False);
            Assert.That(bag.Capture().Single().InstanceId, Is.EqualTo(before.Single().InstanceId));
        }

        [Test]
        public void SalvageAll_TakesCommonGearButNotEquippedOrRareItems()
        {
            InventoryItemDefinition sword = Gear("sword"), axe = Gear("axe"), bow = Gear("bow", InventoryItemRarity.Rare);
            InventoryContainer bag = Bag(sword, axe, bow, Gear("club"));
            bag.Add(ore, 4);
            string equipped = bag.GetSlot(3).InstanceId;

            InventoryItemOperationPreview preview = salvage.PreviewAll(bag, salvageProfile, id => id == equipped);
            Assert.That(preview.ItemCount, Is.EqualTo(2));
            Assert.That(preview.Outputs.First(output => output.Item == ore).MinimumQuantity, Is.EqualTo(4));
            Assert.That(preview.RequiresConfirmation, Is.True);

            Assert.That(salvage.ExecuteAll(bag, salvageProfile, id => id == equipped, null, new System.Random(3)).Succeeded, Is.True);
            Assert.That(bag.FindFirst("sword"), Is.EqualTo(-1));
            Assert.That(bag.FindFirst("axe"), Is.EqualTo(-1));
            Assert.That(bag.FindFirst("bow"), Is.Not.EqualTo(-1), "Above the rarity limit.");
            Assert.That(bag.ContainsInstance(equipped), Is.True, "Equipped items are never salvaged.");
            Assert.That(bag.GetTotalQuantity("ore"), Is.EqualTo(8));
        }

        [Test]
        public void Repair_ChargesByMissingDurabilityAndMaterials()
        {
            InventoryItemDefinition sword = Gear("sword");
            InventoryContainer bag = Bag(sword);
            bag.Add(whetstone, 2);
            string id = bag.GetSlot(0).InstanceId;
            bag.SetDurability(id, 40);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview preview = repair.Preview(bag, 0, repairProfile, ledger);
            Assert.That(preview.CanExecute, Is.True, preview.ReasonText);
            Assert.That(preview.Costs.Single().Amount, Is.EqualTo(30), "60 missing points at 0.5 gold each.");
            Assert.That(preview.Materials.Single().Need, Is.EqualTo(1));

            Assert.That(repair.Execute(bag, 0, repairProfile, ledger).Succeeded, Is.True);
            Assert.That(bag.GetSlot(0).Durability, Is.EqualTo(100));
            Assert.That(bag.GetSlot(0).InstanceId, Is.EqualTo(id));
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(70));
            Assert.That(bag.GetTotalQuantity("whetstone"), Is.EqualTo(1));
            Assert.That(repair.Preview(bag, 0, repairProfile, ledger).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));

            bag.SetDurability(id, 0);
            InventoryCurrencyLedger poor = Ledger(10);
            Assert.That(repair.Execute(bag, 0, repairProfile, poor).Reason, Is.EqualTo(InventoryStationBlockReason.Currency));
            Assert.That(bag.GetSlot(0).Durability, Is.Zero, "A failed repair changes nothing.");
            Assert.That(poor.GetBalance("gold"), Is.EqualTo(10));
        }

        [Test]
        public void RepairAll_SumsEveryDamagedItem()
        {
            InventoryItemDefinition sword = Gear("sword"), bow = Gear("bow", InventoryItemRarity.Rare);
            InventoryContainer bag = Bag(sword, bow, Gear("club"));
            bag.Add(whetstone, 5);
            bag.SetDurability(bag.GetSlot(0).InstanceId, 90);
            bag.SetDurability(bag.GetSlot(1).InstanceId, 95);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryItemOperationPreview preview = repair.PreviewAll(bag, repairProfile, ledger);
            Assert.That(preview.ItemCount, Is.EqualTo(2));
            Assert.That(preview.Costs.Single().Amount, Is.EqualTo(15), "10 × 0.5 for the common sword and 5 × 2 for the rare bow.");
            Assert.That(preview.Materials.Single().Need, Is.EqualTo(2));
            Assert.That(repair.ExecuteAll(bag, repairProfile, ledger).Succeeded, Is.True);
            Assert.That(repair.DamagedSlots(bag), Is.Empty);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(85));
            Assert.That(repair.PreviewAll(bag, repairProfile, ledger).BlockReason, Is.EqualTo(InventoryStationBlockReason.NotEligible));
        }

        private InventoryContainer Bag(params InventoryItemDefinition[] items)
        {
            var bag = new InventoryContainer(8);
            foreach (InventoryItemDefinition item in items) bag.Add(item, 1);
            return bag;
        }

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            ledger.Add("gold", balance);
            return ledger;
        }

        private InventoryItemDefinition Gear(string id, InventoryItemRarity rarity = InventoryItemRarity.Common,
            InventoryItemCategory category = InventoryItemCategory.Weapon)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, category, rarity, false, 1, 1f, false, true, string.Empty,
                category == InventoryItemCategory.KeyItem ? InventoryEquipmentSlot.None : InventoryEquipmentSlot.MainHand, true, true, 0, 0,
                category == InventoryItemCategory.KeyItem ? 0 : 100);
            return item;
        }

        private InventoryItemDefinition Item(string id, InventoryItemCategory category)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, category, InventoryItemRarity.Common, true, 99, 1f, false, true, string.Empty,
                InventoryEquipmentSlot.None, true, true, 0, 0, 0);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private sealed class GemRules : IInventoryModificationRules
        {
            private readonly InventoryItemDefinition gem;
            public GemRules(InventoryItemDefinition gemItem) { gem = gemItem; }
            public float EnhancementMultiplierPerLevel => 0f;
            public InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level) => null;
            public InventoryStatBlock GetGemStats(string gemId) => null;
            public InventoryStatBlock GetRuneStats(string runeId) => null;
            public InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds) => null;
            public InventoryStatBlock GetEnchantmentStats(string enchantmentId) => null;
            public InventoryItemDefinition GetSocketableItem(string socketableId) => socketableId == "gem.ruby" ? gem : null;
            public string GetDisplayName(string id) => id;
        }
    }
}
