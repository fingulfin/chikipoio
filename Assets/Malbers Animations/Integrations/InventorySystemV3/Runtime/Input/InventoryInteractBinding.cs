using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The button that really interacts, so world prompts show it (and its controller icon) instead of a fixed "A"/"E".
    /// When a character's own input drives interaction (the Malbers input bridge), its action is used; otherwise the
    /// inventory's Interact command. Rebinding either one updates the prompts.
    /// </summary>
    public static class InventoryInteractBinding
    {
        private static InputAction gameplayAction;

        /// <summary>Raised when the character's Interact starts or stops being the one that interacts.</summary>
        public static event System.Action Changed;

        /// <summary>True while a character's own Interact action drives world interaction.</summary>
        public static bool HasCharacterAction => gameplayAction != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            gameplayAction = null;
            Changed = null;
        }

        /// <summary>Use the named action of the PlayerInput on <paramref name="source"/> (for example Steve's "Interact").</summary>
        public static void UseActionOn(GameObject source, string actionName)
        {
            PlayerInput player = source != null ? source.GetComponentInParent<PlayerInput>() : null;
            if (player == null && source != null) player = source.GetComponentInChildren<PlayerInput>();
            InputAction action = player != null && player.actions != null && !string.IsNullOrEmpty(actionName)
                ? player.actions.FindAction(actionName, false)
                : null;
            if (action == null || action == gameplayAction) return;
            gameplayAction = action;
            Changed?.Invoke();
        }

        /// <summary>Stop using a character's action (its bridge was disabled).</summary>
        public static void Clear(GameObject source)
        {
            PlayerInput player = source != null ? source.GetComponentInParent<PlayerInput>() : null;
            if (player == null && source != null) player = source.GetComponentInChildren<PlayerInput>();
            if (player == null || gameplayAction == null || player.actions == null || !ReferenceEquals(gameplayAction.actionMap?.asset, player.actions)) return;
            gameplayAction = null;
            Changed?.Invoke();
        }

        /// <summary>The control path that interacts on <paramref name="mode"/>, such as "&lt;Gamepad&gt;/buttonNorth".</summary>
        public static string PathFor(InventoryInputRouter router, InventoryInputDeviceMode mode)
        {
            bool gamepad = mode == InventoryInputDeviceMode.Gamepad;
            string path = gameplayAction != null ? ControlPromptResolver.GetBindingPath(gameplayAction, gamepad) : null;
            if (string.IsNullOrEmpty(path) && router != null) path = router.GetBindingPath(InventoryInputCommand.Interact, mode);
            return path;
        }

        /// <summary>The controller or key icon for the interact button, when the theme's prompt sets have one.</summary>
        public static bool TryGetIcon(IReadOnlyList<ControlPromptSet> sets, string path, out Sprite icon)
        {
            icon = null;
            return !string.IsNullOrEmpty(path) && ControlPromptResolver.TryResolve(sets, path, out icon, out _) && icon != null;
        }

        /// <summary>Short text for the interact button: "Y", "A", "E", "LB"… for chips without an icon.</summary>
        public static string ShortText(string path, InventoryInputDeviceMode mode)
        {
            // In the active pad's brand: Y on Xbox is △ on PlayStation and X on Switch.
            if (string.IsNullOrEmpty(path)) path = mode == InventoryInputDeviceMode.Gamepad ? "<Gamepad>/buttonSouth" : "<Keyboard>/e";
            return MalbersAnimations.Controls.ControlNames.ShortName(path);
        }
    }
}
