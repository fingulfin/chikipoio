using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// What the player's status effects do to the screen and sound: Screen Overlay effects darken the view from the edges
    /// (Blinded), sway it (Drunk: the camera rolls and bobs while the frame is drawn, and a vignette swims at the edges), or
    /// wash it with shifting colour (Hallucinating), and Muffle Audio effects muffle and quieten
    /// the game (Deafened). Everything fades in and out with the effect, never goes fully black, never flashes, halves with
    /// the theme's Reduce Screen Effects, and stops swaying or shifting with Reduce Motion. It sits under the HUD, so the
    /// hotbar and status chips stay readable, and never blocks the pointer. It finds the player's receiver on its own.
    /// </summary>
    [InventoryDescription("Screen vignette, tint and muffled audio for status effects")]
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Status Screen Effects")]
    public sealed class InventoryStatusScreenEffects : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("The player's receiver. Empty finds the receiver marked as the player.")]
        [SerializeField] private InventoryStatusReceiver receiver;
        [SerializeField] private Image vignette;
        [SerializeField] private Image tint;
        [Tooltip("Let Muffle Audio effects muffle the scene's Audio Listener.")]
        [SerializeField] private bool muffleAudio = true;

        /// <summary>Seconds screen effects take to fade in and out.</summary>
        public const float FadeSeconds = 0.4f;
        private const float MaxTintAlpha = 0.35f;
        private const float SwayVignette = 0.6f;
        /// <summary>Camera roll, in degrees, at full sway.</summary>
        public const float MaxCameraRoll = 7f;
        private const float MaxCameraPitch = 2.5f;
        private const float MaxCameraBob = 0.06f;

        private static Sprite vignetteSprite;
        private InventoryStatusReceiver bound;
        private float dark, sway, colour, muffle;
        private Color tintColour = Color.white;

        // Audio muffling: what was there before, so it can be put back exactly.
        private AudioListener listener;
        private AudioLowPassFilter filter;
        private bool addedFilter;
        private float originalCutoff;
        private bool originalFilterEnabled;
        private float originalVolume = 1f;
        private bool audioChanged;

        /// <summary>How dark the view is (0–1), after fading and Reduce Screen Effects.</summary>
        public float Darkness => vignette != null && vignette.enabled ? vignette.color.a : 0f;
        /// <summary>How strongly colour washes the view (0–1 of the maximum).</summary>
        public float TintStrength => colour;
        /// <summary>How much the view sways (0–1).</summary>
        public float SwayStrength => sway;
        /// <summary>Degrees the camera is rolled while the frame is drawn (0 when not swaying or with Reduce Motion).</summary>
        public float CameraRoll => cameraRoll;

        // The camera sways only while it draws: movement, aiming, and camera-relative input see it level.
        private float cameraRoll, cameraPitch, cameraBob;
        private Camera shiftedCamera;
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        /// <summary>How muffled the audio is (0–1).</summary>
        public float MuffleStrength => muffle;
        public bool AudioMuffled => audioChanged;

        public void Configure(InventoryUITheme uiTheme, Image darkImage, Image tintImage)
        {
            theme = uiTheme;
            vignette = darkImage;
            tint = tintImage;
        }

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        private void OnEnable()
        {
            if (vignette != null && vignette.sprite == null) vignette.sprite = VignetteSprite();
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
            Camera.onPreCull += ShiftCamera;
            Camera.onPostRender += RestoreCamera;
            Present();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            Camera.onPreCull -= ShiftCamera;
            Camera.onPostRender -= RestoreCamera;
            RestoreCamera(shiftedCamera);
            dark = sway = colour = muffle = 0f;
            cameraRoll = cameraPitch = cameraBob = 0f;
            Present();
            RestoreAudio();
        }

        private void BeginCamera(ScriptableRenderContext context, Camera target) => ShiftCamera(target);
        private void EndCamera(ScriptableRenderContext context, Camera target) => RestoreCamera(target);

        private void ShiftCamera(Camera target)
        {
            if (shiftedCamera != null || target == null || target.cameraType != CameraType.Game || !target.CompareTag("MainCamera")) return;
            if (Mathf.Abs(cameraRoll) < 0.001f && Mathf.Abs(cameraPitch) < 0.001f && Mathf.Abs(cameraBob) < 0.0001f) return;
            Transform view = target.transform;
            savedPosition = view.position;
            savedRotation = view.rotation;
            view.SetPositionAndRotation(savedPosition + view.up * cameraBob, savedRotation * Quaternion.Euler(cameraPitch, 0f, cameraRoll));
            shiftedCamera = target;
        }

        private void RestoreCamera(Camera target)
        {
            if (shiftedCamera == null || target != shiftedCamera) return;
            shiftedCamera.transform.SetPositionAndRotation(savedPosition, savedRotation);
            shiftedCamera = null;
        }

        private void Update()
        {
            if (bound == null || !bound.isActiveAndEnabled) bound = receiver != null ? receiver : InventoryStatusReceiver.Player;
            float targetDark = 0f, targetSway = 0f, targetTint = 0f, targetMuffle = 0f;
            if (bound != null)
            {
                // Index loops: foreach over an IReadOnlyList boxes an enumerator every frame.
                IReadOnlyList<InventoryActiveStatusEffect> effects = bound.ActiveEffects;
                for (int e = 0; e < effects.Count; e++)
                {
                    InventoryActiveStatusEffect effect = effects[e];
                    // Fade out over the last moments of the effect; fading in comes from the smoothing below.
                    float fade = effect.IsPermanent ? 1f : Mathf.Clamp01(effect.TimeLeft / FadeSeconds);
                    IReadOnlyList<InventoryStatusModifier> modifiers = effect.Definition.Modifiers;
                    for (int m = 0; m < modifiers.Count; m++)
                    {
                        InventoryStatusModifier modifier = modifiers[m];
                        if (modifier == null) continue;
                        float strength = Mathf.Clamp01(modifier.value / 100f) * fade;
                        if (modifier.kind == InventoryStatusModifierKind.MuffleAudio) targetMuffle = Mathf.Max(targetMuffle, strength);
                        if (modifier.kind != InventoryStatusModifierKind.ScreenOverlay) continue;
                        switch (modifier.screenStyle)
                        {
                            case InventoryStatusScreenStyle.Sway: targetSway = Mathf.Max(targetSway, strength); break;
                            case InventoryStatusScreenStyle.Tint:
                                if (strength > targetTint) { targetTint = strength; tintColour = effect.Definition.Color; }
                                break;
                            default: targetDark = Mathf.Max(targetDark, strength); break;
                        }
                    }
                }
            }

            if (InventoryMotion.ScreenEffectsReduced(theme))
            {
                targetDark *= 0.5f; targetSway *= 0.5f; targetTint *= 0.5f; targetMuffle *= 0.5f;
            }

            float step = Time.unscaledDeltaTime / FadeSeconds;
            dark = Mathf.MoveTowards(dark, targetDark, step);
            sway = Mathf.MoveTowards(sway, targetSway, step);
            colour = Mathf.MoveTowards(colour, targetTint, step);
            muffle = Mathf.MoveTowards(muffle, targetMuffle, step);
            Present();
            if (muffleAudio) ApplyAudio();
        }

        private void Present()
        {
            bool still = InventoryMotion.Reduced(theme);
            PresentVignette(still, Time.unscaledTime);
            PresentTint(still, Time.unscaledTime);
        }

        private void PresentVignette(bool still, float time)
        {
            // The camera rolls and bobs with the sway (never with Reduce Motion: rolling views can make people unwell).
            bool moving = sway > 0.001f && !still;
            cameraRoll = moving ? (Mathf.Sin(time * 0.9f) * 0.75f + Mathf.Sin(time * 2.1f) * 0.25f) * MaxCameraRoll * sway : 0f;
            cameraPitch = moving ? Mathf.Sin(time * 0.63f) * MaxCameraPitch * sway : 0f;
            cameraBob = moving ? Mathf.Sin(time * 1.7f) * MaxCameraBob * sway : 0f;

            if (vignette == null) return;
            float alpha = Mathf.Max(dark, sway * SwayVignette);
            var rect = (RectTransform)vignette.transform;
            bool swaying = alpha > 0.001f && moving;
            rect.anchoredPosition = swaying ? new Vector2(Mathf.Sin(time * 1.05f) * 50f, Mathf.Cos(time * 0.8f) * 30f) * sway : Vector2.zero;
            rect.localRotation = swaying ? Quaternion.Euler(0f, 0f, Mathf.Sin(time * 0.9f) * 4f * sway) : Quaternion.identity;
            if (alpha <= 0.001f)
            {
                // Off: hand the graphic back to the theme untouched.
                if (vignette.enabled) Rest(vignette);
                return;
            }
            Color shade = InventoryUIKitPalette.Shade(theme, 1f).Color;
            vignette.color = new Color(shade.r, shade.g, shade.b, alpha);
            vignette.enabled = true;
        }

        private void PresentTint(bool still, float time)
        {
            if (tint == null) return;
            if (colour <= 0.001f)
            {
                if (tint.enabled) Rest(tint);
                return;
            }
            Color.RGBToHSV(tintColour, out float h, out float s, out float v);
            if (!still) h = Mathf.Repeat(h + time * 0.06f, 1f);
            Color shifted = Color.HSVToRGB(h, Mathf.Max(0.35f, s), Mathf.Max(0.6f, v));
            shifted.a = colour * MaxTintAlpha;
            tint.color = shifted;
            tint.enabled = true;
        }

        // Hides a layer and gives its colour back to the theme.
        private static void Rest(Image image)
        {
            image.enabled = false;
            InventoryThemedColor themed = image.GetComponent<InventoryThemedColor>();
            if (themed != null) themed.Apply(themed.ResolveTheme());
        }

        // ─── Audio ──────────────────────────────────────────────────────────────────────────────────────────────

        private void ApplyAudio()
        {
            if (muffle <= 0.001f)
            {
                RestoreAudio();
                return;
            }
            if (!audioChanged)
            {
                listener = FindAnyObjectByType<AudioListener>();
                if (listener == null) return;
                filter = listener.GetComponent<AudioLowPassFilter>();
                addedFilter = filter == null;
                if (addedFilter) filter = listener.gameObject.AddComponent<AudioLowPassFilter>();
                originalCutoff = filter.cutoffFrequency;
                originalFilterEnabled = filter.enabled;
                originalVolume = AudioListener.volume;
                audioChanged = true;
            }
            if (filter != null)
            {
                filter.enabled = true;
                float open = addedFilter ? 22000f : Mathf.Max(originalCutoff, 10f);
                filter.cutoffFrequency = Mathf.Lerp(open, 650f, muffle);
            }
            AudioListener.volume = originalVolume * (1f - 0.45f * muffle);
        }

        private void RestoreAudio()
        {
            if (!audioChanged) return;
            audioChanged = false;
            AudioListener.volume = originalVolume;
            if (filter == null) return;
            if (addedFilter) Destroy(filter);
            else
            {
                filter.cutoffFrequency = originalCutoff;
                filter.enabled = originalFilterEnabled;
            }
            filter = null;
        }

        // ─── Building ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>A soft vignette: clear-ish in the middle, darkest at the edges. Made once, in memory.</summary>
        public static Sprite VignetteSprite()
        {
            if (vignetteSprite != null) return vignetteSprite;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Inventory V3 Vignette", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.2f);
                // The centre keeps about 65% of the edge darkness, so a strong effect never goes fully black.
                float alpha = Mathf.Lerp(0.65f, 1f, Mathf.SmoothStep(0.15f, 0.85f, distance));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            vignetteSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            vignetteSprite.hideFlags = HideFlags.DontSave;
            return vignetteSprite;
        }

        /// <summary>Builds the screen effects layer inside <paramref name="parent"/> (the HUD), behind everything else there.</summary>
        public static InventoryStatusScreenEffects Build(RectTransform parent, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Status Screen Effects", parent);
            InventoryUIKit.Stretch(root);
            root.SetAsFirstSibling();
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            RectTransform darkRect = InventoryUIKit.Rect("Vignette", root);
            // A little larger than the screen, so swaying never shows an edge.
            InventoryUIKit.Anchor(darkRect, new Vector2(-0.08f, -0.08f), new Vector2(1.08f, 1.08f), Vector2.zero, Vector2.zero);
            Image dark = InventoryUIKit.Img(darkRect.gameObject, InventoryUIKitPalette.Shade(theme, 0f));
            dark.enabled = false;

            RectTransform tintRect = InventoryUIKit.Rect("Tint", root);
            InventoryUIKit.Stretch(tintRect);
            Image wash = InventoryUIKit.Img(tintRect.gameObject, InventoryUIKitPalette.WithAlpha(InventoryUIKitPalette.Accent(theme), 0f));
            wash.enabled = false;

            var effects = root.gameObject.AddComponent<InventoryStatusScreenEffects>();
            effects.Configure(theme, dark, wash);
            InventoryUIKit.Id(root, "hud.status-screen");
            return effects;
        }
    }
}
