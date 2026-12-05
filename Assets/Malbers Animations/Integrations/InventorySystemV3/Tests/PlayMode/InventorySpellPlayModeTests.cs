using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Spell enchantments on cubes (SPELL_ENCHANTMENTS_PLAN section 8): each Kind moves and hits the right targets the
    /// right number of times, spells never hit their caster, never fire the caster's own "when I hit" triggers, keep their
    /// cooldown, chance and Nth count, and stay within the limits. No Malbers: a recording body stands in for each character.
    /// </summary>
    public sealed class InventorySpellPlayModeTests
    {
        private readonly List<Object> created = new List<Object>();
        private GameObject caster;

        /// <summary>A character that keeps its own health and counts the hits it takes.</summary>
        private sealed class Body : MonoBehaviour, IInventoryStatusTarget, IInventoryStatusVitals
        {
            public float Health = 1000f;
            public int Hits;
            public void ApplyTotals(InventoryStatusTotals totals) { }

            public void ApplyTick(in InventoryStatusTick tick)
            {
                if (tick.IsHeal) return;
                Hits++;
                Health -= tick.Amount;
            }

            public bool TryGetFraction(string statId, out float fraction)
            {
                fraction = Mathf.Clamp01(Health / 1000f);
                return true;
            }
        }

        [UnitySetUp]
        public IEnumerator Build()
        {
            InventorySpellCaster.ResetCooldowns();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(0f, -200f, 0f);
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
            created.Add(ground);
            caster = Character("Caster", new Vector3(0f, -200f, 0f));
            yield return new WaitForFixedUpdate();
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            foreach (InventorySpellInstance spell in Object.FindObjectsByType<InventorySpellInstance>(FindObjectsInactive.Include))
                Object.Destroy(spell.gameObject);
            foreach (Object value in created) if (value != null) Object.Destroy(value);
            created.Clear();
            yield return null;
        }

        private static Vector3 At(float x, float z) => new Vector3(x, -200f, z);

        private GameObject Character(string name, Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position + Vector3.up * 0.9f;
            go.transform.localScale = new Vector3(0.6f, 1.8f, 0.6f);
            go.AddComponent<Body>();
            go.AddComponent<InventoryStatusReceiver>().RefreshTargets();
            created.Add(go);
            return go;
        }

        private static Body BodyOf(GameObject character) => character.GetComponent<Body>();

        private InventoryEnchantmentDefinition Enchantment(InventorySpellWhen when, InventorySpellKind kind, System.Action<InventoryEnchantmentSpell> fill = null)
        {
            var enchantment = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            created.Add(enchantment);
            InventoryEnchantmentSpell spell = enchantment.Spell;
            spell.when = when;
            spell.kind = kind;
            spell.spellName = kind.ToString();
            spell.cooldown = 0f;
            spell.flatDamage = 10f;
            spell.damagePercent = 0f;
            spell.damageType = string.Empty;
            fill?.Invoke(spell);
            return enchantment;
        }

        private InventorySpellInstance Cast(InventoryEnchantmentDefinition enchantment, Vector3 origin, GameObject target = null) =>
            InventorySpellCaster.Raise(new InventorySpellContext
            {
                When = enchantment.Spell.when, Caster = caster, Enchantment = enchantment, Origin = origin, Forward = Vector3.forward,
                Target = target, WeaponDamage = 0f
            });

        [UnityTest]
        public IEnumerator GroundRunner_HitsAlongItsPath_StopsAtAWall()
        {
            GameObject near = Character("Near", At(0f, 3f)), far = Character("Far", At(0f, 6f));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = At(0f, 8.5f) + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(6f, 3f, 0.5f);
            created.Add(wall);
            yield return new WaitForFixedUpdate();
            InventorySpellInstance spell = Cast(Enchantment(InventorySpellWhen.OnSwing, InventorySpellKind.GroundRunner,
                value => { value.range = 14f; value.lifetime = 1.4f; value.radius = 0.8f; value.hitInterval = 5f; }), At(0f, 1f));
            Assert.That(spell, Is.Not.Null);
            yield return new WaitForSeconds(1.6f);
            Assert.That(BodyOf(near).Hits, Is.EqualTo(1), "The runner hits what it passes, once per hit interval.");
            Assert.That(BodyOf(far).Hits, Is.EqualTo(1));
            Assert.That(spell.transform.position.z, Is.LessThan(8.5f), "It stops at the wall.");
        }

        [UnityTest]
        public IEnumerator Projectile_PassesThroughUpToItsCount()
        {
            GameObject a = Character("A", At(0f, 3f)), b = Character("B", At(0f, 5f)), c = Character("C", At(0f, 7f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnSwing, InventorySpellKind.Projectile,
                value => { value.speed = 12f; value.range = 12f; value.radius = 0.5f; value.count = 2; }), At(0f, 1f));
            yield return new WaitForSeconds(1.3f);
            Assert.That(BodyOf(a).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(b).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(c).Hits, Is.Zero, "It stops after its count.");
        }

        [UnityTest]
        public IEnumerator HomingProjectile_FindsTheNearestEnemy()
        {
            GameObject aside = Character("Aside", At(4f, 4f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnKill, InventorySpellKind.Projectile,
                value => { value.homing = true; value.speed = 8f; value.range = 12f; value.radius = 0.5f; value.lifetime = 3f; }), At(0f, 1f));
            yield return new WaitForSeconds(2f);
            Assert.That(BodyOf(aside).Hits, Is.EqualTo(1), "It turned to the enemy off to the side.");
        }

        [UnityTest]
        public IEnumerator Nova_HitsEachTargetOnce_NeverTheCaster()
        {
            GameObject a = Character("A", At(1.5f, 0f)), b = Character("B", At(-2f, 1f)), outside = Character("Outside", At(0f, 8f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnStruck, InventorySpellKind.Nova, value => { value.radius = 4f; value.lifetime = 0.3f; }), At(0f, 0f));
            yield return new WaitForSeconds(0.8f);
            Assert.That(BodyOf(a).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(b).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(outside).Hits, Is.Zero);
            Assert.That(BodyOf(caster).Hits, Is.Zero, "A spell never hits its caster.");
        }

        [UnityTest]
        public IEnumerator Zone_TicksAtItsInterval()
        {
            GameObject inside = Character("Inside", At(0f, 5f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnKill, InventorySpellKind.Zone, value => { value.radius = 2f; value.lifetime = 1.15f; value.hitInterval = 0.5f; }), At(0f, 5f));
            yield return new WaitForSeconds(1.5f);
            Assert.That(BodyOf(inside).Hits, Is.EqualTo(3), "At 0, 0.5 and 1 s.");
        }

        [UnityTest]
        public IEnumerator SkyStrike_HitsTheNearestCount()
        {
            GameObject a = Character("A", At(0f, 2f)), b = Character("B", At(0f, 4f)), far = Character("Far", At(0f, 7f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnComboFinisher, InventorySpellKind.SkyStrike,
                value => { value.strikeNearest = true; value.count = 2; value.range = 10f; value.radius = 0.3f; value.delay = 0.1f; }), At(0f, 0f));
            yield return new WaitForSeconds(0.8f);
            Assert.That(BodyOf(a).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(b).Hits, Is.EqualTo(1));
            Assert.That(BodyOf(far).Hits, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Echo_StrikesTheTargetOnceAfterItsDelay()
        {
            GameObject target = Character("Target", At(0f, 2f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnHit, InventorySpellKind.Echo, value => value.delay = 0.3f), At(0f, 2f), target);
            yield return new WaitForSeconds(0.15f);
            Assert.That(BodyOf(target).Hits, Is.Zero, "Not before its delay.");
            yield return new WaitForSeconds(0.5f);
            Assert.That(BodyOf(target).Hits, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Orbit_EachOrbBreaksOnItsFirstHit()
        {
            GameObject target = Character("Target", At(1.6f, 0f));
            yield return new WaitForFixedUpdate();
            InventorySpellInstance spell = Cast(Enchantment(InventorySpellWhen.OnHealthBelow, InventorySpellKind.Orbit,
                value => { value.count = 2; value.radius = 0.7f; value.lifetime = 3f; }), At(0f, 0f));
            yield return new WaitForSeconds(2.5f);
            Assert.That(BodyOf(target).Hits, Is.EqualTo(2), "Two orbs: each hits once and breaks.");
            Assert.That(spell.Running, Is.False, "With every orb broken, it ends.");
        }

        [UnityTest]
        public IEnumerator Trail_LeavesPatchesWhileHeld_UpToItsCount()
        {
            InventorySpellCaster.SetHeld(caster, InventorySpellWhen.WhileSprinting, true);
            InventorySpellInstance spell = Cast(Enchantment(InventorySpellWhen.WhileSprinting, InventorySpellKind.Trail,
                value => { value.spacing = 1f; value.count = 3; value.patchSeconds = 5f; value.radius = 0.5f; }), caster.transform.position);
            Assert.That(spell, Is.Not.Null);
            for (int i = 0; i < 40; i++)
            {
                caster.transform.position += Vector3.forward * 0.25f;
                yield return null;
            }
            Assert.That(spell.PatchCount, Is.InRange(1, 3), "Never more patches than its count.");
            InventorySpellCaster.SetHeld(caster, InventorySpellWhen.WhileSprinting, false);
            yield return new WaitForSeconds(0.3f);
            Assert.That(spell.Running, Is.False, "It stops when the sprint ends.");
        }

        [UnityTest]
        public IEnumerator Cooldown_Chance_AndEveryNth()
        {
            InventoryEnchantmentDefinition nth = Enchantment(InventorySpellWhen.OnHit, InventorySpellKind.Nova, value => { value.everyNth = 3; value.lifetime = 0.2f; });
            int cast = 0;
            for (int i = 0; i < 6; i++) if (Cast(nth, At(0f, 0f)) != null) cast++;
            Assert.That(cast, Is.EqualTo(2), "Every third time.");

            InventoryEnchantmentDefinition cooled = Enchantment(InventorySpellWhen.OnHit, InventorySpellKind.Nova, value => { value.cooldown = 10f; value.lifetime = 0.2f; });
            Assert.That(Cast(cooled, At(0f, 0f)), Is.Not.Null);
            Assert.That(Cast(cooled, At(0f, 0f)), Is.Null, "On cooldown.");
            Assert.That(InventorySpellCaster.CooldownLeft(caster, cooled), Is.GreaterThan(9f));

            InventoryEnchantmentDefinition never = Enchantment(InventorySpellWhen.OnHit, InventorySpellKind.Nova, value => value.chance = 0f);
            Assert.That(Cast(never, At(0f, 0f)), Is.Null, "A 0 chance never casts.");
            Assert.That(Cast(Enchantment(InventorySpellWhen.OnKill, InventorySpellKind.Nova), At(0f, 0f)) != null, Is.True);
            Assert.That(InventorySpellCaster.Raise(InventorySpellWhen.OnStruck, caster, Enchantment(InventorySpellWhen.OnKill, InventorySpellKind.Nova), null,
                At(0f, 0f), Vector3.forward), Is.Null, "A spell only casts on its own moment.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Limits_PerCaster()
        {
            InventoryEnchantmentDefinition zone = Enchantment(InventorySpellWhen.OnKill, InventorySpellKind.Zone, value => value.lifetime = 10f);
            for (int i = 0; i < InventorySpellCaster.MaxPerCaster + 3; i++) Cast(zone, At(i, 0f));
            yield return null;
            int mine = 0;
            foreach (InventorySpellInstance spell in InventorySpellCaster.Alive) if (spell != null && spell.Running && spell.Caster == caster) mine++;
            Assert.That(mine, Is.LessThanOrEqualTo(InventorySpellCaster.MaxPerCaster), "The oldest fade to make room.");
        }

        [UnityTest]
        public IEnumerator SpellHits_DoNotFireTheCastersOwnHitTriggers()
        {
            var marker = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            marker.SetData("test.marker", "Marker", "Marker", InventoryStatusEffectCategory.Buff, 30f, InventoryStatusReapplyRule.Refresh, 1,
                new InventoryStatusModifier[0], string.Empty, new string[0]);
            created.Add(marker);
            InventoryStatusReceiver own = caster.GetComponent<InventoryStatusReceiver>();
            own.SetTriggers(new[] { new InventoryStatusTrigger(InventoryStatusTriggerWhen.IHitSomething, InventoryStatusTriggerTarget.Me, 1f, 0f,
                new InventoryStatusEffectApplication(marker)) });
            GameObject target = Character("Target", At(1.5f, 0f));
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnStruck, InventorySpellKind.Nova, value => { value.radius = 3f; value.lifetime = 0.2f; }), At(0f, 0f));
            yield return new WaitForSeconds(0.5f);
            Assert.That(BodyOf(target).Hits, Is.EqualTo(1));
            Assert.That(own.Has(marker), Is.False, "Spell hits never fire \"when I hit\" triggers (nothing can loop).");
        }

        [UnityTest]
        public IEnumerator SpellKills_CreditTheCaster()
        {
            GameObject target = Character("Target", At(1.5f, 0f));
            BodyOf(target).Health = 5f;
            yield return new WaitForFixedUpdate();
            Cast(Enchantment(InventorySpellWhen.OnStruck, InventorySpellKind.Nova, value => { value.radius = 3f; value.lifetime = 0.2f; }), At(0f, 0f));
            yield return new WaitForSeconds(0.5f);
            Assert.That(target.GetComponent<InventoryStatusReceiver>().LastAttacker, Is.EqualTo(caster), "The caster gets the kill credit (and the loot).");
        }
    }
}
