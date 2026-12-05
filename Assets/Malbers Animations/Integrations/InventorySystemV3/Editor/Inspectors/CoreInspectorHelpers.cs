using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// A Malbers-style reorderable list (the StatsEd pattern): compact one-line rows, with the selected row available so the
    /// inspector can draw it in full below the list.
    /// </summary>
    public sealed class CoreInspectorList
    {
        private readonly string header;
        private readonly Action<Rect, SerializedProperty, int> row;
        private ReorderableList list;

        public CoreInspectorList(string header, Action<Rect, SerializedProperty, int> row)
        {
            this.header = header;
            this.row = row;
        }

        /// <summary>The selected row, or null.</summary>
        public SerializedProperty Selected =>
            list != null && list.index >= 0 && list.index < list.serializedProperty.arraySize
                ? list.serializedProperty.GetArrayElementAtIndex(list.index) : null;

        public void Draw(SerializedProperty property)
        {
            if (property == null) return;
            if (property.serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.LabelField("Select one object to edit this list.", InventoryV3InspectorStyle.HintStyle);
                return;
            }
            if (list == null || list.serializedProperty.serializedObject != property.serializedObject)
            {
                list = new ReorderableList(property.serializedObject, property, true, true, true, true)
                {
                    drawHeaderCallback = rect => EditorGUI.LabelField(rect, header, EditorStyles.boldLabel),
                    elementHeight = EditorGUIUtility.singleLineHeight + 4f,
                };
                list.drawElementCallback = (rect, index, active, focused) =>
                {
                    rect.y += 2f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    row(rect, list.serializedProperty.GetArrayElementAtIndex(index), index);
                };
            }
            list.serializedProperty = property;
            list.DoLayoutList();
        }

        /// <summary>Splits a row into columns by relative widths, with a small gap between them.</summary>
        public static Rect[] Columns(Rect rect, params float[] weights)
        {
            const float gap = 4f;
            float total = weights.Sum();
            float width = rect.width - gap * (weights.Length - 1);
            var result = new Rect[weights.Length];
            float x = rect.x;
            for (int i = 0; i < weights.Length; i++)
            {
                float w = width * weights[i] / total;
                result[i] = new Rect(x, rect.y, w, rect.height);
                x += w + gap;
            }
            return result;
        }

        /// <summary>A string drawn as a popup of <paramref name="options"/> inside a row. A value not in the list is kept.</summary>
        public static void Popup(Rect rect, SerializedProperty property, IReadOnlyList<string> options)
        {
            if (property == null) return;
            if (options == null || options.Count == 0)
            {
                EditorGUI.PropertyField(rect, property, GUIContent.none);
                return;
            }
            var list = options.Where(option => !string.IsNullOrEmpty(option)).Distinct().ToList();
            string value = property.stringValue;
            if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Insert(0, value);
            list.Insert(0, "(none)");
            int index = Mathf.Max(0, list.IndexOf(value));
            EditorGUI.BeginProperty(rect, GUIContent.none, property);
            int chosen = EditorGUI.Popup(rect, index, list.Select(option => new GUIContent(option)).ToArray());
            if (chosen != index) property.stringValue = chosen == 0 ? string.Empty : list[chosen];
            EditorGUI.EndProperty();
        }
    }

    public static class CoreInspectorLayout
    {
        /// <summary>
        /// A helpBox group only while <paramref name="visible"/>. Otherwise the body still runs without a box, so its hidden
        /// fields are still asked for (and count as reachable) but no empty box is drawn.
        /// </summary>
        public static void GroupIf(bool visible, Action body)
        {
            if (!visible) { body(); return; }
            using (new GUILayout.VerticalScope(EditorStyles.helpBox)) body();
        }

        /// <summary>The setup shortcuts every player component's inspector offers.</summary>
        public static readonly (string label, bool enabled, Action action)[] PlayerSetup =
        {
            ("Open Player Setup", true, () => InventoryV3HelperWindow.OpenProjectSetup()),
            ("Open Helper", true, () => InventoryV3HelperWindow.Open())
        };
    }

    /// <summary>Cached project lookups for the core and integration inspectors' popups.</summary>
    public static class CoreInspectorLookups
    {
        private static string[] statIds;
        private static string[] damageTypes;

        static CoreInspectorLookups() => EditorApplication.projectChanged += () => { statIds = null; damageTypes = null; };

        /// <summary>The names of every Malbers Stat ID asset in the project.</summary>
        public static IReadOnlyList<string> StatIds => statIds ??= AssetDatabase.FindAssets("t:StatID")
            .Select(guid => AssetDatabase.LoadAssetAtPath<StatID>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(id => id != null).Select(id => id.name).Distinct().OrderBy(name => name).ToArray();

        /// <summary>The damage types named on status effect definitions in the project.</summary>
        public static IReadOnlyList<string> DamageTypes => damageTypes ??= AssetDatabase.FindAssets("t:InventoryStatusEffectDefinition")
            .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryStatusEffectDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(effect => effect != null && !string.IsNullOrWhiteSpace(effect.DamageType))
            .Select(effect => effect.DamageType).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name).ToArray();

        /// <summary>The stat names on a Malbers Stats component, or every Stat ID when there is none.</summary>
        public static IReadOnlyList<string> StatNames(Stats stats) => stats != null && stats.stats != null
            ? stats.stats.Where(stat => stat?.ID != null).Select(stat => stat.ID.name).Distinct().ToArray()
            : StatIds;

        /// <summary>A result from a list of issues.</summary>
        public static InventoryV3ValidationResult Result(IEnumerable<InventoryV3ValidationIssue> issues) =>
            new InventoryV3ValidationResult(issues);

        /// <summary>Two results joined.</summary>
        public static InventoryV3ValidationResult Join(InventoryV3ValidationResult first, IEnumerable<InventoryV3ValidationIssue> more) =>
            new InventoryV3ValidationResult((first?.Issues ?? Enumerable.Empty<InventoryV3ValidationIssue>()).Concat(more));
    }
}
