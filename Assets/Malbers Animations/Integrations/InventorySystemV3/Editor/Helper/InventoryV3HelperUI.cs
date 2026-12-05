using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3HelperButton { Primary, Secondary, Link, Quiet, Danger }

    public enum InventoryV3HelperState { Pass, Warn, Error, Info }

    public enum InventoryV3TrailState { Done, Attention, Error, Todo }

    public readonly struct InventoryV3TrailStop
    {
        public InventoryV3TrailStop(string name, string note, InventoryV3TrailState state, Action open = null)
        {
            Name = name;
            Note = note;
            State = state;
            Open = open;
        }

        public string Name { get; }
        public string Note { get; }
        public InventoryV3TrailState State { get; }
        public Action Open { get; }
    }

    /// <summary>
    /// The Helper window's UI Toolkit building blocks, styled by <c>InventoryV3HelperTheme.uss</c> (values copied from the
    /// QuestForge Helper): page header, buttons, panels, cards, status rows with an inline Fix, the setup trail, pick cards,
    /// form rows and count tiles. Every page builds from these so the window looks and behaves the same everywhere.
    /// </summary>
    public static class InventoryV3HelperUI
    {
        private static string folder;
        private static StyleSheet theme;
        private static Texture2D logo;
        private static Font displayFont;
        private static readonly Dictionary<string, Texture2D> Icons = new Dictionary<string, Texture2D>();

        /// <summary>The Helper's folder, found beside its stylesheet so the package can live anywhere.</summary>
        public static string Folder
        {
            get
            {
                if (folder != null) return folder;
                foreach (string guid in AssetDatabase.FindAssets("InventoryV3HelperTheme t:StyleSheet"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.EndsWith("/InventoryV3HelperTheme.uss", StringComparison.Ordinal)) return folder = path.Substring(0, path.LastIndexOf('/'));
                }
                return folder = InventoryV3PackagePaths.Combine("Editor/Helper");
            }
        }

        public static StyleSheet Theme => theme != null ? theme : theme = AssetDatabase.LoadAssetAtPath<StyleSheet>(Folder + "/InventoryV3HelperTheme.uss");
        public static Texture2D Logo => logo != null ? logo : logo = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/InventoryV3HelperLogo.png");

        /// <summary>Roboto Bold Italic (V3's copy): the wordmark and page titles only.</summary>
        public static Font DisplayFont
        {
            get
            {
                if (displayFont != null) return displayFont;
                string root = Folder.Substring(0, Math.Max(0, Folder.IndexOf("/Editor/", StringComparison.Ordinal)));
                displayFont = AssetDatabase.LoadAssetAtPath<Font>(root + "/UI/QuestForgeStyle/Roboto-BoldItalic.ttf");
                return displayFont;
            }
        }

        /// <summary>One of the Helper's white stroke icons (tinted by USS), by short name such as "sword" or "check".</summary>
        public static Texture2D Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Icons.TryGetValue(name, out Texture2D cached) && cached != null) return cached;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/Icons/hlp-{name}.png");
            Icons[name] = texture;
            return texture;
        }

        public static void ApplyTheme(VisualElement root)
        {
            if (Theme != null && !root.styleSheets.Contains(Theme)) root.styleSheets.Add(Theme);
            root.AddToClassList("hlp-root");
            SyncSkin(root);
        }

        /// <summary>Preview a skin without changing the editor's (null follows the editor skin).</summary>
        public static bool? LightSkinOverride;

        public static void SyncSkin(VisualElement root) =>
            root.EnableInClassList("skin-light", LightSkinOverride ?? !EditorGUIUtility.isProSkin);

        public static void UseDisplayFont(TextElement text)
        {
            if (DisplayFont != null) text.style.unityFontDefinition = FontDefinition.FromFont(DisplayFont);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Basics
        // ---------------------------------------------------------------------------------------------------------

        public static VisualElement Box(params string[] classes)
        {
            var element = new VisualElement();
            foreach (string value in classes) element.AddToClassList(value);
            return element;
        }

        public static Label Text(string text, params string[] classes)
        {
            var label = new Label(text);
            foreach (string value in classes) label.AddToClassList(value);
            return label;
        }

        public static VisualElement Glyph(string icon, params string[] classes)
        {
            var glyph = Box(classes);
            glyph.AddToClassList("hlp-ico");
            Texture2D texture = Icon(icon);
            if (texture != null) glyph.style.backgroundImage = texture;
            glyph.pickingMode = PickingMode.Ignore;
            return glyph;
        }

        public static Button Btn(string text, Action onClick, InventoryV3HelperButton kind = InventoryV3HelperButton.Secondary,
            bool small = false, string tooltip = null, string icon = null)
        {
            var button = new Button(onClick) { tooltip = tooltip };
            button.AddToClassList("hlp-btn");
            button.AddToClassList(kind == InventoryV3HelperButton.Primary ? "hlp-btn--primary"
                : kind == InventoryV3HelperButton.Link ? "hlp-btn--link"
                : kind == InventoryV3HelperButton.Quiet ? "hlp-btn--quiet"
                : kind == InventoryV3HelperButton.Danger ? "hlp-btn--danger" : "hlp-btn--secondary");
            if (small) button.AddToClassList("hlp-btn--small");
            if (icon != null)
            {
                button.AddToClassList("hlp-btn-icon");
                button.Add(Glyph(icon));
                button.Add(new Label(text) { pickingMode = PickingMode.Ignore, style = { marginLeft = 0, marginRight = 0, paddingLeft = 0, paddingRight = 0 } });
            }
            else button.text = text;
            return button;
        }

        /// <summary>Eyebrow, title (display font) and lede at the top of a page, plus an empty action row.</summary>
        public static VisualElement PageHeader(string eyebrow, string title, string lede, out Label titleLabel, out Label ledeLabel,
            out VisualElement actions)
        {
            var hero = Box("hlp-hero");
            hero.Add(Text(eyebrow.ToUpperInvariant(), "hlp-eyebrow"));
            titleLabel = Text(title, "hlp-title");
            UseDisplayFont(titleLabel);
            hero.Add(titleLabel);
            ledeLabel = Text(lede, "hlp-lede");
            if (string.IsNullOrEmpty(lede)) ledeLabel.AddToClassList("hlp-hidden");
            hero.Add(ledeLabel);
            actions = Box("hlp-actions");
            hero.Add(actions);
            return hero;
        }

        /// <summary>A rounded panel with a title row; add content after it. <paramref name="meta"/> sits right of the title.</summary>
        public static VisualElement Panel(string title, out Label meta, bool attention = false)
        {
            var panel = Box("hlp-panel");
            if (attention) panel.AddToClassList("hlp-panel--attention");
            var head = Box("hlp-panel-head");
            head.name = "head";
            head.Add(Text(title, "hlp-panel-title"));
            meta = Text(string.Empty, "hlp-panel-meta");
            head.Add(meta);
            panel.Add(head);
            return panel;
        }

        public static VisualElement Panel(string title, string meta = null, bool attention = false)
        {
            VisualElement panel = Panel(title, out Label metaLabel, attention);
            metaLabel.text = meta ?? string.Empty;
            return panel;
        }

        /// <summary>Adds a small button to a panel's title row (for example "Fix all").</summary>
        public static void AddHeadButton(VisualElement panel, Button button)
        {
            VisualElement head = panel.Q("head");
            button.style.marginLeft = 8;
            button.style.marginRight = 0;
            head?.Add(button);
        }

        public static Label Note(string text) => Text(text, "hlp-panel-note");

        public static VisualElement Dot(InventoryV3HelperState state)
        {
            var dot = Box("hlp-dot");
            dot.AddToClassList(DotClass(state));
            return dot;
        }

        public static string DotClass(InventoryV3HelperState state) =>
            state == InventoryV3HelperState.Pass ? "hlp-dot--pass" : state == InventoryV3HelperState.Warn ? "hlp-dot--warn"
            : state == InventoryV3HelperState.Error ? "hlp-dot--error" : "hlp-dot--info";

        public static string TextClass(InventoryV3HelperState state) =>
            state == InventoryV3HelperState.Pass ? "hlp-text--pass" : state == InventoryV3HelperState.Warn ? "hlp-text--warn"
            : state == InventoryV3HelperState.Error ? "hlp-text--error" : "hlp-text--info";

        public static string IconFor(InventoryV3HelperState state) =>
            state == InventoryV3HelperState.Pass ? "check" : state == InventoryV3HelperState.Warn ? "alert"
            : state == InventoryV3HelperState.Error ? "x" : "chev";

        public static InventoryV3HelperState StateOf(InventoryV3IssueSeverity severity) =>
            severity == InventoryV3IssueSeverity.Error ? InventoryV3HelperState.Error
            : severity == InventoryV3IssueSeverity.Warning ? InventoryV3HelperState.Warn : InventoryV3HelperState.Info;

        /// <summary>A check row: coloured icon, bold label, muted detail, an optional small grey rule code and buttons.</summary>
        public static VisualElement StatusRow(InventoryV3HelperState state, string label, string detail, string code = null,
            params Button[] buttons)
        {
            var row = Box("hlp-row");
            var icon = Glyph(IconFor(state), "hlp-row-icon");
            icon.AddToClassList(state == InventoryV3HelperState.Pass ? "hlp-ico--pass" : state == InventoryV3HelperState.Warn ? "hlp-ico--warn"
                : state == InventoryV3HelperState.Error ? "hlp-ico--error" : "hlp-ico--info");
            row.Add(icon);
            var text = Box("hlp-row-text");
            text.Add(Text(label, "hlp-row-label"));
            if (!string.IsNullOrEmpty(detail)) text.Add(Text(detail, "hlp-row-detail"));
            row.Add(text);
            if (!string.IsNullOrEmpty(code))
            {
                Label codeLabel = Text(code, "hlp-code");
                codeLabel.tooltip = "Rule code — click to copy (useful when asking for support).";
                codeLabel.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.systemCopyBuffer = code);
                row.Add(codeLabel);
            }
            foreach (Button button in buttons)
                if (button != null)
                {
                    button.AddToClassList("hlp-btn--small");
                    row.Add(button);
                }
            return row;
        }

        /// <summary>Marks the first row of a list so it has no top rule.</summary>
        public static void MarkFirst(VisualElement container, string rowClass = "hlp-row", string firstClass = "hlp-row--first")
        {
            bool first = true;
            foreach (VisualElement child in container.Children())
            {
                if (!child.ClassListContains(rowClass)) continue;
                child.EnableInClassList(firstClass, first);
                first = false;
            }
        }

        /// <summary>An area card: dot, title, status word, a couple of lines and a link. The whole card is clickable.</summary>
        public static VisualElement Card(string title, InventoryV3HelperState state, string status, IEnumerable<string> lines,
            string link, Action onClick)
        {
            var card = Box("hlp-card");
            if (state == InventoryV3HelperState.Warn) card.AddToClassList("hlp-card--attention");
            if (state == InventoryV3HelperState.Error) card.AddToClassList("hlp-card--error");
            var head = Box("hlp-card-head");
            head.Add(Dot(state));
            head.Add(Text(title, "hlp-card-title"));
            head.Add(Text(status, "hlp-card-status", TextClass(state)));
            card.Add(head);
            if (lines != null)
                foreach (string line in lines)
                    if (!string.IsNullOrEmpty(line)) card.Add(Text(line, "hlp-card-line"));
            if (!string.IsNullOrEmpty(link)) card.Add(Text(link + " →", "hlp-card-link"));
            MakeClickable(card, onClick, title);
            return card;
        }

        /// <summary>A selectable pick card with an icon tile (Create and Scene pages).</summary>
        public static VisualElement Pick(string icon, string name, string detail, bool selected, Action onClick, bool enabled = true,
            string tooltip = null)
        {
            var pick = Box("hlp-pick");
            if (selected) pick.AddToClassList("hlp-pick--selected");
            if (!enabled) pick.AddToClassList("hlp-pick--disabled");
            var tile = Box("hlp-pick-icon");
            var glyph = Box("hlp-pick-glyph");
            Texture2D texture = Icon(icon);
            if (texture != null) glyph.style.backgroundImage = texture;
            tile.Add(glyph);
            pick.Add(tile);
            var text = Box("hlp-pick-text");
            text.Add(Text(name, "hlp-pick-name"));
            if (!string.IsNullOrEmpty(detail)) text.Add(Text(detail, "hlp-pick-detail"));
            pick.Add(text);
            pick.tooltip = tooltip ?? string.Empty;
            if (enabled) MakeClickable(pick, onClick, name);
            return pick;
        }

        /// <summary>Makes any element act like a button: click, Enter or Space.</summary>
        public static void MakeClickable(VisualElement element, Action onClick, string name = null)
        {
            if (onClick == null) return;
            element.focusable = true;
            element.RegisterCallback<ClickEvent>(_ => onClick());
            element.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter && e.keyCode != KeyCode.Space) return;
                onClick();
                e.StopPropagation();
            });
        }

        /// <summary>A Next steps row: checkbox square, title, where it is, and one action button.</summary>
        public static VisualElement Step(string title, string where, string actionLabel, Action action, bool primary)
        {
            var step = Box("hlp-step");
            step.Add(Box("hlp-check"));
            var text = Box("hlp-step-text");
            text.Add(Text(title, "hlp-step-title"));
            if (!string.IsNullOrEmpty(where)) text.Add(Text(where, "hlp-step-where"));
            step.Add(text);
            if (action != null) step.Add(Btn(actionLabel, action, primary ? InventoryV3HelperButton.Primary : InventoryV3HelperButton.Secondary, true));
            return step;
        }

        public static VisualElement CountTile(string value, string label)
        {
            var tile = Box("hlp-count");
            tile.Add(Text(value, "hlp-count-value"));
            tile.Add(Text(label.ToUpperInvariant(), "hlp-count-label"));
            return tile;
        }

        /// <summary>The setup trail: stops joined by dotted connectors.</summary>
        public static VisualElement Trail(IList<InventoryV3TrailStop> stops)
        {
            var trail = Box("hlp-trail");
            for (int i = 0; i < stops.Count; i++)
            {
                InventoryV3TrailStop stop = stops[i];
                if (i > 0)
                {
                    var connector = Box("hlp-connector");
                    if (stops[i - 1].State == InventoryV3TrailState.Done && stop.State != InventoryV3TrailState.Todo)
                        connector.AddToClassList("hlp-connector--done");
                    for (int d = 0; d < 6; d++) connector.Add(Box("hlp-connector-dot"));
                    trail.Add(connector);
                }

                var element = Box("hlp-stop");
                var node = Box("hlp-node");
                string icon = null;
                switch (stop.State)
                {
                    case InventoryV3TrailState.Done: node.AddToClassList("hlp-node--done"); icon = "check"; break;
                    case InventoryV3TrailState.Attention: node.AddToClassList("hlp-node--attention"); icon = "alert"; element.AddToClassList("hlp-stop--attention"); break;
                    case InventoryV3TrailState.Error: node.AddToClassList("hlp-node--error"); icon = "x"; element.AddToClassList("hlp-stop--error"); break;
                    default: node.AddToClassList("hlp-node--todo"); break;
                }
                if (icon != null)
                {
                    VisualElement mark = Glyph(icon);
                    mark.AddToClassList(stop.State == InventoryV3TrailState.Done ? "hlp-ico--on-blue"
                        : stop.State == InventoryV3TrailState.Attention ? "hlp-ico--warn" : "hlp-ico--error");
                    node.Add(mark);
                }
                element.Add(node);
                element.Add(Text(stop.Name, "hlp-stop-name"));
                element.Add(Text(stop.Note, "hlp-stop-note"));
                if (stop.Open != null)
                {
                    element.AddToClassList("hlp-stop--link");
                    element.tooltip = "Open " + stop.Name;
                    MakeClickable(element, stop.Open, stop.Name);
                }
                trail.Add(element);
            }
            return trail;
        }

        /// <summary>A segmented switch; <paramref name="onSelect"/> receives the chosen index.</summary>
        public static VisualElement Segments(IList<string> labels, int selected, Action<int> onSelect)
        {
            var row = Box("hlp-segments");
            var buttons = new List<Button>();
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                var button = new Button { text = labels[i] };
                button.AddToClassList("hlp-segment");
                if (i == 0) button.AddToClassList("hlp-segment--first"); else button.AddToClassList("hlp-segment--next");
                if (i == labels.Count - 1) button.AddToClassList("hlp-segment--last");
                button.clicked += () =>
                {
                    for (int b = 0; b < buttons.Count; b++) buttons[b].EnableInClassList("hlp-segment--selected", b == index);
                    onSelect?.Invoke(index);
                };
                button.EnableInClassList("hlp-segment--selected", i == selected);
                buttons.Add(button);
                row.Add(button);
            }
            return row;
        }

        /// <summary>A labelled form row: the label on the left, the control (its own label hidden) filling the rest.</summary>
        public static VisualElement Field(string label, VisualElement input, string tooltip = null)
        {
            var row = Box("hlp-field");
            Label text = Text(label, "hlp-field-label");
            if (!string.IsNullOrEmpty(tooltip)) text.tooltip = tooltip;
            row.Add(text);
            input.AddToClassList("hlp-field-input");
            if (input is BaseField<string> || input is TextField) input.style.minWidth = 60;
            row.Add(input);
            return row;
        }

        public static Label Hint(string text, bool warn = false)
        {
            Label hint = Text(text, "hlp-field-hint");
            if (warn) hint.AddToClassList("hlp-field-hint--warn");
            return hint;
        }

        public static Label Empty(string text) => Text(text, "hlp-empty");

        public static Label Subhead(string text) => Text(text.ToUpperInvariant(), "hlp-subhead");

        /// <summary>A foldout whose open state is remembered per machine.</summary>
        public static Foldout Fold(string title, string prefKey, bool defaultOpen = false)
        {
            var fold = new Foldout { text = title, value = string.IsNullOrEmpty(prefKey) ? defaultOpen : EditorPrefs.GetBool(prefKey, defaultOpen) };
            if (!string.IsNullOrEmpty(prefKey)) fold.RegisterValueChangedCallback(change =>
            {
                if (change.target == fold) EditorPrefs.SetBool(prefKey, change.newValue);
            });
            return fold;
        }

        public static void Select(UnityEngine.Object target)
        {
            if (target == null) return;
            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }
    }

    /// <summary>A container that refills itself from one function, so a page can rebuild one panel without the rest.</summary>
    public sealed class InventoryV3HelperSection : VisualElement
    {
        private readonly Action<VisualElement> fill;

        public InventoryV3HelperSection(Action<VisualElement> fill)
        {
            this.fill = fill;
            style.flexShrink = 0;
        }

        public void Rebuild()
        {
            Clear();
            try { fill?.Invoke(this); }
            catch (Exception exception)
            {
                Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Error, "This part of the page couldn't be drawn",
                    exception.Message));
                Debug.LogException(exception);
            }
        }
    }
}
