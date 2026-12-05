using System.Collections.Generic;
using UnityEngine;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Compares an item's stats with what's equipped in the same slot. The inventory window's details and the shop use
    /// it, so both show the same numbers the same way.
    /// </summary>
    public static class InventoryItemComparison
    {
        /// <summary>One stat: what's equipped now, and what it would be.</summary>
        public readonly struct Line
        {
            public Line(string key, float from, float to)
            {
                Key = key;
                From = from;
                To = to;
            }

            public string Key { get; }
            public float From { get; }
            public float To { get; }
            public float Delta => To - From;
            public string Name => StatName(Key);
        }

        /// <summary>What's equipped in the item's slot (from the player's inventory), or null.</summary>
        public static InventorySlotState EquippedInSameSlot(InventoryLoadoutController loadout, InventoryContainer container,
            InventoryItemDefinition item)
        {
            if (loadout == null || loadout.Equipment == null || container == null || item == null || !item.IsEquippable) return null;
            string instance = loadout.Equipment.GetEquippedInstanceId(item.EquipmentSlotId);
            if (string.IsNullOrEmpty(instance)) return null;
            int index = container.FindByInstanceId(instance);
            InventorySlotState slot = index >= 0 ? container.GetSlot(index) : null;
            return slot != null && !slot.IsEmpty ? slot : null;
        }

        /// <summary>
        /// Every equipped copy that wearing <paramref name="item"/> would take off, from the player's inventory: what is in
        /// its slot, and for a pair, what is in the slots it covers, or the whole pair a single piece would go over. The
        /// copy itself (<paramref name="instanceId"/>) is never listed. Empty when nothing is in the way.
        /// </summary>
        public static List<InventorySlotState> EquippedReplacedBy(InventoryLoadoutController loadout, InventoryContainer container,
            InventoryItemDefinition item, string instanceId = null)
        {
            var result = new List<InventorySlotState>();
            if (loadout == null || loadout.Equipment == null || container == null || item == null || !item.IsEquippable) return result;
            foreach (EquippedItemReference reference in loadout.Equipment.PreviewDisplaced(item, instanceId ?? string.Empty, item.EquipmentSlotId))
            {
                if (string.IsNullOrEmpty(reference.InstanceId)) continue;
                int index = container.FindByInstanceId(reference.InstanceId);
                InventorySlotState slot = index >= 0 ? container.GetSlot(index) : null;
                if (slot != null && !slot.IsEmpty) result.Add(slot);
            }
            return result;
        }

        /// <summary>
        /// Compares an item with everything it would replace, added together: a pair of boots against a left and a right
        /// boot counts both. Each side counts its weapon damage, as <see cref="Compare(InventoryStatTotals, InventoryItemDefinition, int, InventoryStatTotals, InventorySlotState)"/> does.
        /// </summary>
        public static List<Line> Compare(InventoryStatTotals candidate, InventoryItemDefinition candidateItem, int candidateDurability,
            IReadOnlyList<InventorySlotState> replaced, InventoryInstanceStatService stats)
        {
            var sum = new InventoryStatTotals();
            if (replaced != null && stats != null)
                foreach (InventorySlotState slot in replaced)
                    sum.Add(WithWeaponDamage(stats.Compute(slot), slot.Definition, slot.Durability));
            return Compare(WithWeaponDamage(candidate, candidateItem, candidateDurability), sum);
        }

        /// <summary>"Iron Sabaton (Left) + Iron Sabaton (Right)", or one name for one item.</summary>
        public static string ReplacedName(IReadOnlyList<InventorySlotState> replaced, InventoryModificationCatalog rules,
            InventoryEquipmentProfile profile = null)
        {
            if (replaced == null || replaced.Count == 0) return string.Empty;
            var names = new List<string>(replaced.Count);
            foreach (InventorySlotState slot in replaced)
            {
                string name = InventoryItemPresentation.DisplayName(slot, rules);
                if (slot.Definition != null && slot.Definition.IsMultiSlot)
                    name += " (" + InventoryEquipmentCoverage.Describe(slot.Definition, profile).ToLowerInvariant() + ")";
                names.Add(name);
            }
            return string.Join(" + ", names);
        }

        /// <summary>
        /// When a single piece would replace a pair, the side left bare: "Left Hand will be bare." Null otherwise.
        /// </summary>
        public static string BareSideNote(InventoryLoadoutController loadout, InventoryItemDefinition item, IReadOnlyList<InventorySlotState> replaced)
        {
            if (loadout == null || loadout.Equipment == null || item == null || item.IsMultiSlot || replaced == null) return null;
            var bare = new List<string>();
            foreach (InventorySlotState slot in replaced)
            {
                if (slot.Definition == null || !slot.Definition.IsMultiSlot) continue;
                foreach (string id in InventoryEquipmentCoverage.ValidSlots(slot.Definition, loadout.EquipmentProfile))
                    if (id != item.EquipmentSlotId && !bare.Contains(id)) bare.Add(id);
            }
            if (bare.Count == 0) return null;
            var names = new List<string>(bare.Count);
            foreach (string id in bare) names.Add(InventoryEquipmentCoverage.SlotName(id, loadout.EquipmentProfile));
            return InventoryLocalization.Format("inventory-v3.compare.bare", "{0} will be bare.", string.Join(" + ", names));
        }

        /// <summary>Every stat either side has, in the candidate's order then the equipped item's.</summary>
        public static List<Line> Compare(InventoryStatTotals candidate, InventoryStatTotals equipped)
        {
            var keys = new List<string>(StatKeys(candidate));
            foreach (string key in StatKeys(equipped)) if (!keys.Contains(key)) keys.Add(key);
            var lines = new List<Line>(keys.Count);
            foreach (string key in keys) lines.Add(new Line(key, Value(equipped, key), Value(candidate, key)));
            return lines;
        }

        /// <summary>
        /// Compares two items, counting each weapon's own damage (its Super Item's Attack) in Damage, the same way the
        /// Damage row does. Use this whenever the items are known; the totals alone hold only the inventory bonuses.
        /// </summary>
        public static List<Line> Compare(InventoryStatTotals candidate, InventoryItemDefinition candidateItem, int candidateDurability,
            InventoryStatTotals equipped, InventorySlotState equippedSlot) =>
            Compare(WithWeaponDamage(candidate, candidateItem, candidateDurability),
                WithWeaponDamage(equipped, equippedSlot?.Definition, equippedSlot != null ? equippedSlot.Durability : 0));

        /// <summary>A copy of <paramref name="totals"/> with the weapon's own damage added to Damage (none when it is broken).</summary>
        public static InventoryStatTotals WithWeaponDamage(InventoryStatTotals totals, InventoryItemDefinition item, int durability)
        {
            if (item == null || InventoryInstanceStatService.IsBroken(item, durability) ||
                !InventoryWeaponDamage.TryGetBaseDamage(item, out float own) || own <= 0f) return totals;
            var result = new InventoryStatTotals();
            if (totals != null) result.Add(totals);
            result.AddCombat(InventoryCombatModifier.Damage, own);
            return result;
        }

        /// <summary>1 when the candidate's stats add up to more, −1 when less, 0 when the same (or nothing to compare).</summary>
        public static int Verdict(IReadOnlyList<Line> lines)
        {
            float sum = 0f;
            if (lines != null) foreach (Line line in lines) sum += line.Delta;
            return Mathf.Approximately(sum, 0f) ? 0 : sum > 0f ? 1 : -1;
        }

        /// <summary>"8 → 20 +12" with the old value muted and the change in gain, loss, or muted colour.</summary>
        public static string Format(Line line, InventoryUITheme theme)
        {
            string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
            float delta = line.Delta;
            Color color = Mathf.Approximately(delta, 0f) ? P.Muted(theme) : delta > 0f ? P.Gain(theme) : P.Loss(theme);
            string sign = Mathf.Approximately(delta, 0f) ? "=" : (delta > 0f ? "+" : "−") + Number(Mathf.Abs(delta));
            return "<color=" + muted + ">" + Number(line.From) + "</color>  →  " + Number(line.To) +
                   "  <color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + sign + "</color>";
        }

        public static IEnumerable<string> StatKeys(InventoryStatTotals totals)
        {
            if (totals == null) yield break;
            foreach (KeyValuePair<string, float> pair in totals.Stats) if (!Mathf.Approximately(pair.Value, 0f)) yield return pair.Key;
            foreach (KeyValuePair<InventoryCombatModifier, float> pair in totals.Combat)
                if (!Mathf.Approximately(pair.Value, 0f)) yield return "combat:" + pair.Key;
        }

        public static float Value(InventoryStatTotals totals, string key)
        {
            if (totals == null) return 0f;
            return key.StartsWith("combat:") && System.Enum.TryParse(key.Substring(7), out InventoryCombatModifier modifier)
                ? totals.GetCombat(modifier)
                : totals.GetStat(key);
        }

        public static string StatName(string key)
        {
            string id = key.StartsWith("combat:") ? key.Substring(7) : key;
            return InventoryLocalization.Get("inventory-v3.stat." + id.ToLowerInvariant(),
                System.Text.RegularExpressions.Regex.Replace(id, "(\\B[A-Z])", " $1"));
        }

        public static string Number(float value) => value.ToString("0.##");
    }
}
