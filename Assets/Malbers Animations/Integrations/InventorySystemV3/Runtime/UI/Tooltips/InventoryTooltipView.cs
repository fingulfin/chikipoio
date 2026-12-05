using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The tooltip panel: an accent line, a header (icon, title, subtitle), pooled lines, a note and a footer of prompts.
    /// Built once with the UI kit by <see cref="Build"/>; every graphic carries a palette role.
    /// </summary>
    [InventoryDescription("The tooltip panel drawn by the tooltip presenter")]
    [DisallowMultipleComponent]
    public sealed class InventoryTooltipView : MonoBehaviour, IInventoryThemeable
    {
        public const float Padding = 16f;
        public const float IconSize = 48f;
        public const float TitleSize = 23f;
        public const float SubtitleSize = 16f;
        public const float LineSize = 18f;
        public const float FooterSize = 15f;

        public RectTransform root;
        public CanvasGroup group;
        public Image panel;
        public Image accentBar;
        public RectTransform header;
        public Image iconFrame;
        public Image icon;
        public TMP_Text title;
        public TMP_Text subtitle;
        public RectTransform body;
        public TMP_Text note;
        public RectTransform footer;
        public TMP_Text footerText;
        public InventoryUITheme theme;

        private readonly List<LineView> pool = new List<LineView>();
        private readonly List<InventoryTooltipContent.Line> visible = new List<InventoryTooltipContent.Line>();
        private readonly StringBuilder builder = new StringBuilder(128);

        private sealed class LineView
        {
            public RectTransform root;
            public Image mark;
            public TMP_Text label;
            public TMP_Text value;
            public RectTransform meter;
            public Image meterFill;
            public Image rule;
            public LayoutElement layout;
        }

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        /// <summary>Shows <paramref name="content"/>; lines marked More only when <paramref name="extended"/>.</summary>
        public void Bind(InventoryTooltipContent content, bool extended, bool showFooter, string moreKey, float width)
        {
            root.sizeDelta = new Vector2(width, root.sizeDelta.y);
            InventoryPaletteColor accent = content.Accent ?? P.Accent(theme);
            InventoryUIKit.SetColor(accentBar, accent);

            bool hasHeader = !string.IsNullOrEmpty(content.Title);
            header.gameObject.SetActive(hasHeader);
            if (hasHeader)
            {
                title.text = content.Title;
                InventoryUIKit.SetColor(title, content.TitleColor ?? (content.Accent.HasValue ? accent : P.Text(theme)));
                subtitle.text = content.Subtitle ?? string.Empty;
                subtitle.gameObject.SetActive(!string.IsNullOrEmpty(content.Subtitle));
                bool hasIcon = content.Icon != null;
                iconFrame.gameObject.SetActive(hasIcon);
                if (hasIcon)
                {
                    icon.sprite = content.Icon;
                    icon.color = content.IconTint;
                    InventoryUIKit.SetColor(iconFrame, P.WithAlpha(accent, 0.18f));
                }
            }

            content.Visible(extended, visible);
            body.gameObject.SetActive(visible.Count > 0);
            for (int i = 0; i < visible.Count; i++) BindLine(Line(i), visible[i]);
            for (int i = visible.Count; i < pool.Count; i++) pool[i].root.gameObject.SetActive(false);

            note.gameObject.SetActive(!string.IsNullOrWhiteSpace(content.Note));
            if (note.gameObject.activeSelf) note.text = content.Note;

            builder.Clear();
            if (showFooter)
            {
                InventoryPaletteColor keyColor = P.Text(theme);
                foreach (InventoryTooltipContent.Prompt prompt in content.Prompts)
                {
                    if (prompt.LessOnly && extended) continue;
                    AppendPrompt(prompt.Key, prompt.Label, keyColor);
                }
                if (content.HasMore && !extended && !string.IsNullOrEmpty(moreKey))
                    AppendPrompt(moreKey, InventoryLocalization.Get("inventory-v3.tooltip.more", "More"), keyColor);
            }
            footer.gameObject.SetActive(builder.Length > 0);
            if (builder.Length > 0) footerText.text = builder.ToString();
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
        }

        private void AppendPrompt(string key, string label, InventoryPaletteColor keyColor)
        {
            if (builder.Length > 0) builder.Append("    ");
            builder.Append("<b><color=#").Append(ColorUtility.ToHtmlStringRGB(keyColor)).Append('>').Append(key).Append("</color></b> ").Append(label);
        }

        private void BindLine(LineView view, InventoryTooltipContent.Line line)
        {
            view.root.gameObject.SetActive(true);
            bool row = line.Type == InventoryTooltipContent.LineType.Row;
            bool check = line.Type == InventoryTooltipContent.LineType.Check;
            bool meter = line.Type == InventoryTooltipContent.LineType.Meter;
            bool separator = line.Type == InventoryTooltipContent.LineType.Separator;
            bool heading = line.Type == InventoryTooltipContent.LineType.Heading;

            view.label.gameObject.SetActive(!meter && !separator);
            view.value.gameObject.SetActive(row);
            view.mark.gameObject.SetActive(check);
            view.meter.gameObject.SetActive(meter);
            view.rule.gameObject.SetActive(separator);
            view.layout.minHeight = separator ? 9f : meter ? 10f : LineSize + 6f;

            InventoryPaletteColor tone = line.Color ?? ToneColor(line.Tone);
            if (row)
            {
                view.label.text = line.Label ?? string.Empty;
                view.label.fontSize = LineSize;
                view.label.fontStyle = FontStyles.Italic;
                view.label.characterSpacing = 0f;
                InventoryUIKit.SetColor(view.label, P.Muted(theme));
                view.value.text = line.Value ?? string.Empty;
                InventoryUIKit.SetColor(view.value, tone);
            }
            else if (heading)
            {
                view.label.text = line.Label ?? string.Empty;
                view.label.fontSize = LineSize - 3f;
                view.label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                view.label.characterSpacing = 6f;
                InventoryUIKit.SetColor(view.label, P.Accent(theme));
            }
            else if (check || line.Type == InventoryTooltipContent.LineType.Text)
            {
                view.label.text = line.Label ?? string.Empty;
                view.label.fontSize = LineSize;
                view.label.fontStyle = FontStyles.Italic;
                view.label.characterSpacing = 0f;
                InventoryUIKit.SetColor(view.label, check ? (line.Met ? P.Text(theme) : P.Loss(theme)) : tone);
                if (check)
                {
                    view.mark.sprite = InventoryUIKit.Diamond(theme, line.Met ? InventoryThemeShape.DiamondCheck : InventoryThemeShape.DiamondDashed);
                    InventoryUIKit.SetColor(view.mark, line.Met ? P.Gain(theme) : P.Loss(theme));
                }
            }
            else if (meter)
            {
                view.meterFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(line.Fill), 1f);
                InventoryUIKit.SetColor(view.meterFill, line.Color ?? P.Accent(theme));
            }
        }

        private InventoryPaletteColor ToneColor(InventoryTooltipTone tone)
        {
            switch (tone)
            {
                case InventoryTooltipTone.Muted: return P.Muted(theme);
                case InventoryTooltipTone.Gain: return P.Gain(theme);
                case InventoryTooltipTone.Loss: return P.Loss(theme);
                case InventoryTooltipTone.Accent: return P.Accent(theme);
                case InventoryTooltipTone.Info: return P.Info(theme);
                case InventoryTooltipTone.Enchant: return P.Enchant(theme);
                default: return P.Text(theme);
            }
        }

        private LineView Line(int index)
        {
            while (pool.Count <= index) pool.Add(CreateLine());
            pool[index].root.SetSiblingIndex(index);
            return pool[index];
        }

        private LineView CreateLine()
        {
            var view = new LineView();
            view.root = InventoryUIKit.Rect("Line", body);
            HorizontalLayoutGroup row = InventoryUIKit.Row(view.root.gameObject, 10f, TextAnchor.UpperLeft);
            row.childForceExpandWidth = false;
            view.layout = InventoryUIKit.Fixed(view.root.gameObject, -1f, LineSize + 6f);
            view.layout.preferredHeight = -1f;

            view.mark = InventoryUIKit.DiamondImage(view.root, "Mark", InventoryThemeShape.DiamondCheck, P.Gain(theme), theme, 14f);
            InventoryUIKit.Fixed(view.mark.gameObject, 14f, 22f);
            view.mark.preserveAspect = true;

            view.label = InventoryUIKit.Text(view.root, "Label", LineSize, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            view.label.textWrappingMode = TextWrappingModes.Normal;
            view.label.richText = true;
            LayoutElement labelLayout = view.label.gameObject.AddComponent<LayoutElement>();
            labelLayout.flexibleWidth = 1f;
            labelLayout.minWidth = 0f;

            view.value = InventoryUIKit.Text(view.root, "Value", LineSize, P.Text(theme), theme, TextAlignmentOptions.TopRight, true);
            view.value.textWrappingMode = TextWrappingModes.Normal;
            view.value.richText = true;
            LayoutElement valueLayout = view.value.gameObject.AddComponent<LayoutElement>();
            valueLayout.minWidth = 0f;

            view.meter = InventoryUIKit.Rect("Meter", view.root);
            LayoutElement meterLayout = view.meter.gameObject.AddComponent<LayoutElement>();
            meterLayout.flexibleWidth = 1f;
            meterLayout.minHeight = meterLayout.preferredHeight = 6f;
            InventoryUIKit.Panel(view.meter.gameObject, P.Lift(theme), theme);
            RectTransform fill = InventoryUIKit.Rect("Fill", view.meter);
            InventoryUIKit.Anchor(fill, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            view.meterFill = InventoryUIKit.Panel(fill.gameObject, P.Accent(theme), theme);

            RectTransform rule = InventoryUIKit.Rect("Rule", view.root);
            LayoutElement ruleLayout = rule.gameObject.AddComponent<LayoutElement>();
            ruleLayout.flexibleWidth = 1f;
            ruleLayout.minHeight = ruleLayout.preferredHeight = 1f;
            view.rule = InventoryUIKit.Img(rule.gameObject, P.Rule(theme));
            return view;
        }

        /// <summary>Builds a tooltip panel under <paramref name="parent"/> (the tooltip layer). It starts hidden.</summary>
        public static InventoryTooltipView Build(RectTransform parent, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Tooltip", parent);
            root.anchorMin = root.anchorMax = parent.pivot;
            root.pivot = new Vector2(0f, 1f);
            root.sizeDelta = new Vector2(theme != null ? theme.TooltipMaxWidth : 440f, 100f);
            var view = root.gameObject.AddComponent<InventoryTooltipView>();
            view.theme = theme;
            view.root = root;
            view.group = root.gameObject.AddComponent<CanvasGroup>();
            view.group.blocksRaycasts = false;
            view.group.interactable = false;
            // A solid fill: the kit's rounded panel sprite is partly see-through, and text behind a tooltip must not show.
            view.panel = InventoryUIKit.Img(root.gameObject, P.Ink(theme));
            VerticalLayoutGroup column = InventoryUIKit.Column(root.gameObject, 0f);
            column.childForceExpandWidth = true;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Image outline = InventoryUIKit.Outline(root, "Outline", P.Rule(theme), theme);
            outline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            RectTransform bar = InventoryUIKit.Rect("Accent", root);
            InventoryUIKit.Fixed(bar.gameObject, -1f, 4f);
            view.accentBar = InventoryUIKit.Img(bar.gameObject, P.Accent(theme));

            view.header = InventoryUIKit.Rect("Header", root);
            HorizontalLayoutGroup headerRow = InventoryUIKit.Row(view.header.gameObject, 12f, TextAnchor.MiddleLeft);
            headerRow.padding = new RectOffset((int)Padding, (int)Padding, 12, 8);
            RectTransform frame = InventoryUIKit.Rect("Icon Frame", view.header);
            InventoryUIKit.Fixed(frame.gameObject, IconSize, IconSize);
            view.iconFrame = InventoryUIKit.Panel(frame.gameObject, P.Lift(theme), theme);
            RectTransform iconRect = InventoryUIKit.Rect("Icon", frame);
            InventoryUIKit.Inset(iconRect, 7f, 7f, 7f, 7f);
            view.icon = InventoryUIKit.Img(iconRect.gameObject, Color.white);
            view.icon.preserveAspect = true;
            RectTransform titles = InventoryUIKit.Rect("Titles", view.header);
            InventoryUIKit.Column(titles.gameObject, 2f);
            titles.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            view.title = InventoryUIKit.Text(titles, "Title", TitleSize, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            view.title.textWrappingMode = TextWrappingModes.Normal;
            view.subtitle = InventoryUIKit.Text(titles, "Subtitle", SubtitleSize, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            view.subtitle.textWrappingMode = TextWrappingModes.Normal;
            view.subtitle.richText = true;

            view.body = InventoryUIKit.Rect("Body", root);
            VerticalLayoutGroup bodyColumn = InventoryUIKit.Column(view.body.gameObject, 4f);
            bodyColumn.padding = new RectOffset((int)Padding, (int)Padding, 4, 12);

            view.note = InventoryUIKit.Text(root, "Note", LineSize - 1f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            view.note.textWrappingMode = TextWrappingModes.Normal;
            view.note.margin = new Vector4(Padding, 0f, Padding, 12f);

            view.footer = InventoryUIKit.Rect("Footer", root);
            InventoryUIKit.Img(view.footer.gameObject, P.WithAlpha(P.Lift(theme), 0.6f));
            HorizontalLayoutGroup footerRow = InventoryUIKit.Row(view.footer.gameObject, 0f, TextAnchor.MiddleLeft);
            footerRow.padding = new RectOffset((int)Padding, (int)Padding, 7, 7);
            view.footerText = InventoryUIKit.Text(view.footer, "Prompts", FooterSize, P.Muted(theme), theme);
            view.footerText.textWrappingMode = TextWrappingModes.Normal;
            view.footerText.richText = true;
            view.footerText.fontStyle = FontStyles.Normal;
            view.footerText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            root.gameObject.SetActive(false);
            return view;
        }
    }
}
