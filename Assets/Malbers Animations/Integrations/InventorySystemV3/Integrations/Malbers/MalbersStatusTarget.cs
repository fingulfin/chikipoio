using System.Collections.Generic;
using MalbersAnimations.Controller;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Applies status effects to a Malbers character or damageable. Speed changes use the animal's Time Multiplier (movement
    /// and animation together); Root and Stun lock movement and input; damage taken uses the damageable's multiplier; damage
    /// dealt goes through the inventory stat receiver; regeneration scales the Malbers stat's regen rate; and damage over
    /// time lowers the stat and raises the damageable's damage event with the effect's Element, so Malbers floating
    /// numbers show it in that colour. On the player it also bends movement input (Dizzy reverses it, Drunk makes it
    /// drift) by writing the animal's input each frame from the input source's own value, and tells the receiver about
    /// hits so Lose Grip effects can work. Everything it changes is put back exactly when the effects end.
    /// It also reports real hits (with the attacker) and deaths to the receiver, says how full a stat is, scales stat
    /// maximums and healing, and, while a shield, evasion, Damage To Stat or a cheat-death trigger is active, takes over
    /// the damage of each hit (the damageable's multiplier is held at 0 and the hit is applied here, after the guards).
    /// Added automatically with the status receiver; no setup is needed.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)] // After the input has written this frame's movement, before the animal reads it.
    [AddComponentMenu("Malbers/Inventory V3/Malbers Status Target")]
    public sealed class MalbersStatusTarget : MonoBehaviour, IInventoryStatusTarget, IInventoryStatusVitals
    {
        private MAnimal animal;
        private Stats stats;
        private MDamageable damageable;
        private MalbersInventoryStatReceiver combat;
        private MalbersInventoryPlayerBridge playerBridge;
        private InventoryStatusReceiver receiver;
        private IInputSource input;
        private bool found;
        private bool listening;
        private bool inTick;

        private bool reverseInput;
        private float inputDrift;
        private bool steering;
        // Drunk: now and then a stagger shoves movement sideways for a moment.
        private float nextStagger = -1f;
        private float staggerEnds;
        private float staggerSide;

        private float appliedMove = 1f;
        private float appliedTaken = 1f;
        private bool lockedMovement;
        private bool lockedInput;
        private readonly Dictionary<Stat, float> regenOriginal = new Dictionary<Stat, float>();
        private readonly Dictionary<Stat, float> maxOriginal = new Dictionary<Stat, float>();
        // Guarding: the damageables' own multipliers (without status changes) while they are held at 0.
        private readonly Dictionary<MDamageable, float> guardBase = new Dictionary<MDamageable, float>();
        private readonly List<MDamageable> hitBoxes = new List<MDamageable>();
        private bool guarding;
        private float healingMultiplier = 1f;

        /// <summary>True while it is taking over each hit's damage for the guards.</summary>
        public bool Guarding => guarding;

        public float AppliedMoveMultiplier => appliedMove;
        public bool HoldsMovementLock => lockedMovement;
        public bool HoldsInputLock => lockedInput;
        /// <summary>True while it is bending the player's movement input (Dizzy, Drunk).</summary>
        public bool SteeringInput => steering;

        private void Find()
        {
            if (found) return;
            found = true;
            animal = GetComponentInParent<MAnimal>();
            stats = GetComponentInChildren<Stats>(true);
            if (stats == null) stats = GetComponentInParent<Stats>();
            damageable = GetComponent<MDamageable>();
            if (damageable == null) damageable = GetComponentInChildren<MDamageable>(true);
            combat = GetComponentInChildren<MalbersInventoryStatReceiver>(true);
            playerBridge = GetComponentInParent<MalbersInventoryPlayerBridge>();
            receiver = GetComponent<InventoryStatusReceiver>();
            input = animal != null ? animal.GetComponent<IInputSource>() : null;
            Listen(true);
        }

        private void OnEnable()
        {
            if (found) Listen(true);
        }

        // Listen from the start, so the first hit is already seen (hits matter before any effect lands).
        private void Start() => Find();

        private void Listen(bool on)
        {
            if (damageable == null || damageable.events == null || damageable.events.OnReceivingDamage == null || listening == on) return;
            if (on)
            {
                damageable.events.OnReceivingDamage.AddListener(HandleDamage);
                damageable.events.OnDamager?.AddListener(HandleDamager);
                damageable.events.OnStatEmpty?.AddListener(HandleStatEmpty);
            }
            else
            {
                damageable.events.OnReceivingDamage.RemoveListener(HandleDamage);
                damageable.events.OnDamager?.RemoveListener(HandleDamager);
                damageable.events.OnStatEmpty?.RemoveListener(HandleStatEmpty);
            }
            listening = on;
            if (receiver != null) receiver.ReportsOwnHits = on;
        }

        // A real hit (not this target's own damage over time). Malbers raises this before it changes the stat, so while
        // guarding (the multiplier held at 0) the hit's damage is worked out and applied here, after the guards.
        private void HandleDamage(float amount)
        {
            if (inTick || receiver == null) return;
            if (guarding) GuardHit();
            else if (amount > 0f && receiver.IsPlayer) receiver.NotifyHitTaken();
        }

        private void GuardHit()
        {
            MDamageable owner = damageable.Root != null ? damageable.Root : damageable;
            DamageData last = owner.LastDamage;
            if (last.Missed || last.stat.ID == null) return;
            float raw = Mathf.Abs(last.stat.Value);
            if (raw <= 0f) return;
            float baseMultiplier = guardBase.TryGetValue(damageable, out float stored) ? stored : 1f;
            float amount = last.Pure ? raw : raw * baseMultiplier * appliedTaken;
            string type = last.Element.element != null ? MalbersDamageTypeMap.TypeOf(last.Element.element) : string.Empty;
            float health = receiver.AbsorbDamage(amount, type, true, out float toOther);
            if (toOther > 0f && stats != null)
            {
                IMStat other = stats.Stat_Get(receiver.Totals.DamageToStatId);
                if (other != null) other.SetValue(other.Value - toOther);
                else health += toOther;
            }
            IMStat target = stats != null ? stats.Stat_Get(last.stat.ID) : null;
            if (target == null || health <= 0f) { NotifyAfterHit(); return; }
            if (health >= target.Value - target.MinValue && receiver.Totals.CanCheatDeath && receiver.TryCheatDeath())
                health = Mathf.Max(0f, target.Value - target.MinValue - 1f);
            target.SetValue(target.Value - health);
            // Show the number Malbers held back (its own event said 0, which its floating numbers skip).
            inTick = true;
            try { damageable.events.OnReceivingDamage.Invoke(health); }
            finally { inTick = false; }
            if (receiver.IsPlayer) receiver.NotifyHitTaken();
            NotifyAfterHit();
        }

        private void NotifyAfterHit()
        {
            if (stats == null) return;
            IMStat health = stats.Stat_Get("Health");
            if (health != null && health.Value <= health.MinValue) receiver.NotifyDied();
        }

        // Malbers names who hit (an arrow's damager is resolved to whoever shot it when it says so).
        private void HandleDamager(GameObject damager)
        {
            if (receiver == null || inTick) return;
            GameObject attacker = damager != null ? InventoryStatusEffects.ResolveCharacter(damager) ?? MalbersArrowOwner(damager) : null;
            if (attacker == gameObject) attacker = null;
            MDamageable owner = damageable != null && damageable.Root != null ? damageable.Root : damageable;
            Vector3? point = owner != null ? owner.LastDamage.HitPosition : (Vector3?)null;
            receiver.NotifyStruck(attacker, point);
        }

        private static GameObject MalbersArrowOwner(GameObject damager)
        {
            var arrow = damager.GetComponentInParent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersArrowBridge>();
            return arrow != null && arrow.Shooter != null ? InventoryStatusEffects.ResolveCharacter(arrow.Shooter) ?? arrow.Shooter : null;
        }

        private void HandleStatEmpty(int statId)
        {
            if (receiver == null || stats == null) return;
            IMStat health = stats.Stat_Get("Health");
            if (health != null && health.ID != null && health.ID.ID == statId) receiver.NotifyDied();
        }

        /// <summary>How full a stat is (0–1).</summary>
        public bool TryGetFraction(string statId, out float fraction)
        {
            Find();
            fraction = 0f;
            IMStat stat = stats != null ? stats.Stat_Get(string.IsNullOrWhiteSpace(statId) ? "Health" : statId) : null;
            if (stat == null || stat.MaxValue - stat.MinValue <= 0f) return false;
            fraction = Mathf.Clamp01((stat.Value - stat.MinValue) / (stat.MaxValue - stat.MinValue));
            return true;
        }

        private void Update()
        {
            if (!found || animal == null || input == null) return;
            if (!reverseInput && inputDrift <= 0f)
            {
                if (!steering) return;
                // Hand movement back to the input exactly as it is now.
                steering = false;
                Vector3 current = input.MoveAxis;
                animal.RawInputAxis = new Vector3(current.x, animal.RawInputAxis.y, current.z);
                return;
            }

            // Always start from the input's own value, so nothing is flipped twice when the input has not changed.
            Vector3 raw = input.MoveAxis;
            float x = raw.x, z = raw.z;
            if (reverseInput) { x = -x; z = -z; }
            if (inputDrift > 0f)
            {
                float push = Mathf.Max(Mathf.Abs(raw.x), Mathf.Abs(raw.z));
                float time = Time.time;
                // A slow weave, plus a quicker wobble on top.
                float weave = (Mathf.Sin(time * 1.3f) * 0.8f + Mathf.Sin(time * 3.1f) * 0.35f) * inputDrift;
                if (nextStagger < 0f) nextStagger = time + UnityEngine.Random.Range(2f, 4.5f);
                if (push > 0.1f && time >= nextStagger)
                {
                    staggerSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                    staggerEnds = time + 0.45f;
                    nextStagger = time + UnityEngine.Random.Range(2.5f, 5f);
                }
                float stagger = time < staggerEnds ? staggerSide * inputDrift * 1.2f : 0f;
                x = Mathf.Clamp(x + (weave + stagger) * push, -1f, 1f);
                if (stagger != 0f) z *= 1f - 0.4f * inputDrift; // a lurch slows you down
            }
            else nextStagger = -1f;
            animal.RawInputAxis = new Vector3(x, animal.RawInputAxis.y, z);
            steering = true;
        }

        public void ApplyTotals(InventoryStatusTotals totals)
        {
            if (totals == null || this == null) return;
            Find();

            if (animal != null)
            {
                // Divide out what this target applied before, so a game's own time changes survive.
                float current = animal.TimeMultiplier;
                if (appliedMove > 0f) current /= appliedMove;
                animal.TimeMultiplier = current * totals.MoveMultiplier;
                appliedMove = totals.MoveMultiplier;

                if (totals.Rooted && !lockedMovement && !animal.LockMovement) { animal.LockMovement = true; lockedMovement = true; }
                else if (!totals.Rooted && lockedMovement) { animal.LockMovement = false; lockedMovement = false; }

                if (totals.Stunned && !lockedInput && !animal.LockInput) { animal.LockInput = true; lockedInput = true; }
                else if (!totals.Stunned && lockedInput)
                {
                    lockedInput = false;
                    // An open inventory screen also holds the input lock; leave it for the screen to release.
                    if (playerBridge == null || !playerBridge.IsGameplayLocked) animal.LockInput = false;
                }
            }

            ApplyDamageTaken(totals);

            if (combat != null) combat.SetDamageDealtMultiplier(totals.DamageDealtMultiplier);
            healingMultiplier = totals.HealingReceivedMultiplier;
            ApplyRegeneration(totals);
            ApplyMaxStats(totals);

            bool player = receiver != null && receiver.IsPlayer;
            reverseInput = player && totals.MovementReversed;
            inputDrift = player ? totals.MovementDrift : 0f;
        }

        // Damage taken scales the damageable's multiplier. While a guard is active the multiplier (and its hit boxes') is
        // held at 0 and each hit is applied by GuardHit instead; the real value comes back when the guards end.
        private void ApplyDamageTaken(InventoryStatusTotals totals)
        {
            if (damageable == null || damageable.multiplier == null || !damageable.multiplier.UseConstant) return;
            bool guard = totals.HasGuard;
            if (guard && !guarding)
            {
                hitBoxes.Clear();
                foreach (MDamageable box in GetComponentsInChildren<MDamageable>(true))
                    if (box == damageable || box.Root == damageable) hitBoxes.Add(box);
                guardBase.Clear();
                foreach (MDamageable box in hitBoxes)
                {
                    if (box.multiplier == null || !box.multiplier.UseConstant) continue;
                    float own = box.multiplier.Value;
                    if (box == damageable && appliedTaken > 0f) own /= appliedTaken;
                    guardBase[box] = own;
                    box.multiplier.Value = 0f;
                }
                guarding = true;
            }
            else if (!guard && guarding)
            {
                foreach (KeyValuePair<MDamageable, float> pair in guardBase)
                    if (pair.Key != null && pair.Key.multiplier != null)
                        pair.Key.multiplier.Value = pair.Key == damageable ? pair.Value * totals.DamageTakenMultiplier : pair.Value;
                guardBase.Clear();
                guarding = false;
                appliedTaken = totals.DamageTakenMultiplier;
                return;
            }
            if (guarding)
            {
                appliedTaken = totals.DamageTakenMultiplier; // used by GuardHit; the multiplier itself stays at 0
                return;
            }
            float current = damageable.multiplier.Value;
            if (appliedTaken > 0f) current /= appliedTaken;
            damageable.multiplier.Value = current * totals.DamageTakenMultiplier;
            appliedTaken = totals.DamageTakenMultiplier;
        }

        // Max Stat: scales each stat's maximum from its own value, keeping the current value inside it (never raising it).
        private void ApplyMaxStats(InventoryStatusTotals totals)
        {
            if (stats == null) return;
            foreach (Stat stat in stats.stats)
            {
                if (stat?.ID == null) continue;
                bool changed = totals.MaxStatPercent.TryGetValue(stat.ID.name, out float percent) && !Mathf.Approximately(percent, 0f);
                if (!maxOriginal.TryGetValue(stat, out float original))
                {
                    if (!changed) continue;
                    original = stat.MaxValue;
                    maxOriginal[stat] = original;
                }
                float max = changed ? Mathf.Max(1f, original * (1f + percent / 100f)) : original;
                if (!Mathf.Approximately(stat.MaxValue, max)) stat.MaxValue = max;
                if (stat.Value > max) stat.SetValue(max);
                if (!changed) maxOriginal.Remove(stat);
            }
        }

        private void ApplyRegeneration(InventoryStatusTotals totals)
        {
            if (stats == null) return;
            foreach (Stat stat in stats.stats)
            {
                if (stat?.ID == null || stat.RegenRate == null || !stat.RegenRate.UseConstant) continue;
                bool changed = totals.RegenerationPercent.TryGetValue(stat.ID.name, out float percent) && !Mathf.Approximately(percent, 0f);
                float healing = string.Equals(stat.ID.name, "Health", System.StringComparison.OrdinalIgnoreCase) ? totals.HealingReceivedMultiplier : 1f;
                changed |= !Mathf.Approximately(healing, 1f);
                if (!regenOriginal.TryGetValue(stat, out float original))
                {
                    if (!changed) continue;
                    original = stat.RegenRate.Value;
                    regenOriginal[stat] = original;
                }
                stat.RegenRate.Value = changed ? original * Mathf.Max(0f, 1f + percent / 100f) * healing : original;
                if (!changed) regenOriginal.Remove(stat);
            }
        }

        public void ApplyTick(in InventoryStatusTick tick)
        {
            if (this == null) return;
            Find();
            IMStat stat = stats != null ? stats.Stat_Get(tick.StatId) : null;
            if (stat == null) return;
            if (tick.IsHeal)
            {
                stat.SetValue(stat.Value + tick.Amount);
                receiver?.NotifyHealed();
                return;
            }
            float amount = tick.Amount * appliedTaken;
            if (receiver != null && receiver.Totals.ShieldPoints > 0f)
            {
                amount = receiver.AbsorbDamage(amount, tick.DamageType, false, out float toOther);
                if (toOther > 0f)
                {
                    IMStat other = stats.Stat_Get(receiver.Totals.DamageToStatId);
                    if (other != null) other.SetValue(other.Value - toOther);
                    else amount += toOther;
                }
                if (amount <= 0f) return;
            }
            if (damageable != null && stat is Stat concrete && concrete.ID != null)
            {
                // Record the hit like Malbers damage (with its Element) so floating numbers and listeners see it, without
                // playing a hit reaction every second.
                var data = new DamageData(concrete.ID, amount)
                {
                    Damagee = damageable.gameObject,
                    HitPosition = damageable.transform.position,
                    Element = new ElementMultiplier(MalbersDamageTypeMap.Find(tick.DamageType), 1f)
                };
                damageable.LastDamage = data;
                if (damageable.Root != null) damageable.Root.LastDamage = data;
                stat.SetValue(stat.Value - amount);
                inTick = true;
                try { damageable.events.OnReceivingDamage.Invoke(amount); }
                finally { inTick = false; }
                if (tick.DamageType.Length > 0 && data.Element.element != null) damageable.events.OnElementDamage.Invoke(data.Element.element.ID);
                AfterTickDamage(stat);
                return;
            }
            stat.SetValue(stat.Value - amount);
            AfterTickDamage(stat);
        }

        private void AfterTickDamage(IMStat stat)
        {
            if (receiver == null) return;
            if (stat.Value <= stat.MinValue && string.Equals(stat.Name, "Health", System.StringComparison.OrdinalIgnoreCase)) receiver.NotifyDied();
            else receiver.NotifyDamaged();
        }

        /// <summary>Healing an item or effect gives, scaled by Healing Received (Festering, Blessed).</summary>
        public float ScaleHealing(float amount) => amount * healingMultiplier;

        private void OnDisable()
        {
            // Put the character back as it was.
            if (!found) return;
            ApplyTotals(new InventoryStatusTotals());
            Update();
            Listen(false);
        }
    }

    /// <summary>Registers the Malbers adapter with the status system: which object a hit belongs to, and the target it needs.</summary>
    public static class MalbersStatusIntegration
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            InventoryStatusEffects.ReceiverCreated -= AddTarget;
            InventoryStatusEffects.ReceiverCreated += AddTarget;
            InventoryStatusEffects.AddRootResolver(ResolveRoot);
        }

        /// <summary>The Malbers character (or damageable's root) a hit collider belongs to.</summary>
        public static GameObject ResolveRoot(GameObject target)
        {
            if (target == null) return null;
            MAnimal animal = target.GetComponentInParent<MAnimal>();
            if (animal != null) return animal.gameObject;
            MDamageable damageable = target.GetComponentInParent<MDamageable>();
            if (damageable == null) return null;
            while (damageable.Root != null && damageable.Root != damageable) damageable = damageable.Root;
            return damageable.gameObject;
        }

        /// <summary>Adds the Malbers target to a receiver on a Malbers object.</summary>
        public static void AddTarget(InventoryStatusReceiver receiver)
        {
            if (receiver == null || receiver.GetComponent<MalbersStatusTarget>() != null) return;
            GameObject owner = receiver.gameObject;
            if (owner.GetComponent<MAnimal>() == null && owner.GetComponentInChildren<MDamageable>(true) == null &&
                owner.GetComponentInChildren<Stats>(true) == null) return;
            owner.AddComponent<MalbersStatusTarget>();
            receiver.RefreshTargets();
        }
    }
}
