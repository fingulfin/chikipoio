using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryChestGrid
    {
        Player,
        Chest
    }

    [System.Serializable]
    public sealed class InventoryChestEvent : UnityEvent<InventoryChest>
    {
    }

    [DisallowMultipleComponent]
    public sealed class InventoryChestCoordinator : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller playerInventory;
        public InventoryV3Controller PlayerInventory => playerInventory;
        [SerializeField] private InventoryFeatureShowcaseController featureShowcase;
        [SerializeField] private InventoryChestEvent onChestOpened = new InventoryChestEvent();
        [SerializeField] private InventoryChestEvent onChestClosed = new InventoryChestEvent();
        [SerializeField] private Slider transferQuantitySlider;

        private InventoryChestGrid dragSourceGrid;
        private int dragSourceSlot = -1;

        public InventoryChest ActiveChest { get; private set; }
        public event System.Action<InventoryOperationResult> TransferCompleted;

        private void Awake()
        {
            // Older configured prefabs used the pre-rename "03 Chest" path and therefore serialized this reference
            // as null after the panel became "03 Chest Storage". Resolve it defensively so upgraded/customer assets
            // gain exact-quantity controller transfers even before their next editor repair pass.
            if (transferQuantitySlider == null)
            {
                Transform slider = transform.Find(
                    "V3 Feature Mockups/03 Chest Storage/Window/Transfer Quantity Slider");
                transferQuantitySlider = slider != null ? slider.GetComponent<Slider>() : null;
            }
        }

        public void Open(InventoryChest chest)
        {
            if (chest == null)
            {
                return;
            }

            ActiveChest = chest;
            featureShowcase?.OpenFeature(3);
            onChestOpened.Invoke(chest);
        }

        public void Close(InventoryChest chest)
        {
            if (ActiveChest != chest)
            {
                return;
            }

            featureShowcase?.CloseFeatures();
            ActiveChest = null;
            onChestClosed.Invoke(chest);
        }

        public InventoryOperationResult QuickTransferPlayerSlot(int playerSlot, int quantity = 0)
        {
            return ActiveChest != null
                ? ActiveChest.Deposit(playerInventory.Container, playerSlot, quantity)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No chest is open.");
        }

        public InventoryOperationResult QuickTransferChestSlot(int chestSlot, int quantity = 0)
        {
            return ActiveChest != null
                ? ActiveChest.Withdraw(playerInventory.Container, chestSlot, quantity)
                : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No chest is open.");
        }

        public void BeginDrag(InventoryChestGrid grid, int slot)
        {
            dragSourceGrid = grid;
            dragSourceSlot = slot;
        }

        public void CancelDrag()
        {
            dragSourceSlot = -1;
        }

        public InventoryOperationResult Drop(InventoryChestGrid destinationGrid, int destinationSlot) =>
            Drop(destinationGrid, destinationSlot, Mathf.RoundToInt(transferQuantitySlider != null ? transferQuantitySlider.value : 0f));

        /// <summary>Drops the dragged stack, moving <paramref name="quantity"/> items (0 moves the whole stack).</summary>
        public InventoryOperationResult Drop(InventoryChestGrid destinationGrid, int destinationSlot, int quantity)
        {
            using InventoryChangeReasons.Scope changeReason = InventoryChangeReasons.Begin(dragSourceGrid == InventoryChestGrid.Player ? InventoryChangeReason.ChestDeposit : InventoryChangeReason.ChestWithdraw);
            if (dragSourceSlot < 0 || ActiveChest == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No chest drag is active.");

            InventoryContainer source = dragSourceGrid == InventoryChestGrid.Player
                ? playerInventory.Container : ActiveChest.Container;
            InventoryContainer destination = destinationGrid == InventoryChestGrid.Player
                ? playerInventory.Container : ActiveChest.Container;
            InventoryOperationResult result = source == destination
                ? source.Move(dragSourceSlot, destinationSlot, quantity)
                : InventoryTransferService.TransferToSlot(source, destination, dragSourceSlot, destinationSlot, quantity);
            dragSourceSlot = -1;
            TransferCompleted?.Invoke(result);
            return result;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller inventory, InventoryFeatureShowcaseController features, Slider quantitySlider = null)
        {
            playerInventory = inventory;
            featureShowcase = features;
            transferQuantitySlider = quantitySlider;
        }
#endif
    }
}
