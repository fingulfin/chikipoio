using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MalbersAnimations.InventorySystem.V3.Editor;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Coverage for the Item Actions creator: factory create/attach, catalog integrity, the Super Item
    /// stat action's safety, and the bridge resolution it relies on.</summary>
    public sealed class InventoryActionCreatorTests
    {
        private const string TempFolder = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode/__ActionsTmp";
        private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
        private readonly List<string> assetPaths = new List<string>();

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(TempFolder))
                AssetDatabase.CreateFolder("Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode", "__ActionsTmp");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string path in assetPaths) AssetDatabase.DeleteAsset(path);
            assetPaths.Clear();
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
            foreach (UnityEngine.Object value in objects) if (value != null) UnityEngine.Object.DestroyImmediate(value);
            objects.Clear();
        }

        [Test]
        public void Factory_CreatesEachActionType_WithTheRightConcreteType()
        {
            foreach (InventoryV3ActionKind kind in (InventoryV3ActionKind[])Enum.GetValues(typeof(InventoryV3ActionKind)))
            {
                InventoryItemAction action = TrackAsset(InventoryV3ActionFactory.Create(kind, TempFolder));
                Assert.That(action, Is.Not.Null, kind.ToString());
                Assert.That(action.GetType(), Is.EqualTo(InventoryV3ActionCatalog.Get(kind).ActionType), kind.ToString());
                Assert.That(AssetDatabase.GetAssetPath(action), Does.StartWith(TempFolder), kind.ToString());
            }
        }

        [Test]
        public void Factory_Attach_AppendsToPhaseAndIsIdempotent()
        {
            InventoryItemAction action = TrackAsset(InventoryV3ActionFactory.Create(InventoryV3ActionKind.ModifyPlayerStat, TempFolder));
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());

            Assert.That(InventoryV3ActionFactory.IsAttached(action, item, InventoryItemActionPhase.Equip), Is.False);
            InventoryV3ActionFactory.Attach(action, item, InventoryItemActionPhase.Equip);
            Assert.That(item.GetActions(InventoryItemActionPhase.Equip), Contains.Item(action));

            InventoryV3ActionFactory.Attach(action, item, InventoryItemActionPhase.Equip); // idempotent
            Assert.That(item.GetActions(InventoryItemActionPhase.Equip).Count(a => a == action), Is.EqualTo(1));
            Assert.That(item.GetActions(InventoryItemActionPhase.Use), Has.No.Member(action));
        }

        [Test]
        public void Catalog_EveryScenario_MapsToAnItemActionTypeWithFields()
        {
            foreach (InventoryV3ActionScenario scenario in InventoryV3ActionCatalog.All)
            {
                Assert.That(typeof(InventoryItemAction).IsAssignableFrom(scenario.ActionType), Is.True, scenario.Title);
                Assert.That(scenario.Fields.Length, Is.GreaterThan(0), scenario.Title);
            }
            // The two Malbers-dependent cards must be flagged so they can be hidden without Malbers.
            Assert.That(InventoryV3ActionCatalog.Get(InventoryV3ActionKind.SuperItemStat).RequiresMalbers, Is.True);
            Assert.That(InventoryV3ActionCatalog.Get(InventoryV3ActionKind.MalbersReaction).RequiresMalbers, Is.True);
            Assert.That(InventoryV3ActionCatalog.Get(InventoryV3ActionKind.ModifyPlayerStat).RequiresMalbers, Is.False);
        }

        [Test]
        public void Factory_StatIds_ReturnsProjectStatIdsWithoutThrowing()
        {
            IReadOnlyList<StatID> stats = InventoryV3ActionFactory.StatIds();
            Assert.That(stats, Is.Not.Null);
            Assert.That(stats.All(stat => stat != null), Is.True);
        }

        [Test]
        public void SuperItemStatAction_FailsCleanlyWithoutAnEquippedItem()
        {
            var action = Track(ScriptableObject.CreateInstance<MalbersSuperItemStatAction>());
            StatID stat = Track(ScriptableObject.CreateInstance<StatID>());
            action.EditorConfigure(stat, InventorySuperItemStatOp.Modify, 5f, InventorySuperItemTarget.ThisItem);
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            var actor = Track(new GameObject("Actor"));

            var context = new InventoryItemActionContext(item, null, null, -1, actor, null);
            bool can = action.CanExecute(context, out string reason);

            Assert.That(can, Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.DoesNotThrow(() => action.Execute(context)); // must be a graceful no-op, never a throw
            Assert.That(action.Description, Does.Contain(stat.name));
        }

        [Test]
        public void Bridge_TryGetSuperItem_ResolvesByInstanceThenItemId()
        {
            var owner = Track(new GameObject("Player"));
            MalbersSuperItemBridge bridge = owner.AddComponent<MalbersSuperItemBridge>();
            var superItemObject = Track(new GameObject("Sword"));
            MalbersAnimations.Items.SuperItem superItem = superItemObject.AddComponent<MalbersAnimations.Items.SuperItem>();

            SetDict(bridge, "instanceBySlot", "slot1", superItem);
            SetDict(bridge, "itemIdBySlot", "slot1", "sword");
            SetDict(bridge, "instanceIdBySlot", "slot1", "inst-1");

            Assert.That(bridge.TryGetSuperItem("inst-1", null, out MalbersAnimations.Items.SuperItem byInstance), Is.True);
            Assert.That(byInstance, Is.SameAs(superItem));
            Assert.That(bridge.TryGetSuperItem(null, "sword", out MalbersAnimations.Items.SuperItem byItem), Is.True);
            Assert.That(byItem, Is.SameAs(superItem));
            Assert.That(bridge.TryGetSuperItem("nope", "nope", out _), Is.False);
        }

        private static void SetDict(MalbersSuperItemBridge bridge, string field, string key, object value)
        {
            FieldInfo info = typeof(MalbersSuperItemBridge).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            var dictionary = info.GetValue(bridge) as IDictionary;
            dictionary[key] = value;
        }

        private T Track<T>(T value) where T : UnityEngine.Object { objects.Add(value); return value; }
        private InventoryItemAction TrackAsset(InventoryItemAction action)
        {
            if (action != null) assetPaths.Add(AssetDatabase.GetAssetPath(action));
            return action;
        }
    }
}
