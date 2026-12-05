using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What sets a reaction off once the target has its first effect.</summary>
    public enum InventoryStatusReactionTrigger
    {
        /// <summary>The target receives an effect (or an effect with a tag).</summary>
        ReceivesEffect,
        /// <summary>The target takes a real weapon hit (Shatter).</summary>
        WeaponHit
    }

    /// <summary>
    /// A combination of effects that does something extra: when a target that HAS one effect (or tag) RECEIVES another,
    /// the reaction happens. For example Soaked + Shocked = Electrocuted. Reactions live in the status catalog's Reactions
    /// list and are checked in list order: the first match wins, and effects a reaction applies never set off another one.
    /// </summary>
    [CreateAssetMenu(fileName = "Status Reaction", menuName = "Malbers/Inventory V3/Status Reaction", order = 42)]
    public sealed class InventoryStatusReaction : ScriptableObject
    {
        [SerializeField] private string reactionId;
        [SerializeField] private string displayName = "New Reaction";
        [SerializeField] private Sprite icon;
        [Tooltip("Tints its callout and its icon in the Codex.")]
        [SerializeField] private Color color = new Color(1f, 0.85f, 0.25f, 1f);
        [SerializeField, TextArea(2, 4)] private string description;

        [Tooltip("The effect the target must already have. Leave empty to use the tag below.")]
        [SerializeField] private InventoryStatusEffectDefinition hasEffect;
        [Tooltip("Any effect with this tag counts (for example Wet).")]
        [InventoryShowIf(nameof(hasEffect), InventoryShowWhen.NotSet)]
        [SerializeField] private string hasTag;
        [SerializeField] private InventoryStatusReactionTrigger trigger = InventoryStatusReactionTrigger.ReceivesEffect;
        [Tooltip("The effect that sets it off. Leave empty to use the tag below.")]
        [InventoryShowIf(nameof(trigger), InventoryStatusReactionTrigger.ReceivesEffect)]
        [SerializeField] private InventoryStatusEffectDefinition receivesEffect;
        [Tooltip("Any effect with this tag sets it off (for example Shock).")]
        [InventoryShowIf(nameof(trigger), InventoryStatusReactionTrigger.ReceivesEffect)]
        [InventoryShowIf(nameof(receivesEffect), InventoryShowWhen.NotSet)]
        [SerializeField] private string receivesTag;
        [Tooltip("Also works the other way round: receiving the first while having the second.")]
        [InventoryShowIf(nameof(trigger), InventoryStatusReactionTrigger.ReceivesEffect)]
        [SerializeField] private bool eitherOrder;

        [Tooltip("Remove the effects that matched the first part (for example Soaked).")]
        [SerializeField] private bool removeWhatItHad = true;
        [Tooltip("The incoming effect never lands.")]
        [InventoryShowIf(nameof(trigger), InventoryStatusReactionTrigger.ReceivesEffect)]
        [SerializeField] private bool blockWhatItReceived = true;
        [Tooltip("Effects the reaction applies (for example Electrocuted). They never set off another reaction.")]
        [SerializeField] private List<InventoryStatusEffectApplication> apply = new List<InventoryStatusEffectApplication>();
        [Tooltip("Damage dealt once when it happens.")]
        [SerializeField, Min(0f)] private float burstDamage;
        [Tooltip("Damage type of the burst (Fire, Ice…), which colours the Malbers damage number.")]
        [InventoryShowIf(nameof(burstDamage))]
        [SerializeField] private string damageType;
        [Tooltip("Leaves an area that applies these effects to anyone inside (Toxic Fumes). Empty leaves no area.")]
        [SerializeField] private List<InventoryStatusEffectApplication> areaEffects = new List<InventoryStatusEffectApplication>();
        [InventoryShowIf(nameof(areaEffects))]
        [SerializeField, Min(0.5f)] private float areaRadius = 3f;
        [InventoryShowIf(nameof(areaEffects))]
        [SerializeField, Min(0.5f)] private float areaSeconds = 4f;
        [Tooltip("The area's look (for example a poison cloud).")]
        [InventoryShowIf(nameof(areaEffects))]
        [SerializeField] private GameObject areaEffect;
        [Tooltip("Played where it happens (for example a burst of steam).")]
        [SerializeField] private GameObject burstEffect;
        [Tooltip("Floats over the target when it happens, for example \"Shatter!\". Empty uses the name.")]
        [SerializeField] private string callout;
        [Tooltip("Seconds before it can happen again on the same target.")]
        [SerializeField, Min(0f)] private float cooldown = 1f;

        public string ReactionId => reactionId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public Sprite Icon => icon;
        public Color Color => color;
        public string Description => description ?? string.Empty;
        public InventoryStatusEffectDefinition HasEffect => hasEffect;
        public string HasTag => hasTag ?? string.Empty;
        public InventoryStatusReactionTrigger Trigger => trigger;
        public InventoryStatusEffectDefinition ReceivesEffect => receivesEffect;
        public string ReceivesTag => receivesTag ?? string.Empty;
        public bool EitherOrder => eitherOrder && trigger == InventoryStatusReactionTrigger.ReceivesEffect;
        public bool RemoveWhatItHad => removeWhatItHad;
        public bool BlockWhatItReceived => blockWhatItReceived && trigger == InventoryStatusReactionTrigger.ReceivesEffect;
        public IReadOnlyList<InventoryStatusEffectApplication> Apply => apply ?? (apply = new List<InventoryStatusEffectApplication>());
        public float BurstDamage => Mathf.Max(0f, burstDamage);
        public string DamageType => damageType ?? string.Empty;
        public IReadOnlyList<InventoryStatusEffectApplication> AreaEffects => areaEffects ?? (areaEffects = new List<InventoryStatusEffectApplication>());
        public bool LeavesArea => AreaEffects.Any(value => value?.effect != null);
        public float AreaRadius => Mathf.Max(0.5f, areaRadius);
        public float AreaSeconds => Mathf.Max(0.5f, areaSeconds);
        public GameObject AreaEffect => areaEffect;
        public GameObject BurstEffect => burstEffect;
        public string Callout => string.IsNullOrWhiteSpace(callout) ? DisplayName + "!" : callout;
        public float Cooldown => Mathf.Max(0f, cooldown);

        /// <summary>True when <paramref name="effect"/> is the first part (what the target has).</summary>
        public bool MatchesHas(InventoryStatusEffectDefinition effect) => Matches(effect, hasEffect, hasTag);

        /// <summary>True when <paramref name="effect"/> is the second part (what sets it off).</summary>
        public bool MatchesReceives(InventoryStatusEffectDefinition effect) =>
            trigger == InventoryStatusReactionTrigger.ReceivesEffect && Matches(effect, receivesEffect, receivesTag);

        private static bool Matches(InventoryStatusEffectDefinition effect, InventoryStatusEffectDefinition wanted, string tag)
        {
            if (effect == null) return false;
            if (wanted != null) return wanted == effect || !string.IsNullOrEmpty(wanted.EffectId) && wanted.EffectId == effect.EffectId;
            return !string.IsNullOrWhiteSpace(tag) && effect.HasTag(tag);
        }

        /// <summary>"Soaked" or "Wet".</summary>
        public string HasLabel => hasEffect != null ? hasEffect.DisplayName : HasTag;

        /// <summary>"Shocked", "Shock", or "a weapon hit".</summary>
        public string ReceivesLabel => trigger == InventoryStatusReactionTrigger.WeaponHit
            ? InventoryLocalization.Get("inventory-v3.reaction.weapon-hit", "a weapon hit")
            : receivesEffect != null ? receivesEffect.DisplayName : ReceivesTag;

        /// <summary>What it does, one line per part: "Removes Soaked.", "Applies Electrocuted.", "15 Electric damage."</summary>
        public List<string> DescribeResult()
        {
            var lines = new List<string>();
            if (removeWhatItHad) lines.Add(InventoryLocalization.Format("inventory-v3.reaction.removes", "Removes {0}.", HasLabel));
            if (BlockWhatItReceived) lines.Add(InventoryLocalization.Format("inventory-v3.reaction.blocks", "The {0} never lands.", ReceivesLabel));
            List<string> applied = Apply.Where(value => value?.effect != null).Select(value => value.effect.DisplayName).ToList();
            if (applied.Count > 0) lines.Add(InventoryLocalization.Format("inventory-v3.reaction.applies", "Applies {0}.", string.Join(", ", applied)));
            if (BurstDamage > 0f)
                lines.Add(string.IsNullOrWhiteSpace(damageType)
                    ? InventoryLocalization.Format("inventory-v3.reaction.damage", "{0} damage.", BurstDamage.ToString("0.#", CultureInfo.CurrentCulture))
                    : InventoryLocalization.Format("inventory-v3.reaction.damage-type", "{0} {1} damage.", BurstDamage.ToString("0.#", CultureInfo.CurrentCulture), damageType));
            if (LeavesArea)
                lines.Add(InventoryLocalization.Format("inventory-v3.reaction.area", "Leaves a {0} m area for {1} that applies {2} to anyone inside.",
                    AreaRadius.ToString("0.#", CultureInfo.CurrentCulture), InventoryStatusEffectDefinition.FormatSeconds(AreaSeconds),
                    string.Join(", ", AreaEffects.Where(value => value?.effect != null).Select(value => value.effect.DisplayName))));
            if (EitherOrder) lines.Add(InventoryLocalization.Get("inventory-v3.reaction.either", "Works in either order."));
            return lines;
        }

        /// <summary>"Electrocuted: Soaked + Shocked. Removes Soaked. …" in one paragraph.</summary>
        public string Summary => InventoryLocalization.Format("inventory-v3.reaction.summary", "{0}: {1} + {2}.", DisplayName, HasLabel, ReceivesLabel) +
                                 " " + string.Join(" ", DescribeResult());

        /// <summary>Problems a designer should fix.</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(reactionId)) problems.Add("It has no ID.");
            if (hasEffect == null && string.IsNullOrWhiteSpace(hasTag)) problems.Add("It needs a first part: an effect or a tag the target has.");
            if (trigger == InventoryStatusReactionTrigger.ReceivesEffect && receivesEffect == null && string.IsNullOrWhiteSpace(receivesTag))
                problems.Add("It needs a second part: an effect or a tag that sets it off.");
            if (!removeWhatItHad && !BlockWhatItReceived && !Apply.Any(value => value?.effect != null) && BurstDamage <= 0f && !LeavesArea)
                problems.Add("It does nothing: remove, block, apply, deal damage, or leave an area.");
            // Putting back the very thing it needs (Wet + Shock that applies Wet) is almost always a mistake. Applying something
            // with the incoming tag is fine (Flash Freeze: Cold in, Frozen out): reactions never chain.
            foreach (InventoryStatusEffectApplication value in Apply)
                if (value?.effect != null && MatchesHas(value.effect))
                    problems.Add($"It applies {value.effect.DisplayName}, which matches what it needs the target to have. Reactions never chain, but this is probably a mistake.");
            return problems;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(reactionId)) reactionId = Guid.NewGuid().ToString("N");
        }

        /// <summary>Sets every value at once. Used by presets, the demo, and tests.</summary>
        public void SetData(string id, string title, string text, Color tint, InventoryStatusEffectDefinition has, string hasTagValue,
            InventoryStatusReactionTrigger when, InventoryStatusEffectDefinition receives, string receivesTagValue, bool bothWays,
            bool removeHad, bool blockReceived, IEnumerable<InventoryStatusEffectApplication> applies, float damage, string type,
            string calloutText, float wait = 1f)
        {
            reactionId = id;
            displayName = title;
            description = text;
            color = tint;
            hasEffect = has;
            hasTag = hasTagValue;
            trigger = when;
            receivesEffect = receives;
            receivesTag = receivesTagValue;
            eitherOrder = bothWays;
            removeWhatItHad = removeHad;
            blockWhatItReceived = blockReceived;
            apply = new List<InventoryStatusEffectApplication>(applies ?? Array.Empty<InventoryStatusEffectApplication>());
            burstDamage = Mathf.Max(0f, damage);
            damageType = type;
            callout = calloutText;
            cooldown = Mathf.Max(0f, wait);
        }

        /// <summary>Sets the area it leaves behind (none when <paramref name="effects"/> is empty).</summary>
        public void SetArea(IEnumerable<InventoryStatusEffectApplication> effects, float radius, float seconds, GameObject look)
        {
            areaEffects = new List<InventoryStatusEffectApplication>(effects ?? Array.Empty<InventoryStatusEffectApplication>());
            areaRadius = Mathf.Max(0.5f, radius);
            areaSeconds = Mathf.Max(0.5f, seconds);
            areaEffect = look;
        }

        /// <summary>Sets the icon and the burst played where it happens.</summary>
        public void SetVisuals(Sprite sprite, GameObject burst)
        {
            icon = sprite;
            burstEffect = burst;
        }
    }
}
