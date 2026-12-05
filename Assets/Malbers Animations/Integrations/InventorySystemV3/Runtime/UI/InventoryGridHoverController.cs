using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryGridHoverController : MonoBehaviour, IPointerExitHandler
    {
        [SerializeField] private InventoryV3Controller inventory;

        public void OnPointerExit(PointerEventData eventData)
        {
            inventory?.ClearVisibleSlotHover();
        }

        private void OnDisable()
        {
            inventory?.ClearVisibleSlotHover();
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller owner)
        {
            inventory = owner;
        }
#endif
    }
}
