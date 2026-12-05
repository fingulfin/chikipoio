using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A rune word: an exact sequence of runes that, placed in order with no gaps on a valid item, grants a bonus on top
    /// of the runes' own. Valid items are limited by equipment slot and category; empty lists accept any.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Rune Word", menuName = "Malbers/Inventory V3/Rune Word")]
    public sealed class InventoryRuneWordDefinition : ScriptableObject
    {
        [SerializeField] private string runeWordId;
        [SerializeField] private string displayName = "New Rune Word";
        [SerializeField] private List<InventorySocketableDefinition> sequence = new List<InventorySocketableDefinition>();
        [Tooltip("Equipment slot IDs this word works on, such as \"main-hand\". Empty accepts any.")]
        [SerializeField] private List<string> validEquipmentSlotIds = new List<string>();
        [Tooltip("Item categories this word works on. Empty accepts any.")]
        [SerializeField] private List<InventoryItemCategory> validCategories = new List<InventoryItemCategory>();
        [SerializeField] private InventoryStatBlock wordBonus = new InventoryStatBlock();

        public string RuneWordId => runeWordId;
        public string DisplayName => displayName;
        public IReadOnlyList<InventorySocketableDefinition> Sequence => sequence;
        public InventoryStatBlock WordBonus => wordBonus ?? (wordBonus = new InventoryStatBlock());
        public IEnumerable<string> SequenceIds => sequence.Select(rune => rune != null ? rune.SocketableId : string.Empty);

        /// <summary>True when the word can be spelled on this item: slot and category fit, and the item has enough rune slots.</summary>
        public bool IsValidFor(InventoryItemDefinition item)
        {
            if (item == null || sequence.Count == 0 || item.RuneSlotCount < sequence.Count) return false;
            if (validEquipmentSlotIds.Count > 0 && !validEquipmentSlotIds.Contains(item.EquipmentSlotId)) return false;
            return validCategories.Count == 0 || validCategories.Contains(item.Category);
        }

        /// <summary>Exactly this word, in order, with nothing missing or extra.</summary>
        public bool IsSpelledBy(IReadOnlyList<string> runeIds) => runeIds != null && runeIds.SequenceEqual(SequenceIds);

        /// <summary>The runes so far are the start of this word, so it can still be completed.</summary>
        public bool IsStartedBy(IReadOnlyList<string> runeIds) =>
            runeIds != null && runeIds.Count <= sequence.Count && SequenceIds.Take(runeIds.Count).SequenceEqual(runeIds);

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(runeWordId)) runeWordId = Guid.NewGuid().ToString("N");
        }

#if UNITY_EDITOR
        public void EditorSetData(string id, string title, IEnumerable<InventorySocketableDefinition> runes, InventoryStatBlock bonus,
            IEnumerable<string> slotIds = null, IEnumerable<InventoryItemCategory> categories = null)
        {
            runeWordId = id;
            displayName = title;
            sequence = new List<InventorySocketableDefinition>(runes ?? Enumerable.Empty<InventorySocketableDefinition>());
            wordBonus = bonus ?? new InventoryStatBlock();
            validEquipmentSlotIds = new List<string>(slotIds ?? Enumerable.Empty<string>());
            validCategories = new List<InventoryItemCategory>(categories ?? Enumerable.Empty<InventoryItemCategory>());
        }
#endif
    }
}
