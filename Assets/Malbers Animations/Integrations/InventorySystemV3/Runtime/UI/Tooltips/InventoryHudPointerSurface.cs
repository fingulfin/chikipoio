using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Lets the mouse rest on a part of the HUD (the player's status effects) so its tooltips can show, but only while the
    /// cursor is free, the input is mouse and keyboard, and the HUD is visible. The rest of the time it takes no clicks, so
    /// gameplay is never blocked. Keeps the HUD's fade, which it otherwise ignores to receive the mouse.
    /// </summary>
    [InventoryDescription("Lets the mouse reach this HUD part only while the cursor is free")]
    [DisallowMultipleComponent]
    public sealed class InventoryHudPointerSurface : MonoBehaviour
    {
        private Canvas canvas;
        private GraphicRaycaster raycaster;
        private CanvasGroup group;
        private CanvasGroup parentGroup;
        private InventoryInputRouter input;

        /// <summary>True while the mouse can reach this part of the HUD.</summary>
        public bool Receiving => raycaster != null && raycaster.enabled;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            raycaster = GetComponent<GraphicRaycaster>();
            if (raycaster == null) raycaster = gameObject.AddComponent<GraphicRaycaster>();
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            // The HUD's fading group blocks the mouse for everything under it; this part opts out and copies the fade.
            group.ignoreParentGroups = true;
            group.interactable = false;
            parentGroup = transform.parent != null ? transform.parent.GetComponentInParent<CanvasGroup>() : null;
            input = GetComponentInParent<InventoryInputRouter>();
            if (input == null && InventoryV3Controller.Player != null) input = InventoryV3Controller.Player.GetComponent<InventoryInputRouter>();
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            float alpha = parentGroup != null ? parentGroup.alpha : 1f;
            group.alpha = alpha;
            bool receive = alpha > 0.5f && Cursor.lockState != CursorLockMode.Locked && Cursor.visible &&
                           (input == null || input.DeviceMode == InventoryInputDeviceMode.KeyboardMouse);
            group.blocksRaycasts = receive;
            if (raycaster.enabled != receive) raycaster.enabled = receive;
        }
    }
}
