using MalbersAnimations.Controller;
using MalbersAnimations.Controls.Malbers;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Scene-level link between a Malbers character and the authoritative V3 inventory.
    /// It also mirrors V2's character lock while an inventory screen is open. When another UI system still blocks
    /// gameplay as the inventory closes (see <see cref="InventoryUIStateCoordinator.IsGameplayHeldElsewhere"/>), the
    /// character stays locked for that system to release.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MalbersInventoryPlayerBridge : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private MAnimal animal;

        private bool subscribed;
        private bool appliedLock;
        private bool releasePending;

        public InventoryV3Controller Inventory => inventory;
        public InventoryLoadoutController Loadout => loadout;
        public bool IsGameplayLocked => appliedLock;
        /// <summary>True while the character stays locked until the button that closed the screen is released.</summary>
        public bool IsReleasePending => releasePending;

        private void OnEnable()
        {
            if (uiState != null)
            {
                uiState.Changed += HandleScreenStateChanged;
                subscribed = true;
                ApplyGameplayLock(uiState.BlocksGameplay);
            }
        }

        private void OnDisable()
        {
            if (subscribed && uiState != null)
            {
                uiState.Changed -= HandleScreenStateChanged;
            }

            subscribed = false;
            ApplyGameplayLock(false);
            if (releasePending) { releasePending = false; animal?.Lock(false); }
        }

        private void Update()
        {
            if (!releasePending || InventoryInputRouter.AnyButtonHeld()) return;
            releasePending = false;
            if (!appliedLock) animal?.Lock(false);
        }

        private void HandleScreenStateChanged(InventoryUIScreenState previous, InventoryUIScreenState current)
        {
            ApplyGameplayLock(current != InventoryUIScreenState.NothingOpen);
        }

        private void ApplyGameplayLock(bool locked)
        {
            if (appliedLock == locked)
            {
                return;
            }

            appliedLock = locked;
            // The camera's look and wheel zoom pause too: scrolling a list mustn't zoom the (frozen) camera behind it.
            if (locked) MalbersCameraInput.Pause(this);
            else MalbersCameraInput.Resume(this);
            if (locked && releasePending) { releasePending = false; return; } // Still locked from the last screen.
            if (!locked && uiState != null && uiState.IsGameplayHeldElsewhere) return;
            // The button that closed the screen (B, for example) may also be a character action such as crouch; keep
            // the character locked until it is released so the press is not read twice.
            if (!locked && isActiveAndEnabled && InventoryInputRouter.AnyButtonHeld()) { releasePending = true; return; }
            animal?.Lock(locked);
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryV3Controller inventoryController,
            InventoryLoadoutController loadoutController,
            InventoryUIStateCoordinator stateCoordinator,
            MAnimal character)
        {
            inventory = inventoryController;
            loadout = loadoutController;
            uiState = stateCoordinator;
            animal = character;
        }
#endif
    }
}
