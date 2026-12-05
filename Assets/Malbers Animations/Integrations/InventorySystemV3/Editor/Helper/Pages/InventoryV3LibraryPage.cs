using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Library: every Inventory V3 definition in one list — filter by kind, search, show only problems — with a detail
    /// pane that shows what's wrong (with Fix), the key fields to edit in place, and where it's used.
    /// </summary>
    public sealed class InventoryV3LibraryPage : InventoryV3HelperPage
    {
        public const string PageId = "library";

        private static readonly (string id, string label, Func<InventoryV3ContentType, bool> match)[] Filters =
        {
            ("all", "All", _ => true),
            ("items", "Items", type => type.Group == InventoryV3ContentTypes.Items && type.IsItem),
            ("currencies", "Currencies", type => type.Id == "currency"),
            ("recipes", "Recipes", type => type.Id == "recipe"),
            ("crafting", "Crafting", type => type.Group == InventoryV3ContentTypes.Crafting && type.Id != "recipe"),
            ("shops", "Shops", type => type.Id == "shop"),
            ("loot", "Loot", type => type.Id == "loot"),
            ("effects", "Effects", type => type.Id == "effect" || type.Id == "reaction"),
            ("enchantments", "Enchantments", type => type.Id == "enchantment"),
            ("actions", "Actions", type => type.Id == "action"),
            ("other", "Other", type => type.Id == "catalog" || type.Id == "profile" || type.Group == InventoryV3ContentTypes.Settings),
        };

        private sealed class Row
        {
            public Object Asset;
            public InventoryV3ContentType Type;
            public string Name, Details;
            public int Used;
            public InventoryV3HelperState State;
        }

        private readonly List<Row> all = new List<Row>();
        private readonly List<Row> shown = new List<Row>();
        private Dictionary<Object, List<InventoryV3ValidationIssue>> issues = new Dictionary<Object, List<InventoryV3ValidationIssue>>();
        private string filter = "all";
        private string search = string.Empty;
        private bool problemsOnly;
        private Object selected;
        private ListView list;
        private VisualElement chips;
        private Button problemsButton;
        private InventoryV3HelperSection detail;
        private Label countLabel;

        public override string Id => PageId;
        public override string Title => "Library";
        public override string Icon => "grid";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Build;

        protected override void BuildPage()
        {
            Content.Add(Header("Library", "Everything you've made, in one list. Click a row to see what's wrong with it, change its key settings, and see where it's used.",
                out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("New…", () => Frame.Select<InventoryV3CreatePage>(), InventoryV3HelperButton.Primary, icon: "plus"));
            problemsButton = InventoryV3HelperUI.Btn("Show only problems", () => { problemsOnly = !problemsOnly; ApplyFilter(); }, icon: "alert");
            actions.Add(problemsButton);

            var toolbar = InventoryV3HelperUI.Box("hlp-toolbar");
            var searchField = new ToolbarSearchField { tooltip = "Search by name or ID" };
            searchField.AddToClassList("hlp-search");
            searchField.style.maxWidth = 240;
            searchField.RegisterValueChangedCallback(change => { search = change.newValue ?? string.Empty; ApplyFilter(); });
            toolbar.Add(searchField);
            chips = InventoryV3HelperUI.Box("hlp-chips");
            chips.style.marginBottom = 0;
            toolbar.Add(chips);
            Content.Add(toolbar);

            var columns = InventoryV3HelperUI.Box("hlp-columns");
            var main = InventoryV3HelperUI.Panel("Content", out countLabel);
            main.AddToClassList("hlp-col-main");
            main.style.paddingLeft = main.style.paddingRight = 6;
            var head = InventoryV3HelperUI.Box("hlp-lhead");
            head.Add(new VisualElement { style = { width = 30, flexShrink = 0 } });
            head.Add(Th("NAME", "hlp-lcell--name"));
            head.Add(Th("TYPE", "hlp-lcell--type"));
            head.Add(Th("DETAILS", "hlp-lcell--detail"));
            head.Add(Th("USED BY", "hlp-lcell--used"));
            head.Add(Th(string.Empty, "hlp-lcell--state"));
            main.Add(head);
            list = new ListView(shown, 30, MakeRow, BindRow) { selectionType = SelectionType.Single };
            list.AddToClassList("hlp-list-host");
            list.style.height = 470;
            list.selectionChanged += picked =>
            {
                Row row = picked.OfType<Row>().FirstOrDefault();
                if (row == null || row.Asset == selected) return;
                selected = row.Asset;
                detail.Rebuild();
            };
            list.itemsChosen += chosen => { Row row = chosen.OfType<Row>().FirstOrDefault(); if (row != null) InventoryV3HelperUI.Select(row.Asset); };
            main.Add(list);
            columns.Add(main);
            detail = new InventoryV3HelperSection(FillDetail);
            detail.AddToClassList("hlp-col-side");
            columns.Add(detail);
            Content.Add(columns);
        }

        private static Label Th(string text, string cell) => InventoryV3HelperUI.Text(text, "hlp-th", cell);

        public override void Refresh()
        {
            Load();
            ApplyFilter();
            detail.Rebuild();
        }

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            InventoryV3SceneReport s = status;
            Badge = s == null ? 0 : s.Issues(InventoryV3HelperArea.Content).Where(issue => issue.Severity >= InventoryV3IssueSeverity.Warning)
                .Select(issue => issue.Context).Where(context => context != null).Distinct().Count();
            BadgeIsError = s != null && s.Errors(InventoryV3HelperArea.Content) > 0;
        }

        public override void Open(object argument)
        {
            if (argument is Object asset && asset != null)
            {
                filter = "all";
                search = string.Empty;
                problemsOnly = false;
                selected = asset;
                if (all.Count == 0) Load();
                ApplyFilter();
                detail.Rebuild();
            }
            else if (argument as string == "problems")
            {
                problemsOnly = true;
                ApplyFilter();
            }
        }

        public override bool HandleEscape()
        {
            if (selected == null) return false;
            selected = null;
            list.ClearSelection();
            detail.Rebuild();
            return true;
        }

        // ---------------------------------------------------------------------------------------------------------

        private void Load()
        {
            issues = new Dictionary<Object, List<InventoryV3ValidationIssue>>();
            foreach (InventoryV3ValidationIssue issue in Status.Audit.Result.Issues)
            {
                if (issue.Context == null || !EditorUtility.IsPersistent(issue.Context)) continue;
                if (!issues.TryGetValue(issue.Context, out List<InventoryV3ValidationIssue> found)) issues[issue.Context] = found = new List<InventoryV3ValidationIssue>();
                found.Add(issue);
            }
            all.Clear();
            foreach (Object asset in InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.All))
            {
                issues.TryGetValue(asset, out List<InventoryV3ValidationIssue> own);
                InventoryV3IssueSeverity worst = own == null || own.Count == 0 ? InventoryV3IssueSeverity.Information : own.Max(issue => issue.Severity);
                all.Add(new Row
                {
                    Asset = asset,
                    Type = InventoryV3ContentTypes.Of(asset),
                    Name = InventoryV3ContentTypes.DisplayName(asset),
                    Details = InventoryV3ContentTypes.Details(asset),
                    Used = InventoryV3ReferenceIndex.UsedBy(asset).Count,
                    State = worst == InventoryV3IssueSeverity.Error ? InventoryV3HelperState.Error
                        : worst >= InventoryV3IssueSeverity.Warning ? InventoryV3HelperState.Warn : InventoryV3HelperState.Pass
                });
            }
            all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        private void ApplyFilter()
        {
            var match = Filters.First(value => value.id == filter).match;
            string[] words = search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            shown.Clear();
            shown.AddRange(all.Where(row => row.Type != null && match(row.Type))
                .Where(row => !problemsOnly || row.State != InventoryV3HelperState.Pass)
                .Where(row => words.All(word => row.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               row.Asset.name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               row.Type.Title.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               StableId(row.Asset).StartsWith(word, StringComparison.OrdinalIgnoreCase))));
            list.RefreshItems();
            int index = shown.FindIndex(row => row.Asset == selected);
            if (index >= 0) { list.SetSelectionWithoutNotify(new[] { index }); list.ScrollToItem(index); }
            else list.ClearSelection();

            chips.Clear();
            foreach (var value in Filters)
            {
                int count = all.Count(row => row.Type != null && value.match(row.Type));
                if (count == 0 && value.id != "all") continue;
                string id = value.id;
                var chip = new Button(() => { filter = id; ApplyFilter(); }) { text = $"{value.label}  {count}" };
                chip.AddToClassList("hlp-fchip");
                chip.EnableInClassList("hlp-fchip--selected", filter == id);
                chips.Add(chip);
            }
            int problems = all.Count(row => row.State != InventoryV3HelperState.Pass);
            ((Label)problemsButton.Children().Last()).text = problemsOnly ? "Show everything" : $"Show only problems ({problems})";
            problemsButton.SetEnabled(problemsOnly || problems > 0);
            countLabel.text = shown.Count == all.Count ? $"{all.Count} things" : $"{shown.Count} of {all.Count}";
        }

        private static string StableId(Object asset)
        {
            foreach (string name in InventoryV3ContentAuthoring.StableIdProperties)
            {
                SerializedProperty property = new SerializedObject(asset).FindProperty(name);
                if (property != null && property.propertyType == SerializedPropertyType.String) return property.stringValue ?? string.Empty;
            }
            return string.Empty;
        }

        private VisualElement MakeRow()
        {
            var row = InventoryV3HelperUI.Box("hlp-lrow");
            row.Add(InventoryV3HelperUI.Box("hlp-thumb"));
            row.Add(InventoryV3HelperUI.Text(string.Empty, "hlp-lcell", "hlp-lcell--name"));
            var typeCell = InventoryV3HelperUI.Box("hlp-lcell", "hlp-lcell--type");
            typeCell.Add(InventoryV3HelperUI.Text(string.Empty, "hlp-type"));
            typeCell.style.flexDirection = FlexDirection.Row;
            row.Add(typeCell);
            row.Add(InventoryV3HelperUI.Text(string.Empty, "hlp-lcell", "hlp-lcell--detail"));
            row.Add(InventoryV3HelperUI.Text(string.Empty, "hlp-lcell", "hlp-lcell--used"));
            var state = InventoryV3HelperUI.Box("hlp-lcell", "hlp-lcell--state");
            state.Add(InventoryV3HelperUI.Box("hlp-dot"));
            row.Add(state);
            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            Row row = shown[index];
            VisualElement thumb = element[0];
            Texture2D preview = Preview(row.Asset);
            thumb.style.backgroundImage = preview != null ? preview : InventoryV3HelperUI.Icon(row.Type?.Icon);
            thumb.EnableInClassList("hlp-thumb--icon", preview == null);
            ((Label)element[1]).text = row.Name;
            ((Label)element[2][0]).text = row.Type?.Title ?? string.Empty;
            ((Label)element[3]).text = row.Details;
            ((Label)element[4]).text = row.Used == 0 ? "Nothing yet" : row.Used == 1 ? "1 place" : row.Used + " places";
            VisualElement dot = element[5][0];
            foreach (InventoryV3HelperState state in Enum.GetValues(typeof(InventoryV3HelperState)))
                dot.EnableInClassList(InventoryV3HelperUI.DotClass(state), state == row.State);
        }

        private static Texture2D Preview(Object asset)
        {
            SerializedProperty icon = new SerializedObject(asset).FindProperty("icon");
            Sprite sprite = icon != null && icon.propertyType == SerializedPropertyType.ObjectReference ? icon.objectReferenceValue as Sprite : null;
            return sprite != null ? AssetPreview.GetAssetPreview(sprite) ?? sprite.texture : null;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Detail pane
        // ---------------------------------------------------------------------------------------------------------

        private void FillDetail(VisualElement host)
        {
            VisualElement panel = InventoryV3HelperUI.Panel(selected != null ? "Details" : "Pick something");
            host.Add(panel);
            if (selected == null)
            {
                panel.Add(InventoryV3HelperUI.Note("Click a row to see its problems, change its key settings here, and see where it's used."));
                return;
            }

            Object asset = selected;
            InventoryV3ContentType type = InventoryV3ContentTypes.Of(asset);
            var top = InventoryV3HelperUI.Box();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.style.marginBottom = 10;
            var thumb = InventoryV3HelperUI.Box("hlp-thumb", "hlp-thumb--big");
            Texture2D preview = Preview(asset);
            thumb.style.backgroundImage = preview != null ? preview : InventoryV3HelperUI.Icon(type?.Icon);
            thumb.EnableInClassList("hlp-thumb--icon", preview == null);
            issues.TryGetValue(asset, out List<InventoryV3ValidationIssue> own);
            own = own ?? new List<InventoryV3ValidationIssue>();
            if (own.Any(issue => issue.Id == InventoryV3ValidationService.MissingIcon)) thumb.AddToClassList("hlp-thumb--missing");
            top.Add(thumb);
            var names = InventoryV3HelperUI.Box();
            names.style.flexShrink = 1;
            Label title = InventoryV3HelperUI.Text(InventoryV3ContentTypes.DisplayName(asset), "hlp-detail-name");
            InventoryV3HelperUI.UseDisplayFont(title);
            names.Add(title);
            names.Add(InventoryV3HelperUI.Text(type?.Title ?? asset.GetType().Name, "hlp-type") );
            top.Add(names);
            panel.Add(top);

            foreach (InventoryV3ValidationIssue issue in own.Where(value => value.Severity >= InventoryV3IssueSeverity.Recommendation))
            {
                InventoryV3HelperFix fix = InventoryV3HelperFixes.For(issue);
                panel.Add(InventoryV3HelperUI.StatusRow(issue.Severity == InventoryV3IssueSeverity.Recommendation ? InventoryV3HelperState.Info : InventoryV3HelperUI.StateOf(issue.Severity),
                    issue.Message, null, issue.Id.Replace("INV3-", string.Empty),
                    fix != null ? InventoryV3HelperUI.Btn(fix.Label, () => Do(fix.Apply), fix.Automatic ? InventoryV3HelperButton.Primary : InventoryV3HelperButton.Secondary) : null));
            }
            if (!InventoryV3ContentTypes.IsInAnyCatalog(asset))
            {
                Object catalog = InventoryV3ContentTypes.Catalogs(asset).FirstOrDefault();
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, "Not in any catalog", "Saves, shops and pickups find content through a catalog.", null,
                    catalog != null ? InventoryV3HelperUI.Btn("Add to " + catalog.name, () => Do(() => InventoryV3ContentAuthoring.TryAddToCatalog(asset, catalog, out _)), InventoryV3HelperButton.Primary) : null));
            }

            // Key fields, edited in place (with Undo).
            var serialized = new SerializedObject(asset);
            var fields = InventoryV3HelperUI.Box("hlp-form");
            fields.style.marginTop = 6;
            SerializedProperty display = serialized.FindProperty("displayName");
            if (display != null) fields.Add(new PropertyField(display, "Display name"));
            foreach (string name in type?.Fields ?? Array.Empty<string>())
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property != null) fields.Add(new PropertyField(property));
            }
            if (fields.childCount > 0)
            {
                panel.Add(InventoryV3HelperUI.Subhead("Key settings"));
                fields.Bind(serialized);
                panel.Add(fields);
            }

            IReadOnlyList<Object> users = InventoryV3ReferenceIndex.UsedBy(asset);
            panel.Add(InventoryV3HelperUI.Subhead($"Used by ({users.Count})"));
            if (users.Count == 0) panel.Add(InventoryV3HelperUI.Note("Nothing uses it yet. Put it in a chest, a shop or a recipe to use it."));
            foreach (Object user in users.Take(8))
            {
                Object captured = user;
                bool scene = !EditorUtility.IsPersistent(user);
                var row = InventoryV3HelperUI.Box("hlp-list-row");
                row.Add(InventoryV3HelperUI.Glyph(scene ? "cube" : InventoryV3ContentTypes.Of(user)?.Icon ?? "grid"));
                var text = InventoryV3HelperUI.Box("hlp-list-main");
                text.Add(InventoryV3HelperUI.Text(scene ? user.name : InventoryV3ContentTypes.DisplayName(user), "hlp-list-name"));
                text.Add(InventoryV3HelperUI.Text(scene ? "In this scene" : InventoryV3ContentTypes.Of(user)?.Title ?? "Asset", "hlp-list-sub"));
                row.Add(text);
                InventoryV3HelperUI.MakeClickable(row, () => InventoryV3HelperUI.Select(captured));
                panel.Add(row);
            }
            if (users.Count > 8) panel.Add(InventoryV3HelperUI.Note($"…and {users.Count - 8} more."));

            var buttons = InventoryV3HelperUI.Box("hlp-chiprow", "hlp-mt");
            buttons.Add(InventoryV3HelperUI.Btn("Open in Inspector", () => { InventoryV3HelperUI.Select(asset); EditorApplication.ExecuteMenuItem("Window/General/Inspector"); }, small: true));
            buttons.Add(InventoryV3HelperUI.Btn("Duplicate", () => Do(() => { selected = InventoryV3ContentAuthoring.CreateVariant(asset); }), small: true, icon: "copy",
                tooltip: "Makes a copy with its own ID."));
            buttons.Add(InventoryV3HelperUI.Btn("Delete…", () => Delete(asset, users.Count), InventoryV3HelperButton.Danger, true));
            panel.Add(buttons);
        }

        private void Delete(Object asset, int users)
        {
            string name = InventoryV3ContentTypes.DisplayName(asset);
            string warning = users > 0 ? $"\n\n{users} other thing{(users == 1 ? " uses" : "s use")} it and will lose the reference." : string.Empty;
            if (!EditorUtility.DisplayDialog("Delete " + name + "?", $"'{AssetDatabase.GetAssetPath(asset)}' goes to your computer's trash, where you can restore it.{warning}",
                    "Move to trash", "Cancel")) return;
            Do(() =>
            {
                AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(asset));
                selected = null;
            });
        }
    }
}
