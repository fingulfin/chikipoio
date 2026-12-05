using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class InventoryResponsiveLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform primaryWindow;
        [SerializeField] private RectTransform[] featureWindows;
        [SerializeField, Min(0f)] private float horizontalMargin = 32f;
        [SerializeField, Min(0f)] private float verticalMargin = 32f;
        [SerializeField, Min(0f)] private float primaryBottomReserve = 150f;

        private Vector2 lastCanvasSize;

        private void OnEnable()
        {
            Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            Apply();
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (!Application.isPlaying && canvasRect != null && canvasRect.rect.size != lastCanvasSize)
            {
                Apply();
            }
        }
#endif

        public void Apply()
        {
            if (canvasRect == null)
            {
                return;
            }

            Vector2 canvasSize = canvasRect.rect.size;
            if (canvasSize.x <= 0f || canvasSize.y <= 0f)
            {
                return;
            }

            lastCanvasSize = canvasSize;
            if (primaryWindow != null)
            {
                ApplyScale(primaryWindow, new Vector2(
                    Mathf.Max(1f, canvasSize.x - horizontalMargin * 2f),
                    Mathf.Max(1f, canvasSize.y - verticalMargin * 2f - primaryBottomReserve)));
            }

            if (featureWindows == null)
            {
                return;
            }

            Vector2 featureArea = new Vector2(
                Mathf.Max(1f, canvasSize.x - horizontalMargin * 2f),
                Mathf.Max(1f, canvasSize.y - verticalMargin * 2f));
            foreach (RectTransform window in featureWindows)
            {
                if (window != null)
                {
                    ApplyScale(window, featureArea);
                }
            }
        }

        private static void ApplyScale(RectTransform target, Vector2 availableSize)
        {
            Vector2 designedSize = target.rect.size;
            if (designedSize.x <= 0f || designedSize.y <= 0f)
            {
                return;
            }

            float scale = Mathf.Min(1f, availableSize.x / designedSize.x, availableSize.y / designedSize.y);
            target.localScale = new Vector3(scale, scale, 1f);
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            RectTransform canvas,
            RectTransform inventoryWindow,
            RectTransform[] windows)
        {
            canvasRect = canvas;
            primaryWindow = inventoryWindow;
            featureWindows = windows;
            Apply();
        }
#endif
    }
}
