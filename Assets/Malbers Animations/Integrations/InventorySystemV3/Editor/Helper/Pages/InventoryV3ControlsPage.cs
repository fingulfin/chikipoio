using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Controls: keyboard, mouse and gamepad for every screen — checks, one-click setup and repair, and a focus test.</summary>
    public sealed class InventoryV3ControlsPage : InventoryV3HelperPage
    {
        public const string PageId = "controls";

        private InventoryUIScreenState focusScreen = InventoryUIScreenState.Inventory;
        private bool bindingsGamepad = true;
        private string message;
        private VisualElement actions;
        private InventoryV3HelperSection body;

        public override string Id => PageId;
        public override string Title => "Controls";
        public override string Icon => "pad";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.LookAndControls;

        protected override void BuildPage()
        {
            Content.Add(Header("Controls", "Keyboard, mouse and gamepad for every screen. Players change any button on the Controls screen, shared with every Malbers product installed.", out actions));
            body = Section(FillBody);
        }

        public override void Refresh()
        {
            actions.Clear();
            InventoryV3SceneReport s = Status;
            InventoryV3SetupPlan configure = s.HasInventory && !s.Playing ? InventoryV3ControllerSetupPlanner.Build(null) : null;
            if (configure != null && !configure.HasConflicts && configure.HasExecutableChanges)
                actions.Add(InventoryV3HelperUI.Btn("Set up controls", () => Do(() => ReportTo(InventoryV3ControllerSetupPlanner.Execute(null), "Controls set up.")), InventoryV3HelperButton.Primary, icon: "bolt"));
            Button repair = InventoryV3HelperUI.Btn("Repair navigation", () =>
            {
                if (EditorUtility.DisplayDialog("Repair navigation", "Rebuilds how the gamepad and arrow keys move between buttons on the shipped screens. Navigation you set up on your own buttons is kept.", "Repair", "Cancel"))
                    Do(() => ReportTo(InventoryV3ControllerSetupPlanner.ExecuteRepair(null), "Navigation repaired."));
            }, icon: "wrench");
            repair.SetEnabled(s.HasInventory && !s.Playing);
            actions.Add(repair);
            actions.Add(InventoryV3HelperUI.Btn("Controller guide", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            body.Rebuild();
        }

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            InventoryV3SceneReport s = status;
            Badge = s != null && s.HasInventory && !s.ControlsReady ? 1 : 0;
            BadgeIsError = Badge > 0;
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Set up gamepad and keyboard", "Controls", "pad", () => Frame.Select(PageId), "controller input event system navigation gamepad xbox playstation");
            }
        }

        // Every product's buttons in one table (CONTROL_REBINDING_PLAN RB-D17), and the rebinding checks with their Fix.
        private void AddBindings(VisualElement host)
        {
            ControlBindingsReport report = ControlBindingsReport.Build();
            VisualElement rebinding = InventoryV3HelperUI.Panel("Rebinding checks", out Label rebindingMeta, report.ClashCount > 0);
            rebindingMeta.text = Application.isPlaying ? "Live" : "What players get when the scene plays";
            foreach (ControlBindingsCheck check in report.Checks)
            {
                InventoryV3HelperState state = check.State == ControlCheckState.Pass ? InventoryV3HelperState.Pass
                    : check.State == ControlCheckState.Info ? InventoryV3HelperState.Info
                    : check.State == ControlCheckState.Error ? InventoryV3HelperState.Error : InventoryV3HelperState.Warn;
                Button button = null;
                if (check.Fix != null && !Application.isPlaying)
                {
                    ControlBindingsCheck captured = check;
                    button = InventoryV3HelperUI.Btn(check.FixLabel ?? "Fix", () => { captured.Fix(); body.Rebuild(); }, InventoryV3HelperButton.Primary);
                }
                else if (check.Context != null)
                {
                    Object context = check.Context;
                    button = InventoryV3HelperUI.Btn("Show", () => InventoryV3HelperUI.Select(context), InventoryV3HelperButton.Link);
                }
                rebinding.Add(InventoryV3HelperUI.StatusRow(state, check.Label, check.Detail, null, button));
            }
            InventoryV3HelperUI.MarkFirst(rebinding);
            host.Add(rebinding);

            VisualElement table = InventoryV3HelperUI.Panel("Bindings", out Label tableMeta);
            tableMeta.text = $"{report.Rows.Count} controls · " + (report.ClashCount == 0 ? "no clashes" : report.ClashCount + " clash" + (report.ClashCount == 1 ? "" : "es"));
            table.Add(InventoryV3HelperUI.Segments(new[] { "Gamepad", "Keyboard and mouse" }, bindingsGamepad ? 0 : 1, index =>
            {
                bindingsGamepad = index == 0;
                body.Rebuild();
            }));
            string section = null;
            foreach (ControlBindingsReportRow row in report.Rows.OrderBy(value => SectionRank(value.Section)))
            {
                if (row.Section != section)
                {
                    section = row.Section;
                    table.Add(InventoryV3HelperUI.Subhead(SectionName(section) + " · " + row.ProviderName));
                }
                string controls = bindingsGamepad ? row.Gamepad : row.Keyboard;
                string clash = bindingsGamepad ? row.ClashGamepad : row.ClashKeyboard;
                InventoryV3HelperState state = !string.IsNullOrEmpty(clash) ? InventoryV3HelperState.Warn
                    : !string.IsNullOrEmpty(row.OffReason) ? InventoryV3HelperState.Info : InventoryV3HelperState.Pass;
                string detail = !string.IsNullOrEmpty(clash) ? "Also " + clash + " at the same time"
                    : !string.IsNullOrEmpty(row.OffReason) ? row.OffReason
                    : Contexts(row.Contexts) + (row.Locked ? " · locked" : string.Empty) + (row.ReadOnly ? " · read only" : string.Empty);
                table.Add(InventoryV3HelperUI.StatusRow(state, row.Label + "   " + controls, detail));
            }
            InventoryV3HelperUI.MarkFirst(table);
            host.Add(table);
        }

        private static int SectionRank(string section) =>
            section == "character" ? 0 : section == "inventory" ? 1 : section == "hotbar" ? 2 : section == "questforge" ? 3 : 4;

        private static string SectionName(string section) =>
            section == "character" ? "Character" : section == "inventory" ? "Inventory" : section == "hotbar" ? "Hotbar"
            : section == "questforge" ? "QuestForge" : InputActionBindingProvider.Tidy(section);

        private static string Contexts(ControlContext contexts)
        {
            var parts = new List<string>();
            if ((contexts & ControlContext.World) != 0) parts.Add("World");
            if ((contexts & ControlContext.Menus) != 0) parts.Add("Menus");
            if ((contexts & ControlContext.Station) != 0) parts.Add("Crafting");
            if ((contexts & ControlContext.Dialogue) != 0) parts.Add("Dialogue");
            if ((contexts & ControlContext.Journal) != 0) parts.Add("Journal");
            if ((contexts & ControlContext.Map) != 0) parts.Add("Map");
            return string.Join(" · ", parts);
        }

        private void ReportTo(InventoryV3SetupReport report, string success)
        {
            InventoryV3SetupReportEntry failed = report.Entries.FirstOrDefault(entry => entry.Status == InventoryV3SetupStepStatus.Failed);
            message = report.Succeeded ? success : (failed != null ? failed.Title + ": " + failed.Message : "It didn't finish.") + " Nothing was changed.";
        }

        private void FillBody(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (!s.HasInventory)
            {
                VisualElement none = InventoryV3HelperUI.Panel("No inventory screens yet");
                none.Add(InventoryV3HelperUI.Note("Controls are set up together with the inventory screens. Use One-Click Setup on Home."));
                none.Add(InventoryV3HelperUI.Btn("Go to Home", () => Frame.Select<InventoryV3HomePage>(), InventoryV3HelperButton.Primary));
                host.Add(none);
                return;
            }

            Canvas canvas = s.Core.GetComponentInParent<Canvas>(true);
            InventoryV3ControllerReadinessReport readiness = InventoryV3ControllerReadinessService.Evaluate(canvas);
            VisualElement checks = InventoryV3HelperUI.Panel("Checks", out Label meta);
            meta.text = $"{readiness.PassedCount} passed · Input handling: {readiness.ActiveInputHandling}";
            if (!string.IsNullOrEmpty(message)) checks.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, message, null));
            foreach (InventoryV3ControllerCheck check in readiness.Checks.OrderBy(value => value.Passed))
            {
                InventoryV3HelperState state = check.Passed ? InventoryV3HelperState.Pass : check.Severity == InventoryV3IssueSeverity.Error ? InventoryV3HelperState.Error : InventoryV3HelperState.Warn;
                Object context = check.Context;
                checks.Add(InventoryV3HelperUI.StatusRow(state, check.Label, check.Passed ? null : check.Detail, null,
                    !check.Passed && context != null ? InventoryV3HelperUI.Btn("Show", () => InventoryV3HelperUI.Select(context), InventoryV3HelperButton.Link) : null));
            }
            InventoryV3HelperUI.MarkFirst(checks);
            host.Add(checks);

            AddBindings(host);

            VisualElement focus = InventoryV3HelperUI.Panel("Test gamepad focus");
            focus.Add(InventoryV3HelperUI.Note("Pick a screen to see which button the gamepad starts on. Select highlights it in the Hierarchy."));
            var screen = new EnumField(focusScreen);
            screen.RegisterValueChangedCallback(change => { focusScreen = (InventoryUIScreenState)change.newValue; body.Rebuild(); });
            focus.Add(InventoryV3HelperUI.Field("Screen", screen));
            InventoryV3ControllerFocusPreview preview = InventoryV3ControllerFocusPreview.Resolve(readiness.Canvas, focusScreen);
            focus.Add(InventoryV3HelperUI.StatusRow(preview.HasTarget ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                preview.HasTarget ? "Starts on " + preview.InitialControl.name : "No starting button", preview.Message, null,
                preview.HasTarget ? InventoryV3HelperUI.Btn("Select", () => preview.Apply()) : null));
            host.Add(focus);

            VisualElement devices = InventoryV3HelperUI.Panel("Test with a gamepad");
            devices.Add(InventoryV3HelperUI.Note("Press Play, plug in a gamepad and press Start to open the bag. The prompts at the bottom switch between keyboard and gamepad icons as you use them."));
            devices.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, small: true, icon: "play"));
            host.Add(devices);
        }
    }
}
