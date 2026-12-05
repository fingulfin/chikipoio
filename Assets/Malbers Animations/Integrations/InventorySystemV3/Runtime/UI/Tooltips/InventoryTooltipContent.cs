using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// What one tooltip shows: a header (icon, title, subtitle, accent), lines (rows, text, headings, checks, meters), an
    /// optional designer note, and footer prompts. Lines marked <c>more</c> only show while More detail is held. One
    /// instance is reused for every hover, so filling it does not allocate beyond its strings.
    /// </summary>
    public sealed class InventoryTooltipContent
    {
        public enum LineType { Row, Text, Heading, Check, Meter, Separator }

        public struct Line
        {
            public LineType Type;
            public string Label;
            public string Value;
            public InventoryTooltipTone Tone;
            /// <summary>Overrides <see cref="Tone"/> when set (an effect's own colour, a durability colour).</summary>
            public InventoryPaletteColor? Color;
            /// <summary>Only shown with More detail.</summary>
            public bool More;
            /// <summary>A check line's state: met (tick) or not (cross).</summary>
            public bool Met;
            /// <summary>A meter's fill, 0 to 1.</summary>
            public float Fill;
        }

        public struct Prompt
        {
            /// <summary>Key-cap text ("LMB", "Alt").</summary>
            public string Key;
            public string Label;
            /// <summary>Only shown while More detail is not held (the "Alt More" hint itself).</summary>
            public bool LessOnly;
        }

        private readonly List<Line> lines = new List<Line>();
        private readonly List<Prompt> prompts = new List<Prompt>();

        public Sprite Icon { get; private set; }
        /// <summary>Tint of the icon; white keeps the sprite's own colours.</summary>
        public Color IconTint { get; private set; } = UnityEngine.Color.white;
        public string Title { get; private set; }
        public string Subtitle { get; private set; }
        /// <summary>Colour of the top line, the icon frame and the title.</summary>
        public InventoryPaletteColor? Accent { get; private set; }
        /// <summary>Colour of the title when it should differ from the accent (plain text on a red accent).</summary>
        public InventoryPaletteColor? TitleColor { get; private set; }
        /// <summary>The designer's Tooltip note, shown at the bottom.</summary>
        public string Note { get; set; }
        public IReadOnlyList<Line> Lines => lines;
        public IReadOnlyList<Prompt> Prompts => prompts;
        /// <summary>Lines refresh while the tooltip is open (status timers, carry weight).</summary>
        public bool Live { get; set; }

        public bool HasMore
        {
            get
            {
                foreach (Line line in lines) if (line.More) return true;
                return false;
            }
        }

        public bool IsEmpty => string.IsNullOrEmpty(Title) && lines.Count == 0 && string.IsNullOrEmpty(Note);

        public void Clear()
        {
            Icon = null;
            IconTint = UnityEngine.Color.white;
            Title = Subtitle = Note = null;
            Accent = TitleColor = null;
            Live = false;
            lines.Clear();
            prompts.Clear();
        }

        public InventoryTooltipContent Header(Sprite icon, string title, string subtitle, InventoryPaletteColor? accent = null,
            Color? iconTint = null, InventoryPaletteColor? titleColor = null)
        {
            Icon = icon;
            IconTint = iconTint ?? UnityEngine.Color.white;
            Title = title;
            Subtitle = subtitle;
            Accent = accent;
            TitleColor = titleColor;
            return this;
        }

        public InventoryTooltipContent Row(string label, string value, InventoryTooltipTone tone = InventoryTooltipTone.Normal, bool more = false) =>
            Add(new Line { Type = LineType.Row, Label = label, Value = value, Tone = tone, More = more });

        public InventoryTooltipContent Row(string label, string value, InventoryPaletteColor color, bool more = false) =>
            Add(new Line { Type = LineType.Row, Label = label, Value = value, Color = color, More = more });

        public InventoryTooltipContent Text(string text, InventoryTooltipTone tone = InventoryTooltipTone.Normal, bool more = false) =>
            Add(new Line { Type = LineType.Text, Label = text, Tone = tone, More = more });

        public InventoryTooltipContent Heading(string text, bool more = false) =>
            Add(new Line { Type = LineType.Heading, Label = text, More = more });

        public InventoryTooltipContent Check(bool met, string text, bool more = false) =>
            Add(new Line { Type = LineType.Check, Label = text, Met = met, Tone = met ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss, More = more });

        public InventoryTooltipContent Meter(float fill, InventoryPaletteColor color, bool more = false) =>
            Add(new Line { Type = LineType.Meter, Fill = Mathf.Clamp01(fill), Color = color, More = more });

        public InventoryTooltipContent Separator(bool more = false)
        {
            // Never two in a row, never first.
            int last = LastIndex(more);
            if (last < 0 || lines[last].Type == LineType.Separator) return this;
            return Add(new Line { Type = LineType.Separator, More = more });
        }

        public InventoryTooltipContent AddPrompt(string key, string label, bool lessOnly = false)
        {
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(label)) prompts.Add(new Prompt { Key = key, Label = label, LessOnly = lessOnly });
            return this;
        }

        /// <summary>The lines shown for <paramref name="extended"/>, in order, without a trailing separator.</summary>
        public void Visible(bool extended, List<Line> into)
        {
            into.Clear();
            foreach (Line line in lines)
            {
                if (line.More && !extended) continue;
                if (line.Type == LineType.Separator && (into.Count == 0 || into[into.Count - 1].Type == LineType.Separator)) continue;
                into.Add(line);
            }
            while (into.Count > 0 && into[into.Count - 1].Type == LineType.Separator) into.RemoveAt(into.Count - 1);
        }

        private int LastIndex(bool more)
        {
            for (int i = lines.Count - 1; i >= 0; i--) if (more || !lines[i].More) return i;
            return -1;
        }

        private InventoryTooltipContent Add(Line line)
        {
            lines.Add(line);
            return this;
        }
    }
}
