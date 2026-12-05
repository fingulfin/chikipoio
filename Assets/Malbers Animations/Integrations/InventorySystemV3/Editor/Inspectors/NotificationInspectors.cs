using System;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryNotificationManager)), CanEditMultipleObjects]
    public sealed class InventoryNotificationManagerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Layout", "Motion", "Style", "References", "Events" };
        private static readonly string[] kindStyles = { "successStyle", "warningStyle", "errorStyle", "informationStyle" };

        protected override string Description => "Notifications: content, queue, placement, motion and sound";
        protected override string Note => "Every notification option lives here. The presenter beside it is only the view.";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(value);
            var manager = (InventoryNotificationManager)value;
            var so = new SerializedObject(manager);
            if (so.FindProperty("audioSource").objectReferenceValue != null) return result;
            bool kindSound = kindStyles.Any(style => so.FindProperty(style + ".sound").objectReferenceValue != null);
            bool categorySound = manager.CategoryStyles != null && manager.CategoryStyles.Styles.Any(style => style != null && style.Sound != null);
            if (!kindSound && !categorySound) return result;
            return new InventoryV3ValidationResult(result.Issues.Append(new InventoryV3ValidationIssue("INV3-PRESENTATION-NOTIFY-AUDIO",
                InventoryV3IssueSeverity.Warning, "A notification style has a sound but no Audio Source is assigned, so it stays silent.", value)));
        }

        protected override void DrawTab(int tab)
        {
            SerializedProperty master = serializedObject.FindProperty("notificationsEnabled");
            bool off = !master.hasMultipleDifferentValues && !master.boolValue;
            if (tab == 0)
            {
                Group(() => Fields("notificationsEnabled", "regularNotificationsEnabled", "firstAcquisitionNotificationsEnabled"));
                using (new EditorGUI.DisabledScope(off))
                    Group(() => Fields("notifyWhenItemAdded", "notifyWhenItemBreaks", "notifyWhenRecipeLearned", "notifyWhenItemRemoved",
                        "notifyWhenCurrencyChanges", "notifyWhenQuestRewarded", "notifyWhenEquipped", "notifyWhenCrafted", "notifyWhenOverweight"));
                DrawTools();
                return;
            }
            if (tab == 4) { Group(() => Fields("inventory", "featureState", "presenter")); return; }
            if (tab == 5)
            {
                Group(() => Fields("onPublished", "onQueued", "onOpened", "onClosed", "onDropped"));
                Group(() => Fields("onFirstItemOpened", "onFirstItemClosed"));
                return;
            }

            if (off) Hint("Notifications are off (General).");
            else if (tab != 3 && !Regular) Hint("Regular notifications are off (General), so only the first-acquisition card is shown.");
            using (new EditorGUI.DisabledScope(off))
            {
                if (tab == 1)
                {
                    Group(() => Fields("maximumVisibleNotifications", "maximumPendingNotifications", "overflowPolicy", "coalesceRepeatedNotifications", "coalesceWindow"));
                    Group(() => Fields("defaultDuration", "useUnscaledTime"));
                    Group(() => Fields("placement", "screenMargin", "rowSpacing", "respectSafeArea"));
                    Group(() => Fields("allowManualDismiss", "firstAcquisitionPolicy"));
                }
                else if (tab == 2) Group(DrawMotion);
                else DrawStyle();
            }
        }

        private bool Regular
        {
            get
            {
                SerializedProperty regular = serializedObject.FindProperty("regularNotificationsEnabled");
                return regular.hasMultipleDifferentValues || regular.boolValue;
            }
        }

        private void DrawMotion()
        {
            Field("reducedMotion");
            SerializedProperty reduced = serializedObject.FindProperty("reducedMotion");
            SerializedProperty enter = serializedObject.FindProperty("enterAnimation");
            bool reducedOn = reduced.boolValue && !reduced.hasMultipleDifferentValues;
            DrivenField("enterAnimation", "Fade (reduced motion).", reducedOn && Regular);
            Field("exitAnimation");
            Field("enterDuration", show: reducedOn || enter.hasMultipleDifferentValues ||
                enter.intValue != (int)InventoryNotificationEnterAnimation.None);
            Fields("exitDuration", "flyDistance");
        }

        private void DrawStyle()
        {
            Group(() =>
            {
                Field("categoryStyles");
                SerializedProperty styles = serializedObject.FindProperty("categoryStyles");
                if (styles.objectReferenceValue == null && !styles.hasMultipleDifferentValues && GUILayout.Button("Use the default category styles"))
                {
                    styles.objectReferenceValue = InventoryV3NotificationStyleAssets.EnsureDefault();
                    serializedObject.ApplyModifiedProperties();
                }
            });
            Group(() => Fields(kindStyles));
            Group(() => Fields("audioSource", "announceForAccessibility"));
        }

        private void DrawTools()
        {
            Tools(("Open Notification Setup", true, () => InventoryV3HelperWindow.OpenNotificationSetup()));
            if (!Single || !Application.isPlaying) return;
            var manager = (InventoryNotificationManager)target;
            Tools(
                ("Preview success", true, () => manager.Notify(InventoryNotificationKind.Success, "ITEM ACQUIRED", "Health Potion ×3")),
                ("Preview warning", true, () => manager.Notify(InventoryNotificationKind.Warning, "INVENTORY FULL", "Store, drop, or sell an item")),
                ("Clear", true, () => manager.ClearAll()));
        }
    }

    [CustomEditor(typeof(InventoryNotificationPresenter)), CanEditMultipleObjects]
    public sealed class InventoryNotificationPresenterEditor : InventoryV3Inspector
    {
        protected override string Description => "Draws the Notification Manager's rows and first-time card";
        protected override string Note => "View only. Notification options live on the Notification Manager.";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("manager", "inventory"));
            Group(() => Fields("notificationRoot", "notificationRows"));
            Group(() =>
            {
                Fields("firstTimeModal", "firstTimeModalIcon", "firstTimeModalTimer");
                Fields("firstTimePanel", "firstTimeTitle", "firstTimeBody", "firstTimeIcon", "firstTimeClose");
            });
            Group(() => Field("useCoordinatedPersistence"));
        }
    }

    [CustomEditor(typeof(InventoryNotificationStyles)), CanEditMultipleObjects]
    public sealed class InventoryNotificationStylesEditor : InventoryV3Inspector
    {
        private ReorderableList list;

        protected override string Description => "Look, sound and duration for each kind of notice";

        protected override void DrawTab(int tab)
        {
            SerializedProperty styles = Find("styles");
            if (styles == null) return;
            if (serializedObject.isEditingMultipleObjects) Field("styles");
            else
            {
                list ??= CreateList(styles);
                list.serializedProperty = styles;
                list.DoLayoutList();
                Hint("Categories not listed look as their kind (success, warning, error, information) does. A duration of 0 uses the manager's default.");
            }

            if (!Single) return;
            var asset = (InventoryNotificationStyles)target;
            bool missing = Enum.GetValues(typeof(InventoryNotificationCategory)).Cast<InventoryNotificationCategory>().Any(category => asset.Get(category) == null);
            Tools(
                ("Reset to defaults", true, () =>
                {
                    if (!EditorUtility.DisplayDialog("Reset notification styles?", "Replace every row with the styles V3 ships with?", "Reset", "Cancel")) return;
                    Undo.RecordObject(asset, "Reset notification styles");
                    asset.ResetToDefaults();
                    EditorUtility.SetDirty(asset);
                    serializedObject.Update();
                }),
                ("Add missing categories", missing, () =>
                {
                    Undo.RecordObject(asset, "Add notification categories");
                    foreach (InventoryNotificationCategory category in Enum.GetValues(typeof(InventoryNotificationCategory)))
                        asset.GetOrAdd(category);
                    EditorUtility.SetDirty(asset);
                    serializedObject.Update();
                }));
        }

        private static ReorderableList CreateList(SerializedProperty styles)
        {
            var list = new ReorderableList(styles.serializedObject, styles, true, true, true, true);
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Categories");
            list.elementHeightCallback = index =>
            {
                SerializedProperty row = list.serializedProperty.GetArrayElementAtIndex(index);
                float height = EditorGUIUtility.singleLineHeight + 4f;
                foreach (SerializedProperty child in Body(row))
                    height += EditorGUI.GetPropertyHeight(child, true) + EditorGUIUtility.standardVerticalSpacing;
                return height + 2f;
            };
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                SerializedProperty row = list.serializedProperty.GetArrayElementAtIndex(index);
                float line = EditorGUIUtility.singleLineHeight;
                var header = new Rect(rect.x, rect.y + 2f, rect.width, line);
                EditorGUI.PropertyField(new Rect(header.x, header.y, 18f, line), row.FindPropertyRelative("enabled"), GUIContent.none);
                EditorGUI.PropertyField(new Rect(header.x + 20f, header.y, header.width - 20f, line), row.FindPropertyRelative("category"), GUIContent.none);
                float y = header.yMax + 2f + EditorGUIUtility.standardVerticalSpacing;
                foreach (SerializedProperty child in Body(row))
                {
                    float height = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(new Rect(rect.x, y, rect.width, Mathf.Max(0f, height)), child, true);
                    y += height + EditorGUIUtility.standardVerticalSpacing;
                }
            };
            return list;
        }

        private static SerializedProperty[] Body(SerializedProperty row) => new[] { "icon", "colourSource", "themeRole", "customColour", "sound", "duration" }
            .Select(row.FindPropertyRelative).Where(child => child != null).ToArray();
    }
}
