using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The demo enchantments built on status effects: offered at the Enchanting Table, and each one does what it says.</summary>
    public sealed class InventoryStatusEnchantmentTests
    {
        [Test]
        public void StatusEnchantments_AreOfferedAndApplyARealEffectOnHit()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);
            Assert.That(catalog, Is.Not.Null);
            int count = 0;
            foreach (string path in InventoryV3DemoStatusEffects.StatusEnchantmentPaths)
            {
                var enchantment = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path);
                Assert.That(enchantment, Is.Not.Null, path + " ships.");
                string name = enchantment.DisplayName;
                Assert.That(catalog.Enchantments, Does.Contain(enchantment), name + " is offered at the Enchanting Table.");
                Assert.That(enchantment.HasOnHitEffects, Is.True, name + " applies an effect on hit.");
                InventoryStatusEffectApplication hit = enchantment.OnHitEffects.First();
                Assert.That(hit.effect, Is.Not.Null, name);
                Assert.That(hit.effect.AffectsPlayerOnly, Is.False, name + " uses an effect that works on enemies.");
                Assert.That(hit.chance, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), name);
                Assert.That(enchantment.EquippedEffect, Is.Not.Null, name + " shows on the blade.");
                Assert.That(enchantment.Icon, Is.Not.Null, name + " has an icon.");
                Assert.That(enchantment.EffectSummary, Does.Contain(hit.effect.DisplayName), name + " says what it does.");
                SerializedProperty categories = new SerializedObject(enchantment).FindProperty("validCategories");
                Assert.That(Enumerable.Range(0, categories.arraySize).Any(i => categories.GetArrayElementAtIndex(i).enumValueIndex == (int)InventoryItemCategory.Weapon),
                    Is.True, name + " goes on weapons.");
                string[] errors = InventoryV3ContentValidationService.Validate(enchantment).Issues
                    .Where(issue => issue.Severity == InventoryV3IssueSeverity.Error).Select(issue => issue.Message).ToArray();
                Assert.That(errors, Is.Empty, name + ": " + string.Join("; ", errors));
                count++;
            }
            Assert.That(count, Is.EqualTo(10), "Ember, Stormcall, and the eight added on 29 September 2026.");
            Assert.That(catalog.Enchantments.Select(value => value.EnchantmentId).Distinct().Count(), Is.EqualTo(catalog.Enchantments.Count),
                "Every enchantment has its own ID.");
        }

        [Test]
        public void SelfEnchantments_GiveTheWearerSomethingAndGoOnTheRightGear()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);
            var armour = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>("Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Items/HunterArmour.asset");
            var sword = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>("Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Items/IronSword.asset");
            int count = 0;
            foreach (string path in InventoryV3DemoStatusEffects.SelfEnchantmentPaths)
            {
                var enchantment = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path);
                Assert.That(enchantment, Is.Not.Null, path + " ships.");
                string name = enchantment.DisplayName;
                Assert.That(catalog.Enchantments, Does.Contain(enchantment), name + " is offered at the Enchanting Table.");
                Assert.That(enchantment.HasSelfEffects, Is.True, name + " gives the wearer an effect or a resistance.");
                Assert.That(enchantment.HasOnHitEffects, Is.False, name);
                Assert.That(enchantment.EffectSummary, Does.Contain("while equipped").Or.Contain("Resists"), name + " says what it does: " + enchantment.EffectSummary);
                Assert.That(enchantment.Accepts(armour) != enchantment.Accepts(sword), Is.True, name + " goes on armour or weapons, not both.");
                string[] errors = InventoryV3ContentValidationService.Validate(enchantment).Issues
                    .Where(issue => issue.Severity != InventoryV3IssueSeverity.Recommendation).Select(issue => issue.Message).ToArray();
                Assert.That(errors, Is.Empty, name + ": " + string.Join("; ", errors));
                count++;
            }
            Assert.That(count, Is.EqualTo(7));
        }
    }
}
