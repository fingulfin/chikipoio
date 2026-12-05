// Last Change: 10/27/2026 1:06pm
using System;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MalbersAnimations
{
    public class MinMaxRangeAttribute : Attribute
    {
        public MinMaxRangeAttribute(float min, float max)
        {
            Min = min;
            Max = max;
        }

        public float Min { get; private set; }
        public float Max { get; private set; }

    }

    [System.AttributeUsage(System.AttributeTargets.Field, Inherited = true, AllowMultiple = true)]
    public sealed class LineAttribute : Attribute
    {
        public readonly float height;

        public LineAttribute()
        {
            // By default uses 8 pixels which corresponds to EditorGUILayout.Space()
            // which reserves 6 pixels, plus the usual 2 pixels caused by the neighboring margin.
            // (Why not 2 pixels for margin both below and above?
            // Because one of those is already accounted for when the space is not there.)
            this.height = 8;
        }

        public LineAttribute(float height) { this.height = height; }
    }

#if UNITY_EDITOR
    [CustomPropertyDrawer(typeof(RangedFloat), true)]
    public class RangedFloatDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            position = EditorGUI.PrefixLabel(position, label);

            SerializedProperty minProp = property.FindPropertyRelative("minValue");
            SerializedProperty maxProp = property.FindPropertyRelative("maxValue");


            // Store old indent level and set it to 0, the PrefixLabel takes care of it
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            var ranges = (MinMaxRangeAttribute[])fieldInfo.GetCustomAttributes(typeof(MinMaxRangeAttribute), true);

            if (ranges.Length > 0)
            {
                float rangeMin = ranges[0].Min;
                float rangeMax = ranges[0].Max;
                const float rangeBoundsLabelWidth = 35;

                var minRect = new Rect(position);
                minRect.width = rangeBoundsLabelWidth;

                minProp.floatValue = EditorGUI.FloatField(minRect, GUIContent.none, minProp.floatValue);

                // GUI.Label(rangeBoundsLabel1Rect, new GUIContent(minValue.ToString("F2")));
                position.xMin += rangeBoundsLabelWidth + 3;

                var rangeBoundsLabel2Rect = new Rect(position);
                rangeBoundsLabel2Rect.xMin = rangeBoundsLabel2Rect.xMax - rangeBoundsLabelWidth;
                maxProp.floatValue = EditorGUI.FloatField(rangeBoundsLabel2Rect, GUIContent.none, maxProp.floatValue);

                float minValue = minProp.floatValue;
                float maxValue = maxProp.floatValue;


                // GUI.Label(rangeBoundsLabel2Rect, new GUIContent(maxValue.ToString("F2")));
                position.xMax -= rangeBoundsLabelWidth + 3;

                EditorGUI.BeginChangeCheck();


                EditorGUI.MinMaxSlider(position, ref minValue, ref maxValue, rangeMin, rangeMax);
                if (EditorGUI.EndChangeCheck())
                {
                    minProp.floatValue = (float)Mathf.Round(minValue * 100f) / 100f; ;
                    maxProp.floatValue = (float)Mathf.Round(maxValue * 100f) / 100f; ;
                }
            }
            else
            {
                var half = position.width / 2;
                var minRect = new Rect(position);
                minRect.width = half - 4;
                var MaxRect = new Rect(position);
                MaxRect.x += half;
                MaxRect.width = half;

                EditorGUIUtility.labelWidth = 28;
                minProp.floatValue = EditorGUI.FloatField(minRect, new GUIContent("Min"), minProp.floatValue);
                EditorGUIUtility.labelWidth = 30;
                maxProp.floatValue = EditorGUI.FloatField(MaxRect, new GUIContent("Max"), maxProp.floatValue);
                EditorGUIUtility.labelWidth = 0;

                if (maxProp.floatValue < minProp.floatValue) { maxProp.floatValue = minProp.floatValue; } //Do not allow Min to surpass max
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(RangedInt), true)]
    public class RangedIntDrawer : PropertyDrawer
    {
        /// <summary> Draws a RangedInt as a Min/Max slider when it has a [MinMaxRange] attribute, or as two Int fields </summary>
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            label = EditorGUI.BeginProperty(position, label, property);
            position = EditorGUI.PrefixLabel(position, label);

            SerializedProperty minProp = property.FindPropertyRelative("minValue");
            SerializedProperty maxProp = property.FindPropertyRelative("maxValue");

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            var ranges = (MinMaxRangeAttribute[])fieldInfo.GetCustomAttributes(typeof(MinMaxRangeAttribute), true);

            if (ranges.Length > 0)
            {
                int rangeMin = Mathf.RoundToInt(ranges[0].Min);
                int rangeMax = Mathf.RoundToInt(ranges[0].Max);
                const float rangeBoundsLabelWidth = 35;

                var minRect = new Rect(position) { width = rangeBoundsLabelWidth };
                minProp.intValue = EditorGUI.IntField(minRect, GUIContent.none, minProp.intValue);

                position.xMin += rangeBoundsLabelWidth + 3;

                var maxRect = new Rect(position);
                maxRect.xMin = maxRect.xMax - rangeBoundsLabelWidth;
                maxProp.intValue = EditorGUI.IntField(maxRect, GUIContent.none, maxProp.intValue);

                float minValue = minProp.intValue;
                float maxValue = maxProp.intValue;

                position.xMax -= rangeBoundsLabelWidth + 3;

                using (var cc = new EditorGUI.ChangeCheckScope())
                {
                    EditorGUI.MinMaxSlider(position, ref minValue, ref maxValue, rangeMin, rangeMax);
                    if (cc.changed)
                    {
                        minProp.intValue = Mathf.RoundToInt(minValue);
                        maxProp.intValue = Mathf.RoundToInt(maxValue);
                    }
                }
            }
            else
            {
                var half = position.width / 2;
                var minRect = new Rect(position) { width = half - 4 };
                var maxRect = new Rect(position);
                maxRect.x += half;
                maxRect.width = half;

                EditorGUIUtility.labelWidth = 28;
                minProp.intValue = EditorGUI.IntField(minRect, new GUIContent("Min"), minProp.intValue);
                EditorGUIUtility.labelWidth = 30;
                maxProp.intValue = EditorGUI.IntField(maxRect, new GUIContent("Max"), maxProp.intValue);
                EditorGUIUtility.labelWidth = 0;
            }

            if (maxProp.intValue < minProp.intValue) maxProp.intValue = minProp.intValue; //Do not allow Min to surpass max

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
#endif
}