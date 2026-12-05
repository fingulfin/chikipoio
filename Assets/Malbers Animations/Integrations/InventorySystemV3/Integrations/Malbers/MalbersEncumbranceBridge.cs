using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Makes carry weight matter for a Malbers character. While the bag weighs more than the capacity profile's carry
    /// limit, the character's top speed in a speed set is capped (walk by default) and sprinting is turned off. The
    /// original settings come back as soon as the bag is under the limit again, or when this component is disabled.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Malbers Encumbrance")]
    public sealed class MalbersEncumbranceBridge : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private MAnimal animal;
        [Tooltip("Speed set to cap while over the carry limit (for example Ground).")]
        [SerializeField] private string speedSet = "Ground";
        [Tooltip("Top speed index while over the limit: 1 is usually walk.")]
        [InventoryShowIf(nameof(speedSet))]
        [SerializeField, Min(1)] private int overweightTopIndex = 1;
        [SerializeField] private bool blockSprint = true;
        [Tooltip("Optional: tells the player when they become over-encumbered and when they recover.")]
        [SerializeField] private InventoryNotificationManager notifications;
        [SerializeField] private UnityEvent onOverweight = new UnityEvent();
        [SerializeField] private UnityEvent onRecovered = new UnityEvent();

        private InventoryContainer subscribed;
        private int savedTopIndex = -1;
        private bool savedCanSprint;

        public bool IsEncumbered { get; private set; }

        private void Reset()
        {
            animal = GetComponentInParent<MAnimal>();
            inventory = FindAnyObjectByType<InventoryV3Controller>();
        }

        private void OnEnable()
        {
            if (animal == null) animal = GetComponentInParent<MAnimal>();
            if (inventory == null) inventory = FindAnyObjectByType<InventoryV3Controller>();
            Evaluate();
        }

        private void OnDisable()
        {
            if (subscribed != null) subscribed.Changed -= Evaluate;
            subscribed = null;
            Apply(false, false);
        }

        private void Update()
        {
            // The container can be created after this component enables; subscribe once it exists.
            if (subscribed == null && inventory != null && inventory.Container != null) Evaluate();
        }

        /// <summary>Re-checks the carry weight. Called whenever the bag changes.</summary>
        public void Evaluate()
        {
            if (inventory == null) return;
            InventoryContainer container = inventory.Container;
            if (container != subscribed)
            {
                if (subscribed != null) subscribed.Changed -= Evaluate;
                subscribed = container;
                if (subscribed != null) subscribed.Changed += Evaluate;
            }

            Apply(inventory.IsOverweight, true);
        }

        private void Apply(bool encumbered, bool announce)
        {
            if (encumbered == IsEncumbered) return;
            IsEncumbered = encumbered;
            MSpeedSet set = animal != null ? animal.SpeedSet_Get(speedSet) : null;
            if (encumbered)
            {
                if (set != null)
                {
                    savedTopIndex = set.TopIndex;
                    animal.Speed_SetTopIndex(speedSet, Mathf.Min(overweightTopIndex, savedTopIndex));
                }

                if (animal != null && blockSprint)
                {
                    savedCanSprint = animal.CanSprint;
                    animal.Sprint = false;
                    animal.CanSprint = false;
                }

                if (announce && notifications != null)
                    notifications.Notify(new InventoryNotificationRequest(InventoryNotificationKind.Warning,
                        InventoryLocalization.Get("inventory-v3.weight.encumbered.title", "Over-encumbered"),
                        InventoryLocalization.Format("inventory-v3.weight.encumbered.body",
                            "You are carrying {0:0.#} of {1:0.#} kg. Drop or store something to run again.", inventory.CarryWeight, inventory.MaxCarryWeight))
                        { Category = InventoryNotificationCategory.Weight });
                onOverweight.Invoke();
            }
            else
            {
                if (set != null && savedTopIndex > 0) animal.Speed_SetTopIndex(speedSet, savedTopIndex);
                if (animal != null && blockSprint) animal.CanSprint = savedCanSprint;
                savedTopIndex = -1;
                if (announce && notifications != null)
                    notifications.Notify(new InventoryNotificationRequest(InventoryNotificationKind.Success,
                        InventoryLocalization.Get("inventory-v3.weight.recovered.title", "No longer over-encumbered"),
                        InventoryLocalization.Get("inventory-v3.weight.recovered.body", "You can run again."))
                        { Category = InventoryNotificationCategory.Weight });
                onRecovered.Invoke();
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller inventoryController, MAnimal character, InventoryNotificationManager notificationManager)
        {
            inventory = inventoryController;
            animal = character;
            notifications = notificationManager;
        }
#endif
    }
}
