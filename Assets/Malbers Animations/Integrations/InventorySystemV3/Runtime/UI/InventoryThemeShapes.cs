using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>The generated shape sprites used by themed markers, trails, tallies, and focus frames.</summary>
    public enum InventoryThemeShape
    {
        DiamondFilled,
        DiamondOutline,
        DiamondDashed,
        DiamondCheck,
        Chevron,
        DottedLine,
        Pill,
        FocusFrame,
        // Appended: never reorder.
        /// <summary>Two chain links: marks a card whose item is a pair covering more than one slot.</summary>
        Link
    }

    /// <summary>
    /// Pure geometry for the themed shape sprites. Each shape is a coverage test over normalised UV space
    /// (0..1 on both axes, v up); textures are white with alpha equal to the supersampled coverage so the
    /// sprite can be tinted by an Image colour.
    /// </summary>
    public static class InventoryThemeShapes
    {
        public const float DiamondRadius = 0.47f;
        public const float OutlineThickness = 0.155f;
        public const int DashCount = 7;

        /// <summary>Texture width and height, in pixels, for a shape.</summary>
        public static Vector2Int GetSize(InventoryThemeShape shape)
        {
            switch (shape)
            {
                case InventoryThemeShape.Chevron: return new Vector2Int(32, 32);
                case InventoryThemeShape.DottedLine: return new Vector2Int(4, 12);
                case InventoryThemeShape.Pill: return new Vector2Int(40, 40);
                case InventoryThemeShape.FocusFrame: return new Vector2Int(16, 16);
                default: return new Vector2Int(64, 64);
            }
        }

        /// <summary>Nine-slice border (left, bottom, right, top) in pixels; zero for unsliced shapes.</summary>
        public static Vector4 GetBorder(InventoryThemeShape shape)
        {
            switch (shape)
            {
                case InventoryThemeShape.Pill: return new Vector4(19f, 19f, 19f, 19f);
                case InventoryThemeShape.FocusFrame: return new Vector4(4f, 4f, 4f, 4f);
                default: return Vector4.zero;
            }
        }

        /// <summary>True when the texture should repeat (tiled Images) rather than clamp.</summary>
        public static bool Repeats(InventoryThemeShape shape) => shape == InventoryThemeShape.DottedLine;

        /// <summary>Whether a UV point lies inside the shape.</summary>
        public static bool Contains(InventoryThemeShape shape, float u, float v)
        {
            float l1 = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
            switch (shape)
            {
                case InventoryThemeShape.DiamondFilled:
                    return l1 <= DiamondRadius;
                case InventoryThemeShape.DiamondOutline:
                    return l1 <= DiamondRadius && l1 >= DiamondRadius - OutlineThickness;
                case InventoryThemeShape.DiamondDashed:
                {
                    if (l1 > DiamondRadius || l1 < DiamondRadius - 0.8f * OutlineThickness) return false;
                    float along = (Mathf.Abs(u - 0.5f) - Mathf.Abs(v - 0.5f)) / DiamondRadius;
                    return Mathf.FloorToInt((along + 1f) * 0.5f * DashCount) % 2 == 0;
                }
                case InventoryThemeShape.DiamondCheck:
                    return l1 <= DiamondRadius &&
                           SegmentDistance(u, v, 0.29f, 0.50f, 0.44f, 0.35f) > 0.06f &&
                           SegmentDistance(u, v, 0.44f, 0.35f, 0.71f, 0.64f) > 0.06f;
                case InventoryThemeShape.Chevron:
                    return u >= 0.3f && v >= 0.15f + (u - 0.3f) * 0.7f && v <= 0.85f - (u - 0.3f) * 0.7f;
                case InventoryThemeShape.DottedLine:
                    return v >= 7f / 12f;
                case InventoryThemeShape.Pill:
                {
                    float dx = u - 0.5f, dy = v - 0.5f;
                    return dx * dx + dy * dy <= 0.49f * 0.49f;
                }
                case InventoryThemeShape.FocusFrame:
                    return u < 0.25f || u > 0.75f || v < 0.25f || v > 0.75f;
                case InventoryThemeShape.Link:
                {
                    // Two rounded links on the diagonal, each a capsule outline, overlapping in the middle.
                    float d1 = SegmentDistance(u, v, 0.21f, 0.21f, 0.43f, 0.43f);
                    float d2 = SegmentDistance(u, v, 0.57f, 0.57f, 0.79f, 0.79f);
                    const float radius = 0.15f, half = 0.045f;
                    return Mathf.Abs(d1 - radius) <= half || Mathf.Abs(d2 - radius) <= half;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, null);
            }
        }

        /// <summary>Alpha coverage of one pixel, sampled on an n-by-n grid inside the pixel.</summary>
        public static float Coverage(InventoryThemeShape shape, int x, int y, int width, int height, int samples = 4)
        {
            int inside = 0;
            for (int sy = 0; sy < samples; sy++)
            for (int sx = 0; sx < samples; sx++)
            {
                float u = (x + (sx + 0.5f) / samples) / width;
                float v = (y + (sy + 0.5f) / samples) / height;
                if (Contains(shape, u, v)) inside++;
            }

            return inside / (float)(samples * samples);
        }

        /// <summary>RGBA32 pixels (white, alpha = coverage), bottom row first as Texture2D expects.</summary>
        public static Color32[] Rasterize(InventoryThemeShape shape)
        {
            Vector2Int size = GetSize(shape);
            var pixels = new Color32[size.x * size.y];
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                byte alpha = (byte)Mathf.RoundToInt(Coverage(shape, x, y, size.x, size.y) * 255f);
                pixels[y * size.x + x] = new Color32(255, 255, 255, alpha);
            }

            return pixels;
        }

        /// <summary>
        /// Builds a sprite in memory. Used as a fallback when a theme has no authored sprite for the shape.
        /// </summary>
        public static Sprite CreateRuntimeSprite(InventoryThemeShape shape)
        {
            Vector2Int size = GetSize(shape);
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                name = "Inventory Theme " + shape,
                wrapMode = Repeats(shape) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(Rasterize(shape));
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size.x, size.y), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, GetBorder(shape));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + t * abx), dy = py - (ay + t * aby);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
