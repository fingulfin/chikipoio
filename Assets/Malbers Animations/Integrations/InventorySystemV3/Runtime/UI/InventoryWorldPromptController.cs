using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Shows world-tracked pickup labels over nearby world items, in the style of a modern action-RPG
    /// collectible prompt. Display only: it renders one pooled label per nearby pickup, emphasises the
    /// active (nearest) one with a device-aware button prompt, and fades labels in and out as items enter
    /// and leave range. Collection itself is owned by <see cref="InventoryInteractionPresenter"/> and the
    /// input command boundary, so there is a single pickup authority and no double handling.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryWorldPromptController : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private Transform player;
        [SerializeField] private RectTransform container;
        [SerializeField] private InventoryWorldPromptLabel labelTemplate;
        [SerializeField] private InventoryInteractionPresenter presenter;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField, Min(1f)] private float displayRange = 12f;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.4f, 0f);
        [SerializeField, Min(1)] private int maxLabels = 8;
        [SerializeField, Min(0f)] private float rescanInterval = 0.06f;
        [InventoryShowIf(nameof(reducedMotion), false)]
        [SerializeField, Min(0f)] private float fadeSpeed = 9f;
        [SerializeField, Range(0f, 1f)] private float minDistanceAlpha = 0.45f;
        [SerializeField, Range(0.5f, 1f)] private float minDistanceScale = 0.82f;
        [SerializeField, Min(1f)] private float activeScaleBoost = 1.08f;
        [SerializeField] private bool reducedMotion;
        [SerializeField] private bool announceForAccessibility = true;
        [SerializeField] private string keyboardGlyph = "E";
        [SerializeField] private string gamepadGlyph = "A";

        private readonly Dictionary<InventoryWorldItem, InventoryWorldPromptLabel> active =
            new Dictionary<InventoryWorldItem, InventoryWorldPromptLabel>();
        private readonly List<InventoryWorldPromptLabel> closing = new List<InventoryWorldPromptLabel>();
        private readonly Stack<InventoryWorldPromptLabel> freePool = new Stack<InventoryWorldPromptLabel>();
        private readonly List<InventoryWorldItem> nearby = new List<InventoryWorldItem>(32);
        private readonly HashSet<InventoryWorldItem> shown = new HashSet<InventoryWorldItem>();
        private readonly List<InventoryWorldItem> retiring = new List<InventoryWorldItem>();
        private float rescanTimer;
        private string lastAnnouncedId;
        private readonly ByDistance byDistance = new ByDistance();

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (labelTemplate != null) labelTemplate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (presenter == null) presenter = FindAnyObjectByType<InventoryInteractionPresenter>();
            if (input == null) input = FindAnyObjectByType<InventoryInputRouter>();
            if (uiState == null) uiState = FindAnyObjectByType<InventoryUIStateCoordinator>();
        }

        private void OnDisable() => HideAll();

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            bool blocked = uiState != null && uiState.BlocksGameplay;

            rescanTimer -= deltaTime;
            if (rescanTimer <= 0f)
            {
                rescanTimer = rescanInterval;
                Rescan(cam, blocked);
            }

            Animate(cam, deltaTime);
        }

        private void Rescan(Camera cam, bool blocked)
        {
            if (blocked || cam == null || container == null || labelTemplate == null)
            {
                CloseAllActive();
                Announce(null, string.Empty);
                return;
            }

            Vector3 origin = player != null ? player.position : cam.transform.position;
            float rangeSqr = displayRange * displayRange;

            nearby.Clear();
            IReadOnlyList<InventoryWorldItem> items = InventoryWorldItemRegistry.Items;
            for (int i = 0; i < items.Count; i++)
            {
                InventoryWorldItem item = items[i];
                if (item == null || item.Item == null) continue;
                if ((item.transform.position - origin).sqrMagnitude > rangeSqr) continue;
                if (cam.WorldToScreenPoint(item.transform.position + worldOffset).z <= 0f) continue;
                nearby.Add(item);
            }

            byDistance.Origin = origin;
            if (nearby.Count > 1) nearby.Sort(byDistance);

            int count = Mathf.Min(nearby.Count, maxLabels);
            shown.Clear();
            for (int i = 0; i < count; i++) shown.Add(nearby[i]);

            // Retire labels whose item is gone or no longer shown.
            retiring.Clear();
            foreach (KeyValuePair<InventoryWorldItem, InventoryWorldPromptLabel> pair in active)
                if (pair.Key == null || !shown.Contains(pair.Key)) retiring.Add(pair.Key);
            for (int i = 0; i < retiring.Count; i++)
            {
                InventoryWorldPromptLabel lbl = active[retiring[i]];
                active.Remove(retiring[i]);
                lbl.BeginClose();
                closing.Add(lbl);
            }

            GameObject activeGo = presenter != null && presenter.Current != null
                ? presenter.Current.gameObject : null;
            // The button that really interacts (a character's own Interact binding when it drives interaction).
            InventoryInputDeviceMode mode = input != null ? input.DeviceMode : InventoryInputDeviceMode.KeyboardMouse;
            string path = InventoryInteractBinding.PathFor(input, mode);
            string glyph = !string.IsNullOrEmpty(path) ? InventoryInteractBinding.ShortText(path, mode)
                : mode == InventoryInputDeviceMode.KeyboardMouse ? keyboardGlyph : gamepadGlyph;
            InventoryInteractBinding.TryGetIcon(theme != null ? theme.ControlPromptSets : null, path, out Sprite glyphIcon);
            InventoryWorldItem activeItem = null;

            for (int i = 0; i < count; i++)
            {
                InventoryWorldItem item = nearby[i];
                bool isNew = !active.TryGetValue(item, out InventoryWorldPromptLabel lbl);
                if (isNew)
                {
                    lbl = Acquire();
                    active[item] = lbl;
                }

                // Only the pickup that is actually collectable (the presenter's current target, within
                // pickup range) shows the button prompt; nearer-but-unreachable items stay name-only.
                bool isActive = activeGo != null && item.gameObject == activeGo;
                if (isActive) activeItem = item;

                float distance = Vector3.Distance(item.transform.position, origin);
                float t = Mathf.Clamp01(distance / displayRange);
                float alpha = isActive ? 1f : Mathf.Lerp(1f, minDistanceAlpha, t);
                float scale = Mathf.Lerp(1f, minDistanceScale, t) * (isActive ? activeScaleBoost : 1f);
                Color nameColor = theme != null ? theme.GetRarityColor(item.Item.Rarity) : Color.white;

                lbl.Bind(item.Item, item.Quantity, isActive, glyph, nameColor, item.Durability);
                if (isActive) lbl.SetPromptIcon(glyphIcon);
                if (isNew) lbl.Appear(scale);
                else lbl.SetTargets(alpha, scale);
                lbl.SetScreenPosition(cam.WorldToScreenPoint(item.transform.position + worldOffset));
            }

            Announce(activeItem, glyph);
        }

        private void Animate(Camera cam, float deltaTime)
        {
            foreach (KeyValuePair<InventoryWorldItem, InventoryWorldPromptLabel> pair in active)
            {
                if (pair.Key != null && cam != null)
                    pair.Value.SetScreenPosition(cam.WorldToScreenPoint(pair.Key.transform.position + worldOffset));
                pair.Value.Animate(deltaTime, reducedMotion || InventoryMotion.Reduced(theme), fadeSpeed);
            }

            for (int i = closing.Count - 1; i >= 0; i--)
            {
                if (!closing[i].Animate(deltaTime, reducedMotion || InventoryMotion.Reduced(theme), fadeSpeed))
                {
                    freePool.Push(closing[i]);
                    closing.RemoveAt(i);
                }
            }
        }

        private void CloseAllActive()
        {
            if (active.Count == 0) return;
            foreach (KeyValuePair<InventoryWorldItem, InventoryWorldPromptLabel> pair in active)
            {
                pair.Value.BeginClose();
                closing.Add(pair.Value);
            }
            active.Clear();
        }

        private InventoryWorldPromptLabel Acquire()
        {
            if (freePool.Count > 0) return freePool.Pop();
            return Instantiate(labelTemplate, container);
        }

        private void HideAll()
        {
            foreach (KeyValuePair<InventoryWorldItem, InventoryWorldPromptLabel> pair in active)
            {
                pair.Value.HideImmediate();
                freePool.Push(pair.Value);
            }
            active.Clear();
            for (int i = 0; i < closing.Count; i++)
            {
                closing[i].HideImmediate();
                freePool.Push(closing[i]);
            }
            closing.Clear();
            lastAnnouncedId = null;
        }

        private void Announce(InventoryWorldItem item, string glyph)
        {
            if (!announceForAccessibility) return;
            string id = item != null && item.Item != null ? item.Item.ItemId : null;
            if (id == lastAnnouncedId) return;
            lastAnnouncedId = id;
            if (item == null || item.Item == null) return;
            string itemName = string.IsNullOrWhiteSpace(item.Item.DisplayName) ? item.Item.name : item.Item.DisplayName;
            InventoryAccessibility.Announce("inventory.pickup." + id, $"{itemName}. Press {glyph} to collect.");
        }

        // A comparer object, not a lambda: sorting with a Comparison wraps it in a new object on every rescan.
        private sealed class ByDistance : IComparer<InventoryWorldItem>
        {
            public Vector3 Origin;

            public int Compare(InventoryWorldItem a, InventoryWorldItem b) =>
                (a.transform.position - Origin).sqrMagnitude.CompareTo((b.transform.position - Origin).sqrMagnitude);
        }

        /// <summary>Takes a new theme; labels pick up its rarity colours on the next update.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        /// <summary>Sets the label container and template (production UI).</summary>
        public void ConfigureLabels(RectTransform labelContainer, InventoryWorldPromptLabel template, InventoryUITheme uiTheme)
        {
            container = labelContainer;
            labelTemplate = template;
            theme = uiTheme;
        }

#if UNITY_EDITOR
        public void EditorConfigure(Camera camera, Transform playerRoot, RectTransform labelContainer,
            InventoryWorldPromptLabel template, InventoryInteractionPresenter interactionPresenter,
            InventoryInputRouter inputRouter, InventoryUIStateCoordinator stateCoordinator, InventoryUITheme uiTheme)
        {
            worldCamera = camera;
            player = playerRoot;
            container = labelContainer;
            labelTemplate = template;
            presenter = interactionPresenter;
            input = inputRouter;
            uiState = stateCoordinator;
            theme = uiTheme;
        }
#endif
    }
}
