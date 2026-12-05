using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Shared layout for the one-line row drawers: an optional prefix label, then fixed cells from the right.</summary>
    internal static class RowLayout
    {
        public const float Gap = 3f;

        /// <summary>The row's content area. List elements get no label, so the cells have room.</summary>
        public static Rect Content(Rect position, SerializedProperty property, GUIContent label)
        {
            position.height = EditorGUIUtility.singleLineHeight;
            return property.propertyPath.EndsWith("]") ? EditorGUI.IndentedRect(position) : EditorGUI.PrefixLabel(position, label);
        }

        /// <summary>Takes <paramref name="width"/> from the right of <paramref name="rest"/>.</summary>
        public static Rect Right(ref Rect rest, float width)
        {
            var cell = new Rect(rest.xMax - width, rest.y, width, rest.height);
            rest.xMax -= width + Gap;
            return cell;
        }

        public static void Label(Rect rect, string text) => EditorGUI.LabelField(rect, text, EditorStyles.centeredGreyMiniLabel);

        public static void Percent(Rect rect, SerializedProperty property, float scale, string tooltip)
        {
            EditorGUI.BeginChangeCheck();
            float value = EditorGUI.FloatField(rect, new GUIContent(string.Empty, tooltip), Mathf.Round(property.floatValue * scale * 10f) / 10f);
            if (EditorGUI.EndChangeCheck()) property.floatValue = Mathf.Clamp(value / scale, 0f, 100f / scale);
        }

        public static void Int(Rect rect, SerializedProperty property, int minimum, string tooltip = null)
        {
            EditorGUI.BeginChangeCheck();
            int value = EditorGUI.IntField(rect, new GUIContent(string.Empty, tooltip), property.intValue);
            if (EditorGUI.EndChangeCheck()) property.intValue = Mathf.Max(minimum, value);
        }

        public static void Range(ref Rect rest, SerializedProperty min, SerializedProperty max, int minimum, string name)
        {
            Rect maxRect = Right(ref rest, 30f);
            Label(Right(ref rest, 8f), "–");
            Rect minRect = Right(ref rest, 30f);
            Label(Right(ref rest, 34f), name);
            Int(minRect, min, minimum, "Minimum " + name);
            Int(maxRect, max, minimum, "Maximum " + name);
            if (max.intValue < min.intValue) max.intValue = min.intValue;
        }

        public static T ObjectCell<T>(Rect rect, SerializedProperty property, string tooltip = null) where T : UnityEngine.Object
        {
            EditorGUI.BeginChangeCheck();
            UnityEngine.Object value = EditorGUI.ObjectField(rect, new GUIContent(string.Empty, tooltip), property.objectReferenceValue, typeof(T), false);
            if (EditorGUI.EndChangeCheck()) property.objectReferenceValue = value;
            return property.objectReferenceValue as T;
        }

        public static bool Shown(SerializedProperty property) => property != null && InventoryShowIf.IsShown(property, out _);
    }

    /// <summary>effect | chance % | duration (placeholder: the effect's own) | ×stacks (Stack effects only).</summary>
    [CustomPropertyDrawer(typeof(InventoryStatusEffectApplication))]
    public sealed class RowStatusEffectApplicationDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rest = RowLayout.Content(position, property, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            SerializedProperty effectProperty = property.FindPropertyRelative("effect");
            SerializedProperty chance = property.FindPropertyRelative("chance");
            SerializedProperty duration = property.FindPropertyRelative("durationOverride");
            SerializedProperty stacks = property.FindPropertyRelative("stacks");
            var effect = effectProperty.objectReferenceValue as InventoryStatusEffectDefinition;

            if (effect != null && effect.Reapply == InventoryStatusReapplyRule.Stack && RowLayout.Shown(stacks))
            {
                Rect count = RowLayout.Right(ref rest, 30f);
                RowLayout.Label(RowLayout.Right(ref rest, 10f), "×");
                RowLayout.Int(count, stacks, 1, "Stacks applied at once.");
            }
            if (RowLayout.Shown(duration))
            {
                Rect unit = RowLayout.Right(ref rest, 44f);
                EditorGUI.BeginChangeCheck();
                Rect field = RowLayout.Right(ref rest, 36f);
                float seconds = EditorGUI.FloatField(field, new GUIContent(string.Empty, "Seconds it lasts. 0 uses the effect's own duration."), duration.floatValue);
                if (EditorGUI.EndChangeCheck()) duration.floatValue = Mathf.Max(0f, seconds);
                RowLayout.Label(unit, duration.floatValue > 0f || effect == null ? "s" :
                    effect.IsPermanent ? "(until removed)" : "(" + effect.Duration.ToString("0.#", CultureInfo.CurrentCulture) + " s)");
            }
            if (RowLayout.Shown(chance))
            {
                RowLayout.Label(RowLayout.Right(ref rest, 12f), "%");
                RowLayout.Percent(RowLayout.Right(ref rest, 36f), chance, 100f, "Chance to apply.");
            }
            RowLayout.ObjectCell<InventoryStatusEffectDefinition>(rest, effectProperty, "The status effect applied.");

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }

    /// <summary>effect or tag | %.</summary>
    [CustomPropertyDrawer(typeof(InventoryStatusResistance))]
    public sealed class RowStatusResistanceDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rest = RowLayout.Content(position, property, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            SerializedProperty percent = property.FindPropertyRelative("percent");
            SerializedProperty tag = property.FindPropertyRelative("tag");
            RowLayout.Label(RowLayout.Right(ref rest, 12f), "%");
            RowLayout.Percent(RowLayout.Right(ref rest, 36f), percent, 1f, "How much shorter the effect lasts. 100 is immunity.");

            if (RowLayout.Shown(tag))
            {
                float half = Mathf.Max(60f, (rest.width - RowLayout.Gap) * 0.5f);
                Rect tagRect = RowLayout.Right(ref rest, half);
                EditorGUI.PropertyField(tagRect, tag, GUIContent.none);
                if (string.IsNullOrEmpty(tag.stringValue) && Event.current.type == EventType.Repaint)
                    EditorStyles.centeredGreyMiniLabel.Draw(tagRect, "or a tag (Cold…)", false, false, false, false);
            }
            RowLayout.ObjectCell<InventoryStatusEffectDefinition>(rest, property.FindPropertyRelative("effect"),
                "The effect resisted. Leave empty to resist every effect with the tag.");

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }

    /// <summary>item | chance % | count min–max | qty min–max.</summary>
    [CustomPropertyDrawer(typeof(InventoryWorldSpawnEntry))]
    public sealed class RowWorldSpawnEntryDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rest = RowLayout.Content(position, property, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            RowLayout.Range(ref rest, property.FindPropertyRelative("minimumQuantity"), property.FindPropertyRelative("maximumQuantity"), 1, "qty");
            RowLayout.Range(ref rest, property.FindPropertyRelative("minimumSpawnCount"), property.FindPropertyRelative("maximumSpawnCount"), 0, "count");
            RowLayout.Label(RowLayout.Right(ref rest, 12f), "%");
            RowLayout.Percent(RowLayout.Right(ref rest, 36f), property.FindPropertyRelative("chance"), 100f, "Chance this row spawns.");
            RowLayout.ObjectCell<InventoryItemDefinition>(rest, property.FindPropertyRelative("item"), "The item spawned.");

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }

    /// <summary>item | quantity.</summary>
    [CustomPropertyDrawer(typeof(InventorySeedEntry))]
    public sealed class RowSeedEntryDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect rest = RowLayout.Content(position, property, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            Rect quantity = RowLayout.Right(ref rest, 44f);
            RowLayout.Label(RowLayout.Right(ref rest, 10f), "×");
            RowLayout.Int(quantity, property.FindPropertyRelative("quantity"), 1, "How many.");
            RowLayout.ObjectCell<InventoryItemDefinition>(rest, property.FindPropertyRelative("item"), "The item.");

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
