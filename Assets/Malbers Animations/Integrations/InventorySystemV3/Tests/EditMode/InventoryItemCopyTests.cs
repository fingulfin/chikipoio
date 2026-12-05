using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Copying an item registers the copy where the original is: its item catalog and its own Malbers weapon.</summary>
    public sealed class InventoryItemCopyTests
    {
        private const string Parent = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode";
        private const string TempFolder = Parent + "/__CopyTmp";
        private InventoryItemDefinition blade;
        private InventoryItemCatalog itemCatalog;
        private MalbersSuperItemCatalog superCatalog;
        private SuperItem baseWeapon;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder(Parent, "__CopyTmp");
            blade = Weapon("Blade", "test.copy.blade");

            var weapon = new GameObject("Blade (SI)");
            weapon.AddComponent<SuperItem>();
            baseWeapon = PrefabUtility.SaveAsPrefabAsset(weapon, TempFolder + "/Blade (SI).prefab").GetComponent<SuperItem>();
            Object.DestroyImmediate(weapon);

            itemCatalog = ScriptableObject.CreateInstance<InventoryItemCatalog>();
            itemCatalog.EditorSetItems(new[] { blade });
            AssetDatabase.CreateAsset(itemCatalog, TempFolder + "/Items.asset");
            superCatalog = ScriptableObject.CreateInstance<MalbersSuperItemCatalog>();
            superCatalog.EditorSetEntries(new List<MalbersSuperItemCatalog.Entry>
            {
                new MalbersSuperItemCatalog.Entry { inventoryItemId = blade.ItemId, superItemPrefab = baseWeapon, twoHanded = true }
            });
            AssetDatabase.CreateAsset(superCatalog, TempFolder + "/SuperItems.asset");
            AssetDatabase.SaveAssets();
            InventoryV3ContentRegistrations.Invalidate();
        }

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
            InventoryV3ContentRegistrations.Invalidate();
        }

        /// <summary>
        /// Content made in a customer's scene is never listed in a catalog that ships with Inventory V3 (an update replaces
        /// those): the project gets its own copy, and the scene is pointed at it.
        /// </summary>
        [Test]
        public void ListingInAShippedCatalog_UsesTheProjectsOwnCopy()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(InventoryV3PackagePaths.Combine("Data/InventoryV3DemoCatalog.asset"));
            Assume.That(shipped, Is.Not.Null);
            int shippedCount = shipped.Items.Count;
            string previousFolder = InventoryV3HelperSettings.instance.ContentFolder;
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            try
            {
                InventoryV3HelperSettings.instance.ContentFolder = TempFolder;
                var chest = new GameObject("Chest").AddComponent<InventoryChest>();
                var serialized = new SerializedObject(chest);
                serialized.FindProperty("catalog").objectReferenceValue = shipped;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                InventoryItemDefinition mine = Weapon("Mine", "test.copy.mine");

                Assert.That(InventoryV3ContentAuthoring.TryAddToCatalog(mine, shipped, out string message), Is.True, message);

                var own = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(TempFolder + "/Catalogs/InventoryV3DemoCatalog (Project).asset");
                Assert.That(own, Is.Not.Null, "The project got its own copy of the demo catalog.");
                Assert.That(own.Items.Contains(mine), Is.True, "The copy lists the new item.");
                Assert.That(own.Items.Count, Is.EqualTo(shippedCount + 1), "The copy keeps every demo item.");
                Assert.That(shipped.Items.Contains(mine), Is.False, "The shipped catalog is never changed.");
                Assert.That(shipped.Items.Count, Is.EqualTo(shippedCount));
                Assert.That(new SerializedObject(chest).FindProperty("catalog").objectReferenceValue, Is.SameAs(own), "The scene uses the project's copy.");
            }
            finally
            {
                InventoryV3HelperSettings.instance.ContentFolder = previousFolder;
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            }
        }

        [Test]
        public void Duplicate_RegistersTheCopyWithItsOwnWeapon()
        {
            var copy = (InventoryItemDefinition)InventoryV3ContentAuthoring.CreateVariant(blade);
            AssertCleanCopy(copy);
        }

        [Test]
        public void UnityDuplicate_IsFlaggedAndTheFixMakesItAProperCopy()
        {
            string path = TempFolder + "/Blade Copy.asset";
            Assert.That(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(blade), path), Is.True);
            var copy = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            InventoryV3ValidationIssue duplicate = InventoryV3ContentValidationService.Validate(copy).Issues
                .FirstOrDefault(issue => issue.Id == InventoryV3ContentValidationService.DuplicateStableId);
            Assert.That(duplicate, Is.Not.Null, "Ctrl+D keeps the original's ID.");

            InventoryV3HelperFixes.For(duplicate).Apply();
            AssertCleanCopy(copy);
        }

        [Test]
        public void Validation_FlagsAnUnlinkedWeaponAndASharedPrefab()
        {
            InventoryItemDefinition loose = Weapon("Loose", "test.copy.loose");
            InventoryV3ContentRegistrations.Invalidate();
            Assert.That(Ids(loose), Does.Contain(InventoryV3ContentValidationService.MissingSuperItem));

            superCatalog.EditorSetEntries(superCatalog.Entries.Concat(new[]
            {
                new MalbersSuperItemCatalog.Entry { inventoryItemId = loose.ItemId, superItemPrefab = baseWeapon }
            }).ToList());
            InventoryV3ValidationIssue shared = InventoryV3ContentValidationService.Validate(loose).Issues
                .FirstOrDefault(issue => issue.Id == InventoryV3ContentValidationService.SharedSuperItemPrefab);
            Assert.That(shared, Is.Not.Null);
            Assert.That(Ids(blade), Does.Not.Contain(InventoryV3ContentValidationService.SharedSuperItemPrefab), "The first owner keeps its pickups.");

            InventoryV3HelperFixes.For(shared).Apply();
            Assert.That(Ids(loose), Does.Not.Contain(InventoryV3ContentValidationService.SharedSuperItemPrefab));
        }

        [Test]
        public void Duplicate_GemGetsItsOwnBagItemListedLikeTheOriginal()
        {
            InventoryItemDefinition ruby = Material("Ruby", "test.copy.ruby");
            itemCatalog.EditorSetItems(itemCatalog.Items.Concat(new[] { ruby }));
            var modifications = ScriptableObject.CreateInstance<InventoryModificationCatalog>();
            AssetDatabase.CreateAsset(modifications, TempFolder + "/Modifications.asset");
            InventorySocketableDefinition gem = Gem("Ruby Gem", ruby);
            InventoryV3ContentAuthoring.TryAddToCatalog(gem, modifications, out _);

            var copy = (InventorySocketableDefinition)InventoryV3ContentAuthoring.CreateVariant(gem);
            Assert.That(modifications.Socketables, Does.Contain(copy), "Listed like the original.");
            Assert.That(copy.Item, Is.Not.Null.And.Not.EqualTo(ruby), "Two gems on one bag item would be ambiguous.");
            Assert.That(copy.Item.ItemId, Is.Not.EqualTo(ruby.ItemId));
            Assert.That(itemCatalog.Items, Does.Contain(copy.Item), "Its bag item is listed where the original's is.");
            Assert.That(gem.Item, Is.EqualTo(ruby), "The original keeps its item.");
        }

        [Test]
        public void BlankGem_GetsANewStackableBagItem()
        {
            InventorySocketableDefinition gem = Gem("Moonstone", null);
            InventoryV3ContentRegistrations.GiveGemItem(gem, null, InventoryV3CatalogChoice.None, TempFolder);
            Assert.That(gem.Item, Is.Not.Null);
            Assert.That(gem.Item.DisplayName, Is.EqualTo("Moonstone"));
            Assert.That(gem.Item.Stackable, Is.True);
            Assert.That(gem.Item.ItemId, Is.Not.Empty);
            Assert.That(AssetDatabase.GetAssetPath(gem.Item), Does.StartWith(TempFolder));
        }

        [Test]
        public void OwnActions_CopiesTheExamplesActionsAndNestedSequences()
        {
            var heal = ScriptableObject.CreateInstance<InventoryModifyStatAction>();
            AssetDatabase.CreateAsset(heal, TempFolder + "/Heal.asset");
            var sequence = ScriptableObject.CreateInstance<InventoryActionSequence>();
            AssetDatabase.CreateAsset(sequence, TempFolder + "/Drink.asset");
            SetList(sequence, "actions", heal);
            InventoryItemDefinition potion = Material("Potion", "test.copy.potion");
            SetList(potion, InventoryItemDefinition.ActionFieldName(InventoryItemActionPhase.Use), sequence, heal);

            Assert.That(InventoryV3ContentRegistrations.OwnActions(potion, TempFolder + "/Actions"), Is.EqualTo(2), "The sequence and the heal, once each.");
            IReadOnlyList<InventoryItemAction> actions = potion.GetActions(InventoryItemActionPhase.Use);
            Assert.That(actions[0], Is.Not.EqualTo(sequence).And.InstanceOf<InventoryActionSequence>());
            Assert.That(actions[1], Is.Not.EqualTo(heal).And.InstanceOf<InventoryModifyStatAction>());
            var nested = new SerializedObject(actions[0]).FindProperty("actions").GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(nested, Is.EqualTo(actions[1]), "The sequence runs the copy, not the example's heal.");
            Assert.That(new SerializedObject(sequence).FindProperty("actions").GetArrayElementAtIndex(0).objectReferenceValue, Is.EqualTo(heal),
                "The example is untouched.");
        }

        private void AssertCleanCopy(InventoryItemDefinition copy)
        {
            Assert.That(copy.ItemId, Is.Not.EqualTo(blade.ItemId).And.Not.Empty);
            Assert.That(itemCatalog.Items, Does.Contain(copy), "Listed where the original is, so saves find it.");
            Assert.That(superCatalog.TryGetByItemId(copy.ItemId, out MalbersSuperItemCatalog.Entry entry), Is.True, "It equips a weapon.");
            Assert.That(entry.superItemPrefab, Is.Not.EqualTo(baseWeapon), "Its own prefab.");
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(entry.superItemPrefab.gameObject), Is.EqualTo(baseWeapon.gameObject),
                "A variant of the original's weapon.");
            Assert.That(entry.twoHanded, Is.True, "Equip settings carry over.");
            Assert.That(superCatalog.TryGetByItemId(blade.ItemId, out MalbersSuperItemCatalog.Entry original) && original.superItemPrefab == baseWeapon, Is.True);
            Assert.That(Ids(copy), Does.Not.Contain(InventoryV3ContentValidationService.SharedSuperItemPrefab)
                .And.Not.Contain(InventoryV3ContentValidationService.DuplicateStableId));
        }

        private static List<string> Ids(InventoryItemDefinition item)
        {
            InventoryV3ContentRegistrations.Invalidate();
            return InventoryV3ContentValidationService.Validate(item).Issues.Select(issue => issue.Id).ToList();
        }

        private static InventoryItemDefinition Material(string name, string id)
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, name, name, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 0.1f, false, true, string.Empty);
            AssetDatabase.CreateAsset(item, $"{TempFolder}/{name}.asset");
            return item;
        }

        private static InventorySocketableDefinition Gem(string name, InventoryItemDefinition item)
        {
            var gem = ScriptableObject.CreateInstance<InventorySocketableDefinition>();
            AssetDatabase.CreateAsset(gem, $"{TempFolder}/{name}.asset");
            var serialized = new SerializedObject(gem);
            serialized.FindProperty("socketableId").stringValue = "test.copy." + name.ToLowerInvariant().Replace(' ', '-');
            serialized.FindProperty("item").objectReferenceValue = item;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return gem;
        }

        private static void SetList(Object owner, string listName, params Object[] values)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty list = serialized.FindProperty(listName);
            list.ClearArray();
            for (int i = 0; i < values.Length; i++)
            {
                list.InsertArrayElementAtIndex(i);
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static InventoryItemDefinition Weapon(string name, string id)
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, name, name, null, InventoryItemCategory.Weapon, InventoryItemRarity.Common, false, 1, 1f, false, true,
                string.Empty, InventoryEquipmentSlot.MainHand, true, true, 0, 0, 100);
            AssetDatabase.CreateAsset(item, $"{TempFolder}/{name}.asset");
            return item;
        }
    }
}
