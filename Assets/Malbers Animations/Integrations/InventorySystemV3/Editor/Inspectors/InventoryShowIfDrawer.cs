using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Evaluates <see cref="InventoryShowIfAttribute"/> for a serialized property.</summary>
    public static class InventoryShowIf
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Dictionary<(Type, string), FieldInfo> fieldCache = new Dictionary<(Type, string), FieldInfo>();

        /// <summary>False when a show-if rule on the property's field fails. <paramref name="greyed"/> is set for Grey rules.</summary>
        public static bool IsShown(SerializedProperty property, out bool greyed)
        {
            greyed = false;
            FieldInfo field = FieldOf(property);
            if (field == null) return true;
            return IsShown(property, field.GetCustomAttributes<InventoryShowIfAttribute>(true), out greyed);
        }

        public static bool IsShown(SerializedProperty property, IEnumerable<InventoryShowIfAttribute> rules, out bool greyed)
        {
            greyed = false;
            foreach (InventoryShowIfAttribute rule in rules)
            {
                if (Passes(rule, SourceOf(property, rule.Source))) continue;
                if (!rule.Grey) return false;
                greyed = true;
            }
            return true;
        }

        /// <summary>The sibling property called <paramref name="name"/>, next to <paramref name="property"/> (list elements count as their list).</summary>
        public static SerializedProperty SourceOf(SerializedProperty property, string name)
        {
            string path = property.propertyPath;
            while (path.EndsWith("]"))
            {
                int array = path.LastIndexOf(".Array.data[", StringComparison.Ordinal);
                if (array < 0) break;
                path = path.Substring(0, array);
            }
            int dot = path.LastIndexOf('.');
            string sourcePath = dot >= 0 ? path.Substring(0, dot + 1) + name : name;
            return property.serializedObject.FindProperty(sourcePath);
        }

        public static bool Passes(InventoryShowIfAttribute rule, SerializedProperty source)
        {
            if (source == null) return true;
            bool result = rule.Values.Length > 0 ? rule.Values.Contains(IntOf(source)) : IsSet(source) == (rule.When == InventoryShowWhen.Set);
            return rule.Not ? !result : result;
        }

        /// <summary>True for an on bool, an assigned object, text, a number above zero, a non-empty list or a non-zero enum.</summary>
        public static bool IsSet(SerializedProperty source)
        {
            if (source.isArray && source.propertyType != SerializedPropertyType.String) return source.arraySize > 0;
            switch (source.propertyType)
            {
                case SerializedPropertyType.Boolean: return source.boolValue;
                case SerializedPropertyType.ObjectReference: return source.objectReferenceValue != null;
                case SerializedPropertyType.ExposedReference: return source.exposedReferenceValue != null;
                case SerializedPropertyType.ManagedReference: return source.managedReferenceValue != null;
                case SerializedPropertyType.String: return !string.IsNullOrWhiteSpace(source.stringValue);
                case SerializedPropertyType.Integer: return source.longValue > 0;
                case SerializedPropertyType.Float: return source.doubleValue > 0;
                case SerializedPropertyType.Enum: return source.intValue != 0;
                default: return true;
            }
        }

        private static int IntOf(SerializedProperty source)
        {
            switch (source.propertyType)
            {
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.Integer: return source.intValue;
                case SerializedPropertyType.Boolean: return source.boolValue ? 1 : 0;
                default: return int.MinValue;
            }
        }

        /// <summary>The C# field behind a property, following nested classes and list elements.</summary>
        public static FieldInfo FieldOf(SerializedProperty property)
        {
            if (property?.serializedObject?.targetObject == null) return null;
            Type type = property.serializedObject.targetObject.GetType();
            FieldInfo field = null;
            string[] parts = property.propertyPath.Replace(".Array.data[", "[").Split('.');
            foreach (string part in parts)
            {
                string name = part;
                int bracket = name.IndexOf('[');
                if (bracket >= 0) name = name.Substring(0, bracket);
                field = Find(type, name);
                if (field == null) return null;
                type = field.FieldType;
                if (bracket >= 0) type = ElementType(type);
            }
            return field;
        }

        private static Type ElementType(Type type)
        {
            if (type.IsArray) return type.GetElementType();
            if (type.IsGenericType) return type.GetGenericArguments()[0];
            return type;
        }

        private static FieldInfo Find(Type type, string name)
        {
            if (fieldCache.TryGetValue((type, name), out FieldInfo cached)) return cached;
            FieldInfo found = null;
            for (Type current = type; current != null && found == null; current = current.BaseType)
                found = current.GetField(name, Fields | BindingFlags.DeclaredOnly);
            fieldCache[(type, name)] = found;
            return found;
        }
    }

    /// <summary>
    /// Hides (or greys) a field whose <see cref="InventoryShowIfAttribute"/> rules fail. Because Unity uses one drawer per
    /// field, this drawer also keeps the field's [Range], [Min] and [TextArea] behaviour.
    /// </summary>
    [CustomPropertyDrawer(typeof(InventoryShowIfAttribute))]
    public sealed class InventoryShowIfDrawer : PropertyDrawer
    {
        private InventoryShowIfAttribute[] rules;
        private InventoryShowIfAttribute[] Rules => rules ??= fieldInfo.GetCustomAttributes<InventoryShowIfAttribute>(true).ToArray();

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!InventoryShowIf.IsShown(property, Rules, out _)) return -EditorGUIUtility.standardVerticalSpacing;
            var area = fieldInfo.GetCustomAttribute<TextAreaAttribute>();
            if (area != null && property.propertyType == SerializedPropertyType.String)
                return EditorGUIUtility.singleLineHeight * (1 + Mathf.Max(area.minLines, 2)) + 2f;
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (!InventoryShowIf.IsShown(property, Rules, out bool greyed)) return;
            using (new EditorGUI.DisabledScope(greyed))
            {
                var range = fieldInfo.GetCustomAttribute<RangeAttribute>();
                var min = fieldInfo.GetCustomAttribute<MinAttribute>();
                var area = fieldInfo.GetCustomAttribute<TextAreaAttribute>();
                if (range != null && property.propertyType == SerializedPropertyType.Float)
                    EditorGUI.Slider(position, property, range.min, range.max, label);
                else if (range != null && property.propertyType == SerializedPropertyType.Integer)
                    EditorGUI.IntSlider(position, property, (int)range.min, (int)range.max, label);
                else if (area != null && property.propertyType == SerializedPropertyType.String)
                {
                    Rect line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
                    EditorGUI.LabelField(line, label);
                    Rect box = new Rect(position.x, line.yMax + 2f, position.width, position.height - line.height - 2f);
                    EditorGUI.BeginChangeCheck();
                    string text = EditorGUI.TextArea(box, property.stringValue, EditorStyles.textArea);
                    if (EditorGUI.EndChangeCheck()) property.stringValue = text;
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUI.PropertyField(position, property, label, true);
                    if (EditorGUI.EndChangeCheck() && min != null) Clamp(property, min.min);
                }
            }
        }

        private static void Clamp(SerializedProperty property, float minimum)
        {
            if (property.propertyType == SerializedPropertyType.Float) property.floatValue = Mathf.Max(minimum, property.floatValue);
            else if (property.propertyType == SerializedPropertyType.Integer) property.longValue = Math.Max((long)minimum, property.longValue);
        }
    }
}
