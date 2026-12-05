using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Tools: release readiness, upkeep, demo-scene and integration jobs, languages and V2 migration — every Inventory V3
    /// menu command in one place, each explained, with a confirmation before anything that changes a lot.
    /// </summary>
    public sealed class InventoryV3ToolsPage : InventoryV3HelperPage
    {
        public const string PageId = "tools";
        private const string Root = "Tools/Malbers Animations/Inventory V3/";

        private sealed class Tool
        {
            public string Group, Icon, Title, Detail, Button, Menu, Confirm;
            public Action Run;
            public bool Danger;
            public Func<bool> Visible;
        }

        private static readonly Tool[] Tools =
        {
            // Upkeep
            new Tool { Group = "Upkeep", Icon = "pad", Title = "Rebuild button prompts", Detail = "Regenerates the keyboard and gamepad button icons used by the prompts.", Button = "Run", Menu = Root + "Maintenance/Build Control Prompt Sets" },
            new Tool { Group = "Upkeep", Icon = "palette", Title = "Recolour buttons in this scene", Detail = "Applies the theme's button colours to every Inventory V3 button in the open scene.", Button = "Run", Menu = Root + "Maintenance/Apply Button Themes In Scene" },
            new Tool { Group = "Upkeep", Icon = "palette", Title = "Add the sample themes", Detail = "Creates or refreshes the four sample themes (Ember, Glacier, High Contrast, Parchment).", Button = "Run", Menu = Root + "Maintenance/Build Sample Themes" },
            new Tool { Group = "Upkeep", Icon = "palette", Title = "Reset the QuestForge theme", Detail = "Puts the shipped theme's colours back. Your own themes are never touched.", Button = "Reset…", Menu = Root + "Maintenance/Reset QuestForge Theme", Danger = true,
                Confirm = "Restore every value of the shipped QuestForge theme?" },
            new Tool { Group = "Upkeep", Icon = "flame", Title = "Repair the status effect library", Detail = "Restores the 11 shipped effects' icons, visuals and catalog without touching your own effects.", Button = "Run", Menu = Root + "Status Effects/Create Or Repair Effect Library" },
            new Tool { Group = "Upkeep", Icon = "flame", Title = "Bloom-ready effects", Detail = "Makes the effects' hot cores, glows and bolts brighter than white, so a Bloom post-process makes them shine. Run it again to turn it off.",
                Button = "Toggle", Menu = Root + "Status Effects/Bloom-Ready Effects" },
            new Tool { Group = "Upkeep", Icon = "dice", Title = "Repair the loot assets", Detail = "Restores the shipped loot bag, beacon materials, Legendary chime and Loot Settings. Your changes to the settings are kept.", Button = "Run", Menu = Root + "Maintenance/Rebuild Loot Assets" },
            new Tool { Group = "Upkeep", Icon = "gem", Title = "Make gem-combine recipes", Detail = "Creates “3 lower gems → 1 higher gem” recipes for every gem.", Button = "Run", Menu = Root + "Maintenance/Generate Gem Combine Recipes" },
            new Tool { Group = "Upkeep", Icon = "sword", Title = "Repair Super Item inputs", Detail = "On the selected player: adds any missing attack and aim inputs for Super Item weapons.", Button = "Run", Menu = Root + "Maintenance/Repair Super Item Inputs On Selected Player" },
            new Tool { Group = "Upkeep", Icon = "user", Title = "Make the selection a practice target", Detail = "Turns the selected character into a target that takes hits and status effects but never fights back.", Button = "Run", Menu = Root + "Maintenance/Make Selected A Passive Practice Target" },

            // Demo scene
            new Tool { Group = "Demo scene", Icon = "wrench", Title = "Set up the demo scene", Detail = "Configures the Inventory V3 demo scene's objects and content. Use it on the demo scene only.", Button = "Run…", Menu = Root + "Demo/Configure Functional Demo",
                Confirm = "This changes a lot of objects in the open scene. Run it on the Inventory V3 demo scene only." },
            new Tool { Group = "Demo scene", Icon = "store", Title = "Demo shops", Detail = "Adds or refreshes the demo shopkeepers and their stock.", Button = "Apply", Menu = Root + "Maintenance/Apply Demo Shops" },
            new Tool { Group = "Demo scene", Icon = "flame", Title = "Demo status effects", Detail = "The poison trap, frost sword and practice targets.", Button = "Apply", Menu = Root + "Status Effects/Apply Demo Status Effects" },
            new Tool { Group = "Demo scene", Icon = "dice", Title = "Demo loot", Detail = "The loot table templates, the Loot Dummy and the Supply Crate.", Button = "Apply", Menu = Root + "Demo/Apply Demo Loot" },
            new Tool { Group = "Demo scene", Icon = "sword", Title = "Demo combat tuning", Detail = "+10 weapon damage and the Frostbite slow.", Button = "Apply", Menu = Root + "Maintenance/Apply Demo Combat Tuning" },
            new Tool { Group = "Demo scene", Icon = "refresh", Title = "Rebuild the screens and repair the demo", Detail = "Rebuilds the production screens template and re-links the demo scene, keeping its changes.", Button = "Rebuild…",
                Menu = Root + "Maintenance/Rebuild Production UI v2 And Repair Demo Scene", Confirm = "Rebuild the production screens template and repair the demo scene? Save your work first." },
            new Tool { Group = "Demo scene", Icon = "store", Title = "QuestForge shop demo", Detail = "Adds QuestForge reputation prices to the demo shops.", Button = "Apply", Menu = Root + "Maintenance/Apply QuestForge Shop Demo",
                Visible = () => InventoryQuestForgeIntegrationMenu.IsEnabled },
            new Tool { Group = "Demo scene", Icon = "link", Title = "QuestForge demo", Detail = "Sets up the QuestForge demo quests (built in Play Mode) in the open scene.", Button = "Apply", Menu = Root + "Integrations/Configure QuestForge Demo",
                Visible = () => InventoryQuestForgeIntegrationMenu.IsEnabled },

            // Languages
            new Tool { Group = "Languages", Icon = "globe", Title = "Export all text for translation", Detail = "Writes every player-facing string to a table your translators can fill in.", Button = "Export", Menu = Root + "Localization/Export String Table" },
            new Tool { Group = "Languages", Icon = "globe", Title = "Fake-translate the screens", Detail = "Swaps text for longer, accented text so you can spot labels that get cut off.", Button = "Run", Menu = Root + "Localization/Pseudo-Localise Text" },

            // Moving from V2
            new Tool { Group = "Moving from Inventory V2", Icon = "ship", Title = "Open V2 migration", Detail = "Converts V2 loot tables. Items are made fresh in V3.", Button = "Open", Menu = Root + "V2 Migration" },

            // Developer (collapsed)
            new Tool { Group = "Developer", Icon = "wrench", Title = "Setup and Validation window", Detail = "The original demo checklist window.", Button = "Open", Menu = Root + "Setup and Validation" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Build Production UI v2", Detail = "Regenerates the screens prefab from code. Loses demo-scene overrides — use Rebuild the screens instead.", Button = "Build…", Danger = true,
                Menu = Root + "Maintenance/Build Production UI v2", Confirm = "This regenerates the prefab and drops the demo scene's changes to it. Use 'Rebuild the screens and repair the demo' unless you know you need this." },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Refresh the original (v1) screens template", Detail = "Rebuilds the frozen v1 template.", Button = "Run", Menu = Root + "Maintenance/Refresh Production UI Template" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Convert the demo scene to the production screens", Detail = "One-off conversion from v1 to v2.", Button = "Run…", Menu = Root + "Maintenance/Convert Demo Scene To Production UI v2",
                Confirm = "Convert the open demo scene to the production screens?" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Apply UI anchors (v1)", Detail = "Adds test anchors to the v1 screens.", Button = "Run", Menu = Root + "Maintenance/Apply UI Anchors (v1)" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Build the controls panel prefab", Detail = "Rebuilds the rebinding panel prefab.", Button = "Run", Menu = Root + "Maintenance/Build Controls Panel Prefab" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Set up the crafting station window", Detail = "Bakes the station window into the prefab and the demo scene.", Button = "Run", Menu = Root + "Maintenance/Set Up Crafting Station Window" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Build the QuestForge theme assets", Detail = "Rebuilds the font asset and sprites the QuestForge theme uses.", Button = "Run", Menu = Root + "Maintenance/Build QuestForge Theme Assets" },
            new Tool { Group = "Developer", Icon = "wrench", Title = "Build the UI kit gallery", Detail = "A scene showing every kit widget.", Button = "Run", Menu = Root + "Development/Build UI Kit Gallery" },
        };

        private string message;
        private InventoryV3HelperSection body;

        public override string Id => PageId;
        public override string Title => "Tools";
        public override string Icon => "wrench";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Ship;

        protected override void BuildPage()
        {
            Content.Add(Header("Tools", "Release checks, upkeep, demo and language jobs that used to be spread across menus. Each one says what it does, and asks before anything big.",
                out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Save a release report", () => InventoryV3SupportReportService.ExportWithDialog(Status.Audit), icon: "copy"));
            actions.Add(InventoryV3HelperUI.Btn("Open Test Runner", () => EditorApplication.ExecuteMenuItem("Window/General/Test Runner")));
            body = Section(FillBody);
        }

        public override void Refresh() => body.Rebuild();

        public override IEnumerable<InventoryV3HelperCommand> Commands =>
            Tools.Where(tool => tool.Visible == null || tool.Visible())
                .Select(tool => new InventoryV3HelperCommand("TOOLS", tool.Title, tool.Group, tool.Icon, () => { Frame.Select(PageId); Run(tool); }, tool.Detail + " " + tool.Menu));

        private void FillBody(VisualElement host)
        {
            FillRelease(host);
            if (!string.IsNullOrEmpty(message))
            {
                VisualElement done = InventoryV3HelperUI.Panel("Done");
                done.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, message, null));
                host.Add(done);
            }

            var split = InventoryV3HelperUI.Box("hlp-split");
            var left = InventoryV3HelperUI.Box("hlp-split-main");
            var right = InventoryV3HelperUI.Box("hlp-split-side");
            left.Add(GroupPanel("Upkeep"));
            right.Add(GroupPanel("Demo scene"));
            right.Add(IntegrationsPanel());
            split.Add(left);
            split.Add(right);
            host.Add(split);
            host.Add(GroupPanel("Languages"));
            host.Add(GroupPanel("Moving from Inventory V2"));

            VisualElement developer = InventoryV3HelperUI.Panel("Developer");
            Foldout fold = InventoryV3HelperUI.Fold("Tools for working on Inventory V3 itself", "Malbers.InventoryV3.Helper.Tools.Developer");
            foreach (Tool tool in Tools.Where(value => value.Group == "Developer" && (value.Visible == null || value.Visible()))) fold.Add(ToolRow(tool));
            developer.Add(fold);
            host.Add(developer);
        }

        private void FillRelease(VisualElement host)
        {
            InventoryV3ReleaseReadiness release = InventoryV3ReleaseReadinessService.Evaluate(Status.Audit);
            VisualElement panel = InventoryV3HelperUI.Panel("Ready to ship?", out Label meta);
            meta.text = "Build target: " + release.BuildTarget;
            Scene scene = SceneManager.GetActiveScene();
            panel.Add(InventoryV3HelperUI.StatusRow(release.BlockingErrors == 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error,
                $"Health {release.HealthScore}", release.BlockingErrors == 0 ? "No errors." : $"{release.BlockingErrors} error{(release.BlockingErrors == 1 ? string.Empty : "s")} to fix first.", null,
                release.BlockingErrors > 0 ? InventoryV3HelperUI.Btn("Open Health", () => Frame.Select<InventoryV3HealthPage>(), InventoryV3HelperButton.Primary) : null));
            panel.Add(InventoryV3HelperUI.StatusRow(release.ActiveSceneInBuild ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                release.ActiveSceneInBuild ? "This scene is in the build" : "This scene isn't in the build",
                $"{release.EnabledSceneCount} scene{(release.EnabledSceneCount == 1 ? string.Empty : "s")} in Build Settings.", null,
                !release.ActiveSceneInBuild && !string.IsNullOrEmpty(scene.path) ? InventoryV3HelperUI.Btn("Add it", () => Do(() => AddToBuild(scene.path))) : null));
            panel.Add(InventoryV3HelperUI.StatusRow(release.TemplatePresent ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error,
                release.TemplatePresent ? "Screens template found" : "Screens template missing", release.TemplatePresent ? null : "Reinstall Inventory V3 or run Rebuild the screens."));
            panel.Add(InventoryV3HelperUI.StatusRow(release.QuestForgeConsistent ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error,
                release.QuestForgeConsistent ? "Integrations are consistent" : "QuestForge is turned on but not installed", release.QuestForgeConsistent ? null : "Turn it off under Works with."));
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "Test on real gamepads before you ship",
                "Xbox, PlayStation and a generic pad, on a real build.", null,
                InventoryV3HelperUI.Btn("Open docs", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link)));
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        private static void AddToBuild(string path)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(value => value.path == path);
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private VisualElement GroupPanel(string group)
        {
            VisualElement panel = InventoryV3HelperUI.Panel(group);
            foreach (Tool tool in Tools.Where(value => value.Group == group && (value.Visible == null || value.Visible()))) panel.Add(ToolRow(tool));
            InventoryV3HelperUI.MarkFirst(panel);
            return panel;
        }

        private VisualElement ToolRow(Tool tool)
        {
            var row = InventoryV3HelperUI.Box("hlp-row");
            VisualElement icon = InventoryV3HelperUI.Glyph(tool.Icon, "hlp-row-icon");
            row.Add(icon);
            var text = InventoryV3HelperUI.Box("hlp-row-text");
            text.Add(InventoryV3HelperUI.Text(tool.Title, "hlp-row-label"));
            text.Add(InventoryV3HelperUI.Text(tool.Detail, "hlp-row-detail"));
            row.Add(text);
            Button button = InventoryV3HelperUI.Btn(tool.Button, () => Run(tool), tool.Danger ? InventoryV3HelperButton.Danger : InventoryV3HelperButton.Secondary, true,
                tooltip: tool.Menu.Replace("/", " > "));
            button.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            row.Add(button);
            return row;
        }

        private void Run(Tool tool)
        {
            if (!string.IsNullOrEmpty(tool.Confirm) && !EditorUtility.DisplayDialog(tool.Title, tool.Confirm, tool.Button.TrimEnd('…'), "Cancel")) return;
            Do(() =>
            {
                bool ran = tool.Run != null ? RunAction(tool.Run) : EditorApplication.ExecuteMenuItem(tool.Menu);
                message = ran ? tool.Title + " — done. Details are in the Console." : tool.Title + " isn't available right now (check the selection or the open scene).";
            });
        }

        private static bool RunAction(Action action)
        {
            action();
            return true;
        }

        private VisualElement IntegrationsPanel()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Works with");
            InventoryV3ProjectSnapshot project = Status.Project;
            bool malbers = project != null && project.MalbersAvailable;
            panel.Add(InventoryV3HelperUI.StatusRow(malbers ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Animal Controller",
                malbers ? "Found — characters, stats, Super Item weapons and interactions." : "Not found. Inventory V3 needs Malbers' Animal Controller."));
            bool installed = InventoryQuestForgeIntegrationMenu.IsInstalled;
            bool enabled = InventoryQuestForgeIntegrationMenu.IsEnabled;
            Button toggle = enabled
                ? InventoryV3HelperUI.Btn("Turn off…", () => { if (InventoryQuestForgeIntegrationMenu.ConfirmAndDisable()) Frame.RefreshNow(); })
                : InventoryV3HelperUI.Btn("Turn on…", () => { if (InventoryQuestForgeIntegrationMenu.ConfirmAndEnable()) Frame.RefreshNow(); }, InventoryV3HelperButton.Primary);
            toggle.SetEnabled(enabled || installed);
            panel.Add(InventoryV3HelperUI.StatusRow(enabled && installed ? InventoryV3HelperState.Pass : installed ? InventoryV3HelperState.Info : enabled ? InventoryV3HelperState.Error : InventoryV3HelperState.Info,
                "QuestForge", enabled && installed ? "Turned on — quest rewards, reputation prices and QuestForge dialogue for shops."
                    : installed ? "Installed but turned off." : enabled ? "Turned on but not installed. Turn it off." : "Not installed. Everything works without it.", null, toggle));
            if (enabled && installed && Status.HasInventory)
                panel.Add(InventoryV3HelperUI.Btn("Relink QuestForge in this scene", () => Do(() => InventoryV3ProductionUISetupPlanner.Execute(Status.Core.gameObject)), small: true,
                    tooltip: "Re-runs the screens repair, which links the scene's QuestForge quest reporter when there's exactly one."));
            InventoryV3HelperUI.MarkFirst(panel);
            return panel;
        }
    }
}
