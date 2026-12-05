using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Role of a kit button, which decides its fill, outline, and label colours.</summary>
    public enum InventoryKitButtonRole
    {
        /// <summary>Gold fill, dark label. One per context.</summary>
        Primary,
        /// <summary>Slate fill, light label.</summary>
        Secondary,
        /// <summary>Slate fill with a loss outline and a pale loss label.</summary>
        Destructive,
        /// <summary>No fill, a rule outline.</summary>
        Ghost,
        /// <summary>No fill and no outline; lifts on hover. Used for header tabs and rows.</summary>
        Quiet
    }

    /// <summary>
    /// Builders for the QuestForge-style runtime UI, in 1920×1080 reference units. Every builder takes its colours, font,
    /// and sizes from an <see cref="InventoryUITheme"/>, adds localisation to static text, adds accessibility and a stable
    /// <see cref="InventoryUIAnchor"/> to interactive controls, and returns a typed view so no caller searches the hierarchy.
    /// Builders work at edit time (to bake prefabs) and at runtime.
    /// </summary>
    public static partial class InventoryUIKit
    {
        public const float Radius = 4f;
        public const float StripeWidth = 5f;
        public const float HeaderHeight = 84f;
        public const float PromptStripHeight = 58f;

        // ─── Hierarchy primitives ──────────────────────────────────────────────────────────────────────────────────

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static Image Img(GameObject target, InventoryPaletteColor color, bool raycast = false)
        {
            Image image = target.GetComponent<Image>();
            if (image == null) image = target.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            Tag(image, color);
            return image;
        }

        /// <summary>
        /// Marks <paramref name="graphic"/> with the theme role of <paramref name="color"/>, so it follows theme changes. A
        /// plain colour clears an earlier role. Returns the graphic.
        /// </summary>
        public static T Tag<T>(T graphic, InventoryPaletteColor color) where T : Graphic
        {
            if (graphic == null) return graphic;
            InventoryThemedColor themed = graphic.GetComponent<InventoryThemedColor>();
            if (!color.IsThemed)
            {
                if (themed != null) themed.Configure(InventoryThemeColor.None);
                return graphic;
            }
            if (themed == null) themed = graphic.gameObject.AddComponent<InventoryThemedColor>();
            themed.Configure(color);
            return graphic;
        }

        /// <summary>Sets <paramref name="graphic"/>'s colour and its theme role together.</summary>
        public static void SetColor(Graphic graphic, InventoryPaletteColor color)
        {
            if (graphic == null) return;
            graphic.color = color;
            Tag(graphic, color);
        }

        /// <summary>An image with the theme's rounded shape, sliced so corners stay crisp at any size.</summary>
        public static Image Panel(GameObject target, InventoryPaletteColor color, InventoryUITheme theme, bool raycast = false)
        {
            Image image = Img(target, color, raycast);
            Sprite rounded = theme != null ? theme.SlotBackground : null;
            if (rounded != null && rounded.border != Vector4.zero)
            {
                image.sprite = rounded;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        /// <summary>A 1px (or <paramref name="thickness"/>) outline drawn with the theme's focus-frame sprite.</summary>
        public static Image Outline(Transform parent, string name, InventoryPaletteColor color, InventoryUITheme theme, float inset = 0f)
        {
            RectTransform rect = Rect(name, parent);
            Anchor(rect, Vector2.zero, Vector2.one, new Vector2(inset, inset), new Vector2(-inset, -inset));
            Image image = Img(rect.gameObject, color);
            Sprite frame = theme != null ? theme.FocusFrame : null;
            if (frame == null) frame = ShapeSprite(InventoryThemeShape.FocusFrame);
            image.sprite = frame;
            image.type = Image.Type.Sliced;
            image.fillCenter = false;
            return image;
        }

        public static void Rule(Transform parent, InventoryUITheme theme, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rule = Rect("Rule", parent);
            Anchor(rule, anchorMin, anchorMax, offsetMin, offsetMax);
            Img(rule.gameObject, P.Rule(theme));
        }

        /// <summary>A vertical rule filling the parent's height at <paramref name="x"/> from the left.</summary>
        public static void VerticalRule(Transform parent, InventoryUITheme theme, float x, float top = 0f, float bottom = 0f) =>
            Rule(parent, theme, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(x, bottom), new Vector2(x + 1f, -top));

        public static TMP_Text Text(Transform parent, string name, float size, InventoryPaletteColor color, InventoryUITheme theme,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false)
        {
            RectTransform rect = Rect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (theme != null && theme.FontAsset != null) text.font = theme.FontAsset;
            text.fontSize = size;
            text.color = color;
            Tag(text, color);
            text.alignment = alignment;
            text.fontStyle = bold ? FontStyles.Bold | FontStyles.Italic : FontStyles.Italic;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            // Overflow by default: TMP's Ellipsis also hides a line that is taller than its rect. Use Truncate where a
            // label has room for its line height but may run long.
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        /// <summary>Ends a long single line with an ellipsis. The rect must be at least 1.3× the font size tall.</summary>
        public static TMP_Text Truncate(TMP_Text text)
        {
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        /// <summary>Static text bound to a localisation key.</summary>
        public static TMP_Text Label(Transform parent, string name, string key, string fallback, float size, InventoryPaletteColor color,
            InventoryUITheme theme, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false)
        {
            TMP_Text text = Text(parent, name, size, color, theme, alignment, bold);
            text.text = fallback;
            Localize(text, key, fallback);
            return text;
        }

        /// <summary>Small uppercase, letter-spaced label. The casing is a font style, so localised text keeps its own case.</summary>
        public static TMP_Text Eyebrow(Transform parent, string name, string key, string fallback, InventoryUITheme theme)
        {
            TMP_Text text = Label(parent, name, key, fallback, Size(theme, s => s.eyebrow), P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            text.characterSpacing = theme != null ? theme.TypeScale.eyebrowSpacing * 0.5f : 14f;
            return text;
        }

        public static InventoryLocalizedText Localize(TMP_Text text, string key, string fallback)
        {
            if (text == null || string.IsNullOrEmpty(key)) return null;
            InventoryLocalizedText localized = text.GetComponent<InventoryLocalizedText>();
            if (localized == null) localized = text.gameObject.AddComponent<InventoryLocalizedText>();
            localized.Configure(text, key, fallback);
            return localized;
        }

        /// <summary>Gives <paramref name="target"/> a stable anchor ID.</summary>
        public static T Id<T>(T target, string id) where T : Component
        {
            if (target == null || string.IsNullOrEmpty(id)) return target;
            InventoryUIAnchor anchor = target.GetComponent<InventoryUIAnchor>();
            if (anchor == null) anchor = target.gameObject.AddComponent<InventoryUIAnchor>();
            anchor.SetId(id);
            return target;
        }

        /// <summary>Adds the accessibility node every interactive control carries.</summary>
        public static void Accessible(Selectable control, string semanticId, TMP_Text label, string fallback)
        {
            if (control == null) return;
            InventoryAccessibilityNode node = control.GetComponent<InventoryAccessibilityNode>();
            if (node == null) node = control.gameObject.AddComponent<InventoryAccessibilityNode>();
            node.Configure(semanticId, label, fallback);
        }

        // ─── Layout helpers ────────────────────────────────────────────────────────────────────────────────────────

        public static void Stretch(RectTransform rect) => Anchor(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        /// <summary>Places a fixed-size rect at <paramref name="position"/> from an anchor point.</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>A rect inset from the parent's top-left corner, stretching to its right and bottom edges.</summary>
        public static void Inset(RectTransform rect, float left, float top, float right, float bottom) =>
            Anchor(rect, Vector2.zero, Vector2.one, new Vector2(left, bottom), new Vector2(-right, -top));

        public static LayoutElement Fixed(GameObject target, float width, float height)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.AddComponent<LayoutElement>();
            if (width >= 0f) element.preferredWidth = element.minWidth = width;
            if (height >= 0f) element.preferredHeight = element.minHeight = height;
            return element;
        }

        public static HorizontalLayoutGroup Row(GameObject target, float spacing, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var layout = target.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return layout;
        }

        public static VerticalLayoutGroup Column(GameObject target, float spacing, bool expandWidth = true)
        {
            var layout = target.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = expandWidth;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static GridLayoutGroup Grid(GameObject target, float cell, float gap, int columns)
        {
            var grid = target.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cell, cell);
            grid.spacing = new Vector2(gap, gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            return grid;
        }

        // ─── Theme values ──────────────────────────────────────────────────────────────────────────────────────────

        public static float Size(InventoryUITheme theme, Func<InventoryThemeTypeScale, float> pick) =>
            theme != null ? pick(theme.TypeScale) : pick(new InventoryThemeTypeScale());

        /// <summary>Diamond marker sprite: filled means done or equipped, outline means empty, dashed means locked.</summary>
        public static Sprite Diamond(InventoryUITheme theme, InventoryThemeShape shape)
        {
            Sprite sprite = null;
            if (theme != null)
            {
                switch (shape)
                {
                    case InventoryThemeShape.DiamondFilled: sprite = theme.DiamondFilled; break;
                    case InventoryThemeShape.DiamondOutline: sprite = theme.DiamondOutline; break;
                    case InventoryThemeShape.DiamondDashed: sprite = theme.DiamondDashed; break;
                    case InventoryThemeShape.DiamondCheck: sprite = theme.DiamondCheck; break;
                    case InventoryThemeShape.Pill: sprite = theme.Pill; break;
                    case InventoryThemeShape.Chevron: sprite = theme.Chevron; break;
                }
            }
            return sprite != null ? sprite : ShapeSprite(shape);
        }

        /// <summary>A button's ColorTint block. Graphics are drawn at their final colour and tinted white; hover lifts them.</summary>
        public static ColorBlock TintColors(InventoryUITheme theme, bool transparent = false)
        {
            Color hover = transparent ? (Color)P.WithAlpha(P.Lift(theme), 0.7f) : LiftTint(theme);
            // Transparent rest is the hover colour at zero alpha: the tint fades RGB too, so clear white flashed pale grey.
            Color clear = new Color(hover.r, hover.g, hover.b, 0f);
            return new ColorBlock
            {
                normalColor = transparent ? clear : Color.white,
                highlightedColor = hover,
                pressedColor = hover,
                selectedColor = hover,
                disabledColor = transparent ? clear : new Color(1f, 1f, 1f, 0.35f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
        }

        /// <summary>Multiplier that turns a Slate graphic into Lift, so hover and selection lift rows and cells.</summary>
        public static Color LiftTint(InventoryUITheme theme)
        {
            Color slate = P.Slate(theme), lift = P.Lift(theme);
            return new Color(Ratio(lift.r, slate.r), Ratio(lift.g, slate.g), Ratio(lift.b, slate.b), 1f);
        }

        private static readonly System.Collections.Generic.Dictionary<InventoryThemeShape, Sprite> RuntimeShapes =
            new System.Collections.Generic.Dictionary<InventoryThemeShape, Sprite>();

        /// <summary>A generated shape sprite, cached, for builders that run without a themed sprite.</summary>
        public static Sprite ShapeSprite(InventoryThemeShape shape)
        {
            if (!RuntimeShapes.TryGetValue(shape, out Sprite sprite) || sprite == null)
                RuntimeShapes[shape] = sprite = InventoryThemeShapes.CreateRuntimeSprite(shape);
            return sprite;
        }

        private static float Ratio(float a, float b) => b <= 0.0001f ? 1f : Mathf.Min(4f, a / b);
    }
}
