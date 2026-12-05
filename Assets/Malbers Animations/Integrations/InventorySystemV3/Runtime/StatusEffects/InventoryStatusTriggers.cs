using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>When a trigger on an item or enchantment fires.</summary>
    public enum InventoryStatusTriggerWhen
    {
        /// <summary>The wearer lands a real hit with this item (or, for armour, with anything).</summary>
        IHitSomething,
        /// <summary>The wearer takes a real hit (damage over time never counts).</summary>
        IAmStruck,
        /// <summary>The wearer kills something.</summary>
        IKillSomething,
        /// <summary>The wearer's health falls below a percent. It re-arms once health is back above it.</summary>
        MyHealthFallsBelow,
        /// <summary>A hit would kill the wearer: they stay on 1 health instead.</summary>
        AHitWouldKillMe
    }

    /// <summary>Who a trigger's effects go to.</summary>
    public enum InventoryStatusTriggerTarget
    {
        /// <summary>The wearer.</summary>
        Me,
        /// <summary>The other one: the target hit, the attacker, or what was killed.</summary>
        TheOther
    }

    /// <summary>
    /// One trigger on an item or enchantment: when something happens, apply effects to the wearer or the other one, with a
    /// chance and a cooldown. For example "When struck: the attacker gets Bleeding" (Thorns).
    /// </summary>
    [Serializable]
    public sealed class InventoryStatusTrigger
    {
        public InventoryStatusTriggerWhen when = InventoryStatusTriggerWhen.IHitSomething;
        [Tooltip("Who gets the effects: the wearer, or the other one (the target hit, or the attacker).")]
        [InventoryShowIf(nameof(when), InventoryStatusTriggerWhen.IHitSomething, InventoryStatusTriggerWhen.IAmStruck)]
        public InventoryStatusTriggerTarget appliesTo = InventoryStatusTriggerTarget.Me;
        [Tooltip("Chance it fires, from 0 to 1.")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Health percent it fires below.")]
        [InventoryShowIf(nameof(when), InventoryStatusTriggerWhen.MyHealthFallsBelow)]
        [Range(1f, 99f)] public float healthPercent = 25f;
        [Tooltip("Seconds before it can fire again (per attacker for When struck). Saved for the health triggers.")]
        [Min(0f)] public float cooldown;
        public List<InventoryStatusEffectApplication> effects = new List<InventoryStatusEffectApplication>();

        public InventoryStatusTrigger() { }

        public InventoryStatusTrigger(InventoryStatusTriggerWhen when, InventoryStatusTriggerTarget appliesTo, float chance, float cooldown,
            params InventoryStatusEffectApplication[] effects)
        {
            this.when = when;
            this.appliesTo = appliesTo;
            this.chance = Mathf.Clamp01(chance);
            this.cooldown = Mathf.Max(0f, cooldown);
            this.effects = new List<InventoryStatusEffectApplication>(effects ?? Array.Empty<InventoryStatusEffectApplication>());
        }

        /// <summary>Who actually gets the effects: health and lethal triggers always go to the wearer.</summary>
        public InventoryStatusTriggerTarget Target =>
            when == InventoryStatusTriggerWhen.IHitSomething || when == InventoryStatusTriggerWhen.IAmStruck ? appliesTo : InventoryStatusTriggerTarget.Me;

        public bool HasEffects => effects != null && effects.Any(value => value?.effect != null);

        /// <summary>"When struck: the attacker gets Bleeding (100%)." in one sentence.</summary>
        public string Describe()
        {
            string names = string.Join(", ", (effects ?? new List<InventoryStatusEffectApplication>())
                .Where(value => value?.effect != null).Select(value => value.effect.DisplayName));
            if (string.IsNullOrEmpty(names)) names = InventoryLocalization.Get("inventory-v3.status.missing", "(no effect)");
            string odds = chance < 0.999f ? " (" + (chance * 100f).ToString("0", CultureInfo.CurrentCulture) + "%)" : string.Empty;
            string wait = cooldown > 0f
                ? InventoryLocalization.Format("inventory-v3.trigger.cooldown", " At most once every {0}.", InventoryStatusEffectDefinition.FormatSeconds(cooldown))
                : string.Empty;
            bool other = Target == InventoryStatusTriggerTarget.TheOther;
            switch (when)
            {
                case InventoryStatusTriggerWhen.IAmStruck:
                    return (other
                        ? InventoryLocalization.Format("inventory-v3.trigger.struck-other", "When struck: the attacker gets {0}{1}.", names, odds)
                        : InventoryLocalization.Format("inventory-v3.trigger.struck-me", "When struck: you get {0}{1}.", names, odds)) + wait;
                case InventoryStatusTriggerWhen.IKillSomething:
                    return InventoryLocalization.Format("inventory-v3.trigger.kill", "When you kill: you get {0}{1}.", names, odds) + wait;
                case InventoryStatusTriggerWhen.MyHealthFallsBelow:
                    return InventoryLocalization.Format("inventory-v3.trigger.low", "When your health falls below {0}%: you get {1}{2}.",
                        healthPercent.ToString("0", CultureInfo.CurrentCulture), names, odds) + wait;
                case InventoryStatusTriggerWhen.AHitWouldKillMe:
                    return InventoryLocalization.Format("inventory-v3.trigger.lethal", "When a hit would kill you: you stay on 1 health and get {0}.", names) + wait;
                default:
                    return (other
                        ? InventoryLocalization.Format("inventory-v3.trigger.hit-other", "When you hit: the target gets {0}{1}.", names, odds)
                        : InventoryLocalization.Format("inventory-v3.trigger.hit-me", "When you hit: you get {0}{1}.", names, odds)) + wait;
            }
        }

        /// <summary>Every trigger's sentence, joined.</summary>
        public static string DescribeAll(IEnumerable<InventoryStatusTrigger> triggers) =>
            string.Join(" ", (triggers ?? Enumerable.Empty<InventoryStatusTrigger>()).Where(value => value != null && value.HasEffects).Select(value => value.Describe()));
    }

    /// <summary>What a bonus damage rule checks on the target.</summary>
    public enum InventoryBonusDamageCondition
    {
        /// <summary>The target's health is below a percent (Executioner).</summary>
        TargetHealthBelow,
        /// <summary>The target has an effect with a tag (Kindling: Fire).</summary>
        TargetHasTag,
        /// <summary>The target has one effect.</summary>
        TargetHasEffect
    }

    /// <summary>
    /// "+X% damage against targets that…": dealt as an extra hit straight after the real one, with the weapon's damage type,
    /// so the floating numbers show it. Never on damage over time.
    /// </summary>
    [Serializable]
    public sealed class InventoryBonusDamage
    {
        public InventoryBonusDamageCondition condition = InventoryBonusDamageCondition.TargetHealthBelow;
        [Tooltip("Health percent the target must be below.")]
        [InventoryShowIf(nameof(condition), InventoryBonusDamageCondition.TargetHealthBelow)]
        [Range(1f, 99f)] public float healthPercent = 25f;
        [Tooltip("The tag an effect on the target must have (for example Fire).")]
        [InventoryShowIf(nameof(condition), InventoryBonusDamageCondition.TargetHasTag)]
        public string tag;
        [InventoryShowIf(nameof(condition), InventoryBonusDamageCondition.TargetHasEffect)]
        public InventoryStatusEffectDefinition effect;
        [Tooltip("Extra damage, as a percent of the hit.")]
        [Min(1f)] public float percent = 30f;

        public InventoryBonusDamage() { }

        public InventoryBonusDamage(InventoryBonusDamageCondition condition, float percent, float healthPercent = 25f, string tag = null,
            InventoryStatusEffectDefinition effect = null)
        {
            this.condition = condition;
            this.percent = Mathf.Max(1f, percent);
            this.healthPercent = healthPercent;
            this.tag = tag;
            this.effect = effect;
        }

        /// <summary>True when <paramref name="target"/> meets the condition. <paramref name="healthFraction"/> is its health (0–1), or negative when unknown.</summary>
        public bool Applies(InventoryStatusReceiver target, float healthFraction)
        {
            switch (condition)
            {
                case InventoryBonusDamageCondition.TargetHasTag:
                    return target != null && !string.IsNullOrWhiteSpace(tag) && target.HasEffectWithTag(tag);
                case InventoryBonusDamageCondition.TargetHasEffect:
                    return target != null && effect != null && target.Has(effect);
                default:
                    return healthFraction >= 0f && healthFraction * 100f < healthPercent;
            }
        }

        /// <summary>"+50% damage against targets under 25% health."</summary>
        public string Describe()
        {
            string amount = percent.ToString("0", CultureInfo.CurrentCulture);
            switch (condition)
            {
                case InventoryBonusDamageCondition.TargetHasTag:
                    return InventoryLocalization.Format("inventory-v3.bonus.tag", "+{0}% damage against anything with a {1} effect.", amount, tag);
                case InventoryBonusDamageCondition.TargetHasEffect:
                    return InventoryLocalization.Format("inventory-v3.bonus.effect", "+{0}% damage against {1} targets.", amount,
                        effect != null ? effect.DisplayName : InventoryLocalization.Get("inventory-v3.status.missing", "(no effect)"));
                default:
                    return InventoryLocalization.Format("inventory-v3.bonus.low", "+{0}% damage against targets under {1}% health.", amount,
                        healthPercent.ToString("0", CultureInfo.CurrentCulture));
            }
        }

        public static string DescribeAll(IEnumerable<InventoryBonusDamage> rules) =>
            string.Join(" ", (rules ?? Enumerable.Empty<InventoryBonusDamage>()).Where(value => value != null).Select(value => value.Describe()));
    }

    /// <summary>
    /// One real hit, as the status system sees it: who hit whom, with what, where, and for how much. Integrations build it
    /// (the Malbers adapter does it for melee and arrows); a game's own damage code can too, then call
    /// <see cref="InventoryStatusEffects.ReportHit"/>.
    /// </summary>
    public struct InventoryHitReport
    {
        /// <summary>The character that hit (its root).</summary>
        public GameObject Attacker;
        /// <summary>What was hit (any collider of it; the root is resolved).</summary>
        public GameObject Target;
        /// <summary>The item instance that hit, or empty.</summary>
        public string InstanceId;
        public InventoryItemDefinition Item;
        public InventoryEnchantmentDefinition Enchantment;
        /// <summary>Where it landed, when known.</summary>
        public Vector3? Point;
        /// <summary>Damage the hit did (0 when not known).</summary>
        public float Damage;
        /// <summary>The hit's damage type (empty is physical).</summary>
        public string DamageType;

        /// <summary>The on-hit effects of the item and its enchantment.</summary>
        public IEnumerable<InventoryStatusEffectApplication> OnHitEffects
        {
            get
            {
                if (Item != null) foreach (InventoryStatusEffectApplication value in Item.OnHitEffects) yield return value;
                if (Enchantment != null) foreach (InventoryStatusEffectApplication value in Enchantment.OnHitEffects) yield return value;
            }
        }

        /// <summary>The bonus damage rules of the item and its enchantment.</summary>
        public IEnumerable<InventoryBonusDamage> BonusDamage
        {
            get
            {
                if (Item != null) foreach (InventoryBonusDamage value in Item.BonusDamage) yield return value;
                if (Enchantment != null) foreach (InventoryBonusDamage value in Enchantment.BonusDamage) yield return value;
            }
        }

        /// <summary>How many others the on-hit effects also jump to, and how far (the larger of the item's and the enchantment's).</summary>
        public int ChainTargets => Mathf.Max(Item != null ? Item.ChainTargets : 0, Enchantment != null ? Enchantment.ChainTargets : 0);
        public float ChainRadius => Mathf.Max(Item != null ? Item.ChainRadius : 0f, Enchantment != null ? Enchantment.ChainRadius : 0f);
    }
}
