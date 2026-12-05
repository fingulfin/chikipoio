using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Whether an effect helps or hurts. Decides its edge colour and the toast tone.</summary>
    public enum InventoryStatusEffectCategory { Debuff, Buff }

    /// <summary>What happens when an effect is applied to a target that already has it.</summary>
    public enum InventoryStatusReapplyRule
    {
        /// <summary>The timer starts again.</summary>
        Refresh,
        /// <summary>One more stack (up to the maximum), and the timer starts again.</summary>
        Stack,
        /// <summary>The new application is ignored.</summary>
        Ignore,
        /// <summary>Whichever has more time left is kept.</summary>
        KeepLonger
    }

    /// <summary>What a modifier changes on the target.</summary>
    public enum InventoryStatusModifierKind
    {
        /// <summary>Movement and animation speed, as a percent change (−40 is 40% slower).</summary>
        MoveSpeed,
        /// <summary>Damage a second to a stat (usually Health), per stack.</summary>
        DamageOverTime,
        /// <summary>Healing a second to a stat, per stack.</summary>
        HealOverTime,
        /// <summary>Damage the target deals, as a percent change.</summary>
        DamageDealt,
        /// <summary>Damage the target takes, as a percent change.</summary>
        DamageTaken,
        /// <summary>A stat's regeneration rate, as a percent change.</summary>
        StatRegeneration,
        /// <summary>The target cannot move while the effect lasts.</summary>
        Root,
        /// <summary>The target cannot act (move, attack, or use input) while the effect lasts.</summary>
        Stun,
        // Appended. Every kind from here on affects the player only.
        /// <summary>Player only: darkens, tints, or sways the view. Value is the strength, 1–100.</summary>
        ScreenOverlay,
        /// <summary>Player only: muffles and quietens game audio. Value is the strength, 1–100.</summary>
        MuffleAudio,
        /// <summary>Player only: reverses or unsteadies movement input. Value is the drift strength, 0–100.</summary>
        MovementInput,
        /// <summary>Player only: items cannot be used (from the bag or the hotbar).</summary>
        BlockItemUse,
        /// <summary>Player only: the item carrying the effect (from other sources, everything equipped) can't be unequipped.</summary>
        LockEquipped,
        /// <summary>Player only: equipped items lose this much durability a second.</summary>
        DurabilityDrain,
        /// <summary>Player only: the carry-weight limit, as a percent change.</summary>
        CarryWeight,
        /// <summary>Player only: loot chances, as a percent change, plus one extra roll on tables that allow duplicates.</summary>
        LootLuck,
        /// <summary>Player only: vendor buy prices, as a percent change.</summary>
        VendorBuyPrice,
        /// <summary>Player only: vendor sell prices, as a percent change.</summary>
        VendorSellPrice,
        /// <summary>Player only: crafting byproduct chance, in percentage points.</summary>
        CraftingBonus,
        /// <summary>Player only: chance (1–100) per hit taken to lose grip of the held weapon.</summary>
        LoseGrip,
        // Appended (Addendum C). These work on every target, not only the player.
        /// <summary>Absorbs this much damage before health takes any. Optional damage type filter and recharge.</summary>
        Shield,
        /// <summary>All healing received, as a percent change.</summary>
        HealingReceived,
        /// <summary>A stat's maximum (usually Health), as a percent change.</summary>
        MaxStat,
        /// <summary>Resists effects with a tag (or one effect) while this effect lasts. Value is the percent, 100 is immunity.</summary>
        GrantResistance,
        /// <summary>Chance (1–100) to ignore a hit completely.</summary>
        Evasion,
        /// <summary>This percent of damage taken comes out of another stat (for example Stamina) instead of Health.</summary>
        DamageToStat,
        /// <summary>This percent of the damage of every real hit dealt is healed.</summary>
        Lifesteal,
        /// <summary>Damage dealt once, when the effect lands or when it runs out (not when it is cured).</summary>
        BurstDamage
    }

    /// <summary>When a Burst Damage modifier deals its damage.</summary>
    public enum InventoryStatusBurstTiming
    {
        /// <summary>As soon as the effect lands.</summary>
        WhenApplied,
        /// <summary>When its time runs out. Curing it first means no damage.</summary>
        WhenItRunsOut
    }

    /// <summary>What ends an effect early: a number of hits taken or dealt.</summary>
    public enum InventoryStatusEndsAfter
    {
        /// <summary>Only its timer (or a cure) ends it.</summary>
        Never,
        /// <summary>It ends after the target takes this many real hits.</summary>
        HitsTaken,
        /// <summary>It ends after the target lands this many real hits.</summary>
        HitsDealt
    }

    /// <summary>How a Screen Overlay modifier changes the view.</summary>
    public enum InventoryStatusScreenStyle
    {
        /// <summary>Darkens from the edges inwards.</summary>
        Vignette,
        /// <summary>Washes the view with the effect's colour, drifting slowly.</summary>
        Tint,
        /// <summary>The camera rolls and bobs, and a vignette swims at the edges.</summary>
        Sway
    }

    /// <summary>How a Movement Input modifier changes the player's movement.</summary>
    public enum InventoryStatusInputMode
    {
        /// <summary>Forward goes back, and left goes right.</summary>
        Reverse,
        /// <summary>Movement drifts gently to one side and back.</summary>
        Drift
    }

    /// <summary>One change an effect makes. Percent and per-second values scale with stacks.</summary>
    [Serializable]
    public sealed class InventoryStatusModifier
    {
        public InventoryStatusModifierKind kind = InventoryStatusModifierKind.MoveSpeed;
        [Tooltip("Percent change (Move Speed, Damage Dealt, Damage Taken, Stat Regeneration) or amount a second (Damage and Heal Over Time).")]
        public float value = -40f;
        [Tooltip("Stat affected by Damage/Heal Over Time and Stat Regeneration (for example Health or Stamina).")]
        public string statId = "Health";
        [Tooltip("Screen Overlay: how the view changes.")]
        public InventoryStatusScreenStyle screenStyle = InventoryStatusScreenStyle.Vignette;
        [Tooltip("Movement Input: reverse the controls, or make movement drift.")]
        public InventoryStatusInputMode inputMode = InventoryStatusInputMode.Reverse;
        [Tooltip("Lose Grip: drop the weapon on the ground instead of putting it back in the bag.")]
        public bool dropIntoWorld;
        [Tooltip("Grant Resistance: the tag resisted (for example Control). Shield: only damage of this type (empty is any, Physical is damage with no element). " +
                 "Block Item Use: only items whose use applies an effect with this tag (empty is every item).")]
        public string tag;
        [Tooltip("Shield: seconds without being hit before it refills. 0 never refills.")]
        [Min(0f)] public float recharge;
        [Tooltip("Burst Damage: when the damage lands.")]
        public InventoryStatusBurstTiming timing = InventoryStatusBurstTiming.WhenApplied;

        public InventoryStatusModifier() { }

        public InventoryStatusModifier(InventoryStatusModifierKind kind, float value, string statId = "Health")
        {
            this.kind = kind;
            this.value = value;
            this.statId = statId;
        }

        /// <summary>A Screen Overlay modifier.</summary>
        public static InventoryStatusModifier Screen(InventoryStatusScreenStyle style, float strength) =>
            new InventoryStatusModifier(InventoryStatusModifierKind.ScreenOverlay, strength) { screenStyle = style };

        /// <summary>A Movement Input modifier.</summary>
        public static InventoryStatusModifier Input(InventoryStatusInputMode mode, float strength = 0f) =>
            new InventoryStatusModifier(InventoryStatusModifierKind.MovementInput, strength) { inputMode = mode };

        /// <summary>A modifier with a tag (Grant Resistance, a Shield's damage type, Block Item Use's filter).</summary>
        public static InventoryStatusModifier Tagged(InventoryStatusModifierKind kind, float value, string tag, string statId = "Health") =>
            new InventoryStatusModifier(kind, value, statId) { tag = tag };

        /// <summary>
        /// True for kinds that only do something on the player (screen, controls, and inventory effects). An explicit list:
        /// kinds appended later work on every target unless they are added here.
        /// </summary>
        public static bool IsPlayerOnly(InventoryStatusModifierKind kind)
        {
            switch (kind)
            {
                case InventoryStatusModifierKind.ScreenOverlay:
                case InventoryStatusModifierKind.MuffleAudio:
                case InventoryStatusModifierKind.MovementInput:
                case InventoryStatusModifierKind.BlockItemUse:
                case InventoryStatusModifierKind.LockEquipped:
                case InventoryStatusModifierKind.DurabilityDrain:
                case InventoryStatusModifierKind.CarryWeight:
                case InventoryStatusModifierKind.LootLuck:
                case InventoryStatusModifierKind.VendorBuyPrice:
                case InventoryStatusModifierKind.VendorSellPrice:
                case InventoryStatusModifierKind.CraftingBonus:
                case InventoryStatusModifierKind.LoseGrip:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when a Shield with this filter absorbs damage of <paramref name="damageType"/> (empty is physical).</summary>
        public bool ShieldCovers(string damageType)
        {
            if (string.IsNullOrWhiteSpace(tag)) return true;
            if (string.Equals(tag, "Physical", StringComparison.OrdinalIgnoreCase)) return string.IsNullOrWhiteSpace(damageType);
            return string.Equals(tag, damageType, StringComparison.OrdinalIgnoreCase);
        }

        public bool PlayerOnly => IsPlayerOnly(kind);
    }

    /// <summary>
    /// A timed state such as Chilled, Burning, Poisoned, or Well Fed: how long it lasts, what reapplying does, what it
    /// changes on the target, and how it looks. Items apply it (on hit, on use, or while equipped); any GameObject can
    /// receive it. Create one from a preset: Assets > Create > Malbers > Inventory V3 > Status Effect.
    /// </summary>
    [CreateAssetMenu(fileName = "Status Effect", menuName = "Malbers/Inventory V3/Status Effect (Blank)", order = 40)]
    public sealed class InventoryStatusEffectDefinition : ScriptableObject
    {
        [SerializeField] private string effectId;
        [SerializeField] private string displayName = "New Effect";
        [SerializeField] private Sprite icon;
        [Tooltip("Tints the icon and the countdown ring.")]
        [SerializeField] private Color color = new Color(0.58f, 0.86f, 1f, 1f);
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Optional extra line at the bottom of its tooltip (mouse and keyboard), for example \"Quest item: keep this for the Smith\".")]
        [SerializeField, TextArea(1, 3)] private string tooltipNote;
        [SerializeField] private InventoryStatusEffectCategory category = InventoryStatusEffectCategory.Debuff;
        [Tooltip("Seconds it lasts. 0 lasts until removed (used by effects granted while an item is equipped).")]
        [SerializeField, Min(0f)] private float duration = 5f;
        [SerializeField] private InventoryStatusReapplyRule reapply = InventoryStatusReapplyRule.Refresh;
        [InventoryShowIf(nameof(reapply), InventoryStatusReapplyRule.Stack)]
        [SerializeField, Min(1)] private int maxStacks = 3;
        [SerializeField] private List<InventoryStatusModifier> modifiers = new List<InventoryStatusModifier>();
        [Tooltip("Damage type of its damage over time (for example Fire, Ice, Poison). With Malbers it picks the matching Element, which colours the damage numbers.")]
        [SerializeField] private string damageType;
        [Tooltip("Tags resistances can name instead of the effect (for example Cold for Chilled and Frozen).")]
        [SerializeField] private List<string> tags = new List<string>();
        [Tooltip("Shown on the target while the effect lasts (for example frost around the body).")]
        [SerializeField] private GameObject activeEffect;
        [Tooltip("Played once where the effect lands (for example a burst of ice).")]
        [SerializeField] private GameObject appliedEffect;
        [Tooltip("Show its icon over targets other than the player.")]
        [SerializeField] private bool showOnTargets = true;
        [Tooltip("Tell the player (a toast) when it starts and ends on them.")]
        [SerializeField] private bool notifyPlayer = true;
        [Tooltip("Size of the burst when it lands (1 is the prefab's own size).")]
        [InventoryShowIf(nameof(appliedEffect))]
        [SerializeField, Min(0.1f)] private float burstScale = 1f;
        [Tooltip("The looping effect flares each time this stacks or is refreshed.")]
        [InventoryShowIf(nameof(activeEffect))]
        [SerializeField] private bool pulseOnStack;
        [Tooltip("Ends it early after a number of hits: taken (Exposed: the next hit takes more) or dealt (Riposte: the next hit deals more).")]
        [SerializeField] private InventoryStatusEndsAfter endsAfter = InventoryStatusEndsAfter.Never;
        [InventoryShowIf(nameof(endsAfter), InventoryStatusEndsAfter.HitsTaken, InventoryStatusEndsAfter.HitsDealt)]
        [SerializeField, Min(1)] private int endsAfterHits = 1;
        [Tooltip("Effects with these tags are removed when this one lands (for example Control for Unstoppable).")]
        [SerializeField] private List<string> curesOnApply = new List<string>();
        [Tooltip("When the target dies with this effect, it jumps to up to this many others nearby (Plague). 0 never spreads.")]
        [SerializeField, Min(0)] private int spreadOnDeath;
        [InventoryShowIf(nameof(spreadOnDeath))]
        [SerializeField, Min(0.5f)] private float spreadRadius = 4f;

        public string EffectId => effectId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public Sprite Icon => icon;
        public Color Color => color;
        public string Description => description;
        /// <summary>The designer's extra tooltip line, or empty.</summary>
        public string TooltipNote => tooltipNote ?? string.Empty;
        public InventoryStatusEffectCategory Category => category;
        public bool IsBuff => category == InventoryStatusEffectCategory.Buff;
        public float Duration => Mathf.Max(0f, duration);
        public bool IsPermanent => Duration <= 0f;
        public InventoryStatusReapplyRule Reapply => reapply;
        public int MaxStacks => reapply == InventoryStatusReapplyRule.Stack ? Mathf.Max(1, maxStacks) : 1;
        public IReadOnlyList<InventoryStatusModifier> Modifiers => modifiers;
        public string DamageType => damageType ?? string.Empty;
        public IReadOnlyList<string> Tags => tags;
        public GameObject ActiveEffect => activeEffect;
        public GameObject AppliedEffect => appliedEffect;
        public bool ShowOnTargets => showOnTargets;
        public bool NotifyPlayer => notifyPlayer;
        public float BurstScale => Mathf.Max(0.1f, burstScale);
        public bool PulseOnStack => pulseOnStack;
        public InventoryStatusEndsAfter EndsAfter => endsAfter;
        public int EndsAfterHits => Mathf.Max(1, endsAfterHits);
        public IReadOnlyList<string> CuresOnApply => curesOnApply ?? (curesOnApply = new List<string>());
        public int SpreadOnDeath => Mathf.Max(0, spreadOnDeath);
        public float SpreadRadius => Mathf.Max(0.5f, spreadRadius);

        /// <summary>Sets the Addendum C extras: hits that end it, tags it cures when it lands, and spreading on death.</summary>
        public void SetExtras(InventoryStatusEndsAfter ends = InventoryStatusEndsAfter.Never, int hits = 1, IEnumerable<string> cures = null,
            int spread = 0, float radius = 4f)
        {
            endsAfter = ends;
            endsAfterHits = Mathf.Max(1, hits);
            curesOnApply = new List<string>(cures ?? Array.Empty<string>());
            spreadOnDeath = Mathf.Max(0, spread);
            spreadRadius = Mathf.Max(0.5f, radius);
        }

        /// <summary>How much damage its shields absorb at <paramref name="stacks"/> stacks (0 when it has no shield).</summary>
        public float ShieldAmount(int stacks = 1)
        {
            float total = 0f;
            foreach (InventoryStatusModifier modifier in modifiers)
                if (modifier != null && modifier.kind == InventoryStatusModifierKind.Shield) total += Mathf.Max(0f, modifier.value);
            return total * Mathf.Max(1, stacks);
        }

        /// <summary>Seconds without a hit before its shield refills (0: it never refills, and breaks when empty).</summary>
        public float ShieldRecharge
        {
            get
            {
                float best = 0f;
                foreach (InventoryStatusModifier modifier in modifiers)
                    if (modifier != null && modifier.kind == InventoryStatusModifierKind.Shield) best = Mathf.Max(best, modifier.recharge);
                return best;
            }
        }

        /// <summary>True when its shield absorbs damage of <paramref name="damageType"/> (empty is physical).</summary>
        public bool ShieldCovers(string damageType)
        {
            foreach (InventoryStatusModifier modifier in modifiers)
                if (modifier != null && modifier.kind == InventoryStatusModifierKind.Shield && modifier.ShieldCovers(damageType)) return true;
            return false;
        }

        /// <summary>True when it has a tag in <paramref name="values"/>.</summary>
        public bool HasAnyTag(IEnumerable<string> values)
        {
            if (values == null) return false;
            foreach (string value in values) if (HasTag(value)) return true;
            return false;
        }

        /// <summary>Sets the burst size and whether the looping effect flares on stack or refresh.</summary>
        public void SetBurstOptions(float scale, bool pulse)
        {
            burstScale = Mathf.Max(0.1f, scale);
            pulseOnStack = pulse;
        }

        public bool HasTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return false;
            foreach (string value in tags)
                if (string.Equals(value, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>True when every change it makes only works on the player (screen, controls, inventory effects).</summary>
        public bool AffectsPlayerOnly
        {
            get
            {
                bool any = false;
                foreach (InventoryStatusModifier modifier in modifiers)
                {
                    if (modifier == null) continue;
                    if (!modifier.PlayerOnly) return false;
                    any = true;
                }
                return any;
            }
        }

        /// <summary>True when it has a modifier of <paramref name="kind"/>.</summary>
        public bool Has(InventoryStatusModifierKind kind)
        {
            foreach (InventoryStatusModifier modifier in modifiers)
                if (modifier != null && modifier.kind == kind) return true;
            return false;
        }

        /// <summary>What the effect does, in one sentence ("Burning: 5 Fire damage a second for 4 s. Hitting again restarts the timer.").</summary>
        public string Summary => DescribeEffects(Duration) + " " + ReapplySentence + ExtrasSentence +
            (AffectsPlayerOnly ? " " + InventoryLocalization.Get("inventory-v3.status.player-only", "Affects the player only.") : string.Empty);

        /// <summary>The extras in words, with a leading space: " Ends after 1 hit taken. Removes Control effects when it lands." or empty.</summary>
        public string ExtrasSentence
        {
            get
            {
                var parts = new List<string>();
                if (endsAfter == InventoryStatusEndsAfter.HitsTaken)
                    parts.Add(EndsAfterHits == 1
                        ? InventoryLocalization.Get("inventory-v3.status.ends-taken-one", "Ends after the next hit taken.")
                        : InventoryLocalization.Format("inventory-v3.status.ends-taken", "Ends after {0} hits taken.", EndsAfterHits));
                else if (endsAfter == InventoryStatusEndsAfter.HitsDealt)
                    parts.Add(EndsAfterHits == 1
                        ? InventoryLocalization.Get("inventory-v3.status.ends-dealt-one", "Ends after your next hit.")
                        : InventoryLocalization.Format("inventory-v3.status.ends-dealt", "Ends after {0} hits.", EndsAfterHits));
                List<string> cures = new List<string>();
                foreach (string value in CuresOnApply) if (!string.IsNullOrWhiteSpace(value)) cures.Add(value);
                if (cures.Count > 0)
                    parts.Add(InventoryLocalization.Format("inventory-v3.status.cures-on-apply", "Removes {0} effects when it lands.", string.Join(", ", cures)));
                if (SpreadOnDeath > 0)
                    parts.Add(InventoryLocalization.Format("inventory-v3.status.spread", "Spreads to up to {0} others within {1} m when the target dies.",
                        SpreadOnDeath, Number(SpreadRadius)));
                return parts.Count == 0 ? string.Empty : " " + string.Join(" ", parts);
            }
        }

        /// <summary>Its changes and duration without the reapply rule ("40% slower for 2.5 s").</summary>
        public string DescribeEffects(float seconds)
        {
            var parts = new List<string>();
            foreach (InventoryStatusModifier modifier in modifiers)
                if (modifier != null) parts.Add(Describe(modifier));
            if (parts.Count == 0) parts.Add(InventoryLocalization.Get("inventory-v3.status.no-change", "no change"));
            string effects = string.Join(", ", parts);
            string time = seconds <= 0f
                ? InventoryLocalization.Get("inventory-v3.status.while-equipped", "while it lasts")
                : InventoryLocalization.Format("inventory-v3.status.for-seconds", "for {0}", FormatSeconds(seconds));
            return InventoryLocalization.Format("inventory-v3.status.summary", "{0}: {1} {2}.", DisplayName, effects, time);
        }

        /// <summary>What applying it again does ("Stacks up to 3.").</summary>
        public string ReapplySentence
        {
            get
            {
                switch (reapply)
                {
                    case InventoryStatusReapplyRule.Stack:
                        return InventoryLocalization.Format("inventory-v3.status.reapply-stack", "Stacks up to {0}.", MaxStacks);
                    case InventoryStatusReapplyRule.Ignore:
                        return InventoryLocalization.Get("inventory-v3.status.reapply-ignore", "Cannot be reapplied while active.");
                    case InventoryStatusReapplyRule.KeepLonger:
                        return InventoryLocalization.Get("inventory-v3.status.reapply-longer", "Keeps the longer duration.");
                    default:
                        return InventoryLocalization.Get("inventory-v3.status.reapply-refresh", "Applying it again restarts the timer.");
                }
            }
        }

        /// <summary>One change in words at <paramref name="stacks"/> stacks ("9 Poison damage a second"). Values scale with stacks.</summary>
        public string DescribeModifier(InventoryStatusModifier modifier, int stacks = 1) =>
            modifier == null ? string.Empty : Describe(modifier, Mathf.Max(1, stacks));

        private string Describe(InventoryStatusModifier modifier, int stacks = 1)
        {
            float value = modifier.value * stacks;
            string stat = string.IsNullOrWhiteSpace(modifier.statId) ? "Health" : modifier.statId;
            switch (modifier.kind)
            {
                case InventoryStatusModifierKind.MoveSpeed:
                    return value < 0f
                        ? InventoryLocalization.Format("inventory-v3.status.slower", "{0}% slower", Number(-value))
                        : InventoryLocalization.Format("inventory-v3.status.faster", "{0}% faster", Number(value));
                case InventoryStatusModifierKind.DamageOverTime:
                    return string.IsNullOrWhiteSpace(damageType)
                        ? InventoryLocalization.Format("inventory-v3.status.dot", "{0} damage a second", Number(value))
                        : InventoryLocalization.Format("inventory-v3.status.dot-type", "{0} {1} damage a second", Number(value), damageType);
                case InventoryStatusModifierKind.HealOverTime:
                    return InventoryLocalization.Format("inventory-v3.status.hot", "restores {0} {1} a second", Number(value), stat);
                case InventoryStatusModifierKind.DamageDealt:
                    return InventoryLocalization.Format("inventory-v3.status.dealt", "{0}{1}% damage dealt", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.DamageTaken:
                    return InventoryLocalization.Format("inventory-v3.status.taken", "{0}{1}% damage taken", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.StatRegeneration:
                    return InventoryLocalization.Format("inventory-v3.status.regen", "{0}{1}% {2} regeneration", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)), stat);
                case InventoryStatusModifierKind.Root:
                    return InventoryLocalization.Get("inventory-v3.status.root", "cannot move");
                case InventoryStatusModifierKind.Stun:
                    return InventoryLocalization.Get("inventory-v3.status.stun", "cannot act");
                case InventoryStatusModifierKind.ScreenOverlay:
                    switch (modifier.screenStyle)
                    {
                        case InventoryStatusScreenStyle.Tint: return InventoryLocalization.Get("inventory-v3.status.screen-tint", "colours the view");
                        case InventoryStatusScreenStyle.Sway: return InventoryLocalization.Get("inventory-v3.status.screen-sway", "the view sways");
                        default: return InventoryLocalization.Get("inventory-v3.status.screen-dark", "darkens the view");
                    }
                case InventoryStatusModifierKind.MuffleAudio:
                    return InventoryLocalization.Get("inventory-v3.status.muffle", "muffled hearing");
                case InventoryStatusModifierKind.MovementInput:
                    return modifier.inputMode == InventoryStatusInputMode.Drift
                        ? InventoryLocalization.Get("inventory-v3.status.input-drift", "unsteady on your feet")
                        : InventoryLocalization.Get("inventory-v3.status.input-reverse", "movement controls reversed");
                case InventoryStatusModifierKind.BlockItemUse:
                    return string.IsNullOrWhiteSpace(modifier.tag)
                        ? InventoryLocalization.Get("inventory-v3.status.block-use", "cannot use items")
                        : InventoryLocalization.Format("inventory-v3.status.block-use-tag", "cannot use {0} items", modifier.tag);
                case InventoryStatusModifierKind.LockEquipped:
                    return InventoryLocalization.Get("inventory-v3.status.lock-equipped", "cursed gear can't be removed");
                case InventoryStatusModifierKind.DurabilityDrain:
                    return InventoryLocalization.Format("inventory-v3.status.drain", "equipped items lose {0} durability a second", Number(value));
                case InventoryStatusModifierKind.CarryWeight:
                    return InventoryLocalization.Format("inventory-v3.status.carry", "{0}{1}% carry weight", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.LootLuck:
                    return InventoryLocalization.Format("inventory-v3.status.luck", "{0}{1}% loot chance", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.VendorBuyPrice:
                    return InventoryLocalization.Format("inventory-v3.status.buy-price", "{0}{1}% buy prices", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.VendorSellPrice:
                    return InventoryLocalization.Format("inventory-v3.status.sell-price", "{0}{1}% sell prices", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.CraftingBonus:
                    return InventoryLocalization.Format("inventory-v3.status.crafting", "+{0}% byproduct chance", Number(value));
                case InventoryStatusModifierKind.LoseGrip:
                    return modifier.dropIntoWorld
                        ? InventoryLocalization.Format("inventory-v3.status.grip-drop", "{0}% chance to drop the weapon when hit", Number(value))
                        : InventoryLocalization.Format("inventory-v3.status.grip", "{0}% chance to lose grip of the weapon when hit", Number(value));
                case InventoryStatusModifierKind.Shield:
                {
                    string shield = InventoryLocalization.Format("inventory-v3.status.shield", "absorbs {0} damage", Number(value));
                    if (!string.IsNullOrWhiteSpace(modifier.tag))
                        shield = string.Equals(modifier.tag, "Physical", StringComparison.OrdinalIgnoreCase)
                            ? InventoryLocalization.Format("inventory-v3.status.shield-physical", "absorbs {0} physical damage", Number(value))
                            : InventoryLocalization.Format("inventory-v3.status.shield-type", "absorbs {0} {1} damage", Number(value), modifier.tag);
                    if (modifier.recharge > 0f)
                        shield += InventoryLocalization.Format("inventory-v3.status.shield-recharge", " (refills after {0} without a hit)", FormatSeconds(modifier.recharge));
                    return shield;
                }
                case InventoryStatusModifierKind.HealingReceived:
                    return InventoryLocalization.Format("inventory-v3.status.healing", "{0}{1}% healing received", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)));
                case InventoryStatusModifierKind.MaxStat:
                    return InventoryLocalization.Format("inventory-v3.status.max-stat", "{0}{1}% maximum {2}", value >= 0f ? "+" : "−", Number(Mathf.Abs(value)), stat);
                case InventoryStatusModifierKind.GrantResistance:
                    return modifier.value >= 100f
                        ? InventoryLocalization.Format("inventory-v3.status.grant-immune", "immune to {0} effects", modifier.tag)
                        : InventoryLocalization.Format("inventory-v3.status.grant-resist", "{0} effects last {1}% shorter", modifier.tag, Number(Mathf.Clamp(modifier.value, 0f, 100f)));
                case InventoryStatusModifierKind.Evasion:
                    return InventoryLocalization.Format("inventory-v3.status.evasion", "{0}% chance to ignore a hit", Number(Mathf.Clamp(value, 0f, 100f)));
                case InventoryStatusModifierKind.DamageToStat:
                    return InventoryLocalization.Format("inventory-v3.status.damage-to-stat", "{0}% of damage taken comes out of {1}", Number(Mathf.Clamp(value, 0f, 100f)), stat);
                case InventoryStatusModifierKind.Lifesteal:
                    return InventoryLocalization.Format("inventory-v3.status.lifesteal", "heals {0}% of damage dealt", Number(value));
                case InventoryStatusModifierKind.BurstDamage:
                {
                    string amount = string.IsNullOrWhiteSpace(damageType)
                        ? InventoryLocalization.Format("inventory-v3.status.burst", "{0} damage", Number(value))
                        : InventoryLocalization.Format("inventory-v3.status.burst-type", "{0} {1} damage", Number(value), damageType);
                    return modifier.timing == InventoryStatusBurstTiming.WhenItRunsOut
                        ? InventoryLocalization.Format("inventory-v3.status.burst-end", "{0} when it runs out", amount)
                        : InventoryLocalization.Format("inventory-v3.status.burst-now", "{0} when it lands", amount);
                }
                default:
                    return modifier.kind.ToString();
            }
        }

        private static string Number(float value) => value.ToString("0.##", CultureInfo.CurrentCulture);

        /// <summary>"2.5 s", "45 s", or "5 min".</summary>
        public static string FormatSeconds(float seconds)
        {
            if (seconds >= 120f && Mathf.Approximately(seconds % 60f, 0f))
                return InventoryLocalization.Format("inventory-v3.status.minutes", "{0} min", Number(seconds / 60f));
            return InventoryLocalization.Format("inventory-v3.status.seconds", "{0} s", Number(seconds));
        }

        /// <summary>Problems a designer should fix (no icon, no duration, nothing it does).</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(effectId)) problems.Add("It has no ID.");
            if (icon == null) problems.Add("It has no icon, so it cannot be shown.");
            if (modifiers.Count == 0) problems.Add("It changes nothing: add at least one modifier.");
            foreach (InventoryStatusModifier modifier in modifiers)
            {
                if (modifier == null) continue;
                bool needsStat = modifier.kind == InventoryStatusModifierKind.DamageOverTime || modifier.kind == InventoryStatusModifierKind.HealOverTime ||
                                 modifier.kind == InventoryStatusModifierKind.StatRegeneration;
                if (needsStat && string.IsNullOrWhiteSpace(modifier.statId)) problems.Add($"{modifier.kind} needs a stat (for example Health).");
                if (modifier.kind == InventoryStatusModifierKind.MoveSpeed && modifier.value <= -100f) problems.Add("Move Speed −100% or less stops the target; use Root instead.");
                bool strength = modifier.kind == InventoryStatusModifierKind.ScreenOverlay || modifier.kind == InventoryStatusModifierKind.MuffleAudio ||
                                modifier.kind == InventoryStatusModifierKind.LoseGrip;
                if (strength && (modifier.value <= 0f || modifier.value > 100f)) problems.Add($"{modifier.kind} needs a strength from 1 to 100.");
                if (modifier.kind == InventoryStatusModifierKind.DurabilityDrain && modifier.value <= 0f) problems.Add("Durability Drain needs a value above 0 (durability a second).");
                if (modifier.kind == InventoryStatusModifierKind.CarryWeight && modifier.value <= -90f) problems.Add("Carry Weight −90% or less leaves almost no carrying capacity.");
                if ((modifier.kind == InventoryStatusModifierKind.Shield || modifier.kind == InventoryStatusModifierKind.BurstDamage) && modifier.value <= 0f)
                    problems.Add($"{modifier.kind} needs a value above 0.");
                bool percent = modifier.kind == InventoryStatusModifierKind.Evasion || modifier.kind == InventoryStatusModifierKind.DamageToStat ||
                               modifier.kind == InventoryStatusModifierKind.GrantResistance || modifier.kind == InventoryStatusModifierKind.Lifesteal;
                if (percent && (modifier.value <= 0f || modifier.value > 100f)) problems.Add($"{modifier.kind} needs a percent from 1 to 100.");
                if (modifier.kind == InventoryStatusModifierKind.GrantResistance && string.IsNullOrWhiteSpace(modifier.tag))
                    problems.Add("Grant Resistance needs a tag (for example Control).");
                if ((modifier.kind == InventoryStatusModifierKind.DamageToStat || modifier.kind == InventoryStatusModifierKind.MaxStat) && string.IsNullOrWhiteSpace(modifier.statId))
                    problems.Add($"{modifier.kind} needs a stat (for example Stamina).");
                if (modifier.kind == InventoryStatusModifierKind.MaxStat && modifier.value <= -90f) problems.Add("Max Stat −90% or less leaves almost nothing.");
                if (modifier.kind == InventoryStatusModifierKind.BurstDamage && modifier.timing == InventoryStatusBurstTiming.WhenItRunsOut && IsPermanent)
                    problems.Add("Burst Damage when it runs out needs a duration: an effect that lasts until removed never runs out.");
            }
            return problems;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(effectId)) effectId = Guid.NewGuid().ToString("N");
        }

        /// <summary>Sets every value at once. Used by presets, the editor, and tests.</summary>
        public void SetData(string id, string title, string text, InventoryStatusEffectCategory kind, float seconds,
            InventoryStatusReapplyRule rule, int stacks, IEnumerable<InventoryStatusModifier> changes, string type = null,
            IEnumerable<string> effectTags = null, Color? tint = null, Sprite sprite = null)
        {
            effectId = id;
            displayName = title;
            description = text;
            category = kind;
            duration = Mathf.Max(0f, seconds);
            reapply = rule;
            maxStacks = Mathf.Max(1, stacks);
            modifiers = new List<InventoryStatusModifier>(changes ?? Array.Empty<InventoryStatusModifier>());
            damageType = type ?? string.Empty;
            tags = new List<string>(effectTags ?? Array.Empty<string>());
            if (tint.HasValue) color = tint.Value;
            if (sprite != null) icon = sprite;
        }

        /// <summary>Sets the look: the icon, what shows on the target, and what plays where it lands.</summary>
        public void SetVisuals(Sprite sprite, GameObject whileActive, GameObject whenApplied)
        {
            icon = sprite;
            activeEffect = whileActive;
            appliedEffect = whenApplied;
        }
    }
}
