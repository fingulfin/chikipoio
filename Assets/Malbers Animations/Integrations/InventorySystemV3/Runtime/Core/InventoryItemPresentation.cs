namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Display text for a modified instance: "Iron Sword +3", with the rune word it spells when rules supply one. The
    /// item definition's own name never changes.
    /// </summary>
    public static class InventoryItemPresentation
    {
        public static string DisplayName(InventoryItemDefinition item, InventoryItemModifications modifications,
            IInventoryModificationRules rules = null)
        {
            if (item == null) return string.Empty;
            string name = string.IsNullOrWhiteSpace(item.DisplayName) ? item.name : item.DisplayName;
            modifications = InventoryItemModifications.OrNone(modifications);
            if (modifications.EnhancementLevel > 0) name += " +" + modifications.EnhancementLevel;
            string word = rules is IInventoryRuneWordNaming naming ? naming.GetRuneWordName(item, modifications.RuneIds) : null;
            return string.IsNullOrWhiteSpace(word) ? name : $"{name} · {word}";
        }

        public static string DisplayName(InventorySlotState slot, IInventoryModificationRules rules = null) =>
            slot == null || slot.IsEmpty ? string.Empty : DisplayName(slot.Definition, slot.Modifications, rules);
    }

    /// <summary>Optional: rules that can name the rune word an item's runes spell.</summary>
    public interface IInventoryRuneWordNaming
    {
        string GetRuneWordName(InventoryItemDefinition item, System.Collections.Generic.IReadOnlyList<string> runeIds);
    }
}
