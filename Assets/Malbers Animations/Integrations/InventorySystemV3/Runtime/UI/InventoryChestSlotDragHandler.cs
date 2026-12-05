using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryChestSlotDragHandler : MonoBehaviour,
        IBeginDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler
    {
        [SerializeField] private InventoryChestCoordinator coordinator;
        [SerializeField] private InventoryPagedCollectionView page;
        [SerializeField] private InventoryChestGrid grid;
        [SerializeField, Min(0)] private int localIndex;

        public void OnBeginDrag(PointerEventData eventData)
        {
            coordinator?.BeginDrag(grid, page != null ? page.GetSourceIndex(localIndex) : localIndex);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.pointerCurrentRaycast.gameObject == null) coordinator?.CancelDrag();
        }

        public void OnDrop(PointerEventData eventData)
        {
            coordinator?.Drop(grid, page != null ? page.GetSourceIndex(localIndex) : localIndex);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.clickCount < 2) return;
            QuickTransfer();
        }

        /// <summary>
        /// Transfers this exact focused row across the chest boundary: deposit for a player row, withdraw for a
        /// chest row. Used by both the mouse double-click and the controller Quick Transfer command so X acts on the
        /// visibly focused storage side rather than a stale main-inventory selection.
        /// </summary>
        public InventoryOperationResult QuickTransfer(int quantity = 0)
        {
            if (coordinator == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No chest coordinator.");
            int sourceIndex = page != null ? page.GetSourceIndex(localIndex) : localIndex;
            return grid == InventoryChestGrid.Player
                ? coordinator.QuickTransferPlayerSlot(sourceIndex, quantity)
                : coordinator.QuickTransferChestSlot(sourceIndex, quantity);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryChestCoordinator owner, InventoryPagedCollectionView pagedView,
            InventoryChestGrid sourceGrid, int rowIndex)
        {
            coordinator = owner;
            page = pagedView;
            grid = sourceGrid;
            localIndex = Mathf.Max(0, rowIndex);
        }
#endif
    }
}
