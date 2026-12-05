using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The one way to apply a status effect to anything: items, traps, and scripts all call <see cref="Apply"/>. It finds
    /// the object's receiver, or adds one (so enemies need no setup), then applies the effect.
    /// </summary>
    public static class InventoryStatusEffects
    {
        private static readonly List<Func<GameObject, GameObject>> rootResolvers = new List<Func<GameObject, GameObject>>();

        /// <summary>Raised when a receiver is added automatically, so integrations can add their target adapter.</summary>
        public static event Action<InventoryStatusReceiver> ReceiverCreated;

        /// <summary>
        /// Integrations tell the system which object is "the character" for a hit collider (for example the Malbers
        /// character root). The first resolver that answers wins; otherwise the hit Rigidbody's object is used.
        /// </summary>
        public static void AddRootResolver(Func<GameObject, GameObject> resolver)
        {
            if (resolver != null && !rootResolvers.Contains(resolver)) rootResolvers.Add(resolver);
        }

        /// <summary>The object a hit on <paramref name="target"/> belongs to.</summary>
        public static GameObject ResolveRoot(GameObject target)
        {
            if (target == null) return null;
            InventoryStatusReceiver existing = target.GetComponentInParent<InventoryStatusReceiver>();
            if (existing != null) return existing.gameObject;
            foreach (Func<GameObject, GameObject> resolver in rootResolvers)
            {
                GameObject root = resolver(target);
                if (root != null) return root;
            }
            Rigidbody body = target.GetComponentInParent<Rigidbody>();
            return body != null ? body.gameObject : target;
        }

        /// <summary>The receiver for <paramref name="target"/>'s character, added if it has none.</summary>
        public static InventoryStatusReceiver GetOrAddReceiver(GameObject target)
        {
            GameObject root = ResolveRoot(target);
            if (root == null) return null;
            InventoryStatusReceiver receiver = root.GetComponent<InventoryStatusReceiver>();
            if (receiver != null) return receiver;
            receiver = root.AddComponent<InventoryStatusReceiver>();
            ReceiverCreated?.Invoke(receiver);
            receiver.RefreshTargets();
            return receiver;
        }

        /// <summary>Applies one effect to whatever <paramref name="target"/> belongs to.</summary>
        public static InventoryStatusApplyResult Apply(GameObject target, InventoryStatusEffectApplication application, string source = null) =>
            Apply(target, application, source, null);

        /// <summary>Applies an effect from a hit that landed at <paramref name="hitPoint"/> (its burst plays there).</summary>
        public static InventoryStatusApplyResult Apply(GameObject target, InventoryStatusEffectApplication application, string source,
            Vector3? hitPoint)
        {
            if (target == null || application?.effect == null) return InventoryStatusApplyResult.Invalid;
            InventoryStatusReceiver receiver = GetOrAddReceiver(target);
            return receiver != null ? receiver.Apply(application, source, -1f, hitPoint) : InventoryStatusApplyResult.Invalid;
        }

        /// <summary>Applies every effect in a list (for example an item's On Hit Effects).</summary>
        public static void ApplyAll(GameObject target, IEnumerable<InventoryStatusEffectApplication> applications, string source = null) =>
            ApplyAll(target, applications, source, null);

        /// <summary>Applies every effect in a list from a hit that landed at <paramref name="hitPoint"/>.</summary>
        public static void ApplyAll(GameObject target, IEnumerable<InventoryStatusEffectApplication> applications, string source, Vector3? hitPoint)
        {
            if (target == null || applications == null) return;
            foreach (InventoryStatusEffectApplication application in applications)
                if (application?.effect != null) Apply(target, application, source, hitPoint);
        }

        /// <summary>Applies an effect from <paramref name="attacker"/> (who gets kill credit for its damage).</summary>
        public static InventoryStatusApplyResult Apply(GameObject target, InventoryStatusEffectApplication application, string source,
            Vector3? hitPoint, GameObject attacker)
        {
            if (target == null || application?.effect == null) return InventoryStatusApplyResult.Invalid;
            InventoryStatusReceiver receiver = GetOrAddReceiver(target);
            return receiver != null ? receiver.Apply(application, source, -1f, hitPoint, attacker) : InventoryStatusApplyResult.Invalid;
        }

        // ─── Addendum C: hits, chains, areas, reactions ─────────────────────────────────────────────────────────

        private static InventoryStatusEffectCatalog reactionCatalog;

        /// <summary>Raised when any receiver dies: the receiver, and who gets the kill (or null).</summary>
        public static event Action<InventoryStatusReceiver, GameObject> Died;

        /// <summary>Raised when a reaction happens on any receiver.</summary>
        public static event Action<InventoryStatusReceiver, InventoryStatusReaction> Reacted;

        /// <summary>Raised when an effect jumps from one target to another (a chain or a spread): from, to, the effect.</summary>
        public static event Action<Vector3, Vector3, InventoryStatusEffectDefinition> Jumped;

        /// <summary>Raised when a guard changed a hit on any receiver (absorbed, evaded, taken from another stat, death cheated).</summary>
        public static event Action<InventoryStatusReceiver, InventoryGuardReport> Guarded;

        internal static void RaiseGuarded(InventoryStatusReceiver receiver, InventoryGuardReport report) => Guarded?.Invoke(receiver, report);
        internal static void RaiseDied(InventoryStatusReceiver receiver, GameObject killer) => Died?.Invoke(receiver, killer);
        internal static void RaiseReacted(InventoryStatusReceiver receiver, InventoryStatusReaction reaction) => Reacted?.Invoke(receiver, reaction);

        /// <summary>Uses this catalog's reactions (otherwise the player's status catalog is used).</summary>
        public static void SetReactionCatalog(InventoryStatusEffectCatalog catalog) => reactionCatalog = catalog;

        /// <summary>The reactions in play: the catalog set with <see cref="SetReactionCatalog"/>, else the player's status catalog.</summary>
        public static IReadOnlyList<InventoryStatusReaction> Reactions
        {
            get
            {
                if (reactionCatalog != null) return reactionCatalog.Reactions;
                InventoryStatusReceiver player = InventoryStatusReceiver.Player;
                if (player != null && player.Catalog != null) return player.Catalog.Reactions;
                foreach (InventoryStatusReceiver receiver in InventoryStatusReceiver.All)
                    if (receiver != null && receiver.Catalog != null) return receiver.Catalog.Reactions;
                return Array.Empty<InventoryStatusReaction>();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            reactionCatalog = null;
            Died = null;
            Reacted = null;
            Jumped = null;
            Guarded = null;
        }

        /// <summary>
        /// The character <paramref name="target"/> belongs to (it has a receiver, or an integration recognises it), or null
        /// for scenery. Chains and spreads only land on characters.
        /// </summary>
        public static GameObject ResolveCharacter(GameObject target)
        {
            if (target == null) return null;
            InventoryStatusReceiver existing = target.GetComponentInParent<InventoryStatusReceiver>();
            if (existing != null) return existing.gameObject;
            foreach (Func<GameObject, GameObject> resolver in rootResolvers)
            {
                GameObject root = resolver(target);
                if (root != null) return root;
            }
            return null;
        }

        /// <summary>
        /// One real hit, in one place: applies the item's and enchantment's on-hit effects (and their chain), deals bonus
        /// damage, tells the attacker (Lifesteal, "when I hit" triggers, effects that end after hits dealt) and the target
        /// (effects that end after hits taken, "when struck" triggers, weapon-hit reactions), and remembers the attacker for
        /// kill credit. The Malbers adapter calls it for melee and arrows; call it from your own damage code too.
        /// </summary>
        public static void ReportHit(InventoryHitReport report)
        {
            if (report.Target == null) return;
            GameObject target = ResolveCharacter(report.Target) ?? ResolveRoot(report.Target);
            if (target == null || report.Attacker != null && target == report.Attacker) return;
            string source = string.IsNullOrEmpty(report.InstanceId) ? "hit" : report.InstanceId;

            // 1. On-hit effects, and the chain to others nearby.
            int chain = report.ChainTargets;
            foreach (InventoryStatusEffectApplication application in report.OnHitEffects)
            {
                if (application?.effect == null) continue;
                InventoryStatusApplyResult result = Apply(target, application, source, report.Point, report.Attacker);
                bool landed = result == InventoryStatusApplyResult.Applied || result == InventoryStatusApplyResult.Refreshed ||
                              result == InventoryStatusApplyResult.Stacked || result == InventoryStatusApplyResult.Reacted;
                if (landed && chain > 0)
                    ApplyNearby(target, target.transform.position, report.ChainRadius, chain,
                        new InventoryStatusEffectApplication(application.effect, 1f, application.durationOverride, application.stacks),
                        source, report.Attacker, report.Attacker);
            }

            InventoryStatusReceiver attackerReceiver = report.Attacker != null ? report.Attacker.GetComponent<InventoryStatusReceiver>() : null;
            InventoryStatusReceiver targetReceiver = target.GetComponent<InventoryStatusReceiver>();

            // 2. Bonus damage against some targets (a percent of this hit).
            float bonus = 0f;
            float health = -2f;
            foreach (InventoryBonusDamage rule in report.BonusDamage)
            {
                if (rule == null) continue;
                if (rule.condition == InventoryBonusDamageCondition.TargetHealthBelow)
                {
                    if (targetReceiver == null) targetReceiver = GetOrAddReceiver(target);
                    if (health < -1f) health = targetReceiver != null ? targetReceiver.StatFraction("Health") : -1f;
                }
                if (rule.Applies(targetReceiver, health)) bonus += rule.percent;
            }
            if (bonus > 0f && report.Damage > 0f)
            {
                if (targetReceiver == null) targetReceiver = GetOrAddReceiver(target);
                if (targetReceiver != null) targetReceiver.TakeDamage(report.Damage * bonus / 100f, report.DamageType, report.Attacker, source);
            }

            // 3. The attacker, then 4. the target.
            if (attackerReceiver != null) attackerReceiver.NotifyHitDealt(report);
            if (targetReceiver == null && attackerReceiver != null && WantsKills(attackerReceiver)) targetReceiver = GetOrAddReceiver(target);
            if (targetReceiver != null)
            {
                if (report.Attacker != null) targetReceiver.RememberAttacker(report.Attacker);
                if (!targetReceiver.ReportsOwnHits) targetReceiver.NotifyStruck(report.Attacker, report.Point);
            }
        }

        private static bool WantsKills(InventoryStatusReceiver receiver)
        {
            foreach ((InventoryStatusTrigger trigger, string _, InventoryItemDefinition _) in receiver.AllTriggers())
                if (trigger.when == InventoryStatusTriggerWhen.IKillSomething) return true;
            foreach ((InventoryEnchantmentDefinition enchantment, InventoryItemDefinition _) in receiver.EquippedSpells())
                if (enchantment.Spell.when == InventorySpellWhen.OnKill) return true; // On kill spells need the kill credited too
            return false;
        }

        private static readonly Collider[] overlap = new Collider[64];
        private static readonly List<(GameObject Root, float Distance)> nearby = new List<(GameObject, float)>();

        /// <summary>
        /// Applies an effect to up to <paramref name="count"/> characters within <paramref name="radius"/> of
        /// <paramref name="center"/>, nearest first. Never <paramref name="origin"/>, <paramref name="exclude"/> or the
        /// attacker, and never the player when the player is the source. Returns how many it reached. Used by chains and
        /// spreads; these never chain again.
        /// </summary>
        public static int ApplyNearby(GameObject origin, Vector3 center, float radius, int count, InventoryStatusEffectApplication application,
            string source, GameObject attacker, GameObject exclude)
        {
            if (count <= 0 || application?.effect == null || radius <= 0f) return 0;
            GameObject player = InventoryStatusReceiver.Player != null ? InventoryStatusReceiver.Player.gameObject : null;
            bool playerIsSource = player != null && (attacker == player || exclude == player);
            nearby.Clear();
            int hits = Physics.OverlapSphereNonAlloc(center, radius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                GameObject root = ResolveCharacter(overlap[i] != null ? overlap[i].gameObject : null);
                if (root == null || root == origin || root == exclude || root == attacker || playerIsSource && root == player) continue;
                bool seen = false;
                foreach ((GameObject Root, float Distance) value in nearby) if (value.Root == root) { seen = true; break; }
                if (seen) continue;
                InventoryStatusReceiver already = root.GetComponent<InventoryStatusReceiver>();
                if (already != null && already.IsDead) continue;
                nearby.Add((root, (root.transform.position - center).sqrMagnitude));
            }
            nearby.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            int reached = 0;
            InventoryStatusReceiver from = origin != null ? origin.GetComponent<InventoryStatusReceiver>() : null;
            Vector3 start = from != null ? from.BodyCentre : center;
            var picked = new List<GameObject>();
            foreach ((GameObject Root, float Distance) value in nearby) picked.Add(value.Root);
            foreach (GameObject root in picked)
            {
                if (reached >= count) break;
                InventoryStatusReceiver receiver = GetOrAddReceiver(root);
                if (receiver == null) continue;
                InventoryStatusApplyResult result = receiver.Apply(application, source, -1f, null, attacker);
                if (result == InventoryStatusApplyResult.Immune || result == InventoryStatusApplyResult.Missed || result == InventoryStatusApplyResult.Invalid) continue;
                reached++;
                Vector3 end = receiver.BodyCentre;
                Jumped?.Invoke(start, end, application.effect);
                if (Application.isPlaying && InventoryStatusParticles.Instance != null)
                    InventoryStatusParticles.Instance.PlayArc(start, end, application.effect.Color, (reached - 1) * 0.05f); // the chain reaches one target after another
            }
            return reached;
        }

        /// <summary>
        /// Leaves a reaction's area at <paramref name="position"/>: a short-lived zone applying its effects to anyone inside
        /// (the player too), with its look, removed after the reaction's seconds.
        /// </summary>
        public static GameObject LeaveArea(InventoryStatusReaction reaction, Vector3 position, GameObject attacker)
        {
            if (reaction == null || !reaction.LeavesArea || !Application.isPlaying) return null;
            var area = new GameObject(reaction.DisplayName + " (Area)");
            area.transform.position = position;
            var body = area.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var sphere = area.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = reaction.AreaRadius;
            var zone = area.AddComponent<InventoryStatusEffectZone>();
            zone.Configure(reaction.AreaEffects, 1f);
            if (reaction.AreaEffect != null)
            {
                GameObject look = UnityEngine.Object.Instantiate(reaction.AreaEffect, area.transform);
                look.transform.localPosition = Vector3.zero;
                float scale = reaction.AreaRadius / 2f; // the shipped cloud is about 4 m across
                look.transform.localScale = new Vector3(scale, 1f, scale);
            }
            UnityEngine.Object.Destroy(area, reaction.AreaSeconds);
            return area;
        }
    }

    /// <summary>
    /// Sizes an effect's particle emitters to the object it sits on (a blade, a body). A Box emitter fills the object's
    /// bounds (the classic look). A Box Shell emitter (the toon look) emits from the object's surface: from its mesh when
    /// the mesh can be read, otherwise from the shell of its bounds.
    /// </summary>
    public static class InventoryEffectFitter
    {
        public static void FitToRenderers(GameObject effect, GameObject target)
        {
            if (effect == null || target == null) return;
            Bounds? local = null;
            Transform frame = effect.transform;
            Renderer surface = null;
            float surfaceSize = 0f;
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            // A character is measured by its skinned body only: props and effect meshes it carries (an Animal Controller
            // slash, a glider, an umbrella, spare weapons) would make the effect far bigger than the body.
            bool character = false;
            foreach (Renderer renderer in renderers)
                if (renderer is SkinnedMeshRenderer && Showing(renderer, frame)) { character = true; break; }
            foreach (Renderer renderer in renderers)
            {
                if (!Showing(renderer, frame)) continue;
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                if (character && !(renderer is SkinnedMeshRenderer)) continue;
                float size = renderer.bounds.size.sqrMagnitude;
                if (size > surfaceSize && Readable(renderer)) { surface = renderer; surfaceSize = size; }
                Bounds world = renderer.bounds;
                Vector3 min = world.min, max = world.max;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                    Vector3 point = frame.InverseTransformPoint(corner);
                    if (local == null) local = new Bounds(point, Vector3.zero);
                    else { Bounds grow = local.Value; grow.Encapsulate(point); local = grow; }
                }
            }

            if (local == null) return;
            foreach (ParticleSystem system in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.ShapeModule shape = system.shape;
                bool shell = IsShell(shape.shapeType);
                if (shape.shapeType != ParticleSystemShapeType.Box && !shell) continue;
                if (shell && surface != null)
                {
                    OnSurface(shape, surface, system.main.startSize.constantMax * 0.45f);
                    continue;
                }
                shape.position = system.transform == frame ? local.Value.center : system.transform.InverseTransformPoint(frame.TransformPoint(local.Value.center));
                shape.scale = Vector3.Max(local.Value.size, Vector3.one * 0.02f);
            }
        }

        // Showing now (hidden extras are left out) and not part of the effect itself.
        private static bool Showing(Renderer renderer, Transform effect) =>
            renderer != null && !(renderer is ParticleSystemRenderer) && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.transform.IsChildOf(effect);

#pragma warning disable 618 // BoxShell is how a box's surface is chosen from code
        private static bool IsShell(ParticleSystemShapeType type) => type == ParticleSystemShapeType.BoxShell;
#pragma warning restore 618

        /// <summary>The emitter that uses a renderer's mesh surface (it must be readable).</summary>
        private static void OnSurface(ParticleSystem.ShapeModule shape, Renderer surface, float lift)
        {
            // Lifted off the surface by about half a particle, so shapes sit on the outside instead of half inside.
            shape.normalOffset = lift;
            shape.useMeshColors = false; // the effect keeps its own colours, not the body material's
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = Vector3.one;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            if (surface is SkinnedMeshRenderer skinned)
            {
                shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
                shape.skinnedMeshRenderer = skinned;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.MeshRenderer;
                shape.meshRenderer = (MeshRenderer)surface;
            }
        }

        private static bool Readable(Renderer renderer)
        {
            Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            return mesh != null && mesh.isReadable && mesh.vertexCount > 0;
        }
    }
}
