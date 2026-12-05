using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What one <see cref="InventoryThemeScope.Apply"/> changed.</summary>
    public struct InventoryThemeApplyReport
    {
        public int Graphics;
        public int GraphicsChanged;
        public int Themeables;
        public int Fonts;

        public override string ToString() =>
            $"{GraphicsChanged} of {Graphics} themed colours changed, {Themeables} views recoloured, {Fonts} fonts swapped";
    }

    /// <summary>
    /// The one place a UI takes its theme from. Put it on the root of an inventory UI (the production prefab has it on
    /// its canvas). <see cref="SetTheme"/> recolours everything underneath on the same frame: every
    /// <see cref="InventoryThemedColor"/>, then every themed view, then every screen. Editing the theme asset in Play mode
    /// does the same. On start, the UI is recoloured only if the theme changed since it was built or last applied.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    [AddComponentMenu("Malbers/Inventory V3/Inventory Theme Scope")]
    public sealed class InventoryThemeScope : MonoBehaviour
    {
        [Tooltip("The theme for everything under this object. Change it here, from the Helper's Themes page, or with SetTheme.")]
        [SerializeField] private InventoryUITheme theme;
        [SerializeField, HideInInspector] private string appliedFingerprint;
        [SerializeField, HideInInspector] private TMP_FontAsset appliedFont;

        private static readonly List<IInventoryThemeable> External = new List<IInventoryThemeable>();
        private static readonly List<InventoryThemeScope> Scopes = new List<InventoryThemeScope>();

        /// <summary>Raised after any scope applies a theme.</summary>
        public static event Action<InventoryThemeScope> AnyThemeApplied;

        /// <summary>Raised after this scope applies a theme.</summary>
        public event Action<InventoryUITheme> ThemeApplied;

        public InventoryUITheme Theme => theme;
        public string AppliedFingerprint => appliedFingerprint;

        /// <summary>True when the theme was edited since this UI was last coloured from it.</summary>
        public bool IsStale => theme != null && theme.Fingerprint != appliedFingerprint;

        /// <summary>Every enabled scope.</summary>
        public static IReadOnlyList<InventoryThemeScope> Active => Scopes;

        /// <summary>The first enabled scope's theme, for views that live outside any scope (world-space displays).</summary>
        public static InventoryUITheme CurrentTheme
        {
            get
            {
                for (int i = 0; i < Scopes.Count; i++) if (Scopes[i] != null && Scopes[i].theme != null) return Scopes[i].theme;
                return null;
            }
        }

        /// <summary>
        /// Adds a view that is not under any scope (for example a world-space display) so it follows theme changes. Remove
        /// it again with <see cref="Unregister"/>.
        /// </summary>
        public static void Register(IInventoryThemeable view)
        {
            if (view != null && !External.Contains(view)) External.Add(view);
        }

        public static void Unregister(IInventoryThemeable view) => External.Remove(view);

        /// <summary>Switches this UI to <paramref name="value"/> and recolours it. Usable from UnityEvents.</summary>
        public void SetTheme(InventoryUITheme value)
        {
            if (value == null) return;
            theme = value;
            Apply();
        }

        /// <summary>Switches to <paramref name="value"/> and recolours, returning what changed.</summary>
        public InventoryThemeApplyReport Apply(InventoryUITheme value)
        {
            if (value != null) theme = value;
            return Apply();
        }

        /// <summary>Recolours everything under this scope from its theme.</summary>
        public InventoryThemeApplyReport Apply()
        {
            var report = new InventoryThemeApplyReport();
            if (theme == null) return report;

            foreach (InventoryThemedColor colour in GetComponentsInChildren<InventoryThemedColor>(true))
            {
                if (colour.Role == InventoryThemeColor.None || colour.IgnoreTheme) continue;
                report.Graphics++;
                if (colour.Apply(theme)) report.GraphicsChanged++;
            }

            report.Fonts = SwapFonts();

            // Views first, screens last: a screen's refresh has the final word over colours set from state.
            IInventoryThemeable[] views = GetComponentsInChildren<IInventoryThemeable>(true);
            foreach (IInventoryThemeable view in views)
            {
                if (view is IInventoryThemeScreen) continue;
                view.ApplyTheme(theme);
                report.Themeables++;
            }
            foreach (IInventoryThemeable view in views)
            {
                if (!(view is IInventoryThemeScreen)) continue;
                view.ApplyTheme(theme);
                report.Themeables++;
            }
            for (int i = External.Count - 1; i >= 0; i--)
            {
                if (External[i] == null || External[i] is UnityEngine.Object o && o == null)
                {
                    External.RemoveAt(i);
                    continue;
                }
                External[i].ApplyTheme(theme);
                report.Themeables++;
            }

            appliedFingerprint = theme.Fingerprint;
            appliedFont = theme.FontAsset;
            InventoryMotion.ActiveTheme = theme;
            ThemeApplied?.Invoke(theme);
            AnyThemeApplied?.Invoke(this);
            return report;
        }

        /// <summary>Records <paramref name="value"/> as this scope's theme without recolouring (builders call this).</summary>
        public void MarkApplied(InventoryUITheme value)
        {
            theme = value;
            appliedFingerprint = value != null ? value.Fingerprint : null;
            appliedFont = value != null ? value.FontAsset : null;
        }

        private int SwapFonts()
        {
            TMP_FontAsset next = theme.FontAsset;
            TMP_FontAsset previous = appliedFont;
            if (next == null || previous == null || next == previous) return 0;
            int swapped = 0;
            foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font != previous) continue;
                text.font = next;
                swapped++;
            }
            return swapped;
        }

        [NonSerialized] private bool fellBack;

        private void Awake()
        {
            // No theme (never set, or its asset was deleted): use the inventory's own, so the screens never build with
            // the default font and sizes.
            if (theme == null)
            {
                InventoryV3Controller inventory = GetComponentInParent<InventoryV3Controller>(true) ?? GetComponentInChildren<InventoryV3Controller>(true);
                if (inventory != null && inventory.Theme != null)
                {
                    theme = inventory.Theme;
                    fellBack = true;
                    Debug.LogWarning($"[Inventory V3] {name}'s Inventory Theme Scope has no theme, so it uses {theme.name}. Pick one on the Helper's Screens & Themes page.", this);
                }
            }
            if (theme != null) InventoryMotion.ActiveTheme = theme;
        }

        private void OnEnable()
        {
            if (!Scopes.Contains(this)) Scopes.Add(this);
            InventoryUITheme.Changed += HandleThemeChanged;
        }

        private void OnDisable()
        {
            Scopes.Remove(this);
            InventoryUITheme.Changed -= HandleThemeChanged;
        }

        private void Start()
        {
            // The common case (theme unchanged since the build) costs nothing.
            if (IsStale || fellBack) Apply();
        }

        private void HandleThemeChanged(InventoryUITheme changed)
        {
            if (changed != null && changed == theme) Apply();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            External.Clear();
            Scopes.Clear();
            AnyThemeApplied = null;
        }
    }
}
