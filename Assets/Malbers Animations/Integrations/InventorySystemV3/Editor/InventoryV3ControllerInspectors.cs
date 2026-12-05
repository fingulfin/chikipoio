using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryUINavigationGroup)), CanEditMultipleObjects]
    public sealed class InventoryUINavigationGroupEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Edges" };
        private static readonly (string direction, string control, string group)[] edges =
        {
            ("Up", "exitUp", "exitUpGroup"), ("Down", "exitDown", "exitDownGroup"),
            ("Left", "exitLeft", "exitLeftGroup"), ("Right", "exitRight", "exitRightGroup")
        };

        protected override string Description => "Controller navigation for one group of controls";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                DrawEdges();
                return;
            }

            Group(() =>
            {
                Field("layout");
                AutoField("itemsRoot", "this GameObject holds the controls");
                Fields("columns", "wrap", "trapNavigation");
            });
            if (Single) DrawWarnings();
            Tools(
                ("Select items root", Single, () => SelectItemsRoot(new MenuCommand(target))),
                ("Open Controller Setup", true, () => InventoryV3HelperWindow.OpenControllerSetup()));
        }

        private void DrawEdges()
        {
            SerializedProperty trap = serializedObject.FindProperty("trapNavigation");
            bool trapped = trap.boolValue && !trap.hasMultipleDifferentValues;
            if (trapped) Hint("Trap Navigation is on: navigation never leaves this group, so it has no exits.");
            foreach ((string direction, string control, string group) in edges)
            {
                if (trapped)
                {
                    Find(group);
                    Find(control);
                    continue;
                }
                Group(() =>
                {
                    Field(group, direction + " Group");
                    SerializedProperty mapped = serializedObject.FindProperty(group);
                    bool driven = mapped.objectReferenceValue != null && !mapped.hasMultipleDifferentValues && !trap.boolValue;
                    DrivenField(control, $"The {direction} group takes precedence.", driven, direction + " Control");
                });
            }
        }

        private void DrawWarnings()
        {
            var group = (InventoryUINavigationGroup)target;
            bool isGrid = serializedObject.FindProperty("layout").enumValueIndex == (int)InventoryUINavigationLayout.Grid;
            int columns = serializedObject.FindProperty("columns").intValue;
            Transform scope = serializedObject.FindProperty("itemsRoot").objectReferenceValue as RectTransform;
            Transform items = scope != null ? scope : group.transform;
            if (isGrid && columns <= 1)
                Warning("Grid layout with a single column behaves like a Vertical List. Set Columns or switch the layout to Vertical List.");
            if (items.GetComponentsInChildren<Selectable>(true).Length == 0)
                Warning("No navigable controls were found under this group. Controller navigation cannot enter it. Assign an Items Root that contains Selectable controls.");
        }

        [MenuItem("CONTEXT/InventoryUINavigationGroup/Select Items Root")]
        private static void SelectItemsRoot(MenuCommand command)
        {
            var group = command.context as InventoryUINavigationGroup;
            if (group == null) return;
            Object root = new SerializedObject(group).FindProperty("itemsRoot").objectReferenceValue ?? group.gameObject;
            Selection.activeObject = root;
            EditorGUIUtility.PingObject(root);
        }
    }

    [CustomEditor(typeof(InventoryUINavigationCoordinator)), CanEditMultipleObjects]
    public sealed class InventoryUINavigationCoordinatorEditor : InventoryV3Inspector
    {
        protected override string Description => "Rebuilds controller navigation across every group";

        protected override void DrawTab(int tab)
        {
            Hint("Place one coordinator on the Inventory V3 Canvas. It gathers the rebuilds that groups, paging and screen changes ask for into one deferred pass.");
            if (!Single || !(target is Component component)) return;
            int groups = component.GetComponentsInChildren<InventoryUINavigationGroup>(true).Length;
            if (groups == 0)
                Warning("No navigation groups were found under this coordinator. Use Controller Setup to install the explicit navigation graph.");
            else
                Info($"{groups} navigation group(s) under this canvas.");
            Tools(("Open Controller Setup", true, () => InventoryV3HelperWindow.OpenControllerSetup()));
        }
    }

    /// <summary>Context-menu actions for the focus controller (its inspector lives with the presentation editors).</summary>
    internal static class InventoryUIFocusControllerContextMenu
    {
        [MenuItem("CONTEXT/InventoryUIFocusController/Select State Coordinator")]
        private static void SelectStateCoordinator(MenuCommand command) => SelectReference(command.context, "stateCoordinator");

        [MenuItem("CONTEXT/InventoryUIFocusController/Select Input Router")]
        private static void SelectInputRouter(MenuCommand command) => SelectReference(command.context, "input");

        private static void SelectReference(Object context, string property)
        {
            if (context == null) return;
            Object value = new SerializedObject(context).FindProperty(property)?.objectReferenceValue;
            if (value == null) return;
            Selection.activeObject = value;
            EditorGUIUtility.PingObject(value);
        }
    }
}
