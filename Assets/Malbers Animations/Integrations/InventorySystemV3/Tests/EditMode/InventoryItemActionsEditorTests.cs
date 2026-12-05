using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The item actions plan's editor and core pieces: the Create cards, setup checks, a bigger bag and its save.</summary>
    public sealed class InventoryItemActionsEditorTests
    {
        private const string Parent = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode";
        private const string TempFolder = Parent + "/__ItemActionsTmp";
        private readonly List<Object> created = new List<Object>();

        private static readonly Type[] NewActions =
        {
            typeof(InventoryGiveItemsAction), typeof(InventoryTurnIntoAction), typeof(InventoryCurrencyAction), typeof(InventoryUpgradeItemAction),
            typeof(InventoryGrowBagAction), typeof(InventorySpawnPrefabAction), typeof(InventoryTeleportAction), typeof(InventoryRandomAction),
            typeof(MalbersAnimations.InventorySystem.V3.Integrations.MalbersEventItemAction)
        };

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null && !EditorUtility.IsPersistent(value)) Object.DestroyImmediate(value);
            created.Clear();
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        [Test]
        public void CreateCards_CoverEveryAction_InTheirGroups()
        {
            IReadOnlyList<InventoryV3ActionScenario> all = InventoryV3ActionCatalog.All;
            Assert.That(all.Select(value => value.Kind).Distinct().Count(), Is.EqualTo(all.Count), "One card per action.");
            foreach (InventoryV3ActionScenario scenario in all)
            {
                Assert.That(typeof(InventoryItemAction).IsAssignableFrom(scenario.ActionType), Is.True, scenario.Title);
                Assert.That(scenario.Tagline, Is.Not.Empty, scenario.Title);
                Assert.That(InventoryV3ActionCatalog.GroupOrder, Does.Contain(scenario.Group), scenario.Title);
            }
            foreach (Type type in NewActions)
                Assert.That(all.Any(value => value.ActionType == type), Is.True, type.Name + " has a card.");
            Assert.That(all.Any(value => value.ActionType == typeof(InventoryRemoveStatusEffectAction)), Is.True, "Cure status effect has its card.");
            Assert.That(all.Count(value => value.IsNew), Is.GreaterThanOrEqualTo(10));
            bool questForge = InventoryV3ActionCatalog.FindType("MalbersAnimations.QuestForge.QuestManager") != null;
            Assert.That(all.Any(value => value.Group == InventoryV3ActionGroup.Quests), Is.EqualTo(questForge), "The Quests group only with QuestForge.");
        }

        [Test]
        public void NewActions_DescribeThemselves_AndSayWhatsMissing()
        {
            foreach (Type type in NewActions)
            {
                var action = (InventoryItemAction)Track(ScriptableObject.CreateInstance(type));
                if (action is InventoryGrowBagAction bag) bag.EditorSet(0, 0f); // a new one starts at +10 slots
                Assert.That(action.Description, Is.Not.Empty, type.Name);
                Assert.That(action.SetupProblem, Is.Not.Null.And.Not.Empty, type.Name + " says what it still needs when empty.");
                Assert.That(InventoryV3ContentValidationService.Validate(action).Issues.Any(issue => issue.Id == InventoryV3ContentValidationService.ActionIncomplete),
                    Is.True, type.Name);
            }
            var pouch = Track(ScriptableObject.CreateInstance<InventoryCurrencyAction>());
            var gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("test.gold", "Gold", null, 0, 1f);
            pouch.EditorSet(gold, InventoryCurrencyAction.Operation.Give, 25);
            Assert.That(pouch.SetupProblem, Is.Null);
            Assert.That(pouch.Description, Is.EqualTo("Gives 25 Gold."));
        }

        [Test]
        public void TurnInto_OnAnItemThatIsntUsedUp_IsAnError_WithAFix()
        {
            if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder(Parent, "__ItemActionsTmp");
            var bottle = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            bottle.EditorSetData("test.bottle", "Bottle", string.Empty, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 0.1f, false, true, string.Empty);
            AssetDatabase.CreateAsset(bottle, TempFolder + "/Bottle.asset");
            var turn = ScriptableObject.CreateInstance<InventoryTurnIntoAction>();
            turn.EditorSet(bottle);
            AssetDatabase.CreateAsset(turn, TempFolder + "/Turn.asset");
            var potion = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            potion.EditorSetData("test.potion", "Potion", string.Empty, null, InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 20, 0.1f, true, true, string.Empty);
            potion.EditorSetActions(InventoryItemActionPhase.Use, new InventoryItemAction[] { turn });
            var serialized = new SerializedObject(potion);
            serialized.FindProperty("consumeOnUse").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(potion, TempFolder + "/Potion.asset");

            InventoryV3ValidationIssue issue = InventoryV3ContentValidationService.Validate(potion).Issues
                .FirstOrDefault(value => value.Id == InventoryV3ContentValidationService.TurnIntoNeedsConsume);
            Assert.That(issue, Is.Not.Null);
            InventoryV3HelperFixes.For(issue).Apply();
            Assert.That(potion.ConsumeOnUse, Is.True);
            Assert.That(InventoryV3ContentValidationService.Validate(potion).Issues.Any(value => value.Id == InventoryV3ContentValidationService.TurnIntoNeedsConsume), Is.False);
        }

        [Test]
        public void Grow_KeepsEveryItem_AndWorkingCopiesKeepTheSize()
        {
            InventoryItemDefinition ore = Item("test.ore", true);
            var bag = new InventoryContainer(4);
            bag.Add(ore, 3);
            Assert.That(bag.Grow(6), Is.EqualTo(10));
            Assert.That(bag.ExtraSlots, Is.EqualTo(6));
            Assert.That(bag.GetSlot(0).Definition, Is.EqualTo(ore));
            Assert.That(bag.Move(0, 9).Succeeded, Is.True, "The new slots hold items.");
            InventoryContainer copy = bag.CreateWorkingCopy();
            Assert.That(copy.Capacity, Is.EqualTo(10));
            Assert.That(copy.GetSlot(9).Definition, Is.EqualTo(ore), "A working copy of a grown bag keeps every slot.");
        }

        [Test]
        public void ReplaceAt_OnlyReplacesTheLastOne_AndRespectsLimits()
        {
            InventoryItemDefinition potion = Item("test.potion", true);
            InventoryItemDefinition bottle = Item("test.bottle", true);
            var bag = new InventoryContainer(4);
            bag.Add(potion, 2);
            Assert.That(bag.ReplaceAt(0, new InventoryItemState(bottle, 1, 0, 0, string.Empty, null)).Succeeded, Is.False, "Two potions: not the last one.");
            bag.RemoveAt(0, 1);
            Assert.That(bag.ReplaceAt(0, new InventoryItemState(bottle, 1, 0, 0, string.Empty, null)).Succeeded, Is.True);
            Assert.That(bag.GetSlot(0).Definition, Is.EqualTo(bottle));
            Assert.That(bag.GetTotalQuantity(potion.ItemId), Is.Zero);
        }

        [Test]
        public void ABiggerBag_IsSaved_AndOldSavesLoadWithNoBonus()
        {
            InventoryItemDefinition ore = Item("test.ore", true);
            var catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            catalog.EditorSetItems(new[] { ore });
            var bag = new InventoryContainer(new InventoryCapacityRules(4, null, 50f));
            bag.Grow(3);
            bag.CarryWeightBonus = 15f;
            bag.Add(ore, 2);
            bag.Move(0, 6);
            string json = JsonUtility.ToJson(InventorySaveService.CreateData(bag, "player"));

            var loaded = new InventoryContainer(new InventoryCapacityRules(4, null, 50f));
            Assert.That(InventorySaveService.TryApplyJson(json, loaded, catalog).Succeeded, Is.True);
            Assert.That(loaded.Capacity, Is.EqualTo(7));
            Assert.That(loaded.CarryWeightBonus, Is.EqualTo(15f));
            Assert.That(loaded.MaxCarryWeight, Is.EqualTo(65f));
            Assert.That(loaded.GetSlot(6).Definition, Is.EqualTo(ore));

            string old = "{\"schemaVersion\":4,\"containerId\":\"player\",\"capacity\":4,\"slots\":[{\"slotIndex\":1,\"itemId\":\"test.ore\",\"quantity\":2}]}";
            var older = new InventoryContainer(new InventoryCapacityRules(4, null, 50f));
            Assert.That(InventorySaveService.TryApplyJson(old, older, catalog).Succeeded, Is.True);
            Assert.That(older.Capacity, Is.EqualTo(4));
            Assert.That(older.CarryWeightBonus, Is.Zero);
        }

        private InventoryItemDefinition Item(string id, bool stackable)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, stackable, stackable ? 20 : 1, 0.5f, false, true, string.Empty);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
