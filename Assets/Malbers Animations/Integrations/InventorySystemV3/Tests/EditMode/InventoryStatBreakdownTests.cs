using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryStatBreakdownTests
    {
        private sealed class Rules : IInventoryModificationRules
        {
            public float EnhancementMultiplierPerLevel => 0.1f;
            public InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level) => InventoryStatBlock.Of("damage", level);
            public InventoryStatBlock GetGemStats(string gemId) => InventoryStatBlock.Of("damage", 4f);
            public InventoryStatBlock GetRuneStats(string runeId) => InventoryStatBlock.Of("frost", 1f);
            public InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds) => null;
            public InventoryStatBlock GetEnchantmentStats(string enchantmentId) => InventoryStatBlock.Of("frost", 6f);
            public InventoryItemDefinition GetSocketableItem(string socketableId) => null;
            public string GetDisplayName(string id) => id;
        }

        [Test]
        public void Breakdown_SplitsBySourceAndSumsToTheTotal()
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            try
            {
                var serialized = new SerializedObject(item);
                serialized.FindProperty("stackable").boolValue = false;
                serialized.FindProperty("canEnhance").boolValue = true;
                serialized.FindProperty("maxEnhancementLevel").intValue = 10;
                serialized.FindProperty("socketCount").intValue = 2;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                item.BaseStats.stats.Add(new InventoryStatBonus("damage", 10f));
                var mods = new InventoryItemModifications(3, new[] { "ruby", null }, null, "frost-edge", 12);
                var service = new InventoryInstanceStatService(new Rules());

                InventoryStatBreakdown parts = service.Breakdown(item, 0, mods);
                InventoryStatTotals total = service.Compute(item, 0, mods);
                Assert.That(parts.Base.GetStat("damage"), Is.EqualTo(10f).Within(0.001f));
                Assert.That(parts.Enhancement.GetStat("damage"), Is.EqualTo(3f + 3f).Within(0.001f), "30% scaling plus a +3 bonus.");
                Assert.That(parts.Sockets.GetStat("damage"), Is.EqualTo(4f).Within(0.001f));
                Assert.That(parts.Enchantment.GetStat("frost"), Is.EqualTo(6f).Within(0.001f));
                foreach (string stat in new[] { "damage", "frost" })
                    Assert.That(parts.Total.GetStat(stat), Is.EqualTo(total.GetStat(stat)).Within(0.001f), stat + " sums to the total.");
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }
    }
}
