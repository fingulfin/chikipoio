using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventorySocketableKind
    {
        Gem,
        Rune
    }

    public enum InventoryGemTier
    {
        Chipped,
        Flawed,
        Normal,
        Flawless,
        Perfect
    }

    /// <summary>
    /// A gem or rune that can go into an item. The one in the backpack is an ordinary item (linked here); this asset adds
    /// what it gives once socketed. Gems can be removed and combine upward through <see cref="UpgradesTo"/>; runes are
    /// permanent and spell rune words in order.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Socketable", menuName = "Malbers/Inventory V3/Socketable (Gem or Rune)")]
    public sealed class InventorySocketableDefinition : ScriptableObject
    {
        [SerializeField] private string socketableId;
        [SerializeField] private InventorySocketableKind kind;
        [InventoryShowIf(nameof(kind), InventorySocketableKind.Gem)]
        [SerializeField] private InventoryGemTier tier = InventoryGemTier.Normal;
        [Tooltip("The backpack item this gem or rune is.")]
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField] private InventoryStatBlock stats = new InventoryStatBlock();
        [Tooltip("Short mark shown in socket and rune slots, such as \"El\".")]
        [SerializeField] private string glyph;
        [SerializeField] private Color color = Color.white;
        [Tooltip("Gems only: what three of this gem combine into.")]
        [InventoryShowIf(nameof(kind), InventorySocketableKind.Gem)]
        [SerializeField] private InventorySocketableDefinition upgradesTo;

        public string SocketableId => socketableId;
        public InventorySocketableKind Kind => kind;
        public InventoryGemTier Tier => tier;
        public InventoryItemDefinition Item => item;
        public InventoryStatBlock Stats => stats ?? (stats = new InventoryStatBlock());
        public string Glyph => string.IsNullOrWhiteSpace(glyph) ? DisplayName : glyph;
        public Color Color => color;
        public InventorySocketableDefinition UpgradesTo => kind == InventorySocketableKind.Gem ? upgradesTo : null;
        public string DisplayName => item != null ? item.DisplayName : name;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(socketableId)) socketableId = Guid.NewGuid().ToString("N");
        }

#if UNITY_EDITOR
        public void EditorSetData(string id, InventorySocketableKind socketKind, InventoryItemDefinition backpackItem,
            InventoryStatBlock bonus, string mark = null, InventoryGemTier gemTier = InventoryGemTier.Normal,
            InventorySocketableDefinition upgrade = null, Color? tint = null)
        {
            socketableId = id;
            kind = socketKind;
            item = backpackItem;
            stats = bonus ?? new InventoryStatBlock();
            glyph = mark;
            tier = gemTier;
            upgradesTo = upgrade;
            color = tint ?? Color.white;
        }
#endif
    }
}
