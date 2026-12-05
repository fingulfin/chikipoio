using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    [InventoryDescription("Icon that follows the pointer while an item is dragged")]
    [DisallowMultipleComponent]
    public sealed class InventoryDragGhost : MonoBehaviour
    {
        [SerializeField, Min(16f)] private float size = 72f;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.85f;

        private RectTransform ghost;
        private Image image;
        private RectTransform canvasRect;
        private Canvas canvas;

        public bool IsVisible => ghost != null && ghost.gameObject.activeSelf;

        public void Show(Sprite sprite, PointerEventData eventData)
        {
            EnsureGhost();
            image.sprite = sprite;
            image.enabled = sprite != null;
            Color color = Color.white;
            color.a = opacity;
            image.color = color;
            ghost.gameObject.SetActive(true);
            ghost.SetAsLastSibling();
            Move(eventData);
        }

        public void Move(PointerEventData eventData)
        {
            if (ghost == null || eventData == null) return;
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? eventData.pressEventCamera
                : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position, camera, out Vector2 local))
                ghost.anchoredPosition = local;
        }

        /// <summary>Shows the ghost pinned over a UI element (used for controller "carry": the ghost follows the
        /// selected slot instead of the mouse).</summary>
        public void ShowAt(Sprite sprite, RectTransform target)
        {
            EnsureGhost();
            image.sprite = sprite;
            image.enabled = sprite != null;
            Color color = Color.white;
            color.a = opacity;
            image.color = color;
            ghost.gameObject.SetActive(true);
            ghost.SetAsLastSibling();
            MoveTo(target);
        }

        /// <summary>Re-pins the ghost over a UI element's centre.</summary>
        public void MoveTo(RectTransform target)
        {
            if (ghost == null || target == null) return;
            EnsureGhost();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, target.position);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, camera, out Vector2 local))
                ghost.anchoredPosition = local;
        }

        public void Hide()
        {
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void EnsureGhost()
        {
            if (ghost != null) return;
            canvas = GetComponent<Canvas>();
            canvasRect = transform as RectTransform;
            var instance = new GameObject("Inventory Drag Ghost", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            ghost = instance.GetComponent<RectTransform>();
            ghost.SetParent(transform, false);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.sizeDelta = Vector2.one * size;
            image = instance.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            CanvasGroup group = instance.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            // The production UI's layers sort above the root canvas, so the ghost sorts itself: over every screen, modal
            // and toast, under tooltips (which hide while dragging anyway).
            Canvas own = instance.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingOrder = SortingOrder;
        }

        /// <summary>The ghost's sorting order: above the production UI's toast layer (40), below the tooltip layer (50).</summary>
        public const int SortingOrder = 45;

        private void OnDisable() => Hide();
    }
}
