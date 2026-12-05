using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEngine;
using K = MalbersAnimations.InventorySystem.V3.InventoryStatusModifierKind;
using R = MalbersAnimations.InventorySystem.V3.InventoryStatusReapplyRule;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Status effect rules: reapplying, stacking, chance, resistance, combined changes, ticking, saving.</summary>
    public sealed class InventoryStatusEffectTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        private InventoryStatusEffectDefinition Effect(string name, R rule, float seconds, int stacks, params InventoryStatusModifier[] modifiers)
        {
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            effect.SetData("test." + name, name, name, InventoryStatusEffectCategory.Debuff, seconds, rule, stacks, modifiers, "Fire", new[] { "Heat" });
            created.Add(effect);
            return effect;
        }

        private InventoryStatusReceiver Receiver(out RecordingTarget target)
        {
            var go = new GameObject("Status Target");
            created.Add(go);
            target = go.AddComponent<RecordingTarget>();
            var receiver = go.AddComponent<InventoryStatusReceiver>();
            receiver.RefreshTargets();
            return receiver;
        }

        private sealed class RecordingTarget : MonoBehaviour, IInventoryStatusTarget
        {
            public InventoryStatusTotals Last = new InventoryStatusTotals();
            public readonly List<InventoryStatusTick> Ticks = new List<InventoryStatusTick>();
            public void ApplyTotals(InventoryStatusTotals totals) => Last = totals;
            public void ApplyTick(in InventoryStatusTick tick) => Ticks.Add(tick);
        }

        [Test]
        public void Refresh_RestartsTheTimerWithoutStacking()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition chill = Effect("Chill", R.Refresh, 3f, 1, new InventoryStatusModifier(K.MoveSpeed, -40f));
            Assert.That(receiver.Apply(chill), Is.EqualTo(InventoryStatusApplyResult.Applied));
            receiver.Tick(2f);
            Assert.That(receiver.TimeLeft(chill), Is.EqualTo(1f).Within(0.001f));
            Assert.That(receiver.Apply(chill), Is.EqualTo(InventoryStatusApplyResult.Refreshed));
            Assert.That(receiver.TimeLeft(chill), Is.EqualTo(3f).Within(0.001f));
            Assert.That(receiver.Stacks(chill), Is.EqualTo(1));
        }

        [Test]
        public void Stack_AddsUpToTheMaximumAndScalesItsChanges()
        {
            InventoryStatusReceiver receiver = Receiver(out RecordingTarget target);
            InventoryStatusEffectDefinition poison = Effect("Poison", R.Stack, 6f, 3, new InventoryStatusModifier(K.DamageOverTime, 3f));
            receiver.Apply(poison);
            Assert.That(receiver.Apply(poison), Is.EqualTo(InventoryStatusApplyResult.Stacked));
            receiver.Apply(poison);
            Assert.That(receiver.Apply(poison), Is.EqualTo(InventoryStatusApplyResult.Refreshed), "At the cap it only refreshes.");
            Assert.That(receiver.Stacks(poison), Is.EqualTo(3));
            receiver.Tick(1f);
            Assert.That(target.Ticks.Single().Amount, Is.EqualTo(9f).Within(0.001f), "3 damage a second × 3 stacks.");
        }

        [Test]
        public void IgnoreAndKeepLonger_FollowTheirRules()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition stun = Effect("Stun", R.Ignore, 1.2f, 1, new InventoryStatusModifier(K.Stun, 0f));
            receiver.Apply(stun);
            receiver.Tick(1f);
            Assert.That(receiver.Apply(stun), Is.EqualTo(InventoryStatusApplyResult.Ignored));
            Assert.That(receiver.TimeLeft(stun), Is.EqualTo(0.2f).Within(0.001f), "Ignore keeps the running timer.");

            InventoryStatusEffectDefinition ward = Effect("Ward", R.KeepLonger, 5f, 1, new InventoryStatusModifier(K.DamageTaken, -20f));
            receiver.Apply(new InventoryStatusEffectApplication(ward, 1f, 10f), null, 0f);
            Assert.That(receiver.Apply(new InventoryStatusEffectApplication(ward, 1f, 4f), null, 0f), Is.EqualTo(InventoryStatusApplyResult.Ignored));
            Assert.That(receiver.TimeLeft(ward), Is.EqualTo(10f).Within(0.001f));
            Assert.That(receiver.Apply(new InventoryStatusEffectApplication(ward, 1f, 12f), null, 0f), Is.EqualTo(InventoryStatusApplyResult.Refreshed));
            Assert.That(receiver.TimeLeft(ward), Is.EqualTo(12f).Within(0.001f));
        }

        [Test]
        public void Chance_ResistanceAndImmunity_DecideWhetherAndHowLongItLands()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition burn = Effect("Burn", R.Refresh, 4f, 1, new InventoryStatusModifier(K.DamageOverTime, 5f));
            Assert.That(receiver.Apply(new InventoryStatusEffectApplication(burn, 0.25f), null, 0.5f), Is.EqualTo(InventoryStatusApplyResult.Missed));
            Assert.That(receiver.Apply(new InventoryStatusEffectApplication(burn, 0.25f), null, 0.1f), Is.EqualTo(InventoryStatusApplyResult.Applied));
            receiver.Remove(burn);

            receiver.SetResistances(new[] { new InventoryStatusResistance(burn, 50f) });
            receiver.Apply(burn);
            Assert.That(receiver.TimeLeft(burn), Is.EqualTo(2f).Within(0.001f), "50% resistance halves the duration.");
            receiver.Remove(burn);

            receiver.SetResistances(new[] { new InventoryStatusResistance { tag = "Heat", percent = 100f } });
            Assert.That(receiver.Apply(burn), Is.EqualTo(InventoryStatusApplyResult.Immune), "A tag resistance of 100% is immunity.");
            Assert.That(receiver.ActiveEffects, Is.Empty);
        }

        [Test]
        public void Changes_CombineAndClearWhenEffectsEnd()
        {
            InventoryStatusReceiver receiver = Receiver(out RecordingTarget target);
            InventoryStatusEffectDefinition chill = Effect("Chill", R.Refresh, 2f, 1, new InventoryStatusModifier(K.MoveSpeed, -40f));
            InventoryStatusEffectDefinition slow = Effect("Slow", R.Refresh, 4f, 1, new InventoryStatusModifier(K.MoveSpeed, -90f));
            InventoryStatusEffectDefinition weak = Effect("Weak", R.Refresh, 4f, 1, new InventoryStatusModifier(K.DamageDealt, -25f),
                new InventoryStatusModifier(K.StatRegeneration, 20f, "Stamina"));
            receiver.Apply(chill);
            Assert.That(target.Last.MoveMultiplier, Is.EqualTo(0.6f).Within(0.001f));
            receiver.Apply(slow);
            Assert.That(target.Last.MoveMultiplier, Is.EqualTo(InventoryStatusTotals.MinimumMoveMultiplier).Within(0.001f), "0.6 × 0.1 is floored.");
            receiver.Apply(weak);
            Assert.That(target.Last.DamageDealtMultiplier, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(target.Last.RegenerationPercent["Stamina"], Is.EqualTo(20f).Within(0.001f));
            receiver.Tick(5f);
            Assert.That(receiver.ActiveEffects, Is.Empty);
            Assert.That(target.Last.MoveMultiplier, Is.EqualTo(1f));
            Assert.That(target.Last.DamageDealtMultiplier, Is.EqualTo(1f));
            Assert.That(target.Last.RegenerationPercent, Is.Empty);
        }

        [Test]
        public void DamageOverTime_IsSentOnceASecondAndAddsUpToTheWholeEffect()
        {
            InventoryStatusReceiver receiver = Receiver(out RecordingTarget target);
            InventoryStatusEffectDefinition burn = Effect("Burn", R.Refresh, 2.5f, 1, new InventoryStatusModifier(K.DamageOverTime, 4f));
            var events = new List<string>();
            receiver.Applied += _ => events.Add("applied");
            receiver.Expired += _ => events.Add("expired");
            receiver.Apply(burn);
            for (int i = 0; i < 30; i++) receiver.Tick(0.1f);
            Assert.That(target.Ticks.Count, Is.EqualTo(3), "Two whole seconds, then the last half second when it ends.");
            Assert.That(target.Ticks.Sum(tick => tick.Amount), Is.EqualTo(10f).Within(0.01f), "4 a second for 2.5 s.");
            Assert.That(target.Ticks.All(tick => tick.DamageType == "Fire" && !tick.IsHeal), Is.True);
            Assert.That(events, Is.EqualTo(new[] { "applied", "expired" }));
        }

        [Test]
        public void SaveAndRestore_KeepsTimeLeftAndStacks()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition poison = Effect("Poison", R.Stack, 6f, 3, new InventoryStatusModifier(K.DamageOverTime, 3f));
            var catalog = ScriptableObject.CreateInstance<InventoryStatusEffectCatalog>();
            created.Add(catalog);
            catalog.SetEffects(new[] { poison });
            receiver.Configure(true, catalog);
            receiver.Apply(poison);
            receiver.Apply(poison);
            receiver.Tick(2f);
            List<InventoryStatusEffectSaveData> saved = receiver.Capture();
            string json = JsonUtility.ToJson(new Wrapper { items = saved });

            receiver.Clear();
            receiver.Restore(JsonUtility.FromJson<Wrapper>(json).items);
            Assert.That(receiver.Stacks(poison), Is.EqualTo(2));
            Assert.That(receiver.TimeLeft(poison), Is.EqualTo(4f).Within(0.001f));
        }

        [System.Serializable]
        private sealed class Wrapper { public List<InventoryStatusEffectSaveData> items; }

        [Test]
        public void Presets_AreCompleteAndDescribeThemselves()
        {
            InventoryV3StatusEffectLibrary.EnsureLibrary();
            InventoryStatusEffectCatalog catalog = InventoryV3StatusEffectLibrary.Catalog;
            Assert.That(catalog.Effects.Count, Is.GreaterThanOrEqualTo(11));
            foreach (InventoryStatusEffectPreset preset in System.Enum.GetValues(typeof(InventoryStatusEffectPreset)))
            {
                InventoryStatusEffectDefinition effect = InventoryV3StatusEffectLibrary.Get(preset);
                Assert.That(effect, Is.Not.Null, preset.ToString());
                Assert.That(effect.Validate(), Is.Empty, preset + ": " + string.Join(" ", effect.Validate()));
                Assert.That(effect.EffectId, Is.EqualTo(InventoryStatusEffectPresets.Id(preset)));
                Assert.That(catalog.GetById(effect.EffectId), Is.EqualTo(effect));
                StringAssert.StartsWith(effect.DisplayName + ":", effect.Summary);
            }
            StringAssert.Contains("5 Fire damage a second for 4 s", InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Burning).Summary);
            StringAssert.Contains("Stacks up to 3", InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Poisoned).Summary);
            Assert.That(InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Stunned).DamageType, Is.EqualTo("Electric"));
        }

        [Test]
        public void ApplyAction_AndItems_DescribeTheirEffects()
        {
            InventoryStatusEffectDefinition fed = Effect("Well Fed", R.Refresh, 300f, 1, new InventoryStatusModifier(K.StatRegeneration, 20f, "Stamina"));
            var action = ScriptableObject.CreateInstance<InventoryApplyStatusEffectAction>();
            created.Add(action);
            action.SetEffects(new[] { new InventoryStatusEffectApplication(fed) });
            Assert.That(action.Description, Is.EqualTo("Applies Well Fed (100%)."));

            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(item);
            InventoryStatusEffectDefinition burn = Effect("Burning", R.Refresh, 4f, 1, new InventoryStatusModifier(K.DamageOverTime, 5f));
            item.SetStatusEffects(new[] { new InventoryStatusEffectApplication(burn, 0.5f) }, null, new[] { new InventoryStatusResistance(fed, 100f) });
            List<string> lines = item.StatusEffectLines.ToList();
            Assert.That(lines, Does.Contain("Hits apply Burning (50%)."));
            Assert.That(lines, Does.Contain("Immune to Well Fed."));
        }
    }
}
