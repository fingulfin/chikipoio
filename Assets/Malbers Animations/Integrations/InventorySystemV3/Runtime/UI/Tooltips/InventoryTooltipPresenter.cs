using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Shows one tooltip at a time for the triggers under its canvas: after the theme's delay (or at once when moving
    /// straight from one tooltip to the next), placed beside the mouse without covering what it describes, expanded while
    /// More detail is held, and hidden while dragging, clicking, with a gamepad, or when the cursor is locked. Lives on the
    /// inventory canvas and builds its layer and panel itself when the prefab has none.
    /// </summary>
    [InventoryDescription("Shows the tooltips of every element under this canvas", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryTooltipPresenter : MonoBehaviour, IInventoryThemeable
    {
        public const string LayerName = "Tooltip Layer";
        public const string LayerId = "v2.layer.tooltip";
        public const int LayerOrder = 50;
        /// <summary>Space between the mouse and the tooltip, in canvas units.</summary>
        public static readonly Vector2 CursorOffset = new Vector2(18f, 24f);
        private const float Gap = 8f;
        private const float LiveRefreshSeconds = 0.25f;

        [Tooltip("The non-interactive layer the tooltip draws on. Found or made by name when empty.")]
        [SerializeField] private RectTransform layer;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryInputRouter input;

        private static readonly List<InventoryTooltipPresenter> all = new List<InventoryTooltipPresenter>();

        private InventoryTooltipView view;
        private readonly InventoryTooltipContent content = new InventoryTooltipContent();
        private InventoryTooltipTrigger hovered;
        private InventoryTooltipTrigger shown;
        private Vector2 pointer;
        private float hoverStart;
        private float lastHidden = -10f;
        private bool lastWasShowing;
        private bool extended;
        private float nextLiveRefresh;
        private InventoryV3Controller inventory;
        private InventoryLoadoutController loadout;
        private InventoryWorkbench workbench;

        /// <summary>The trigger whose tooltip is showing, or null.</summary>
        public InventoryTooltipTrigger Shown => shown;
        /// <summary>The trigger under the mouse, shown or waiting for the delay.</summary>
        public InventoryTooltipTrigger Hovered => hovered;
        public bool IsShowing => shown != null && view != null && view.root.gameObject.activeSelf;
        public bool Extended => extended;
        public InventoryTooltipView View => view;
        public InventoryTooltipContent Content => content;
        public RectTransform Layer => layer;
        public InventoryUITheme Theme => theme;

        /// <summary>The first enabled presenter, for triggers on canvases that have none.</summary>
        public static InventoryTooltipPresenter Main => all.Count > 0 ? all[0] : null;

        /// <summary>The presenter for <paramref name="trigger"/>: the one on its canvas, else <see cref="Main"/>.</summary>
        public static InventoryTooltipPresenter For(Component trigger)
        {
            InventoryTooltipPresenter owner = trigger != null ? trigger.GetComponentInParent<InventoryTooltipPresenter>() : null;
            return owner != null && owner.isActiveAndEnabled ? owner : Main;
        }

        public void Configure(RectTransform tooltipLayer, InventoryUITheme uiTheme, InventoryInputRouter router)
        {
            layer = tooltipLayer;
            theme = uiTheme;
            input = router;
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (view != null) view.ApplyTheme(value);
            if (IsShowing) Rebuild();
        }

        private void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            if (input == null) input = GetComponent<InventoryInputRouter>();
            if (input != null)
            {
                input.DeviceModeChanged += HandleDeviceMode;
                input.BindingsChanged += HandleBindings;
            }
        }

        private void OnDisable()
        {
            all.Remove(this);
            if (input != null)
            {
                input.DeviceModeChanged -= HandleDeviceMode;
                input.BindingsChanged -= HandleBindings;
            }
            hovered = null;
            Hide();
        }

        // ─── Triggers ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The mouse came onto <paramref name="trigger"/>.</summary>
        public void Enter(InventoryTooltipTrigger trigger, PointerEventData eventData)
        {
            if (trigger == null) return;
            if (eventData != null) pointer = eventData.position;
            if (hovered == trigger) return;
            bool swapping = IsShowing || Time.unscaledTime - lastHidden <= SwapWindow && lastWasShowing;
            hovered = trigger;
            hoverStart = swapping ? float.NegativeInfinity : Time.unscaledTime;
            if (IsShowing) Hide(keepSwap: true);
            if (swapping) TryShow();
        }

        /// <summary>The mouse left <paramref name="trigger"/> (or it was disabled).</summary>
        public void Exit(InventoryTooltipTrigger trigger)
        {
            if (trigger == null || hovered != trigger) return;
            hovered = null;
            Hide(keepSwap: true);
        }

        /// <summary>Fills and places the showing tooltip again (its data changed, or More detail was pressed).</summary>
        public void Rebuild()
        {
            if (shown == null) return;
            if (!Fill(shown))
            {
                Hide();
                return;
            }
            Place(shown);
        }

        /// <summary>Shows <paramref name="trigger"/>'s tooltip now, ignoring the delay (tests, and screens that point at something).</summary>
        public bool ShowNow(InventoryTooltipTrigger trigger, Vector2 screenPoint)
        {
            hovered = trigger;
            pointer = screenPoint;
            hoverStart = float.NegativeInfinity;
            return TryShow();
        }

        public void Hide() => Hide(false);

        private void Hide(bool keepSwap)
        {
            lastWasShowing = keepSwap && IsShowing;
            if (IsShowing) lastHidden = Time.unscaledTime;
            shown = null;
            if (view != null) view.root.gameObject.SetActive(false);
        }

        // ─── Each frame ─────────────────────────────────────────────────────────────────────────────────────────

        private void Update()
        {
            if (hovered == null)
            {
                if (shown != null) Hide();
                return;
            }
            if (!hovered.isActiveAndEnabled || Blocked())
            {
                if (shown != null) Hide();
                // A press starts the delay again once it is released; dragging never shows a tooltip.
                hoverStart = Time.unscaledTime;
                return;
            }

            bool more = MoreDetailHeld();
            if (more != extended)
            {
                extended = more;
                if (shown != null) Rebuild();
            }

            if (shown == null)
            {
                if (Time.unscaledTime - hoverStart >= Delay) TryShow();
                return;
            }
            if (content.Live && Time.unscaledTime >= nextLiveRefresh) Rebuild();
        }

        private bool TryShow()
        {
            InventoryTooltipTrigger trigger = hovered;
            if (trigger == null || Blocked()) return false;
            if (!Fill(trigger))
            {
                shown = null;
                if (view != null) view.root.gameObject.SetActive(false);
                return false;
            }
            shown = trigger;
            view.root.gameObject.SetActive(true);
            view.root.SetAsLastSibling();
            Place(trigger);
            return true;
        }

        private bool Fill(InventoryTooltipTrigger trigger)
        {
            if (theme == null) theme = InventoryThemeScope.CurrentTheme;
            if (theme != null && !theme.ShowsTooltip(trigger.Kind)) return false;
            if (!EnsureView()) return false;
            content.Clear();
            ResolveServices();
            var request = new InventoryTooltipRequest(theme, extended, inventory, loadout, input,
                workbench != null ? workbench.ModificationCatalog : InventoryLootRuntime.ModificationCatalog);
            bool ok;
            try
            {
                ok = trigger.Fill(content, request) && !content.IsEmpty;
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, trigger);
                ok = false;
            }
            if (!ok) return false;
            nextLiveRefresh = Time.unscaledTime + LiveRefreshSeconds;
            string moreKey = request.KeyOf(InventoryInputCommand.MoreDetail) ?? "Alt";
            // Active before binding, so the layout can measure the new lines.
            view.root.gameObject.SetActive(true);
            view.Bind(content, extended, theme == null || theme.TooltipFooter, moreKey, theme != null ? theme.TooltipMaxWidth : 440f);
            return true;
        }

        private void ResolveServices()
        {
            if (inventory == null) inventory = GetComponent<InventoryV3Controller>();
            if (inventory == null) inventory = InventoryV3Controller.Player;
            if (loadout == null && inventory != null) loadout = inventory.GetComponent<InventoryLoadoutController>();
            if (workbench == null && inventory != null) workbench = inventory.GetComponent<InventoryWorkbench>();
            if (input == null && inventory != null) input = inventory.GetComponent<InventoryInputRouter>();
        }

        /// <summary>True while tooltips must not show: gamepad, a held mouse button, a locked cursor.</summary>
        private bool Blocked()
        {
            if (input != null && input.DeviceMode == InventoryInputDeviceMode.Gamepad) return true;
            if (Cursor.lockState == CursorLockMode.Locked) return true;
            Mouse mouse = Mouse.current;
            return mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
        }

        private bool MoreDetailHeld()
        {
            UnityEngine.InputSystem.InputAction action = input != null ? input.GetAction(InventoryInputCommand.MoreDetail) : null;
            if (action != null) return action.IsPressed();
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.leftAltKey.isPressed;
        }

        private void HandleDeviceMode(InventoryInputDeviceMode mode)
        {
            if (mode != InventoryInputDeviceMode.Gamepad) return;
            // Nothing shows again until the mouse comes onto something.
            hovered = null;
            Hide();
        }

        private void HandleBindings()
        {
            if (IsShowing) Rebuild();
        }

        private float Delay => theme != null ? theme.TooltipDelay : 0.35f;
        private float SwapWindow => theme != null ? theme.TooltipSwapWindow : 0.3f;

        // ─── Building and placing ───────────────────────────────────────────────────────────────────────────────

        private bool EnsureView()
        {
            if (view != null) return true;
            if (layer == null) layer = FindOrCreateLayer();
            if (layer == null) return false;
            view = layer.GetComponentInChildren<InventoryTooltipView>(true);
            if (view == null) view = InventoryTooltipView.Build(layer, theme);
            else view.ApplyTheme(theme);
            return view != null;
        }

        private RectTransform FindOrCreateLayer()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null) return null;
            Transform parent = canvas.transform;
            Transform safe = parent.Find("Safe Area");
            if (safe != null) parent = safe;
            Transform found = parent.Find(LayerName);
            if (found != null) return (RectTransform)found;
            return CreateLayer(parent);
        }

        /// <summary>Makes the non-interactive tooltip layer under <paramref name="parent"/> (the canvas's safe area).</summary>
        public static RectTransform CreateLayer(Transform parent)
        {
            RectTransform created = InventoryUIKit.Rect(LayerName, parent);
            InventoryUIKit.Stretch(created);
            var layerCanvas = created.gameObject.AddComponent<Canvas>();
            layerCanvas.overrideSorting = true;
            layerCanvas.sortingOrder = LayerOrder;
            var group = created.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            InventoryUIKit.Id(created, LayerId);
            return created;
        }

        private readonly Vector3[] corners = new Vector3[4];

        private void Place(InventoryTooltipTrigger trigger)
        {
            RectTransform tip = view.root;
            Canvas canvas = layer.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, pointer, camera, out Vector2 local)) return;
            tip.anchorMin = tip.anchorMax = layer.pivot;
            tip.pivot = new Vector2(0f, 1f);
            Vector2 size = tip.rect.size;
            Rect bounds = layer.rect;
            Rect target = TargetRect(trigger);
            tip.anchoredPosition = Solve(local, size, bounds, target);
        }

        /// <summary>
        /// Where the tooltip's top-left corner goes: below and right of the mouse, flipped at the layer's edges, and moved
        /// off the hovered element. All values are in the layer's local space.
        /// </summary>
        public static Vector2 Solve(Vector2 mouse, Vector2 size, Rect bounds, Rect target)
        {
            float x = mouse.x + CursorOffset.x;
            float top = mouse.y - CursorOffset.y;
            if (x + size.x > bounds.xMax) x = mouse.x - CursorOffset.x - size.x;
            if (top - size.y < bounds.yMin) top = mouse.y + CursorOffset.y + size.y;

            if (target.width > 0f && Overlaps(x, top, size, target))
            {
                // Below the element, then above it, then beside it.
                if (target.yMin - Gap - size.y >= bounds.yMin) top = target.yMin - Gap;
                else if (target.yMax + Gap + size.y <= bounds.yMax) top = target.yMax + Gap + size.y;
                else if (target.xMax + Gap + size.x <= bounds.xMax) x = target.xMax + Gap;
                else x = target.xMin - Gap - size.x;
            }

            x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
            top = Mathf.Clamp(top, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax);
            return new Vector2(x, top);
        }

        private static bool Overlaps(float x, float top, Vector2 size, Rect target) =>
            x < target.xMax && x + size.x > target.xMin && top > target.yMin && top - size.y < target.yMax;

        private Rect TargetRect(InventoryTooltipTrigger trigger)
        {
            if (trigger == null) return Rect.zero;
            trigger.Rect.GetWorldCorners(corners);
            Vector2 min = layer.InverseTransformPoint(corners[0]);
            Vector2 max = layer.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }
    }
}
