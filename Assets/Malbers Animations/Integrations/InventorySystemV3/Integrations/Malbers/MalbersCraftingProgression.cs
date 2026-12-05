using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Optional sample: crafting disciplines stored as Malbers stats. XP from crafts is added to each discipline's stat, the
    /// level is the stat's value divided by XP per level, and each level adds a little quality (more byproducts). Assign it
    /// as the workbench's progression provider; without a provider Inventory V3 shows no XP or levels.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Integrations/Malbers Crafting Progression (Sample)")]
    public sealed class MalbersCraftingProgression : MonoBehaviour, IInventoryCraftingProgression
    {
        [Serializable]
        public sealed class Discipline
        {
            [Tooltip("The recipe's progression discipline, such as \"smithing\".")]
            public string disciplineId = "smithing";
            [Tooltip("Name of the Malbers stat that stores this discipline's XP. Give it a large maximum.")]
            public string statName = "Smithing";
            [Min(1f)] public float xpPerLevel = 100f;
            [Min(0)] public int maxLevel = 50;
            [Tooltip("Quality per level (0.02 = +2% byproduct chance per level).")]
            [Min(0f)] public float qualityPerLevel = 0.02f;
        }

        [SerializeField] private Stats stats;
        [SerializeField] private List<Discipline> disciplines = new List<Discipline> { new Discipline() };

        public IReadOnlyList<Discipline> Disciplines => disciplines;

        /// <summary>The level for an amount of XP.</summary>
        public static int LevelFor(float xp, float xpPerLevel, int maxLevel) =>
            Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, xp) / Mathf.Max(1f, xpPerLevel) + 0.0001f), 0, Mathf.Max(0, maxLevel));

        public int GetLevel(string disciplineId)
        {
            Discipline discipline = Find(disciplineId);
            IMStat stat = Stat(discipline);
            return stat != null ? LevelFor(stat.Value, discipline.xpPerLevel, discipline.maxLevel) : 0;
        }

        public void AwardXp(string disciplineId, int xp)
        {
            if (xp <= 0) return;
            Stat(Find(disciplineId))?.Modify(xp);
        }

        public float GetQualityBonus(string disciplineId)
        {
            Discipline discipline = Find(disciplineId);
            return discipline != null ? GetLevel(disciplineId) * discipline.qualityPerLevel : 0f;
        }

        public void Configure(Stats target, IEnumerable<Discipline> values)
        {
            stats = target;
            disciplines = new List<Discipline>(values ?? Array.Empty<Discipline>());
        }

        private void Reset() => stats = GetComponentInParent<Stats>();

        private Discipline Find(string disciplineId) =>
            string.IsNullOrWhiteSpace(disciplineId) ? null : disciplines.Find(value => value != null && value.disciplineId == disciplineId);

        private IMStat Stat(Discipline discipline)
        {
            if (discipline == null) return null;
            if (stats == null) stats = GetComponentInParent<Stats>();
            return stats != null ? stats.Stat_Get(discipline.statName) : null;
        }
    }
}
