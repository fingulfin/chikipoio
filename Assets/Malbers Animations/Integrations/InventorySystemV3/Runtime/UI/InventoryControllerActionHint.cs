using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Shows an on-screen action hint only while a gamepad is the active input device. Keyboard/mouse players do not
    /// see it (the on-screen action buttons are already obvious with a pointer). Visibility follows the most recently
    /// used device — including stick/d-pad navigation, which the inventory input router does not itself observe — so
    /// the component watches raw device events directly and stays fully self-contained.
    /// </summary>
    [InventoryDescription("Shows a hint only while a controller is in use")]
    [DisallowMultipleComponent]
    public sealed class InventoryControllerActionHint : MonoBehaviour
    {
        [Tooltip("Graphics toggled with the hint. Empty means every Graphic under this object (its label/background).")]
        [SerializeField] private Graphic[] hintGraphics;

        private bool gamepadActive;

        private void Awake()
        {
            if (hintGraphics == null || hintGraphics.Length == 0)
                hintGraphics = GetComponentsInChildren<Graphic>(true);
        }

        private void OnEnable()
        {
            InputSystem.onEvent += HandleEvent;
            Apply();
        }

        private void OnDisable()
        {
            InputSystem.onEvent -= HandleEvent;
        }

        private void HandleEvent(InputEventPtr eventPtr, InputDevice device)
        {
            // Only real input state changes matter; a truly idle controller sends no state events, so this never
            // flips to a gamepad the player is not touching.
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;
            bool isGamepad = device is Gamepad;
            if (!isGamepad && !(device is Keyboard) && !(device is Mouse)) return;
            if (isGamepad == gamepadActive) return;
            gamepadActive = isGamepad;
            Apply();
        }

        private void Apply()
        {
            if (hintGraphics == null) return;
            foreach (Graphic graphic in hintGraphics)
                if (graphic != null) graphic.enabled = gamepadActive;
        }

#if UNITY_EDITOR
        public void EditorConfigure(Graphic[] graphics)
        {
            hintGraphics = graphics;
        }
#endif
    }
}
