using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Find anything (Ctrl+K): one search box over pages, things to do, and every piece of content.</summary>
    public sealed class InventoryV3HelperFind
    {
        private const int MaxResults = 40;
        private readonly InventoryV3HelperFrame frame;
        private VisualElement scrim;
        private TextField input;
        private ScrollView list;
        private List<InventoryV3HelperCommand> all = new List<InventoryV3HelperCommand>();
        private readonly List<InventoryV3HelperCommand> shown = new List<InventoryV3HelperCommand>();
        private readonly List<VisualElement> rows = new List<VisualElement>();
        private int selected;

        public InventoryV3HelperFind(InventoryV3HelperFrame frame) => this.frame = frame;

        public bool IsOpen => scrim != null && scrim.parent != null;

        public void Open()
        {
            if (scrim == null) Build();
            all = frame.AllCommands().Concat(ContentCommands()).ToList();
            if (scrim.parent == null) frame.Root.Add(scrim);
            input.SetValueWithoutNotify(string.Empty);
            Filter(string.Empty);
            input.schedule.Execute(() => input.Q(TextField.textInputUssName)?.Focus()).ExecuteLater(10);
        }

        public void Close() => scrim?.RemoveFromHierarchy();

        private void Build()
        {
            scrim = InventoryV3HelperUI.Box("hlp-scrim");
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) Close(); });
            var palette = InventoryV3HelperUI.Box("hlp-palette");
            input = new TextField();
            input.AddToClassList("hlp-palette-input");
            input.textEdition.placeholder = "Find a page, an item, a recipe, a shop, or something to do…";
            input.RegisterValueChangedCallback(change => Filter(change.newValue));
            input.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            palette.Add(input);
            list = new ScrollView();
            list.AddToClassList("hlp-palette-list");
            palette.Add(list);
            var foot = InventoryV3HelperUI.Box("hlp-palette-foot");
            foot.Add(new Label("↑ ↓ move"));
            foot.Add(new Label("Enter open"));
            foot.Add(new Label("Esc close"));
            palette.Add(foot);
            scrim.Add(palette);
        }

        private void OnKey(KeyDownEvent e)
        {
            switch (e.keyCode)
            {
                case KeyCode.DownArrow: Move(1); e.StopPropagation(); break;
                case KeyCode.UpArrow: Move(-1); e.StopPropagation(); break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: Run(selected); e.StopPropagation(); break;
                case KeyCode.Escape: Close(); e.StopPropagation(); break;
            }
        }

        private void Move(int delta)
        {
            if (shown.Count == 0) return;
            selected = Mathf.Clamp(selected + delta, 0, shown.Count - 1);
            for (int i = 0; i < rows.Count; i++) rows[i].EnableInClassList("hlp-palette-row--selected", i == selected);
            list.ScrollTo(rows[selected]);
        }

        private void Run(int index)
        {
            if (index < 0 || index >= shown.Count) return;
            InventoryV3HelperCommand command = shown[index];
            Close();
            command.Run?.Invoke();
        }

        private void Filter(string query)
        {
            query = (query ?? string.Empty).Trim();
            string[] words = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            shown.Clear();
            IEnumerable<InventoryV3HelperCommand> matches = words.Length == 0
                ? all.Where(command => command.Group == "PAGES" || command.Group == "THINGS TO DO")
                : all.Select(command => (command, score: Score(command, words))).Where(pair => pair.score > 0)
                    .OrderByDescending(pair => pair.score).Select(pair => pair.command);
            shown.AddRange(matches.Take(MaxResults));
            // Keep groups together in a fixed order.
            string[] order = { "THINGS TO DO", "PAGES", "CONTENT", "IN THIS SCENE", "TOOLS" };
            List<InventoryV3HelperCommand> grouped = shown.OrderBy(command => Array.IndexOf(order, command.Group) < 0 ? 99 : Array.IndexOf(order, command.Group)).ToList();
            shown.Clear();
            shown.AddRange(grouped);

            list.Clear();
            rows.Clear();
            selected = 0;
            string group = null;
            for (int i = 0; i < shown.Count; i++)
            {
                InventoryV3HelperCommand command = shown[i];
                if (command.Group != group)
                {
                    group = command.Group;
                    list.Add(InventoryV3HelperUI.Text(group, "hlp-palette-group"));
                }
                var row = InventoryV3HelperUI.Box("hlp-palette-row");
                VisualElement glyph = InventoryV3HelperUI.Glyph(command.Icon ?? "chev", "hlp-ico--blue");
                glyph.style.marginRight = 10;
                row.Add(glyph);
                row.Add(InventoryV3HelperUI.Text(command.Title, "hlp-palette-name"));
                if (!string.IsNullOrEmpty(command.Where)) row.Add(InventoryV3HelperUI.Text(command.Where, "hlp-palette-where"));
                int index = i;
                row.RegisterCallback<ClickEvent>(_ => Run(index));
                row.EnableInClassList("hlp-palette-row--selected", i == 0);
                rows.Add(row);
                list.Add(row);
            }
            if (shown.Count == 0) list.Add(InventoryV3HelperUI.Text($"Nothing matches “{query}”. Try a page name, an item, or a word like chest, shop or theme.", "hlp-palette-empty"));
        }

        private static int Score(InventoryV3HelperCommand command, string[] words)
        {
            string title = command.Title.ToLowerInvariant();
            string haystack = (command.Title + " " + command.Where + " " + command.Keywords).ToLowerInvariant();
            int score = 0;
            foreach (string raw in words)
            {
                string word = raw.ToLowerInvariant();
                if (title.StartsWith(word, StringComparison.Ordinal)) score += 30;
                else if (title.Contains(" " + word)) score += 20;
                else if (haystack.Contains(word)) score += 8;
                else return 0;
            }
            if (command.Group == "THINGS TO DO") score += 3;
            if (command.Group == "PAGES") score += 2;
            return score;
        }

        private IEnumerable<InventoryV3HelperCommand> ContentCommands()
        {
            foreach (UnityEngine.Object asset in InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.All))
            {
                UnityEngine.Object captured = asset;
                InventoryV3ContentType type = InventoryV3ContentTypes.Of(asset);
                yield return new InventoryV3HelperCommand("CONTENT", InventoryV3ContentTypes.DisplayName(asset), type?.Title ?? "Content",
                    type?.Icon ?? "grid", () => frame.Select<InventoryV3LibraryPage>(captured), captured.name);
            }
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) yield break;
            foreach (Component component in InventoryV3HelperStatus.FindInScene<InventoryChest>(scene).Cast<Component>()
                         .Concat(InventoryV3HelperStatus.FindInScene<InventoryVendor>(scene))
                         .Concat(InventoryV3HelperStatus.FindInScene<InventoryCraftingStation>(scene))
                         .Concat(InventoryV3HelperStatus.FindInScene<InventoryStatusEffectZone>(scene)))
            {
                GameObject target = component.gameObject;
                yield return new InventoryV3HelperCommand("IN THIS SCENE", target.name, ObjectNames.NicifyVariableName(component.GetType().Name.Replace("Inventory", string.Empty)),
                    "cube", () => InventoryV3HelperUI.Select(target));
            }
        }
    }

    /// <summary>The package's root folder and the online Inventory V3 documentation (the .md guides don't ship).</summary>
    public static class InventoryV3HelperDocs
    {
        public static string PackageRoot
        {
            get
            {
                string folder = InventoryV3HelperUI.Folder;
                int editor = folder.IndexOf("/Editor/", StringComparison.Ordinal);
                return editor > 0 ? folder.Substring(0, editor) : InventoryV3PackagePaths.Root;
            }
        }

        /// <summary>The Inventory V3 documentation on the Malbers Animations GitBook.</summary>
        public const string OnlineDocsUrl = "https://malbersanimations.gitbook.io/animal-controller/malbers-inventory-add-on/overview";

        public static void OpenOnlineDocs() => Application.OpenURL(OnlineDocsUrl);
    }
}
