using System;
using System.Collections.Generic;
using UnityEngine;
namespace MalbersAnimations.InventorySystem.V3
{
    [CreateAssetMenu(fileName="Equipment Profile", menuName="Malbers/Inventory V3/Equipment Profile")]
    public sealed class InventoryEquipmentProfile : ScriptableObject
    {
        [SerializeField] private List<InventoryEquipmentSlotDefinition> slots=new();
        public IReadOnlyList<InventoryEquipmentSlotDefinition> Slots=>slots;
        public InventoryEquipmentSlotDefinition Find(string slotId)=>string.IsNullOrWhiteSpace(slotId)?null:slots.Find(x=>x!=null&&string.Equals(x.SlotId,slotId,StringComparison.Ordinal));
        public InventoryEquipmentSlotDefinition Find(InventoryEquipmentSlot legacySlot)=>slots.Find(x=>x!=null&&x.LegacySlot==legacySlot);
#if UNITY_EDITOR
        public void EditorSetSlots(IEnumerable<InventoryEquipmentSlotDefinition> definitions)=>slots=new List<InventoryEquipmentSlotDefinition>(definitions??Array.Empty<InventoryEquipmentSlotDefinition>());
#endif
    }
}
