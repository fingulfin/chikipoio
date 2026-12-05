using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>When an enchantment's spell is cast. Append only.</summary>
    public enum InventorySpellWhen
    {
        /// <summary>No spell.</summary>
        None = 0,
        /// <summary>The wearer swings the enchanted weapon: the moment its blade starts to hit.</summary>
        OnSwing = 1,
        /// <summary>The enchanted melee weapon lands a real hit.</summary>
        OnHit = 2,
        /// <summary>A charged or heavy attack with the enchanted weapon (its blade starts to hit).</summary>
        OnChargedAttack = 3,
        /// <summary>The last strike of a combo with the enchanted weapon (its blade starts to hit).</summary>
        OnComboFinisher = 4,
        /// <summary>The wearer kills something.</summary>
        OnKill = 5,
        /// <summary>The wearer takes a real hit.</summary>
        OnStruck = 6,
        /// <summary>The wearer's health falls below a percent. It re-arms once health is back above it.</summary>
        OnHealthBelow = 7,
        /// <summary>The wearer lands from a fall.</summary>
        OnLand = 8,
        /// <summary>While the wearer sprints (the spell lasts as long as the sprint).</summary>
        WhileSprinting = 9,
        /// <summary>An arrow (or other projectile) from the enchanted ranged weapon hits.</summary>
        OnBowHit = 10
    }

    /// <summary>How a spell moves and hits. Append only.</summary>
    public enum InventorySpellKind
    {
        /// <summary>Travels forward along the ground, hitting what it passes (a tornado, a line of fire, ice spikes).</summary>
        GroundRunner = 0,
        /// <summary>Flies from the start point (straight, homing or lobbed) and hits what it meets.</summary>
        Projectile = 1,
        /// <summary>A ring bursting out from the start point, hitting everything it reaches once.</summary>
        Nova = 2,
        /// <summary>An area that stays put, hitting everything inside each hit interval.</summary>
        Zone = 3,
        /// <summary>Strikes from the sky: on the nearest enemies, or at random spots around the start point.</summary>
        SkyStrike = 4,
        /// <summary>Strikes the target again a moment later.</summary>
        Echo = 5,
        /// <summary>Orbs circling the wearer; each hits the first enemy it touches and breaks.</summary>
        Orbit = 6,
        /// <summary>Leaves burning patches behind the wearer while the moment lasts (While sprinting).</summary>
        Trail = 7
    }

    /// <summary>
    /// The spell an enchantment casts: when it fires, what it does and how it looks. It lives on the enchantment itself
    /// (nothing else to create): pick When, and the enchantment casts it, for example a Cyclone flying out of every swing.
    /// The Spell tab's Start from list fills every field from one of the shipped spells.
    /// </summary>
    [Serializable]
    public sealed class InventoryEnchantmentSpell
    {
        // ─── When ───────────────────────────────────────────────────────────────────────────────────────────────

        [Tooltip("When the spell is cast. None: the enchantment has no spell.")]
        public InventorySpellWhen when = InventorySpellWhen.None;
        [Tooltip("The spell's name in tooltips, for example Cyclone.")]
        public string spellName = "Spell";
        [Tooltip("Chance it is cast each time, from 0 to 1.")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Seconds before it can be cast again.")]
        [Min(0f)] public float cooldown = 4f;
        [Tooltip("Cast only every this many times (5: every fifth hit). 1 casts every time.")]
        [Min(1)] public int everyNth = 1;
        [Tooltip("Health percent: On health below casts when health falls under it; On struck only casts while health is under it (0: always).")]
        [InventoryShowIf(nameof(when), InventorySpellWhen.OnHealthBelow, InventorySpellWhen.OnStruck)]
        [Range(0f, 99f)] public float healthPercent;
        [Tooltip("Metres the wearer must fall for On land to cast.")]
        [InventoryShowIf(nameof(when), InventorySpellWhen.OnLand)]
        [Min(0.5f)] public float minFallHeight = 3f;
        [Tooltip("A fall this high (or more) casts it at full strength: size doubles and damage triples from the lowest fall.")]
        [InventoryShowIf(nameof(when), InventorySpellWhen.OnLand)]
        [Min(1f)] public float fullFallHeight = 8f;

        // ─── What it does ───────────────────────────────────────────────────────────────────────────────────────

        [Tooltip("Damage of each hit, as a percent of the weapon's damage (so it grows with upgrades). Gear that isn't a weapon uses the wearer's weapon.")]
        [Min(0f)] public float damagePercent = 25f;
        [Tooltip("Damage when there is no weapon damage to go by.")]
        [Min(0f)] public float flatDamage = 10f;
        [Tooltip("The damage's type (Air, Fire, Ice…), for resistances and the colour of the damage numbers.")]
        public string damageType = "Air";
        [Tooltip("Seconds between hits on the same target while it stays inside (runners, zones, patches).")]
        [Min(0.1f)] public float hitInterval = 0.5f;
        [Tooltip("Status effects a target gets the first time the spell hits it.")]
        public List<InventoryStatusEffectApplication> onHitEffects = new List<InventoryStatusEffectApplication>();
        [Tooltip("Status effects everything it hit gets when the spell fades (Cyclone leaves them Dizzy).")]
        public List<InventoryStatusEffectApplication> endEffects = new List<InventoryStatusEffectApplication>();
        [Tooltip("Status effects the wearer gets when it is cast (Runic Halo gives a Barrier).")]
        public List<InventoryStatusEffectApplication> casterEffects = new List<InventoryStatusEffectApplication>();
        [Tooltip("Zones: the wearer gets the effects above each hit interval while standing inside, instead of once (Hallowed Ground heals).")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Zone)]
        public bool casterEffectsWhileInside;
        [Tooltip("Metres around its centre it hits (a nova's full size; an orb's reach; a strike's blast).")]
        [Min(0.1f)] public float radius = 1.4f;
        [Tooltip("Metres around it that enemies are pulled in from. 0 never pulls.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner, InventorySpellKind.Zone)]
        [Min(0f)] public float pullRadius;
        [Tooltip("How hard enemies are pulled towards its centre.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner, InventorySpellKind.Zone)]
        [Min(0f)] public float pullStrength;
        [Tooltip("How hard enemies it hits are pushed away (metres a second). 0 never pushes.")]
        [Min(0f)] public float pushStrength;
        [Tooltip("Knocks enemies it hits off their feet (their Knock Back, when they have one).")]
        public bool knockDown;

        // ─── How it moves (Advanced) ────────────────────────────────────────────────────────────────────────────

        [Tooltip("How it moves and hits.")]
        public InventorySpellKind kind = InventorySpellKind.GroundRunner;
        [Tooltip("Metres it travels (runners, projectiles), or the area it searches (sky strikes).")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner, InventorySpellKind.Projectile, InventorySpellKind.SkyStrike)]
        [Min(0f)] public float range = 10f;
        [Tooltip("Seconds it lasts (a nova's time to reach full size; a lobbed projectile's flight).")]
        [Min(0.1f)] public float lifetime = 3f;
        [Tooltip("Metres a second a projectile flies.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile)]
        [Min(0.5f)] public float speed = 18f;
        [Tooltip("How many: enemies a projectile passes through, strikes from the sky, orbs, or patches a trail keeps.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile, InventorySpellKind.SkyStrike, InventorySpellKind.Orbit, InventorySpellKind.Trail)]
        [Min(1)] public int count = 1;
        [Tooltip("Projectiles: turns towards the nearest enemy.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile)]
        public bool homing;
        [Tooltip("Projectiles: arcs through the air to a spot Range ahead and lands there.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile)]
        public bool lob;
        [Tooltip("Runners: bursts out of the ground every Spacing metres (each burst hits once) instead of hitting all the way.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner)]
        public bool eruptions;
        [Tooltip("Sky strikes: hit the nearest enemies (on). Off: strike random spots around the start point.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.SkyStrike)]
        public bool strikeNearest = true;
        [Tooltip("Runners: the radius it grows to by the end (0: stays the same).")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner)]
        [Min(0f)] public float endRadius;
        [Tooltip("Metres between eruptions or patches.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner, InventorySpellKind.Trail)]
        [Min(0.3f)] public float spacing = 1.5f;
        [Tooltip("Seconds before it strikes (echoes, sky strikes).")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Echo, InventorySpellKind.SkyStrike)]
        [Min(0f)] public float delay = 0.5f;
        [Tooltip("Burning patches it leaves on the ground (runners leave one every Spacing metres; projectiles one where they land; trails behind the wearer): seconds each lasts. 0 leaves none.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.GroundRunner, InventorySpellKind.Projectile, InventorySpellKind.Trail)]
        [Min(0f)] public float patchSeconds;
        [Tooltip("A final blast when it ends (a projectile landing, a vortex popping), as a percent of weapon damage. 0: none.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile, InventorySpellKind.Zone)]
        [Min(0f)] public float endBlastPercent;
        [Tooltip("Metres the final blast reaches.")]
        [InventoryShowIf(nameof(kind), InventorySpellKind.Projectile, InventorySpellKind.Zone)]
        [Min(0.1f)] public float endBlastRadius = 3f;

        [Tooltip("What it looks like (shipped toon spells are in Prefabs/Effects/Spells). It plays at the spell and follows it.")]
        public GameObject look;
        [Tooltip("Size of the look (1: as built).")]
        [Min(0.1f)] public float lookScale = 1f;
        [Tooltip("Played where it hits, erupts, strikes or blasts (a burst).")]
        public GameObject impact;
        [Tooltip("The look of each patch it leaves on the ground.")]
        [InventoryShowIf(nameof(patchSeconds))]
        public GameObject patchLook;
        [Tooltip("Optional sound when it is cast.")]
        public AudioClip castSound;
        [Tooltip("Optional sound where it hits.")]
        public AudioClip hitSound;

        /// <summary>True when the enchantment casts a spell.</summary>
        public bool IsSet => when != InventorySpellWhen.None;

        /// <summary>Metres a second a runner travels.</summary>
        public float RunSpeed => lifetime > 0f ? range / lifetime : 0f;

        public IReadOnlyList<InventoryStatusEffectApplication> OnHitEffects => onHitEffects ?? (onHitEffects = new List<InventoryStatusEffectApplication>());
        public IReadOnlyList<InventoryStatusEffectApplication> EndEffects => endEffects ?? (endEffects = new List<InventoryStatusEffectApplication>());
        public IReadOnlyList<InventoryStatusEffectApplication> CasterEffects => casterEffects ?? (casterEffects = new List<InventoryStatusEffectApplication>());

        /// <summary>The damage of one hit with <paramref name="weaponDamage"/> (0 or less: the flat damage).</summary>
        public float HitDamage(float weaponDamage) => weaponDamage > 0f ? weaponDamage * damagePercent / 100f : flatDamage;

        /// <summary>True when the moment needs the enchanted item to be a melee weapon (swings, charged attacks, combos, hits).</summary>
        public bool NeedsMeleeWeapon => when == InventorySpellWhen.OnSwing || when == InventorySpellWhen.OnHit ||
                                        when == InventorySpellWhen.OnChargedAttack || when == InventorySpellWhen.OnComboFinisher;

        /// <summary>True when the moment needs a ranged weapon.</summary>
        public bool NeedsRangedWeapon => when == InventorySpellWhen.OnBowHit;

        /// <summary>True when an item can carry this spell (SE-D6: by moment).</summary>
        public bool Accepts(InventoryItemDefinition item)
        {
            if (!IsSet || item == null) return true;
            if (NeedsMeleeWeapon) return item.Category == InventoryItemCategory.Weapon && !item.IsRangedWeapon;
            if (NeedsRangedWeapon) return item.IsRangedWeapon;
            return true;
        }

        /// <summary>
        /// The spell in one sentence: "On swing: sends out a Cyclone that hits for 25% weapon damage (Air) every 0.5 s,
        /// pulls enemies in and leaves them Dizzy. At most once every 4 s." Empty without a spell.
        /// </summary>
        public string Describe()
        {
            if (!IsSet) return string.Empty;
            CultureInfo culture = CultureInfo.CurrentCulture;
            string name = string.IsNullOrWhiteSpace(spellName) ? InventoryLocalization.Get("inventory-v3.spell.unnamed", "a spell") : spellName.Trim();
            var text = new System.Text.StringBuilder();
            text.Append(WhenText()).Append(": ");
            text.Append(InventoryLocalization.Format("inventory-v3.spell.casts", "casts {0}", name));
            string type = string.IsNullOrWhiteSpace(damageType) ? string.Empty : " " + damageType.Trim();
            if (damagePercent > 0f)
            {
                text.Append(InventoryLocalization.Format("inventory-v3.spell.damage", ", hitting for {0}% weapon damage{1}", damagePercent.ToString("0", culture), type));
                if (kind == InventorySpellKind.GroundRunner && !eruptions || kind == InventorySpellKind.Zone || kind == InventorySpellKind.Trail)
                    text.Append(InventoryLocalization.Format("inventory-v3.spell.every", " every {0}", InventoryStatusEffectDefinition.FormatSeconds(hitInterval)));
            }
            if (endBlastPercent > 0f && (kind == InventorySpellKind.Projectile || kind == InventorySpellKind.Zone))
                text.Append(InventoryLocalization.Format("inventory-v3.spell.blast", ", then a {0}% blast", endBlastPercent.ToString("0", culture)));
            if (patchSeconds > 0f && (kind == InventorySpellKind.GroundRunner || kind == InventorySpellKind.Projectile || kind == InventorySpellKind.Trail))
                text.Append(kind == InventorySpellKind.Trail
                    ? InventoryLocalization.Format("inventory-v3.spell.trail", ", leaving burning ground behind you for {0}", InventoryStatusEffectDefinition.FormatSeconds(patchSeconds))
                    : InventoryLocalization.Format("inventory-v3.spell.patches", ", leaving the ground burning for {0} (half damage)", InventoryStatusEffectDefinition.FormatSeconds(patchSeconds)));
            if (pullStrength > 0f && pullRadius > 0f) text.Append(InventoryLocalization.Get("inventory-v3.spell.pulls", ", pulling enemies in"));
            if (pushStrength > 0f) text.Append(InventoryLocalization.Get("inventory-v3.spell.pushes", ", pushing enemies away"));
            if (knockDown) text.Append(InventoryLocalization.Get("inventory-v3.spell.knocks", ", knocking them down"));
            string onHit = Names(OnHitEffects);
            if (onHit.Length > 0) text.Append(InventoryLocalization.Format("inventory-v3.spell.on-hit", ", applying {0}", onHit));
            string end = Names(EndEffects);
            if (end.Length > 0) text.Append(InventoryLocalization.Format("inventory-v3.spell.leaves", ", and leaving them {0}", end));
            string self = Names(CasterEffects);
            if (self.Length > 0)
                text.Append(casterEffectsWhileInside && kind == InventorySpellKind.Zone
                    ? InventoryLocalization.Format("inventory-v3.spell.self-inside", "; standing in it gives you {0}", self)
                    : InventoryLocalization.Format("inventory-v3.spell.self", "; you get {0}", self));
            text.Append('.');
            if (chance < 0.999f) text.Append(InventoryLocalization.Format("inventory-v3.spell.chance", " {0}% chance.", (chance * 100f).ToString("0", culture)));
            if (everyNth > 1) text.Append(InventoryLocalization.Format("inventory-v3.spell.nth", " Every {0} times.", everyNth));
            if (cooldown > 0f)
                text.Append(InventoryLocalization.Format("inventory-v3.spell.cooldown", " At most once every {0}.", InventoryStatusEffectDefinition.FormatSeconds(cooldown)));
            return text.ToString();
        }

        /// <summary>"On swing", "When struck below 50% health"… (localised).</summary>
        public string WhenText()
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            switch (when)
            {
                case InventorySpellWhen.OnSwing: return InventoryLocalization.Get("inventory-v3.spell.when.swing", "On swing");
                case InventorySpellWhen.OnHit: return InventoryLocalization.Get("inventory-v3.spell.when.hit", "On hit");
                case InventorySpellWhen.OnChargedAttack: return InventoryLocalization.Get("inventory-v3.spell.when.charged", "On a charged or heavy attack");
                case InventorySpellWhen.OnComboFinisher: return InventoryLocalization.Get("inventory-v3.spell.when.combo", "On a combo finisher");
                case InventorySpellWhen.OnKill: return InventoryLocalization.Get("inventory-v3.spell.when.kill", "On kill");
                case InventorySpellWhen.OnStruck:
                    return healthPercent > 0f
                        ? InventoryLocalization.Format("inventory-v3.spell.when.struck-below", "When struck below {0}% health", healthPercent.ToString("0", culture))
                        : InventoryLocalization.Get("inventory-v3.spell.when.struck", "When struck");
                case InventorySpellWhen.OnHealthBelow:
                    return InventoryLocalization.Format("inventory-v3.spell.when.low", "When your health falls below {0}%", healthPercent.ToString("0", culture));
                case InventorySpellWhen.OnLand:
                    return InventoryLocalization.Format("inventory-v3.spell.when.land", "On landing from {0} m or more", minFallHeight.ToString("0.#", culture));
                case InventorySpellWhen.WhileSprinting: return InventoryLocalization.Get("inventory-v3.spell.when.sprint", "While sprinting");
                case InventorySpellWhen.OnBowHit: return InventoryLocalization.Get("inventory-v3.spell.when.bow", "When an arrow hits");
                default: return string.Empty;
            }
        }

        private static string Names(IEnumerable<InventoryStatusEffectApplication> applications) =>
            string.Join(", ", applications.Where(value => value?.effect != null).Select(value => value.effect.DisplayName));
    }
}
