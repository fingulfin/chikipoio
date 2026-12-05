using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using K = MalbersAnimations.InventorySystem.V3.InventoryStatusModifierKind;
using R = MalbersAnimations.InventorySystem.V3.InventoryStatusReapplyRule;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The later effects: screen, controls, and inventory effects, and the systems they change.</summary>
    public sealed class InventoryStatusEffectMoreTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
            InventoryCraftingService.ExtraByproductChance = null;
        }

        private InventoryStatusEffectDefinition Preset(InventoryStatusEffectPreset preset)
        {
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            InventoryStatusEffectPresets.Apply(effect, preset);
            created.Add(effect);
            return effect;
        }

        private InventoryStatusReceiver Receiver(bool player = true)
        {
            var go = new GameObject("Status Target");
            created.Add(go);
            var receiver = go.AddComponent<InventoryStatusReceiver>();
            receiver.Configure(player, null);
            return receiver;
        }

        [Test]
        public void NewPresets_SayWhoTheyAffect()
        {
            InventoryStatusEffectPreset[] playerOnly =
            {
                InventoryStatusEffectPreset.Blinded, InventoryStatusEffectPreset.Drunk, InventoryStatusEffectPreset.Hallucinating,
                InventoryStatusEffectPreset.Deafened, InventoryStatusEffectPreset.Butterfingers, InventoryStatusEffectPreset.Silenced,
                InventoryStatusEffectPreset.Cursed, InventoryStatusEffectPreset.Corroded, InventoryStatusEffectPreset.Overburdened,
                InventoryStatusEffectPreset.Lucky, InventoryStatusEffectPreset.SilverTongue, InventoryStatusEffectPreset.Scholar,
                InventoryStatusEffectPreset.Dizzy
            };
            foreach (InventoryStatusEffectPreset preset in playerOnly)
            {
                InventoryStatusEffectDefinition effect = Preset(preset);
                Assert.That(effect.AffectsPlayerOnly, Is.True, preset.ToString());
                Assert.That(effect.Summary, Does.EndWith("Affects the player only."), preset.ToString());
                Assert.That(effect.Validate().Where(problem => !problem.Contains("no icon")), Is.Empty, preset.ToString());
            }
            foreach (InventoryStatusEffectPreset preset in new[] { InventoryStatusEffectPreset.Enraged, InventoryStatusEffectPreset.Petrified, InventoryStatusEffectPreset.Shocked })
                Assert.That(Preset(preset).AffectsPlayerOnly, Is.False, preset.ToString());
            Assert.That(Preset(InventoryStatusEffectPreset.SilverTongue).DisplayName, Is.EqualTo("Silver Tongue"));
            Assert.That(Preset(InventoryStatusEffectPreset.Enraged).IsBuff, Is.True, "Enraged counts as a buff.");
        }

        [Test]
        public void Totals_CombineTheNewModifiers()
        {
            InventoryStatusReceiver receiver = Receiver();
            foreach (InventoryStatusEffectPreset preset in new[]
                     {
                         InventoryStatusEffectPreset.Silenced, InventoryStatusEffectPreset.Corroded, InventoryStatusEffectPreset.Overburdened,
                         InventoryStatusEffectPreset.Lucky, InventoryStatusEffectPreset.SilverTongue, InventoryStatusEffectPreset.Scholar,
                         InventoryStatusEffectPreset.Butterfingers, InventoryStatusEffectPreset.Deafened, InventoryStatusEffectPreset.Dizzy,
                         InventoryStatusEffectPreset.Drunk, InventoryStatusEffectPreset.Cursed
                     })
                receiver.Apply(Preset(preset));

            InventoryStatusTotals totals = receiver.Totals;
            Assert.That(totals.ItemUseBlocked, Is.True);
            Assert.That(totals.DurabilityDrainPerSecond, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(totals.CarryWeightMultiplier, Is.EqualTo(0.7f).Within(0.0001f));
            Assert.That(totals.LootChanceMultiplier, Is.EqualTo(1.25f).Within(0.0001f));
            Assert.That(totals.LootExtraRolls, Is.EqualTo(1));
            Assert.That(totals.VendorBuyPercent, Is.EqualTo(-15f).Within(0.0001f));
            Assert.That(totals.VendorSellPercent, Is.EqualTo(15f).Within(0.0001f));
            Assert.That(totals.CraftingBonus, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(totals.LoseGripChance, Is.EqualTo(0.15f).Within(0.0001f));
            Assert.That(totals.LoseGripIntoWorld, Is.False, "Butterfingers puts the weapon back in the bag by default.");
            Assert.That(totals.MuffleStrength, Is.EqualTo(0.8f).Within(0.0001f));
            Assert.That(totals.MovementReversed, Is.True);
            Assert.That(totals.MovementDrift, Is.EqualTo(0.55f).Within(0.0001f));
            Assert.That(totals.LockAllEquipped, Is.True, "A curse no item carries locks everything equipped.");
            Assert.That(receiver.IsItemUseBlocked(out InventoryStatusEffectDefinition cause) && cause.DisplayName == "Silenced", Is.True);

            receiver.Clear();
            Assert.That(receiver.Totals.SameAs(new InventoryStatusTotals()), Is.True, "Everything returns to normal.");
        }

        [Test]
        public void RemoveMatching_RemovesByEffectOrTag()
        {
            InventoryStatusReceiver receiver = Receiver();
            InventoryStatusEffectDefinition cursed = Preset(InventoryStatusEffectPreset.Cursed);
            InventoryStatusEffectDefinition weakened = Preset(InventoryStatusEffectPreset.Weakened);
            InventoryStatusEffectDefinition burning = Preset(InventoryStatusEffectPreset.Burning);
            receiver.Apply(cursed);
            receiver.Apply(weakened);
            receiver.Apply(burning);

            var water = ScriptableObject.CreateInstance<InventoryRemoveStatusEffectAction>();
            created.Add(water);
            water.SetTargets(null, new[] { "Curse" });
            Assert.That(water.Description, Is.EqualTo("Removes Curse effects."));
            Assert.That(water.RemoveFrom(receiver.gameObject), Is.EqualTo(2), "Cursed and Weakened both carry the Curse tag.");
            Assert.That(receiver.Has(burning), Is.True);
            Assert.That(receiver.RemoveMatching(burning, null), Is.EqualTo(1));
            Assert.That(receiver.ActiveEffects, Is.Empty);
        }

        [Test]
        public void Loot_LuckRaisesChancesButNeverAboveCertainAndAddsARoll()
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData("test.loot.gem", "Gem", "", null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 99, 0f, false, true, "");
            created.Add(item);

            var independent = ScriptableObject.CreateInstance<InventoryLootTable>();
            created.Add(independent);
            independent.EditorSetContract("test.loot.independent", InventoryLootStrategy.IndependentChance);
            independent.EditorSetData(Enumerable.Range(0, 20).Select(_ => new InventoryLootTableEntry(item, 1f, 0.5f, 1, 1)), 1, 1, true);
            int plain = 0, lucky = 0, certain = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                plain += independent.Roll(seed).Count;
                lucky += independent.Roll(seed, 1.25f, 0).Count;
                certain += independent.Roll(seed, 3f, 0).Count;
            }
            Assert.That(lucky, Is.GreaterThan(plain), "Luck finds more.");
            Assert.That(certain, Is.EqualTo(50 * 20), "A chance can't go above certain: every entry drops, once.");
            Assert.That(independent.Roll(7).Select(roll => roll.Quantity), Is.EqualTo(independent.Roll(7, 1f, 0).Select(roll => roll.Quantity)), "No luck changes nothing.");

            var weighted = ScriptableObject.CreateInstance<InventoryLootTable>();
            created.Add(weighted);
            weighted.EditorSetContract("test.loot.weighted", InventoryLootStrategy.WeightedRolls);
            weighted.EditorSetData(new[] { new InventoryLootTableEntry(item, 1f, 1, 1) }, 2, 2, true);
            Assert.That(weighted.Roll(3, 1f, 1).Count, Is.EqualTo(3), "One extra roll on a table that allows duplicates.");
            weighted.EditorSetData(new[] { new InventoryLootTableEntry(item, 1f, 1, 1) }, 2, 2, false);
            Assert.That(weighted.Roll(3, 1f, 1).Count, Is.EqualTo(1), "No extra roll when duplicates are off (only one entry to give).");
        }

        [Test]
        public void Prices_SilverTongueLowersBuyingAndRaisesSelling()
        {
            InventoryStatusReceiver receiver = Receiver();
            var modifier = new InventoryStatusPriceModifier(() => receiver);
            var buy = new InventoryPriceQuery(null, null, InventoryPriceDirection.Buy, "gold");
            var sell = new InventoryPriceQuery(null, null, InventoryPriceDirection.Sell, "gold");
            Assert.That(InventoryVendorPricing.Quote(buy, 100, new IInventoryPriceModifier[] { modifier }).UnitPrice, Is.EqualTo(100), "No effect, no change.");

            receiver.Apply(Preset(InventoryStatusEffectPreset.SilverTongue));
            Assert.That(InventoryVendorPricing.Quote(buy, 100, new IInventoryPriceModifier[] { modifier }).UnitPrice, Is.EqualTo(85));
            Assert.That(InventoryVendorPricing.Quote(sell, 100, new IInventoryPriceModifier[] { modifier }).UnitPrice, Is.EqualTo(115));

            receiver.Clear();
            Assert.That(InventoryVendorPricing.Quote(sell, 100, new IInventoryPriceModifier[] { modifier }).UnitPrice, Is.EqualTo(100), "Prices return to normal.");
        }

        [Test]
        public void Crafting_ScholarAddsByproductChance()
        {
            Assert.That(InventoryCraftingService.ByproductChance(0.5f, 0f), Is.EqualTo(0.5f).Within(0.0001f));
            InventoryCraftingService.ExtraByproductChance = () => 0.1f;
            Assert.That(InventoryCraftingService.ByproductChance(0.5f, 0f), Is.EqualTo(0.6f).Within(0.0001f));
            Assert.That(InventoryCraftingService.ByproductChance(0.95f, 0f), Is.EqualTo(1f), "Never above certain.");
        }

        [Test]
        public void Container_CarryLimitScalesWithOverburdened()
        {
            var ore = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            ore.EditorSetData("test.weight.ore", "Ore", "", null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 99, 1f, false, true, "");
            created.Add(ore);
            var container = new InventoryContainer(new InventoryCapacityRules(10, null, 10f, true));
            Assert.That(container.GetAddableQuantity(ore), Is.EqualTo(10));
            container.CarryWeightScale = 0.7f;
            Assert.That(container.MaxCarryWeight, Is.EqualTo(7f).Within(0.0001f));
            Assert.That(container.GetAddableQuantity(ore), Is.EqualTo(7), "Overburdened: 30% less before the bag refuses more.");
            Assert.That(container.CreateWorkingCopy().CarryWeightScale, Is.EqualTo(0.7f), "Working copies keep the limit.");
        }

        [Test]
        public void Validation_FlagsBadStrengthsAndPlayerOnlyOnHit()
        {
            InventoryStatusEffectDefinition blinded = Preset(InventoryStatusEffectPreset.Blinded);
            blinded.SetData(blinded.EffectId, "Too Dark", "", InventoryStatusEffectCategory.Debuff, 4f, R.Refresh, 1,
                new[] { InventoryStatusModifier.Screen(InventoryStatusScreenStyle.Vignette, 150f) });
            Assert.That(blinded.Validate(), Has.Some.Contains("strength from 1 to 100"));

            var sword = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            sword.EditorSetData("test.sword", "Sword", "", null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, false, 1, 1f, false, true, "",
                InventoryEquipmentSlot.MainHand);
            created.Add(sword);
            sword.SetStatusEffects(new[] { new InventoryStatusEffectApplication(Preset(InventoryStatusEffectPreset.Dizzy)) });
            var issues = MalbersAnimations.InventorySystem.V3.Editor.InventoryV3ContentValidationService.Validate(sword).Issues;
            Assert.That(issues.Any(issue => issue.Message.Contains("only affects the player")), Is.True);
        }
    }
}
