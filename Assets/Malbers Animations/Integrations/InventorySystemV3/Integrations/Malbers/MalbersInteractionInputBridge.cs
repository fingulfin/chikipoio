using MalbersAnimations.Controls;
using MalbersAnimations.Controls.Malbers;
using MalbersAnimations.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Routes Malbers' configured Interact input to the single world interaction
    /// currently represented by the V3 prompt. When the character's input is a Unity PlayerInput (Malbers MInputLink),
    /// it listens to the Interact action itself, so it gets the real press and release: a Malbers "Down" row reports a
    /// release on the same press, which would make every hold on loot look like a tap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MalbersInteractionInputBridge : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour inputSource;
        [SerializeField] private MInteractor interactor;
        [SerializeField] private InventoryInteractionPresenter presenter;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [InventoryShowIf(nameof(inputSource))]
        [SerializeField] private string inputName = "Interact";

        private IInputSource connectedSource;
        private InputAction connectedAction;
        private bool connected;
        private bool started;

        private static int activeBridges;
        private static int dispatching;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            activeBridges = 0;
            dispatching = 0;
        }

        /// <summary>True while a bridge is connected: loot then opens on a tap's release or is taken on a hold.</summary>
        internal static bool HandlesHold => activeBridges > 0;

        /// <summary>True while a bridge is interacting, to tell it apart from the character's own Interactor.</summary>
        internal static bool Dispatching => dispatching > 0;

        /// <summary>The character action this bridge listens to, or null when it uses the input source's row.</summary>
        public InputAction Action => connectedAction;

        public MonoBehaviour InputSource => inputSource;
        public string InputName => inputName;

        private void Start()
        {
            started = true;
            Connect();
        }

        private void OnEnable()
        {
            if (started) Connect();
        }

        private void OnDisable()
        {
            Disconnect();
        }

        public bool InteractFocused()
        {
            if (uiState != null && uiState.BlocksGameplay) return false;

            InventoryWorldInteractable target = presenter != null ? presenter.Current : null;
            if (target == null) return false;

            dispatching++;
            try
            {
                MalbersWorldInteractionBridge bridge = target.GetComponent<MalbersWorldInteractionBridge>();
                if (bridge != null && interactor != null)
                {
                    return interactor.Interact((IInteractable)bridge);
                }

                target.Interact();
                return true;
            }
            finally
            {
                dispatching--;
            }
        }

        private void HandleInput(bool pressed)
        {
            // Loot bags and bodies: a tap opens them on release, a hold takes everything (the presenter times it).
            if (pressed)
            {
                if (presenter != null && (uiState == null || !uiState.BlocksGameplay) && presenter.BeginInteract()) return;
                InteractFocused();
            }
            else if (presenter != null && presenter.EndInteract())
            {
                InteractFocused();
            }
        }

        // The character's input is switched off while a screen is open, but its action still fires: check the source.
        private bool SourceLive => !(inputSource is Behaviour behaviour) || behaviour.isActiveAndEnabled;

        private void HandleActionStarted(InputAction.CallbackContext context)
        {
            if (SourceLive) HandleInput(true);
        }

        private void HandleActionCanceled(InputAction.CallbackContext context) => HandleInput(false);

        private bool rowPressed;

        /// <summary>
        /// The input source's row (for example Steve's MInputLink "Interact"). A real button press reaches the row through
        /// the same action, which this bridge already handles, so those are skipped. Anything else pressing the row
        /// (Malbers mobile touch buttons, or code) still interacts, as before; it acts on the press, with no hold.
        /// </summary>
        private void HandleRow(bool pressed)
        {
            if (connectedAction != null)
            {
                if (pressed && (connectedAction.phase == InputActionPhase.Started || connectedAction.phase == InputActionPhase.Performed ||
                                connectedAction.IsPressed())) return;
                if (!pressed && !rowPressed) return;
            }
            rowPressed = pressed;
            HandleInput(pressed);
        }

        private void Connect()
        {
            if (connected) return;
            connectedAction = FindAction();
            if (connectedAction != null)
            {
                connectedAction.started += HandleActionStarted;
                connectedAction.canceled += HandleActionCanceled;
            }
            // The row too: with no InputAction (the legacy Malbers Input) it's the only way in; otherwise it carries
            // touch buttons and scripted presses.
            connectedSource = inputSource as IInputSource;
            connectedSource?.ConnectInput(inputName, HandleRow);
            connected = true;
            activeBridges++;
            // The character's own buttons are listed (and saved) on the shared Controls screen.
            if (inputSource != null)
            {
                MalbersCharacterBindingProvider.EnsureRegistered();
                ControlCharacter.Use(inputSource.gameObject);
                MalbersInventoryControlLayout.Update();
            }
            // World prompts show the button that really interacts: this character's Interact binding.
            if (inputSource != null) InventoryInteractBinding.UseActionOn(inputSource.gameObject, inputName);
        }

        private void Disconnect()
        {
            if (!connected) return;
            if (connectedAction != null)
            {
                connectedAction.started -= HandleActionStarted;
                connectedAction.canceled -= HandleActionCanceled;
            }
            connectedSource?.DisconnectInput(inputName, HandleRow);
            rowPressed = false;
            connectedAction = null;
            connectedSource = null;
            connected = false;
            activeBridges = Mathf.Max(0, activeBridges - 1);
            if (presenter != null) presenter.CancelHold();
            if (inputSource != null)
            {
                InventoryInteractBinding.Clear(inputSource.gameObject);
                ControlCharacter.Release(inputSource.gameObject);
            }
        }

        private InputAction FindAction()
        {
            if (inputSource == null || string.IsNullOrEmpty(inputName)) return null;
            PlayerInput player = inputSource.GetComponentInParent<PlayerInput>();
            if (player == null) player = inputSource.GetComponentInChildren<PlayerInput>();
            return player != null && player.actions != null ? player.actions.FindAction(inputName, false) : null;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            MonoBehaviour source,
            MInteractor interactionController,
            InventoryInteractionPresenter interactionPresenter,
            InventoryUIStateCoordinator stateCoordinator)
        {
            inputSource = source;
            interactor = interactionController;
            presenter = interactionPresenter;
            uiState = stateCoordinator;
            inputName = "Interact";
        }
#endif
    }
}
