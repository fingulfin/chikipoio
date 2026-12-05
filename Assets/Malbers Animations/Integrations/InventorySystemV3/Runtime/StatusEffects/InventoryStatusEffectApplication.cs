using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// One effect an item applies: which effect, how likely, for how long, and how many stacks. Every source (hits, use
    /// actions, equipment, traps) is authored with this, so they all read the same.
    /// </summary>
    [Serializable]
    public sealed class InventoryStatusEffectApplication : ISerializationCallbackReceiver
    {
        public InventoryStatusEffectDefinition effect;
        [Tooltip("Chance to apply, from 0 to 1.")]
        [InventoryShowIf(nameof(effect))]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Seconds it lasts. 0 uses the effect's own duration.")]
        [InventoryShowIf(nameof(effect))]
        [Min(0f)] public float durationOverride;
        [InventoryShowIf(nameof(effect))]
        [Min(1)] public int stacks = 1;

        public InventoryStatusEffectApplication() { }

        // A list entry added by growing the array in code (SerializedProperty.arraySize++) gets zeros instead of these
        // defaults, so it would never apply. Stacks can't be 0 from the Inspector, so 0 means "never set up": repair it.
        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (stacks >= 1) return;
            stacks = 1;
            if (chance <= 0f) chance = 1f;
        }

        public InventoryStatusEffectApplication(InventoryStatusEffectDefinition effect, float chance = 1f, float duration = 0f, int stacks = 1)
        {
            this.effect = effect;
            this.chance = Mathf.Clamp01(chance);
            durationOverride = Mathf.Max(0f, duration);
            this.stacks = Mathf.Max(1, stacks);
        }

        public float Duration => effect == null ? 0f : durationOverride > 0f ? durationOverride : effect.Duration;

        /// <summary>"Burning (100%)" or "Poisoned (25%, 6 s)".</summary>
        public string Label
        {
            get
            {
                if (effect == null) return InventoryLocalization.Get("inventory-v3.status.missing", "(no effect)");
                string percent = (chance * 100f).ToString("0", CultureInfo.CurrentCulture) + "%";
                return durationOverride > 0f
                    ? $"{effect.DisplayName} ({percent}, {InventoryStatusEffectDefinition.FormatSeconds(durationOverride)})"
                    : $"{effect.DisplayName} ({percent})";
            }
        }

        /// <summary>"Hits apply Burning (100%)." for a list of on-hit applications.</summary>
        public static string DescribeOnHit(IEnumerable<InventoryStatusEffectApplication> applications) =>
            Describe(applications, "inventory-v3.status.on-hit", "Hits apply {0}.");

        /// <summary>"Grants Haste while equipped."</summary>
        public static string DescribeGrants(IEnumerable<InventoryStatusEffectApplication> applications) =>
            Describe(applications, "inventory-v3.status.grants", "Grants {0} while equipped.", true);

        /// <summary>"Applies Well Fed (100%)." for a use action.</summary>
        public static string DescribeOnUse(IEnumerable<InventoryStatusEffectApplication> applications) =>
            Describe(applications, "inventory-v3.status.on-use", "Applies {0}.");

        // Granted effects are simply had while the item is equipped, so their chance is not shown.
        private static string Describe(IEnumerable<InventoryStatusEffectApplication> applications, string key, string fallback, bool namesOnly = false)
        {
            List<string> labels = (applications ?? Enumerable.Empty<InventoryStatusEffectApplication>())
                .Where(value => value?.effect != null).Select(value => namesOnly ? value.effect.DisplayName : value.Label).ToList();
            return labels.Count == 0 ? string.Empty : InventoryLocalization.Format(key, fallback, string.Join(", ", labels));
        }
    }

    /// <summary>
    /// Resistance to an effect (or to every effect with a tag, such as Cold): the percent it shortens the effect by.
    /// 100% is immunity.
    /// </summary>
    [Serializable]
    public sealed class InventoryStatusResistance
    {
        [Tooltip("The effect resisted. Leave empty to resist every effect with the tag below.")]
        public InventoryStatusEffectDefinition effect;
        [Tooltip("Resists every effect with this tag (for example Cold). Used when no effect is set.")]
        [InventoryShowIf(nameof(effect), InventoryShowWhen.NotSet)]
        public string tag;
        [Tooltip("How much shorter the effect lasts. 100 is immunity.")]
        [Range(0f, 100f)] public float percent = 50f;

        public InventoryStatusResistance() { }

        public InventoryStatusResistance(InventoryStatusEffectDefinition effect, float percent)
        {
            this.effect = effect;
            this.percent = Mathf.Clamp(percent, 0f, 100f);
        }

        public bool Covers(InventoryStatusEffectDefinition target) =>
            target != null && (effect != null ? effect == target || effect.EffectId == target.EffectId : target.HasTag(tag));

        /// <summary>"Resists Chilled (50%)." or "Immune to Cold effects."</summary>
        public string Label
        {
            get
            {
                string what = effect != null ? effect.DisplayName
                    : InventoryLocalization.Format("inventory-v3.status.tag-effects", "{0} effects", tag);
                return percent >= 100f
                    ? InventoryLocalization.Format("inventory-v3.status.immune", "Immune to {0}.", what)
                    : InventoryLocalization.Format("inventory-v3.status.resists", "Resists {0} ({1}%).", what,
                        percent.ToString("0", CultureInfo.CurrentCulture));
            }
        }

        /// <summary>Combined resistance (0–1) of several sources to one effect: each shortens what the others left.</summary>
        public static float Combine(IEnumerable<InventoryStatusResistance> resistances, InventoryStatusEffectDefinition effect)
        {
            float remaining = 1f;
            foreach (InventoryStatusResistance resistance in resistances ?? Enumerable.Empty<InventoryStatusResistance>())
                if (resistance != null && resistance.Covers(effect)) remaining *= 1f - Mathf.Clamp01(resistance.percent / 100f);
            return 1f - remaining;
        }
    }
}
