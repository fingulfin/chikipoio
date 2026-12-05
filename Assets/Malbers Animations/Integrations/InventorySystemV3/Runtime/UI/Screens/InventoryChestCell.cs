using UnityEngine;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Input for one production UI chest cell: focus or click selects it, Submit carries or places a stack, double-click
    /// quick-transfers it across, and the mouse drags it onto another cell.
    /// </summary>
    [InventoryDescription("Input for one cell of the chest or backpack grid", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryChestCell : MonoBehaviour, ISelectHandler, ISubmitHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [SerializeField] private InventoryChestScreen screen;
        [SerializeField] private InventoryChestGrid grid;
        [SerializeField] private int index;

        public InventoryChestGrid Grid => grid;
        public int Index => index;
        public InventoryKitSlot Visual { get; private set; }

        public void Configure(InventoryChestScreen owner, InventoryChestGrid side, int slot)
        {
            screen = owner;
            grid = side;
            index = slot;
            Visual = GetComponent<InventoryKitSlot>();
            if (Application.isPlaying)
                InventoryTooltipTrigger.Attach(gameObject, InventoryTooltipKind.Item, () => screen != null ? screen.TooltipSlot(grid, index) : null);
        }

        public void OnSelect(BaseEventData eventData) => screen?.Focus(grid, index);

        public void OnSubmit(BaseEventData eventData) => screen?.Submit(grid, index);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || screen == null) return;
            if (eventData.clickCount >= 2) screen.QuickTransfer(grid, index);
            else screen.Focus(grid, index);
        }

        private InventoryDragGhost ghost;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (screen == null) return;
            screen.BeginDrag(grid, index);
            Sprite icon = screen.IconAt(grid, index);
            if (icon == null) return;
            ghost = GetComponentInParent<InventoryDragGhost>(true);
            ghost?.Show(icon, eventData);
        }

        public void OnDrag(PointerEventData eventData) => ghost?.Move(eventData);

        public void OnEndDrag(PointerEventData eventData)
        {
            ghost?.Hide();
            ghost = null;
            screen?.EndDrag();
        }

        public void OnDrop(PointerEventData eventData) => screen?.DropOn(grid, index);
    }
}
