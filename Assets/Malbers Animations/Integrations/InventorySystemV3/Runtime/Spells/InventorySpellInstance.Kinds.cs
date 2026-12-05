using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    // How each Kind moves and hits, and the patches spells leave on the ground.
    public sealed partial class InventorySpellInstance
    {
        private const float StepUp = 0.7f;          // a rise steeper than this stops a runner (a wall)
        private const float RunnerHeight = 2.5f;    // a runner's hit capsule above the ground
        private const float OrbitRadius = 1.6f;
        private const float OrbitDegreesPerSecond = 220f;
        private const float MaxTrailSeconds = 60f;
        private const float PatchDamage = 0.5f;     // a burning patch hits for half the spell's damage

        private Vector3 heading;
        private Vector3 side;
        private Vector3 start;
        private Vector3 end;
        private float wobble;
        private float travelled;
        private float nextHit;
        private float nextScan;
        private float nextSteer;
        private float lastDrop;
        private Vector3 lastDropAt;
        private GameObject chase;
        private readonly List<(Vector3 Point, GameObject Target, float At)> strikes = new List<(Vector3, GameObject, float)>();
        private readonly List<bool> orbs = new List<bool>();

        private void BeginKind()
        {
            heading = context.Forward;
            side = Vector3.Cross(Vector3.up, heading);
            wobble = Random.Range(0f, Mathf.PI * 2f);
            travelled = 0f;
            nextHit = 0f;
            nextScan = 0f;
            nextSteer = 0f;
            lastDrop = 0f;
            chase = null;
            strikes.Clear();
            orbs.Clear();

            switch (spell.kind)
            {
                case InventorySpellKind.GroundRunner:
                {
                    if (!Ground(context.Origin, out Vector3 grounded)) { Running = false; return; }
                    transform.position = grounded;
                    lastDropAt = grounded;
                    if (spell.eruptions) Erupt(grounded);
                    break;
                }
                case InventorySpellKind.Projectile:
                {
                    // From in front of the wearer at chest height, or from the body of whatever it starts on.
                    start = context.Origin + Vector3.up * CharacterHeight;
                    transform.position = start;
                    if (spell.lob)
                    {
                        Vector3 aim = context.Origin + heading * spell.range;
                        end = Ground(aim, out Vector3 landing) ? landing : aim;
                    }
                    break;
                }
                case InventorySpellKind.Nova:
                case InventorySpellKind.Zone:
                case InventorySpellKind.SkyStrike:
                {
                    if (Ground(context.Origin, out Vector3 grounded)) transform.position = grounded;
                    transform.rotation = Quaternion.identity;
                    if (spell.kind == InventorySpellKind.SkyStrike) PlanStrikes();
                    break;
                }
                case InventorySpellKind.Echo:
                {
                    if (context.Target == null) { Running = false; return; }
                    transform.position = context.Target.transform.position;
                    break;
                }
                case InventorySpellKind.Orbit:
                    transform.position = Caster.transform.position;
                    transform.rotation = Quaternion.identity;
                    for (int i = 0; i < Mathf.Max(1, spell.count); i++) orbs.Add(true);
                    break;
                case InventorySpellKind.Trail:
                    transform.SetPositionAndRotation(Caster.transform.position, Quaternion.identity);
                    lastDropAt = Caster.transform.position + Vector3.up * 1000f; // drop the first patch straight away
                    break;
            }
        }

        private void TickKind(float delta)
        {
            switch (spell.kind)
            {
                case InventorySpellKind.GroundRunner: TickRunner(delta); break;
                case InventorySpellKind.Projectile: TickProjectile(delta); break;
                case InventorySpellKind.Nova: TickNova(); break;
                case InventorySpellKind.Zone: TickZone(); break;
                case InventorySpellKind.SkyStrike: TickSkyStrike(); break;
                case InventorySpellKind.Echo: TickEcho(); break;
                case InventorySpellKind.Orbit: TickOrbit(delta); break;
                case InventorySpellKind.Trail: TickTrail(); break;
            }
        }

        // ─── Ground runner ──────────────────────────────────────────────────────────────────────────────────────

        private float RunnerRadius => spell.endRadius > 0f ? Mathf.Lerp(spell.radius, spell.endRadius, Mathf.Clamp01(age / spell.lifetime)) : spell.radius;

        private void TickRunner(float delta)
        {
            if (age >= spell.lifetime) { Fade(); return; }
            // A quick start, then steady, with a slow sideways sway.
            float speed = spell.RunSpeed * Mathf.Clamp01(age / 0.2f + 0.35f);
            Vector3 sway = spell.eruptions ? Vector3.zero : side * (Mathf.Cos(age * 2.2f + wobble) * 0.35f * delta * 2.2f);
            Vector3 next = transform.position + heading * (speed * delta) + sway;
            if (!Ground(next, out Vector3 grounded) || grounded.y - transform.position.y > StepUp) { Fade(); return; }
            travelled += (grounded - transform.position).magnitude;
            transform.position = grounded;

            if (spell.pullStrength > 0f && Time.time >= nextScan)
            {
                nextScan = Time.time + 0.1f;
                PullTowards(transform.position, spell.pullRadius, spell.pullStrength, heading * spell.RunSpeed * 0.6f);
            }

            if (spell.eruptions)
            {
                if ((transform.position - lastDropAt).magnitude >= spell.spacing) Erupt(transform.position);
            }
            else if (Time.time >= nextHit)
            {
                nextHit = Time.time + 0.1f;
                float radius = RunnerRadius;
                GatherCapsule(transform.position + Vector3.up * radius * 0.5f, transform.position + Vector3.up * RunnerHeight, radius, found);
                foreach (GameObject character in found)
                    if (!hitTimes.TryGetValue(character, out float last) || Time.time - last >= spell.hitInterval)
                        Strike(character, damage, transform.position);
            }

            if (!spell.eruptions && spell.patchSeconds > 0f && (transform.position - lastDropAt).magnitude >= spell.spacing)
            {
                lastDropAt = transform.position;
                DropPatch(transform.position, spell.radius);
            }
        }

        // One burst out of the ground: everything within the runner's radius is hit once by it.
        private void Erupt(Vector3 point)
        {
            lastDropAt = point;
            float radius = RunnerRadius;
            Gather(point + Vector3.up * 0.8f, radius, found);
            foreach (GameObject character in found) Strike(character, damage, point - heading);
            PlayImpact(point, radius / 1.2f);
            if (spell.patchSeconds > 0f) DropPatch(point, radius);
        }

        // ─── Projectile ─────────────────────────────────────────────────────────────────────────────────────────

        private void TickProjectile(float delta)
        {
            Vector3 from = transform.position;
            Vector3 to;
            if (spell.lob)
            {
                float t = Mathf.Clamp01(age / spell.lifetime);
                float arc = Mathf.Max(2f, (end - start).magnitude * 0.35f);
                to = Vector3.Lerp(start, end, t) + Vector3.up * (arc * 4f * t * (1f - t));
                if (Blocked(from, to, out Vector3 wall)) { Land(wall); return; }
                Face(to - from);
                transform.position = to;
                if (t >= 1f) Land(end);
                return;
            }

            if (spell.homing && Time.time >= nextSteer)
            {
                nextSteer = Time.time + 0.15f;
                chase = Nearest(transform.position, spell.range);
            }
            if (spell.homing && chase != null)
            {
                Vector3 want = chase.GetComponent<InventoryStatusReceiver>() is InventoryStatusReceiver receiver ? receiver.BodyCentre : chase.transform.position + Vector3.up * CharacterHeight;
                heading = Vector3.RotateTowards(heading, (want - transform.position).normalized, Mathf.Deg2Rad * 540f * delta, 0f);
            }
            to = from + heading * (spell.speed * delta);
            if (Blocked(from, to, out Vector3 hitWall)) { Land(hitWall); return; }
            Face(heading);
            transform.position = to;
            travelled += spell.speed * delta;

            Gather(to, spell.radius, found);
            foreach (GameObject character in found)
            {
                if (hitOnce.Contains(character)) continue;
                if (!Strike(character, damage, from)) continue;
                PlayImpact(character.transform.position + Vector3.up * CharacterHeight);
                if (hitOnce.Count >= Mathf.Max(1, spell.count)) { Land(to); return; }
            }
            if (travelled >= spell.range || age >= Mathf.Max(spell.lifetime, spell.range / spell.speed + 0.5f)) Land(to);
        }

        // The nearest character within reach that it hasn't hit yet.
        private GameObject Nearest(Vector3 point, float reach)
        {
            Gather(point, reach, found);
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (GameObject character in found)
            {
                if (hitOnce.Contains(character)) continue;
                float distance = (character.transform.position - point).sqrMagnitude;
                if (distance < bestDistance) { best = character; bestDistance = distance; }
            }
            return best;
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction.normalized);
        }

        // It lands (or hits a wall, or reached its last target): the end blast, the impact and the patch.
        private void Land(Vector3 point)
        {
            transform.position = point;
            Vector3 ground = Ground(point, out Vector3 grounded) ? grounded : point;
            Blast(point);
            if (spell.endBlastPercent <= 0f) PlayImpact(point);
            if (spell.patchSeconds > 0f) DropPatch(ground, spell.endBlastRadius * 0.7f);
            Fade();
        }

        // The end blast: everything within its radius is hit once more, for its own damage.
        private void Blast(Vector3 point)
        {
            if (spell.endBlastPercent <= 0f) return;
            float amount = context.WeaponDamage > 0f ? context.WeaponDamage * spell.endBlastPercent / 100f : spell.flatDamage * spell.endBlastPercent / Mathf.Max(1f, spell.damagePercent);
            Gather(point + Vector3.up * 0.5f, spell.endBlastRadius, found);
            foreach (GameObject character in found) Strike(character, amount, point);
            PlayImpact(point, spell.endBlastRadius / 1.5f);
        }

        // ─── Nova ───────────────────────────────────────────────────────────────────────────────────────────────

        private float NovaRadius => spell.radius * (context.When == InventorySpellWhen.OnLand ? 1f + Mathf.Clamp01(context.Strength) : 1f);

        private void TickNova()
        {
            float t = Mathf.Clamp01(age / spell.lifetime);
            float radius = Mathf.Lerp(0.4f, NovaRadius, t);
            Gather(transform.position + Vector3.up * 0.9f, radius, found);
            foreach (GameObject character in found)
                if (!hitOnce.Contains(character)) Strike(character, damage, transform.position);
            if (t >= 1f) Fade();
        }

        // ─── Zone ───────────────────────────────────────────────────────────────────────────────────────────────

        private void TickZone()
        {
            if (spell.pullStrength > 0f && Time.time >= nextScan)
            {
                nextScan = Time.time + 0.1f;
                PullTowards(transform.position, spell.pullRadius, spell.pullStrength, Vector3.zero);
            }
            if (Time.time >= nextHit)
            {
                nextHit = Time.time + spell.hitInterval;
                Gather(transform.position + Vector3.up * 0.9f, spell.radius, found);
                foreach (GameObject character in found) Strike(character, damage, transform.position);
                if (spell.casterEffectsWhileInside && Caster != null)
                {
                    Vector3 offset = Caster.transform.position - transform.position;
                    offset.y = 0f;
                    if (offset.magnitude <= spell.radius)
                        foreach (InventoryStatusEffectApplication application in spell.CasterEffects)
                            if (application?.effect != null) InventoryStatusEffects.Apply(Caster, application, source);
                }
            }
            if (age >= spell.lifetime)
            {
                Blast(transform.position);
                Fade();
            }
        }

        // ─── Sky strike ─────────────────────────────────────────────────────────────────────────────────────────

        private void PlanStrikes()
        {
            int count = Mathf.Max(1, spell.count);
            if (spell.strikeNearest)
            {
                Gather(context.Origin + Vector3.up, spell.range, found);
                found.Sort((a, b) => (a.transform.position - context.Origin).sqrMagnitude.CompareTo((b.transform.position - context.Origin).sqrMagnitude));
                for (int i = 0; i < found.Count && i < count; i++)
                    strikes.Add((found[i].transform.position, found[i], spell.delay + i * 0.15f));
                if (strikes.Count == 0) Running = false; // nobody to strike
                return;
            }
            float span = Mathf.Max(0f, spell.lifetime - spell.delay);
            for (int i = 0; i < count; i++)
            {
                Vector2 spot = Random.insideUnitCircle * spell.range;
                Vector3 point = context.Origin + new Vector3(spot.x, 0f, spot.y);
                if (Ground(point, out Vector3 grounded)) point = grounded;
                strikes.Add((point, null, spell.delay + span * i / count));
            }
        }

        private void TickSkyStrike()
        {
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                (Vector3 point, GameObject target, float at) = strikes[i];
                if (age < at) continue;
                strikes.RemoveAt(i);
                if (target != null)
                {
                    InventoryStatusReceiver receiver = target.GetComponent<InventoryStatusReceiver>();
                    if (receiver != null && receiver.IsDead) continue;
                    point = target.transform.position;
                    Vector3 body = receiver != null ? receiver.BodyCentre : point + Vector3.up * CharacterHeight;
                    if (InventoryStatusParticles.Instance != null)
                        InventoryStatusParticles.Instance.PlayBolt(body + Vector3.up * 12f + Random.insideUnitSphere, body, BoltColour(), InventoryBoltStyle.Sky);
                }
                Gather(point + Vector3.up * 0.8f, spell.radius, found);
                if (target != null && !found.Contains(target)) found.Add(target);
                foreach (GameObject character in found) Strike(character, damage, point);
                PlayImpact(point);
            }
            if (strikes.Count == 0 && age >= spell.delay) Fade();
        }

        // A bolt takes the colour of the first effect it applies (Shocked is yellow), else white.
        private Color BoltColour()
        {
            foreach (InventoryStatusEffectApplication application in spell.OnHitEffects)
                if (application?.effect != null) return application.effect.Color;
            return Color.white;
        }

        // ─── Echo ───────────────────────────────────────────────────────────────────────────────────────────────

        private void TickEcho()
        {
            GameObject target = context.Target;
            if (target == null) { Fade(); return; }
            transform.position = target.transform.position;
            if (age < spell.delay) return;
            Strike(target, damage, Caster != null ? Caster.transform.position : transform.position);
            PlayImpact(target.transform.position + Vector3.up * CharacterHeight);
            Fade();
        }

        // ─── Orbit ──────────────────────────────────────────────────────────────────────────────────────────────

        private void TickOrbit(float delta)
        {
            if (age >= spell.lifetime) { Fade(); return; }
            Vector3 centre = Caster.transform.position + Vector3.up * CharacterHeight;
            transform.position = Caster.transform.position;
            bool any = false;
            for (int i = 0; i < orbs.Count; i++)
            {
                if (!orbs[i]) continue;
                any = true;
                float angle = (age * OrbitDegreesPerSecond + i * 360f / orbs.Count) * Mathf.Deg2Rad;
                Vector3 point = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * OrbitRadius;
                if (i < looks.Count && looks[i] != null) looks[i].transform.position = point;
                Gather(point, spell.radius, found);
                foreach (GameObject character in found)
                {
                    if (!Strike(character, damage, centre)) continue;
                    orbs[i] = false;
                    PlayImpact(point);
                    HideLook(i);
                    break;
                }
            }
            if (!any) Fade();
        }

        // ─── Trail ──────────────────────────────────────────────────────────────────────────────────────────────

        private void TickTrail()
        {
            if (age > 0.2f && !InventorySpellCaster.IsHeld(Caster, context.When) || age > MaxTrailSeconds) { Fade(); return; }
            transform.position = Caster.transform.position;
            Vector3 here = Caster.transform.position;
            if ((here - lastDropAt).magnitude < spell.spacing) return;
            if (!Ground(here, out Vector3 grounded)) return;
            lastDropAt = here;
            DropPatch(grounded, spell.radius);
            while (patches.Count > Mathf.Max(1, spell.count)) ExpirePatch(0);
        }

        // ─── Patches ────────────────────────────────────────────────────────────────────────────────────────────

        private sealed class Patch
        {
            public Vector3 Point;
            public float Radius;
            public float Until;
            public float NextTick;
            public GameObject Look;
        }

        private readonly List<Patch> patches = new List<Patch>();
        private readonly List<GameObject> spareLooks = new List<GameObject>();
        private readonly List<GameObject> inPatch = new List<GameObject>();

        // A burning patch on the ground: hits everything inside each hit interval for the spell's damage, until it burns out.
        private void DropPatch(Vector3 point, float radius)
        {
            var patch = new Patch { Point = point, Radius = Mathf.Max(0.3f, radius), Until = Time.time + spell.patchSeconds, NextTick = Time.time + 0.1f };
            if (spell.patchLook != null)
            {
                GameObject look = null;
                while (spareLooks.Count > 0 && look == null)
                {
                    look = spareLooks[spareLooks.Count - 1];
                    spareLooks.RemoveAt(spareLooks.Count - 1);
                }
                if (look == null) look = Instantiate(spell.patchLook);
                look.transform.SetPositionAndRotation(point, Quaternion.identity);
                look.transform.localScale = Vector3.one * (patch.Radius / 1.2f);
                look.SetActive(true);
                foreach (ParticleSystem system in look.GetComponentsInChildren<ParticleSystem>(true))
                {
                    system.Clear(true);
                    system.Play(true);
                }
                patch.Look = look;
            }
            patches.Add(patch);
        }

        private void TickPatches()
        {
            for (int i = patches.Count - 1; i >= 0; i--)
            {
                Patch patch = patches[i];
                if (Time.time >= patch.Until) { ExpirePatch(i); continue; }
                if (Time.time < patch.NextTick) continue;
                patch.NextTick = Time.time + spell.hitInterval;
                if (Caster == null) continue;
                Gather(patch.Point + Vector3.up * 0.6f, patch.Radius, inPatch);
                // Overlapping patches (and the spell itself) share one hit timer per target, so standing in three patches
                // burns no faster than standing in one; a patch burns for half the spell's damage.
                foreach (GameObject character in inPatch)
                    if (!hitTimes.TryGetValue(character, out float last) || Time.time - last >= spell.hitInterval)
                        Strike(character, spell.kind == InventorySpellKind.Trail ? damage : damage * PatchDamage, patch.Point);
            }
        }

        private void ExpirePatch(int index)
        {
            Patch patch = patches[index];
            patches.RemoveAt(index);
            if (patch.Look == null) return;
            lingerUntil = Mathf.Max(lingerUntil, Time.time + 0.9f); // its look winds down before this object can be pooled
            foreach (ParticleSystem system in patch.Look.GetComponentsInChildren<ParticleSystem>(true))
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            StartCoroutineSafe(patch.Look);
        }

        // Gives a stopped patch look a moment to wind down, then keeps it for the next patch.
        private void StartCoroutineSafe(GameObject look)
        {
            if (isActiveAndEnabled) StartCoroutine(Retire(look));
            else { look.SetActive(false); spareLooks.Add(look); }
        }

        private System.Collections.IEnumerator Retire(GameObject look)
        {
            yield return new WaitForSeconds(0.8f);
            if (look == null) yield break;
            look.SetActive(false);
            spareLooks.Add(look);
        }

        private void ClearPatches()
        {
            foreach (Patch patch in patches)
                if (patch.Look != null) { patch.Look.SetActive(false); spareLooks.Add(patch.Look); }
            patches.Clear();
        }

        private void OnDestroy()
        {
            foreach (GameObject look in spareLooks) if (look != null) Destroy(look);
            foreach (Patch patch in patches) if (patch.Look != null) Destroy(patch.Look);
        }
    }
}
