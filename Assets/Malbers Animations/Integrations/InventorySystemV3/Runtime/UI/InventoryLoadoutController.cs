using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class InventoryLoadoutController : MonoBehaviour
    {
        [Header("Inventory")]
        [SerializeField] private InventoryV3Controller inventoryController;

        [Header("Hotbar")]
        [SerializeField] private HotbarSlotView[] hotbarViews;
        [InventoryShowIf(nameof(capacityProfile), InventoryShowWhen.NotSet)]
        [SerializeField, Min(1)] private int hotbarCapacity = 8;
        [SerializeField] private InventoryCapacityProfile capacityProfile;
        [SerializeField] private InventoryEquipmentProfile equipmentProfile;
        [SerializeField] private Button previousHotbarPageButton;
        [SerializeField] private Button nextHotbarPageButton;
        [SerializeField] private Text hotbarPageLabel;
        [SerializeField] private List<InventoryItemDefinition> initialHotbarItems =
            new List<InventoryItemDefinition>();

        [Header("Item Actions")]
        [SerializeField] private Button equipButton;
        [SerializeField] private Button unequipButton;
        [SerializeField] private Button addToHotbarButton;
        [Tooltip("Optional. Equips the selected main-hand weapon into the off hand for dual wielding. Leave empty to hide off-hand equipping.")]
        [SerializeField] private Button offHandEquipButton;
        [SerializeField] private Text equipmentStatusText;

        [Header("Persistence")]
        [SerializeField] private bool loadExistingSaveOnStart = true;
        [SerializeField] private bool autoSave = true;
        [SerializeField] private string saveFileName = "inventory-v3-loadout.json";

        [Header("Events")]
        [SerializeField] private InventoryItemEvent onItemEquipped = new InventoryItemEvent();
        [SerializeField] private InventoryItemEvent onItemUnequipped = new InventoryItemEvent();
        [Tooltip("Raised after the main-hand and off-hand items swap (hook a swap animation or sound here).")]
        [SerializeField] private UnityEngine.Events.UnityEvent onHandsSwapped = new UnityEngine.Events.UnityEvent();
        [SerializeField] private InventoryItemEvent onHotbarActivated = new InventoryItemEvent();

        private EquipmentLoadout equipment;
        private HotbarBindings hotbar;
        private InventoryLoadoutSaveService saveService;
        private bool suppressAutoSave;
        private bool started;
        private int hotbarDragSource = -1;
        private int hotbarCarrySource = -1;
        private InventoryActionRunner actionRunner;
        private InventoryUIStateCoordinator uiState;
        private InventoryInputRouter inputRouter;
        private InventoryPageModel hotbarPage;
        private InventoryAmmoSelection ammo;

        public EquipmentLoadout Equipment => equipment;

        /// <summary>Which ammo each kind of ranged weapon fires (Nock, Next ammo, and switching when it runs out).</summary>
        public InventoryAmmoSelection Ammo
        {
            get
            {
                if (ammo == null && inventoryController?.Container != null)
                {
                    ammo = new InventoryAmmoSelection(inventoryController.Container);
                    ammo.ActiveChanged += HandleAmmoChanged;
                }
                return ammo;
            }
        }

        /// <summary>The equipped weapon that fires ammo (main hand first), or null.</summary>
        public InventoryItemDefinition EquippedRangedWeapon
        {
            get
            {
                // Slot IDs from the profile, not the legacy enum (which builds a string): the HUD asks every frame.
                if (equipment == null || equipmentProfile == null || equipmentProfile.Slots == null) return null;
                InventoryItemDefinition found = null;
                for (int i = 0; i < equipmentProfile.Slots.Count; i++)
                {
                    InventoryEquipmentSlotDefinition slot = equipmentProfile.Slots[i];
                    InventoryItemDefinition item = slot != null ? equipment.GetEquipped(slot.SlotId) : null;
                    if (item == null || !item.IsRangedWeapon) continue;
                    if (slot.LegacySlot == InventoryEquipmentSlot.MainHand) return item;
                    found ??= item;
                }
                return found;
            }
        }
        /// <summary>Raised when an item is equipped.</summary>
        public InventoryItemEvent OnItemEquipped => onItemEquipped;
        /// <summary>Raised when an item is unequipped, including when an equipped item leaves the bag.</summary>
        public InventoryItemEvent OnItemUnequipped => onItemUnequipped;
        public HotbarBindings Hotbar => hotbar;
        public InventoryEquipmentProfile EquipmentProfile => equipmentProfile;

        /// <summary>Optional per-item cooldowns drawn on the hotbar. V3 has no cooldown rules of its own.</summary>
        public IInventoryItemCooldownSource CooldownSource { get; set; }

        private InventoryFeatureShowcaseController interactionSource;

        private void LateUpdate()
        {
            if (hotbarViews == null || hotbar == null || hotbarPage == null) return;
            if (interactionSource == null) interactionSource = GetComponent<InventoryFeatureShowcaseController>();
            bool locked = interactionSource != null && interactionSource.InteractionLock != null && interactionSource.InteractionLock.IsLocked;
            InventoryStatusReceiver status = InventoryStatusReceiver.ForLoadout(this);
            bool silenced = status != null && status.Totals.ItemUseBlocked;
            for (int i = 0; i < hotbarViews.Length; i++)
            {
                HotbarSlotView view = hotbarViews[i];
                if (view == null || !view.gameObject.activeSelf) continue;
                int index = hotbarPage.GetSourceIndex(i);
                InventoryItemDefinition item = index >= 0 ? hotbar.GetAssignment(index) : null;
                float cooldown = item != null && CooldownSource != null ? CooldownSource.GetCooldown(item.ItemId) : 0f;
                float seconds = item != null && CooldownSource != null ? CooldownSource.GetRemainingSeconds(item.ItemId) : 0f;
                view.SetState(cooldown, seconds, item != null && (locked || silenced && item.Usable));
            }
        }
        public string SavePath => saveService?.SavePath;

        /// <summary>True while a hotbar entry is being carried/rearranged with the controller (so B cancels the
        /// carry rather than closing the screen).</summary>
        public bool IsCarrying => hotbarCarrySource >= 0;

        private void Awake()
        {
            if (!ValidateConfiguration())
            {
                enabled = false;
                return;
            }

            equipment = new EquipmentLoadout(equipmentProfile);
            actionRunner = GetComponent<InventoryActionRunner>();
            uiState = GetComponent<InventoryUIStateCoordinator>();
            inputRouter = GetComponent<InventoryInputRouter>();
            int configuredCapacity = capacityProfile != null ? capacityProfile.HotbarCapacity : Mathf.Max(1, hotbarCapacity);
            hotbar = new HotbarBindings(configuredCapacity);
            hotbarPage = new InventoryPageModel(hotbarViews.Length);
            hotbarPage.SetItemCount(configuredCapacity);
            saveService = new InventoryLoadoutSaveService(
                Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", saveFileName));

            for (int i = 0; i < hotbarViews.Length; i++)
            {
                hotbarViews[i].Initialize(this, hotbarPage.GetSourceIndex(i));
            }
        }

        private void OnEnable()
        {
            if (equipment == null || hotbar == null || inventoryController?.Container == null)
            {
                return;
            }

            if (inputRouter != null)
            {
                inputRouter.CommandPerformed += HandleGameplayCommand;
                inputRouter.BindingsChanged += HandleBindingsChanged;
            }

            // Reinstall the presentation resolvers every time the component is enabled. They are cleared in
            // OnDisable, so installing them only in Awake would leave equipped indicators unavailable after re-enable.
            inventoryController.SetEquippedResolver(itemId => equipment.IsEquipped(itemId));
            inventoryController.SetEquippedCountResolver(itemId => equipment.CountEquipped(itemId));
            inventoryController.SetEquippedInstanceResolver(instanceId => equipment.IsInstanceEquipped(instanceId));

            equipment.Changed += HandleLoadoutChanged;
            hotbar.Changed += HandleLoadoutChanged;
            inventoryController.Container.Changed += HandleInventoryChanged;
            inventoryController.SelectionChanged += HandleSelectionChanged;
            if (equipButton != null) equipButton.onClick.AddListener(EquipSelectedItem);
            if (unequipButton != null) unequipButton.onClick.AddListener(UnequipSelectedItem);
            if (addToHotbarButton != null) addToHotbarButton.onClick.AddListener(AssignSelectedToHotbar);
            if (offHandEquipButton != null) offHandEquipButton.onClick.AddListener(EquipSelectedToOffHand);
            if (previousHotbarPageButton != null) previousHotbarPageButton.onClick.AddListener(PreviousHotbarPage);
            if (nextHotbarPageButton != null) nextHotbarPageButton.onClick.AddListener(NextHotbarPage);
        }

        private void Start()
        {
            bool coordinated = GetComponent<InventoryPersistenceCoordinator>() != null;
            suppressAutoSave = true;
            bool loaded = !coordinated && loadExistingSaveOnStart && LoadNow(logFailure: false);
            if (!loaded)
            {
                SeedLoadout();
            }

            equipment.PruneUnavailable(EquipmentReferenceStillOwned);
            hotbar.ClearUnavailable(OwnsItem, OwnsInstance);
            suppressAutoSave = false;
            started = true;
            RefreshAll();

            if (!coordinated && !loaded && autoSave)
            {
                SaveNow();
            }
        }

        private void OnDisable()
        {
            if (inputRouter != null)
            {
                inputRouter.CommandPerformed -= HandleGameplayCommand;
                inputRouter.BindingsChanged -= HandleBindingsChanged;
            }
            if (equipment != null) equipment.Changed -= HandleLoadoutChanged;
            if (hotbar != null) hotbar.Changed -= HandleLoadoutChanged;
            if (inventoryController?.Container != null)
            {
                inventoryController.Container.Changed -= HandleInventoryChanged;
                inventoryController.SelectionChanged -= HandleSelectionChanged;
            }

            if (equipButton != null) equipButton.onClick.RemoveListener(EquipSelectedItem);
            if (unequipButton != null) unequipButton.onClick.RemoveListener(UnequipSelectedItem);
            if (addToHotbarButton != null) addToHotbarButton.onClick.RemoveListener(AssignSelectedToHotbar);
            if (offHandEquipButton != null) offHandEquipButton.onClick.RemoveListener(EquipSelectedToOffHand);
            if (previousHotbarPageButton != null) previousHotbarPageButton.onClick.RemoveListener(PreviousHotbarPage);
            if (nextHotbarPageButton != null) nextHotbarPageButton.onClick.RemoveListener(NextHotbarPage);
            inventoryController?.SetEquippedResolver(null);
            inventoryController?.SetEquippedCountResolver(null);
            inventoryController?.SetEquippedInstanceResolver(null);
        }

        private void OnDestroy()
        {
            if (ammo == null) return;
            ammo.ActiveChanged -= HandleAmmoChanged;
            ammo.Dispose();
            ammo = null;
        }

        /// <summary>The router whose Hotbar keys the slots show.</summary>
        public InventoryInputRouter InputRouter => inputRouter;

        // A rebound hotbar key shows on its slot at once.
        private void HandleBindingsChanged()
        {
            if (started) RefreshAll();
        }

        /// <summary>Flashes a hotbar slot in the loss colour (with a short shake unless motion is reduced): the press was refused.</summary>
        public void FlashHotbarSlot(int sourceIndex)
        {
            if (hotbarViews == null || hotbarPage == null) return;
            bool reduced = InventoryNotificationManager.Instance != null && InventoryNotificationManager.Instance.ReducedMotion;
            for (int i = 0; i < hotbarViews.Length; i++)
                if (hotbarViews[i] != null && hotbarPage.GetSourceIndex(i) == sourceIndex && hotbarViews[i].KitVisual != null)
                    hotbarViews[i].KitVisual.FlashRefused(reduced);
        }

        public void ActivateHotbarSlot(int index)
        {
            if (uiState != null && uiState.BlocksGameplay)
            {
                return;
            }
            InventoryLoadoutOperationResult result = hotbar.Activate(index);
            if (!result.Succeeded)
            {
                return;
            }

            InventoryItemDefinition item = result.Item;
            if (item == null)
            {
                RefreshAll();
                return;
            }

            onHotbarActivated.Invoke(item);
            if (item.Usable && OwnsItem(item.ItemId))
            {
                InventoryItemUseResult use = inventoryController.UseItem(item.ItemId, InventoryUseSource.Hotbar);
                // A refusal flashes the slot, so the press visibly did something; the notification says why.
                if (use.Status == InventoryItemUseStatus.Refused) FlashHotbarSlot(index);
            }
            else if (item.IsEquippable && OwnsItem(item.ItemId))
            {
                // V2 contract: weapon/armour hotbar activation toggles the bound item. V3 additionally resolves the
                // exact physical copy so dual-wielded copies never toggle one another or leave stale indicators.
                string instanceId = hotbar.GetAssignmentInstanceId(index);
                if (!string.IsNullOrEmpty(instanceId)) inventoryController.TrySelectInstance(instanceId);
                else inventoryController.TrySelectItem(item.ItemId);
                ToggleHotbarEquipment(item, instanceId);
            }
            else
            {
                inventoryController.TrySelectItem(item.ItemId);
            }

            RefreshAll();
        }

        public void SubmitHotbarSlot(int index)
        {
            if (uiState == null || !uiState.BlocksGameplay)
            {
                ActivateHotbarSlot(index);
                return;
            }

            InventoryItemDefinition carriedInventoryItem = inventoryController.CarriedItem;
            if (carriedInventoryItem != null)
            {
                hotbar.Assign(index, carriedInventoryItem);
                hotbar.Activate(index);
                inventoryController.CancelGamepadCarry();
                return;
            }

            if (hotbarCarrySource < 0)
            {
                if (hotbar.GetAssignment(index) != null) hotbarCarrySource = index;
                return;
            }

            hotbar.MoveOrSwap(hotbarCarrySource, index);
            hotbarCarrySource = -1;
        }

        public void CancelGamepadCarry()
        {
            hotbarCarrySource = -1;
            inventoryController.CancelGamepadCarry();
        }

        public bool TryEquipSelectedItem()
        {
            return Equip(inventoryController.SelectedItem);
        }

        /// <summary>Equips the selected main-hand weapon into the off hand (dual wielding).</summary>
        public bool TryEquipSelectedToOffHand()
        {
            return EquipToOffHand(inventoryController.SelectedItem);
        }

        /// <summary>True when the currently selected item can be equipped to the off hand right now.</summary>
        public bool CanEquipSelectedToOffHand()
        {
            return CanEquipOffHand(inventoryController != null ? inventoryController.SelectedItem : null);
        }

        /// <summary>Stable id of the physical copy currently selected in the bag, or empty for stackable/none.</summary>
        private string SelectedInstanceId()
        {
            InventorySlotState slot = inventoryController != null ? inventoryController.SelectedSlot : null;
            return slot != null ? slot.InstanceId : string.Empty;
        }

        /// <summary>True when the selected item is a main-hand weapon that can be sent to the off hand.</summary>
        private bool CanEquipOffHand(InventoryItemDefinition item)
        {
            if (item == null || !item.IsEquippable || item.EquipmentSlot != InventoryEquipmentSlot.MainHand || item.TwoHanded) return false;
            if (!OwnsItem(item.ItemId)) return false;
            string offHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            if (string.IsNullOrEmpty(offHand)) return false;

            // Block only when THIS exact copy is already the off-hand item. A second, distinct copy of the same
            // weapon type is allowed into the off hand — that is what lets two identical axes be dual-wielded, and
            // lets the other axe replace one already off-hand (the earlier type-level check forbade both).
            string selectedInstance = SelectedInstanceId();
            if (!string.IsNullOrEmpty(selectedInstance))
            {
                return !string.Equals(equipment.GetEquippedInstanceId(offHand), selectedInstance, System.StringComparison.Ordinal);
            }

            InventoryItemDefinition current = equipment.GetEquipped(offHand);
            return current == null || current.ItemId != item.ItemId;
        }

        /// <summary>True when the main-hand and off-hand items can trade places; otherwise <paramref name="reason"/> says why.</summary>
        public bool CanSwapHands(out string reason)
        {
            reason = string.Empty;
            if (equipment == null) { reason = "No loadout."; return false; }
            string main = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string off = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            InventoryItemDefinition mainItem = equipment.GetEquipped(main);
            InventoryItemDefinition offItem = equipment.GetEquipped(off);
            if (mainItem == null && offItem == null)
            {
                reason = InventoryLocalization.Get("inventory-v3.loadout.swap.empty", "Both hands are empty.");
                return false;
            }
            InventoryItemDefinition cursed = IsLocked(equipment.GetEquippedInstanceId(main)) ? mainItem
                : IsLocked(equipment.GetEquippedInstanceId(off)) ? offItem : null;
            if (cursed != null)
            {
                reason = LockedMessage(cursed);
                return false;
            }
            // Only one-handed weapons may sit in either hand.
            InventoryItemDefinition blocker = mainItem != null && mainItem.TwoHanded ? mainItem : offItem != null && offItem.TwoHanded ? offItem : null;
            if (blocker != null)
            {
                reason = InventoryLocalization.Format("inventory-v3.loadout.swap.two-handed", "{0} needs both hands.", blocker.DisplayName);
                return false;
            }
            if (offItem != null && offItem.EquipmentSlot != InventoryEquipmentSlot.MainHand)
            {
                reason = InventoryLocalization.Format("inventory-v3.loadout.swap.off-hand-only", "{0} can only be held in the off hand.", offItem.DisplayName);
                return false;
            }
            if (mainItem != null && mainItem.EquipmentSlot != InventoryEquipmentSlot.MainHand)
            {
                reason = InventoryLocalization.Format("inventory-v3.loadout.swap.main-hand-only", "{0} can only be held in the main hand.", mainItem.DisplayName);
                return false;
            }
            return true;
        }

        /// <summary>Swaps the main-hand and off-hand items as one change. On failure nothing changes.</summary>
        public InventoryLoadoutOperationResult SwapHands()
        {
            if (!CanSwapHands(out string reason))
                return InventoryLoadoutOperationResult.Failure(InventoryLoadoutOperationCode.InvalidSlot, reason);
            string main = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string off = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            var before = new List<EquipmentSlotSnapshot>(equipment.Capture());
            var hands = before.Where(snapshot => (snapshot.SlotId == main || snapshot.SlotId == off) && snapshot.Definition != null).ToList();
            // Swapping is an unequip and an equip for each hand, so the items' actions run (Malbers stats and so on).
            foreach (EquipmentSlotSnapshot hand in hands) RunLoadoutPhase(InventoryItemActionPhase.Unequip, hand.Definition, hand.InstanceId);
            var after = new List<EquipmentSlotSnapshot>();
            foreach (EquipmentSlotSnapshot snapshot in before)
            {
                if (snapshot.SlotId == main) after.Add(new EquipmentSlotSnapshot(off, snapshot.Definition, snapshot.InstanceId));
                else if (snapshot.SlotId == off) after.Add(new EquipmentSlotSnapshot(main, snapshot.Definition, snapshot.InstanceId));
                else after.Add(snapshot);
            }
            if (!equipment.TryRestore(after, out string error))
            {
                equipment.TryRestore(before, out _);
                foreach (EquipmentSlotSnapshot hand in hands) RunLoadoutPhase(InventoryItemActionPhase.Equip, hand.Definition, hand.InstanceId);
                return InventoryLoadoutOperationResult.Failure(InventoryLoadoutOperationCode.InvalidSlot, error);
            }
            foreach (EquipmentSlotSnapshot hand in hands) RunLoadoutPhase(InventoryItemActionPhase.Equip, hand.Definition, hand.InstanceId);
            onHandsSwapped.Invoke();
            return new InventoryLoadoutOperationResult(InventoryLoadoutOperationCode.Success, equipment.GetEquipped(main),
                equipment.GetEquipped(off), string.Empty);
        }

        public bool TryUnequipSelectedItem()
        {
            InventoryItemDefinition selected = inventoryController.SelectedItem;
            if (selected == null || !selected.IsEquippable)
            {
                return false;
            }

            // Unequip the EXACT selected copy from wherever it is equipped, not blindly from the item's default
            // slot and not another copy of the same type. Selecting an unequipped axe Y must never unequip the
            // equipped axe X, and selecting the equipped off-hand copy must unequip the off hand (not the main hand).
            var slotIds = new List<string>();
            string selectedInstance = SelectedInstanceId();
            if (!string.IsNullOrEmpty(selectedInstance))
            {
                // Instanced item: only this physical copy can be unequipped. If it is not equipped, do nothing.
                if (equipment.TryGetSlotForInstance(selectedInstance, out string exactSlot))
                    slotIds.Add(exactSlot);
            }
            else
            {
                // Legacy/type-level binding with no instance id: fall back to every slot holding this item type.
                foreach (EquipmentSlotSnapshot snapshot in equipment.Capture())
                    if (snapshot.Definition != null && snapshot.Definition.ItemId == selected.ItemId)
                        slotIds.Add(snapshot.SlotId);
            }
            if (slotIds.Count == 0) return false;
            foreach (string slotId in slotIds)
            {
                if (!IsLocked(equipment.GetEquippedInstanceId(slotId))) continue;
                NotifyLocked(selected);
                return false;
            }

            if (actionRunner != null && !actionRunner.TryExecute(
                    InventoryItemActionPhase.Unequip, selected, inventoryController.SelectedSlot,
                    inventoryController.Container, inventoryController.SelectedIndex, out _))
            {
                return false;
            }

            bool any = false;
            foreach (string slotId in slotIds)
            {
                InventoryLoadoutOperationResult result = equipment.Unequip(slotId);
                if (result.Succeeded)
                {
                    onItemUnequipped.Invoke(result.Item);
                    any = true;
                }
            }

            return any;
        }

        public bool CanUnequipForRemoval(InventoryItemDefinition item, InventorySlotState slot,
            int slotIndex, out string reason)
        {
            reason = string.Empty;
            if (item != null && slot != null && IsLocked(slot.InstanceId))
            {
                reason = LockedMessage(item);
                return false;
            }
            if (item == null || !equipment.IsEquipped(item.ItemId) || actionRunner == null) return true;
            return actionRunner.TryCanExecute(InventoryItemActionPhase.Unequip, item, slot,
                inventoryController.Container, slotIndex, out reason);
        }

        public void UnequipForRemoval(InventoryItemDefinition item, InventorySlotState slot, int slotIndex)
        {
            if (item == null) return;

            // Resolve the slot actually holding the copy being removed — by its exact instance where possible, not
            // the item's DEFAULT slot. Dropping/deleting/breaking an off-hand axe previously cleared the main hand
            // because the selected copy may occupy a non-default equipment slot.
            string targetSlot = null;
            string instanceId = slot != null ? slot.InstanceId : string.Empty;
            if (!string.IsNullOrEmpty(instanceId) && equipment.TryGetSlotForInstance(instanceId, out string exactSlot))
            {
                targetSlot = exactSlot;
            }
            else if (equipment.IsEquipped(item.ItemId))
            {
                // Legacy/type-level fallback: first slot holding this item type.
                foreach (EquipmentSlotSnapshot snapshot in equipment.Capture())
                {
                    if (snapshot.Definition != null && snapshot.Definition.ItemId == item.ItemId)
                    {
                        targetSlot = snapshot.SlotId;
                        break;
                    }
                }
            }

            if (targetSlot == null) return;

            actionRunner?.ExecutePreflighted(InventoryItemActionPhase.Unequip, item, slot,
                inventoryController.Container, slotIndex);
            InventoryLoadoutOperationResult result = equipment.Unequip(targetSlot);
            if (result.Succeeded) onItemUnequipped.Invoke(item);
        }

        public bool TryAssignSelectedToHotbar()
        {
            InventoryItemDefinition selected = inventoryController.SelectedItem;
            if (selected == null)
            {
                return false;
            }

            int index = hotbar.FindAssignment(selected.ItemId);
            if (index < 0)
            {
                for (int i = 0; i < hotbar.Capacity; i++)
                {
                    if (hotbar.GetAssignment(i) == null)
                    {
                        index = i;
                        break;
                    }
                }
            }

            if (index < 0)
            {
                index = hotbar.ActiveIndex;
            }

            InventoryLoadoutOperationResult result = hotbar.Assign(index, selected, SelectedHotbarInstanceId(selected));
            if (result.Code == InventoryLoadoutOperationCode.NoChange)
            {
                hotbar.Activate(index);
                return true;
            }

            if (result.Succeeded)
            {
                hotbar.Activate(index);
            }

            return result.Succeeded;
        }

        public bool AssignSelectedToHotbarSlot(int index)
        {
            InventoryItemDefinition selected = inventoryController.SelectedItem;
            if (selected == null || !OwnsItem(selected.ItemId))
            {
                return false;
            }

            return hotbar.Assign(index, selected, SelectedHotbarInstanceId(selected)).Succeeded;
        }

        public bool BeginHotbarDrag(int index)
        {
            if (hotbar == null || hotbar.GetAssignment(index) == null)
            {
                hotbarDragSource = -1;
                return false;
            }

            hotbarDragSource = index;
            return true;
        }

        public void DropOnHotbarSlot(int destinationIndex)
        {
            if (hotbarDragSource >= 0)
            {
                hotbar.MoveOrSwap(hotbarDragSource, destinationIndex);
                hotbarDragSource = -1;
                return;
            }

            InventoryItemDefinition dragged = inventoryController.DraggedItem;
            if (dragged != null && dragged.CanUseOnHotbar && OwnsItem(dragged.ItemId))
            {
                hotbar.Assign(destinationIndex, dragged);
                hotbar.Activate(destinationIndex);
            }
        }

        public void EndHotbarDrag()
        {
            hotbarDragSource = -1;
            RefreshAll();
        }

        public bool ClearHotbarSlot(int index)
        {
            return hotbar.Clear(index).Succeeded;
        }

        public void PreviousHotbarPage()
        {
            if (hotbarPage != null && hotbarPage.MovePrevious()) RefreshAll();
        }

        public void NextHotbarPage()
        {
            if (hotbarPage != null && hotbarPage.MoveNext()) RefreshAll();
        }

        private void EquipSelectedItem()
        {
            TryEquipSelectedItem();
        }

        private void EquipSelectedToOffHand()
        {
            TryEquipSelectedToOffHand();
        }

        private void UnequipSelectedItem()
        {
            TryUnequipSelectedItem();
        }

        private void AssignSelectedToHotbar()
        {
            TryAssignSelectedToHotbar();
        }

        public bool SaveNow()
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null) return coordinator.Save().Succeeded;

            if (saveService == null || equipment == null || hotbar == null)
            {
                return false;
            }

            InventoryPersistenceResult result = saveService.Save(equipment, hotbar, Ammo?.Capture());
            if (!result.Succeeded)
            {
                Debug.LogError($"[Inventory V3] {result.Message}", this);
            }

            return result.Succeeded;
        }

        public bool LoadNow()
        {
            return LoadNow(logFailure: true);
        }

        public void ResetToDefaults()
        {
            suppressAutoSave = true;
            SeedLoadout();
            suppressAutoSave = false;
            RefreshAll();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && autoSave) SaveNow();
        }

        private bool Equip(InventoryItemDefinition item)
        {
            return Equip(item, SelectedInstanceId());
        }

        private bool Equip(InventoryItemDefinition item, string instanceId)
        {
            if (item == null || !OwnsItem(item.ItemId))
            {
                return false;
            }

            // A non-stackable item must equip a concrete owned copy so the exact equipped indicator can light the
            // matching bag slot. Callers that have no instance (a definition-only hotbar binding, a seeded loadout)
            // pass empty; resolve the first owned copy here rather than binding an instance-less entry that the
            // per-instance indicator can never match (which is why hotbar-equip did not light the inventory slot).
            if (string.IsNullOrEmpty(instanceId) && !item.Stackable && inventoryController?.Container != null)
            {
                int ownedSlot = inventoryController.Container.FindFirst(item.ItemId);
                InventorySlotState owned = inventoryController.Container.GetSlot(ownedSlot);
                if (owned != null && !owned.IsEmpty) instanceId = owned.InstanceId;
            }

            // Do not execute presentation/actions for an already-satisfied loadout request. Some external equip
            // actions are toggles; running one before EquipmentLoadout returns NoChange can hide the live weapon
            // while the authoritative loadout (and therefore both equipped indicators) remains unchanged.
            InventoryItemDefinition currentInTarget = equipment.GetEquipped(item.EquipmentSlotId);
            if (currentInTarget == item)
            {
                string currentInstance = equipment.GetEquippedInstanceId(item.EquipmentSlotId);
                bool sameExactInstance = !string.IsNullOrEmpty(instanceId) &&
                    string.Equals(currentInstance, instanceId, System.StringComparison.Ordinal);
                bool sameLegacyBinding = string.IsNullOrEmpty(instanceId) && string.IsNullOrEmpty(currentInstance);
                if (sameExactInstance || sameLegacyBinding) return false;
            }

            if (CurseBlocks(item, item.EquipmentSlotId, instanceId)) return false;
            ResolveOwnedItemContext(item, instanceId, out InventorySlotState sourceSlot, out int sourceIndex);

            // Everything this equip takes off, once per copy: what is in the item's own slot (as before) and, for a
            // pair, what is in the slots it covers, or the whole pair when a single piece goes over one side of it.
            string target = item.EquipmentSlotId;
            IReadOnlyList<string> displacedSlots = equipment.PreviewDisplacedSlots(item, instanceId, target);
            var displaced = new List<EquippedItemReference>(displacedSlots.Count);
            foreach (string slotId in displacedSlots) displaced.Add(equipment.GetEquippedReference(slotId));

            if (actionRunner != null)
            {
                for (int i = 0; i < displaced.Count; i++)
                {
                    DisplacedContext(displaced[i], displacedSlots[i] == target, sourceSlot, sourceIndex,
                        out InventorySlotState slot, out int index);
                    if (!actionRunner.TryCanExecute(InventoryItemActionPhase.Unequip,
                        displaced[i].Definition, slot, inventoryController.Container, index, out _)) return false;
                }
                if (!actionRunner.TryCanExecute(InventoryItemActionPhase.Equip, item,
                    sourceSlot, inventoryController.Container, sourceIndex, out _)) return false;
                for (int i = 0; i < displaced.Count; i++)
                {
                    DisplacedContext(displaced[i], displacedSlots[i] == target, sourceSlot, sourceIndex,
                        out InventorySlotState slot, out int index);
                    actionRunner.ExecutePreflighted(InventoryItemActionPhase.Unequip,
                        displaced[i].Definition, slot, inventoryController.Container, index);
                }
                actionRunner.ExecutePreflighted(InventoryItemActionPhase.Equip, item,
                    sourceSlot, inventoryController.Container, sourceIndex);
            }

            FreeOtherHandForTwoHanded(item, target);

            // Bind the exact copy so equipping axe Y never lands on axe X's slot, and re-equipping the same physical
            // copy elsewhere moves it rather than duplicating it (one instance, one slot). The instance comes from
            // the caller: the selected bag slot for the EQUIP button, or the hotbar binding for hotbar activation.
            InventoryLoadoutOperationResult result = equipment.Equip(item, instanceId, target);
            if (result.Succeeded)
            {
                for (int i = 0; i < displaced.Count; i++)
                {
                    onItemUnequipped.Invoke(displaced[i].Definition);
                    // Replacing what is in the item's own slot is what the player asked for. Anything else taken off
                    // (the other side of a pair, or a pair under a single piece) is announced.
                    if (displacedSlots[i] != target || displaced[i].Definition.IsMultiSlot && !item.IsMultiSlot)
                        NotifyTakenOff(displaced[i].Definition, item);
                }
                onItemEquipped.Invoke(item);
            }

            return result.Succeeded;
        }

        // The action context for a copy being taken off. What is in the item's own slot keeps the context it always
        // had (the incoming item's bag slot); other copies use their own bag slot.
        private void DisplacedContext(EquippedItemReference reference, bool inTargetSlot,
            InventorySlotState sourceSlot, int sourceIndex, out InventorySlotState slot, out int index)
        {
            if (inTargetSlot)
            {
                slot = sourceSlot;
                index = sourceIndex;
                return;
            }
            ResolveOwnedItemContext(reference.Definition, reference.InstanceId, out slot, out index);
        }

        private void NotifyTakenOff(InventoryItemDefinition takenOff, InventoryItemDefinition putOn)
        {
            if (takenOff == null) return;
            InventoryEquipmentProfile profile = equipment.Profile;
            string body = takenOff.IsMultiSlot && !putOn.IsMultiSlot
                ? InventoryLocalization.Format("inventory-v3.loadout.taken-off.bare", "Back in your bag. {0} now covers only {1}.",
                    putOn.DisplayName, InventoryEquipmentCoverage.SlotName(putOn.EquipmentSlotId, profile).ToLowerInvariant())
                : InventoryLocalization.Format("inventory-v3.loadout.taken-off.body", "Back in your bag. {0} covers {1}.",
                    putOn.DisplayName, InventoryEquipmentCoverage.Describe(putOn, profile).ToLowerInvariant());
            InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Information,
                InventoryLocalization.Format("inventory-v3.loadout.taken-off.title", "Took off {0}",
                    InventoryEquipmentCoverage.NameWithCoverage(takenOff, profile)),
                body);
        }

        private bool ToggleHotbarEquipment(InventoryItemDefinition item, string instanceId)
        {
            string equippedSlot = null;
            string equippedInstance = instanceId;
            if (!string.IsNullOrEmpty(instanceId))
            {
                equipment.TryGetSlotForInstance(instanceId, out equippedSlot);
            }
            else
            {
                // Legacy definition-only hotbar bindings toggle the first matching equipped reference. New unique
                // assignments always carry an instance id, but old saves and seeded demo bindings remain supported.
                foreach (EquipmentSlotSnapshot snapshot in equipment.Capture())
                {
                    if (snapshot.Definition != null && snapshot.Definition.ItemId == item.ItemId)
                    {
                        equippedSlot = snapshot.SlotId;
                        equippedInstance = snapshot.InstanceId;
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(equippedSlot))
            {
                return Equip(item, instanceId);
            }

            if (IsLocked(equipment.GetEquippedInstanceId(equippedSlot)))
            {
                NotifyLocked(item);
                return false;
            }
            ResolveOwnedItemContext(item, equippedInstance, out InventorySlotState sourceSlot, out int sourceIndex);
            if (actionRunner != null && !actionRunner.TryExecute(
                    InventoryItemActionPhase.Unequip, item, sourceSlot,
                    inventoryController.Container, sourceIndex, out _))
            {
                return false;
            }

            InventoryLoadoutOperationResult result = equipment.Unequip(equippedSlot);
            if (!result.Succeeded) return false;
            onItemUnequipped.Invoke(result.Item);
            return true;
        }

        private void ResolveOwnedItemContext(InventoryItemDefinition item, string instanceId,
            out InventorySlotState slot, out int slotIndex)
        {
            InventoryContainer container = inventoryController != null ? inventoryController.Container : null;
            slotIndex = container == null
                ? -1
                : !string.IsNullOrEmpty(instanceId)
                    ? container.FindByInstanceId(instanceId)
                    : container.FindFirst(item != null ? item.ItemId : string.Empty);
            slot = container != null ? container.GetSlot(slotIndex) : null;
        }

        private bool EquipToOffHand(InventoryItemDefinition item)
        {
            if (!CanEquipOffHand(item)) return false;
            string offHand = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            if (CurseBlocks(item, offHand, SelectedInstanceId())) return false;
            InventoryItemDefinition replaced = equipment.GetEquipped(offHand);
            if (actionRunner != null)
            {
                if (replaced != null && !actionRunner.TryCanExecute(InventoryItemActionPhase.Unequip,
                    replaced, inventoryController.SelectedSlot, inventoryController.Container,
                    inventoryController.SelectedIndex, out _)) return false;
                if (!actionRunner.TryCanExecute(InventoryItemActionPhase.Equip, item,
                    inventoryController.SelectedSlot, inventoryController.Container,
                    inventoryController.SelectedIndex, out _)) return false;
                if (replaced != null) actionRunner.ExecutePreflighted(InventoryItemActionPhase.Unequip,
                    replaced, inventoryController.SelectedSlot, inventoryController.Container,
                    inventoryController.SelectedIndex);
                actionRunner.ExecutePreflighted(InventoryItemActionPhase.Equip, item,
                    inventoryController.SelectedSlot, inventoryController.Container,
                    inventoryController.SelectedIndex);
            }

            FreeOtherHandForTwoHanded(item, offHand);
            InventoryLoadoutOperationResult result = equipment.Equip(item, SelectedInstanceId(), offHand);
            if (result.Succeeded)
            {
                if (result.ReplacedItem != null) onItemUnequipped.Invoke(result.ReplacedItem);
                onItemEquipped.Invoke(item);
            }

            return result.Succeeded;
        }

        private bool LoadNow(bool logFailure)
        {
            InventoryPersistenceCoordinator coordinator = GetComponent<InventoryPersistenceCoordinator>();
            if (coordinator != null) return coordinator.Load().Succeeded;

            suppressAutoSave = true;
            InventoryPersistenceResult result = saveService.Load(
                equipment, hotbar, inventoryController.Catalog, inventoryController.Container);
            if (result.Succeeded)
            {
                equipment.PruneUnavailable(EquipmentReferenceStillOwned);
                Ammo?.Restore(InventoryLoadoutSaveService.ReadActiveAmmo(saveService.SavePath), inventoryController.Catalog);
            }
            suppressAutoSave = false;

            if (!result.Succeeded && logFailure)
            {
                Debug.LogWarning($"[Inventory V3] {result.Message}", this);
            }

            RefreshAll();
            return result.Succeeded;
        }

        private void SeedLoadout()
        {
            equipment.TryRestore(System.Array.Empty<EquipmentSlotSnapshot>(), out _);
            var snapshots = new List<HotbarSlotSnapshot>();
            for (int i = 0; i < initialHotbarItems.Count && i < hotbar.Capacity; i++)
            {
                if (initialHotbarItems[i] != null)
                {
                    snapshots.Add(new HotbarSlotSnapshot(i, initialHotbarItems[i]));
                }
            }

            hotbar.TryRestore(snapshots, 0, out _);
        }

        private bool OwnsItem(string itemId)
        {
            return inventoryController?.Container != null && inventoryController.Container.GetTotalQuantity(itemId) > 0;
        }

        private bool OwnsInstance(string instanceId)
        {
            return inventoryController?.Container != null && inventoryController.Container.ContainsInstance(instanceId);
        }

        /// <summary>Instance id to bind for a hotbar assignment: the selected exact copy for a unique item, empty
        /// (aggregate, by item id) for a stackable one.</summary>
        private string SelectedHotbarInstanceId(InventoryItemDefinition item)
        {
            return item != null && !item.Stackable ? SelectedInstanceId() : string.Empty;
        }

        /// <summary>
        /// Whether an equipment binding is still backed by an owned item. An instanced binding must still point at
        /// that exact physical copy (so removing axe Y clears its binding even while axe X of the same type remains);
        /// a legacy binding with no instance id falls back to type-level ownership.
        /// </summary>
        private bool EquipmentReferenceStillOwned(EquippedItemReference reference)
        {
            if (reference.Definition == null) return false;
            InventoryContainer container = inventoryController != null ? inventoryController.Container : null;
            if (container == null) return false;
            return reference.HasInstance
                ? container.ContainsInstance(reference.InstanceId)
                : OwnsItem(reference.Definition.ItemId);
        }

        /// <summary>
        /// A two-handed item takes both hands: equipping one puts away the other hand's item, and equipping into a hand
        /// while the other holds a two-handed item puts that away. Either way the player is told, and the put-away item's
        /// Unequip actions run.
        /// </summary>
        private void FreeOtherHandForTwoHanded(InventoryItemDefinition item, string targetSlotId)
        {
            string main = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string off = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            if (item == null || string.IsNullOrEmpty(main) || string.IsNullOrEmpty(off) || (targetSlotId != main && targetSlotId != off)) return;
            string other = targetSlotId == main ? off : main;
            InventoryItemDefinition otherItem = equipment.GetEquipped(other);
            if (otherItem == null || (!item.TwoHanded && !otherItem.TwoHanded)) return;

            RunLoadoutPhase(InventoryItemActionPhase.Unequip, otherItem, equipment.GetEquippedInstanceId(other));
            if (!equipment.Unequip(other).Succeeded) return;
            onItemUnequipped.Invoke(otherItem);
            InventoryItemDefinition twoHanded = item.TwoHanded ? item : otherItem;
            InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Information,
                InventoryLocalization.Format("inventory-v3.loadout.two-handed.title", "{0} put away", otherItem.DisplayName),
                InventoryLocalization.Format("inventory-v3.loadout.two-handed.body", "{0} needs both hands.", twoHanded.DisplayName));
        }

        // ─── Curses and grip (status effects) ────────────────────────────────────────────────────────────────

        /// <summary>True when this equipped item can't be taken off (a curse from a status effect).</summary>
        public bool IsLocked(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId) || equipment == null || !equipment.IsInstanceEquipped(instanceId)) return false;
            InventoryStatusReceiver status = InventoryStatusReceiver.ForLoadout(this);
            return status != null && status.IsInstanceLocked(instanceId, out _);
        }

        /// <summary>Tells the player a cursed item can't be removed.</summary>
        public void NotifyLocked(InventoryItemDefinition item)
        {
            if (item == null) return;
            InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                InventoryLocalization.Get("inventory-v3.status.locked.title", "Cursed"), LockedMessage(item));
        }

        private static string LockedMessage(InventoryItemDefinition item) =>
            InventoryLocalization.Format("inventory-v3.status.locked.body", "{0} can't be removed while cursed.", item != null ? item.DisplayName : string.Empty);

        // Equipping into a slot (or freeing the other hand for a two-handed item) would take off a cursed item.
        private bool CurseBlocks(InventoryItemDefinition item, string targetSlot, string instanceId)
        {
            if (item == null || string.IsNullOrEmpty(targetSlot)) return false;
            string current = equipment.GetEquippedInstanceId(targetSlot);
            if (!string.Equals(current, instanceId, System.StringComparison.Ordinal) && IsLocked(current))
            {
                NotifyLocked(equipment.GetEquipped(targetSlot));
                return true;
            }
            // A pair also takes off what is in the slots it covers; a cursed piece there stops it going on.
            foreach (EquippedItemReference inTheWay in equipment.PreviewDisplaced(item, instanceId, targetSlot))
            {
                if (!IsLocked(inTheWay.InstanceId)) continue;
                NotifyLocked(inTheWay.Definition);
                return true;
            }
            string main = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string off = equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            if (string.IsNullOrEmpty(main) || string.IsNullOrEmpty(off) || targetSlot != main && targetSlot != off) return false;
            string other = targetSlot == main ? off : main;
            InventoryItemDefinition otherItem = equipment.GetEquipped(other);
            if (otherItem == null || !item.TwoHanded && !otherItem.TwoHanded || !IsLocked(equipment.GetEquippedInstanceId(other))) return false;
            NotifyLocked(otherItem);
            return true;
        }

        /// <summary>
        /// The player loses grip of the held weapon (main hand first, then off hand): it goes back in the bag, or falls to
        /// the ground with <paramref name="dropIntoWorld"/>. A cursed weapon can't be lost. Returns the weapon lost.
        /// </summary>
        public bool TryLoseGrip(bool dropIntoWorld, out InventoryItemDefinition weapon)
        {
            weapon = null;
            if (equipment == null || inventoryController == null) return false;
            string[] hands =
            {
                equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand),
                equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand)
            };
            foreach (string slotId in hands)
            {
                if (string.IsNullOrEmpty(slotId)) continue;
                InventoryItemDefinition item = equipment.GetEquipped(slotId);
                string instanceId = equipment.GetEquippedInstanceId(slotId);
                if (item == null || IsLocked(instanceId)) continue;
                if (dropIntoWorld && item.Droppable && !string.IsNullOrEmpty(instanceId) && inventoryController.TrySelectInstance(instanceId))
                {
                    inventoryController.DropSelectedItem();
                    if (inventoryController.Container.FindByInstanceId(instanceId) < 0) { weapon = item; return true; }
                    continue;
                }
                ResolveOwnedItemContext(item, instanceId, out InventorySlotState slot, out int index);
                if (actionRunner != null && !actionRunner.TryExecute(InventoryItemActionPhase.Unequip, item, slot,
                        inventoryController.Container, index, out _)) continue;
                InventoryLoadoutOperationResult result = equipment.Unequip(slotId);
                if (!result.Succeeded) continue;
                onItemUnequipped.Invoke(result.Item);
                weapon = item;
                return true;
            }
            return false;
        }

        /// <summary>Swap Hands and Next ammo during gameplay: only with no screen open (Swap Hands also needs the hands free).</summary>
        private void HandleGameplayCommand(InventoryInputCommand command)
        {
            if (command == InventoryInputCommand.NextAmmo)
            {
                if (uiState != null && uiState.CurrentState != InventoryUIScreenState.NothingOpen) return;
                CycleAmmo();
                return;
            }
            if (command != InventoryInputCommand.SwapHands) return;
            if (uiState != null && uiState.CurrentState != InventoryUIScreenState.NothingOpen) return;
            if (InventoryHands.Busy) return;
            InventoryLoadoutOperationResult result = SwapHands();
            if (!result.Succeeded && !string.IsNullOrEmpty(result.Message))
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                    InventoryLocalization.Get("inventory-v3.loadout.swap.title", "Can't swap hands"), result.Message);
        }

        /// <summary>
        /// Switches the equipped ranged weapon to its next ammo in the bag and says so. Returns the new ammo, or null when
        /// there's no ranged weapon or nothing else to switch to.
        /// </summary>
        public InventoryItemDefinition CycleAmmo()
        {
            InventoryItemDefinition weapon = EquippedRangedWeapon;
            if (weapon == null || Ammo == null) return null;
            InventoryAmmoType type = weapon.FiresAmmo;
            InventoryItemDefinition before = Ammo.GetActive(type);
            InventoryItemDefinition next = Ammo.Next(type);
            if (next == null)
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Warning,
                    InventoryLocalization.Format("inventory-v3.ammo.none.title", "No {0}", type.PluralName.ToLowerInvariant()),
                    InventoryLocalization.Format("inventory-v3.ammo.none.body", "Nothing in your bag fits the {0}.", weapon.DisplayName));
            else if (next != before)
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Information,
                    InventoryLocalization.Get("inventory-v3.ammo.switched.title", "Ammo"),
                    InventoryLocalization.Format("inventory-v3.ammo.switched.body", "Now firing {0} ({1})", next.DisplayName,
                        inventoryController.Container.GetTotalQuantity(next.ItemId)));
            else
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Information,
                    InventoryLocalization.Get("inventory-v3.ammo.switched.title", "Ammo"),
                    InventoryLocalization.Format("inventory-v3.ammo.only.body", "{0} are the only {1} you carry.", next.DisplayName,
                        type.PluralName.ToLowerInvariant()));
            return next;
        }

        // The chosen ammo ran out and the next of its kind took over, or the last of it went: tell the player once.
        private void HandleAmmoChanged(InventoryAmmoType type, InventoryItemDefinition now, InventoryAmmoSwitchReason reason)
        {
            if (reason != InventoryAmmoSwitchReason.RanOut || type == null) return;
            InventoryItemDefinition weapon = EquippedRangedWeapon;
            if (weapon == null || weapon.FiresAmmo != type) return;
            if (now != null)
                InventoryNotificationManager.Instance?.Notify(InventoryNotificationKind.Information,
                    InventoryLocalization.Get("inventory-v3.ammo.switched.title", "Ammo"),
                    InventoryLocalization.Format("inventory-v3.ammo.switched.body", "Now firing {0} ({1})", now.DisplayName,
                        inventoryController.Container.GetTotalQuantity(now.ItemId)));
        }

        /// <summary>Raised after the main-hand and off-hand items swap.</summary>
        public UnityEngine.Events.UnityEvent OnHandsSwapped => onHandsSwapped;

        /// <summary>Runs a phase's actions for an equipped copy, with its bag slot when it is still in the bag.</summary>
        private void RunLoadoutPhase(InventoryItemActionPhase phase, InventoryItemDefinition item, string instanceId)
        {
            if (actionRunner == null || item == null || item.GetActions(phase).Count == 0) return;
            InventoryContainer container = inventoryController.Container;
            int index = -1;
            for (int i = 0; container != null && i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot == null || slot.IsEmpty || slot.Definition != item) continue;
                if (string.IsNullOrEmpty(instanceId) || slot.InstanceId == instanceId) { index = i; break; }
            }
            actionRunner.ExecutePreflighted(phase, item, index >= 0 ? container.GetSlot(index) : null, container, index);
        }

        private void HandleInventoryChanged()
        {
            // An equipped item that left the bag some other way (sold, stored in a chest, taken by a quest, used up) is
            // unequipped properly: its Unequip actions run and On Item Unequipped fires. Loading a save replaces the
            // loadout wholesale, so nothing runs then.
            var leaving = new List<InventoryItemDefinition>();
            if (InventoryChangeReasons.Current != InventoryChangeReason.Restore && started)
                foreach (EquipmentSlotSnapshot equipped in equipment.Capture())
                {
                    if (equipped.Definition == null) continue;
                    var reference = new EquippedItemReference(equipped.Definition, equipped.InstanceId);
                    if (EquipmentReferenceStillOwned(reference)) continue;
                    RunLoadoutPhase(InventoryItemActionPhase.Unequip, equipped.Definition, equipped.InstanceId);
                    leaving.Add(equipped.Definition);
                }
            bool prunedEquipment = equipment.PruneUnavailable(EquipmentReferenceStillOwned);
            foreach (InventoryItemDefinition item in leaving) onItemUnequipped.Invoke(item);
            bool prunedHotbar = hotbar.ClearUnavailable(OwnsItem, OwnsInstance);
            RefreshAll();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && started && autoSave && !suppressAutoSave && !prunedEquipment && !prunedHotbar)
            {
                SaveNow();
            }
        }

        private void HandleLoadoutChanged()
        {
            // Watch the equipped ranged weapon's ammo so it switches, and says so, when it runs out.
            InventoryItemDefinition ranged = EquippedRangedWeapon;
            if (ranged != null) Ammo?.Track(ranged.FiresAmmo);
            RefreshAll();
            inventoryController.RefreshPresentation();
            if (GetComponent<InventoryPersistenceCoordinator>() == null && started && autoSave && !suppressAutoSave)
            {
                SaveNow();
            }
        }

        private void HandleSelectionChanged(int index)
        {
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (equipment == null || hotbar == null || inventoryController?.Container == null)
            {
                return;
            }

            for (int i = 0; i < hotbarViews.Length; i++)
            {
                int hotbarIndex = hotbarPage.GetSourceIndex(i);
                hotbarViews[i].gameObject.SetActive(hotbarIndex >= 0);
                if (hotbarIndex < 0) continue;
                hotbarViews[i].Initialize(this, hotbarIndex);
                InventoryItemDefinition item = hotbar.GetAssignment(hotbarIndex);
                int quantity = item != null ? inventoryController.Container.GetTotalQuantity(item.ItemId) : 0;
                float durability = -1f;
                if (item != null && item.UsesDurability)
                {
                    // Read the EXACT bound copy's durability, not just the first stack of that type (FindFirst),
                    // so a hotbar slot bound to a damaged sword shows that sword's wear, not another copy's.
                    string bindInstance = hotbar.GetAssignmentInstanceId(hotbarIndex);
                    int ownedSlot = !string.IsNullOrEmpty(bindInstance)
                        ? inventoryController.Container.FindByInstanceId(bindInstance)
                        : inventoryController.Container.FindFirst(item.ItemId);
                    InventorySlotState owned = inventoryController.Container.GetSlot(ownedSlot);
                    durability = owned != null && !owned.IsEmpty
                        ? owned.Durability / (float)item.MaxDurability
                        : 0f;
                }
                hotbarViews[i].Bind(
                    item, quantity, hotbarIndex == hotbar.ActiveIndex,
                    IsHotbarBindingEquipped(hotbarIndex, item), inventoryController.Theme, durability);
            }

            if (previousHotbarPageButton != null) previousHotbarPageButton.interactable = hotbarPage.CanMovePrevious;
            if (nextHotbarPageButton != null) nextHotbarPageButton.interactable = hotbarPage.CanMoveNext;
            if (hotbarPageLabel != null) hotbarPageLabel.text = $"{hotbarPage.PageIndex + 1} / {hotbarPage.PageCount}";

            InventoryItemDefinition selected = inventoryController.SelectedItem;
            bool equippable = selected != null && selected.IsEquippable;
            // Enable/disable by the EXACT selected copy: axe Y stays equippable while axe X is equipped, and UNEQUIP
            // lights up for the specific equipped copy the player selected.
            string selectedInstance = SelectedInstanceId();
            bool selectedEquipped = !string.IsNullOrEmpty(selectedInstance)
                ? equipment.IsInstanceEquipped(selectedInstance)
                : selected != null && equipment.IsEquipped(selected.ItemId);
            if (equipButton != null) equipButton.interactable = equippable && !selectedEquipped && selected != null && OwnsItem(selected.ItemId);
            if (unequipButton != null) unequipButton.interactable = equippable && selectedEquipped;
            if (addToHotbarButton != null) addToHotbarButton.interactable = selected != null;
            if (offHandEquipButton != null) offHandEquipButton.interactable = CanEquipOffHand(selected);

            if (equipmentStatusText != null)
            {
                InventoryItemDefinition mainHand = equipment.GetEquipped(InventoryEquipmentSlot.MainHand);
                equipmentStatusText.text = mainHand != null
                    ? $"MAIN HAND  |  {mainHand.DisplayName.ToUpperInvariant()}"
                    : "MAIN HAND  |  EMPTY";
            }
            GetComponent<InventoryUINavigationCoordinator>()?.RequestRebuild();
        }

        private bool IsHotbarBindingEquipped(int hotbarIndex, InventoryItemDefinition item)
        {
            if (item == null) return false;
            string instanceId = hotbar.GetAssignmentInstanceId(hotbarIndex);
            return !string.IsNullOrEmpty(instanceId)
                ? equipment.IsInstanceEquipped(instanceId)
                : equipment.IsEquipped(item.ItemId);
        }

        private bool ValidateConfiguration()
        {
            // Only the inventory and hotbar views are structurally required. The equip/unequip/add-to-hotbar
            // buttons are OPTIONAL: the production field inventory drives those actions through
            // InventoryPrimaryActionsController, and this controller's own buttons are only used by the optional
            // feature-showcase mockup. Requiring them here previously disabled the whole loadout (and, via it, the
            // equipment UI) whenever the mockup buttons were absent.
            bool valid = inventoryController != null && hotbarViews != null && hotbarViews.Length > 0;
            if (!valid)
            {
                Debug.LogError("[Inventory V3] Loadout configuration is incomplete. Run the V3 demo configurator.", this);
            }

            return valid;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryV3Controller inventory,
            HotbarSlotView[] views,
            IEnumerable<InventoryItemDefinition> hotbarItems,
            Button equip,
            Button unequip,
            Button addToHotbar,
            Text status)
        {
            inventoryController = inventory;
            hotbarViews = views;
            initialHotbarItems = new List<InventoryItemDefinition>(hotbarItems);
            equipButton = equip;
            unequipButton = unequip;
            addToHotbarButton = addToHotbar;
            equipmentStatusText = status;
        }

        public void EditorConfigureCapacity(
            InventoryCapacityProfile profile,
            Button previousPage,
            Button nextPage,
            Text pageLabel)
        {
            capacityProfile = profile;
            hotbarCapacity = profile != null ? profile.HotbarCapacity : Mathf.Max(1, hotbarViews?.Length ?? 1);
            previousHotbarPageButton = previousPage;
            nextHotbarPageButton = nextPage;
            hotbarPageLabel = pageLabel;
        }

        public void EditorConfigureEquipmentProfile(InventoryEquipmentProfile profile) => equipmentProfile = profile;
#endif
    }
}
