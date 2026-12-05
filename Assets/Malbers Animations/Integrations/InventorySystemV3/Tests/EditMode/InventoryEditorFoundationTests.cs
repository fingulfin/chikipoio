using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryEditorFoundationTests
    {
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object target in cleanup)
                if (target != null) UnityEngine.Object.DestroyImmediate(target);
            cleanup.Clear();
            InventoryV3ProjectScanner.Invalidate();
        }

        [Test]
        public void ItemValidation_IsReadOnly_AndUsesStableIssueIds()
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            string before = EditorJsonUtility.ToJson(item);

            InventoryV3ValidationResult result = InventoryV3ValidationService.ValidateItem(item);

            string after = EditorJsonUtility.ToJson(item);
            Assert.That(after, Is.EqualTo(before), "Validation must never mutate its target.");
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ValidationService.MissingItemId));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ValidationService.MissingIcon));
            Assert.That(result.Issues.All(issue => !string.IsNullOrWhiteSpace(issue.Id)), Is.True);
        }

        [Test]
        public void ControllerValidation_ReportsMissingCoreWiringWithoutMutation()
        {
            var player = Track(new GameObject("Foundation Controller Test"));
            InventoryV3Controller controller = player.AddComponent<InventoryV3Controller>();
            string before = EditorJsonUtility.ToJson(controller);

            InventoryV3ValidationResult result = InventoryV3ValidationService.ValidateController(controller);

            Assert.That(EditorJsonUtility.ToJson(controller), Is.EqualTo(before));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ValidationService.MissingCatalog));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ValidationService.MissingTheme));
            Assert.That(result.Issues.Select(issue => issue.Id), Contains.Item(InventoryV3ValidationService.MissingSlotViews));
            Assert.That(result.HasBlockingErrors, Is.True);
        }

        [Test]
        public void ValidationHealthScore_SeparatesErrorsWarningsAndRecommendations()
        {
            var result = new InventoryV3ValidationResult(new[]
            {
                new InventoryV3ValidationIssue("E", InventoryV3IssueSeverity.Error, "Error"),
                new InventoryV3ValidationIssue("W", InventoryV3IssueSeverity.Warning, "Warning"),
                new InventoryV3ValidationIssue("R", InventoryV3IssueSeverity.Recommendation, "Recommendation")
            });

            Assert.That(result.ErrorCount, Is.EqualTo(1));
            Assert.That(result.WarningCount, Is.EqualTo(1));
            Assert.That(result.RecommendationCount, Is.EqualTo(1));
            Assert.That(result.HealthScore, Is.EqualTo(63));
        }

        [Test]
        public void ProjectScanner_ReturnsCachedSnapshotUntilInvalidated()
        {
            InventoryV3ProjectSnapshot first = InventoryV3ProjectScanner.Scan(true);
            InventoryV3ProjectSnapshot cached = InventoryV3ProjectScanner.Scan();
            Assert.That(cached, Is.SameAs(first));
            Assert.That(InventoryV3ProjectScanner.HasCachedSnapshot, Is.True);

            InventoryV3ProjectScanner.Invalidate();
            InventoryV3ProjectSnapshot rescanned = InventoryV3ProjectScanner.Scan();
            Assert.That(rescanned, Is.Not.SameAs(first));
        }

        [Test]
        public void SetupPlan_RejectsDuplicateStableStepIds()
        {
            var first = new DelegateStep("duplicate", InventoryV3SetupOperationKind.Create, _ => InventoryV3SetupStepResult.Success());
            var second = new DelegateStep("duplicate", InventoryV3SetupOperationKind.Assign, _ => InventoryV3SetupStepResult.Success());

            Assert.Throws<ArgumentException>(() => new InventoryV3SetupPlan(
                "Invalid plan", InventoryV3SetupTemplate.CoreHeadless, new IInventoryV3SetupStep[] { first, second }));
        }

        [Test]
        public void SetupExecutor_BlocksEntirePlanWhenPreviewContainsConflict()
        {
            bool executed = false;
            var conflict = new DelegateStep("conflict", InventoryV3SetupOperationKind.Conflict,
                _ => InventoryV3SetupStepResult.Failure("Conflict"), false);
            var create = new DelegateStep("create", InventoryV3SetupOperationKind.Create, _ =>
            {
                executed = true;
                return InventoryV3SetupStepResult.Success();
            });
            var plan = new InventoryV3SetupPlan("Conflict plan", InventoryV3SetupTemplate.StandardRpg,
                new IInventoryV3SetupStep[] { conflict, create });

            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(executed, Is.False);
            Assert.That(report.Entries.Single(entry => entry.StepId == "conflict").Status,
                Is.EqualTo(InventoryV3SetupStepStatus.Failed));
        }

        [Test]
        public void SetupExecutor_RollsBackCreatedObjectsAfterFailure()
        {
            GameObject created = null;
            var create = new DelegateStep("create", InventoryV3SetupOperationKind.Create, context =>
            {
                created = new GameObject("Foundation Rollback Probe");
                context.RegisterCreatedObject(created);
                return InventoryV3SetupStepResult.Success("Created probe.");
            });
            var fail = new DelegateStep("fail", InventoryV3SetupOperationKind.Assign,
                _ => InventoryV3SetupStepResult.Failure("Deliberate failure."));
            var plan = new InventoryV3SetupPlan("Rollback test", InventoryV3SetupTemplate.CoreHeadless,
                new IInventoryV3SetupStep[] { create, fail });

            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);

            Assert.That(report.Succeeded, Is.False);
            Assert.That(report.RolledBack, Is.True);
            Assert.That(created == null, Is.True, "Created objects must be removed when a later setup step fails.");
            Assert.That(report.Entries.First().Status, Is.EqualTo(InventoryV3SetupStepStatus.RolledBack));
        }

        [Test]
        public void SetupExecutor_CanRunAnIdempotentPlanTwiceWithoutRepeatingMutation()
        {
            int mutationCount = 0;
            var step = new IdempotentStep(() => mutationCount == 0, _ =>
            {
                mutationCount++;
                return InventoryV3SetupStepResult.Success("Configured once.");
            });
            var plan = new InventoryV3SetupPlan("Idempotency test", InventoryV3SetupTemplate.StandardRpg,
                new IInventoryV3SetupStep[] { step });

            InventoryV3SetupReport first = InventoryV3SetupExecutor.Execute(plan);
            InventoryV3SetupReport second = InventoryV3SetupExecutor.Execute(plan);

            Assert.That(first.Succeeded, Is.True);
            Assert.That(second.Succeeded, Is.True);
            Assert.That(mutationCount, Is.EqualTo(1));
            Assert.That(second.Entries.Single().Status, Is.EqualTo(InventoryV3SetupStepStatus.Skipped));
        }

        [Test]
        public void SetupReport_ExportsEscapedSupportReadyMarkdown()
        {
            var step = new DelegateStep("report", InventoryV3SetupOperationKind.Skip,
                _ => InventoryV3SetupStepResult.Success(), false, "Keep | existing");
            var plan = new InventoryV3SetupPlan("Foundation report", InventoryV3SetupTemplate.CoreHeadless,
                new[] { step });

            string markdown = InventoryV3SetupExecutor.Execute(plan).ToMarkdown();

            StringAssert.Contains("# Inventory V3 Setup Report", markdown);
            StringAssert.Contains("Keep \\| existing", markdown);
            StringAssert.Contains("Skipped", markdown);
        }

        [Test]
        public void RepresentativeCustomEditors_AreMalbersStyleImguiInspectors()
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            UnityEditor.Editor itemEditor = Track(UnityEditor.Editor.CreateEditor(item));
            Assert.That(itemEditor, Is.TypeOf<InventoryItemDefinitionEditor>());
            Assert.That(itemEditor, Is.InstanceOf<InventoryV3Inspector>());
            Assert.That(itemEditor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI");

            var player = Track(new GameObject("Foundation Inspector Test"));
            InventoryV3Controller controller = player.AddComponent<InventoryV3Controller>();
            UnityEditor.Editor controllerEditor = Track(UnityEditor.Editor.CreateEditor(controller));
            Assert.That(controllerEditor, Is.TypeOf<InventoryV3ControllerEditor>());
            Assert.That(controllerEditor, Is.InstanceOf<InventoryV3Inspector>());
            Assert.That(controllerEditor.CreateInspectorGUI(), Is.Null, "Malbers-style inspectors are IMGUI");
        }

        private T Track<T>(T target) where T : UnityEngine.Object
        {
            cleanup.Add(target);
            return target;
        }

        private sealed class DelegateStep : IInventoryV3SetupStep
        {
            private readonly Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute;

            public DelegateStep(
                string id,
                InventoryV3SetupOperationKind kind,
                Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute,
                bool isExecutable = true,
                string title = "Test step")
            {
                Id = id;
                Kind = kind;
                this.execute = execute;
                IsExecutable = isExecutable;
                Title = title;
            }

            public string Id { get; }
            public string Title { get; }
            public string Description => "Foundation test step";
            public string Target => "Test target";
            public InventoryV3SetupOperationKind Kind { get; }
            public bool IsExecutable { get; }

            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => execute(context);
        }

        private sealed class IdempotentStep : IInventoryV3SetupStep
        {
            private readonly Func<bool> shouldExecute;
            private readonly Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute;

            public IdempotentStep(
                Func<bool> shouldExecute,
                Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute)
            {
                this.shouldExecute = shouldExecute;
                this.execute = execute;
            }

            public string Id => "idempotent";
            public string Title => "Idempotent setup";
            public string Description => "Applies once.";
            public string Target => "Test target";
            public InventoryV3SetupOperationKind Kind => InventoryV3SetupOperationKind.Create;
            public bool IsExecutable => shouldExecute();
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => execute(context);
        }
    }
}
