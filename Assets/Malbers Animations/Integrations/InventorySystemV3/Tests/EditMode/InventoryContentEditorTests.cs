using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryContentEditorTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();
        private string tempFolder;

        [SetUp]
        public void SetUp()
        {
            tempFolder = "Assets/__InventoryV3ContentTests_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", tempFolder.Substring("Assets/".Length));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object value in cleanup)
                if (value != null && !EditorUtility.IsPersistent(value)) UnityEngine.Object.DestroyImmediate(value);
            cleanup.Clear();
            if (!string.IsNullOrEmpty(tempFolder)) AssetDatabase.DeleteAsset(tempFolder);
            InventoryV3ProjectScanner.Invalidate();
        }

        [Test]
        public void EveryContentDefinition_UsesTheMalbersStyleInspector()
        {
            UnityEngine.Object[] definitions =
            {
                Track(ScriptableObject.CreateInstance<InventoryItemCatalog>()),
                Track(ScriptableObject.CreateInstance<InventoryCapacityProfile>()),
                Track(ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryEquipmentProfile>()),
                Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryRecipeCatalog>()),
                Track(ScriptableObject.CreateInstance<InventoryVendorDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryLootTable>()),
                Track(ScriptableObject.CreateInstance<InventoryModifyStatAction>()),
                Track(ScriptableObject.CreateInstance<InventoryItemDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryStationType>()),
                Track(ScriptableObject.CreateInstance<InventorySocketableDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryRuneWordDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>()),
                Track(ScriptableObject.CreateInstance<InventoryModificationCatalog>()),
                Track(ScriptableObject.CreateInstance<InventoryEnhancementProfile>()),
                Track(ScriptableObject.CreateInstance<InventorySalvageProfile>()),
                Track(ScriptableObject.CreateInstance<InventoryRepairProfile>()),
                Track(ScriptableObject.CreateInstance<InventorySellValueProfile>())
            };

            foreach (UnityEngine.Object definition in definitions)
            {
                UnityEditor.Editor editor = Track(UnityEditor.Editor.CreateEditor(definition));
                Assert.That(editor, Is.InstanceOf<InventoryV3Inspector>(), definition.GetType().Name);
                Assert.That(editor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI: " + definition.GetType().Name);
            }
        }

        [Test]
        public void TypedActionDiscovery_ReturnsAllConcreteActionTypes()
        {
            Type[] types = InventoryV3ContentAuthoring.GetActionTypes();
            Assert.That(types, Contains.Item(typeof(InventoryModifyStatAction)));
            Assert.That(types, Contains.Item(typeof(InventoryCombatModifierAction)));
            Assert.That(types, Contains.Item(typeof(InventoryDurabilityAction)));
            Assert.That(types, Contains.Item(typeof(InventoryLearnRecipeAction)));
            Assert.That(types, Contains.Item(typeof(InventoryActionSequence)));
            Assert.That(types.All(type => !type.IsAbstract), Is.True);
        }

        [Test]
        public void CreateVariant_PreservesContentButGeneratesANewStableId()
        {
            InventoryItemDefinition source = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            source.EditorSetData("source-item-id", "Source", "Description", null,
                InventoryItemCategory.General, InventoryItemRarity.Common, true, 20, 1f, false, true, string.Empty);
            AssetDatabase.CreateAsset(source, tempFolder + "/Source.asset");

            var variant = InventoryV3ContentAuthoring.CreateVariant(source) as InventoryItemDefinition;

            Assert.That(variant, Is.Not.Null);
            Assert.That(variant.DisplayName, Is.EqualTo(source.DisplayName));
            Assert.That(variant.ItemId, Is.Not.Empty);
            Assert.That(variant.ItemId, Is.Not.EqualTo(source.ItemId));
            Assert.That(AssetDatabase.GetAssetPath(variant), Does.StartWith(tempFolder));
        }

        [Test]
        public void AddToCatalog_IsExplicitAndIdempotent()
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData("catalog-item", "Catalog Item", string.Empty, null,
                InventoryItemCategory.General, InventoryItemRarity.Common, true, 20, 0f, false, true, string.Empty);
            var catalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            AssetDatabase.CreateAsset(item, tempFolder + "/Item.asset");
            AssetDatabase.CreateAsset(catalog, tempFolder + "/Catalog.asset");

            Assert.That(InventoryV3ContentAuthoring.TryAddToCatalog(item, catalog, out _), Is.True);
            Assert.That(InventoryV3ContentAuthoring.TryAddToCatalog(item, catalog, out _), Is.True);
            Assert.That(catalog.Items.Count, Is.EqualTo(1));
            Assert.That(catalog.Items[0], Is.SameAs(item));
        }

        [Test]
        public void CreateActionForItem_CreatesACompanionAssetAndAssignsOnlyRequestedPhase()
        {
            InventoryItemDefinition item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData("action-item", "Action Item", string.Empty, null,
                InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 10, 0f, true, true, string.Empty);
            AssetDatabase.CreateAsset(item, tempFolder + "/Item.asset");

            InventoryItemAction action = InventoryV3ContentAuthoring.CreateActionForItem(
                item, InventoryItemActionPhase.Use, typeof(InventoryModifyStatAction));

            Assert.That(action, Is.TypeOf<InventoryModifyStatAction>());
            Assert.That(EditorUtility.IsPersistent(action), Is.True);
            Assert.That(item.GetActions(InventoryItemActionPhase.Use), Has.Count.EqualTo(1));
            Assert.That(item.GetActions(InventoryItemActionPhase.Use)[0], Is.SameAs(action));
            Assert.That(item.GetActions(InventoryItemActionPhase.Equip), Is.Empty);
        }

        [Test]
        public void ContentValidation_IsReadOnly_AndExplainsBrokenRecipeRows()
        {
            InventoryRecipeDefinition recipe = Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>());
            recipe.EditorSetData("recipe-id", "Broken Recipe", string.Empty, null, null, null, 1,
                new[] { new InventoryRecipeIngredient(null, 1) }, 2f, false);
            string before = EditorJsonUtility.ToJson(recipe);

            InventoryV3ValidationResult result = InventoryV3ContentValidationService.Validate(recipe);

            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(before));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ContentValidationService.InvalidDefinition));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ContentValidationService.NullListReference));
        }

        [Test]
        public void ContentValidation_DetectsActionPhaseCompatibility()
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            InventoryDurabilityAction action = Track(ScriptableObject.CreateInstance<InventoryDurabilityAction>());
            item.EditorSetData("plain-item", "Plain Item", string.Empty, null,
                InventoryItemCategory.General, InventoryItemRarity.Common, true, 20, 0f, true, true, string.Empty);
            item.EditorSetActions(new[] { action }, null, null, null, null);

            InventoryV3ValidationResult result = InventoryV3ContentValidationService.Validate(item);

            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ContentValidationService.IncompatibleAction));
        }

        [Test]
        public void ItemValidation_RequiresPresentationPrefabsOnlyForPrefabBasedSlots()
        {
            InventoryEquipmentSlotDefinition weaponSlot = Track(ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>());
            weaponSlot.EditorSetData("main-hand", "Main Hand", InventoryEquipmentSlot.MainHand,
                InventoryEquipmentPresentationMode.WeaponManager, string.Empty, false);
            InventoryItemDefinition weapon = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            weapon.EditorSetData("weapon", "Weapon", string.Empty, null,
                InventoryItemCategory.Weapon, InventoryItemRarity.Common, false, 1, 0f, false, true, string.Empty,
                slotDefinition: weaponSlot);

            InventoryV3ValidationResult weaponResult = InventoryV3ValidationService.ValidateItem(weapon);
            Assert.That(weaponResult.Issues.Select(issue => issue.Id),
                Does.Not.Contain(InventoryV3ValidationService.MissingEquipmentPrefab));

            InventoryEquipmentSlotDefinition armourSlot = Track(ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>());
            armourSlot.EditorSetData("chest", "Chest", InventoryEquipmentSlot.Chest,
                InventoryEquipmentPresentationMode.SkinnedMesh, string.Empty, true);
            InventoryItemDefinition armour = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            armour.EditorSetData("armour", "Armour", string.Empty, null,
                InventoryItemCategory.Armour, InventoryItemRarity.Common, false, 1, 0f, false, true, string.Empty,
                slotDefinition: armourSlot);

            InventoryV3ValidationResult armourResult = InventoryV3ValidationService.ValidateItem(armour);
            Assert.That(armourResult.Issues.Select(issue => issue.Id),
                Contains.Item(InventoryV3ValidationService.MissingEquipmentPrefab));
        }

        [Test]
        public void LootValidation_DetectsAnUnrollableWeightedTable()
        {
            InventoryLootTable table = Track(ScriptableObject.CreateInstance<InventoryLootTable>());
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            table.EditorSetContract("loot-id", InventoryLootStrategy.WeightedRolls);
            table.EditorSetData(new[] { new InventoryLootTableEntry(item, 0f, 1, 1) }, 1, 1, true);

            InventoryV3ValidationResult result = InventoryV3ContentValidationService.Validate(table);

            Assert.That(result.HasBlockingErrors, Is.True);
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ContentValidationService.InvalidDefinition));
        }

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            cleanup.Add(value);
            return value;
        }
    }
}
