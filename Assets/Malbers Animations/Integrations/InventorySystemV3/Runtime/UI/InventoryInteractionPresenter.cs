using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryInteractionPresenter : MonoBehaviour
    {
        [SerializeField] private Camera interactionCamera;
        [SerializeField] private Transform player;
        [SerializeField, Min(0.5f)] private float range = 5f;
        [SerializeField] private LayerMask layers = ~0;
        [SerializeField] private GameObject promptRoot;
        [InventoryShowIf(nameof(card), InventoryShowWhen.NotSet)]
        [SerializeField] private Text title;
        [InventoryShowIf(nameof(card), InventoryShowWhen.NotSet)]
        [SerializeField] private Text description;
        [SerializeField] private bool handleDirectInput = true;
        [InventoryShowIf(nameof(handleDirectInput))]
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [Tooltip("Production UI prompt card. When set, it shows peripherals instead of the title and description above.")]
        [SerializeField] private InventoryWorldPromptCard card;
        private float nextCardRefresh;

        public void ConfigureCard(InventoryWorldPromptCard promptCard, InventoryUIStateCoordinator coordinator)
        {
            card = promptCard;
            promptRoot = promptCard != null ? promptCard.gameObject : promptRoot;
            uiState = coordinator;
        }

        private InventoryWorldInteractable current;
        private InventoryWorldInteractable externallyFocused;

        public InventoryWorldInteractable Current => current;
        /// <summary>The player character this prompt measures range from.</summary>
        public Transform PlayerTransform => player;

        private void Awake()
        {
            if (interactionCamera == null) interactionCamera = Camera.main;
            if (promptRoot != null) promptRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (input == null) input = FindAnyObjectByType<InventoryInputRouter>();
            if (input != null)
            {
                input.CommandPerformed += HandleCommand;
                input.CommandStarted += HandleCommandStarted;
                input.CommandReleased += HandleCommandReleased;
            }
        }

        private void OnDisable()
        {
            if (input != null)
            {
                input.CommandPerformed -= HandleCommand;
                input.CommandStarted -= HandleCommandStarted;
                input.CommandReleased -= HandleCommandReleased;
            }
            CancelHold();
        }

        private void Update()
        {
            if (externallyFocused == null) ResolveTarget();
            else ApplyCurrent(Nearer(externallyFocused, ResolveNearestPickup()));
            TickHold();
        }

        private void HandleCommand(InventoryInputCommand command)
        {
            if (!handleDirectInput || command != InventoryInputCommand.Interact ||
                (uiState != null && uiState.BlocksGameplay)) return;
            // Loot waits for the release (a tap opens it) or the hold (takes all).
            if (SupportsHold(current)) return;
            current?.Interact();
        }

        private void HandleCommandStarted(InventoryInputCommand command)
        {
            if (handleDirectInput && command == InventoryInputCommand.Interact) BeginInteract();
        }

        private void HandleCommandReleased(InventoryInputCommand command)
        {
            if (handleDirectInput && command == InventoryInputCommand.Interact && EndInteract()) current?.Interact();
        }

        // ─── Hold to take all (loot bags and bodies) ────────────────────────────────────────────────────────────

        private readonly InventoryHoldProgress hold = new InventoryHoldProgress(0.5f);
        private InventoryWorldInteractable holdTarget;
        private bool holdCompleted;

        /// <summary>True when interact on <paramref name="target"/> is tap to open, hold to take all.</summary>
        public static bool SupportsHold(InventoryWorldInteractable target) =>
            target != null && target.Kind == InventoryInteractionKind.Loot && target.LootBag != null &&
            InventoryLootSettings.Active.HoldToTakeAll > 0f;

        /// <summary>How far the current hold has got, 0 to 1.</summary>
        public float HoldProgress => hold.IsHolding ? hold.Progress : 0f;
        public bool IsHolding => hold.IsHolding;

        /// <summary>
        /// Interact was pressed. On a bag or body this starts the hold and returns true: the caller waits for
        /// <see cref="EndInteract"/>. On anything else it returns false and the caller interacts at once.
        /// </summary>
        public bool BeginInteract()
        {
            if ((uiState != null && uiState.BlocksGameplay) || !SupportsHold(current)) return false;
            holdTarget = current;
            holdCompleted = false;
            hold.Duration = InventoryLootSettings.Active.HoldToTakeAll;
            hold.Begin(Time.unscaledTime);
            card?.SetHoldProgress(0f);
            return true;
        }

        /// <summary>Interact was released. Returns true when it was a tap on a bag or body (the caller then opens it).</summary>
        public bool EndInteract()
        {
            if (holdTarget == null) return false;
            bool tap = !holdCompleted && hold.IsHolding && holdTarget == current;
            CancelHold();
            return tap;
        }

        /// <summary>Stops a hold without doing anything.</summary>
        public void CancelHold()
        {
            hold.Cancel();
            holdTarget = null;
            holdCompleted = false;
            if (card != null) card.SetHoldProgress(0f);
        }

        private void TickHold()
        {
            if (holdTarget == null || holdCompleted) return;
            if (holdTarget != current || (uiState != null && uiState.BlocksGameplay)) { CancelHold(); return; }
            bool done = hold.Tick(Time.unscaledTime);
            card?.SetHoldProgress(done ? 1f : hold.Progress);
            if (!done) return;
            holdCompleted = true;
            InventoryLootBag bag = holdTarget.LootBag;
            if (bag != null) bag.TakeAll();
            // The notification says what was taken; the ring starts empty for the next hold.
            if (card != null)
            {
                card.SetHoldProgress(0f);
                if (current != null) card.Show(current);
            }
        }

        public void SetFocused(InventoryWorldInteractable interactable)
        {
            externallyFocused = interactable;
            ApplyCurrent(interactable);
        }

        public void ClearFocused(InventoryWorldInteractable interactable)
        {
            if (externallyFocused != interactable) return;
            externallyFocused = null;
            ApplyCurrent(null);
        }

        private void ResolveTarget()
        {
            InventoryWorldInteractable next = null;
            // An interactable aimed at with the camera takes priority — the "open" peripherals
            // (chest, vendor, cooking, loot) still use the crosshair prompt.
            if (interactionCamera != null && Physics.Raycast(
                    interactionCamera.transform.position,
                    interactionCamera.transform.forward,
                    out RaycastHit hit,
                    range,
                    layers,
                    QueryTriggerInteraction.Collide))
            {
                InventoryWorldInteractable aimed = hit.collider.GetComponentInParent<InventoryWorldInteractable>();
                if (aimed != null && !IsCollectKind(aimed.Kind)) next = aimed;
            }

            // Otherwise the nearest world item pickup within range becomes the active collect target,
            // so item pickups work by proximity rather than requiring the player to aim at them. When both are
            // there, whichever is nearer the player wins, so loot at your feet can be picked up beside a bag or chest.
            ApplyCurrent(Nearer(next, ResolveNearestPickup()));
        }

        private InventoryWorldInteractable ResolveNearestPickup()
        {
            Vector3 origin = player != null ? player.position
                : interactionCamera != null ? interactionCamera.transform.position : transform.position;
            InventoryWorldItem best = null;
            float bestSqr = range * range;
            System.Collections.Generic.IReadOnlyList<InventoryWorldItem> items = InventoryWorldItemRegistry.Items;
            for (int i = 0; i < items.Count; i++)
            {
                InventoryWorldItem item = items[i];
                if (item == null || item.Item == null) continue;
                float distanceSqr = (item.transform.position - origin).sqrMagnitude;
                if (distanceSqr <= bestSqr)
                {
                    bestSqr = distanceSqr;
                    best = item;
                }
            }

            return best != null ? best.GetComponent<InventoryWorldInteractable>() : null;
        }

        /// <summary>The peripheral, unless a ground pickup is nearer the player than it.</summary>
        private InventoryWorldInteractable Nearer(InventoryWorldInteractable peripheral, InventoryWorldInteractable pickup)
        {
            if (pickup == null) return peripheral;
            if (peripheral == null) return pickup;
            Vector3 origin = player != null ? player.position
                : interactionCamera != null ? interactionCamera.transform.position : transform.position;
            Collider area = peripheral.GetComponentInChildren<Collider>();
            Vector3 peripheralPoint = area != null && area.enabled ? area.ClosestPoint(origin) : peripheral.transform.position;
            float peripheralDistance = Vector3.Distance(Flat(peripheralPoint), Flat(origin));
            float pickupDistance = Vector3.Distance(Flat(pickup.transform.position), Flat(origin));
            return pickupDistance < peripheralDistance ? pickup : peripheral;
        }

        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

        private static bool IsCollectKind(InventoryInteractionKind kind) =>
            kind == InventoryInteractionKind.Item || kind == InventoryInteractionKind.Currency;

        private void ApplyCurrent(InventoryWorldInteractable next)
        {
            bool targetChanged = next != current;
            current = next;
            // Item/currency pickups are presented by the world pickup labels, so the crosshair prompt is
            // reserved for "open" peripherals. Current is still set for either so input can act on it.
            bool isCollect = current != null && IsCollectKind(current.Kind);
            bool canShowPrompt = current != null && !isCollect && (uiState == null || !uiState.BlocksGameplay);
            if (promptRoot != null && promptRoot.activeSelf != canShowPrompt)
                promptRoot.SetActive(canShowPrompt);
            // A card shown here would re-activate the prompt while a screen owns the UI.
            if (current == null || isCollect || !canShowPrompt) return;
            if (card != null)
            {
                // Station queues and chest keys change while the prompt shows; refresh a few times a second.
                if (targetChanged || Time.unscaledTime >= nextCardRefresh)
                {
                    nextCardRefresh = Time.unscaledTime + 0.25f;
                    card.Show(current);
                }
                return;
            }
            if (!targetChanged) return;
            if (title != null) title.text = $"[E] {current.Title}";
            if (description != null) description.text = current.Description;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            Camera camera, GameObject root, Text promptTitle, Text promptDescription, bool acceptsDirectInput,
            InventoryUIStateCoordinator stateCoordinator = null)
        {
            interactionCamera = camera;
            promptRoot = root;
            title = promptTitle;
            description = promptDescription;
            handleDirectInput = acceptsDirectInput;
            uiState = stateCoordinator;
        }
#endif
    }
}
