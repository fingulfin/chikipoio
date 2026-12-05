using MalbersAnimations.Utilities;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>Exposes a V3 world interaction through the standard Malbers IInteractable path.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InventoryWorldInteractable))]
    public sealed class MalbersWorldInteractionBridge : MInteract
    {
        [SerializeField] private InventoryWorldInteractable inventoryInteraction;
        [SerializeField] private InventoryInteractionPresenter presenter;

        public InventoryWorldInteractable InventoryInteraction => inventoryInteraction;

        public override void OnEnable()
        {
            base.OnEnable();
            OnFocused.AddListener(HandleFocused);
            OnUnfocused.AddListener(HandleUnfocused);
        }

        public override void OnDisable()
        {
            base.OnDisable();
            OnFocused.RemoveListener(HandleFocused);
            OnUnfocused.RemoveListener(HandleUnfocused);
            presenter?.ClearFocused(inventoryInteraction);
        }

        public override bool Interact(IInteractor interactor)
        {
            // Arrows, melee hits, attack triggers and explosions are Damagers, and Malbers lets a Damager "interact" with
            // whatever it hits. Chests, shops and pickups open only for the character's own Interactor.
            if (interactor is IMDamager) return false;
            if (WaitsForTapOrHold) return false;
            bool accepted = base.Interact(interactor);
            if (accepted) inventoryInteraction?.Interact();
            return accepted;
        }

        public override void Interact()
        {
            if (WaitsForTapOrHold) return;
            bool wasActive = Active;
            base.Interact();
            if (wasActive) inventoryInteraction?.Interact();
        }

        /// <summary>
        /// Loot bags and bodies open on a tap's release or are taken on a hold, which the Interact input bridge times.
        /// The character's own Interactor also fires on the press (Steve's Interact row calls it), so while a bridge
        /// handles holds, only the bridge may open them.
        /// </summary>
        private bool WaitsForTapOrHold =>
            MalbersInteractionInputBridge.HandlesHold && !MalbersInteractionInputBridge.Dispatching &&
            InventoryInteractionPresenter.SupportsHold(inventoryInteraction);

        private void HandleFocused(GameObject interactor) => presenter?.SetFocused(inventoryInteraction);
        private void HandleUnfocused(GameObject interactor) => presenter?.ClearFocused(inventoryInteraction);

        /// <summary>Sets it up at runtime, for loot bags and bodies created during play.</summary>
        public void Configure(InventoryWorldInteractable interaction, InventoryInteractionPresenter interactionPresenter)
        {
            inventoryInteraction = interaction;
            presenter = interactionPresenter;
            Auto = false;
            SingleInteraction = false;
            Delay = 0f;
            Cooldown = 0.15f;
            Description = interaction != null ? interaction.Description : "Inventory interaction";
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryWorldInteractable interaction,
            InventoryInteractionPresenter interactionPresenter)
        {
            inventoryInteraction = interaction;
            presenter = interactionPresenter;
            Auto = false;
            SingleInteraction = false;
            Delay = 0f;
            Cooldown = 0.15f;
            Description = interaction != null ? interaction.Description : "Inventory interaction";
        }
#endif
    }
}
