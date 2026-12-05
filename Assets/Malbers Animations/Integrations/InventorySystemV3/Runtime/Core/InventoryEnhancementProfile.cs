using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What happens when an enhancement roll fails.</summary>
    public enum InventoryEnhancementFailure
    {
        /// <summary>The level is kept; the materials are used.</summary>
        Nothing,
        /// <summary>The level drops by one unless a protection item is used.</summary>
        DropOne,
        /// <summary>The item is destroyed unless a protection item is used.</summary>
        Destroy
    }

    /// <summary>How an enhancement attempt ended.</summary>
    public enum InventoryEnhancementOutcome
    {
        None,
        Upgraded,
        Kept,
        Dropped,
        Destroyed
    }

    /// <summary>The rules for reaching one enhancement level.</summary>
    [Serializable]
    public sealed class InventoryEnhancementStep
    {
        [Tooltip("The level this step reaches (+1, +2, ...).")]
        [Min(1)] public int level = 1;
        [Range(0f, 1f)] public float successChance = 1f;
        public InventoryEnhancementFailure failure = InventoryEnhancementFailure.Nothing;
        [Min(0)] public long cost;
        public List<InventoryRecipeIngredient> materials = new List<InventoryRecipeIngredient>();
    }

    /// <summary>
    /// Enhancement rules: per-level odds, costs, materials, and failure modes; milestone levels with a bonus; the stat
    /// multiplier per level; and the protection item. The default follows the product decision: below +6 a failure only
    /// uses the materials, from +6 a failure drops one level, and a Warding Charm prevents the drop.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Enhancement Profile", menuName = "Malbers/Inventory V3/Enhancement Profile")]
    public sealed class InventoryEnhancementProfile : ScriptableObject
    {
        [SerializeField] private InventoryCurrencyDefinition currency;
        [SerializeField] private List<InventoryEnhancementStep> steps = new List<InventoryEnhancementStep>();
        [Tooltip("Base stats grow by this fraction per level (0.1 = +10% per level).")]
        [SerializeField, Min(0f)] private float statMultiplierPerLevel = 0.1f;
        [SerializeField] private List<int> milestoneLevels = new List<int> { 3, 6, 9 };
        [Tooltip("Extra fraction of base stats for each milestone reached.")]
        [InventoryShowIf(nameof(milestoneLevels))]
        [SerializeField, Min(0f)] private float milestoneMultiplier = 0.05f;
        [Tooltip("Bonus per level for items without base stats.")]
        [SerializeField] private InventoryStatBlock flatBonusPerLevel = new InventoryStatBlock();
        [Tooltip("Used on an attempt to stop a failed roll dropping the level or destroying the item. Consumed only when it does.")]
        [SerializeField] private InventoryItemDefinition protectionItem;

        public InventoryCurrencyDefinition Currency => currency;
        public IReadOnlyList<InventoryEnhancementStep> Steps => steps;
        public float StatMultiplierPerLevel => statMultiplierPerLevel;
        public IReadOnlyList<int> MilestoneLevels => milestoneLevels;
        public float MilestoneMultiplier => milestoneMultiplier;
        public InventoryStatBlock FlatBonusPerLevel => flatBonusPerLevel ?? (flatBonusPerLevel = new InventoryStatBlock());
        public InventoryItemDefinition ProtectionItem => protectionItem;

        /// <summary>The step that reaches <paramref name="level"/>, or null.</summary>
        public InventoryEnhancementStep StepTo(int level) => steps.FirstOrDefault(step => step != null && step.level == level);

        public int MilestonesReached(int level) => milestoneLevels.Count(milestone => milestone > 0 && milestone <= level);
        public bool IsMilestone(int level) => milestoneLevels.Contains(level);

        /// <summary>The bonus an enhancement level adds on top of scaled base stats: milestones, or a flat bonus.</summary>
        public InventoryStatBlock BonusFor(InventoryItemDefinition item, int level)
        {
            if (item == null || level <= 0) return null;
            return item.BaseStats.IsEmpty
                ? FlatBonusPerLevel.Scaled(level)
                : item.BaseStats.Scaled(MilestonesReached(level) * milestoneMultiplier);
        }

#if UNITY_EDITOR
        public void EditorSetData(InventoryCurrencyDefinition cost, IEnumerable<InventoryEnhancementStep> levelSteps,
            InventoryItemDefinition protection, float multiplier = 0.1f, IEnumerable<int> milestones = null, float milestoneBonus = 0.05f,
            InventoryStatBlock flatPerLevel = null)
        {
            currency = cost;
            steps = new List<InventoryEnhancementStep>(levelSteps ?? Enumerable.Empty<InventoryEnhancementStep>());
            protectionItem = protection;
            statMultiplierPerLevel = Mathf.Max(0f, multiplier);
            milestoneLevels = new List<int>(milestones ?? new[] { 3, 6, 9 });
            milestoneMultiplier = Mathf.Max(0f, milestoneBonus);
            flatBonusPerLevel = flatPerLevel ?? new InventoryStatBlock();
        }

        /// <summary>The product default: ten levels, odds falling from 100% to 30%, soft failure below +6, drops from +6.</summary>
        public static IEnumerable<InventoryEnhancementStep> DefaultSteps(InventoryItemDefinition material)
        {
            float[] odds = { 1f, 0.95f, 0.9f, 0.85f, 0.8f, 0.7f, 0.6f, 0.5f, 0.4f, 0.3f };
            for (int level = 1; level <= odds.Length; level++)
            {
                yield return new InventoryEnhancementStep
                {
                    level = level,
                    successChance = odds[level - 1],
                    failure = level < 6 ? InventoryEnhancementFailure.Nothing : InventoryEnhancementFailure.DropOne,
                    cost = 10L * level,
                    materials = material != null
                        ? new List<InventoryRecipeIngredient> { new InventoryRecipeIngredient(material, Mathf.CeilToInt(level / 2f)) }
                        : new List<InventoryRecipeIngredient>()
                };
            }
        }
#endif
    }
}
