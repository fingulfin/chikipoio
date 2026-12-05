using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Keeps the production UI HUD quiet while screens are open: trackers, queue, wallet chip, and world prompts fade out
    /// whenever any screen is open; the hotbar stays while the inventory window is open (it is a drag target there) and
    /// fades for every other screen. Toasts live on their own layer and are never faded.
    /// </summary>
    [InventoryDescription("Fades the HUD by UI state and keeps its top-right corner clear")]
    [DisallowMultipleComponent]
    public sealed class InventoryHudLayout : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private CanvasGroup world;
        [SerializeField] private CanvasGroup hotbar;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.15f;
        [Header("Top-right corner")]
        [Tooltip("Space kept between another system's top-right HUD (for example the QuestForge tracker) and V3's pinned recipes and toasts.")]
        [SerializeField, Min(0f)] private float obstructionGap = 16f;
        [Tooltip("A fixed push-down for V3's pinned recipes and toasts, for games with their own top-right HUD and no obstruction provider.")]
        [SerializeField, Min(0f)] private float fixedTopInset;
        [Tooltip("V3's own top margin above the pinned recipes; an obstruction deeper than this pushes them down.")]
        [SerializeField, Min(0f)] private float baseTopMargin = 32f;

        private InventoryPinnedRecipeTracker tracker;
        private InventoryNotificationPresenter toasts;
        private float nextObstructionCheck;

        /// <summary>The push-down currently applied to the pinned recipes and toasts, in canvas units.</summary>
        public float TopInset { get; private set; }
        public float FixedTopInset { get => fixedTopInset; set => fixedTopInset = Mathf.Max(0f, value); }

        private InventoryFeatureShowcaseController features;
        private InventoryWindowController windowController;

        public float WorldAlpha => world != null ? world.alpha : 1f;
        public float HotbarAlpha => hotbar != null ? hotbar.alpha : 1f;

        public void Configure(InventoryUIStateCoordinator coordinator, CanvasGroup worldGroup, CanvasGroup hotbarGroup, InventoryUITheme uiTheme)
        {
            uiState = coordinator;
            world = worldGroup;
            hotbar = hotbarGroup;
            theme = uiTheme;
        }

        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        private void Update()
        {
            InventoryUIScreenState state = uiState != null ? uiState.CurrentState : InventoryUIScreenState.NothingOpen;
            bool nothingOpen = state == InventoryUIScreenState.NothingOpen;
            // Feature windows that share the Inventory state (wallet, notifications, ...) cover the hotbar; the split modal does not.
            if (features == null && uiState != null) features = uiState.GetComponent<InventoryFeatureShowcaseController>();
            if (windowController == null && uiState != null) windowController = uiState.GetComponent<InventoryWindowController>();
            int feature = features != null ? features.ActiveFeatureIndex : -1;
            bool layered = windowController != null && windowController.LayerOpen;
            bool inventoryOpen = state == InventoryUIScreenState.Inventory && !layered &&
                                 (feature < 0 || feature == InventorySplitScreen.SplitFeatureIndex);
            Fade(world, nothingOpen ? 1f : 0f);
            Fade(hotbar, nothingOpen || inventoryOpen ? 1f : 0f);
            if (Time.unscaledTime >= nextObstructionCheck) UpdateTopInset();
        }

        /// <summary>Moves the pinned recipes and toasts below any registered top-right obstruction.</summary>
        public void UpdateTopInset()
        {
            nextObstructionCheck = Time.unscaledTime + 0.25f;
            Canvas canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? Mathf.Max(0.0001f, canvas.rootCanvas.scaleFactor) : 1f;
            float depth = InventoryHudObstructions.TopRightDepth(new Vector2(Screen.width, Screen.height)) / scale;
            float inset = Mathf.Max(fixedTopInset, depth > 0f ? depth + obstructionGap - baseTopMargin : 0f);
            TopInset = Mathf.Max(0f, inset);
            if (tracker == null) tracker = GetComponentInChildren<InventoryPinnedRecipeTracker>(true);
            if (toasts == null && uiState != null) toasts = uiState.GetComponent<InventoryNotificationPresenter>();
            if (tracker != null) tracker.TopInset = TopInset;
            if (toasts != null) toasts.TopInset = TopInset;
        }

        private void Fade(CanvasGroup group, float target)
        {
            if (group == null) return;
            bool instant = InventoryMotion.Reduced(theme);
            group.alpha = instant ? target : Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / fadeSeconds);
            bool visible = group.alpha > 0.01f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }
}
