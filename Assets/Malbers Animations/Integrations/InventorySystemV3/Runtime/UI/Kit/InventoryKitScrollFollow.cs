using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Keeps the controller-selected control inside a kit scroll area visible: when the selection moves to a child of
    /// the content that is outside the viewport, the content scrolls just far enough to show it.
    /// </summary>
    [InventoryDescription("Keeps the controller-selected control scrolled into view")]
    [DisallowMultipleComponent]
    public sealed class InventoryKitScrollFollow : MonoBehaviour
    {
        public ScrollRect scroll;
        [InventoryShowIf(nameof(scroll))]
        [Min(0f)] public float padding = 12f;

        private readonly Vector3[] corners = new Vector3[4];
        private GameObject last;

        private void LateUpdate()
        {
            if (scroll == null || scroll.content == null || EventSystem.current == null) return;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == last) return;
            last = selected;
            // A row the mouse selected by hovering is already under the pointer; scrolling would move another row
            // under it and the click would land there.
            if (selected != null && !UnderPointer(selected.transform as RectTransform)) Reveal(selected.transform as RectTransform);
        }

        private bool UnderPointer(RectTransform target)
        {
            Mouse mouse = Mouse.current;
            if (target == null || mouse == null) return false;
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(target, mouse.position.ReadValue(), cam);
        }

        /// <summary>Scrolls so <paramref name="target"/> is inside the viewport. Does nothing for other objects.</summary>
        public void Reveal(RectTransform target)
        {
            if (scroll == null || target == null || !target.IsChildOf(scroll.content)) return;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Canvas.ForceUpdateCanvases();
            target.GetWorldCorners(corners);
            float top = viewport.InverseTransformPoint(corners[1]).y;
            float bottom = viewport.InverseTransformPoint(corners[0]).y;
            Rect view = viewport.rect;
            float delta = 0f;
            if (top > view.yMax) delta = top - view.yMax + padding;
            else if (bottom < view.yMin) delta = bottom - view.yMin - padding;
            if (Mathf.Approximately(delta, 0f)) return;
            RectTransform content = scroll.content;
            float max = Mathf.Max(0f, content.rect.height - view.height);
            float y = Mathf.Clamp(content.anchoredPosition.y - delta, 0f, max);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
        }
    }
}
