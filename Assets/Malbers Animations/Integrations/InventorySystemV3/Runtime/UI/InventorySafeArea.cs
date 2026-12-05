using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventorySafeArea : MonoBehaviour
    {
        [SerializeField] private RectTransform target;
        [SerializeField] private bool horizontal = true;
        [SerializeField] private bool vertical = true;

        private Rect lastSafeArea;
        private Vector2Int lastResolution;

        private void OnEnable() => Apply();

        private void Update()
        {
            Rect safe = Screen.safeArea;
            var resolution = new Vector2Int(Screen.width, Screen.height);
            if (safe != lastSafeArea || resolution != lastResolution) Apply();
        }

        public void Apply(Rect? simulatedSafeArea = null)
        {
            if (target == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = simulatedSafeArea ?? Screen.safeArea;
            lastSafeArea = safe;
            lastResolution = new Vector2Int(Screen.width, Screen.height);
            Vector2 minimum = safe.position;
            Vector2 maximum = safe.position + safe.size;
            minimum.x /= Screen.width;
            maximum.x /= Screen.width;
            minimum.y /= Screen.height;
            maximum.y /= Screen.height;
            if (!horizontal) { minimum.x = 0f; maximum.x = 1f; }
            if (!vertical) { minimum.y = 0f; maximum.y = 1f; }
            target.anchorMin = minimum;
            target.anchorMax = maximum;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }

#if UNITY_EDITOR
        public void EditorConfigure(RectTransform safeTarget)
        {
            target = safeTarget;
            horizontal = true;
            vertical = true;
        }
#endif
    }
}
