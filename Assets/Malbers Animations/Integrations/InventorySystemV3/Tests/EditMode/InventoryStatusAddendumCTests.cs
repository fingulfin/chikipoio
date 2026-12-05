using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using K = MalbersAnimations.InventorySystem.V3.InventoryStatusModifierKind;
using R = MalbersAnimations.InventorySystem.V3.InventoryStatusReapplyRule;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Addendum C: shields and guards, healing and stat changes, burst damage, effects that end after hits, cures on apply,
    /// triggers (struck, hit, kill, low health, cheat death), bonus damage, reactions, and saves. No Malbers: a recording
    /// target stands in for the character and keeps its own health.
    /// </summary>
    public sealed class InventoryStatusAddendumCTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Clean()
        {
            InventoryStatusEffects.SetReactionCatalog(null);
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        private InventoryStatusEffectDefinition Effect(string name, R rule, float seconds, int stacks, string[] tags, params InventoryStatusModifier[] modifiers)
        {
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            effect.SetData("test." + name, name, name, InventoryStatusEffectCategory.Debuff, seconds, rule, stacks, modifiers, string.Empty, tags);
            created.Add(effect);
            return effect;
        }

        private InventoryStatusEffectDefinition Effect(string name, params InventoryStatusModifier[] modifiers) =>
            Effect(name, R.Refresh, 5f, 1, new string[0], modifiers);

        private InventoryStatusReceiver Receiver(out Body body, string name = "Body")
        {
            var go = new GameObject(name);
            created.Add(go);
            body = go.AddComponent<Body>();
            var receiver = go.AddComponent<InventoryStatusReceiver>();
            receiver.RefreshTargets();
            return receiver;
        }

        /// <summary>A target with its own health, so damage, healing and low-health triggers can be checked.</summary>
        private sealed class Body : MonoBehaviour, IInventoryStatusTarget, IInventoryStatusVitals
        {
            public float Health = 100f, MaxHealth = 100f, Stamina = 100f;
            public InventoryStatusTotals Last = new InventoryStatusTotals();
            public readonly List<InventoryStatusTick> Ticks = new List<InventoryStatusTick>();
            public void ApplyTotals(InventoryStatusTotals totals) => Last = totals;

            public void ApplyTick(in InventoryStatusTick tick)
            {
                Ticks.Add(tick);
                if (tick.StatId == "Stamina") { Stamina += tick.IsHeal ? tick.Amount : -tick.Amount; return; }
                Health = Mathf.Clamp(Health + (tick.IsHeal ? tick.Amount : -tick.Amount), 0f, MaxHealth);
            }

            public bool TryGetFraction(string statId, out float fraction)
            {
                fraction = Health / MaxHealth;
                return true;
            }

            public float Damage => Ticks.Where(tick => !tick.IsHeal).Sum(tick => tick.Amount);
        }

        // ─── Player-only kinds ──────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void PlayerOnly_IsAnExplicitList_AndTheNewKindsWorkOnEveryone()
        {
            foreach (K kind in new[] { K.ScreenOverlay, K.MuffleAudio, K.MovementInput, K.BlockItemUse, K.LockEquipped, K.DurabilityDrain,
                         K.CarryWeight, K.LootLuck, K.VendorBuyPrice, K.VendorSellPrice, K.CraftingBonus, K.LoseGrip })
                Assert.That(InventoryStatusModifier.IsPlayerOnly(kind), Is.True, kind.ToString());
            foreach (K kind in new[] { K.MoveSpeed, K.DamageOverTime, K.HealOverTime, K.DamageDealt, K.DamageTaken, K.StatRegeneration, K.Root, K.Stun,
                         K.Shield, K.HealingReceived, K.MaxStat, K.GrantResistance, K.Evasion, K.DamageToStat, K.Lifesteal, K.BurstDamage })
                Assert.That(InventoryStatusModifier.IsPlayerOnly(kind), Is.False, kind.ToString());
        }

        [Test]
        public void EveryNewPreset_Validates_AndDescribesItself()
        {
            foreach (InventoryStatusEffectPreset preset in new[]
                     {
                         InventoryStatusEffectPreset.Festering, InventoryStatusEffectPreset.Doomed, InventoryStatusEffectPreset.Exposed,
                         InventoryStatusEffectPreset.Hamstrung, InventoryStatusEffectPreset.Frail, InventoryStatusEffectPreset.Plague,
                         InventoryStatusEffectPreset.Soaked, InventoryStatusEffectPreset.Electrocuted, InventoryStatusEffectPreset.Nauseous,
                         InventoryStatusEffectPreset.Barrier, InventoryStatusEffectPreset.Ward, InventoryStatusEffectPreset.IronSkin,
                         InventoryStatusEffectPreset.Reborn, InventoryStatusEffectPreset.Vigour, InventoryStatusEffectPreset.Unstoppable,
                         InventoryStatusEffectPreset.Purified, InventoryStatusEffectPreset.Fireproof, InventoryStatusEffectPreset.Blessed,
                         InventoryStatusEffectPreset.Bloodlust, InventoryStatusEffectPreset.BattleTrance, InventoryStatusEffectPreset.LastStand,
                         InventoryStatusEffectPreset.Desperation, InventoryStatusEffectPreset.Evasive, InventoryStatusEffectPreset.IronWill,
                         InventoryStatusEffectPreset.Riposte, InventoryStatusEffectPreset.Vampirism
                     })
            {
                var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
                created.Add(effect);
                InventoryStatusEffectPresets.Apply(effect, preset);
                List<string> problems = effect.Validate().Where(problem => !problem.Contains("icon")).ToList();
                Assert.That(problems, Is.Empty, preset + ": " + string.Join(" ", problems));
                Assert.That(effect.Summary, Does.Not.Contain(effect.Modifiers[0].kind.ToString() + " "), preset + " describes its modifier in words.");
                Assert.That(effect.AffectsPlayerOnly, Is.EqualTo(preset == InventoryStatusEffectPreset.Nauseous), preset.ToString());
            }
        }

        [Test]
        public void ControlEffects_CarryTheControlTag()
        {
            foreach (InventoryStatusEffectPreset preset in new[] { InventoryStatusEffectPreset.Frozen, InventoryStatusEffectPreset.Stunned,
                         InventoryStatusEffectPreset.Petrified, InventoryStatusEffectPreset.Slowed, InventoryStatusEffectPreset.Dizzy,
                         InventoryStatusEffectPreset.Hamstrung, InventoryStatusEffectPreset.Electrocuted })
            {
                var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
                created.Add(effect);
                InventoryStatusEffectPresets.Apply(effect, preset);
                Assert.That(effect.HasTag("Control"), Is.True, preset.ToString());
            }
        }

        // ─── Shields and guards ─────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Shield_AbsorbsExactlyItsPoints_ThenBreaks()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition barrier = Effect("Barrier", new InventoryStatusModifier(K.Shield, 50f));
            receiver.Apply(barrier);
            Assert.That(receiver.Totals.ShieldPoints, Is.EqualTo(50f));
            Assert.That(receiver.Totals.HasGuard, Is.True);
            Assert.That(receiver.AbsorbDamage(30f, string.Empty, true, out _), Is.EqualTo(0f));
            Assert.That(receiver.Totals.ShieldPoints, Is.EqualTo(20f).Within(0.001f));
            Assert.That(receiver.AbsorbDamage(30f, string.Empty, true, out _), Is.EqualTo(10f).Within(0.001f), "20 absorbed, 10 gets through.");
            Assert.That(receiver.Has(barrier), Is.False, "An empty shield that can't refill breaks.");
            Assert.That(receiver.Totals.HasGuard, Is.False);
        }

        [Test]
        public void Ward_RefillsAfterItsRechargeTime_AndStaysWhenEmpty()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition ward = Effect("Ward", R.Refresh, 30f, 1, new string[0], new InventoryStatusModifier(K.Shield, 20f) { recharge = 8f });
            receiver.Apply(ward);
            receiver.AbsorbDamage(25f, string.Empty, false, out _);
            Assert.That(receiver.Has(ward), Is.True, "A refilling shield stays at 0.");
            Assert.That(receiver.Totals.ShieldPoints, Is.EqualTo(0f));
            receiver.Tick(4f);
            Assert.That(receiver.Totals.ShieldPoints, Is.EqualTo(0f));
            receiver.Tick(4.1f);
            Assert.That(receiver.Totals.ShieldPoints, Is.EqualTo(20f));
        }

        [Test]
        public void PhysicalShield_IgnoresElementalDamage()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            receiver.Apply(Effect("Iron Skin", InventoryStatusModifier.Tagged(K.Shield, 30f, "Physical")));
            Assert.That(receiver.AbsorbDamage(10f, "Fire", true, out _), Is.EqualTo(10f));
            Assert.That(receiver.AbsorbDamage(10f, string.Empty, true, out _), Is.EqualTo(0f));
        }

        [Test]
        public void Evasion_IgnoresTheHitOnALowRoll_AndNeverDamageOverTime()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            receiver.Apply(Effect("Evasive", new InventoryStatusModifier(K.Evasion, 15f)));
            Assert.That(receiver.AbsorbDamage(40f, string.Empty, true, out _, 0.1f), Is.EqualTo(0f));
            Assert.That(receiver.AbsorbDamage(40f, string.Empty, true, out _, 0.5f), Is.EqualTo(40f));
            Assert.That(receiver.AbsorbDamage(40f, string.Empty, false, out _, 0.1f), Is.EqualTo(40f), "Ticks can't be evaded.");
        }

        [Test]
        public void IronWill_TakesItsShareFromAnotherStat()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            receiver.Apply(Effect("Iron Will", new InventoryStatusModifier(K.DamageToStat, 30f, "Stamina")));
            Assert.That(receiver.AbsorbDamage(100f, string.Empty, true, out float other), Is.EqualTo(70f).Within(0.001f));
            Assert.That(other, Is.EqualTo(30f).Within(0.001f));
            Assert.That(receiver.Totals.DamageToStatId, Is.EqualTo("Stamina"));
        }

        [Test]
        public void HealingReceived_ScalesHealTicks()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            body.Health = 50f;
            receiver.Apply(Effect("Festering", new InventoryStatusModifier(K.HealingReceived, -50f)));
            receiver.Apply(Effect("Regen", new InventoryStatusModifier(K.HealOverTime, 4f)));
            receiver.Tick(1f);
            Assert.That(body.Ticks.Single(tick => tick.IsHeal).Amount, Is.EqualTo(2f).Within(0.001f));
            receiver.Heal(10f);
            Assert.That(body.Health, Is.EqualTo(57f).Within(0.001f));
        }

        [Test]
        public void GrantResistance_MakesEffectsWithTheTagImmune_WhileItLasts()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition frozen = Effect("Frozen", R.Ignore, 2f, 1, new[] { "Control" }, new InventoryStatusModifier(K.Root, 0f));
            InventoryStatusEffectDefinition unstoppable = Effect("Unstoppable", R.Refresh, 5f, 1, new string[0],
                InventoryStatusModifier.Tagged(K.GrantResistance, 100f, "Control"));
            unstoppable.SetExtras(cures: new[] { "Control" });
            receiver.Apply(frozen);
            receiver.Apply(unstoppable);
            Assert.That(receiver.Has(frozen), Is.False, "Cured when Unstoppable landed.");
            Assert.That(receiver.Apply(frozen), Is.EqualTo(InventoryStatusApplyResult.Immune));
            receiver.Tick(5.1f);
            Assert.That(receiver.Apply(frozen), Is.EqualTo(InventoryStatusApplyResult.Applied));
        }

        // ─── Burst damage and hits ──────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Doom_DealsItsBurstWhenItRunsOut_ButNotWhenCured()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition doom = Effect("Doomed", R.Ignore, 5f, 1, new[] { "Curse" },
                new InventoryStatusModifier(K.BurstDamage, 40f) { timing = InventoryStatusBurstTiming.WhenItRunsOut });
            receiver.Apply(doom);
            receiver.Tick(4f);
            Assert.That(body.Damage, Is.EqualTo(0f));
            receiver.Tick(1.1f);
            Assert.That(body.Damage, Is.EqualTo(40f));
            receiver.Apply(doom);
            receiver.RemoveMatching(null, "Curse");
            receiver.Tick(6f);
            Assert.That(body.Damage, Is.EqualTo(40f), "Cured in time: no second burst.");
        }

        [Test]
        public void BurstWhenApplied_LandsImmediately()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            receiver.Apply(Effect("Zap", new InventoryStatusModifier(K.BurstDamage, 15f)));
            Assert.That(body.Damage, Is.EqualTo(15f));
        }

        [Test]
        public void Exposed_EndsAfterTheNextHitTaken_AndRiposteAfterTheNextHitDealt()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition exposed = Effect("Exposed", new InventoryStatusModifier(K.DamageTaken, 75f));
            exposed.SetExtras(InventoryStatusEndsAfter.HitsTaken, 1);
            InventoryStatusEffectDefinition riposte = Effect("Riposte", new InventoryStatusModifier(K.DamageDealt, 50f));
            riposte.SetExtras(InventoryStatusEndsAfter.HitsDealt, 1);
            receiver.Apply(exposed);
            receiver.Apply(riposte);
            Assert.That(receiver.Totals.DamageTakenMultiplier, Is.EqualTo(1.75f).Within(0.001f));
            receiver.NotifyStruck(null);
            Assert.That(receiver.Has(exposed), Is.False);
            Assert.That(receiver.Has(riposte), Is.True);
            receiver.NotifyHitDealt(new InventoryHitReport());
            Assert.That(receiver.Has(riposte), Is.False);
        }

        // ─── Triggers ───────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Thorns_BleedTheAttacker_OncePerCooldownPerAttacker_AndNotOnTicks()
        {
            InventoryStatusReceiver wearer = Receiver(out _, "Wearer");
            InventoryStatusReceiver attacker = Receiver(out _, "Attacker");
            InventoryStatusEffectDefinition bleed = Effect("Bleeding", R.Stack, 5f, 5, new string[0], new InventoryStatusModifier(K.DamageOverTime, 2f));
            wearer.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.IAmStruck, InventoryStatusTriggerTarget.TheOther, 1f, 10f,
                new InventoryStatusEffectApplication(bleed)) });
            wearer.NotifyStruck(attacker.gameObject);
            Assert.That(attacker.Has(bleed), Is.True);
            wearer.NotifyStruck(attacker.gameObject);
            Assert.That(attacker.Stacks(bleed), Is.EqualTo(1), "The per-attacker cooldown holds.");
            InventoryStatusEffectDefinition burn = Effect("Burn", new InventoryStatusModifier(K.DamageOverTime, 5f));
            attacker.RemoveMatching(bleed, null);
            wearer.Apply(burn);
            wearer.Tick(1f);
            Assert.That(attacker.Has(bleed), Is.False, "Damage over time is not a hit.");
        }

        [Test]
        public void Bloodlust_StacksOnEachHit_AndSoulHarvestFiresOnAKill()
        {
            InventoryStatusReceiver player = Receiver(out _, "Hitter");
            InventoryStatusReceiver victim = Receiver(out _, "Victim");
            InventoryStatusEffectDefinition lust = Effect("Bloodlust", R.Stack, 4f, 5, new string[0], new InventoryStatusModifier(K.DamageDealt, 5f));
            InventoryStatusEffectDefinition regen = Effect("Regen", new InventoryStatusModifier(K.HealOverTime, 4f));
            player.SetTriggers(new[]
            {
                new InventoryStatusTrigger(InventoryStatusTriggerWhen.IHitSomething, InventoryStatusTriggerTarget.Me, 1f, 0f, new InventoryStatusEffectApplication(lust)),
                new InventoryStatusTrigger(InventoryStatusTriggerWhen.IKillSomething, InventoryStatusTriggerTarget.Me, 1f, 0f, new InventoryStatusEffectApplication(regen))
            });
            for (int i = 0; i < 3; i++)
                InventoryStatusEffects.ReportHit(new InventoryHitReport { Attacker = player.gameObject, Target = victim.gameObject, Damage = 10f });
            Assert.That(player.Stacks(lust), Is.EqualTo(3));
            Assert.That(victim.LastAttacker, Is.EqualTo(player.gameObject));
            victim.NotifyDied();
            Assert.That(player.Has(regen), Is.True);
        }

        [Test]
        public void LastStand_FiresBelowItsLine_OnceUntilHealthRecovers()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition stand = Effect("Last Stand", new InventoryStatusModifier(K.DamageTaken, -40f));
            receiver.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.MyHealthFallsBelow, InventoryStatusTriggerTarget.Me, 1f, 0f,
                new InventoryStatusEffectApplication(stand)) { healthPercent = 20f } });
            body.Health = 50f;
            receiver.NotifyDamaged();
            Assert.That(receiver.Has(stand), Is.False);
            body.Health = 15f;
            receiver.NotifyDamaged();
            Assert.That(receiver.Has(stand), Is.True);
            receiver.RemoveMatching(stand, null);
            receiver.NotifyDamaged();
            Assert.That(receiver.Has(stand), Is.False, "It fired once; still below the line, it does not fire again.");
            body.Health = 60f;
            receiver.NotifyHealed();
            body.Health = 10f;
            receiver.NotifyDamaged();
            Assert.That(receiver.Has(stand), Is.True, "Back above the line re-armed it.");
        }

        [Test]
        public void Desperation_LastsOnlyWhileHealthIsBelowTheLine()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition desperation = Effect("Desperation", R.Refresh, 0f, 1, new string[0], new InventoryStatusModifier(K.DamageDealt, 25f));
            receiver.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.MyHealthFallsBelow, InventoryStatusTriggerTarget.Me, 1f, 0f,
                new InventoryStatusEffectApplication(desperation)) { healthPercent = 30f } });
            body.Health = 20f;
            receiver.NotifyDamaged();
            Assert.That(receiver.Has(desperation), Is.True);
            body.Health = 80f;
            receiver.NotifyHealed();
            Assert.That(receiver.Has(desperation), Is.False);
        }

        [Test]
        public void Phoenix_SavesOncePerCooldown_AndTheCooldownSurvivesASave()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition reborn = Effect("Reborn", new InventoryStatusModifier(K.Shield, 40f));
            receiver.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.AHitWouldKillMe, InventoryStatusTriggerTarget.Me, 1f, 300f,
                new InventoryStatusEffectApplication(reborn)) });
            receiver.Tick(0.01f);
            Assert.That(receiver.Compute().CanCheatDeath, Is.True);
            Assert.That(receiver.TryCheatDeath(), Is.True);
            Assert.That(receiver.Has(reborn), Is.True);
            Assert.That(receiver.TryCheatDeath(), Is.False, "Cooling down.");
            List<InventoryStatusEffectSaveData> saved = receiver.Capture();
            Assert.That(saved.Any(value => value.cooldown), Is.True);

            InventoryStatusReceiver reloaded = Receiver(out _, "Reloaded");
            reloaded.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.AHitWouldKillMe, InventoryStatusTriggerTarget.Me, 1f, 300f,
                new InventoryStatusEffectApplication(reborn)) });
            reloaded.Restore(saved);
            Assert.That(reloaded.TryCheatDeath(), Is.False, "A reload does not re-arm it.");
        }

        [Test]
        public void Saves_KeepShieldPointsAndHitsLeft()
        {
            var catalog = ScriptableObject.CreateInstance<InventoryStatusEffectCatalog>();
            created.Add(catalog);
            InventoryStatusEffectDefinition barrier = Effect("Barrier", new InventoryStatusModifier(K.Shield, 50f));
            catalog.SetEffects(new[] { barrier });
            InventoryStatusReceiver receiver = Receiver(out _);
            receiver.Configure(false, catalog);
            receiver.Apply(barrier);
            receiver.AbsorbDamage(20f, string.Empty, true, out _);
            List<InventoryStatusEffectSaveData> saved = receiver.Capture();
            InventoryStatusReceiver reloaded = Receiver(out _, "Reloaded");
            reloaded.Configure(false, catalog);
            reloaded.Restore(saved);
            Assert.That(reloaded.Totals.ShieldPoints, Is.EqualTo(30f).Within(0.001f));
        }

        [Test]
        public void BonusDamage_LandsOnlyAgainstTargetsThatQualify()
        {
            InventoryStatusReceiver attacker = Receiver(out _, "Attacker");
            InventoryStatusReceiver target = Receiver(out Body body, "Target");
            var enchantment = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            created.Add(enchantment);
            enchantment.EditorSetTriggers(null, new[] { new InventoryBonusDamage(InventoryBonusDamageCondition.TargetHealthBelow, 50f, 25f) });
            InventoryStatusEffects.ReportHit(new InventoryHitReport { Attacker = attacker.gameObject, Target = target.gameObject, Enchantment = enchantment, Damage = 20f });
            Assert.That(body.Damage, Is.EqualTo(0f), "Full health: no bonus.");
            body.Health = 20f;
            InventoryStatusEffects.ReportHit(new InventoryHitReport { Attacker = attacker.gameObject, Target = target.gameObject, Enchantment = enchantment, Damage = 20f });
            Assert.That(body.Damage, Is.EqualTo(10f).Within(0.001f), "+50% of 20.");
        }

        [Test]
        public void Lifesteal_HealsAShareOfEachHitDealt()
        {
            InventoryStatusReceiver attacker = Receiver(out Body body, "Attacker");
            InventoryStatusReceiver target = Receiver(out _, "Target");
            body.Health = 50f;
            attacker.Apply(Effect("Vampirism", new InventoryStatusModifier(K.Lifesteal, 10f)));
            InventoryStatusEffects.ReportHit(new InventoryHitReport { Attacker = attacker.gameObject, Target = target.gameObject, Damage = 40f });
            Assert.That(body.Health, Is.EqualTo(54f).Within(0.001f));
        }

        // ─── Reactions ──────────────────────────────────────────────────────────────────────────────────────────

        private InventoryStatusReaction Reaction(string name, InventoryStatusEffectDefinition has, string hasTag, string receivesTag, bool either,
            bool remove, bool block, InventoryStatusEffectDefinition apply = null, float damage = 0f,
            InventoryStatusReactionTrigger trigger = InventoryStatusReactionTrigger.ReceivesEffect)
        {
            var reaction = ScriptableObject.CreateInstance<InventoryStatusReaction>();
            created.Add(reaction);
            reaction.SetData("test.reaction." + name, name, name, Color.white, has, hasTag, trigger, null, receivesTag, either, remove, block,
                apply != null ? new[] { new InventoryStatusEffectApplication(apply) } : null, damage, string.Empty, name + "!", 1f);
            return reaction;
        }

        private void UseReactions(params InventoryStatusReaction[] reactions)
        {
            var catalog = ScriptableObject.CreateInstance<InventoryStatusEffectCatalog>();
            created.Add(catalog);
            catalog.SetReactions(reactions);
            InventoryStatusEffects.SetReactionCatalog(catalog);
        }

        [Test]
        public void Electrocuted_RemovesSoaked_BlocksTheShock_AndApplies()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition soaked = Effect("Soaked", R.Refresh, 8f, 1, new[] { "Wet" }, new InventoryStatusModifier(K.MoveSpeed, -10f));
            InventoryStatusEffectDefinition shocked = Effect("Shocked", R.Stack, 3f, 3, new[] { "Shock" }, new InventoryStatusModifier(K.DamageOverTime, 2f));
            InventoryStatusEffectDefinition electrocuted = Effect("Electrocuted", R.Ignore, 1.5f, 1, new[] { "Shock" },
                new InventoryStatusModifier(K.Stun, 0f), new InventoryStatusModifier(K.BurstDamage, 15f));
            UseReactions(Reaction("Electrocuted", soaked, null, "Shock", false, true, true, electrocuted));
            InventoryStatusReaction happened = null;
            receiver.Reacted += value => happened = value;
            receiver.Apply(soaked);
            Assert.That(receiver.Apply(shocked), Is.EqualTo(InventoryStatusApplyResult.Reacted));
            Assert.That(happened, Is.Not.Null);
            Assert.That(receiver.Has(soaked), Is.False);
            Assert.That(receiver.Has(shocked), Is.False, "Blocked.");
            Assert.That(receiver.Has(electrocuted), Is.True, "Electrocuted has the Shock tag but never sets off another reaction.");
            Assert.That(body.Damage, Is.EqualTo(15f));
        }

        [Test]
        public void Reactions_FirstMatchWins_AndTheCooldownHolds()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition wet = Effect("Wet", R.Refresh, 8f, 1, new[] { "Wet" }, new InventoryStatusModifier(K.MoveSpeed, -10f));
            InventoryStatusEffectDefinition fire = Effect("Fire", R.Refresh, 4f, 1, new[] { "Fire" }, new InventoryStatusModifier(K.DamageOverTime, 5f));
            InventoryStatusReaction first = Reaction("First", null, "Wet", "Fire", false, false, true, null, 5f);
            InventoryStatusReaction second = Reaction("Second", null, "Wet", "Fire", false, false, true, null, 50f);
            UseReactions(first, second);
            receiver.Apply(wet);
            Assert.That(receiver.Apply(fire), Is.EqualTo(InventoryStatusApplyResult.Reacted));
            Assert.That(body.Damage, Is.EqualTo(5f), "Only the first reaction happened.");
        }

        [Test]
        public void Reactions_RespectTheirCooldownPerTarget()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition wet = Effect("Wet", R.Refresh, 8f, 1, new[] { "Wet" }, new InventoryStatusModifier(K.MoveSpeed, -10f));
            InventoryStatusEffectDefinition fire = Effect("Fire", R.Refresh, 4f, 1, new[] { "Fire" }, new InventoryStatusModifier(K.DamageOverTime, 5f));
            UseReactions(Reaction("Doused", null, "Wet", "Fire", false, false, true, null, 5f));
            receiver.Apply(wet);
            Assert.That(receiver.Apply(fire), Is.EqualTo(InventoryStatusApplyResult.Reacted));
            Assert.That(receiver.Apply(fire), Is.EqualTo(InventoryStatusApplyResult.Applied), "Within the cooldown, no reaction: the fire lands.");
            Assert.That(body.Damage, Is.EqualTo(5f));
        }

        [Test]
        public void Thawed_WorksInEitherOrder()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition chill = Effect("Chilled", R.Refresh, 3f, 1, new[] { "Cold" }, new InventoryStatusModifier(K.MoveSpeed, -40f));
            InventoryStatusEffectDefinition burn = Effect("Burning", R.Refresh, 4f, 1, new[] { "Fire" }, new InventoryStatusModifier(K.DamageOverTime, 5f));
            UseReactions(Reaction("Thawed", null, "Cold", "Fire", true, true, true));
            receiver.Apply(burn);
            Assert.That(receiver.Apply(chill), Is.EqualTo(InventoryStatusApplyResult.Reacted));
            Assert.That(receiver.Has(burn), Is.False);
            Assert.That(receiver.Has(chill), Is.False);
        }

        [Test]
        public void Shatter_HappensOnARealHit_NotOnTicks()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition frozen = Effect("Frozen", R.Ignore, 2f, 1, new[] { "Cold" }, new InventoryStatusModifier(K.Root, 0f));
            UseReactions(Reaction("Shatter", frozen, null, null, false, true, false, null, 25f, InventoryStatusReactionTrigger.WeaponHit));
            receiver.Apply(frozen);
            receiver.Tick(0.5f);
            Assert.That(receiver.Has(frozen), Is.True);
            receiver.NotifyStruck(null);
            Assert.That(receiver.Has(frozen), Is.False);
            Assert.That(body.Damage, Is.EqualTo(25f));
        }

        [Test]
        public void ReactionValidation_SpotsALoop()
        {
            InventoryStatusEffectDefinition wet = Effect("Wet", R.Refresh, 8f, 1, new[] { "Wet" }, new InventoryStatusModifier(K.MoveSpeed, -10f));
            InventoryStatusReaction loop = Reaction("Loop", null, "Wet", "Shock", false, true, true, wet);
            Assert.That(loop.Validate().Any(problem => problem.Contains("matches what it needs")), Is.True);
        }

        [Test]
        public void FlashFreeze_FreezesASoakedTarget_AndTheChillStillLands()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition soaked = Effect("Soaked", R.Refresh, 8f, 1, new[] { "Wet" }, new InventoryStatusModifier(K.MoveSpeed, -10f));
            InventoryStatusEffectDefinition chilled = Effect("Chilled", R.Refresh, 3f, 1, new[] { "Cold" }, new InventoryStatusModifier(K.MoveSpeed, -40f));
            InventoryStatusEffectDefinition frozen = Effect("Frozen", R.Ignore, 2f, 1, new[] { "Cold", "Control" }, new InventoryStatusModifier(K.Root, 0f));
            InventoryStatusReaction freeze = Reaction("Flash Freeze", soaked, null, "Cold", false, true, false, frozen);
            Assert.That(freeze.Validate(), Is.Empty, "Applying a Cold effect from a Cold trigger is not a loop.");
            UseReactions(freeze);
            receiver.Apply(soaked);
            Assert.That(receiver.Apply(chilled), Is.EqualTo(InventoryStatusApplyResult.Applied));
            Assert.That(receiver.Has(soaked), Is.False);
            Assert.That(receiver.Has(frozen), Is.True);
            Assert.That(receiver.Has(chilled), Is.True);
        }

        [Test]
        public void DoomIgnited_DealsTheBlowNow_AndNotAgainWhenTheTimerWouldHaveEnded()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition doom = Effect("Doomed", R.Ignore, 5f, 1, new[] { "Curse" },
                new InventoryStatusModifier(K.BurstDamage, 40f) { timing = InventoryStatusBurstTiming.WhenItRunsOut });
            InventoryStatusEffectDefinition fire = Effect("Burning", R.Refresh, 4f, 1, new[] { "Fire" }, new InventoryStatusModifier(K.DamageOverTime, 5f));
            UseReactions(Reaction("Doom Ignited", doom, null, "Fire", false, true, false, null, 40f));
            receiver.Apply(doom);
            receiver.Apply(fire);
            Assert.That(body.Damage, Is.EqualTo(40f), "The blow lands at once.");
            Assert.That(receiver.Has(doom), Is.False);
            receiver.Tick(5.5f);
            Assert.That(body.Ticks.Count(tick => !tick.IsHeal && tick.Amount >= 40f), Is.EqualTo(1), "Removed, not run out: no second blow.");
        }

        [Test]
        public void Grounded_AShieldStopsTheShock_AndSepticWoundWorksInEitherOrder()
        {
            InventoryStatusReceiver receiver = Receiver(out Body body);
            InventoryStatusEffectDefinition barrier = Effect("Barrier", R.Refresh, 10f, 1, new[] { "Shield" }, new InventoryStatusModifier(K.Shield, 50f));
            InventoryStatusEffectDefinition shocked = Effect("Shocked", R.Stack, 3f, 3, new[] { "Shock" }, new InventoryStatusModifier(K.DamageOverTime, 2f));
            InventoryStatusEffectDefinition bleed = Effect("Bleeding", R.Stack, 5f, 5, new[] { "Bleed" }, new InventoryStatusModifier(K.DamageOverTime, 2f));
            InventoryStatusEffectDefinition poison = Effect("Poisoned", R.Stack, 6f, 3, new[] { "Poison" }, new InventoryStatusModifier(K.DamageOverTime, 3f));
            InventoryStatusEffectDefinition festering = Effect("Festering", new InventoryStatusModifier(K.HealingReceived, -50f));
            UseReactions(Reaction("Grounded", null, "Shield", "Shock", false, false, true),
                Reaction("Septic Wound", null, "Bleed", "Poison", true, false, false, festering, 10f));
            receiver.Apply(barrier);
            Assert.That(receiver.Apply(shocked), Is.EqualTo(InventoryStatusApplyResult.Reacted));
            Assert.That(receiver.Has(shocked), Is.False);
            Assert.That(receiver.Has(barrier), Is.True, "The shield stays.");

            receiver.Apply(poison);
            receiver.Apply(bleed);
            Assert.That(receiver.Has(festering), Is.True, "Poison first, then the wound: it still festers.");
            Assert.That(receiver.Has(poison) && receiver.Has(bleed), Is.True, "Both stay.");
        }

        // ─── Multishot ───

        [Test]
        public void Multishot_RoundsUpToAnOddCount_GoesOnlyOnRangedWeapons_AndSaysWhatItDoes()
        {
            Assert.That(InventoryEnchantmentDefinition.Multishot(1), Is.EqualTo(1));
            Assert.That(InventoryEnchantmentDefinition.Multishot(2), Is.EqualTo(3));
            Assert.That(InventoryEnchantmentDefinition.Multishot(3), Is.EqualTo(3));
            Assert.That(InventoryEnchantmentDefinition.Multishot(4), Is.EqualTo(5));

            var multishot = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            created.Add(multishot);
            multishot.EditorSetMultishot(3, 60f, 8f);
            Assert.That(multishot.IsMultishot, Is.True);
            Assert.That(multishot.ExtraProjectileDamage, Is.EqualTo(0.6f).Within(0.0001f));
            Assert.That(multishot.EffectSummary, Does.Contain("fires 3 projectiles a shot for one ammo"));
            Assert.That(multishot.EffectSummary, Does.Contain("60% damage"));

            InventoryItemDefinition sword = Weapon("Sword", false);
            InventoryItemDefinition bow = Weapon("Bow", true);
            Assert.That(multishot.Accepts(sword), Is.False, "A sword fires nothing.");
            Assert.That(multishot.Accepts(bow), Is.True);
            multishot.EditorSetMultishot(1);
            Assert.That(multishot.Accepts(sword), Is.True, "Without Multishot it goes on any weapon again.");
        }

        private InventoryItemDefinition Weapon(string name, bool ranged)
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(item);
            var so = new UnityEditor.SerializedObject(item);
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("canEnchant").boolValue = true;
            so.FindProperty("stackable").boolValue = false;
            so.FindProperty("category").enumValueIndex = (int)InventoryItemCategory.Weapon;
            if (ranged)
            {
                var ammo = ScriptableObject.CreateInstance<InventoryAmmoType>();
                created.Add(ammo);
                so.FindProperty("firesAmmo").objectReferenceValue = ammo;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // ─── Items ──────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Nauseous_BlocksFoodOnly()
        {
            InventoryStatusReceiver receiver = Receiver(out _);
            InventoryStatusEffectDefinition fed = Effect("Well Fed", R.Refresh, 60f, 1, new[] { "Food" }, new InventoryStatusModifier(K.StatRegeneration, 20f, "Stamina"));
            InventoryStatusEffectDefinition regen = Effect("Regeneration", R.Refresh, 8f, 1, new[] { "Healing" }, new InventoryStatusModifier(K.HealOverTime, 4f));
            InventoryItemDefinition stew = ItemApplying("Stew", fed);
            InventoryItemDefinition potion = ItemApplying("Potion", regen);
            receiver.Apply(Effect("Nauseous", R.Refresh, 10f, 1, new[] { "Disease" }, InventoryStatusModifier.Tagged(K.BlockItemUse, 0f, "Food")));
            Assert.That(receiver.Totals.ItemUseBlocked, Is.False, "Not every item.");
            Assert.That(receiver.IsItemUseBlocked(stew, out InventoryStatusEffectDefinition cause), Is.True);
            Assert.That(cause.DisplayName, Is.EqualTo("Nauseous"));
            Assert.That(receiver.IsItemUseBlocked(potion, out _), Is.False);
        }

        private InventoryItemDefinition ItemApplying(string name, InventoryStatusEffectDefinition effect)
        {
            var action = ScriptableObject.CreateInstance<InventoryApplyStatusEffectAction>();
            action.SetEffects(new[] { new InventoryStatusEffectApplication(effect) });
            created.Add(action);
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(item);
            var so = new UnityEditor.SerializedObject(item);
            UnityEditor.SerializedProperty actions = so.FindProperty("useActions");
            actions.InsertArrayElementAtIndex(0);
            actions.GetArrayElementAtIndex(0).objectReferenceValue = action;
            so.FindProperty("displayName").stringValue = name;
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }
    }
}
