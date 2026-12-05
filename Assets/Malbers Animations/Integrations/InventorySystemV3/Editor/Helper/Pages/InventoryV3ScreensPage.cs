using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Screens &amp; Themes: the inventory screens in the scene (add, repair, messages), which look new scenes get, the theme
    /// picker, the readability check, and a Game view preview at common screen sizes.
    /// </summary>
    public sealed class InventoryV3ScreensPage : InventoryV3HelperPage
    {
        public const string PageId = "screens";

        private string message;
        private InventoryV3HelperSection screens, theme, readability, preview;

        public override string Id => PageId;
        public override string Title => "Screens & Themes";
        public override string Icon => "palette";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.LookAndControls;

        protected override void BuildPage()
        {
            Content.Add(Header("Screens & Themes", "The screens players see, and the colours they use. Change the theme here and every screen follows.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Theming guide", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            screens = Section(FillScreens);
            theme = Section(FillTheme);
            readability = Section(FillReadability);
            preview = Section(FillPreview);
        }

        public override void Refresh()
        {
            screens.Rebuild();
            theme.Rebuild();
            readability.Rebuild();
            preview.Rebuild();
        }

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            InventoryV3SceneReport s = status;
            Badge = s == null ? 0 : s.Blocking(InventoryV3HelperArea.Screens) + (s.HasInventory && !s.UiReady ? 1 : 0);
            BadgeIsError = s != null && s.Errors(InventoryV3HelperArea.Screens) > 0;
        }

        public override void Open(object argument)
        {
            if (argument as string == "themes") Root.schedule.Execute(() => Root.ScrollTo(theme)).ExecuteLater(50);
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Change the theme (colours)", "Screens & Themes", "palette", () => Frame.Select(PageId, "themes"), "colour color theme skin look style");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Make my own theme", "Screens & Themes", "palette", () => Do(CreateMyTheme), "colour color theme custom copy");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Repair the inventory screens", "Screens & Themes", "wrench", () => Frame.Select(PageId), "ui canvas fix repair screens notifications messages");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Preview on a phone, tablet or ultrawide", "Screens & Themes", "screen", () => Frame.Select(PageId), "resolution responsive safe area game view");
            }
        }

        // ---------------------------------------------------------------------------------------------------------

        private void FillScreens(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            VisualElement panel = InventoryV3HelperUI.Panel("Inventory screens", out Label meta);
            Canvas canvas = s.Core != null ? s.Core.GetComponentInParent<Canvas>(true) : null;
            meta.text = canvas != null ? canvas.name : string.Empty;

            if (!s.HasInventory)
            {
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "No inventory screens in this scene",
                    "One-Click Setup on Home adds them, together with the player, controls and saves."));
                panel.Add(InventoryV3HelperUI.Btn("Add Inventory V3", () => Do(() => InventoryV3OneClickSetup.Run(s.Player, false)), InventoryV3HelperButton.Primary, icon: "bolt"));
            }
            else
            {
                panel.Add(InventoryV3HelperUI.StatusRow(s.UiReady ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Inventory screens",
                    s.UiReady ? "Bag, equipment, crafting, shop, chest, loot and the rest are in the scene." : "Some wiring is missing or out of date. Repair fixes it without touching your changes.",
                    null,
                    s.UiReady ? InventoryV3HelperUI.Btn("Show in scene", () => InventoryV3HelperUI.Select(canvas != null ? canvas.gameObject : s.Core.gameObject), InventoryV3HelperButton.Secondary)
                              : InventoryV3HelperUI.Btn("Repair", () => Do(() => InventoryV3ProductionUISetupPlanner.Execute(s.Core.gameObject)), InventoryV3HelperButton.Primary)));
                InventoryNotificationManager notifications = s.Core.GetComponentInParent<Canvas>(true)?.GetComponentInChildren<InventoryNotificationManager>(true);
                bool messagesFine = notifications != null && !InventoryV3PresentationValidationService.Validate(notifications).HasBlockingErrors;
                panel.Add(InventoryV3HelperUI.StatusRow(messagesFine ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Messages and pop-ups",
                    messagesFine ? "Pick-up messages, “bag full”, rewards and the rest." : "The message manager is missing or not wired.", null,
                    notifications != null ? InventoryV3HelperUI.Btn("Settings", () => InventoryV3HelperUI.Select(notifications)) : null));
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, s.UiIsV2 ? "Look: production (QuestForge style)" : "Look: original (v1)",
                    "This scene's screens. New scenes always get the production look, which follows your theme."));

                foreach (InventoryV3ValidationIssue issue in s.Issues(InventoryV3HelperArea.Screens).Where(value => value.Severity >= InventoryV3IssueSeverity.Warning).Take(8))
                {
                    InventoryV3HelperFix fix = InventoryV3HelperFixes.For(issue);
                    UnityEngine.Object context = issue.Context;
                    panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperUI.StateOf(issue.Severity), issue.Message, InventoryV3HelperFixes.Where(issue), issue.Id.Replace("INV3-", string.Empty),
                        fix != null ? InventoryV3HelperUI.Btn(fix.Label, () => Do(fix.Apply), InventoryV3HelperButton.Primary)
                            : context != null ? InventoryV3HelperUI.Btn("Show", () => InventoryV3HelperUI.Select(context), InventoryV3HelperButton.Link) : null));
                }
            }
            InventoryV3HelperUI.MarkFirst(panel);

            host.Add(panel);
        }

        private void FillTheme(VisualElement host)
        {
            InventoryThemeScope scope = InventoryV3ThemeAssets.FindSceneScope();
            InventoryUITheme prefabTheme = InventoryV3ThemeAssets.PrefabTheme(InventoryV3ProductionUIv2Setup.V2Path);
            InventoryUITheme current = scope != null && scope.Theme != null ? scope.Theme : prefabTheme;
            VisualElement panel = InventoryV3HelperUI.Panel("Theme", out Label meta);
            meta.text = scope != null ? "Changes apply to this scene's screens straight away" : "No screens in the scene: changes apply to the screens template";

            var cards = InventoryV3HelperUI.Box("hlp-theme-cards");
            foreach (InventoryUITheme each in InventoryV3ThemeAssets.FindThemes().Where(value => !InventoryV3ThemeAssets.IsLegacy(value)))
            {
                InventoryUITheme captured = each;
                var card = InventoryV3HelperUI.Box("hlp-theme-card");
                if (each == current) card.AddToClassList("hlp-theme-card--selected");
                card.Add(Swatches(each));
                var row = InventoryV3HelperUI.Box("hlp-theme-row");
                row.Add(InventoryV3HelperUI.Text(ThemeName(each), "hlp-theme-name"));
                row.Add(InventoryV3HelperUI.Text(each == current ? "In use" : "Use", "hlp-theme-state"));
                card.Add(row);
                card.tooltip = AssetDatabase.GetAssetPath(each) + (InventoryV3ThemeAssets.IsShipped(each) ? "  (shipped — make your own copy to change colours)" : string.Empty);
                if (each != current) InventoryV3HelperUI.MakeClickable(card, () => Do(() => message = Use(scope, captured)));
                else InventoryV3HelperUI.MakeClickable(card, () => InventoryV3HelperUI.Select(captured));
                cards.Add(card);
            }
            var mine = InventoryV3HelperUI.Box("hlp-theme-card");
            mine.style.alignItems = Align.Center;
            mine.style.justifyContent = Justify.Center;
            mine.Add(InventoryV3HelperUI.Glyph("plus", "hlp-ico--blue"));
            mine.Add(InventoryV3HelperUI.Text("Make my own", "hlp-theme-name"));
            mine.Add(InventoryV3HelperUI.Text("Copies the theme in use", "hlp-row-detail"));
            if (current != null && !Application.isPlaying) InventoryV3HelperUI.MakeClickable(mine, () => Do(CreateMyTheme));
            cards.Add(mine);
            panel.Add(cards);

            var buttons = InventoryV3HelperUI.Box("hlp-actions");
            Button edit = InventoryV3HelperUI.Btn("Edit colours", () => InventoryV3HelperUI.Select(current), icon: "palette");
            edit.SetEnabled(current != null);
            buttons.Add(edit);
            Button apply = InventoryV3HelperUI.Btn("Apply to screens", () => Do(() => message = Use(scope, current)));
            apply.SetEnabled(current != null);
            buttons.Add(apply);
            if (InventoryV3SampleThemes.Names.Any(name => InventoryV3SampleThemes.Load(name) == null))
                buttons.Add(InventoryV3HelperUI.Btn("Add the sample themes", () => Do(() => message = InventoryV3SampleThemes.EnsureAll())));
            buttons.Add(InventoryV3HelperUI.Btn("Open themes folder", () => InventoryV3HelperUI.Select(AssetDatabase.LoadAssetAtPath<Object>(InventoryV3ThemeAssets.ThemesFolder)), InventoryV3HelperButton.Link));
            panel.Add(buttons);
            if (current != null && InventoryV3ThemeAssets.IsShipped(current))
                panel.Add(InventoryV3HelperUI.Note("This is a shipped theme. Make your own copy before changing colours, so updates never overwrite your work."));
            if (!string.IsNullOrEmpty(message)) panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, message, null));
            host.Add(panel);
        }

        /// <summary>"InventoryV3 Ember Theme" → "Ember".</summary>
        internal static string ThemeName(InventoryUITheme theme)
        {
            string name = theme.name.Replace("InventoryV3", string.Empty).Replace("Theme", string.Empty).Trim();
            name = ObjectNames.NicifyVariableName(name).Replace("Quest Forge", "QuestForge");
            return string.IsNullOrEmpty(name) ? theme.name : name;
        }

        private static VisualElement Swatches(InventoryUITheme theme)
        {
            var strip = InventoryV3HelperUI.Box("hlp-swatches");
            foreach (InventoryThemeColor role in new[] { InventoryThemeColor.Window, InventoryThemeColor.Surface, InventoryThemeColor.Accent,
                         InventoryThemeColor.TextPrimary, InventoryThemeColor.Gain })
            {
                var swatch = InventoryV3HelperUI.Box("hlp-swatch");
                Color color = theme.GetColor(role);
                swatch.style.backgroundColor = new Color(color.r, color.g, color.b, 1f);
                strip.Add(swatch);
            }
            return strip;
        }

        private static string Use(InventoryThemeScope scope, InventoryUITheme theme) => scope != null
            ? InventoryV3ThemeAssets.ApplyToUI(scope, theme)
            : InventoryV3ThemeAssets.ApplyToPrefabAsset(InventoryV3ProductionUIv2Setup.V2Path, theme);

        private void CreateMyTheme()
        {
            InventoryThemeScope scope = InventoryV3ThemeAssets.FindSceneScope();
            InventoryUITheme current = scope != null && scope.Theme != null ? scope.Theme : InventoryV3ThemeAssets.PrefabTheme(InventoryV3ProductionUIv2Setup.V2Path);
            if (current == null) return;
            string folder = string.IsNullOrEmpty(InventoryV3HelperSettings.instance.ContentFolder) ? "Assets"
                : InventoryV3ContentTypes.EnsureFolder(InventoryV3HelperSettings.instance.ContentFolder + "/Themes");
            InventoryUITheme created = scope != null
                ? InventoryV3ThemeAssets.CreateMyTheme(scope, folder)
                : InventoryV3ThemeAssets.Duplicate(current, folder, InventoryV3ThemeAssets.DefaultUserThemeName);
            if (created == null) return;
            message = scope != null ? $"Made {created.name} and applied it. Change its colours in the Inspector." : InventoryV3ThemeAssets.ApplyToPrefabAsset(InventoryV3ProductionUIv2Setup.V2Path, created);
            Selection.activeObject = created;
        }

        private void FillReadability(VisualElement host)
        {
            InventoryThemeScope scope = InventoryV3ThemeAssets.FindSceneScope();
            InventoryUITheme current = scope != null && scope.Theme != null ? scope.Theme : InventoryV3ThemeAssets.PrefabTheme(InventoryV3ProductionUIv2Setup.V2Path);
            if (current == null) return;
            VisualElement panel = InventoryV3HelperUI.Panel("Readability", out Label meta);
            meta.text = ThemeName(current);
            List<InventoryThemeContrastResult> results = InventoryThemeContrast.Check(current);
            List<InventoryThemeContrastResult> failures = results.Where(result => !result.Passes).ToList();
            if (failures.Count == 0)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Text is readable on every background", $"All {results.Count} colour pairs pass WCAG AA."));
            foreach (InventoryThemeContrastResult failure in failures)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, "Hard to read: " + failure, "Needs " + failure.Pair.Required.ToString("0.#") + " : 1", null,
                    InventoryV3HelperUI.Btn("Edit colours", () => InventoryV3HelperUI.Select(current))));
            if (current.FontAsset == null || current.SlotBackground == null)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, "No font or slot picture", "Parts of the screens fall back to Unity's defaults.", null,
                    InventoryV3HelperUI.Btn("Fill in", () => Do(() =>
                    {
                        InventoryV3QuestForgeThemeAssets.EnsureFontAsset(out TMPro.TMP_FontAsset font);
                        int filled = InventoryV3QuestForgeThemeAssets.FillMissingAssets(current, font);
                        AssetDatabase.SaveAssets();
                        message = $"Filled in {filled} missing picture(s) or font(s).";
                    }), InventoryV3HelperButton.Primary)));
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Preview in Game view
        // ---------------------------------------------------------------------------------------------------------

        private static readonly (string label, int width, int height)[] Sizes =
        {
            ("Desktop 1920×1080", 1920, 1080), ("Laptop 1440×900", 1440, 900), ("Ultrawide 2560×1080", 2560, 1080),
            ("Tablet 1024×768", 1024, 768), ("Phone 2340×1080", 2340, 1080)
        };

        private void FillPreview(VisualElement host)
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Preview in Game view");
            panel.Add(InventoryV3HelperUI.Note("Sets the Game view to a common screen size so you can check the screens fit. Press Play and open the bag to see them."));
            var row = InventoryV3HelperUI.Box("hlp-chiprow");
            foreach (var size in Sizes)
            {
                var captured = size;
                row.Add(InventoryV3HelperUI.Btn(size.label, () =>
                {
                    message = InventoryV3GameViewSize.Set(captured.width, captured.height, "Inventory V3 " + captured.label)
                        ? $"Game view set to {captured.label}."
                        : "Unity didn't let the Helper change the Game view size. Pick it from the Game view's size menu instead.";
                    theme.Rebuild();
                }, small: true, icon: "screen"));
            }
            panel.Add(row);
            host.Add(panel);
        }
    }

    /// <summary>Sets the Game view resolution (Unity has no public API, so this uses its internal size list carefully).</summary>
    internal static class InventoryV3GameViewSize
    {
        public static bool Set(int width, int height, string label)
        {
            try
            {
                Assembly editor = typeof(UnityEditor.Editor).Assembly;
                Type sizesType = editor.GetType("UnityEditor.GameViewSizes");
                Type sizeType = editor.GetType("UnityEditor.GameViewSize");
                Type sizeKind = editor.GetType("UnityEditor.GameViewSizeType");
                Type gameViewType = editor.GetType("UnityEditor.GameView");
                object sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
                object groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                MethodInfo getTotal = group.GetType().GetMethod("GetTotalCount");
                MethodInfo getSize = group.GetType().GetMethod("GetGameViewSize");
                int total = (int)getTotal.Invoke(group, null);
                int index = -1;
                for (int i = 0; i < total; i++)
                {
                    object size = getSize.Invoke(group, new object[] { i });
                    if ((int)sizeType.GetProperty("width").GetValue(size) == width && (int)sizeType.GetProperty("height").GetValue(size) == height &&
                        sizeType.GetProperty("sizeType").GetValue(size).ToString() == "FixedResolution") { index = i; break; }
                }
                if (index < 0)
                {
                    object fixedResolution = Enum.Parse(sizeKind, "FixedResolution");
                    object created = Activator.CreateInstance(sizeType, fixedResolution, width, height, label);
                    group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { created });
                    index = (int)getTotal.Invoke(group, null) - 1;
                }
                EditorWindow gameView = EditorWindow.GetWindow(gameViewType);
                PropertyInfo selected = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (selected == null) return false;
                selected.SetValue(gameView, index);
                gameView.Repaint();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
