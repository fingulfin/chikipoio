using System.Collections.Generic;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.Scriptables;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Goes on an Inventory V3 projectile (a variant of a Malbers arrow, bolt or bullet) and brings the inventory to every
    /// shot:
    /// <list type="bullet">
    /// <item><b>Damage.</b> Each shot starts from the projectile's authored damage (pooled arrows never keep an earlier
    /// shot's damage), adds the ammo item's own damage bonus, and adds the character's weapon bonuses when the shot didn't
    /// already take them from the bow's Attack stat (Quick Fire and the specials don't).</item>
    /// <item><b>The bow's enchantment.</b> When the arrow hits something that can be hurt, the shooting bow's on-hit effects
    /// and enchantment apply (an Ember bow's arrows burn). Arrows have no effects of their own.</item>
    /// <item><b>Getting arrows back.</b> A shot rolls the ammo's Recover chance. An arrow stuck in the world is picked up by
    /// walking over it; one stuck in a creature that drops loot joins its loot. One that breaks gives the ammo's Broken
    /// result instead, when it has one.</item>
    /// </list>
    /// Nothing is kept between pooled uses.
    /// </summary>
    [InventoryDescription("Brings the bow's upgrades and enchantment to each arrow, and lets arrows be picked up again")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MProjectile))]
    [AddComponentMenu("Malbers/Inventory V3/Malbers Arrow Bridge")]
    public sealed class MalbersArrowBridge : MonoBehaviour
    {
        [Tooltip("Seconds a recoverable arrow stays stuck in the world before it goes back to the pool.")]
        [SerializeField, Min(1f)] private float recoverSeconds = 30f;
        [Tooltip("How close (metres) the shooter walks to pick a stuck arrow up.")]
        [SerializeField, Min(0.25f)] private float pickupRadius = 1.6f;

        /// <summary>At most this many stuck arrows wait to be picked up; the oldest goes first.</summary>
        public const int MaxStuckArrows = 30;

        private static readonly List<MalbersArrowBridge> stuck = new List<MalbersArrowBridge>();

        private MProjectile projectile;
        private StatModifier authored;
        private float authoredLifeImpact;
        private FloatReference freshMin;
        private bool ready;

        private GameObject shooter;

        /// <summary>The character that shot this arrow, or null.</summary>
        public GameObject Shooter => shooter;
        private MalbersPouchBridge pouchBridge;
        private InventoryItemDefinition ammo;
        private string weaponInstance;
        private InventoryItemDefinition recoverAs;
        private bool resolvedHit;
        private bool armed;
        private float armedUntil;
        private float nextCheck;
        private Vector3 lastPoint;
        private int lastPointFrame = -1;

        /// <summary>The ammo item this shot was fired from, or null.</summary>
        public InventoryItemDefinition Ammo => ammo;
        /// <summary>The item picking this arrow up gives (the ammo, or its broken result), or null when it can't be recovered.</summary>
        public InventoryItemDefinition RecoverAs => recoverAs;
        /// <summary>True while it is stuck in the world waiting to be picked up.</summary>
        public bool WaitingForPickup => armed;
        /// <summary>The damage bonus this shot added to the projectile.</summary>
        public float AddedDamage { get; private set; }
        /// <summary>True when the weapon passed its Attack stat to this shot (the charged shot).</summary>
        public bool TookWeaponAttack { get; private set; }
        /// <summary>True when this is one of a Multishot's extra projectiles (less damage, never picked up).</summary>
        public bool IsExtra { get; private set; }

        // Which projectile of this frame's burst from this shooter (Malbers fires a burst in one loop, centre first). Whether it
        // is a Multishot extra is decided at the end of the frame, once the burst's size is known: only a burst exactly as big
        // as the Multishot count is one (a weapon's own authored volley is left alone).
        private static GameObject burstShooter;
        private static int burstFrame = -1;
        private static int burstIndex;
        private int indexInBurst;
        private int firedFrame = -1;
        private float shotMultiplier = 1f;

        private static int NextInBurst(GameObject shooter)
        {
            if (shooter == burstShooter && Time.frameCount == burstFrame) return ++burstIndex;
            burstShooter = shooter;
            burstFrame = Time.frameCount;
            burstIndex = 0;
            return 0;
        }

        private static int BurstSize(GameObject shooter, int frame) => shooter == burstShooter && frame == burstFrame ? burstIndex + 1 : 1;

        private void LateUpdate()
        {
            if (firedFrame < 0 || firedFrame != Time.frameCount) return;
            int frame = firedFrame;
            firedFrame = -1;
            if (indexInBurst == 0 || pouchBridge == null || !pouchBridge.MultishotActive) return;
            if (BurstSize(shooter, frame) != pouchBridge.MultishotProjectiles) return;
            // A Multishot extra: less damage (everything included), and it never comes back.
            IsExtra = true;
            projectile.SetDamageMultiplier(shotMultiplier * pouchBridge.ExtraProjectileDamage);
            recoverAs = null;
            projectile.LifeImpact.Value = authoredLifeImpact;
        }

        /// <summary>How many arrows are stuck in the world waiting to be picked up.</summary>
        public static int StuckCount => stuck.Count;

        private void Awake()
        {
            projectile = GetComponent<MProjectile>();
            authored = new StatModifier(projectile.statModifier);
            authoredLifeImpact = projectile.LifeImpact.Value;
            projectile.OnFire.AddListener(HandleFired);
            projectile.OnHit.AddListener(HandleHit);
            projectile.OnHitPosition.AddListener(point => { lastPoint = point; lastPointFrame = Time.frameCount; });
            ready = true;
        }

        // Taken from the pool: back to the authored damage, before the weapon prepares the shot.
        private void OnEnable()
        {
            if (!ready) return;
            projectile.statModifier = new StatModifier(authored);
            freshMin = projectile.statModifier.MinValue;
            projectile.LifeImpact.Value = authoredLifeImpact;
            shooter = null;
            pouchBridge = null;
            ammo = null;
            weaponInstance = null;
            recoverAs = null;
            resolvedHit = false;
            AddedDamage = 0f;
            TookWeaponAttack = false;
            IsExtra = false;
            firedFrame = -1;
            shotMultiplier = 1f;
        }

        private void OnDisable()
        {
            armed = false;
            stuck.Remove(this);
        }

        private void HandleFired()
        {
            shooter = projectile.UserGo;
            pouchBridge = shooter != null ? shooter.GetComponentInChildren<MalbersPouchBridge>() : null;
            if (pouchBridge != null)
            {
                pouchBridge.TryGetLastShot(out ammo, out weaponInstance);
            }
            indexInBurst = NextInBurst(shooter);
            firedFrame = Time.frameCount;

            // The charged shot hands the projectile the bow's Attack (already raised by the inventory's bonuses) through
            // PrepareDamage, which replaces the damage values: anything else still carries the values reset in OnEnable.
            TookWeaponAttack = !ReferenceEquals(projectile.statModifier.MinValue, freshMin);
            float bonus = 0f;
            if (ammo != null)
            {
                var own = new InventoryStatTotals();
                own.Add(ammo.BaseStats);
                bonus += own.GetCombat(InventoryCombatModifier.Damage);
            }
            MalbersInventoryStatReceiver receiver = shooter != null ? shooter.GetComponentInChildren<MalbersInventoryStatReceiver>() : null;
            float multiplier = 1f;
            if (!TookWeaponAttack && receiver != null)
            {
                bonus += receiver.DamageModifier;
                multiplier = receiver.DamageDealtMultiplier;
            }
            shotMultiplier = multiplier;
            if (!Mathf.Approximately(multiplier, 1f)) projectile.SetDamageMultiplier(multiplier);
            if (!Mathf.Approximately(bonus, 0f))
            {
                projectile.statModifier.MinValue.Value += bonus;
                projectile.statModifier.MaxValue.Value += bonus;
            }
            AddedDamage = bonus;

            // Will this one come back? Rolled once, when it leaves the bow.
            recoverAs = null;
            // A Multishot's extras were free, so they never come back (else one arrow would turn into three): see LateUpdate.
            if (ammo != null)
                recoverAs = Random.value < ammo.RecoverChance ? ammo : ammo.BrokenResult;
            if (recoverAs != null) projectile.LifeImpact.Value = Mathf.Max(authoredLifeImpact, recoverSeconds);
        }

        private void HandleHit(Transform target)
        {
            if (target == null || resolvedHit) return;
            resolvedHit = true;
            Vector3? point = lastPointFrame == Time.frameCount ? lastPoint : (Vector3?)null;
            bool hurtable = target.GetComponentInParent<MDamageable>() != null;

            // The bow's enchantment and on-hit effects ride on its arrows.
            if (hurtable && shooter != null && !string.IsNullOrEmpty(weaponInstance))
            {
                MalbersEnchantmentEffects effects = shooter.GetComponentInChildren<MalbersEnchantmentEffects>();
                if (effects != null) effects.SimulateHit(weaponInstance, target, point);
            }

            if (recoverAs == null) return;
            InventoryLootDrop drop = target.GetComponentInParent<InventoryLootDrop>();
            if (drop != null && drop.AddRecovered(recoverAs, 1))
            {
                recoverAs = null; // it is in the body's loot now
                projectile.LifeImpact.Value = authoredLifeImpact;
                return;
            }
            if (hurtable || target.GetComponentInParent<MAnimal>() != null)
            {
                // Stuck in something that moves and drops nothing: it's lost.
                recoverAs = null;
                return;
            }
            Arm();
        }

        private void Arm()
        {
            armed = true;
            armedUntil = Time.time + recoverSeconds;
            stuck.Add(this);
            // Keep the scene light: the oldest stuck arrow goes back to the pool.
            while (stuck.Count > MaxStuckArrows)
            {
                MalbersArrowBridge oldest = stuck[0];
                stuck.RemoveAt(0);
                if (oldest != null) oldest.Release();
            }
        }

        private void Update()
        {
            if (!armed || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.2f;
            if (Time.time > armedUntil || recoverAs == null) { armed = false; stuck.Remove(this); return; }
            if (shooter == null) return;
            if ((shooter.transform.position - transform.position).sqrMagnitude > pickupRadius * pickupRadius) return;
            TryPickUp();
        }

        /// <summary>Puts the stuck arrow in the shooter's bag and returns it to the pool. False when the bag can't take it.</summary>
        public bool TryPickUp()
        {
            if (!armed || recoverAs == null || pouchBridge == null || pouchBridge.Inventory == null) return false;
            InventoryOperationResult result;
            using (InventoryChangeReasons.Begin(InventoryChangeReason.WorldPickup))
                result = pouchBridge.Inventory.AddItem(recoverAs.ItemId, 1);
            if (!result.Succeeded) return false;
            recoverAs = null;
            Release();
            return true;
        }

        private void Release()
        {
            armed = false;
            stuck.Remove(this);
            if (projectile != null && gameObject.activeInHierarchy) projectile.Destroy_Projectile();
        }
    }
}
