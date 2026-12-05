using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Applies a shared <see cref="InventoryUITheme"/> action-button palette to this button by semantic role, so all
    /// action buttons are coloured from one place instead of per-button local values. At runtime the theme is the
    /// single source of truth (applied on enable); in the editor, colours are baked in once for preview and can be
    /// re-applied after changing the theme (context menu, or Malbers/Inventory V3 → Apply Button Themes In Scene).
    /// </summary>
    [InventoryDescription("Colours a button from the theme by its role")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class InventoryButtonTheme : MonoBehaviour, IInventoryThemeable
    {
        [Tooltip("Theme asset supplying the palette. If empty, the parent Inventory V3 controller's theme is used.")]
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("Semantic role that selects which palette entry colours this button.")]
        [SerializeField] private InventoryButtonRole role = InventoryButtonRole.Primary;

        public InventoryButtonRole Role => role;

        private void OnEnable() => Apply();

        /// <summary>Applies the resolved theme's palette for this button's role to its ColorTint block.</summary>
        public void Apply()
        {
            InventoryUITheme resolved = theme != null ? theme : ResolveTheme();
            if (resolved == null) return;
            Button button = GetComponent<Button>();
            if (button == null) return;

            ColorBlock colors = resolved.GetButtonColors(role);
            button.colors = colors;
            // Keep the base graphic tint consistent with the normal state so the un-tinted first frame matches.
            if (button.transition == Selectable.Transition.ColorTint && button.targetGraphic != null)
                button.targetGraphic.color = colors.normalColor;
        }

        /// <summary>Takes a new theme and recolours the button.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            Apply();
        }

        private InventoryUITheme ResolveTheme()
        {
            InventoryV3Controller controller = GetComponentInParent<InventoryV3Controller>();
            return controller != null ? controller.Theme : null;
        }

#if UNITY_EDITOR
        [ContextMenu("Apply Theme Now")]
        private void ApplyFromContextMenu()
        {
            Apply();
        }

        public void EditorConfigure(InventoryUITheme uiTheme, InventoryButtonRole buttonRole)
        {
            theme = uiTheme;
            role = buttonRole;
        }
#endif
    }
}
