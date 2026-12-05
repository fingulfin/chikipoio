using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>The combined changes of every active effect, handed to the object's targets whenever it changes.</summary>
    public sealed class InventoryStatusTotals
    {
        /// <summary>Movement and animation speed (1 is normal). Never below <see cref="MinimumMoveMultiplier"/>.</summary>
        public float MoveMultiplier = 1f;
        public bool Rooted;
        public bool Stunned;
        /// <summary>Damage dealt (1 is normal).</summary>
        public float DamageDealtMultiplier = 1f;
        /// <summary>Damage taken (1 is normal).</summary>
        public float DamageTakenMultiplier = 1f;
        /// <summary>Regeneration change per stat, as a percent.</summary>
        public readonly Dictionary<string, float> RegenerationPercent = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Player-only changes (screen, controls, and inventory effects).
        /// <summary>Items cannot be used.</summary>
        public bool ItemUseBlocked;
        /// <summary>Nothing equipped can be unequipped (a curse that no single item carries).</summary>
        public bool LockAllEquipped;
        /// <summary>Equipped item instances that can't be unequipped (the items carrying a curse).</summary>
        public readonly HashSet<string> LockedInstances = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Durability equipped items lose a second.</summary>
        public float DurabilityDrainPerSecond;
        /// <summary>Carry-weight limit (1 is normal). Never below <see cref="MinimumCarryMultiplier"/>.</summary>
        public float CarryWeightMultiplier = 1f;
        /// <summary>Loot chances (1 is normal).</summary>
        public float LootChanceMultiplier = 1f;
        /// <summary>Extra rolls on loot tables that allow duplicates.</summary>
        public int LootExtraRolls;
        /// <summary>Vendor buy prices, as a percent change.</summary>
        public float VendorBuyPercent;
        /// <summary>Vendor sell prices, as a percent change.</summary>
        public float VendorSellPercent;
        /// <summary>Added to crafting byproduct chances (0.1 is ten percentage points).</summary>
        public float CraftingBonus;
        /// <summary>Chance (0–1) per hit taken to lose grip of the held weapon.</summary>
        public float LoseGripChance;
        /// <summary>A lost weapon falls to the ground instead of going back in the bag.</summary>
        public bool LoseGripIntoWorld;
        /// <summary>How muffled game audio is (0–1).</summary>
        public float MuffleStrength;
        /// <summary>Movement controls are reversed.</summary>
        public bool MovementReversed;
        /// <summary>How much movement drifts (0–1).</summary>
        public float MovementDrift;

        // Addendum C: guards and healing (every target).
        /// <summary>Damage the shields on it can still absorb.</summary>
        public float ShieldPoints;
        /// <summary>Chance (0–1) to ignore a hit completely.</summary>
        public float EvasionChance;
        /// <summary>Share (0–1) of damage taken that comes out of <see cref="DamageToStatId"/> instead of Health.</summary>
        public float DamageToStat;
        public string DamageToStatId = string.Empty;
        /// <summary>All healing received (1 is normal).</summary>
        public float HealingReceivedMultiplier = 1f;
        /// <summary>Change to a stat's maximum per stat, as a percent.</summary>
        public readonly Dictionary<string, float> MaxStatPercent = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Share (0–1) of damage dealt by real hits that is healed.</summary>
        public float Lifesteal;
        /// <summary>A "hit would kill me" trigger is ready, so a lethal hit leaves 1 health instead.</summary>
        public bool CanCheatDeath;

        /// <summary>True while something has to see each hit before it lands (a shield, evasion, damage to another stat, or a cheat-death trigger).</summary>
        public bool HasGuard => ShieldPoints > 0f || EvasionChance > 0f || DamageToStat > 0f || CanCheatDeath;

        public const float MinimumMoveMultiplier = 0.1f;
        public const float MinimumCarryMultiplier = 0.1f;

        public bool SameAs(InventoryStatusTotals other)
        {
            if (other == null || !Mathf.Approximately(MoveMultiplier, other.MoveMultiplier) || Rooted != other.Rooted || Stunned != other.Stunned ||
                !Mathf.Approximately(DamageDealtMultiplier, other.DamageDealtMultiplier) || !Mathf.Approximately(DamageTakenMultiplier, other.DamageTakenMultiplier) ||
                RegenerationPercent.Count != other.RegenerationPercent.Count) return false;
            foreach (KeyValuePair<string, float> pair in RegenerationPercent)
                if (!other.RegenerationPercent.TryGetValue(pair.Key, out float value) || !Mathf.Approximately(value, pair.Value)) return false;
            if (ItemUseBlocked != other.ItemUseBlocked || LockAllEquipped != other.LockAllEquipped || !LockedInstances.SetEquals(other.LockedInstances) ||
                !Mathf.Approximately(DurabilityDrainPerSecond, other.DurabilityDrainPerSecond) ||
                !Mathf.Approximately(CarryWeightMultiplier, other.CarryWeightMultiplier) ||
                !Mathf.Approximately(LootChanceMultiplier, other.LootChanceMultiplier) || LootExtraRolls != other.LootExtraRolls ||
                !Mathf.Approximately(VendorBuyPercent, other.VendorBuyPercent) || !Mathf.Approximately(VendorSellPercent, other.VendorSellPercent) ||
                !Mathf.Approximately(CraftingBonus, other.CraftingBonus) || !Mathf.Approximately(LoseGripChance, other.LoseGripChance) ||
                LoseGripIntoWorld != other.LoseGripIntoWorld || !Mathf.Approximately(MuffleStrength, other.MuffleStrength) ||
                MovementReversed != other.MovementReversed || !Mathf.Approximately(MovementDrift, other.MovementDrift)) return false;
            if (!Mathf.Approximately(ShieldPoints, other.ShieldPoints) || !Mathf.Approximately(EvasionChance, other.EvasionChance) ||
                !Mathf.Approximately(DamageToStat, other.DamageToStat) || !string.Equals(DamageToStatId, other.DamageToStatId, StringComparison.OrdinalIgnoreCase) ||
                !Mathf.Approximately(HealingReceivedMultiplier, other.HealingReceivedMultiplier) || !Mathf.Approximately(Lifesteal, other.Lifesteal) ||
                CanCheatDeath != other.CanCheatDeath || MaxStatPercent.Count != other.MaxStatPercent.Count) return false;
            foreach (KeyValuePair<string, float> pair in MaxStatPercent)
                if (!other.MaxStatPercent.TryGetValue(pair.Key, out float value) || !Mathf.Approximately(value, pair.Value)) return false;
            return true;
        }
    }

    /// <summary>One second's damage or healing from an effect, summed so numbers appear once a second rather than as a stream.</summary>
    public readonly struct InventoryStatusTick
    {
        public InventoryStatusTick(InventoryStatusEffectDefinition effect, string statId, float amount, bool heal, string damageType, string source)
        {
            Effect = effect; StatId = statId; Amount = amount; IsHeal = heal; DamageType = damageType; Source = source;
        }

        public InventoryStatusEffectDefinition Effect { get; }
        public string StatId { get; }
        public float Amount { get; }
        public bool IsHeal { get; }
        public string DamageType { get; }
        public string Source { get; }
    }

    /// <summary>
    /// How a receiver changes the thing it sits on (a character's speed, its health). The Malbers integration provides
    /// one for Malbers characters; <see cref="InventoryStatusUnityEventsTarget"/> exposes the same as UnityEvents.
    /// </summary>
    public interface IInventoryStatusTarget
    {
        void ApplyTotals(InventoryStatusTotals totals);
        void ApplyTick(in InventoryStatusTick tick);
    }

    /// <summary>Anything that adds resistances to a receiver on the same object (for example worn equipment).</summary>
    public interface IInventoryStatusResistanceProvider
    {
        IEnumerable<InventoryStatusResistance> StatusResistances { get; }
    }

    /// <summary>
    /// Optional: a target that can say how full a stat is (0–1), for "health falls below" triggers and bonus damage against
    /// wounded targets. The Malbers adapter provides it.
    /// </summary>
    public interface IInventoryStatusVitals
    {
        bool TryGetFraction(string statId, out float fraction);
    }

    /// <summary>What happened when an effect was applied. Append only.</summary>
    public enum InventoryStatusApplyResult { Applied, Refreshed, Stacked, Ignored, Immune, Missed, Invalid, Reacted }

    /// <summary>What a guard did to one hit (for the "Absorbed" and "Evaded" words).</summary>
    public readonly struct InventoryGuardReport
    {
        public InventoryGuardReport(float incoming, float absorbed, float toOtherStat, bool evaded, bool cheatedDeath, InventoryStatusEffectDefinition shield)
        {
            Incoming = incoming; Absorbed = absorbed; ToOtherStat = toOtherStat; Evaded = evaded; CheatedDeath = cheatedDeath; Shield = shield;
        }

        public float Incoming { get; }
        public float Absorbed { get; }
        public float ToOtherStat { get; }
        public bool Evaded { get; }
        public bool CheatedDeath { get; }
        /// <summary>The shield that absorbed most of it, or null.</summary>
        public InventoryStatusEffectDefinition Shield { get; }
    }

    /// <summary>An effect currently on a receiver.</summary>
    public sealed class InventoryActiveStatusEffect
    {
        internal InventoryActiveStatusEffect(InventoryStatusEffectDefinition definition, float duration, int stacks, string source)
        {
            Definition = definition;
            Duration = duration;
            TimeLeft = duration;
            Stacks = stacks;
            Source = source ?? string.Empty;
            TickTimers = new float[definition.Modifiers.Count];
        }

        public InventoryStatusEffectDefinition Definition { get; }
        /// <summary>Seconds it was applied for. 0 lasts until removed.</summary>
        public float Duration { get; internal set; }
        public float TimeLeft { get; internal set; }
        public int Stacks { get; internal set; }
        public string Source { get; }
        public bool IsPermanent => Duration <= 0f;
        /// <summary>Time left from 1 (just applied) to 0; always 1 for effects that last until removed.</summary>
        public float Remaining01 => IsPermanent || Duration <= 0f ? 1f : Mathf.Clamp01(TimeLeft / Duration);
        internal GameObject Visual;
        internal readonly float[] TickTimers;
        /// <summary>How many times the aura has pulsed (stack or refresh with Pulse On Stack ticked).</summary>
        public int Pulses { get; internal set; }
        /// <summary>Damage its shield can still absorb (0 when it has no shield).</summary>
        public float ShieldLeft { get; internal set; }
        /// <summary>Its full shield (its Shield modifiers, times its stacks).</summary>
        public float ShieldMax => Definition.ShieldAmount(Stacks);
        /// <summary>Hits left before it ends (for effects that end after hits).</summary>
        public int HitsLeft { get; internal set; }
        /// <summary>The character that applied it, for kill credit (not saved).</summary>
        public GameObject Attacker { get; internal set; }
        internal float SinceHit;
    }

    /// <summary>
    /// Holds the status effects on one object: timers on game time (pausing pauses them), reapply rules, stacking,
    /// resistances and immunity, and the combined changes handed to the object's <see cref="IInventoryStatusTarget"/>s.
    /// Added automatically the first time an effect lands, so enemies need no setup. On the player it also follows the
    /// equipment: effects items grant while equipped, and resistances from what is worn.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Status Receiver")]
    public sealed class InventoryStatusReceiver : MonoBehaviour
    {
        [Tooltip("The player's receiver: its effects show on the HUD, raise toasts, and are saved.")]
        [SerializeField] private bool isPlayer;
        [Tooltip("Effects saves can restore. Usually the project's Status Effect Catalog.")]
        [InventoryShowIf(nameof(isPlayer))]
        [SerializeField] private InventoryStatusEffectCatalog catalog;
        [Tooltip("Resistances this object always has (for example a fire elemental immune to Burning).")]
        [SerializeField] private List<InventoryStatusResistance> resistances = new List<InventoryStatusResistance>();
        [Tooltip("Player only: the loadout whose equipped items grant effects and resistances.")]
        [InventoryShowIf(nameof(isPlayer))]
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("Player only: the inventory holding the equipped items.")]
        [InventoryShowIf(nameof(isPlayer))]
        [SerializeField] private InventoryV3Controller inventory;
        [Tooltip("Player only: where enchantments are looked up, for enchantments that give the wearer effects or resistances. " +
                 "Empty uses the scene's item stats rules (the workbench's modification catalog).")]
        [InventoryShowIf(nameof(isPlayer))]
        [SerializeField] private InventoryModificationCatalog modificationCatalog;
        [Tooltip("Where status icons appear over this object. Empty uses a child named Head, or the top of its renderers.")]
        [InventoryShowIf(nameof(isPlayer), InventoryShowWhen.NotSet)]
        [InventoryShowIf(nameof(showStatus))]
        [SerializeField] private Transform statusAnchor;
        [Tooltip("Show status icons over this object (not used for the player, whose effects show on the HUD).")]
        [InventoryShowIf(nameof(isPlayer), InventoryShowWhen.NotSet)]
        [SerializeField] private bool showStatus = true;
        [Tooltip("Triggers this object always has, whatever it wears (for example an enemy whose spikes make attackers bleed).")]
        [SerializeField] private List<InventoryStatusTrigger> triggers = new List<InventoryStatusTrigger>();

        private static readonly List<InventoryStatusReceiver> registry = new List<InventoryStatusReceiver>();

        // Play mode without a domain reload keeps statics: receivers register again when they enable.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            registry.Clear();
            InstallGameHooks();
        }

        /// <summary>
        /// Connects the player's effects to vendors (Vendor Buy/Sell Price) and crafting (Crafting Bonus). Runs when play
        /// starts; tests call it directly.
        /// </summary>
        public static void InstallGameHooks()
        {
            InventoryVendorPricing.RegisterGlobal(InventoryStatusPriceModifier.Instance);
            InventoryCraftingService.ExtraByproductChance = PlayerCraftingBonus;
        }

        private static float PlayerCraftingBonus()
        {
            InventoryStatusReceiver player = Player;
            return player != null ? player.totals.CraftingBonus : 0f;
        }
        private readonly List<InventoryActiveStatusEffect> active = new List<InventoryActiveStatusEffect>();
        private readonly List<IInventoryStatusTarget> targets = new List<IInventoryStatusTarget>();
        private readonly List<InventoryStatusResistance> resistanceBuffer = new List<InventoryStatusResistance>();
        private readonly List<Renderer> renderers = new List<Renderer>();
        private InventoryStatusTotals totals = new InventoryStatusTotals();
        private EquipmentLoadout boundEquipment;
        private InventoryContainer boundContainer;
        private bool targetsFound;
        private bool anchorSearched;

        /// <summary>Every enabled receiver, for displays.</summary>
        public static IReadOnlyList<InventoryStatusReceiver> All => registry;

        /// <summary>The player's receiver, or null.</summary>
        public static InventoryStatusReceiver Player
        {
            get
            {
                foreach (InventoryStatusReceiver receiver in registry)
                    if (receiver != null && receiver.isPlayer) return receiver;
                return null;
            }
        }

        /// <summary>The player receiver that follows <paramref name="owner"/> (or the only player receiver when none names an inventory).</summary>
        public static InventoryStatusReceiver ForInventory(InventoryV3Controller owner)
        {
            if (owner == null) return null;
            InventoryStatusReceiver unbound = null;
            foreach (InventoryStatusReceiver receiver in registry)
            {
                if (receiver == null || !receiver.isPlayer) continue;
                if (receiver.inventory == owner) return receiver;
                if (receiver.inventory == null && unbound == null) unbound = receiver;
            }
            return unbound;
        }

        /// <summary>The player receiver that follows <paramref name="owner"/> (or the only player receiver when none names a loadout).</summary>
        public static InventoryStatusReceiver ForLoadout(InventoryLoadoutController owner)
        {
            if (owner == null) return null;
            InventoryStatusReceiver unbound = null;
            foreach (InventoryStatusReceiver receiver in registry)
            {
                if (receiver == null || !receiver.isPlayer) continue;
                if (receiver.loadout == owner) return receiver;
                if (receiver.loadout == null && unbound == null) unbound = receiver;
            }
            return unbound;
        }

        public event Action<InventoryActiveStatusEffect> Applied;
        public event Action<InventoryActiveStatusEffect> Refreshed;
        public event Action<InventoryActiveStatusEffect> Expired;
        public event Action<InventoryActiveStatusEffect> Removed;
        public event Action<InventoryStatusTick> Ticked;
        /// <summary>Raised whenever the set of effects or their stacks change (not every frame).</summary>
        public event Action Changed;

        public bool IsPlayer => isPlayer;
        public InventoryLoadoutController Loadout => loadout;
        public InventoryV3Controller Inventory => inventory;
        public bool ShowStatus => showStatus && !isPlayer;
        /// <summary>Raised when a hit made the player lose grip of a weapon (with the weapon).</summary>
        public event Action<InventoryItemDefinition> LostGrip;
        public InventoryStatusEffectCatalog Catalog => catalog;
        public IReadOnlyList<InventoryActiveStatusEffect> ActiveEffects => active;
        public InventoryStatusTotals Totals => totals;
        /// <summary>Counts every change to the set of effects, so displays can rebuild only when needed.</summary>
        public int Version { get; private set; }

        public void Configure(bool player, InventoryStatusEffectCatalog effectCatalog, InventoryLoadoutController playerLoadout = null,
            InventoryV3Controller playerInventory = null)
        {
            isPlayer = player;
            catalog = effectCatalog;
            loadout = playerLoadout;
            inventory = playerInventory;
            if (isActiveAndEnabled) BindEquipment();
        }

        /// <summary>Sets where enchantments are looked up (usually found on its own).</summary>
        public void SetModificationCatalog(InventoryModificationCatalog value)
        {
            modificationCatalog = value;
            if (isActiveAndEnabled) SyncGrants();
        }

        // The enchantment on an equipped item, if any.
        private InventoryEnchantmentDefinition EnchantmentOf(InventorySlotState state)
        {
            if (state == null || !state.Modifications.HasEnchantment) return null;
            if (modificationCatalog == null)
            {
                InventoryInstanceStats stats = FindAnyObjectByType<InventoryInstanceStats>();
                if (stats != null) modificationCatalog = stats.Service.Rules as InventoryModificationCatalog;
            }
            return modificationCatalog != null ? modificationCatalog.GetEnchantment(state.Modifications.EnchantmentId) : null;
        }

        public void SetResistances(IEnumerable<InventoryStatusResistance> values) =>
            resistances = new List<InventoryStatusResistance>(values ?? Array.Empty<InventoryStatusResistance>());

        private void OnEnable()
        {
            if (!registry.Contains(this)) registry.Add(this);
            // The player's effects reach vendors and crafting; registering again is harmless.
            if (isPlayer) InstallGameHooks();
            BindEquipment();
        }

        private void OnDisable()
        {
            registry.Remove(this);
            UnbindEquipment();
        }

        private void OnDestroy()
        {
            // Put the object back as it was: a removed receiver must not leave its target slowed.
            foreach (InventoryActiveStatusEffect effect in active) DestroyVisual(effect);
            active.Clear();
            PushTotals(force: true);
        }

        private void Update() => Tick(Time.deltaTime);

        // ─── Applying ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Applies an effect. <paramref name="roll"/> (0–1) replaces the random chance roll, for tests. <paramref name="hitPoint"/>
        /// is where a hit landed: the effect's burst plays there instead of on the body.
        /// </summary>
        public InventoryStatusApplyResult Apply(InventoryStatusEffectApplication application, string source = null, float roll = -1f,
            Vector3? hitPoint = null, GameObject attacker = null, bool fromReaction = false)
        {
            InventoryStatusEffectDefinition effect = application?.effect;
            if (effect == null) return InventoryStatusApplyResult.Invalid;
            if ((roll < 0f ? UnityEngine.Random.value : roll) > application.chance) return InventoryStatusApplyResult.Missed;
            float resistance = Resistance(effect);
            if (resistance >= 0.999f) return InventoryStatusApplyResult.Immune;
            // Reactions: an effect landing on a target that has its partner. Effects a reaction applies never react again.
            if (!fromReaction && TryReact(effect, attacker, hitPoint, out bool blocked) && blocked) return InventoryStatusApplyResult.Reacted;
            float duration = application.Duration <= 0f ? 0f : application.Duration * (1f - resistance);
            return Add(effect, duration, application.stacks, source, hitPoint, attacker);
        }

        /// <summary>Applies an effect with its own duration and one stack, always.</summary>
        public InventoryStatusApplyResult Apply(InventoryStatusEffectDefinition effect, string source = null) =>
            Apply(new InventoryStatusEffectApplication(effect), source, 0f);

        private InventoryStatusApplyResult Add(InventoryStatusEffectDefinition effect, float duration, int stacks, string source,
            Vector3? hitPoint = null, GameObject attacker = null)
        {
            InventoryActiveStatusEffect existing = duration <= 0f ? Find(effect, source, true) : Find(effect, null, false);
            if (existing != null)
            {
                InventoryStatusApplyResult result;
                switch (effect.Reapply)
                {
                    case InventoryStatusReapplyRule.Ignore:
                        return InventoryStatusApplyResult.Ignored;
                    case InventoryStatusReapplyRule.KeepLonger:
                        if (existing.IsPermanent || duration > 0f && duration <= existing.TimeLeft) return InventoryStatusApplyResult.Ignored;
                        existing.Duration = existing.TimeLeft = duration;
                        result = InventoryStatusApplyResult.Refreshed;
                        break;
                    case InventoryStatusReapplyRule.Stack:
                        int before = existing.Stacks;
                        existing.Stacks = Mathf.Min(effect.MaxStacks, existing.Stacks + Mathf.Max(1, stacks));
                        if (!existing.IsPermanent) existing.Duration = existing.TimeLeft = duration;
                        result = existing.Stacks > before ? InventoryStatusApplyResult.Stacked : InventoryStatusApplyResult.Refreshed;
                        break;
                    default:
                        if (!existing.IsPermanent) existing.Duration = existing.TimeLeft = duration;
                        result = InventoryStatusApplyResult.Refreshed;
                        break;
                }
                Landed(existing, attacker);
                Notify(existing, false, hitPoint);
                return result;
            }

            var added = new InventoryActiveStatusEffect(effect, duration, Mathf.Clamp(stacks, 1, effect.MaxStacks), source);
            active.Add(added);
            Landed(added, attacker);
            SpawnVisuals(added);
            Notify(added, true, hitPoint);
            return InventoryStatusApplyResult.Applied;
        }

        // An effect landed or was refreshed: fill its shield and hit count, cure what it cures, and deal its landing damage.
        private void Landed(InventoryActiveStatusEffect effect, GameObject attacker)
        {
            InventoryStatusEffectDefinition definition = effect.Definition;
            if (attacker != null) effect.Attacker = attacker;
            effect.ShieldLeft = effect.ShieldMax;
            effect.SinceHit = 0f;
            effect.HitsLeft = definition.EndsAfter == InventoryStatusEndsAfter.Never ? 0 : definition.EndsAfterHits;
            if (Restoring) return;
            foreach (string tag in definition.CuresOnApply)
            {
                if (string.IsNullOrWhiteSpace(tag)) continue;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    InventoryActiveStatusEffect other = active[i];
                    if (other == effect || other.Definition == definition || !other.Definition.HasTag(tag)) continue;
                    SuppressIfGranted(other);
                    RemoveAt(i, expired: false);
                }
            }
            foreach (InventoryStatusModifier modifier in definition.Modifiers)
                if (modifier != null && modifier.kind == InventoryStatusModifierKind.BurstDamage && modifier.timing == InventoryStatusBurstTiming.WhenApplied)
                    TakeDamage(modifier.value * effect.Stacks, definition.DamageType, effect.Attacker, effect.Source, definition);
        }

        private void Notify(InventoryActiveStatusEffect effect, bool added, Vector3? hitPoint = null)
        {
            Version++;
            PushTotals();
            PlayBurst(effect, hitPoint);
            if (!added) Pulse(effect);
            if (added) Applied?.Invoke(effect);
            else Refreshed?.Invoke(effect);
            Changed?.Invoke();
        }

        // The burst when an effect lands: where the hit landed, or on the body. The particle player skips a repeat of the
        // same burst on this object within its repeat window, so a trap re-applying every second doesn't burst every second.
        private void PlayBurst(InventoryActiveStatusEffect effect, Vector3? hitPoint)
        {
            GameObject burst = effect.Definition.AppliedEffect;
            if (!Application.isPlaying || burst == null) return;
            InventoryStatusParticles particles = InventoryStatusParticles.Instance;
            if (particles != null) particles.Play(burst, transform, hitPoint ?? BodyCentre, effect.Definition.BurstScale);
        }

        // Optional: the looping aura flares when the effect stacks or is refreshed.
        private static void Pulse(InventoryActiveStatusEffect effect)
        {
            if (!effect.Definition.PulseOnStack || effect.Visual == null || InventoryMotion.Reduced()) return;
            // A few extra pieces from each layer (a quarter of what it can hold: a glow layer adds one, not a dozen).
            foreach (ParticleSystem system in effect.Visual.GetComponentsInChildren<ParticleSystem>())
                system.Emit(Mathf.Clamp(system.main.maxParticles / 4, 1, 12));
            effect.Pulses++;
        }

        /// <summary>Removes an effect now (all of its sources, or one).</summary>
        public bool Remove(InventoryStatusEffectDefinition effect, string source = null)
        {
            bool removed = false;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                InventoryActiveStatusEffect value = active[i];
                if (value.Definition != effect || source != null && value.Source != source) continue;
                SuppressIfGranted(value);
                RemoveAt(i, expired: false);
                removed = true;
            }
            return removed;
        }

        /// <summary>
        /// Removes every effect that is <paramref name="effect"/> or has <paramref name="tag"/> (for example every Curse),
        /// including ones an equipped item grants: those stay off until the item comes off. Returns how many were removed.
        /// </summary>
        public int RemoveMatching(InventoryStatusEffectDefinition effect, string tag)
        {
            int count = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                InventoryActiveStatusEffect value = active[i];
                if (value.Definition != effect && !value.Definition.HasTag(tag)) continue;
                SuppressIfGranted(value);
                RemoveAt(i, expired: false);
                count++;
            }
            return count;
        }

        private void SuppressIfGranted(InventoryActiveStatusEffect effect)
        {
            if (effect.IsPermanent && effect.Source.StartsWith(GrantPrefix, StringComparison.Ordinal))
                cured.Add(effect.Definition.EffectId + "|" + effect.Source);
        }

        // ─── Shields and guards (Addendum C) ────────────────────────────────────────────────────────────────────

        /// <summary>Raised when a guard changed a hit: absorbed by a shield, evaded, partly taken from another stat, or a death cheated.</summary>
        public event Action<InventoryGuardReport> Guarded;

        private void RaiseGuard(in InventoryGuardReport report)
        {
            Guarded?.Invoke(report);
            InventoryStatusEffects.RaiseGuarded(this, report);
        }

        // A shield that refills (Ward) does so after its recharge time without being hit. Returns true when one refilled.
        private static bool Recharge(InventoryActiveStatusEffect effect, float deltaTime)
        {
            float recharge = effect.Definition.ShieldRecharge;
            if (recharge <= 0f || effect.ShieldLeft >= effect.ShieldMax) return false;
            effect.SinceHit += deltaTime;
            if (effect.SinceHit < recharge) return false;
            effect.ShieldLeft = effect.ShieldMax;
            return true;
        }

        /// <summary>
        /// Runs this receiver's guards on <paramref name="amount"/> damage of <paramref name="damageType"/> (empty is physical)
        /// and returns what still reaches Health. In order: Evasion (when <paramref name="canEvade"/>; damage over time can't be
        /// evaded), shields, then Damage To Stat (<paramref name="toOtherStat"/> is taken from <see cref="InventoryStatusTotals.DamageToStatId"/>).
        /// <paramref name="roll"/> (0–1) replaces the evasion roll, for tests.
        /// </summary>
        public float AbsorbDamage(float amount, string damageType, bool canEvade, out float toOtherStat, float roll = -1f)
        {
            toOtherStat = 0f;
            if (amount <= 0f) return 0f;
            float incoming = amount;
            if (canEvade && totals.EvasionChance > 0f && (roll < 0f ? UnityEngine.Random.value : roll) < totals.EvasionChance)
            {
                RaiseGuard(new InventoryGuardReport(incoming, 0f, 0f, true, false, null));
                return 0f;
            }

            float absorbed = 0f;
            InventoryStatusEffectDefinition biggest = null;
            float biggestPart = 0f;
            bool changed = false;
            for (int i = active.Count - 1; i >= 0 && amount > 0f; i--)
            {
                InventoryActiveStatusEffect effect = active[i];
                if (effect.ShieldLeft <= 0f && effect.Definition.ShieldRecharge <= 0f) continue;
                effect.SinceHit = 0f;
                if (effect.ShieldLeft <= 0f || !effect.Definition.ShieldCovers(damageType)) continue;
                float part = Mathf.Min(effect.ShieldLeft, amount);
                effect.ShieldLeft -= part;
                amount -= part;
                absorbed += part;
                changed = true;
                if (part > biggestPart) { biggestPart = part; biggest = effect.Definition; }
                // A shield that can't refill breaks: its effect ends.
                if (effect.ShieldLeft <= 0.001f && effect.Definition.ShieldRecharge <= 0f)
                {
                    PlayBurst(effect, null);
                    RemoveAt(i, expired: false);
                }
            }

            if (amount > 0f && totals.DamageToStat > 0f)
            {
                toOtherStat = amount * totals.DamageToStat;
                amount -= toOtherStat;
            }
            if (changed) PushTotals();
            if (absorbed > 0f || toOtherStat > 0f) RaiseGuard(new InventoryGuardReport(incoming, absorbed, toOtherStat, false, false, biggest));
            return amount;
        }

        /// <summary>
        /// A hit is about to kill this target. When a "hit would kill me" trigger is ready it fires (its effects land, its
        /// cooldown starts) and this returns true: the caller leaves the target on 1 health.
        /// </summary>
        public bool TryCheatDeath()
        {
            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition _) in AllTriggers())
            {
                if (trigger.when != InventoryStatusTriggerWhen.AHitWouldKillMe || !trigger.HasEffects || !Ready(key)) continue;
                StartCooldown(key, trigger.cooldown);
                foreach (InventoryStatusEffectApplication value in trigger.effects) Apply(value, "trigger:" + key, 0f);
                PushTotals();
                RaiseGuard(new InventoryGuardReport(0f, 0f, 0f, false, true, null));
                return true;
            }
            return false;
        }

        private bool CheatDeathReady()
        {
            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition _) in AllTriggers())
                if (trigger.when == InventoryStatusTriggerWhen.AHitWouldKillMe && trigger.HasEffects && Ready(key)) return true;
            return false;
        }

        // ─── Damage and healing dealt by the status system ──────────────────────────────────────────────────────

        /// <summary>
        /// Deals <paramref name="amount"/> damage straight away (a burst, a reaction, bonus damage), through the targets like
        /// damage over time, so Malbers numbers show it in the damage type's colour. <paramref name="attacker"/> gets kill credit.
        /// </summary>
        public void TakeDamage(float amount, string damageType, GameObject attacker, string source = null, InventoryStatusEffectDefinition effect = null,
            string statId = "Health")
        {
            if (amount <= 0f || this == null) return;
            if (attacker != null) RememberAttacker(attacker);
            var tick = new InventoryStatusTick(effect, string.IsNullOrWhiteSpace(statId) ? "Health" : statId, amount, false, damageType ?? string.Empty, source);
            FindTargets();
            foreach (IInventoryStatusTarget target in targets) target?.ApplyTick(tick);
            Ticked?.Invoke(tick);
        }

        /// <summary>Heals <paramref name="amount"/> (scaled by Healing Received), through the targets.</summary>
        public void Heal(float amount, string statId = "Health", string source = null)
        {
            amount *= totals.HealingReceivedMultiplier;
            if (amount <= 0f || this == null) return;
            var tick = new InventoryStatusTick(null, string.IsNullOrWhiteSpace(statId) ? "Health" : statId, amount, true, string.Empty, source);
            FindTargets();
            foreach (IInventoryStatusTarget target in targets) target?.ApplyTick(tick);
            Ticked?.Invoke(tick);
        }

        /// <summary>How full a stat is (0–1), or −1 when no target can tell.</summary>
        public float StatFraction(string statId = "Health")
        {
            FindTargets();
            foreach (IInventoryStatusTarget target in targets)
                if (target is IInventoryStatusVitals vitals && vitals.TryGetFraction(statId, out float fraction)) return Mathf.Clamp01(fraction);
            return -1f;
        }

        /// <summary>True when an active effect has <paramref name="tag"/>.</summary>
        public bool HasEffectWithTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return false;
            foreach (InventoryActiveStatusEffect effect in active)
                if (effect.Definition.HasTag(tag)) return true;
            return false;
        }

        // ─── Hits, kills and triggers ───────────────────────────────────────────────────────────────────────────

        private const float KillCreditSeconds = 5f;
        private GameObject lastAttacker;
        private float lastAttackedAt = -100f;
        private bool dead;
        private int struckFrame = -1;
        private GameObject struckBy;
        private readonly Dictionary<string, float> cooldownUntil = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly List<string> cooldownBuffer = new List<string>();
        private float nextCooldownCheck;
        private readonly HashSet<string> lowFired = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<(InventoryStatusTrigger, string, InventoryItemDefinition)> triggerBuffer = new List<(InventoryStatusTrigger, string, InventoryItemDefinition)>();

        /// <summary>
        /// Set by an integration that reports this object's real hits itself (the Malbers adapter listens to the damageable),
        /// so <see cref="InventoryStatusEffects.ReportHit"/> doesn't count them twice.
        /// </summary>
        public bool ReportsOwnHits { get; set; }

        /// <summary>Raised when this target dies (its Health ran out): the target, and who gets the credit (or null).</summary>
        public event Action<InventoryStatusReceiver, GameObject> Died;

        /// <summary>The character that hit or harmed this target in the last few seconds, or null.</summary>
        public GameObject LastAttacker => lastAttacker != null && Time.time - lastAttackedAt <= KillCreditSeconds ? lastAttacker : null;

        public bool IsDead => dead;

        internal void RememberAttacker(GameObject attacker)
        {
            if (attacker == null || attacker == gameObject) return;
            lastAttacker = attacker;
            lastAttackedAt = Time.time;
        }

        /// <summary>
        /// This target took a real hit (never damage over time). Ends effects that end after hits taken, fires "when struck"
        /// triggers (on the attacker when they say so), and sets off weapon-hit reactions. Several damage events in one frame
        /// from one attacker count once.
        /// </summary>
        public void NotifyStruck(GameObject attacker, Vector3? hitPoint = null)
        {
            if (Time.frameCount == struckFrame && attacker == struckBy) return;
            struckFrame = Time.frameCount;
            struckBy = attacker;
            if (attacker != null) RememberAttacker(attacker);
            UseUpHits(InventoryStatusEndsAfter.HitsTaken);
            TryWeaponHitReaction(attacker, hitPoint);

            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition _) in AllTriggers())
            {
                if (trigger.when != InventoryStatusTriggerWhen.IAmStruck || !trigger.HasEffects) continue;
                bool other = trigger.Target == InventoryStatusTriggerTarget.TheOther;
                if (other && attacker == null) continue;
                string slot = other ? key + "@" + attacker.GetEntityId() : key;
                if (!Ready(slot) || !Roll(trigger.chance)) continue;
                StartCooldown(slot, trigger.cooldown);
                foreach (InventoryStatusEffectApplication value in trigger.effects)
                {
                    if (value?.effect == null) continue;
                    if (other)
                    {
                        InventoryStatusReceiver them = InventoryStatusEffects.GetOrAddReceiver(attacker);
                        if (them != null && them != this) them.Apply(value, "struck:" + key, -1f, null, gameObject);
                    }
                    else Apply(value, "trigger:" + key, -1f, null, null);
                }
            }
            if (attacker != null) lastHitWasSpell = false;
            CastStruckSpells(attacker);
            NotifyDamaged();
        }

        /// <summary>
        /// This character landed a real hit (<see cref="InventoryStatusEffects.ReportHit"/> calls it). Ends effects that end
        /// after hits dealt, heals by Lifesteal, and fires "when I hit" triggers: the hitting item's own, and those of worn
        /// gear that isn't a weapon.
        /// </summary>
        public void NotifyHitDealt(in InventoryHitReport report)
        {
            UseUpHits(InventoryStatusEndsAfter.HitsDealt);
            if (totals.Lifesteal > 0f && report.Damage > 0f) Heal(report.Damage * totals.Lifesteal, "Health", "lifesteal");
            GameObject other = report.Target != null ? InventoryStatusEffects.ResolveCharacter(report.Target) : null;
            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition item) in AllTriggers())
            {
                if (trigger.when != InventoryStatusTriggerWhen.IHitSomething || !trigger.HasEffects) continue;
                bool hitter = item == null || item == report.Item || item.Category != InventoryItemCategory.Weapon;
                if (!hitter || !Ready(key) || !Roll(trigger.chance)) continue;
                StartCooldown(key, trigger.cooldown);
                foreach (InventoryStatusEffectApplication value in trigger.effects)
                {
                    if (value?.effect == null) continue;
                    if (trigger.Target == InventoryStatusTriggerTarget.TheOther)
                    {
                        if (other != null) InventoryStatusEffects.Apply(other, value, "hit:" + key, report.Point, gameObject);
                    }
                    else Apply(value, "trigger:" + key, -1f, null, null);
                }
            }
            CastHitSpells(report, other);
        }

        /// <summary>This character killed <paramref name="victim"/>: fires "when I kill" triggers and casts On kill spells.</summary>
        public void NotifyKill(GameObject victim)
        {
            InventoryStatusReceiver fallen = victim != null ? victim.GetComponent<InventoryStatusReceiver>() : null;
            // A kill by a spell never casts On kill spells (Soulfire can't chain on its own kills).
            if (fallen == null || !fallen.lastHitWasSpell)
                CastSpells(InventorySpellWhen.OnKill, victim != null ? victim.transform.position : transform.position,
                    victim != null ? victim.transform.position - transform.position : transform.forward, victim);
            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition _) in AllTriggers())
            {
                if (trigger.when != InventoryStatusTriggerWhen.IKillSomething || !trigger.HasEffects || !Ready(key) || !Roll(trigger.chance)) continue;
                StartCooldown(key, trigger.cooldown);
                foreach (InventoryStatusEffectApplication value in trigger.effects) Apply(value, "trigger:" + key, -1f, null, null);
            }
        }

        /// <summary>Damage landed on this target: checks "health falls below" triggers (and re-arms them above the line).</summary>
        public void NotifyDamaged()
        {
            CheckLowHealthSpells();
            float health = -2f;
            foreach ((InventoryStatusTrigger trigger, string key, InventoryItemDefinition _) in AllTriggers())
            {
                if (trigger.when != InventoryStatusTriggerWhen.MyHealthFallsBelow || !trigger.HasEffects) continue;
                if (health < -1f) health = StatFraction("Health");
                if (health < 0f) return;
                bool below = health * 100f < trigger.healthPercent;
                if (!below)
                {
                    if (lowFired.Remove(key)) RemoveSource("trigger:" + key);
                    continue;
                }
                if (lowFired.Contains(key) || health <= 0f || !Ready(key) || !Roll(trigger.chance)) continue;
                lowFired.Add(key);
                StartCooldown(key, trigger.cooldown);
                foreach (InventoryStatusEffectApplication value in trigger.effects) Apply(value, "trigger:" + key, -1f, null, null);
            }
        }

        /// <summary>Healing landed: re-arms "health falls below" triggers whose line health is back above.</summary>
        public void NotifyHealed()
        {
            if (lowFired.Count == 0 && spellLowFired.Count == 0) return;
            NotifyDamaged();
        }

        /// <summary>
        /// This target died (its Health ran out). Effects that spread on death jump to others nearby, and the character that
        /// harmed it in the last few seconds gets the kill. Reported once until it has health again.
        /// </summary>
        public void NotifyDied()
        {
            if (dead) return;
            dead = true;
            GameObject killer = LastAttacker;
            foreach (InventoryActiveStatusEffect effect in active.ToArray())
            {
                InventoryStatusEffectDefinition definition = effect.Definition;
                if (definition.SpreadOnDeath <= 0) continue;
                InventoryStatusEffects.ApplyNearby(gameObject, transform.position, definition.SpreadRadius, definition.SpreadOnDeath,
                    new InventoryStatusEffectApplication(definition), "spread:" + definition.EffectId, effect.Attacker ?? killer, null);
            }
            Died?.Invoke(this, killer);
            InventoryStatusEffects.RaiseDied(this, killer);
            if (killer != null)
            {
                InventoryStatusReceiver credit = killer.GetComponent<InventoryStatusReceiver>();
                if (credit != null && credit != this) credit.NotifyKill(gameObject);
            }
        }

        /// <summary>The target has health again (respawned or revived): it can die again.</summary>
        public void NotifyAlive() => dead = false;

        // Effects that end after hits: one hit used up, and ended at zero.
        private void UseUpHits(InventoryStatusEndsAfter kind)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                InventoryActiveStatusEffect effect = active[i];
                if (effect.Definition.EndsAfter != kind) continue;
                effect.HitsLeft--;
                if (effect.HitsLeft <= 0) { PlayBurst(effect, null); RemoveAt(i, expired: false); }
            }
        }

        private void RemoveSource(string source)
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (active[i].Source == source) RemoveAt(i, expired: false);
        }

        private bool Ready(string key) => !cooldownUntil.TryGetValue(key, out float until) || Time.time >= until;

        private void StartCooldown(string key, float seconds)
        {
            if (seconds <= 0f) return;
            cooldownUntil[key] = Time.time + seconds;
            PushTotals();
        }

        /// <summary>Seconds before a trigger can fire again (0 when ready). Keys are as <see cref="AllTriggers"/> makes them.</summary>
        public float CooldownLeft(string key) => cooldownUntil.TryGetValue(key, out float until) ? Mathf.Max(0f, until - Time.time) : 0f;

        private static bool Roll(float chance) => chance >= 0.999f || UnityEngine.Random.value < chance;

        /// <summary>
        /// Every trigger this object has now: its own, and on the player those of each equipped item and its enchantment.
        /// Each comes with a stable key (for cooldowns) and the item carrying it (null for the object's own).
        /// </summary>
        public IReadOnlyList<(InventoryStatusTrigger Trigger, string Key, InventoryItemDefinition Item)> AllTriggers()
        {
            triggerBuffer.Clear();
            if (triggers != null)
                for (int i = 0; i < triggers.Count; i++)
                    if (triggers[i] != null) triggerBuffer.Add((triggers[i], "own#" + i, null));
            if (boundEquipment != null && boundContainer != null)
                foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
                {
                    if (string.IsNullOrEmpty(slot.InstanceId) || !boundContainer.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) || state.IsEmpty) continue;
                    IReadOnlyList<InventoryStatusTrigger> own = state.Definition.Triggers;
                    for (int i = 0; i < own.Count; i++)
                        if (own[i] != null) triggerBuffer.Add((own[i], state.Definition.ItemId + "#" + i, state.Definition));
                    InventoryEnchantmentDefinition enchantment = EnchantmentOf(state);
                    if (enchantment == null) continue;
                    for (int i = 0; i < enchantment.Triggers.Count; i++)
                        if (enchantment.Triggers[i] != null) triggerBuffer.Add((enchantment.Triggers[i], enchantment.EnchantmentId + "#" + i, state.Definition));
                }
            return triggerBuffer.ToArray();
        }

        /// <summary>Sets the triggers this object always has.</summary>
        public void SetTriggers(IEnumerable<InventoryStatusTrigger> values)
        {
            triggers = new List<InventoryStatusTrigger>(values ?? Array.Empty<InventoryStatusTrigger>());
            PushTotals();
        }

        // ─── Spells ─────────────────────────────────────────────────────────────────────────────────────────────

        private readonly HashSet<string> spellLowFired = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<(InventoryEnchantmentDefinition Enchantment, InventoryItemDefinition Item)> spellBuffer =
            new List<(InventoryEnchantmentDefinition, InventoryItemDefinition)>();
        private bool lastHitWasSpell;

        /// <summary>The last hit on this target came from a spell (its kill then casts no On kill spells).</summary>
        public void MarkSpellHit() => lastHitWasSpell = true;

        /// <summary>Equipped gear whose enchantment casts a spell, with the item carrying it (the player's loadout).</summary>
        public IReadOnlyList<(InventoryEnchantmentDefinition Enchantment, InventoryItemDefinition Item)> EquippedSpells()
        {
            spellBuffer.Clear();
            if (boundEquipment == null || boundContainer == null) return spellBuffer;
            foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
            {
                if (string.IsNullOrEmpty(slot.InstanceId) || !boundContainer.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) || state.IsEmpty) continue;
                InventoryEnchantmentDefinition enchantment = EnchantmentOf(state);
                if (enchantment == null || !enchantment.HasSpell || !enchantment.Spell.Accepts(state.Definition)) continue;
                spellBuffer.Add((enchantment, state.Definition));
            }
            return spellBuffer;
        }

        /// <summary>The first equipped weapon (spells on gear that is not a weapon take their damage from it), or null.</summary>
        public InventoryItemDefinition EquippedWeapon()
        {
            if (boundEquipment == null || boundContainer == null) return null;
            foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
                if (!string.IsNullOrEmpty(slot.InstanceId) && boundContainer.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) &&
                    !state.IsEmpty && state.Definition.Category == InventoryItemCategory.Weapon)
                    return state.Definition;
            return null;
        }

        /// <summary>
        /// Casts every equipped spell that fires on <paramref name="when"/> (On land, While sprinting... for any gear), starting
        /// at <paramref name="origin"/> and heading along <paramref name="forward"/>. Integrations call it for the moments
        /// they see; hits, kills, being struck and low health are raised here already. Returns how many were cast.
        /// </summary>
        public int CastSpells(InventorySpellWhen when, Vector3 origin, Vector3 forward, GameObject target = null, float strength = 0f)
        {
            int cast = 0;
            foreach ((InventoryEnchantmentDefinition enchantment, InventoryItemDefinition item) in EquippedSpells().ToArray())
            {
                if (enchantment.Spell.when != when) continue;
                if (InventorySpellCaster.Raise(when, gameObject, enchantment, item, origin, forward, target, strength) != null) cast++;
            }
            return cast;
        }

        private void CastStruckSpells(GameObject attacker)
        {
            if (boundEquipment == null) return;
            float health = -2f;
            foreach ((InventoryEnchantmentDefinition enchantment, InventoryItemDefinition item) in EquippedSpells().ToArray())
            {
                InventoryEnchantmentSpell spell = enchantment.Spell;
                if (spell.when != InventorySpellWhen.OnStruck) continue;
                if (spell.healthPercent > 0f)
                {
                    if (health < -1f) health = StatFraction("Health");
                    if (health < 0f || health * 100f >= spell.healthPercent) continue;
                }
                InventorySpellCaster.Raise(InventorySpellWhen.OnStruck, gameObject, enchantment, item, transform.position, transform.forward, attacker);
            }
        }

        private void CastHitSpells(in InventoryHitReport report, GameObject other)
        {
            InventoryEnchantmentDefinition enchantment = report.Enchantment;
            if (enchantment == null || !enchantment.HasSpell || report.Item == null || !enchantment.Spell.Accepts(report.Item)) return;
            InventorySpellWhen when = report.Item.IsRangedWeapon ? InventorySpellWhen.OnBowHit : InventorySpellWhen.OnHit;
            if (enchantment.Spell.when != when) return;
            Vector3 point = report.Point ?? (other != null ? other.transform.position : transform.position);
            Vector3 forward = other != null ? other.transform.position - transform.position : transform.forward;
            InventorySpellCaster.Raise(when, gameObject, enchantment, report.Item, other != null ? other.transform.position : point, forward, other);
        }

        private void CheckLowHealthSpells()
        {
            if (boundEquipment == null) return;
            float health = -2f;
            foreach ((InventoryEnchantmentDefinition enchantment, InventoryItemDefinition item) in EquippedSpells().ToArray())
            {
                InventoryEnchantmentSpell spell = enchantment.Spell;
                if (spell.when != InventorySpellWhen.OnHealthBelow) continue;
                if (health < -1f) health = StatFraction("Health");
                if (health < 0f) return;
                string key = enchantment.EnchantmentId ?? enchantment.name;
                if (health * 100f >= spell.healthPercent) { spellLowFired.Remove(key); continue; }
                if (health <= 0f || !spellLowFired.Add(key)) continue;
                InventorySpellCaster.Raise(InventorySpellWhen.OnHealthBelow, gameObject, enchantment, item, transform.position, transform.forward);
            }
        }

        // ─── Reactions ──────────────────────────────────────────────────────────────────────────────────────────

        private readonly Dictionary<InventoryStatusReaction, float> reactedAt = new Dictionary<InventoryStatusReaction, float>();

        /// <summary>Raised when a reaction happens on this target.</summary>
        public event Action<InventoryStatusReaction> Reacted;

        // An effect is landing: the first reaction in the catalog whose parts match this target's effects happens.
        private bool TryReact(InventoryStatusEffectDefinition incoming, GameObject attacker, Vector3? hitPoint, out bool blocked)
        {
            blocked = false;
            IReadOnlyList<InventoryStatusReaction> reactions = InventoryStatusEffects.Reactions;
            if (reactions == null || reactions.Count == 0 || active.Count == 0) return false;
            foreach (InventoryStatusReaction reaction in reactions)
            {
                if (reaction == null || reaction.Trigger != InventoryStatusReactionTrigger.ReceivesEffect || !CoolingDown(reaction)) continue;
                bool forward = reaction.MatchesReceives(incoming) && HasMatching(reaction, true);
                bool backward = !forward && reaction.EitherOrder && reaction.MatchesHas(incoming) && HasMatching(reaction, false);
                if (!forward && !backward) continue;
                // Either order: whatever the target had is removed, whichever part it was.
                RunReaction(reaction, attacker, hitPoint, forward);
                blocked = reaction.BlockWhatItReceived;
                return true;
            }
            return false;
        }

        // A real hit landed on a target that may have the first part of a weapon-hit reaction (Frozen + a hit = Shatter).
        private void TryWeaponHitReaction(GameObject attacker, Vector3? hitPoint)
        {
            IReadOnlyList<InventoryStatusReaction> reactions = InventoryStatusEffects.Reactions;
            if (reactions == null || active.Count == 0) return;
            foreach (InventoryStatusReaction reaction in reactions)
            {
                if (reaction == null || reaction.Trigger != InventoryStatusReactionTrigger.WeaponHit || !CoolingDown(reaction) || !HasMatching(reaction, true)) continue;
                RunReaction(reaction, attacker, hitPoint, true);
                return;
            }
        }

        private bool CoolingDown(InventoryStatusReaction reaction) =>
            !reactedAt.TryGetValue(reaction, out float at) || Time.time - at >= reaction.Cooldown;

        private bool HasMatching(InventoryStatusReaction reaction, bool firstPart)
        {
            foreach (InventoryActiveStatusEffect effect in active)
                if (firstPart ? reaction.MatchesHas(effect.Definition) : reaction.MatchesReceives(effect.Definition)) return true;
            return false;
        }

        /// <summary>Makes <paramref name="reaction"/> happen on this target now (the Codex and tests use it; effects land as a reaction's do).</summary>
        public void ForceReaction(InventoryStatusReaction reaction, GameObject attacker = null) => RunReaction(reaction, attacker, null, true);

        private void RunReaction(InventoryStatusReaction reaction, GameObject attacker, Vector3? hitPoint, bool forward)
        {
            if (reaction == null) return;
            reactedAt[reaction] = Time.time;
            GameObject credit = attacker != null ? attacker : CreditFromEffects(reaction);
            if (reaction.RemoveWhatItHad)
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    InventoryStatusEffectDefinition definition = active[i].Definition;
                    if (forward ? reaction.MatchesHas(definition) : reaction.MatchesReceives(definition))
                    {
                        SuppressIfGranted(active[i]);
                        RemoveAt(i, expired: false);
                    }
                }
            Vector3 where = hitPoint ?? BodyCentre;
            if (Application.isPlaying && reaction.BurstEffect != null)
            {
                InventoryStatusParticles particles = InventoryStatusParticles.Instance;
                if (particles != null) particles.Play(reaction.BurstEffect, transform, where, 1f);
            }
            foreach (InventoryStatusEffectApplication value in reaction.Apply)
                if (value?.effect != null) Apply(value, "reaction:" + reaction.ReactionId, -1f, hitPoint, credit, fromReaction: true);
            if (reaction.BurstDamage > 0f) TakeDamage(reaction.BurstDamage, reaction.DamageType, credit, "reaction:" + reaction.ReactionId);
            if (reaction.LeavesArea) InventoryStatusEffects.LeaveArea(reaction, transform.position, credit);
            Reacted?.Invoke(reaction);
            InventoryStatusEffects.RaiseReacted(this, reaction);
        }

        private GameObject CreditFromEffects(InventoryStatusReaction reaction)
        {
            foreach (InventoryActiveStatusEffect effect in active)
                if (effect.Attacker != null && reaction.MatchesHas(effect.Definition)) return effect.Attacker;
            return LastAttacker;
        }

        // ─── Player rules (used by the inventory) ───────────────────────────────────────────────────────────────

        /// <summary>True when this equipped item instance can't be unequipped; <paramref name="cause"/> is the curse.</summary>
        public bool IsInstanceLocked(string instanceId, out InventoryStatusEffectDefinition cause)
        {
            cause = null;
            if (string.IsNullOrEmpty(instanceId) || !totals.LockAllEquipped && !totals.LockedInstances.Contains(instanceId)) return false;
            string source = GrantSource(instanceId);
            foreach (InventoryActiveStatusEffect effect in active)
                if (effect.Definition.Has(InventoryStatusModifierKind.LockEquipped) && (effect.Source == source || cause == null)) cause = effect.Definition;
            return true;
        }

        /// <summary>True when items can't be used; <paramref name="cause"/> is the effect stopping them.</summary>
        public bool IsItemUseBlocked(out InventoryStatusEffectDefinition cause)
        {
            cause = null;
            if (!totals.ItemUseBlocked) return false;
            foreach (InventoryActiveStatusEffect effect in active)
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                    if (modifier != null && modifier.kind == InventoryStatusModifierKind.BlockItemUse && string.IsNullOrWhiteSpace(modifier.tag))
                    {
                        cause = effect.Definition;
                        return true;
                    }
            return true;
        }

        /// <summary>
        /// True when <paramref name="item"/> can't be used: every item is blocked (Silenced), or a Block Item Use with a tag
        /// covers it because its use applies an effect with that tag (Nauseous: Food).
        /// </summary>
        public bool IsItemUseBlocked(InventoryItemDefinition item, out InventoryStatusEffectDefinition cause)
        {
            if (IsItemUseBlocked(out cause)) return true;
            if (item == null) return false;
            foreach (InventoryActiveStatusEffect effect in active)
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                    if (modifier != null && modifier.kind == InventoryStatusModifierKind.BlockItemUse && !string.IsNullOrWhiteSpace(modifier.tag) &&
                        UseApplies(item, modifier.tag))
                    {
                        cause = effect.Definition;
                        return true;
                    }
            return false;
        }

        private static bool UseApplies(InventoryItemDefinition item, string tag)
        {
            foreach (InventoryItemAction action in item.GetActions(InventoryItemActionPhase.Use))
                if (action is InventoryApplyStatusEffectAction apply)
                    foreach (InventoryStatusEffectApplication value in apply.Effects)
                        if (value?.effect != null && value.effect.HasTag(tag)) return true;
            return false;
        }

        /// <summary>
        /// Tell the receiver the player was hit. With a Lose Grip effect the held weapon may go back in the bag (or fall to
        /// the ground). <paramref name="roll"/> (0–1) replaces the random roll, for tests. Returns true when a weapon was lost.
        /// </summary>
        public bool NotifyHitTaken(float roll = -1f)
        {
            if (!isPlayer || totals.LoseGripChance <= 0f || loadout == null) return false;
            if ((roll < 0f ? UnityEngine.Random.value : roll) >= totals.LoseGripChance) return false;
            if (!loadout.TryLoseGrip(totals.LoseGripIntoWorld, out InventoryItemDefinition weapon) || weapon == null) return false;
            InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                InventoryLocalization.Get("inventory-v3.status.grip.title", "Lost your grip"),
                totals.LoseGripIntoWorld
                    ? InventoryLocalization.Format("inventory-v3.status.grip.dropped", "{0} fell to the ground.", weapon.DisplayName)
                    : InventoryLocalization.Format("inventory-v3.status.grip.bagged", "{0} slipped from your hands.", weapon.DisplayName));
            LostGrip?.Invoke(weapon);
            return true;
        }

        /// <summary>Removes every effect of one kind, or all of them.</summary>
        public void Clear(InventoryStatusEffectCategory? category = null)
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (!category.HasValue || active[i].Definition.Category == category.Value) RemoveAt(i, expired: false);
        }

        public bool Has(InventoryStatusEffectDefinition effect) => Find(effect, null, false) != null || Find(effect, null, true) != null;
        public int Stacks(InventoryStatusEffectDefinition effect) => Find(effect, null, false)?.Stacks ?? Find(effect, null, true)?.Stacks ?? 0;
        public float TimeLeft(InventoryStatusEffectDefinition effect) => Find(effect, null, false)?.TimeLeft ?? 0f;

        private InventoryActiveStatusEffect Find(InventoryStatusEffectDefinition effect, string source, bool permanent)
        {
            foreach (InventoryActiveStatusEffect value in active)
                if (value.Definition == effect && value.IsPermanent == permanent && (source == null || value.Source == source)) return value;
            return null;
        }

        /// <summary>Combined resistance (0–1) to an effect from this object and what it wears.</summary>
        public float Resistance(InventoryStatusEffectDefinition effect)
        {
            resistanceBuffer.Clear();
            CollectResistances(null);
            return InventoryStatusResistance.Combine(resistanceBuffer, effect);
        }

        /// <summary>
        /// Every source of resistance to <paramref name="effect"/>, as (label, percent): this object, each worn item, each
        /// enchantment, and providers. The same parts <see cref="Resistance"/> combines. Returns how many it added.
        /// </summary>
        public int ResistanceSources(InventoryStatusEffectDefinition effect, List<(string Label, float Percent)> into)
        {
            if (into == null || effect == null) return 0;
            int before = into.Count;
            resistanceBuffer.Clear();
            CollectResistances((label, list) =>
            {
                float part = InventoryStatusResistance.Combine(list, effect);
                if (part > 0.0001f) into.Add((label, part * 100f));
            });
            return into.Count - before;
        }

        // Adds every resistance list to the buffer, and reports each list with its owner's name when asked.
        private void CollectResistances(Action<string, IEnumerable<InventoryStatusResistance>> report)
        {
            resistanceBuffer.AddRange(resistances);
            report?.Invoke(InventoryLocalization.Get("inventory-v3.status.resist-own", "Natural"), resistances);
            if (boundEquipment != null && boundContainer != null)
                foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
                    if (!string.IsNullOrEmpty(slot.InstanceId) && boundContainer.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) && !state.IsEmpty)
                    {
                        resistanceBuffer.AddRange(state.Definition.StatusResistances);
                        report?.Invoke(state.Definition.DisplayName, state.Definition.StatusResistances);
                        InventoryEnchantmentDefinition enchantment = EnchantmentOf(state);
                        if (enchantment == null) continue;
                        resistanceBuffer.AddRange(enchantment.StatusResistances);
                        report?.Invoke(enchantment.DisplayName, enchantment.StatusResistances);
                    }
            foreach (InventoryActiveStatusEffect effect in active)
            {
                List<InventoryStatusResistance> granted = null;
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                    if (modifier != null && modifier.kind == InventoryStatusModifierKind.GrantResistance && !string.IsNullOrWhiteSpace(modifier.tag))
                        (granted ?? (granted = new List<InventoryStatusResistance>())).Add(new InventoryStatusResistance { tag = modifier.tag, percent = Mathf.Clamp(modifier.value, 0f, 100f) });
                if (granted == null) continue;
                resistanceBuffer.AddRange(granted);
                report?.Invoke(effect.Definition.DisplayName, granted);
            }
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
                if (behaviour is IInventoryStatusResistanceProvider provider && provider.StatusResistances != null)
                {
                    resistanceBuffer.AddRange(provider.StatusResistances);
                    report?.Invoke(behaviour.GetType().Name.Replace("Inventory", string.Empty), provider.StatusResistances);
                }
        }

        // ─── Time ───────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Advances every effect. Runs each frame on game time; tests call it directly.</summary>
        public void Tick(float deltaTime)
        {
            // A trigger's cooldown running out can make a guard ready again (Phoenix), with no effect changing.
            if (cooldownUntil.Count > 0 && Time.time >= nextCooldownCheck)
            {
                nextCooldownCheck = Time.time + 0.25f;
                cooldownBuffer.Clear();
                foreach (KeyValuePair<string, float> pair in cooldownUntil) if (Time.time >= pair.Value) cooldownBuffer.Add(pair.Key);
                foreach (string key in cooldownBuffer) cooldownUntil.Remove(key);
                if (cooldownBuffer.Count > 0) PushTotals();
            }
            if (deltaTime <= 0f || active.Count == 0) return;
            if (isPlayer && totals.DurabilityDrainPerSecond > 0f) DrainDurability(deltaTime);
            bool refilled = false;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                InventoryActiveStatusEffect effect = active[i];
                float step = effect.IsPermanent ? deltaTime : Mathf.Min(deltaTime, effect.TimeLeft);
                RunTicks(effect, step, flush: false);
                refilled |= Recharge(effect, deltaTime);
                if (effect.IsPermanent) continue;
                effect.TimeLeft -= deltaTime;
                if (effect.TimeLeft > 0f) continue;
                RunTicks(effect, 0f, flush: true);
                if (i >= active.Count || active[i] != effect) continue; // a tick's damage already removed it (the target died)
                RemoveAt(i, expired: true);
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                    if (modifier != null && modifier.kind == InventoryStatusModifierKind.BurstDamage && modifier.timing == InventoryStatusBurstTiming.WhenItRunsOut)
                        TakeDamage(modifier.value * effect.Stacks, effect.Definition.DamageType, effect.Attacker, effect.Source, effect.Definition);
            }
            if (refilled) PushTotals();
        }

        // Damage and healing are summed and sent once a second; the last part of a second is sent when the effect ends.
        private void RunTicks(InventoryActiveStatusEffect effect, float step, bool flush)
        {
            IReadOnlyList<InventoryStatusModifier> modifiers = effect.Definition.Modifiers;
            for (int m = 0; m < modifiers.Count && m < effect.TickTimers.Length; m++)
            {
                InventoryStatusModifier modifier = modifiers[m];
                if (modifier == null) continue;
                bool damage = modifier.kind == InventoryStatusModifierKind.DamageOverTime;
                if (!damage && modifier.kind != InventoryStatusModifierKind.HealOverTime) continue;
                effect.TickTimers[m] += step;
                while (effect.TickTimers[m] >= 1f)
                {
                    effect.TickTimers[m] -= 1f;
                    SendTick(effect, modifier, 1f, !damage);
                }
                if (flush && effect.TickTimers[m] > 0.001f)
                {
                    SendTick(effect, modifier, effect.TickTimers[m], !damage);
                    effect.TickTimers[m] = 0f;
                }
            }
        }

        private void SendTick(InventoryActiveStatusEffect effect, InventoryStatusModifier modifier, float seconds, bool heal)
        {
            float amount = Mathf.Abs(modifier.value) * effect.Stacks * seconds;
            if (heal) amount *= totals.HealingReceivedMultiplier;
            if (amount <= 0f) return;
            var tick = new InventoryStatusTick(effect.Definition, string.IsNullOrWhiteSpace(modifier.statId) ? "Health" : modifier.statId,
                amount, heal, effect.Definition.DamageType, effect.Source);
            if (!heal && effect.Attacker != null) RememberAttacker(effect.Attacker);
            FindTargets();
            foreach (IInventoryStatusTarget target in targets) target?.ApplyTick(tick);
            Ticked?.Invoke(tick);
        }

        private float drainCarry;

        // Durability is whole numbers: the drain builds up and is taken from every equipped item a point at a time.
        private void DrainDurability(float deltaTime)
        {
            drainCarry += totals.DurabilityDrainPerSecond * deltaTime;
            int whole = Mathf.FloorToInt(drainCarry);
            if (whole <= 0 || inventory == null || boundEquipment == null) return;
            drainCarry -= whole;
            foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
                if (!string.IsNullOrEmpty(slot.InstanceId)) inventory.DamageInstance(slot.InstanceId, whole);
        }

        private void RemoveAt(int index, bool expired)
        {
            InventoryActiveStatusEffect effect = active[index];
            active.RemoveAt(index);
            DestroyVisual(effect);
            Version++;
            PushTotals();
            if (expired) Expired?.Invoke(effect);
            else Removed?.Invoke(effect);
            Changed?.Invoke();
        }

        // ─── Totals ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The combined changes of every active effect, computed fresh.</summary>
        public InventoryStatusTotals Compute()
        {
            var result = new InventoryStatusTotals();
            float dealt = 0f, taken = 0f, move = 1f, carry = 0f, luck = 0f, healing = 0f, dodge = 1f;
            foreach (InventoryActiveStatusEffect effect in active)
            {
                foreach (InventoryStatusModifier modifier in effect.Definition.Modifiers)
                {
                    if (modifier == null) continue;
                    float scaled = modifier.value * effect.Stacks;
                    switch (modifier.kind)
                    {
                        case InventoryStatusModifierKind.MoveSpeed: move *= Mathf.Max(0f, 1f + scaled / 100f); break;
                        case InventoryStatusModifierKind.DamageDealt: dealt += scaled; break;
                        case InventoryStatusModifierKind.DamageTaken: taken += scaled; break;
                        case InventoryStatusModifierKind.Root: result.Rooted = true; break;
                        case InventoryStatusModifierKind.Stun: result.Stunned = result.Rooted = true; break;
                        case InventoryStatusModifierKind.StatRegeneration:
                            string stat = string.IsNullOrWhiteSpace(modifier.statId) ? "Health" : modifier.statId;
                            result.RegenerationPercent.TryGetValue(stat, out float sum);
                            result.RegenerationPercent[stat] = sum + scaled;
                            break;
                        case InventoryStatusModifierKind.BlockItemUse: if (string.IsNullOrWhiteSpace(modifier.tag)) result.ItemUseBlocked = true; break;
                        case InventoryStatusModifierKind.LockEquipped:
                            if (effect.IsPermanent && effect.Source.StartsWith(GrantPrefix, StringComparison.Ordinal))
                                result.LockedInstances.Add(effect.Source.Substring(GrantPrefix.Length));
                            else result.LockAllEquipped = true;
                            break;
                        case InventoryStatusModifierKind.DurabilityDrain: result.DurabilityDrainPerSecond += Mathf.Max(0f, scaled); break;
                        case InventoryStatusModifierKind.CarryWeight: carry += scaled; break;
                        case InventoryStatusModifierKind.LootLuck:
                            luck += scaled;
                            if (scaled > 0f) result.LootExtraRolls = 1;
                            break;
                        case InventoryStatusModifierKind.VendorBuyPrice: result.VendorBuyPercent += scaled; break;
                        case InventoryStatusModifierKind.VendorSellPrice: result.VendorSellPercent += scaled; break;
                        case InventoryStatusModifierKind.CraftingBonus: result.CraftingBonus += scaled / 100f; break;
                        case InventoryStatusModifierKind.LoseGrip:
                            result.LoseGripChance = Mathf.Max(result.LoseGripChance, Mathf.Clamp01(scaled / 100f));
                            result.LoseGripIntoWorld |= modifier.dropIntoWorld;
                            break;
                        case InventoryStatusModifierKind.MuffleAudio: result.MuffleStrength = Mathf.Max(result.MuffleStrength, Mathf.Clamp01(scaled / 100f)); break;
                        case InventoryStatusModifierKind.MovementInput:
                            if (modifier.inputMode == InventoryStatusInputMode.Reverse) result.MovementReversed = true;
                            else result.MovementDrift = Mathf.Max(result.MovementDrift, Mathf.Clamp01(scaled / 100f));
                            break;
                        case InventoryStatusModifierKind.HealingReceived: healing += scaled; break;
                        case InventoryStatusModifierKind.MaxStat:
                            string maxStat = string.IsNullOrWhiteSpace(modifier.statId) ? "Health" : modifier.statId;
                            result.MaxStatPercent.TryGetValue(maxStat, out float maxSum);
                            result.MaxStatPercent[maxStat] = maxSum + scaled;
                            break;
                        case InventoryStatusModifierKind.Evasion: dodge *= 1f - Mathf.Clamp01(scaled / 100f); break;
                        case InventoryStatusModifierKind.DamageToStat:
                            if (scaled > result.DamageToStat * 100f)
                            {
                                result.DamageToStat = Mathf.Clamp01(scaled / 100f);
                                result.DamageToStatId = string.IsNullOrWhiteSpace(modifier.statId) ? "Stamina" : modifier.statId;
                            }
                            break;
                        case InventoryStatusModifierKind.Lifesteal: result.Lifesteal += Mathf.Max(0f, scaled) / 100f; break;
                    }
                }
                result.ShieldPoints += effect.ShieldLeft;
            }
            result.EvasionChance = 1f - dodge;
            result.HealingReceivedMultiplier = Mathf.Max(0f, 1f + healing / 100f);
            result.CanCheatDeath = CheatDeathReady();
            result.CarryWeightMultiplier = Mathf.Max(InventoryStatusTotals.MinimumCarryMultiplier, 1f + carry / 100f);
            result.LootChanceMultiplier = Mathf.Max(0f, 1f + luck / 100f);
            result.MoveMultiplier = Mathf.Max(InventoryStatusTotals.MinimumMoveMultiplier, move);
            result.DamageDealtMultiplier = Mathf.Max(0f, 1f + dealt / 100f);
            result.DamageTakenMultiplier = Mathf.Max(0f, 1f + taken / 100f);
            return result;
        }

        private void PushTotals(bool force = false)
        {
            InventoryStatusTotals next = Compute();
            if (!force && next.SameAs(totals)) return;
            totals = next;
            FindTargets();
            foreach (IInventoryStatusTarget target in targets) target?.ApplyTotals(totals);
            if (isPlayer && inventory != null) inventory.RefreshStatusRules();
        }

        /// <summary>Looks again for targets on this object, for example after an adapter was added.</summary>
        public void RefreshTargets()
        {
            targetsFound = false;
            FindTargets();
            foreach (IInventoryStatusTarget target in targets) target?.ApplyTotals(totals);
        }

        private void FindTargets()
        {
            if (targetsFound) return;
            targetsFound = true;
            targets.Clear();
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
                if (behaviour is IInventoryStatusTarget target) targets.Add(target);
        }

        // ─── Equipment (player) ─────────────────────────────────────────────────────────────────────────────────

        private void BindEquipment()
        {
            EquipmentLoadout equipment = loadout != null ? loadout.Equipment : null;
            InventoryContainer container = inventory != null ? inventory.Container : null;
            if (equipment == boundEquipment && container == boundContainer) { SyncGrants(); return; }
            UnbindEquipment();
            boundEquipment = equipment;
            boundContainer = container;
            if (boundEquipment != null) boundEquipment.Changed += SyncGrants;
            if (boundContainer != null) boundContainer.Changed += SyncGrants;
            SyncGrants();
        }

        private void UnbindEquipment()
        {
            if (boundEquipment != null) boundEquipment.Changed -= SyncGrants;
            if (boundContainer != null) boundContainer.Changed -= SyncGrants;
            boundEquipment = null;
            boundContainer = null;
        }

        private readonly HashSet<string> grantKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Makes effects granted by equipped items match what is equipped now.</summary>
        public void SyncGrants()
        {
            if (boundEquipment == null && loadout != null && loadout.Equipment != null) { BindEquipment(); return; }
            grantKeys.Clear();
            equippedKeys.Clear();
            if (boundEquipment != null && boundContainer != null)
            {
                foreach (EquipmentSlotSnapshot slot in boundEquipment.Capture())
                {
                    if (string.IsNullOrEmpty(slot.InstanceId) ||
                        !boundContainer.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) || state.IsEmpty) continue;
                    InventoryEnchantmentDefinition enchantment = EnchantmentOf(state);
                    IEnumerable<InventoryStatusEffectApplication> grants = enchantment != null
                        ? state.Definition.GrantsWhileEquipped.Concat(enchantment.GrantsWhileEquipped)
                        : state.Definition.GrantsWhileEquipped;
                    foreach (InventoryStatusEffectApplication grant in grants)
                    {
                        if (grant?.effect == null) continue;
                        string source = GrantSource(slot.InstanceId);
                        string key = grant.effect.EffectId + "|" + source;
                        equippedKeys.Add(key);
                        if (cured.Contains(key)) continue;
                        grantKeys.Add(key);
                        if (Find(grant.effect, source, true) == null) Add(grant.effect, 0f, grant.stacks, source);
                    }
                }
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                InventoryActiveStatusEffect effect = active[i];
                if (effect.IsPermanent && effect.Source.StartsWith(GrantPrefix, StringComparison.Ordinal) &&
                    !grantKeys.Contains(effect.Definition.EffectId + "|" + effect.Source))
                    RemoveAt(i, expired: false);
            }
            // A cure lasts until the item comes off; putting it on again brings the effect back.
            cured.RemoveWhere(key => !equippedKeys.Contains(key));
            PushTotals();
        }

        private readonly HashSet<string> equippedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> cured = new HashSet<string>(StringComparer.Ordinal);

        private const string GrantPrefix = "equipped:";
        private const string CooldownPrefix = "cooldown:";
        // Restoring a save: an effect coming back must not deal its landing damage or cure things again.
        private bool Restoring;
        private static string GrantSource(string instanceId) => GrantPrefix + instanceId;

        // ─── Visuals and placement ──────────────────────────────────────────────────────────────────────────────

        private void SpawnVisuals(InventoryActiveStatusEffect effect)
        {
            if (!Application.isPlaying) return;
            GameObject whileActive = effect.Definition.ActiveEffect;
            if (whileActive != null)
            {
                effect.Visual = Instantiate(whileActive, transform);
                effect.Visual.name = effect.Definition.DisplayName + " (Status)";
                effect.Visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                InventoryEffectFitter.FitToRenderers(effect.Visual, gameObject);
            }

        }

        private Animator bodyAnimator;
        private bool bodySearched;

        /// <summary>The middle of the body (the chest on a humanoid), where bursts play when no hit point is known.</summary>
        public Vector3 BodyCentre
        {
            get
            {
                if (!bodySearched)
                {
                    bodySearched = true;
                    bodyAnimator = GetComponentInChildren<Animator>();
                }
                if (bodyAnimator != null && bodyAnimator.isHuman)
                {
                    Transform chest = bodyAnimator.GetBoneTransform(HumanBodyBones.Chest);
                    if (chest == null) chest = bodyAnimator.GetBoneTransform(HumanBodyBones.Spine);
                    if (chest != null) return chest.position;
                }
                if (renderers.Count == 0) GetComponentsInChildren(false, renderers);
                bool any = false;
                var bounds = new Bounds(transform.position, Vector3.zero);
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null || !renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                return any ? bounds.center : transform.position + Vector3.up;
            }
        }

        private static void DestroyVisual(InventoryActiveStatusEffect effect)
        {
            if (effect.Visual == null) return;
            if (Application.isPlaying) Destroy(effect.Visual);
            else DestroyImmediate(effect.Visual);
            effect.Visual = null;
        }

        /// <summary>World position just above the object, where status icons sit.</summary>
        public Vector3 StatusAnchorPosition
        {
            get
            {
                if (statusAnchor == null && !anchorSearched)
                {
                    anchorSearched = true;
                    Transform head = FindChild(transform, "Head");
                    if (head != null) statusAnchor = head;
                }
                if (statusAnchor != null) return statusAnchor.position + Vector3.up * 0.35f;
                if (renderers.Count == 0) GetComponentsInChildren(false, renderers);
                bool any = false;
                var bounds = new Bounds(transform.position, Vector3.zero);
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null || !renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                return any ? new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z) : transform.position + Vector3.up * 2f;
            }
        }

        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName) return child;
                Transform found = FindChild(child, childName);
                if (found != null) return found;
            }
            return null;
        }

        // ─── Saving (player) ────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Timed effects to save (effects granted by equipment are rebuilt from what is equipped).</summary>
        public List<InventoryStatusEffectSaveData> Capture()
        {
            var saved = new List<InventoryStatusEffectSaveData>();
            foreach (InventoryActiveStatusEffect effect in active)
                if (!effect.IsPermanent && !string.IsNullOrEmpty(effect.Definition.EffectId))
                    saved.Add(new InventoryStatusEffectSaveData
                    {
                        effectId = effect.Definition.EffectId, timeLeft = effect.TimeLeft, duration = effect.Duration,
                        stacks = effect.Stacks, source = effect.Source, shieldLeft = effect.ShieldLeft, hitsLeft = effect.HitsLeft
                    });
            // Cooldowns of the health triggers (a reload must not re-arm Phoenix).
            foreach (KeyValuePair<string, float> pair in cooldownUntil)
            {
                float left = pair.Value - Time.time;
                if (left > 0.05f) saved.Add(new InventoryStatusEffectSaveData { effectId = CooldownPrefix + pair.Key, timeLeft = left, cooldown = true });
            }
            foreach (string key in cured)
            {
                int split = key.IndexOf('|');
                if (split > 0) saved.Add(new InventoryStatusEffectSaveData { effectId = key.Substring(0, split), source = key.Substring(split + 1), cured = true });
            }
            return saved;
        }

        /// <summary>Replaces the timed effects with saved ones. Effects the catalog does not know are skipped.</summary>
        public void Restore(IEnumerable<InventoryStatusEffectSaveData> saved)
        {
            // Cures come from the save too: forget the current ones and give back what they held off.
            if (cured.Count > 0)
            {
                cured.Clear();
                SyncGrants();
            }
            for (int i = active.Count - 1; i >= 0; i--)
                if (!active[i].IsPermanent) RemoveAt(i, expired: false);
            cooldownUntil.Clear();
            lowFired.Clear();
            if (saved == null) return;
            foreach (InventoryStatusEffectSaveData value in saved)
                if (value != null && value.cooldown && !string.IsNullOrEmpty(value.effectId) && value.effectId.StartsWith(CooldownPrefix, StringComparison.Ordinal))
                    cooldownUntil[value.effectId.Substring(CooldownPrefix.Length)] = Time.time + Mathf.Max(0f, value.timeLeft);
            foreach (InventoryStatusEffectSaveData value in saved)
            {
                if (value == null || !value.cured || string.IsNullOrEmpty(value.effectId)) continue;
                cured.Add(value.effectId + "|" + value.source);
                for (int i = active.Count - 1; i >= 0; i--)
                    if (active[i].IsPermanent && active[i].Source == value.source && active[i].Definition.EffectId == value.effectId)
                        RemoveAt(i, expired: false);
            }
            foreach (InventoryStatusEffectSaveData value in saved)
            {
                if (value != null && (value.cured || value.cooldown)) continue;
                InventoryStatusEffectDefinition effect = catalog != null ? catalog.GetById(value?.effectId) : null;
                if (effect == null || value.timeLeft <= 0f) continue;
                Restoring = true;
                try { Add(effect, Mathf.Max(value.duration, value.timeLeft), value.stacks, value.source); }
                finally { Restoring = false; }
                InventoryActiveStatusEffect restored = Find(effect, null, false);
                if (restored == null) continue;
                restored.TimeLeft = value.timeLeft;
                if (value.shieldLeft >= 0f && restored.ShieldMax > 0f) restored.ShieldLeft = Mathf.Min(value.shieldLeft, restored.ShieldMax);
                if (value.hitsLeft > 0) restored.HitsLeft = value.hitsLeft;
            }
            PushTotals(force: true);
        }
    }

    [Serializable]
    public sealed class InventoryStatusEffectSaveData
    {
        public string effectId;
        public float timeLeft;
        public float duration;
        public int stacks = 1;
        public string source;
        /// <summary>An effect an equipped item grants that was cured (for example a lifted curse): it stays off until the item comes off.</summary>
        public bool cured;
        /// <summary>Damage its shield could still absorb (−1 in saves made before shields).</summary>
        public float shieldLeft = -1f;
        /// <summary>Hits left before it ends, for effects that end after hits.</summary>
        public int hitsLeft;
        /// <summary>Not an effect: a trigger's cooldown (<see cref="effectId"/> holds its key, <see cref="timeLeft"/> the seconds left).</summary>
        public bool cooldown;
    }
}
