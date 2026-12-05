using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Health: checks content, the scene and screens for anything that would break in play. Most findings have a Fix button.</summary>
    public sealed class InventoryV3HealthPage : InventoryV3HelperPage
    {
        public const string PageId = "health";

        private Button fixAll;
        private InventoryV3HelperSection score, areas;
        private string message;

        public override string Id => PageId;
        public override string Title => "Health";
        public override string Icon => "pulse";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.CheckAndTest;

        protected override void BuildPage()
        {
            Content.Add(Header("Health", "Checks your content, scene and screens for anything that would break in play. Most problems have a Fix button.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Run health check", RunFullCheck, InventoryV3HelperButton.Primary, icon: "pulse"));
            fixAll = InventoryV3HelperUI.Btn("Fix all", FixAll, icon: "bolt");
            actions.Add(fixAll);
            actions.Add(InventoryV3HelperUI.Btn("Save a report for support", () => InventoryV3SupportReportService.ExportWithDialog(Status.Audit), icon: "copy",
                tooltip: "Writes a Markdown file listing every finding, useful when asking for help."));
            score = Section(FillScore);
            areas = Section(FillAreas);
        }

        public override void Refresh()
        {
            int fixable = Automatic().Count();
            ((Label)fixAll.Children().Last()).text = fixable > 0 ? $"Fix all ({fixable})" : "Fix all";
            fixAll.SetEnabled(fixable > 0 && !EditorApplication.isPlayingOrWillChangePlaymode);
            score.Rebuild();
            areas.Rebuild();
        }

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            InventoryV3ValidationResult result = status?.Audit?.Result;
            Badge = result == null ? 0 : result.ErrorCount + result.WarningCount;
            BadgeIsError = result != null && result.ErrorCount > 0;
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Run a health check", "Health", "pulse", () => { Frame.Select(PageId); RunFullCheck(); }, "validate check problems errors warnings audit");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Fix all problems", "Health", "bolt", () => { Frame.Select(PageId); FixAll(); }, "repair fix errors warnings");
            }
        }

        private IEnumerable<InventoryV3ValidationIssue> Automatic() =>
            Status.Audit.Result.Issues.Where(issue => issue.Severity >= InventoryV3IssueSeverity.Warning)
                .Select(issue => (issue, fix: InventoryV3HelperFixes.For(issue))).Where(pair => pair.fix != null && pair.fix.Automatic)
                .GroupBy(pair => pair.fix.Key).Select(group => group.First().issue);

        private void RunFullCheck()
        {
            InventoryV3ProjectScanner.Invalidate();
            InventoryV3ProjectAuditService.Scan(true, true);
            message = null;
            Frame.RefreshNow();
        }

        private void FixAll()
        {
            List<InventoryV3ValidationIssue> issues = Automatic().ToList();
            if (issues.Count == 0) return;
            if (!EditorUtility.DisplayDialog("Fix all", $"Run {issues.Count} fix{(issues.Count == 1 ? string.Empty : "es")}? It's one Undo step, so Ctrl+Z puts everything back.", "Fix all", "Cancel")) return;
            int done = InventoryV3HelperFixes.FixAll(issues);
            RunFullCheck();
            message = $"Ran {done} fix{(done == 1 ? string.Empty : "es")}.";
            score.Rebuild();
        }

        private void FillScore(VisualElement host)
        {
            InventoryV3ProjectAuditSnapshot audit = Status.Audit;
            InventoryV3ValidationResult result = audit.Result;
            VisualElement panel = InventoryV3HelperUI.Panel("Project health");
            var row = InventoryV3HelperUI.Box("hlp-score");
            row.Add(InventoryV3HelperUI.Text(result.HealthScore.ToString(), "hlp-score-value"));
            var side = InventoryV3HelperUI.Box("hlp-score-side");
            InventoryV3HelperState state = result.HealthScore >= 90 ? InventoryV3HelperState.Pass : result.HealthScore >= 70 ? InventoryV3HelperState.Warn : InventoryV3HelperState.Error;
            side.Add(InventoryV3HelperUI.Text(result.HealthScore >= 90 ? "Healthy" : result.HealthScore >= 70 ? "A few things to fix" : "Needs attention", "hlp-score-word", InventoryV3HelperUI.TextClass(state)));
            var bar = InventoryV3HelperUI.Box("hlp-bar");
            var fill = InventoryV3HelperUI.Box("hlp-bar-fill");
            if (state == InventoryV3HelperState.Warn) fill.AddToClassList("hlp-bar-fill--warn");
            if (state == InventoryV3HelperState.Error) fill.AddToClassList("hlp-bar-fill--error");
            fill.style.width = Length.Percent(Mathf.Max(2, result.HealthScore));
            bar.Add(fill);
            side.Add(bar);
            int tips = result.Issues.Count - result.ErrorCount - result.WarningCount;
            side.Add(InventoryV3HelperUI.Text($"{result.ErrorCount} errors · {result.WarningCount} warnings · {tips} tips · {audit.AssetsChecked} assets and the open scene checked at {audit.ScannedAtUtc.ToLocalTime():HH:mm}", "hlp-row-detail"));
            row.Add(side);
            panel.Add(row);
            if (!string.IsNullOrEmpty(message)) panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, message, null));
            host.Add(panel);
        }

        private void FillAreas(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            var quiet = new List<VisualElement>();
            foreach (InventoryV3HelperArea area in Enum.GetValues(typeof(InventoryV3HelperArea)))
            {
                List<InventoryV3ValidationIssue> issues = s.Issues(area).ToList();
                List<InventoryV3ValidationIssue> problems = issues.Where(issue => issue.Severity >= InventoryV3IssueSeverity.Warning).ToList();
                List<InventoryV3ValidationIssue> tips = issues.Where(issue => issue.Severity < InventoryV3IssueSeverity.Warning).ToList();
                VisualElement panel = InventoryV3HelperUI.Panel(InventoryV3HelperStatus.AreaTitle(area), out Label meta, problems.Count > 0);
                meta.text = problems.Count == 0 ? "Fine" : $"{problems.Count} to look at";

                if (problems.Count == 0)
                {
                    var ok = InventoryV3HelperUI.Box();
                    ok.style.flexDirection = FlexDirection.Row;
                    ok.style.alignItems = Align.Center;
                    ok.Add(InventoryV3HelperUI.Glyph("check", "hlp-ico--pass"));
                    Label text = InventoryV3HelperUI.Text("No problems found.", "hlp-panel-note");
                    text.style.marginBottom = 0;
                    text.style.marginLeft = 6;
                    ok.Add(text);
                    panel.Add(ok);
                }
                var used = new HashSet<string>();
                foreach (InventoryV3ValidationIssue issue in problems.Take(20)) panel.Add(IssueRow(issue, used));
                if (problems.Count > 20) panel.Add(InventoryV3HelperUI.Note($"…and {problems.Count - 20} more. Fix these first, then check again."));
                InventoryV3HelperUI.MarkFirst(panel);

                if (tips.Count > 0)
                {
                    Foldout fold = InventoryV3HelperUI.Fold($"Tips and information ({tips.Count})", "Malbers.InventoryV3.Helper.Tips." + area);
                    foreach (InventoryV3ValidationIssue tip in tips.Take(30)) fold.Add(IssueRow(tip, used));
                    panel.Add(fold);
                }
                if (problems.Count == 0) quiet.Add(panel); else host.Add(panel);
            }

            // Areas with nothing to fix sit side by side at the bottom.
            var grid = InventoryV3HelperUI.Box("hlp-cards");
            foreach (VisualElement panel in quiet)
            {
                panel.style.flexBasis = Length.Percent(45);
                panel.style.flexGrow = 1;
                panel.style.marginLeft = 6;
                panel.style.marginRight = 6;
                grid.Add(panel);
            }
            host.Add(grid);
        }

        private VisualElement IssueRow(InventoryV3ValidationIssue issue, HashSet<string> used)
        {
            InventoryV3HelperFix fix = InventoryV3HelperFixes.For(issue);
            UnityEngine.Object context = issue.Context;
            var buttons = new List<Button>();
            if (fix != null)
                buttons.Add(InventoryV3HelperUI.Btn(fix.Label, () => Do(fix.Apply), fix.Automatic && used.Add(fix.Key) ? InventoryV3HelperButton.Primary : InventoryV3HelperButton.Secondary));
            if (context != null)
                buttons.Add(InventoryV3HelperUI.Btn(EditorUtility.IsPersistent(context) ? "Open" : "Select",
                    () => { if (EditorUtility.IsPersistent(context)) Frame.Select<InventoryV3LibraryPage>(context); else InventoryV3HelperUI.Select(context); },
                    InventoryV3HelperButton.Link));
            InventoryV3HelperState state = issue.Severity == InventoryV3IssueSeverity.Recommendation || issue.Severity == InventoryV3IssueSeverity.Information
                ? InventoryV3HelperState.Info : InventoryV3HelperUI.StateOf(issue.Severity);
            return InventoryV3HelperUI.StatusRow(state, issue.Message, InventoryV3HelperFixes.Where(issue), issue.Id.Replace("INV3-", string.Empty), buttons.ToArray());
        }
    }
}
