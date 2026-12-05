using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// One spell in the world (made by <see cref="InventorySpellCaster"/>; pooled per look). How it moves depends on its
    /// Kind (InventorySpellInstance.Kinds.cs); what a hit does is shared: the target's first hit applies the spell's on-hit
    /// effects and fires the target's "when struck" side once, every hit deals the spell's damage credited to the caster,
    /// pushes and knocks down when the spell says so, and when the spell fades everything it hit gets its end effects.
    /// It never hits its caster (or what the caster's integration says to leave alone, such as its mount). Spell hits never
    /// fire the caster's own "when I hit" triggers or other spells, and kills by spells don't cast On kill spells, so nothing
    /// can loop.
    /// </summary>
    [AddComponentMenu("")]
    public sealed partial class InventorySpellInstance : MonoBehaviour
    {
        private const float LingerSeconds = 1.5f;   // the look winds down before the object goes back to the pool
        private const float PushSeconds = 0.35f;
        private const float CharacterHeight = 1.1f; // where a body's middle is, roughly

        private static readonly Dictionary<GameObject, Stack<InventorySpellInstance>> pools = new Dictionary<GameObject, Stack<InventorySpellInstance>>();
        private static readonly Stack<InventorySpellInstance> lookless = new Stack<InventorySpellInstance>(); // spells with no look of their own
        private static readonly Collider[] overlap = new Collider[64];
        private static readonly RaycastHit[] rays = new RaycastHit[16];

        private InventoryEnchantmentSpell spell;
        private InventorySpellContext context;
        private GameObject prefab;
        private readonly List<GameObject> looks = new List<GameObject>();
        private string source;
        private float damage;
        private int hitMask;
        private float age;
        private float lingerUntil;
        private readonly HashSet<GameObject> hitOnce = new HashSet<GameObject>();
        private readonly List<GameObject> hitOrder = new List<GameObject>();
        private readonly Dictionary<GameObject, float> hitTimes = new Dictionary<GameObject, float>();
        private readonly HashSet<GameObject> pulled = new HashSet<GameObject>();
        private readonly List<(GameObject Character, Vector3 Velocity, float Until)> pushes = new List<(GameObject, Vector3, float)>();
        private readonly List<GameObject> found = new List<GameObject>();

        /// <summary>Who cast it.</summary>
        public GameObject Caster => context.Caster;
        /// <summary>True while it moves and hits (false while its look winds down and its patches burn out).</summary>
        public bool Running { get; private set; }
        /// <summary>The spell it plays.</summary>
        public InventoryEnchantmentSpell Spell => spell;
        /// <summary>Why it was cast.</summary>
        public InventorySpellContext Context => context;
        /// <summary>Damage of each hit.</summary>
        public float HitDamage => damage;
        /// <summary>Characters it has hit so far.</summary>
        public IReadOnlyList<GameObject> HitTargets => hitOrder;
        /// <summary>Patches it has burning on the ground now.</summary>
        public int PatchCount => patches.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPools()
        {
            pools.Clear();
            lookless.Clear();
        }

        internal static InventorySpellInstance Spawn(InventoryEnchantmentSpell spell, InventorySpellContext context)
        {
            Vector3 forward = context.Forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = context.Caster.transform.forward;
            forward.y = 0f;
            context.Forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;

            InventorySpellInstance instance = Take(spell.look);
            instance.Begin(spell, context);
            if (!instance.Running) { instance.Recycle(); return null; }
            if (spell.castSound != null) AudioSource.PlayClipAtPoint(spell.castSound, instance.transform.position);
            return instance;
        }

        private static InventorySpellInstance Take(GameObject prefab)
        {
            Stack<InventorySpellInstance> pool = prefab == null ? lookless : pools.TryGetValue(prefab, out Stack<InventorySpellInstance> found) ? found : null;
            if (pool != null)
                while (pool.Count > 0)
                {
                    InventorySpellInstance pooled = pool.Pop();
                    if (pooled != null) return pooled;
                }

            var root = new GameObject("Spell");
            var instance = root.AddComponent<InventorySpellInstance>();
            instance.prefab = prefab;
            return instance;
        }

        private void Begin(InventoryEnchantmentSpell value, InventorySpellContext why)
        {
            spell = value;
            context = why;
            source = "spell:" + (why.Enchantment != null ? why.Enchantment.EnchantmentId ?? why.Enchantment.name : "spell");
            float scale = why.When == InventorySpellWhen.OnLand ? 1f + 2f * Mathf.Clamp01(why.Strength) : 1f; // damage grows with the fall
            damage = spell.HitDamage(why.WeaponDamage) * scale;
            hitMask = InventorySpellCaster.HitLayersFor(why.Caster);
            age = 0f;
            hitOnce.Clear();
            hitOrder.Clear();
            hitTimes.Clear();
            pulled.Clear();
            pushes.Clear();
            ClearPatches();
            name = "Spell: " + (string.IsNullOrWhiteSpace(spell.spellName) ? "Spell" : spell.spellName);
            transform.SetPositionAndRotation(why.Origin, Quaternion.LookRotation(why.Forward));
            gameObject.SetActive(true);
            Running = true;

            if (!spell.casterEffectsWhileInside || spell.kind != InventorySpellKind.Zone)
                foreach (InventoryStatusEffectApplication application in spell.CasterEffects)
                    if (application?.effect != null) InventoryStatusEffects.Apply(why.Caster, application, source);

            BeginKind();
            if (!Running) return;
            ShowLooks(spell.kind == InventorySpellKind.Orbit ? Mathf.Max(1, spell.count) : 1);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            TickPatches();
            if (!Running)
            {
                if (Time.time >= lingerUntil && patches.Count == 0) Recycle();
                return;
            }
            age += delta;
            if (Caster == null) { Fade(); return; }
            TickPushes();
            TickKind(delta);
        }

        // ─── Hits ───────────────────────────────────────────────────────────────────────────────────────────────

        // One hit on a character: first-hit effects and the target's struck side once, the damage, a push and a knock-down.
        private bool Strike(GameObject character, float amount, Vector3 from)
        {
            InventoryStatusReceiver receiver = InventoryStatusEffects.GetOrAddReceiver(character);
            if (receiver == null || receiver.IsDead) return false;
            Vector3 point = receiver.BodyCentre;
            bool hasEffects = HasAny(spell.OnHitEffects);
            if (amount <= 0f && !hasEffects) return false;
            if (hitOnce.Add(character))
            {
                hitOrder.Add(character);
                foreach (InventoryStatusEffectApplication application in spell.OnHitEffects)
                    if (application?.effect != null) InventoryStatusEffects.Apply(character, application, source, point, Caster);
                receiver.NotifyStruck(Caster, point);
                if (spell.knockDown) InventorySpellCaster.KnockDown(character);
            }
            hitTimes[character] = Time.time;
            if (amount > 0f)
            {
                receiver.MarkSpellHit();
                receiver.TakeDamage(amount, spell.damageType, Caster, source);
            }
            if (spell.pushStrength > 0f)
            {
                Vector3 away = character.transform.position - from;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f) away = context.Forward;
                pushes.Add((character, away.normalized * spell.pushStrength, Time.time + PushSeconds));
            }
            if (spell.hitSound != null) AudioSource.PlayClipAtPoint(spell.hitSound, point);
            return true;
        }

        private static bool HasAny(IReadOnlyList<InventoryStatusEffectApplication> list)
        {
            for (int i = 0; i < list.Count; i++) if (list[i]?.effect != null) return true;
            return false;
        }

        // Every character in a sphere, nearest first is not needed here; skips the caster, what it ignores and the dead.
        private void Gather(Vector3 centre, float radius, List<GameObject> into)
        {
            into.Clear();
            int count = Physics.OverlapSphereNonAlloc(centre, radius, overlap, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Add(overlap[i], into);
        }

        private void GatherCapsule(Vector3 bottom, Vector3 top, float radius, List<GameObject> into)
        {
            into.Clear();
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlap, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Add(overlap[i], into);
        }

        private void Add(Collider collider, List<GameObject> into)
        {
            if (collider == null) return;
            GameObject character = InventoryStatusEffects.ResolveCharacter(collider.gameObject);
            if (character == null || into.Contains(character) || IsFriendly(character)) return;
            InventoryStatusReceiver receiver = character.GetComponent<InventoryStatusReceiver>();
            if (receiver != null && receiver.IsDead) return;
            into.Add(character);
        }

        private bool IsFriendly(GameObject character)
        {
            GameObject caster = Caster;
            if (caster == null) return false;
            return character == caster || character.transform.IsChildOf(caster.transform) || caster.transform.IsChildOf(character.transform) ||
                   InventorySpellCaster.Ignores(caster, character);
        }

        private void PlayImpact(Vector3 point, float scale = 1f)
        {
            if (spell.impact == null || !Application.isPlaying) return;
            InventoryStatusParticles particles = InventoryStatusParticles.Instance;
            if (particles != null) particles.Play(spell.impact, null, point, scale, null, true);
        }

        private void PullTowards(Vector3 centre, float radius, float strength, Vector3 drift)
        {
            if (strength <= 0f || radius <= 0f) return;
            Gather(centre + Vector3.up, radius + 1f, found);
            foreach (GameObject character in found)
            {
                Vector3 offset = centre - character.transform.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance > radius) { if (pulled.Remove(character)) InventorySpellCaster.Release(character); continue; }
                // Strong at the edge, easing off near the centre so they circle it rather than stand inside it; a little swirl.
                float pull = strength * Mathf.Clamp01(distance / Mathf.Max(0.1f, spell.radius * 0.6f));
                Vector3 inward = distance > 0.01f ? offset / distance : Vector3.zero;
                Vector3 swirl = Vector3.Cross(Vector3.up, inward) * 0.45f;
                InventorySpellCaster.Pull(character, (inward + swirl).normalized * pull + drift);
                pulled.Add(character);
            }
        }

        private void TickPushes()
        {
            for (int i = pushes.Count - 1; i >= 0; i--)
            {
                (GameObject character, Vector3 velocity, float until) = pushes[i];
                if (character == null || Time.time >= until)
                {
                    pushes.RemoveAt(i);
                    if (character != null && !pulled.Contains(character) && !Pushing(character)) InventorySpellCaster.Release(character);
                    continue;
                }
                InventorySpellCaster.Pull(character, velocity);
            }
        }

        private bool Pushing(GameObject character)
        {
            foreach (var push in pushes) if (push.Character == character) return true;
            return false;
        }

        // ─── Ending ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Stops moving and hitting; everything it hit gets its end effects; the look winds down and patches burn out.</summary>
        public void Fade()
        {
            if (!Running) return;
            Running = false;
            lingerUntil = Time.time + LingerSeconds;
            foreach (GameObject character in pulled) InventorySpellCaster.Release(character);
            pulled.Clear();
            foreach (var push in pushes) InventorySpellCaster.Release(push.Character);
            pushes.Clear();
            foreach (GameObject character in hitOrder)
            {
                if (character == null) continue;
                InventoryStatusReceiver receiver = character.GetComponent<InventoryStatusReceiver>();
                if (receiver != null && receiver.IsDead) continue;
                foreach (InventoryStatusEffectApplication application in spell.EndEffects)
                    if (application?.effect != null) InventoryStatusEffects.Apply(character, application, source, null, Caster);
            }
            foreach (GameObject look in looks)
                if (look != null && look.activeSelf)
                    foreach (ParticleSystem system in look.GetComponentsInChildren<ParticleSystem>(true))
                        system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            InventorySpellCaster.Retire(this);
        }

        private void Recycle()
        {
            ClearPatches();
            gameObject.SetActive(false);
            if (prefab == null) { lookless.Push(this); return; }
            if (!pools.TryGetValue(prefab, out Stack<InventorySpellInstance> pool)) pools[prefab] = pool = new Stack<InventorySpellInstance>();
            pool.Push(this);
        }

        private void OnDisable()
        {
            if (Running) Fade();
        }

        // ─── Looks ──────────────────────────────────────────────────────────────────────────────────────────────

        private void ShowLooks(int count)
        {
            if (prefab == null) return;
            while (looks.Count < count)
            {
                GameObject look = Instantiate(prefab, transform);
                look.transform.localPosition = Vector3.zero;
                looks.Add(look);
            }
            for (int i = 0; i < looks.Count; i++)
            {
                GameObject look = looks[i];
                bool shown = i < count;
                look.SetActive(shown);
                if (!shown) continue;
                float grow = spell.kind == InventorySpellKind.Nova && context.When == InventorySpellWhen.OnLand ? 1f + Mathf.Clamp01(context.Strength) : 1f;
                look.transform.localScale = Vector3.one * (spell.lookScale * grow);
                look.transform.localRotation = Quaternion.identity;
                foreach (ParticleSystem system in look.GetComponentsInChildren<ParticleSystem>(true))
                {
                    system.Clear(true);
                    system.Play(true);
                }
            }
        }

        private void HideLook(int index)
        {
            if (index < 0 || index >= looks.Count || looks[index] == null) return;
            foreach (ParticleSystem system in looks[index].GetComponentsInChildren<ParticleSystem>(true))
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            looks[index].SetActive(false);
        }

        // ─── Ground ─────────────────────────────────────────────────────────────────────────────────────────────

        // The ground under a point: the highest surface that isn't a character, within reach above and below it.
        private bool Ground(Vector3 point, out Vector3 grounded) => Ground(point, Caster, out grounded);

        internal static bool Ground(Vector3 point, GameObject caster, out Vector3 grounded)
        {
            grounded = point;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.5f, Vector3.down, rays, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                Collider hit = rays[i].collider;
                if (hit == null || rays[i].distance >= best) continue;
                if (caster != null && hit.transform.IsChildOf(caster.transform)) continue;
                if (InventoryStatusEffects.ResolveCharacter(hit.gameObject) != null) continue;
                best = rays[i].distance;
                grounded = rays[i].point;
                any = true;
            }
            return any;
        }

        // A wall between two points (not a character, not the caster).
        private bool Blocked(Vector3 from, Vector3 to, out Vector3 point)
        {
            point = to;
            Vector3 step = to - from;
            float length = step.magnitude;
            if (length < 0.0001f) return false;
            int count = Physics.RaycastNonAlloc(from, step / length, rays, length, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                Collider hit = rays[i].collider;
                if (hit == null || rays[i].distance >= best) continue;
                if (Caster != null && hit.transform.IsChildOf(Caster.transform)) continue;
                if (InventoryStatusEffects.ResolveCharacter(hit.gameObject) != null) continue;
                best = rays[i].distance;
                point = rays[i].point;
                any = true;
            }
            return any;
        }
    }
}
