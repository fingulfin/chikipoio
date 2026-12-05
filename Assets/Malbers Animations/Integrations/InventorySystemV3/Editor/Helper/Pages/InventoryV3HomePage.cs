using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Home: says what to do next. Its title and main button follow the scene — start a test scene with Steve, add Inventory V3,
    /// fix what's left, save, play — with the setup trail, area cards, Next steps and project counts below.
    /// </summary>
    public sealed class InventoryV3HomePage : InventoryV3HelperPage
    {
        public const string PageId = "home";
        private const string StarterPref = "Malbers.InventoryV3.Helper.StarterContent";

        private Label title, lede;
        private VisualElement actions;
        private InventoryV3HelperSection requirements, result, start, trail, areas, split;
        private InventoryV3OneClickResult lastResult;

        public override string Id => PageId;
        public override string Title => "Home";
        public override string Icon => "home";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Home;

        protected override void BuildPage()
        {
            Content.Add(Header("Home", string.Empty, out title, out lede, out actions));
            requirements = Section(FillRequirements);
            result = Section(FillResult);
            start = Section(FillStart);
            trail = Section(FillTrail);
            areas = Section(FillAreas);
            split = Section(FillSplit);
        }

        public override void Refresh()
        {
            FillHero();
            requirements.Rebuild();
            result.Rebuild();
            start.Rebuild();
            trail.Rebuild();
            areas.Rebuild();
            split.Rebuild();
        }

        public override bool HandleEscape()
        {
            if (lastResult == null) return false;
            lastResult = null;
            result.Rebuild();
            return true;
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Set up a test scene with Steve", "Home", "user", SetUpTestScene,
                    "fresh new start begin create test scene steve animal controller one click");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Add Inventory V3 to this scene (One-Click Setup)", "Home", "bolt",
                    () => RunOneClick(null), "one click setup install add inventory player wire repair");
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // Hero: title and main button follow the scene
        // ---------------------------------------------------------------------------------------------------------

        private void FillHero()
        {
            InventoryV3SceneReport s = Status;
            actions.Clear();
            List<NextStep> steps = BuildSteps(s);
            int fixable = steps.Count(step => step.Automatic);

            if (s.Playing)
            {
                Set("Playing", "The game is running. Give yourself items, try status effects and open any screen from Play Test.");
                actions.Add(InventoryV3HelperUI.Btn("Open Play Test", () => Frame.Select<InventoryV3PlayTestPage>(), InventoryV3HelperButton.Primary, icon: "play"));
            }
            else if (s.PrefabStage)
            {
                Set("Editing a prefab", "Close the prefab to set up a scene. Content pages (Create, Library) work as normal.");
                actions.Add(InventoryV3HelperUI.Btn("Close prefab", StageUtility.GoToMainStage, InventoryV3HelperButton.Primary));
            }
            else if (s.IsFresh)
            {
                Set("Start in this scene", "Two clicks to something you can play: a test scene with Steve, the inventory screens, controls and saves — and a few things to try.");
            }
            else if (!s.HasInventory && s.CoreCount > 1)
            {
                Set("Keep one inventory", $"This scene has {s.CoreCount} inventories. Delete the extra ones, then come back here.");
                actions.Add(InventoryV3HelperUI.Btn("Select them", () => Selection.objects = InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(SceneManager.GetActiveScene())
                    .Select(value => (UnityEngine.Object)value.gameObject).ToArray(), InventoryV3HelperButton.Primary));
            }
            else if (!s.HasInventory)
            {
                Set("Add Inventory V3 to this scene", s.Player != null
                    ? $"Found {s.Player.name}. One click adds the inventory screens, wires {s.Player.name} up, sets up controls and saves — all as one Undo step."
                    : "One click adds the inventory screens, controls and saves. Add an Animal Controller character first so it can be wired up too.");
                actions.Add(InventoryV3HelperUI.Btn("Add Inventory V3", () => RunOneClick(s.Player), InventoryV3HelperButton.Primary, icon: "bolt"));
                actions.Add(InventoryV3HelperUI.Btn("Open guide", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            }
            else if (steps.Any(step => step.Blocking))
            {
                int count = steps.Count(step => step.Blocking);
                Set(count <= 2 ? "Almost ready to play" : "A few things to set up",
                    count == 1 ? "Inventory V3 is in this scene. One thing still needs a look." : $"Inventory V3 is in this scene. {count} things still need a look — most have a Fix button.");
                if (fixable > 0)
                    actions.Add(InventoryV3HelperUI.Btn(fixable == 1 ? "Fix it" : $"Fix {fixable} things", FixEverything, InventoryV3HelperButton.Primary, icon: "bolt"));
                actions.Add(InventoryV3HelperUI.Btn("Run One-Click Setup again", () => RunOneClick(s.Player)));
                actions.Add(InventoryV3HelperUI.Btn("Open guide", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            }
            else if (!s.SceneHasFile || s.SceneDirty)
            {
                Set("Ready — save the scene", "Everything is set up. Save the scene so you keep it, then press Play and open the bag with I (Start on a gamepad).");
                actions.Add(InventoryV3HelperUI.Btn("Save scene", SaveScene, InventoryV3HelperButton.Primary, icon: "save"));
                actions.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, icon: "play"));
            }
            else
            {
                Set("Ready to play", "Press Play and open the bag with I (Start on a gamepad). Next: create your own items, or add chests and shops from Scene.");
                actions.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, InventoryV3HelperButton.Primary, icon: "play"));
                actions.Add(InventoryV3HelperUI.Btn("Create an item", () => Frame.Select<InventoryV3CreatePage>("weapon"), icon: "plus"));
                actions.Add(InventoryV3HelperUI.Btn("Add to scene", () => Frame.Select<InventoryV3ScenePage>(), icon: "cube"));
            }
        }

        private void Set(string heading, string text)
        {
            title.text = heading;
            lede.text = text;
            lede.EnableInClassList("hlp-hidden", string.IsNullOrEmpty(text));
        }

        // ---------------------------------------------------------------------------------------------------------
        // One-Click result
        // ---------------------------------------------------------------------------------------------------------

        private void FillResult(VisualElement host)
        {
            if (lastResult == null) return;
            VisualElement panel = InventoryV3HelperUI.Panel(string.IsNullOrEmpty(lastResult.SceneName) ? "One-Click Setup" : $"One-Click Setup — {lastResult.SceneName}", out Label meta, !lastResult.Succeeded);
            meta.text = lastResult.Succeeded ? "Done · Ctrl+Z undoes the Inventory V3 part" : "Something needs a look";
            var close = new Button(() => { lastResult = null; result.Rebuild(); }) { text = "✕", tooltip = "Close (Esc)" };
            close.AddToClassList("hlp-close");
            InventoryV3HelperUI.AddHeadButton(panel, close);
            foreach (InventoryV3OneClickLine line in lastResult.Lines)
                panel.Add(InventoryV3HelperUI.StatusRow(line.State, line.Label, line.Detail));
            InventoryV3HelperUI.MarkFirst(panel);
            if (lastResult.Log.Count > 0)
            {
                Foldout fold = InventoryV3HelperUI.Fold("Everything it did", null);
                fold.AddToClassList("hlp-log");
                foreach (string line in lastResult.Log) fold.Add(InventoryV3HelperUI.Text("•  " + line, "hlp-log-line"));
                panel.Add(fold);
            }
            if (lastResult.Succeeded)
            {
                var row = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
                row.Add(InventoryV3HelperUI.Btn("Save scene", SaveScene, InventoryV3HelperButton.Primary, true, icon: "save"));
                row.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, small: true, icon: "play"));
                if (lastResult.Player != null)
                    row.Add(InventoryV3HelperUI.Btn("Select " + lastResult.Player.name, () => InventoryV3HelperUI.Select(lastResult.Player), InventoryV3HelperButton.Link, true));
                panel.Add(row);
            }
            host.Add(panel);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Fresh scene: start with Steve
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Project settings V3 needs (Input System, TextMeshPro, tag, layer). Shown only when one is missing.</summary>
        private void FillRequirements(VisualElement host)
        {
            List<InventoryV3Requirement> missing = InventoryV3Requirements.Check().Where(value => !value.Met).ToList();
            if (missing.Count == 0) return;
            VisualElement panel = InventoryV3HelperUI.Panel("Project setup", $"{missing.Count} to fix", attention: true);
            foreach (InventoryV3Requirement requirement in missing)
            {
                InventoryV3Requirement captured = requirement;
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, captured.Name, captured.Detail, null,
                    InventoryV3HelperUI.Btn(captured.FixLabel, () => { captured.Fix(); Frame.RefreshNow(); }, InventoryV3HelperButton.Primary)));
            }
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        private void FillStart(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (s.Playing || s.PrefabStage || !s.IsFresh) return;

            VisualElement panel = InventoryV3HelperUI.Panel("Start with a test scene", out Label meta);
            meta.text = "Recommended";
            var body = InventoryV3HelperUI.Box("hlp-start");
            var art = InventoryV3HelperUI.Box("hlp-start-art");
            VisualElement glyph = InventoryV3HelperUI.Box("hlp-start-glyph");
            glyph.style.backgroundImage = InventoryV3HelperUI.Icon("user");
            art.Add(glyph);
            body.Add(art);
            var text = InventoryV3HelperUI.Box("hlp-start-text");
            bool available = InventoryV3OneClickSetup.TestSceneAvailable;
            text.Add(InventoryV3HelperUI.Text(available
                ? "Runs Animal Controller's Create Test Scene (Steve) — ground, camera and Steve — then adds Inventory V3: the inventory screens, Steve wired up, controls and saves."
                : "Animal Controller's Create Test Scene (Steve) isn't in this project. Add your own character to the scene, then use Add Inventory V3.", "hlp-panel-note"));
            if (available)
            {
                var toggleRow = InventoryV3HelperUI.Box("hlp-toggle-row");
                var starter = new Toggle { value = EditorPrefs.GetBool(StarterPref, true) };
                starter.RegisterValueChangedCallback(change => EditorPrefs.SetBool(StarterPref, change.newValue));
                toggleRow.Add(starter);
                toggleRow.Add(InventoryV3HelperUI.Text("Add a few things to try: a chest of supplies, a shop and some gold", "hlp-toggle-label"));
                text.Add(toggleRow);
                var buttons = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
                buttons.Add(InventoryV3HelperUI.Btn("Set up a test scene with Steve", SetUpTestScene, InventoryV3HelperButton.Primary, icon: "user"));
                if (!SceneIsEmpty())
                    buttons.Add(InventoryV3HelperUI.Btn("Start from a new scene", () => { if (NewScene()) SetUpTestScene(); },
                        tooltip: "Makes a new, empty scene first (you'll be asked to save this one if it has changes)."));
                text.Add(buttons);
                if (!SceneIsEmpty())
                    text.Add(InventoryV3HelperUI.Hint("The test scene is added to the open scene. Use Start from a new scene for a clean one.", true));
            }
            body.Add(text);
            panel.Add(body);
            host.Add(panel);

            VisualElement own = InventoryV3HelperUI.Panel("Using your own character?");
            own.Add(InventoryV3HelperUI.Note("Put your Animal Controller character in the scene and select it, then add Inventory V3. It's wired up the same way as Steve."));
            GameObject selected = Selection.activeGameObject;
            MAnimal animal = selected != null ? selected.GetComponentInParent<MAnimal>(true) : null;
            var ownRow = InventoryV3HelperUI.Box("hlp-actions");
            Button add = InventoryV3HelperUI.Btn(animal != null ? $"Add Inventory V3 for {animal.name}" : "Add Inventory V3 for the selected character",
                () => RunOneClick(animal != null ? animal.gameObject : null), icon: "bolt");
            add.SetEnabled(animal != null);
            ownRow.Add(add);
            own.Add(ownRow);
            host.Add(own);
        }

        private static bool SceneIsEmpty()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return true;
            return scene.GetRootGameObjects().All(root => root.GetComponent<Camera>() != null || root.GetComponent<Light>() != null);
        }

        private static bool NewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            return true;
        }

        private void SetUpTestScene()
        {
            if (!SceneIsEmpty() && !EditorUtility.DisplayDialog("Set up a test scene with Steve",
                    $"This adds ground, a camera, Steve and Inventory V3 to '{SceneManager.GetActiveScene().name}', which already has objects in it.",
                    "Add to this scene", "Cancel")) return;
            lastResult = InventoryV3OneClickSetup.SetUpTestScene(EditorPrefs.GetBool(StarterPref, true));
            if (lastResult.Player != null) Selection.activeGameObject = lastResult.Player;
            Frame.RefreshNow();
        }

        private void RunOneClick(GameObject player)
        {
            lastResult = InventoryV3OneClickSetup.Run(player, false);
            Frame.RefreshNow();
        }

        private void FixEverything()
        {
            InventoryV3SceneReport s = Status;
            if (!s.HasInventory || !s.UiReady || (s.Player != null && !s.PlayerReady) || !s.ControlsReady || !s.SavesReady)
                lastResult = InventoryV3OneClickSetup.Run(s.Player, false);
            InventoryV3ProjectScanner.Invalidate();
            InventoryV3HelperFixes.FixAll(InventoryV3ProjectAuditService.Scan(true).Result.Issues);
            Frame.RefreshNow();
        }

        private static void SaveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;
            if (string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene, string.Empty, false);
            else EditorSceneManager.SaveScene(scene);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Trail, areas, next steps, counts
        // ---------------------------------------------------------------------------------------------------------

        private void FillTrail(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (s.Playing || s.IsFresh) return;
            int content = s.Blocking(InventoryV3HelperArea.Content);
            var stops = new List<InventoryV3TrailStop>
            {
                new InventoryV3TrailStop("Inventory UI", !s.HasInventory ? "Not added yet" : s.UiReady ? (s.UiIsV2 ? "Screens in scene" : "Original screens") : "Needs a repair",
                    !s.HasInventory ? InventoryV3TrailState.Todo : s.UiReady ? InventoryV3TrailState.Done : InventoryV3TrailState.Attention,
                    () => Frame.Select<InventoryV3ScreensPage>()),
                new InventoryV3TrailStop("Player", s.Player != null && s.PlayerReady ? $"{s.Player.name} is wired up" : s.PlayerNote,
                    s.PlayerReady ? InventoryV3TrailState.Done : s.Player != null && s.HasInventory ? InventoryV3TrailState.Attention : InventoryV3TrailState.Todo,
                    () => { if (s.Player != null) InventoryV3HelperUI.Select(s.Player); }),
                new InventoryV3TrailStop("Controls", !s.HasInventory ? "After the screens" : s.ControlsReady ? "Keyboard, mouse, gamepad" : "Needs setting up",
                    !s.HasInventory ? InventoryV3TrailState.Todo : s.ControlsReady ? InventoryV3TrailState.Done : InventoryV3TrailState.Attention,
                    () => Frame.Select<InventoryV3ControlsPage>()),
                new InventoryV3TrailStop("Content", content == 0 ? $"{s.Project?.Items.Count ?? 0} items, all fine" : $"{content} to look at",
                    content == 0 ? InventoryV3TrailState.Done : InventoryV3TrailState.Attention, () => Frame.Select<InventoryV3LibraryPage>("problems")),
                new InventoryV3TrailStop("Saves", s.SavesReady ? (s.AutoSave ? "Autosave on" : "Autosave off") : "No save system yet",
                    s.SavesReady ? InventoryV3TrailState.Done : InventoryV3TrailState.Todo, () => Frame.Select<InventoryV3SavesPage>()),
                new InventoryV3TrailStop("Save scene", !s.SceneHasFile ? "Not saved yet" : s.SceneDirty ? "Unsaved changes" : "Saved",
                    s.SceneHasFile && !s.SceneDirty ? InventoryV3TrailState.Done : InventoryV3TrailState.Todo, SaveScene)
            };
            VisualElement panel = InventoryV3HelperUI.Panel("Setup trail", out Label meta);
            meta.text = $"{stops.Count(stop => stop.State == InventoryV3TrailState.Done)} of {stops.Count} done";
            panel.Add(InventoryV3HelperUI.Trail(stops));
            host.Add(panel);
        }

        private void FillAreas(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (s.IsFresh && !s.Playing) return;
            host.Add(InventoryV3HelperUI.Text("Areas", "hlp-section-title"));
            var cards = InventoryV3HelperUI.Box("hlp-cards");
            int contentProblems = s.Blocking(InventoryV3HelperArea.Content);
            InventoryV3ProjectSnapshot p = s.Project;
            InventoryThemeScope scope = s.HasInventory ? InventoryV3ThemeAssets.FindSceneScope() : null;

            cards.Add(InventoryV3HelperUI.Card("Screens & Themes", !s.HasInventory ? InventoryV3HelperState.Info : s.UiReady && s.Blocking(InventoryV3HelperArea.Screens) == 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                !s.HasInventory ? "Not added" : s.UiReady ? "Ready" : "Repair",
                new[] { !s.HasInventory ? "No inventory screens yet" : s.UiIsV2 ? "Production screens in the scene" : "Original (v1) screens in the scene",
                        scope != null && scope.Theme != null ? "Theme: " + InventoryV3ScreensPage.ThemeName(scope.Theme) : string.Empty }, "Open", () => Frame.Select<InventoryV3ScreensPage>()));
            cards.Add(InventoryV3HelperUI.Card("Player", s.PlayerReady ? InventoryV3HelperState.Pass : s.Player != null && s.HasInventory ? InventoryV3HelperState.Warn : InventoryV3HelperState.Info,
                s.PlayerReady ? "Ready" : s.Player != null && s.HasInventory ? "Wire up" : "None",
                new[] { s.Player != null ? s.Player.name + " (Animal Controller)" : s.PlayerNote, s.PlayerReady ? "Bag, equipment, stats and pickups" : string.Empty },
                s.Player != null ? "Select" : "Add one", () => { if (s.Player != null) InventoryV3HelperUI.Select(s.Player); }));
            cards.Add(InventoryV3HelperUI.Card("Controls", !s.HasInventory ? InventoryV3HelperState.Info : s.ControlsReady ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                !s.HasInventory ? "Not added" : s.ControlsReady ? "Ready" : "Set up",
                new[] { "Keyboard, mouse & gamepad", s.ControlsWarnings > 0 ? $"{s.ControlsWarnings} tip{(s.ControlsWarnings == 1 ? string.Empty : "s")}" : string.Empty }, "Open", () => Frame.Select<InventoryV3ControlsPage>()));
            cards.Add(InventoryV3HelperUI.Card("Content", contentProblems == 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                contentProblems == 0 ? "Fine" : $"{contentProblems} to fix",
                new[] { p != null ? $"{p.Items.Count} items · {p.RecipeCount} recipes · {p.VendorCount} shops" : string.Empty,
                        contentProblems > 0 ? FirstMessage(s, InventoryV3HelperArea.Content) : string.Empty },
                contentProblems > 0 ? "Review" : "Open Library", () => Frame.Select<InventoryV3LibraryPage>(contentProblems > 0 ? "problems" : null)));
            InventoryV3ValidationResult health = s.Audit.Result;
            cards.Add(InventoryV3HelperUI.Card("Health", health.ErrorCount > 0 ? InventoryV3HelperState.Error : health.WarningCount > 0 ? InventoryV3HelperState.Warn : InventoryV3HelperState.Pass,
                health.HealthScore.ToString(), new[] { $"{health.ErrorCount} errors · {health.WarningCount} warnings", "Checked " + s.Audit.ScannedAtUtc.ToLocalTime().ToString("HH:mm") },
                "Full check", () => Frame.Select<InventoryV3HealthPage>()));
            cards.Add(InventoryV3HelperUI.Card("Saves", s.SavesReady ? InventoryV3HelperState.Pass : InventoryV3HelperState.Info, s.SavesReady ? (s.AutoSave ? "Autosave" : "Manual") : "Not set up",
                new[] { s.SavesReady ? "Progress is kept between sessions" : "Nothing is saved between sessions yet" }, "Open", () => Frame.Select<InventoryV3SavesPage>()));
            host.Add(cards);
        }

        private static string FirstMessage(InventoryV3SceneReport s, InventoryV3HelperArea area)
        {
            InventoryV3ValidationIssue issue = s.Issues(area).FirstOrDefault(value => value.Severity >= InventoryV3IssueSeverity.Warning);
            if (issue == null) return string.Empty;
            string text = InventoryV3HelperFixes.Where(issue);
            return text.Length > 60 ? text.Substring(0, 57) + "…" : text;
        }

        private void FillSplit(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (s.IsFresh && !s.Playing) return;
            var row = InventoryV3HelperUI.Box("hlp-split");

            VisualElement next = InventoryV3HelperUI.Panel("Next steps", out Label meta);
            next.AddToClassList("hlp-split-main");
            List<NextStep> steps = BuildSteps(s);
            meta.text = steps.Count == 0 ? "All done" : $"{steps.Count} left";
            if (steps.Count == 0)
                next.Add(InventoryV3HelperUI.Note("Nothing to do. Press Play and open the bag with I (Start on a gamepad), or create your own items."));
            foreach (NextStep step in steps.Take(6))
            {
                NextStep captured = step;
                next.Add(InventoryV3HelperUI.Step(step.Title, step.Where, step.Action, captured.Run != null ? () => Do(captured.Run) : (Action)null, step.Automatic));
            }
            InventoryV3HelperUI.MarkFirst(next, "hlp-step", "hlp-step--first");
            if (steps.Count > 6) next.Add(InventoryV3HelperUI.Btn($"See all {steps.Count} in Health", () => Frame.Select<InventoryV3HealthPage>(), InventoryV3HelperButton.Link, true));
            row.Add(next);

            VisualElement counts = InventoryV3HelperUI.Panel("In this project");
            counts.AddToClassList("hlp-split-side");
            var tiles = InventoryV3HelperUI.Box("hlp-counts");
            InventoryV3ProjectSnapshot p = s.Project;
            tiles.Add(InventoryV3HelperUI.CountTile((p?.Items.Count ?? 0).ToString(), "Items"));
            tiles.Add(InventoryV3HelperUI.CountTile((p?.RecipeCount ?? 0).ToString(), "Recipes"));
            tiles.Add(InventoryV3HelperUI.CountTile((p?.VendorCount ?? 0).ToString(), "Shops"));
            tiles.Add(InventoryV3HelperUI.CountTile((p?.LootTableCount ?? 0).ToString(), "Loot tables"));
            tiles.Add(InventoryV3HelperUI.CountTile(AssetDatabase.FindAssets("t:InventoryStatusEffectDefinition").Length.ToString(), "Effects"));
            tiles.Add(InventoryV3HelperUI.CountTile(InventoryV3ThemeAssets.FindThemes().Count(theme => !InventoryV3ThemeAssets.IsLegacy(theme)).ToString(), "Themes"));
            counts.Add(tiles);
            var links = InventoryV3HelperUI.Box("hlp-links");
            links.Add(InventoryV3HelperUI.Btn("Open Library", () => Frame.Select<InventoryV3LibraryPage>(), InventoryV3HelperButton.Link, true));
            links.Add(InventoryV3HelperUI.Btn("Create…", () => Frame.Select<InventoryV3CreatePage>(), InventoryV3HelperButton.Link, true));
            counts.Add(links);
            row.Add(counts);
            host.Add(row);
        }

        private sealed class NextStep
        {
            public string Title, Where, Action;
            public Action Run;
            public bool Automatic, Blocking = true;
        }

        private List<NextStep> BuildSteps(InventoryV3SceneReport s)
        {
            var steps = new List<NextStep>();
            if (s.Playing || s.PrefabStage || s.IsFresh) return steps;
            if (!s.HasInventory && s.CoreCount <= 1)
                steps.Add(new NextStep { Title = "Add Inventory V3 to this scene", Where = "One-Click Setup", Action = "Add", Automatic = true, Run = () => lastResult = InventoryV3OneClickSetup.Run(s.Player, false) });
            if (s.HasInventory && !s.UiReady)
                steps.Add(new NextStep { Title = "Repair the inventory screens", Where = "Screens & Themes", Action = "Repair", Automatic = true, Run = () => InventoryV3ProductionUISetupPlanner.Execute(s.Core.gameObject) });
            if (s.HasInventory && s.Player == null)
                steps.Add(new NextStep
                {
                    Title = s.PlayerCandidates > 1 ? "Several characters: select the player, then wire it up" : "Add an Animal Controller character",
                    Where = s.PlayerCandidates > 1 ? "Select it in the Hierarchy" : "Drop your character into the scene", Action = "Use selected",
                    Run = () =>
                    {
                        MAnimal animal = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<MAnimal>(true) : null;
                        if (animal != null) lastResult = InventoryV3OneClickSetup.Run(animal.gameObject, false);
                    }
                });
            if (s.HasInventory && s.Player != null && !s.PlayerReady)
                steps.Add(new NextStep { Title = $"Wire {s.Player.name} to the inventory", Where = s.PlayerNote, Action = "Fix", Automatic = true,
                    Run = () => InventoryV3PlayerSetupPlanner.Execute(s.Player, InventoryV3SetupTemplate.FullFeature) });
            if (s.HasInventory && !s.ControlsReady)
                steps.Add(new NextStep { Title = "Set up keyboard, mouse and gamepad", Where = "Controls", Action = "Fix", Automatic = true,
                    Run = () => InventoryV3ControllerSetupPlanner.Execute(null) });
            if (s.HasInventory && !s.SavesReady && s.Player != null && s.PlayerReady)
                steps.Add(new NextStep { Title = "Add a save system so progress is kept", Where = "Saves", Action = "Add", Automatic = true,
                    Run = () => InventoryV3PlayerSetupPlanner.Execute(s.Player, InventoryV3SetupTemplate.FullFeature) });

            var used = new HashSet<string>();
            foreach (InventoryV3ValidationIssue issue in s.Audit.Result.Issues.Where(value => value.Severity >= InventoryV3IssueSeverity.Warning))
            {
                InventoryV3HelperFix fix = InventoryV3HelperFixes.For(issue);
                if (fix != null && !used.Add(fix.Key)) continue;
                UnityEngine.Object context = issue.Context;
                steps.Add(new NextStep
                {
                    Title = issue.Message, Where = InventoryV3HelperFixes.Where(issue),
                    Action = fix?.Label ?? "Show", Automatic = fix != null && fix.Automatic,
                    Run = fix != null ? fix.Apply : context != null ? () => InventoryV3HelperUI.Select(context) : (Action)null
                });
            }

            if (s.HasInventory && (s.SceneDirty || !s.SceneHasFile))
                steps.Add(new NextStep { Title = "Save the scene", Where = s.SceneName, Action = "Save", Run = SaveScene, Blocking = false });
            return steps;
        }
    }
}
