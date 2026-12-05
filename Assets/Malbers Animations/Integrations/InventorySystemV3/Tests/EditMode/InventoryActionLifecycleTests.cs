using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class CountingTestAction : InventoryItemAction
    {
        public int Executed;
        public override void Execute(in InventoryItemActionContext context) => Executed++;
    }

    public sealed class ThrowingTestAction : InventoryItemAction
    {
        public override void Execute(in InventoryItemActionContext context) => throw new InvalidOperationException("action boom");
    }

    /// <summary>Item action chains: reasons for bag changes, broken actions and sequences that contain themselves.</summary>
    public sealed class InventoryActionLifecycleTests
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object value in created) if (value != null) UnityEngine.Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void ChangeReasons_NestAndTheInnermostWins()
        {
            Assert.That(InventoryChangeReasons.Current, Is.EqualTo(InventoryChangeReason.Other));
            using (InventoryChangeReasons.Begin(InventoryChangeReason.Purchase))
            {
                Assert.That(InventoryChangeReasons.Current, Is.EqualTo(InventoryChangeReason.Purchase));
                using (InventoryChangeReasons.Begin(InventoryChangeReason.Restore))
                    Assert.That(InventoryChangeReasons.Current, Is.EqualTo(InventoryChangeReason.Restore));
                Assert.That(InventoryChangeReasons.Current, Is.EqualTo(InventoryChangeReason.Purchase));
            }
            Assert.That(InventoryChangeReasons.Current, Is.EqualTo(InventoryChangeReason.Other));
        }

        [Test]
        public void Changes_FromLoadingAreNeverAcquisitions()
        {
            Assert.That(new InventoryItemChange(null, 2, null, InventoryChangeReason.Restore).IsAcquisition, Is.False);
            Assert.That(new InventoryItemChange(null, 2, null, InventoryChangeReason.Loot).IsAcquisition, Is.True);
            Assert.That(new InventoryItemChange(null, -2, null, InventoryChangeReason.Loot).IsAcquisition, Is.False);
        }

        [Test]
        public void EveryPhase_HasItsOwnActionList()
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            foreach (InventoryItemActionPhase phase in Enum.GetValues(typeof(InventoryItemActionPhase)))
            {
                CountingTestAction action = Track(ScriptableObject.CreateInstance<CountingTestAction>());
                item.EditorSetActions(phase, new InventoryItemAction[] { action });
                Assert.That(item.GetActions(phase), Is.EqualTo(new InventoryItemAction[] { action }), phase.ToString());
                Assert.That(new UnityEditor.SerializedObject(item).FindProperty(InventoryItemDefinition.ActionFieldName(phase)), Is.Not.Null, phase.ToString());
            }
        }

        [Test]
        public void ABrokenAction_StopsItsChainWithoutBreakingTheGame()
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            CountingTestAction before = Track(ScriptableObject.CreateInstance<CountingTestAction>());
            CountingTestAction after = Track(ScriptableObject.CreateInstance<CountingTestAction>());
            item.EditorSetActions(InventoryItemActionPhase.Equip, new InventoryItemAction[] { before, Track(ScriptableObject.CreateInstance<ThrowingTestAction>()), after });
            var host = Track(new GameObject("Runner"));
            InventoryActionRunner runner = host.AddComponent<InventoryActionRunner>();

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Equip action .* failed"));
            Assert.DoesNotThrow(() => runner.ExecutePreflighted(InventoryItemActionPhase.Equip, item, null, null, -1));
            Assert.That(before.Executed, Is.EqualTo(1));
            Assert.That(after.Executed, Is.Zero, "Actions after a broken one are skipped.");
        }

        [Test]
        public void ASequenceThatContainsItself_StopsInsteadOfOverflowing()
        {
            InventoryActionSequence a = Track(ScriptableObject.CreateInstance<InventoryActionSequence>());
            InventoryActionSequence b = Track(ScriptableObject.CreateInstance<InventoryActionSequence>());
            CountingTestAction counter = Track(ScriptableObject.CreateInstance<CountingTestAction>());
            a.EditorSetActions(new InventoryItemAction[] { counter, b });
            b.EditorSetActions(new InventoryItemAction[] { a });
            var context = new InventoryItemActionContext(Track(ScriptableObject.CreateInstance<InventoryItemDefinition>()), null, null, -1, null, null);

            Assert.That(a.CanExecute(context, out string reason), Is.False);
            StringAssert.Contains("contains itself", reason);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("was stopped"));
            Assert.DoesNotThrow(() => a.Execute(context));
            Assert.That(counter.Executed, Is.EqualTo(1));
        }

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            created.Add(value);
            return value;
        }
    }
}
