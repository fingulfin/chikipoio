using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryUINavigationLayout
    {
        VerticalList,
        HorizontalRow,
        Grid
    }

    /// <summary>
    /// Builds deterministic explicit navigation for one logical collection of controls. Groups may hand an edge
    /// to a single control or to another group; group-to-group hand-offs preserve the source row/column, which is
    /// what makes paired storage panes and grid-to-hotbar movement predictable. Nested groups own their own
    /// controls and are deliberately excluded from their parent's collection.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryUINavigationGroup : MonoBehaviour
    {
        [Tooltip("How this group's controls are arranged: a vertical list, a horizontal row, or a grid using Columns.")]
        [SerializeField] private InventoryUINavigationLayout layout = InventoryUINavigationLayout.VerticalList;
        [Tooltip("Container holding this group's controls. Defaults to this GameObject.")]
        [SerializeField] private RectTransform itemsRoot;
        [Tooltip("Column count for Grid layout.")]
        [InventoryShowIf(nameof(layout), InventoryUINavigationLayout.Grid)]
        [SerializeField, Min(1)] private int columns = 1;
        [Tooltip("Wrap inside this group at otherwise unconnected edges.")]
        [SerializeField] private bool wrap;
        [Tooltip("Prevent directional navigation from leaving this group. Wrap still controls whether trapped edges cycle or stop.")]
        [SerializeField] private bool trapNavigation;

        [Header("Fixed edge neighbours")]
        [Tooltip("Control focused when moving up off this group's top edge. A mapped Up group, if set, takes precedence.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private Selectable exitUp;
        [Tooltip("Control focused when moving down off this group's bottom edge. A mapped Down group, if set, takes precedence.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private Selectable exitDown;
        [Tooltip("Control focused when moving left off this group's left edge. A mapped Left group, if set, takes precedence.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private Selectable exitLeft;
        [Tooltip("Control focused when moving right off this group's right edge. A mapped Right group, if set, takes precedence.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private Selectable exitRight;

        [Header("Mapped edge groups")]
        [Tooltip("Group entered when moving up off this group's top edge; the source row/column is preserved on the hand-off.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private InventoryUINavigationGroup exitUpGroup;
        [Tooltip("Group entered when moving down off this group's bottom edge; the source row/column is preserved on the hand-off.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private InventoryUINavigationGroup exitDownGroup;
        [Tooltip("Group entered when moving left off this group's left edge; the source row/column is preserved on the hand-off.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private InventoryUINavigationGroup exitLeftGroup;
        [Tooltip("Group entered when moving right off this group's right edge; the source row/column is preserved on the hand-off.")]
        [InventoryShowIf(nameof(trapNavigation), false)]
        [SerializeField] private InventoryUINavigationGroup exitRightGroup;

        private readonly List<Selectable> items = new List<Selectable>();

        public IReadOnlyList<Selectable> Items => items;
        public InventoryUINavigationLayout Layout => layout;
        public bool TrapNavigation => trapNavigation;

        private void OnEnable()
        {
            InventoryUINavigationCoordinator coordinator = GetComponentInParent<InventoryUINavigationCoordinator>();
            if (coordinator != null) coordinator.RequestRebuild();
            else Rebuild();
        }

        /// <summary>Sets fixed edge targets. A mapped group, when assigned for the same edge, takes precedence.</summary>
        public void SetExternalNeighbours(Selectable up, Selectable down, Selectable left, Selectable right)
        {
            exitUp = up;
            exitDown = down;
            exitLeft = left;
            exitRight = right;
            RebuildGraph();
        }

        /// <summary>Sets edge groups whose corresponding row or column should be preserved when focus crosses.</summary>
        public void SetExternalGroups(InventoryUINavigationGroup up, InventoryUINavigationGroup down,
            InventoryUINavigationGroup left, InventoryUINavigationGroup right)
        {
            exitUpGroup = up;
            exitDownGroup = down;
            exitLeftGroup = left;
            exitRightGroup = right;
            RebuildGraph();
        }

        /// <summary>Configures a group created at runtime (for example by a generated window).</summary>
        public void Configure(InventoryUINavigationLayout navigationLayout, int columnCount = 1,
            RectTransform root = null, bool wrapAround = false, bool trap = false)
        {
            layout = navigationLayout;
            columns = Mathf.Max(1, columnCount);
            itemsRoot = root;
            wrap = wrapAround;
            trapNavigation = trap;
            RebuildGraph();
        }

        /// <summary>Rebuilds this group. Use the coordinator when several linked groups changed together.</summary>
        public void Rebuild()
        {
            CollectItems();
            PrepareLinkedGroups();
            ApplyNavigation();
        }

        internal void CollectItems()
        {
            items.Clear();
            Transform root = itemsRoot != null ? itemsRoot : transform;
            Selectable[] found = root.GetComponentsInChildren<Selectable>(false);
            foreach (Selectable selectable in found)
            {
                if (!IsUsable(selectable) || IsOwnedByNestedGroup(selectable.transform)) continue;
                items.Add(selectable);
            }
        }

        internal void ApplyNavigation()
        {
            for (int i = 0; i < items.Count; i++) items[i].navigation = BuildNavigation(i);
        }

        private bool IsOwnedByNestedGroup(Transform selectable)
        {
            InventoryUINavigationGroup owner = selectable.GetComponentInParent<InventoryUINavigationGroup>();
            return owner != null && owner != this;
        }

        private void PrepareLinkedGroups()
        {
            if (exitUpGroup != null) exitUpGroup.CollectItems();
            if (exitDownGroup != null) exitDownGroup.CollectItems();
            if (exitLeftGroup != null) exitLeftGroup.CollectItems();
            if (exitRightGroup != null) exitRightGroup.CollectItems();
        }

        private void RebuildGraph()
        {
            InventoryUINavigationCoordinator coordinator = GetComponentInParent<InventoryUINavigationCoordinator>();
            if (coordinator != null) coordinator.RequestRebuild();
            else Rebuild();
        }

        private Navigation BuildNavigation(int index)
        {
            int count = items.Count;
            int cols = ColumnCount(count);
            int row = index / cols;
            int col = index % cols;

            bool topEdge = row == 0;
            bool bottomEdge = index + cols >= count;
            bool leftEdge = col == 0;
            bool rightEdge = col == cols - 1 || index == count - 1;

            Selectable up = topEdge
                ? ResolveEdge(exitUpGroup, InventoryNavigationDirection.Up, col, exitUp,
                    ItemAt(LastRowIndexForColumn(col, cols, count)))
                : ItemAt(index - cols);
            Selectable down = bottomEdge
                ? ResolveEdge(exitDownGroup, InventoryNavigationDirection.Down, col, exitDown,
                    ItemAt(Mathf.Min(col, count - 1)))
                : ItemAt(index + cols);
            Selectable left = leftEdge
                ? ResolveEdge(exitLeftGroup, InventoryNavigationDirection.Left, row, exitLeft,
                    ItemAt(RowClampedIndex(row, cols, count, cols - 1)))
                : ItemAt(index - 1);
            Selectable right = rightEdge
                ? ResolveEdge(exitRightGroup, InventoryNavigationDirection.Right, row, exitRight,
                    ItemAt(row * cols))
                : ItemAt(index + 1);

            // A Slider owns movement along its value axis. Clearing graph neighbours on that axis prevents an
            // edge-value input from escaping to an adjacent pane while up/down (for horizontal sliders) still
            // provides deterministic entry and exit.
            Slider slider = items[index] as Slider;
            if (slider != null)
            {
                bool horizontal = slider.direction == Slider.Direction.LeftToRight ||
                    slider.direction == Slider.Direction.RightToLeft;
                if (horizontal) { left = null; right = null; }
                else { up = null; down = null; }
            }

            return new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right
            };
        }

        private Selectable ResolveEdge(InventoryUINavigationGroup targetGroup, InventoryNavigationDirection direction,
            int coordinate, Selectable fixedTarget, Selectable wrapTarget)
        {
            // A trap owns all of its directional edges. Whether those edges cycle or stop remains the independent
            // responsibility of Wrap, so callers can build either looping action palettes or clamped modal lists.
            if (trapNavigation) return wrap ? wrapTarget : null;
            return ResolveExit(targetGroup, direction, coordinate, fixedTarget, wrap ? wrapTarget : null);
        }

        private Selectable ResolveExit(InventoryUINavigationGroup targetGroup, InventoryNavigationDirection direction,
            int coordinate, Selectable fixedTarget, Selectable wrapTarget)
        {
            Selectable mapped = targetGroup != null ? targetGroup.EntryFrom(direction, coordinate) : null;
            if (mapped != null) return mapped;
            if (fixedTarget != null && IsUsable(fixedTarget)) return fixedTarget;
            return wrapTarget;
        }

        // Direction is the movement used to leave the source. The target is entered from the opposite edge.
        private Selectable EntryFrom(InventoryNavigationDirection direction, int coordinate)
        {
            if (items.Count == 0) return null;
            int cols = ColumnCount(items.Count);
            int rows = Mathf.CeilToInt(items.Count / (float)cols);
            switch (direction)
            {
                case InventoryNavigationDirection.Up:
                    return ItemAt(LastRowIndexForColumn(Mathf.Clamp(coordinate, 0, cols - 1), cols, items.Count));
                case InventoryNavigationDirection.Down:
                    return ItemAt(Mathf.Min(coordinate, cols - 1));
                case InventoryNavigationDirection.Left:
                    return ItemAt(RowClampedIndex(Mathf.Clamp(coordinate, 0, rows - 1), cols, items.Count, cols - 1));
                case InventoryNavigationDirection.Right:
                    return ItemAt(Mathf.Clamp(coordinate, 0, rows - 1) * cols);
                default:
                    return null;
            }
        }

        private int ColumnCount(int count)
        {
            if (layout == InventoryUINavigationLayout.Grid) return Mathf.Max(1, columns);
            if (layout == InventoryUINavigationLayout.HorizontalRow) return Mathf.Max(1, count);
            return 1;
        }

        private Selectable ItemAt(int index) => index >= 0 && index < items.Count ? items[index] : null;

        private static bool IsUsable(Selectable selectable) => selectable != null && selectable.IsActive() &&
            selectable.IsInteractable() && selectable.navigation.mode != Navigation.Mode.None;

        private static int LastRowIndexForColumn(int col, int cols, int count)
        {
            int candidate = ((count - 1) / cols) * cols + col;
            while (candidate >= count) candidate -= cols;
            return Mathf.Max(0, candidate);
        }

        private static int RowClampedIndex(int row, int cols, int count, int desiredCol)
        {
            int candidate = row * cols + Mathf.Min(desiredCol, cols - 1);
            return candidate < count ? candidate : count - 1;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryUINavigationLayout navigationLayout, int columnCount,
            RectTransform root = null, bool wrapAround = false, bool trap = false)
        {
            layout = navigationLayout;
            columns = Mathf.Max(1, columnCount);
            if (root != null) itemsRoot = root;
            wrap = wrapAround;
            trapNavigation = trap;
        }

        public void EditorConfigureEdges(Selectable up, Selectable down, Selectable left, Selectable right,
            InventoryUINavigationGroup upGroup = null, InventoryUINavigationGroup downGroup = null,
            InventoryUINavigationGroup leftGroup = null, InventoryUINavigationGroup rightGroup = null)
        {
            exitUp = up;
            exitDown = down;
            exitLeft = left;
            exitRight = right;
            exitUpGroup = upGroup;
            exitDownGroup = downGroup;
            exitLeftGroup = leftGroup;
            exitRightGroup = rightGroup;
        }
#endif

        private enum InventoryNavigationDirection { Up, Down, Left, Right }
    }
}
