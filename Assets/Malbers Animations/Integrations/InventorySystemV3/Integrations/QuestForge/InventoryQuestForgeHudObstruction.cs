#if MALBERS_QUESTFORGE
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Reports QuestForge's tracked-objective HUD to Inventory V3, so V3's pinned recipes and toasts sit below it in the
    /// top-right corner instead of overlapping it. Add it next to the QuestForge screen bridge. The HUD is read through its
    /// public transform only; QuestForge is not changed.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Integrations/QuestForge HUD Obstruction")]
    public sealed class InventoryQuestForgeHudObstruction : MonoBehaviour, IInventoryHudObstruction
    {
        [Tooltip("QuestForge's tracked-objective HUD. Empty finds the first one in the scene.")]
        [SerializeField] private TrackedObjectiveHUD tracker;

        private readonly Vector3[] corners = new Vector3[4];
        private float nextLookup;

        public TrackedObjectiveHUD Tracker => tracker;

        private void OnEnable() => InventoryHudObstructions.Register(this);

        private void OnDisable() => InventoryHudObstructions.Unregister(this);

        public bool TryGetScreenRect(out Rect screenRect)
        {
            screenRect = default;
            if (tracker == null && Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                tracker = FindAnyObjectByType<TrackedObjectiveHUD>();
            }
            if (tracker == null || !tracker.isActiveAndEnabled) return false;
            var rect = tracker.transform as RectTransform;
            if (rect == null) return false;

            // Screen-space overlay corners are already in pixels; camera canvases go through their camera.
            rect.GetWorldCorners(corners);
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            screenRect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            return screenRect.height > 1f;
        }

#if UNITY_EDITOR
        public void EditorConfigure(TrackedObjectiveHUD hud) => tracker = hud;
#endif
    }
}
#endif
