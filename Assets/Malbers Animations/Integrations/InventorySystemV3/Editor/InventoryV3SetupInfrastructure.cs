using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3SetupTemplate
    {
        CoreHeadless,
        StandardRpg,
        FullFeature
    }

    public enum InventoryV3SetupOperationKind
    {
        Create,
        Adopt,
        Assign,
        Repair,
        Skip,
        Conflict
    }

    public enum InventoryV3SetupStepStatus
    {
        Planned,
        Applied,
        Skipped,
        Failed,
        RolledBack
    }

    public sealed class InventoryV3SetupStepResult
    {
        private InventoryV3SetupStepResult(bool succeeded, string message)
        {
            Succeeded = succeeded;
            Message = message ?? string.Empty;
        }

        public bool Succeeded { get; }
        public string Message { get; }

        public static InventoryV3SetupStepResult Success(string message = "Applied.") =>
            new InventoryV3SetupStepResult(true, message);

        public static InventoryV3SetupStepResult Failure(string message) =>
            new InventoryV3SetupStepResult(false, message);
    }

    public interface IInventoryV3SetupStep
    {
        string Id { get; }
        string Title { get; }
        string Description { get; }
        string Target { get; }
        InventoryV3SetupOperationKind Kind { get; }
        bool IsExecutable { get; }
        InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context);
    }

    public sealed class InventoryV3SetupPlan
    {
        private readonly IReadOnlyList<IInventoryV3SetupStep> steps;

        public InventoryV3SetupPlan(
            string name,
            InventoryV3SetupTemplate template,
            IEnumerable<IInventoryV3SetupStep> source)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A setup plan name is required.", nameof(name));
            Name = name;
            Template = template;
            steps = (source ?? Array.Empty<IInventoryV3SetupStep>()).Where(step => step != null).ToArray();

            string duplicateId = steps.GroupBy(step => step.Id, StringComparer.Ordinal)
                .Where(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
                .Select(group => group.Key)
                .FirstOrDefault();
            if (duplicateId != null)
                throw new ArgumentException(string.IsNullOrWhiteSpace(duplicateId)
                    ? "Every setup step requires a stable ID."
                    : $"Setup step ID '{duplicateId}' is duplicated.", nameof(source));
        }

        public string Name { get; }
        public InventoryV3SetupTemplate Template { get; }
        public IReadOnlyList<IInventoryV3SetupStep> Steps => steps;
        public bool HasConflicts => steps.Any(step => step.Kind == InventoryV3SetupOperationKind.Conflict);
        public bool HasExecutableChanges => steps.Any(step => step.IsExecutable);
    }

    public sealed class InventoryV3SetupExecutionContext
    {
        internal InventoryV3SetupExecutionContext(string undoName)
        {
            UndoName = undoName;
        }

        public string UndoName { get; }

        public void RecordObject(UnityEngine.Object target)
        {
            if (target != null) Undo.RecordObject(target, UndoName);
        }

        public void RecordObjects(params UnityEngine.Object[] targets)
        {
            if (targets != null && targets.Length > 0) Undo.RecordObjects(targets.Where(target => target != null).ToArray(), UndoName);
        }

        public void RegisterCreatedObject(UnityEngine.Object target)
        {
            if (target != null) Undo.RegisterCreatedObjectUndo(target, UndoName);
        }

        public void DestroyObject(UnityEngine.Object target)
        {
            if (target != null) Undo.DestroyObjectImmediate(target);
        }

        public void MarkDirty(UnityEngine.Object target)
        {
            if (target != null) EditorUtility.SetDirty(target);
        }
    }

    public sealed class InventoryV3SetupReportEntry
    {
        public InventoryV3SetupReportEntry(
            string stepId,
            string title,
            InventoryV3SetupOperationKind kind,
            InventoryV3SetupStepStatus status,
            string message)
        {
            StepId = stepId ?? string.Empty;
            Title = title ?? string.Empty;
            Kind = kind;
            Status = status;
            Message = message ?? string.Empty;
        }

        public string StepId { get; }
        public string Title { get; }
        public InventoryV3SetupOperationKind Kind { get; }
        public InventoryV3SetupStepStatus Status { get; internal set; }
        public string Message { get; internal set; }
    }

    public sealed class InventoryV3SetupReport
    {
        private readonly List<InventoryV3SetupReportEntry> entries = new List<InventoryV3SetupReportEntry>();

        internal InventoryV3SetupReport(string planName)
        {
            PlanName = planName ?? string.Empty;
            StartedAtUtc = DateTime.UtcNow;
        }

        public string PlanName { get; }
        public DateTime StartedAtUtc { get; }
        public DateTime? FinishedAtUtc { get; internal set; }
        public bool Succeeded { get; internal set; }
        public bool RolledBack { get; internal set; }
        public IReadOnlyList<InventoryV3SetupReportEntry> Entries => entries;

        internal void Add(InventoryV3SetupReportEntry entry) => entries.Add(entry);

        public string ToMarkdown()
        {
            var builder = new StringBuilder();
            builder.AppendLine("# Inventory V3 Setup Report");
            builder.AppendLine();
            builder.AppendLine($"- Plan: {Escape(PlanName)}");
            builder.AppendLine($"- Started (UTC): {StartedAtUtc:O}");
            builder.AppendLine($"- Result: {(Succeeded ? "Succeeded" : RolledBack ? "Failed — rolled back" : "Failed")}");
            builder.AppendLine();
            builder.AppendLine("| Operation | Kind | Status | Result |");
            builder.AppendLine("|---|---|---|---|");
            foreach (InventoryV3SetupReportEntry entry in entries)
                builder.AppendLine($"| {Escape(entry.Title)} | {entry.Kind} | {entry.Status} | {Escape(entry.Message)} |");
            return builder.ToString();
        }

        private static string Escape(string value) => (value ?? string.Empty)
            .Replace("|", "\\|")
            .Replace("\r", " ")
            .Replace("\n", " ");
    }

    public static class InventoryV3SetupExecutor
    {
        public static InventoryV3SetupReport Execute(InventoryV3SetupPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            var report = new InventoryV3SetupReport(plan.Name);
            if (plan.HasConflicts)
            {
                foreach (IInventoryV3SetupStep step in plan.Steps)
                {
                    report.Add(new InventoryV3SetupReportEntry(step.Id, step.Title, step.Kind,
                        step.Kind == InventoryV3SetupOperationKind.Conflict
                            ? InventoryV3SetupStepStatus.Failed
                            : InventoryV3SetupStepStatus.Skipped,
                        step.Kind == InventoryV3SetupOperationKind.Conflict
                            ? "Resolve this conflict before applying the plan."
                            : "Not applied because the plan contains a conflict."));
                }

                report.Succeeded = false;
                report.FinishedAtUtc = DateTime.UtcNow;
                return report;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            string undoName = "Inventory V3 — " + plan.Name;
            Undo.SetCurrentGroupName(undoName);
            var context = new InventoryV3SetupExecutionContext(undoName);

            try
            {
                foreach (IInventoryV3SetupStep step in plan.Steps)
                {
                    if (!step.IsExecutable || step.Kind == InventoryV3SetupOperationKind.Skip)
                    {
                        report.Add(new InventoryV3SetupReportEntry(step.Id, step.Title, step.Kind,
                            InventoryV3SetupStepStatus.Skipped, "Already configured or intentionally skipped."));
                        continue;
                    }

                    InventoryV3SetupStepResult result = step.Execute(context) ??
                                                        InventoryV3SetupStepResult.Failure("The setup step returned no result.");
                    var entry = new InventoryV3SetupReportEntry(step.Id, step.Title, step.Kind,
                        result.Succeeded ? InventoryV3SetupStepStatus.Applied : InventoryV3SetupStepStatus.Failed,
                        result.Message);
                    report.Add(entry);
                    if (!result.Succeeded) throw new InvalidOperationException(result.Message);
                }

                Undo.CollapseUndoOperations(undoGroup);
                report.Succeeded = true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                report.RolledBack = true;
                report.Succeeded = false;
                foreach (InventoryV3SetupReportEntry entry in report.Entries)
                    if (entry.Status == InventoryV3SetupStepStatus.Applied)
                        entry.Status = InventoryV3SetupStepStatus.RolledBack;
                if (report.Entries.All(entry => entry.Status != InventoryV3SetupStepStatus.Failed))
                    report.Add(new InventoryV3SetupReportEntry("INV3-SETUP-EXCEPTION", "Setup execution",
                        InventoryV3SetupOperationKind.Conflict, InventoryV3SetupStepStatus.Failed, exception.Message));
            }

            report.FinishedAtUtc = DateTime.UtcNow;
            InventoryV3ProjectScanner.Invalidate();
            return report;
        }
    }

    public interface IInventoryV3RepairAction
    {
        string Id { get; }
        string Label { get; }
        bool CanRepair(InventoryV3ValidationIssue issue);
        InventoryV3SetupStepResult Repair(InventoryV3SetupExecutionContext context, InventoryV3ValidationIssue issue);
    }

    public sealed class InventoryV3RepairService
    {
        private readonly Dictionary<string, IInventoryV3RepairAction> actions;

        public InventoryV3RepairService(IEnumerable<IInventoryV3RepairAction> repairs)
        {
            actions = (repairs ?? Array.Empty<IInventoryV3RepairAction>())
                .Where(repair => repair != null && !string.IsNullOrWhiteSpace(repair.Id))
                .GroupBy(repair => repair.Id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        }

        public bool TryGet(InventoryV3ValidationIssue issue, out IInventoryV3RepairAction repair)
        {
            repair = null;
            return issue != null && issue.CanRepair && actions.TryGetValue(issue.RepairId, out repair) &&
                   repair.CanRepair(issue);
        }
    }

    /// <summary>A non-executable operation used by the setup preview UI.</summary>
    public sealed class InventoryV3PreviewSetupStep : IInventoryV3SetupStep
    {
        public InventoryV3PreviewSetupStep(
            string id,
            string title,
            string description,
            string target,
            InventoryV3SetupOperationKind kind,
            bool isExecutable = false)
        {
            Id = id;
            Title = title;
            Description = description;
            Target = target;
            Kind = kind;
            IsExecutable = isExecutable;
        }

        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public string Target { get; }
        public InventoryV3SetupOperationKind Kind { get; }
        public bool IsExecutable { get; }

        public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => IsExecutable
            ? InventoryV3SetupStepResult.Failure("The setup preview step has no mutation implementation.")
            : InventoryV3SetupStepResult.Success("Preview only.");
    }
}
