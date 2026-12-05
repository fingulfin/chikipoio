using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Lets a controller scroll a read-only panel, such as item details, with the right stick while the panel is shown.
    /// The left stick and D-pad keep moving the selection; the mouse wheel scrolls as usual. No selection is involved.
    /// </summary>
    [InventoryDescription("Scrolls a read-only panel with the right stick")]
    [DisallowMultipleComponent]
    public sealed class InventoryKitStickScroll : MonoBehaviour
    {
        public ScrollRect scroll;
        [Tooltip("Units per second at full stick deflection.")]
        [InventoryShowIf(nameof(scroll))]
        [Min(0f)] public float speed = 900f;
        [InventoryShowIf(nameof(scroll))]
        [Range(0f, 0.9f)] public float deadZone = 0.25f;

        private void Update()
        {
            if (scroll == null || scroll.content == null || !scroll.vertical) return;
            Gamepad pad = Gamepad.current;
            if (pad == null) return;
            float y = pad.rightStick.ReadValue().y;
            if (Mathf.Abs(y) < deadZone) return;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float overflow = scroll.content.rect.height - viewport.rect.height;
            if (overflow <= 0f) return;
            // Stick down reads further down the panel.
            Vector2 position = scroll.content.anchoredPosition;
            position.y = Mathf.Clamp(position.y - y * speed * Time.unscaledDeltaTime, 0f, overflow);
            scroll.content.anchoredPosition = position;
        }
    }
}
