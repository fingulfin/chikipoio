using System.Collections.Generic;
using MalbersAnimations.Controller;
using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Tells enchantment spells what the character does. Malbers attack animations tell every component on the Animator's
    /// object when an attack's damage window opens; this listens there and raises On swing (and On a charged or heavy
    /// attack, and On a combo finisher, when the swing is one) on the character's <see cref="MalbersEnchantmentEffects"/>,
    /// which casts the drawn weapon's spell. It also watches the animal for landing from a fall (On land) and sprinting
    /// (While sprinting), which any equipped gear can cast on. Added automatically (by <see cref="MalbersEnchantmentEffects"/>,
    /// before the first attack, because the attack animations look for listeners only once); no setup is needed. Blocks
    /// and parries are not swings.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Malbers Spell Bridge")]
    public sealed class MalbersSpellBridge : MonoBehaviour, IMDamagerSet
    {
        private const int Attack2Mode = 2, BlockMode = 9, ParryMode = 13;
        // An attack can open its damage window more than once (several attack layers, multi-hit animations): one swing is
        // the first window after an attack animation starts, and never closer than this to the last one.
        private const float MinSwingGap = 0.3f;
        private const float MinFall = 0.5f;

        [SerializeField] private MalbersEnchantmentEffects effects;
        private MAnimal animal;
        private InventoryStatusReceiver receiver;
        private ComboManager[] combos = new ComboManager[0];
        private bool attackStarted;
        private bool startsSeen;
        private float lastSwing = -10f;
        private bool wasGrounded = true;
        private float peak;
        private bool sprinting;

        /// <summary>Raised on each swing (the damage window opening), before any spell is cast: charged, combo finisher.</summary>
        public event System.Action<bool, bool> Swung;

        /// <summary>Swings seen since it started (for tests and the health check).</summary>
        public int SwingCount { get; private set; }
        /// <summary>The last fall it measured, in metres.</summary>
        public float LastFall { get; private set; }
        /// <summary>True while it counts the character as sprinting.</summary>
        public bool Sprinting => sprinting;

        internal void Bind(MalbersEnchantmentEffects owner) => effects = owner;

        private void Awake()
        {
            animal = GetComponentInParent<MAnimal>();
            combos = animal != null ? animal.GetComponentsInChildren<ComboManager>(true) : new ComboManager[0];
            if (animal != null) wasGrounded = animal.Grounded;
        }

        private InventoryStatusReceiver Receiver
        {
            get
            {
                if (receiver == null && animal != null) receiver = animal.GetComponent<InventoryStatusReceiver>();
                return receiver;
            }
        }

        // ─── Swings ─────────────────────────────────────────────────────────────────────────────────────────────

        public void ActivateDamager(int id, int profile)
        {
            if (id == 0) return; // 0 closes the window
            if (startsSeen && !attackStarted || Time.time - lastSwing < MinSwingGap) return;
            attackStarted = false;
            if (animal != null && (animal.ActiveModeID == BlockMode || animal.ActiveModeID == ParryMode)) return;
            lastSwing = Time.time;
            SwingCount++;
            bool charged = ChargedAttack();
            bool finisher = ComboFinisher();
            Swung?.Invoke(charged, finisher);
            if (effects != null && effects.isActiveAndEnabled) effects.HandleSwing(charged, finisher);
        }

        public void DamagerAnimationStart(int hash)
        {
            startsSeen = true;
            attackStarted = true;
        }

        public void DamagerAnimationEnd(int hash) { }

        // A charged attack: the playing Super Item action charges (its Charge processor), or the animal plays Attack2 (heavy).
        private bool ChargedAttack()
        {
            if (animal != null && animal.ActiveModeID == Attack2Mode) return true;
            SuperItemManager manager = animal != null ? animal.GetComponent<SuperItemManager>() : null;
            if (manager == null || manager.EquipPoints == null) return false;
            foreach (var point in manager.EquipPoints)
            {
                SuperItem item = point?.Item;
                ItemActionSet set = item != null ? item.ActiveActionSet : null;
                if (set?.actions == null) continue;
                foreach (ItemAction action in set.actions)
                {
                    if (action == null || !action.IsPlaying || action.processors == null) continue;
                    foreach (ItemProcessor processor in action.processors)
                        if (processor is ItemProcessorCharge) return true;
                }
            }
            return false;
        }

        // The last strike of a combo: the combo step playing now is a finisher.
        private bool ComboFinisher()
        {
            foreach (ComboManager combo in combos)
                if (combo != null && combo.isActiveAndEnabled && combo.PlayingCombo && combo.ActiveComboSequence != null && combo.ActiveComboSequence.Finisher)
                    return true;
            return false;
        }

        // ─── Landing and sprinting ──────────────────────────────────────────────────────────────────────────────

        private void Update()
        {
            if (animal == null) return;
            bool grounded = animal.Grounded;
            float height = animal.transform.position.y;
            if (!grounded)
            {
                if (wasGrounded) peak = height;
                else peak = Mathf.Max(peak, height);
            }
            else if (!wasGrounded)
            {
                LastFall = peak - height;
                if (LastFall >= MinFall) Landed(LastFall);
            }
            wasGrounded = grounded;

            bool now = grounded && animal.Sprint && animal.MovementAxis.sqrMagnitude > 0.01f;
            if (now == sprinting) return;
            sprinting = now;
            InventorySpellCaster.SetHeld(animal.gameObject, InventorySpellWhen.WhileSprinting, now);
            if (now && Receiver != null) Receiver.CastSpells(InventorySpellWhen.WhileSprinting, animal.transform.position, animal.transform.forward);
        }

        private void Landed(float fall)
        {
            if (Receiver == null) return;
            foreach ((InventoryEnchantmentDefinition enchantment, InventoryItemDefinition item) in new List<(InventoryEnchantmentDefinition, InventoryItemDefinition)>(Receiver.EquippedSpells()))
            {
                InventoryEnchantmentSpell spell = enchantment.Spell;
                if (spell.when != InventorySpellWhen.OnLand || fall < spell.minFallHeight) continue;
                float strength = Mathf.InverseLerp(spell.minFallHeight, Mathf.Max(spell.minFallHeight + 0.1f, spell.fullFallHeight), fall);
                InventorySpellCaster.Raise(InventorySpellWhen.OnLand, animal.gameObject, enchantment, item, animal.transform.position, animal.transform.forward, null, strength);
            }
        }

        private void OnDisable()
        {
            if (sprinting && animal != null) InventorySpellCaster.SetHeld(animal.gameObject, InventorySpellWhen.WhileSprinting, false);
            sprinting = false;
        }
    }

    /// <summary>
    /// What spells need from Malbers characters: pulling and pushing with the animal's own external force, knocking down
    /// with its Knock Back mode, never hitting the caster's mount, and hitting the layers its drawn weapon hits.
    /// </summary>
    public static class MalbersSpellMovement
    {
        private const int KnockBackMode = 10;
        private static readonly HashSet<MAnimal> moved = new HashSet<MAnimal>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            moved.Clear();
            InventorySpellCaster.AddMover(Pull, Release, KnockDown);
            InventorySpellCaster.AddIgnoreRule(IsMount);
            InventorySpellCaster.AddHitLayers(WeaponLayers);
        }

        private static bool Pull(GameObject character, Vector3 velocity)
        {
            MAnimal animal = character != null ? character.GetComponentInParent<MAnimal>() : null;
            if (animal == null) return false;
            animal.Force_Add(velocity, velocity.magnitude, 6f, false, true);
            moved.Add(animal);
            return true;
        }

        private static void Release(GameObject character)
        {
            MAnimal animal = character != null ? character.GetComponentInParent<MAnimal>() : null;
            if (animal != null && moved.Remove(animal)) animal.Force_Remove(4f);
        }

        private static bool KnockDown(GameObject character)
        {
            MAnimal animal = character != null ? character.GetComponentInParent<MAnimal>() : null;
            return animal != null && animal.Mode_TryActivate(KnockBackMode);
        }

        // The caster's mount (or the rider of a caster that is a mount). IRider ships with Animal Controller; its rider
        // (MRider) only comes with Horse AnimSet Pro, so without it there is no rider and this is always false.
        private static bool IsMount(GameObject caster, GameObject target)
        {
            if (caster == null || target == null) return false;
            GameObject mount = caster.GetComponentInChildren<IRider>()?.Mount;
            if (mount != null && (mount == target || target.transform.IsChildOf(mount.transform))) return true;
            GameObject other = target.GetComponentInChildren<IRider>()?.Mount;
            return other != null && (other == caster || caster.transform.IsChildOf(other.transform));
        }

        // The layers the caster's drawn Super Item hits (SE-D8); null when nothing is drawn (spells hit every layer).
        private static int? WeaponLayers(GameObject caster)
        {
            SuperItemManager manager = caster != null ? caster.GetComponent<SuperItemManager>() : null;
            if (manager == null || manager.EquipPoints == null) return null;
            foreach (var point in manager.EquipPoints)
            {
                SuperItem item = point?.Item;
                if (item != null && item.IsEquipped && item.m_hitLayer != null) return item.m_hitLayer.Value;
            }
            return null;
        }
    }
}
