using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Player-facing names for what an equipped item covers: "Left Foot" for an ordinary item, "Both feet" for a pair
    /// worn on the left and right of the same body part, and "Cape + Head" for any other combination. Shared by the
    /// Loadout cards, the details panel, tooltips, and notifications so they always say the same thing.
    /// </summary>
    public static class InventoryEquipmentCoverage
    {
        /// <summary>The name for a set of slots, its own slot first.</summary>
        public static string Describe(IReadOnlyList<string> slotIds, InventoryEquipmentProfile profile)
        {
            if (slotIds == null || slotIds.Count == 0) return string.Empty;
            if (slotIds.Count == 1) return SlotName(slotIds[0], profile);
            if (slotIds.Count == 2 && TryBothSides(slotIds[0], slotIds[1], out string part))
                return InventoryLocalization.Format("inventory-v3.loadout.both", "Both {0}", part);

            var names = new List<string>(slotIds.Count);
            foreach (string id in slotIds) names.Add(SlotName(id, profile));
            return string.Join(" + ", names);
        }

        /// <summary>Every slot an item takes when worn in its own slot, named ("Both feet").</summary>
        public static string Describe(InventoryItemDefinition item, InventoryEquipmentProfile profile) =>
            item != null ? Describe(ValidSlots(item, profile), profile) : string.Empty;

        /// <summary>
        /// The item's name, followed by what it covers when it is a pair: "Leather Gloves (both hands)". An ordinary item
        /// is just its name.
        /// </summary>
        public static string NameWithCoverage(InventoryItemDefinition item, InventoryEquipmentProfile profile)
        {
            if (item == null) return string.Empty;
            if (!item.IsMultiSlot) return item.DisplayName;
            string covers = Describe(item, profile);
            return string.IsNullOrEmpty(covers) ? item.DisplayName : $"{item.DisplayName} ({LowerFirst(covers)})";
        }

        /// <summary>The slots an item covers that exist in the profile (any slot when there is no profile).</summary>
        public static IReadOnlyList<string> ValidSlots(InventoryItemDefinition item, InventoryEquipmentProfile profile)
        {
            var result = new List<string>();
            if (item == null) return result;
            foreach (string id in item.CoveredSlotIds)
                if (profile == null || profile.Find(id) != null || id == item.EquipmentSlotId) result.Add(id);
            return result;
        }

        /// <summary>A slot's display name from the profile, or a readable form of its id.</summary>
        public static string SlotName(string slotId, InventoryEquipmentProfile profile)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return string.Empty;
            InventoryEquipmentSlotDefinition slot = profile != null ? profile.Find(slotId) : null;
            if (slot != null) return slot.DisplayName;
            string[] words = slotId.Split('-');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        /// <summary>
        /// True for "left-X" with "right-X" (either order), giving the plural body part: feet, hands, lower legs.
        /// </summary>
        public static bool TryBothSides(string a, string b, out string part)
        {
            part = null;
            string left = a != null && a.StartsWith("left-") ? a.Substring(5) : b != null && b.StartsWith("left-") ? b.Substring(5) : null;
            string right = a != null && a.StartsWith("right-") ? a.Substring(6) : b != null && b.StartsWith("right-") ? b.Substring(6) : null;
            if (string.IsNullOrEmpty(left) || left != right) return false;
            part = Plural(left.Replace('-', ' '));
            return true;
        }

        private static string Plural(string bodyPart)
        {
            if (bodyPart.EndsWith("foot")) return bodyPart.Substring(0, bodyPart.Length - 4) + "feet";
            return bodyPart.EndsWith("s") ? bodyPart : bodyPart + "s";
        }

        private static string LowerFirst(string value) =>
            string.IsNullOrEmpty(value) ? value : char.ToLowerInvariant(value[0]) + value.Substring(1);
    }
}
