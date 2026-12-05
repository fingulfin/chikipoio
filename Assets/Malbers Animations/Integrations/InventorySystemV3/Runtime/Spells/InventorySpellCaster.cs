using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Where and why a spell is cast.</summary>
    public struct InventorySpellContext
    {
        /// <summary>The moment.</summary>
        public InventorySpellWhen When;
        /// <summary>Who casts it (the wearer).</summary>
        public GameObject Caster;
        /// <summary>The enchantment carrying the spell.</summary>
        public InventoryEnchantmentDefinition Enchantment;
        /// <summary>The enchanted item.</summary>
        public InventoryItemDefinition Item;
        /// <summary>Where it starts (in front of the wearer, the target hit, what was killed…).</summary>
        public Vector3 Origin;
        /// <summary>Which way it heads.</summary>
        public Vector3 Forward;
        /// <summary>The other one: the target hit, the attacker, what was killed (or null).</summary>
        public GameObject Target;
        /// <summary>Strength from 0 to 1 (On land: how far the fall was between the lowest and the full height).</summary>
        public float Strength;
        /// <summary>The weapon damage its percent is of (0: the spell's flat damage).</summary>
        public float WeaponDamage;
    }

    /// <summary>
    /// Casts enchantment spells. Integrations and the status receiver call <see cref="Raise"/> when something happens (the
    /// Malbers adapter raises On swing when a weapon's blade starts to hit; the receiver raises On hit, On kill, On struck
    /// and On health below for the player's equipped gear); call it from your own code too, for example a custom block
    /// system. It rolls the spell's chance and Nth count, keeps its cooldown, and keeps the number of spells alive in check.
    /// </summary>
    public static class InventorySpellCaster
    {
        /// <summary>Spells alive at once for one caster; the oldest fades early to make room.</summary>
        public const int MaxPerCaster = 6;
        /// <summary>Spells alive at once in the scene.</summary>
        public const int MaxInScene = 24;

        private static readonly Dictionary<(EntityId Caster, string Enchantment), float> readyAt = new Dictionary<(EntityId, string), float>();
        private static readonly Dictionary<(EntityId Caster, string Enchantment), int> counts = new Dictionary<(EntityId, string), int>();
        private static readonly HashSet<(EntityId Caster, InventorySpellWhen When)> held = new HashSet<(EntityId, InventorySpellWhen)>();
        private static readonly List<InventorySpellInstance> alive = new List<InventorySpellInstance>();
        private static readonly List<Func<GameObject, Vector3, bool>> pullers = new List<Func<GameObject, Vector3, bool>>();
        private static readonly List<Action<GameObject>> releasers = new List<Action<GameObject>>();
        private static readonly List<Func<GameObject, bool>> knockers = new List<Func<GameObject, bool>>();
        private static readonly List<Func<GameObject, GameObject, bool>> ignores = new List<Func<GameObject, GameObject, bool>>();
        private static readonly List<Func<GameObject, int?>> masks = new List<Func<GameObject, int?>>();

        /// <summary>Raised when a spell is cast: the context and the spell's object.</summary>
        public static event Action<InventorySpellContext, InventorySpellInstance> Cast;

        /// <summary>Spells alive now.</summary>
        public static IReadOnlyList<InventorySpellInstance> Alive => alive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            readyAt.Clear();
            counts.Clear();
            held.Clear();
            alive.Clear();
            Cast = null;
        }

        /// <summary>
        /// Casts <paramref name="enchantment"/>'s spell at <paramref name="origin"/>, heading along <paramref name="forward"/>,
        /// if it fires on <paramref name="when"/>, is off cooldown, is the Nth time and passes its chance. Returns it, or null.
        /// </summary>
        public static InventorySpellInstance Raise(InventorySpellWhen when, GameObject caster, InventoryEnchantmentDefinition enchantment,
            InventoryItemDefinition item, Vector3 origin, Vector3 forward, GameObject target = null, float strength = 0f) =>
            Raise(new InventorySpellContext
            {
                When = when, Caster = caster, Enchantment = enchantment, Item = item, Origin = origin, Forward = forward, Target = target,
                Strength = strength, WeaponDamage = -1f
            });

        /// <summary>Casts the context's spell (see the other overload). A negative WeaponDamage is looked up from the item.</summary>
        public static InventorySpellInstance Raise(InventorySpellContext context)
        {
            if (!Application.isPlaying || context.Caster == null || context.Enchantment == null || context.When == InventorySpellWhen.None) return null;
            InventoryEnchantmentSpell spell = context.Enchantment.Spell;
            if (spell.when != context.When) return null;
            var key = (context.Caster.GetEntityId(), context.Enchantment.EnchantmentId ?? context.Enchantment.name);
            if (readyAt.TryGetValue(key, out float ready) && Time.time < ready) return null;
            if (spell.everyNth > 1)
            {
#pragma warning disable CS0619
                counts.TryGetValue(key, out int count);
#pragma warning restore CS0619
                counts[key] = ++count;
                if (count % spell.everyNth != 0) return null;
            }
            if (spell.chance < 0.999f && UnityEngine.Random.value > spell.chance) return null;
#pragma warning disable CS0619
            readyAt[key] = Time.time + spell.cooldown;
#pragma warning restore CS0619

            if (context.WeaponDamage < 0f) context.WeaponDamage = WeaponDamageFor(context.Caster, context.Item);
            if (context.Forward.sqrMagnitude < 0.0001f) context.Forward = context.Caster.transform.forward;
            MakeRoom(context.Caster);
            InventorySpellInstance instance = InventorySpellInstance.Spawn(spell, context);
            if (instance == null) return null;
            alive.Add(instance);
            Cast?.Invoke(context, instance);
            return instance;
        }

        /// <summary>The weapon damage a spell from <paramref name="item"/> goes by: the item's own, else the wearer's weapon's, else 0.</summary>
        public static float WeaponDamageFor(GameObject caster, InventoryItemDefinition item)
        {
            if (item != null && InventoryWeaponDamage.TryGetBaseDamage(item, out float own) && own > 0f) return own;
            InventoryStatusReceiver receiver = caster != null ? caster.GetComponent<InventoryStatusReceiver>() : null;
            InventoryItemDefinition weapon = receiver != null ? receiver.EquippedWeapon() : null;
            return weapon != null && InventoryWeaponDamage.TryGetBaseDamage(weapon, out float listed) ? listed : 0f;
        }

        /// <summary>Seconds before <paramref name="enchantment"/>'s spell can be cast again by <paramref name="caster"/> (0: ready).</summary>
        public static float CooldownLeft(GameObject caster, InventoryEnchantmentDefinition enchantment)
        {
            if (caster == null || enchantment == null) return 0f;
            return readyAt.TryGetValue((caster.GetEntityId(), enchantment.EnchantmentId ?? enchantment.name), out float ready)
                ? Mathf.Max(0f, ready - Time.time) : 0f;
        }

        /// <summary>Clears every cooldown and count (tests and tools).</summary>
        public static void ResetCooldowns()
        {
            readyAt.Clear();
            counts.Clear();
        }

        // ─── Moments that last (While sprinting) ────────────────────────────────────────────────────────────────

        /// <summary>A lasting moment started or ended for <paramref name="caster"/> (sprinting). Spells cast on it last while it holds.</summary>
        public static void SetHeld(GameObject caster, InventorySpellWhen when, bool value)
        {
            if (caster == null) return;
            if (value) held.Add((caster.GetEntityId(), when));
            else held.Remove((caster.GetEntityId(), when));
        }

        /// <summary>True while a lasting moment holds for <paramref name="caster"/>.</summary>
        public static bool IsHeld(GameObject caster, InventorySpellWhen when) => caster != null && held.Contains((caster.GetEntityId(), when));

        internal static void Retire(InventorySpellInstance instance) => alive.Remove(instance);

        private static void MakeRoom(GameObject caster)
        {
            alive.RemoveAll(value => value == null || !value.Running);
            int mine = 0;
            InventorySpellInstance oldestMine = null;
            foreach (InventorySpellInstance value in alive)
            {
                if (value.Caster != caster) continue;
                mine++;
                if (oldestMine == null) oldestMine = value;
            }
            if (mine >= MaxPerCaster && oldestMine != null) oldestMine.Fade();
            else if (alive.Count >= MaxInScene) alive[0].Fade();
        }

        // ─── What integrations add ──────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Integrations move their own characters for spells: <paramref name="pull"/> gets the character and a velocity
        /// (metres a second) and returns true when it moved it; <paramref name="release"/> lets it go again;
        /// <paramref name="knockDown"/> knocks it off its feet and returns true when it could. The Malbers adapter uses the
        /// animal's own external force and its Knock Back mode. Anything else with a non-kinematic Rigidbody is pushed directly.
        /// </summary>
        public static void AddMover(Func<GameObject, Vector3, bool> pull, Action<GameObject> release, Func<GameObject, bool> knockDown = null)
        {
            if (pull != null && !pullers.Contains(pull)) pullers.Add(pull);
            if (release != null && !releasers.Contains(release)) releasers.Add(release);
            if (knockDown != null && !knockers.Contains(knockDown)) knockers.Add(knockDown);
        }

        /// <summary>A rule for characters a caster's spells never hit (the Malbers adapter: the caster's mount).</summary>
        public static void AddIgnoreRule(Func<GameObject, GameObject, bool> ignore)
        {
            if (ignore != null && !ignores.Contains(ignore)) ignores.Add(ignore);
        }

        /// <summary>
        /// The layers a caster's spells hit (SE-D8: the weapon's own hit layers). The first rule that answers wins; with none
        /// they hit every layer. The Malbers adapter answers with the drawn weapon's hit layers.
        /// </summary>
        public static void AddHitLayers(Func<GameObject, int?> layers)
        {
            if (layers != null && !masks.Contains(layers)) masks.Add(layers);
        }

        internal static int HitLayersFor(GameObject caster)
        {
            foreach (Func<GameObject, int?> rule in masks)
            {
                int? mask = rule(caster);
                if (mask.HasValue) return mask.Value;
            }
            return ~0;
        }

        internal static bool Ignores(GameObject caster, GameObject target)
        {
            foreach (Func<GameObject, GameObject, bool> rule in ignores)
                if (rule(caster, target)) return true;
            return false;
        }

        internal static void Pull(GameObject character, Vector3 velocity)
        {
            if (character == null) return;
            foreach (Func<GameObject, Vector3, bool> pull in pullers)
                if (pull(character, velocity)) return;
            Rigidbody body = character.GetComponentInParent<Rigidbody>();
            if (body != null && !body.isKinematic) body.AddForce(velocity, ForceMode.Acceleration);
        }

        internal static void Release(GameObject character)
        {
            if (character == null) return;
            foreach (Action<GameObject> release in releasers) release(character);
        }

        internal static void KnockDown(GameObject character)
        {
            if (character == null) return;
            foreach (Func<GameObject, bool> knock in knockers)
                if (knock(character)) return;
        }
    }
}
