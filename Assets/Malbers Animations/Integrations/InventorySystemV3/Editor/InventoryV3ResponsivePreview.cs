using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3ResponsivePreviewProfile
    {
        Desktop16x9,
        Laptop16x10,
        Ultrawide21x9,
        Tablet4x3,
        MobileNotched
    }

    public readonly struct InventoryV3ResponsivePreviewReport
    {
        public InventoryV3ResponsivePreviewReport(
            string label,
            Vector2Int resolution,
            Rect safeArea,
            float primaryScale,
            IReadOnlyList<float> featureScales,
            string summary)
        {
            Label = label;
            Resolution = resolution;
            SafeArea = safeArea;
            PrimaryScale = primaryScale;
            FeatureScales = featureScales ?? Array.Empty<float>();
            Summary = summary ?? string.Empty;
        }

        public string Label { get; }
        public Vector2Int Resolution { get; }
        public Rect SafeArea { get; }
        public float PrimaryScale { get; }
        public IReadOnlyList<float> FeatureScales { get; }
        public string Summary { get; }
    }

    /// <summary>
    /// Calculates representative responsive-layout results without changing scene or prefab state.
    /// This is intentionally editor-only: previewing a device must never rewrite authored transforms.
    /// </summary>
    public static class InventoryV3ResponsivePreviewService
    {
        public static InventoryV3ResponsivePreviewReport Calculate(
            InventoryResponsiveLayout layout,
            InventoryV3ResponsivePreviewProfile profile)
        {
            GetProfile(profile, out string label, out Vector2Int resolution, out Rect safeArea);
            if (layout == null)
                return new InventoryV3ResponsivePreviewReport(label, resolution, safeArea, 0f, Array.Empty<float>(),
                    "Select or create an Inventory V3 production Canvas to preview its responsive layout.");

            var serialized = new SerializedObject(layout);
            float horizontalMargin = Mathf.Max(0f, serialized.FindProperty("horizontalMargin").floatValue);
            float verticalMargin = Mathf.Max(0f, serialized.FindProperty("verticalMargin").floatValue);
            float bottomReserve = Mathf.Max(0f, serialized.FindProperty("primaryBottomReserve").floatValue);
            RectTransform primary = serialized.FindProperty("primaryWindow").objectReferenceValue as RectTransform;
            SerializedProperty windows = serialized.FindProperty("featureWindows");

            Vector2 safeSize = safeArea.size;
            Vector2 primaryArea = new Vector2(
                Mathf.Max(1f, safeSize.x - horizontalMargin * 2f),
                Mathf.Max(1f, safeSize.y - verticalMargin * 2f - bottomReserve));
            Vector2 featureArea = new Vector2(
                Mathf.Max(1f, safeSize.x - horizontalMargin * 2f),
                Mathf.Max(1f, safeSize.y - verticalMargin * 2f));

            float primaryScale = ScaleFor(primary, primaryArea);
            var featureScales = new List<float>(windows.arraySize);
            for (int i = 0; i < windows.arraySize; i++)
                featureScales.Add(ScaleFor(windows.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform, featureArea));

            int constrained = featureScales.FindAll(value => value > 0f && value < 0.999f).Count;
            string scaleText = primaryScale <= 0f ? "not configured" : $"{primaryScale * 100f:0}%";
            string summary = $"Primary window: {scaleText}. {constrained} of {featureScales.Count} feature windows scale below authored size. " +
                             "This preview is calculated only; no RectTransform, prefab, scene, or runtime state is changed.";
            return new InventoryV3ResponsivePreviewReport(label, resolution, safeArea, primaryScale, featureScales, summary);
        }

        private static float ScaleFor(RectTransform target, Vector2 available)
        {
            if (target == null) return 0f;
            Vector2 designed = target.rect.size;
            if (designed.x <= 0f || designed.y <= 0f) return 0f;
            return Mathf.Clamp01(Mathf.Min(available.x / designed.x, available.y / designed.y));
        }

        private static void GetProfile(
            InventoryV3ResponsivePreviewProfile profile,
            out string label,
            out Vector2Int resolution,
            out Rect safeArea)
        {
            switch (profile)
            {
                case InventoryV3ResponsivePreviewProfile.Laptop16x10:
                    label = "Laptop 16:10"; resolution = new Vector2Int(1440, 900); safeArea = new Rect(0, 0, 1440, 900); return;
                case InventoryV3ResponsivePreviewProfile.Ultrawide21x9:
                    label = "Ultrawide 21:9"; resolution = new Vector2Int(2560, 1080); safeArea = new Rect(0, 0, 2560, 1080); return;
                case InventoryV3ResponsivePreviewProfile.Tablet4x3:
                    label = "Tablet 4:3"; resolution = new Vector2Int(2048, 1536); safeArea = new Rect(0, 0, 2048, 1536); return;
                case InventoryV3ResponsivePreviewProfile.MobileNotched:
                    label = "Mobile notched 19.5:9"; resolution = new Vector2Int(2532, 1170); safeArea = new Rect(132, 54, 2268, 1062); return;
                default:
                    label = "Desktop 16:9"; resolution = new Vector2Int(1920, 1080); safeArea = new Rect(0, 0, 1920, 1080); return;
            }
        }
    }
}
