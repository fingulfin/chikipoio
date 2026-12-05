using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    public sealed class InventoryPrimaryActionsController : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryFeatureShowcaseController features;
        [SerializeField] private Button equipButton;
        [Tooltip("Optional. Equips the selected main-hand weapon into the off hand for dual wielding.")]
        [SerializeField] private Button offHandButton;
        [SerializeField] private Button unequipButton;
        [SerializeField] private Button hotbarButton;
        [SerializeField] private Button splitButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button sellButton;

        private InventoryWindowController window;
        private InventoryUINavigationCoordinator navigation;

        private void OnEnable()
        {
            if (inventory == null || loadout == null || loadout.Equipment == null)
            {
                enabled = false;
                return;
            }

            inventory.SelectionChanged += HandleSelectionChanged;
            loadout.Equipment.Changed += Refresh;
            if (window == null) window = GetComponent<InventoryWindowController>();
            if (navigation == null) navigation = GetComponent<InventoryUINavigationCoordinator>();
            Bind(equipButton, Equip);
            Bind(offHandButton, EquipOffHand);
            Bind(unequipButton, Unequip);
            Bind(hotbarButton, AddToHotbar);
            Bind(splitButton, OpenSplit);
            Bind(deleteButton, Delete);
            Bind(sellButton, Sell);
            Refresh();
        }

        private void OnDisable()
        {
            if (inventory != null) inventory.SelectionChanged -= HandleSelectionChanged;
            if (loadout?.Equipment != null) loadout.Equipment.Changed -= Refresh;
            Unbind(equipButton, Equip);
            Unbind(offHandButton, EquipOffHand);
            Unbind(unequipButton, Unequip);
            Unbind(hotbarButton, AddToHotbar);
            Unbind(splitButton, OpenSplit);
            Unbind(deleteButton, Delete);
            Unbind(sellButton, Sell);
        }

        public void Equip()
        {
            CompleteActionSelection();
            loadout.TryEquipSelectedItem();
            Refresh();
        }

        public void EquipOffHand()
        {
            CompleteActionSelection();
            loadout.TryEquipSelectedToOffHand();
            Refresh();
        }

        public void Unequip()
        {
            CompleteActionSelection();
            loadout.TryUnequipSelectedItem();
            Refresh();
        }

        public void AddToHotbar()
        {
            CompleteActionSelection();
            loadout.TryAssignSelectedToHotbar();
            Refresh();
        }

        public void OpenSplit()
        {
            CompleteActionSelection();
            InventorySlotState slot = inventory.SelectedSlot;
            if (slot != null && slot.Quantity > 1)
            {
                features?.OpenFeature(2);
            }
        }

        public void Delete()
        {
            CompleteActionSelection();
            inventory.DeleteSelectedItem();
            Refresh();
        }

        public void Sell()
        {
            CompleteActionSelection();
            features?.OpenFeature(12);
        }

        private void CompleteActionSelection()
        {
            if (window == null) window = GetComponent<InventoryWindowController>();
            window?.ExitItemActions();
        }

        private void HandleSelectionChanged(int _)
        {
            Refresh();
        }

        private void Refresh()
        {
            InventorySlotState slot = inventory?.SelectedSlot;
            InventoryItemDefinition item = slot != null && !slot.IsEmpty ? slot.Definition : null;
            bool equippable = item != null && item.IsEquippable;
            // Evaluate the EXACT selected copy: a second identical weapon stays equippable while the first is
            // equipped, and UNEQUIP tracks the specific copy the player selected (see EquipmentLoadout instances).
            string instanceId = slot != null ? slot.InstanceId : string.Empty;
            bool equipped = equippable && (!string.IsNullOrEmpty(instanceId)
                ? loadout.Equipment.IsInstanceEquipped(instanceId)
                : loadout.Equipment.IsEquipped(item.ItemId));

            SetInteractable(equipButton, equippable && !equipped);
            SetInteractable(offHandButton, loadout.CanEquipSelectedToOffHand());
            SetInteractable(unequipButton, equipped);
            SetInteractable(hotbarButton, item != null && item.CanUseOnHotbar);
            SetInteractable(splitButton, slot != null && slot.Quantity > 1);
            SetInteractable(deleteButton, item != null && item.Discardable);
            SetInteractable(sellButton, item != null && item.Sellable);
            navigation?.RequestRebuild();
        }

        private static void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private static void Unbind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.RemoveListener(action);
        }

        // Buttons that do not apply to the selected item are hidden outright (not just greyed) so the action row only
        // ever shows usable actions. The GameObject toggle also removes them from controller navigation.
        private static void SetInteractable(Button button, bool value)
        {
            if (button == null) return;
            button.interactable = value;
            if (button.gameObject.activeSelf != value) button.gameObject.SetActive(value);
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryV3Controller inventoryController,
            InventoryLoadoutController loadoutController,
            InventoryFeatureShowcaseController showcase,
            Button equip,
            Button unequip,
            Button hotbar,
            Button split,
            Button delete,
            Button sell,
            Button offHand = null)
        {
            inventory = inventoryController;
            loadout = loadoutController;
            features = showcase;
            equipButton = equip;
            offHandButton = offHand;
            unequipButton = unequip;
            hotbarButton = hotbar;
            splitButton = split;
            deleteButton = delete;
            sellButton = sell;
        }
#endif
    }
}
