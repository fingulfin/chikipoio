using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryEquipmentPresentationMode
    {
        None,
        WeaponManager,
        UnskinnedPrefab,
        SkinnedMesh,
        CustomAdapter
    }

    [CreateAssetMenu(fileName = "Equipment Slot", menuName = "Malbers/Inventory V3/Equipment Slot")]
    public sealed class InventoryEquipmentSlotDefinition : ScriptableObject
    {
        [SerializeField] private string slotId;
        [SerializeField] private string displayName;
        [SerializeField] private InventoryEquipmentSlot legacySlot;
        [SerializeField] private InventoryEquipmentPresentationMode presentationMode;
        [InventoryShowIf(nameof(presentationMode), InventoryEquipmentPresentationMode.UnskinnedPrefab,
            InventoryEquipmentPresentationMode.SkinnedMesh, InventoryEquipmentPresentationMode.CustomAdapter)]
        [SerializeField] private string characterAnchorName;
        [SerializeField] private bool armourSlot;

        public string SlotId => slotId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public InventoryEquipmentSlot LegacySlot => legacySlot;
        public InventoryEquipmentPresentationMode PresentationMode => presentationMode;
        public string CharacterAnchorName => characterAnchorName;
        public bool ArmourSlot => armourSlot;

#if UNITY_EDITOR
        public void EditorSetData(string id, string label, InventoryEquipmentSlot legacy,
            InventoryEquipmentPresentationMode mode, string anchorName, bool isArmour)
        {
            slotId = id;
            displayName = label;
            legacySlot = legacy;
            presentationMode = mode;
            characterAnchorName = anchorName;
            armourSlot = isArmour;
        }
#endif
    }

    /// <summary>One side of a pair that has its own mesh, for example Left Hand → Glove_L.</summary>
    [Serializable]
    public sealed class InventoryEquipmentSideVisual
    {
        [SerializeField] private InventoryEquipmentSlotDefinition slot;
        [SerializeField] private GameObject prefab;

        public InventoryEquipmentSideVisual() { }

        public InventoryEquipmentSideVisual(InventoryEquipmentSlotDefinition slot, GameObject prefab)
        {
            this.slot = slot;
            this.prefab = prefab;
        }

        public InventoryEquipmentSlotDefinition Slot => slot;
        public GameObject Prefab => prefab;
    }

    public static class InventoryEquipmentSlotIds
    {
        public static string FromLegacy(InventoryEquipmentSlot slot) => slot == InventoryEquipmentSlot.None
            ? string.Empty
            : slot.ToString().ToLowerInvariant();
    }
}
