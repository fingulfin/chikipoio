using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Holding a dragged item over this (a page button, or any edge area you add it to) turns the inventory's page, so an
    /// item can be dragged onto another page. Page buttons get one automatically.
    /// </summary>
    [InventoryDescription("Turns the inventory page while an item is held over it", PrefabWiring = true)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers Animations/Inventory V3/Inventory Drag Page Flip")]
    public sealed class InventoryDragPageFlip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private InventoryV3Controller inventory;
        [Tooltip("-1 turns back a page, 1 turns forward.")]
        [SerializeField] private int direction = 1;
        [Tooltip("Seconds the dragged item must stay here before the page turns, then between further turns.")]
        [SerializeField, Min(0.1f)] private float holdSeconds = 0.6f;

        private PointerEventData hovering;
        private float nextFlip;

        public int Direction => direction;
        /// <summary>How many pages this has turned (for tests and effects).</summary>
        public int Flips { get; private set; }

        public void Configure(InventoryV3Controller owner, int pageDirection)
        {
            inventory = owner;
            direction = pageDirection < 0 ? -1 : 1;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsDraggingAnItem(eventData)) return;
            hovering = eventData;
            nextFlip = Time.unscaledTime + holdSeconds;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData == hovering) hovering = null;
        }

        private void OnDisable() => hovering = null;

        private void Update()
        {
            if (hovering == null) return;
            if (!IsDraggingAnItem(hovering)) { hovering = null; return; }
            if (Time.unscaledTime < nextFlip) return;
            nextFlip = Time.unscaledTime + holdSeconds;
            Flip();
        }

        /// <summary>Turns the page now, as holding a dragged item here does.</summary>
        public bool Flip()
        {
            if (inventory == null) return false;
            int before = inventory.PageIndex;
            if (direction < 0) inventory.PreviousPage(); else inventory.NextPage();
            bool turned = inventory.PageIndex != before;
            if (turned) Flips++;
            return turned;
        }

        private static bool IsDraggingAnItem(PointerEventData eventData) =>
            eventData != null && eventData.dragging && eventData.pointerDrag != null && eventData.pointerDrag.GetComponent<InventorySlotView>() != null;
    }
}
