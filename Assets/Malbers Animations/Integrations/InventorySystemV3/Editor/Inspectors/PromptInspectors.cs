using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryInteractionPresenter)), CanEditMultipleObjects]
    public sealed class InventoryInteractionPresenterEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "References" };

        protected override string Description => "Shows the interact prompt for the focused world object";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Fields("card", "promptRoot", "title", "description"));
                return;
            }
            Group(() =>
            {
                Field("interactionCamera");
                AutoField("player", "range is measured from the camera");
                Fields("range", "layers");
            });
            Group(() => Fields("handleDirectInput", "input", "uiState"));
        }
    }

    [CustomEditor(typeof(InventoryWorldPromptController)), CanEditMultipleObjects]
    public sealed class InventoryWorldPromptControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Look", "References" };

        protected override string Description => "Floating labels over nearby pickups, with the interact prompt on the active one";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    Group(() => Fields("displayRange", "worldOffset", "maxLabels", "rescanInterval", "announceForAccessibility"));
                    Group("Fallback glyphs", () =>
                    {
                        Fields("keyboardGlyph", "gamepadGlyph");
                        Hint("Used only when the Interact binding can't be read.");
                    });
                    break;
                case 1:
                    Group(() => Fields("reducedMotion", "fadeSpeed", "minDistanceAlpha", "minDistanceScale", "activeScaleBoost"));
                    break;
                default:
                    Group(() =>
                    {
                        AutoField("worldCamera", "the main camera");
                        AutoField("player", "distance is measured from the camera");
                        Fields("container", "labelTemplate");
                    });
                    Group(() =>
                    {
                        AutoField("presenter", "found in the scene");
                        AutoField("input", "found in the scene");
                        AutoField("uiState", "found in the scene");
                        ThemeField("theme");
                    });
                    break;
            }
        }
    }

    [CustomEditor(typeof(InventoryPromptBar)), CanEditMultipleObjects]
    public sealed class InventoryPromptBarEditor : InventoryV3Inspector
    {
        private static readonly string[] fallbackGlyphs = { "keyboardGlyph", "gamepadGlyph", "gamepadStyle" };
        private static readonly string[] entryFields = { "id", "label", "visible", "commands" };
        private ReorderableList list;

        protected override string Description => "Row of button prompts that follows the active device";

        protected override void DrawTab(int tab)
        {
            SerializedProperty entries = Find("entries");
            if (entries != null)
            {
                if (serializedObject.isEditingMultipleObjects) Group(() => Field("entries"));
                else
                {
                    list ??= CreateList(entries);
                    list.serializedProperty = entries;
                    list.DoLayoutList();
                }
            }
            Group(() =>
            {
                Fields("spacing", "chipHeight");
                AutoField("promptSets", "uses the theme's control prompt sets");
            });
            Group(() =>
            {
                ThemeField("theme");
                AutoField("input", "found in the scene");
            });
        }

        private static ReorderableList CreateList(SerializedProperty entries)
        {
            var list = new ReorderableList(entries.serializedObject, entries, true, true, true, true);
            float line = EditorGUIUtility.singleLineHeight, space = EditorGUIUtility.standardVerticalSpacing;
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Entries");
            list.elementHeightCallback = index =>
            {
                SerializedProperty row = list.serializedProperty.GetArrayElementAtIndex(index);
                float height = line + space;
                if (!row.isExpanded) return height;
                foreach (string name in entryFields) height += EditorGUI.GetPropertyHeight(row.FindPropertyRelative(name), true) + space;
                height += line + space;
                foreach (string name in fallbackGlyphs) height += EditorGUI.GetPropertyHeight(row.FindPropertyRelative(name), true) + space;
                return height;
            };
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                SerializedProperty row = list.serializedProperty.GetArrayElementAtIndex(index);
                string id = row.FindPropertyRelative("id").stringValue, label = row.FindPropertyRelative("label").stringValue;
                string title = string.IsNullOrEmpty(label) ? (string.IsNullOrEmpty(id) ? "(new entry)" : id) : $"{id} — {label}";
                var y = rect.y + 1f;
                row.isExpanded = EditorGUI.Foldout(new Rect(rect.x + 10f, y, rect.width - 10f, line), row.isExpanded, title, true);
                y += line + space;
                if (!row.isExpanded) return;
                foreach (string name in entryFields) y = Draw(rect, y, row.FindPropertyRelative(name));
                EditorGUI.LabelField(new Rect(rect.x, y, rect.width, line), "Fallback glyphs", EditorStyles.miniBoldLabel);
                y += line + space;
                foreach (string name in fallbackGlyphs) y = Draw(rect, y, row.FindPropertyRelative(name));
            };
            return list;
        }

        private static float Draw(Rect rect, float y, SerializedProperty property)
        {
            float height = EditorGUI.GetPropertyHeight(property, true);
            EditorGUI.PropertyField(new Rect(rect.x, y, rect.width, height), property, true);
            return y + height + EditorGUIUtility.standardVerticalSpacing;
        }
    }
}
