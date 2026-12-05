using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Draws a pulsing outline around the currently selected control inside <see cref="Scope"/>. It is shown only while
    /// the input router reports gamepad mode (pointer users already see hover states). Colour, thickness, padding, and
    /// pulse come from the theme. The frame is a child of the scope that ignores layout and stays the last sibling so it
    /// draws above the scope's rows.
    /// </summary>
    [InventoryDescription("Outlines the selected control for controller players", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryFocusFrame : MonoBehaviour, IInventoryThemeable
    {
        [Tooltip("Only selections inside this rect are outlined. Empty uses this object's RectTransform.")]
        [SerializeField] private RectTransform scope;
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("Supplies the active device. Empty searches the scene once.")]
        [InventoryShowIf(nameof(showForKeyboardAndMouse), InventoryShowWhen.NotSet)]
        [SerializeField] private InventoryInputRouter input;
        [Tooltip("Also show the frame for keyboard and mouse. Off matches the gamepad-only focus rule.")]
        [SerializeField] private bool showForKeyboardAndMouse;

        private RectTransform frame;
        private Image frameImage;
        private readonly Vector3[] corners = new Vector3[4];

        public RectTransform Scope => scope != null ? scope : (RectTransform)transform;
        public bool IsVisible => frame != null && frame.gameObject.activeSelf;
        public GameObject Target { get; private set; }

        /// <summary>Alpha multiplier of the pulse at a point in time: oscillates between the minimum and 1.</summary>
        public static float PulseAlpha(float time, float minimumAlpha, float speed)
        {
            if (speed <= 0f) return 1f;
            return Mathf.Lerp(Mathf.Clamp01(minimumAlpha), 1f, 0.5f + 0.5f * Mathf.Sin(time * speed));
        }

        public void Configure(InventoryUITheme value, InventoryInputRouter router, bool keyboardAndMouse = false)
        {
            theme = value;
            input = router;
            showForKeyboardAndMouse = keyboardAndMouse;
            ApplyStyle();
        }

        /// <summary>Takes a new theme; the colour and pulse follow on the next frame.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            ApplyStyle();
        }

        private void Awake()
        {
            if (input == null) input = FindAnyObjectByType<InventoryInputRouter>();
            EnsureFrame();
            ApplyStyle();
            frame.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (frame != null) frame.gameObject.SetActive(false);
            Target = null;
        }

        private void LateUpdate()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool gamepad = input != null && input.DeviceMode == InventoryInputDeviceMode.Gamepad;
            bool show = selected != null && selected.activeInHierarchy && (gamepad || showForKeyboardAndMouse) &&
                        selected.transform is RectTransform && selected.transform.IsChildOf(Scope) &&
                        selected.transform != Scope;

            Target = show ? selected : null;
            if (frame.gameObject.activeSelf != show) frame.gameObject.SetActive(show);
            if (!show) return;

            Fit((RectTransform)selected.transform);
            if (frame.GetSiblingIndex() != Scope.childCount - 1) frame.SetAsLastSibling();

            Color color = theme != null ? theme.FocusFrameColor : Color.white;
            float minimum = theme != null ? theme.FocusPulseMinimumAlpha : 0.6f;
            float speed = theme != null ? theme.FocusPulseSpeed : 6f;
            if (!InventoryMotion.Reduced(theme)) color.a *= PulseAlpha(Time.unscaledTime, minimum, speed);
            frameImage.color = color;
        }

        private void Fit(RectTransform target)
        {
            float padding = theme != null ? theme.FocusFramePadding : 3f;
            target.GetWorldCorners(corners);
            Vector3 min = Scope.InverseTransformPoint(corners[0]);
            Vector3 max = Scope.InverseTransformPoint(corners[2]);
            frame.anchorMin = frame.anchorMax = Scope.pivot;
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
            frame.sizeDelta = new Vector2(Mathf.Abs(max.x - min.x) + padding * 2f, Mathf.Abs(max.y - min.y) + padding * 2f);
        }

        private void EnsureFrame()
        {
            if (frame != null) return;
            var go = new GameObject("Focus Frame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            frame = (RectTransform)go.transform;
            frame.SetParent(Scope, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            frameImage = go.GetComponent<Image>();
            frameImage.raycastTarget = false;
            frameImage.type = Image.Type.Sliced;
        }

        private void ApplyStyle()
        {
            if (frameImage == null) return;
            Sprite sprite = theme != null && theme.FocusFrame != null ? theme.FocusFrame : SharedFallbackSprite;
            frameImage.sprite = sprite;
            // The fallback outline is 4 px wide in a 16 px texture; scale it to the themed thickness.
            float thickness = theme != null ? theme.FocusFrameThickness : 3f;
            frameImage.pixelsPerUnitMultiplier = Mathf.Max(0.01f, 4f / thickness);
        }

        private static Sprite fallbackSprite;
        private static Sprite SharedFallbackSprite =>
            fallbackSprite != null ? fallbackSprite : (fallbackSprite = InventoryThemeShapes.CreateRuntimeSprite(InventoryThemeShape.FocusFrame));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => fallbackSprite = null;
    }
}
