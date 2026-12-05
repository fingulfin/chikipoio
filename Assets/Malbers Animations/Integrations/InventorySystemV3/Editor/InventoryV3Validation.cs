using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3IssueSeverity
    {
        Information,
        Recommendation,
        Warning,
        Error
    }

    public sealed class InventoryV3ValidationIssue
    {
        public InventoryV3ValidationIssue(
            string id,
            InventoryV3IssueSeverity severity,
            string message,
            UnityEngine.Object context = null,
            string repairId = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A stable issue ID is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("An issue message is required.", nameof(message));

            Id = id;
            Severity = severity;
            Message = message;
            Context = context;
            RepairId = repairId ?? string.Empty;
        }

        public string Id { get; }
        public InventoryV3IssueSeverity Severity { get; }
        public string Message { get; }
        public UnityEngine.Object Context { get; }
        public string RepairId { get; }
        public bool CanRepair => !string.IsNullOrWhiteSpace(RepairId);
    }

    public sealed class InventoryV3ValidationResult
    {
        private readonly List<InventoryV3ValidationIssue> issues;

        public InventoryV3ValidationResult(IEnumerable<InventoryV3ValidationIssue> source)
        {
            issues = source?
                .Where(issue => issue != null)
                .OrderByDescending(issue => issue.Severity)
                .ThenBy(issue => issue.Id, StringComparer.Ordinal)
                .ToList() ?? new List<InventoryV3ValidationIssue>();
        }

        public IReadOnlyList<InventoryV3ValidationIssue> Issues => issues;
        public int ErrorCount => issues.Count(issue => issue.Severity == InventoryV3IssueSeverity.Error);
        public int WarningCount => issues.Count(issue => issue.Severity == InventoryV3IssueSeverity.Warning);
        public int RecommendationCount => issues.Count(issue => issue.Severity == InventoryV3IssueSeverity.Recommendation);
        public bool HasBlockingErrors => ErrorCount > 0;
        /// <summary>The most times one rule counts against the score, so many copies of one small issue can't sink it.</summary>
        public const int ScoreCountPerRule = 3;

        public int HealthScore
        {
            get
            {
                int penalty = 0;
                foreach (IGrouping<(string, InventoryV3IssueSeverity), InventoryV3ValidationIssue> rule in issues.GroupBy(issue => (issue.Id, issue.Severity)))
                {
                    int count = Math.Min(rule.Count(), ScoreCountPerRule);
                    switch (rule.Key.Item2)
                    {
                        case InventoryV3IssueSeverity.Error: penalty += count * 25; break;
                        case InventoryV3IssueSeverity.Warning: penalty += count * 10; break;
                        case InventoryV3IssueSeverity.Recommendation: penalty += count * 2; break;
                    }
                }
                return Mathf.Clamp(100 - penalty, 0, 100);
            }
        }
    }

    /// <summary>
    /// Read-only authoring validation. This service must never repair or mutate its targets.
    /// </summary>
    public static class InventoryV3ValidationService
    {
        /// <summary>An accessory slot (ring, amulet, charm): the legacy Accessory slot, or the accessory or neck slots.</summary>
        private static bool IsAccessorySlot(InventoryItemDefinition item)
        {
            string slot = item.EquipmentSlotId ?? string.Empty;
            return item.EquipmentSlot == InventoryEquipmentSlot.Accessory ||
                   string.Equals(slot, "accessory", StringComparison.OrdinalIgnoreCase) || string.Equals(slot, "neck", StringComparison.OrdinalIgnoreCase) ||
                   item.EquipmentSlotDefinition != null && item.EquipmentSlotDefinition.LegacySlot == InventoryEquipmentSlot.Accessory;
        }

        public const string MissingItemId = "INV3-ITEM-001";
        public const string MissingDisplayName = "INV3-ITEM-002";
        public const string MissingIcon = "INV3-ITEM-003";
        public const string InvalidStackLimit = "INV3-ITEM-004";
        public const string DurableStack = "INV3-ITEM-005";
        public const string MissingEquipmentPrefab = "INV3-ITEM-006";
        public const string UnprotectedKeyItem = "INV3-ITEM-007";
        public const string MissingUseBehavior = "INV3-ITEM-008";

        public const string MissingContainerId = "INV3-CONTROLLER-001";
        public const string MissingCatalog = "INV3-CONTROLLER-002";
        public const string MissingTheme = "INV3-CONTROLLER-003";
        public const string MissingSlotViews = "INV3-CONTROLLER-004";
        public const string MissingCorePresentation = "INV3-CONTROLLER-005";
        public const string MissingCoreActions = "INV3-CONTROLLER-006";
        public const string InvalidSaveFile = "INV3-CONTROLLER-007";

        public const string DuplicateItemId = "INV3-PROJECT-001";
        public const string DuplicateContainerId = "INV3-PROJECT-002";
        public const string MissingInventoryController = "INV3-SCENE-001";
        public const string MissingPersistenceCoordinator = "INV3-SCENE-002";

        public static InventoryV3ValidationResult ValidateItem(InventoryItemDefinition item)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (item == null)
            {
                issues.Add(new InventoryV3ValidationIssue(MissingItemId, InventoryV3IssueSeverity.Error,
                    "The item definition is missing."));
                return new InventoryV3ValidationResult(issues);
            }

            var serialized = new SerializedObject(item);
            string itemId = serialized.FindProperty("itemId")?.stringValue;
            string displayName = serialized.FindProperty("displayName")?.stringValue;
            bool stackable = serialized.FindProperty("stackable")?.boolValue ?? item.Stackable;
            int stackLimit = serialized.FindProperty("stackLimit")?.intValue ?? item.StackLimit;
            int maxDurability = serialized.FindProperty("maxDurability")?.intValue ?? item.MaxDurability;
            bool usable = serialized.FindProperty("usable")?.boolValue ?? item.Usable;

            if (string.IsNullOrWhiteSpace(itemId))
                issues.Add(new InventoryV3ValidationIssue(MissingItemId, InventoryV3IssueSeverity.Error,
                    "A stable item ID is required for saves, hotbar assignments, quests, and integrations.", item));
            if (string.IsNullOrWhiteSpace(displayName))
                issues.Add(new InventoryV3ValidationIssue(MissingDisplayName, InventoryV3IssueSeverity.Error,
                    "Give the item a display name that players and content authors can recognize.", item));
            if (item.Icon == null)
                issues.Add(new InventoryV3ValidationIssue(MissingIcon, InventoryV3IssueSeverity.Recommendation,
                    "No icon is assigned. The item will have no image in inventory, hotbar, shop, and recipe views.", item));
            if (stackable && stackLimit < 1)
                issues.Add(new InventoryV3ValidationIssue(InvalidStackLimit, InventoryV3IssueSeverity.Error,
                    "A stackable item must have a stack limit of at least one.", item));
            if (maxDurability > 0 && stackable)
                issues.Add(new InventoryV3ValidationIssue(DurableStack, InventoryV3IssueSeverity.Error,
                    "Durable items own per-instance state and cannot be stackable.", item));
            InventoryEquipmentSlotDefinition slotDefinition = item.EquipmentSlotDefinition;
            bool presentationRequiresPrefab = slotDefinition == null ||
                slotDefinition.PresentationMode == InventoryEquipmentPresentationMode.UnskinnedPrefab ||
                slotDefinition.PresentationMode == InventoryEquipmentPresentationMode.SkinnedMesh;
            // A pair with a mesh per side is shown by its side meshes, so it needs no single Equipment Prefab.
            if (item.IsEquippable && presentationRequiresPrefab && item.EquipmentPrefab == null && !item.HasSideVisuals)
            {
                // Rings, amulets and charms often have nothing to show on the body, so for them it is only a suggestion.
                bool accessory = IsAccessorySlot(item);
                issues.Add(new InventoryV3ValidationIssue(MissingEquipmentPrefab,
                    accessory ? InventoryV3IssueSeverity.Recommendation : InventoryV3IssueSeverity.Warning,
                    accessory
                        ? "This accessory has no equipment prefab, so it isn't shown on the character. Add one if it should be visible."
                        : "The item can equip logically, but it has no equipment prefab for visual presentation.", item));
            }
            if (item.Category == InventoryItemCategory.KeyItem && (item.Sellable || item.Droppable))
                issues.Add(new InventoryV3ValidationIssue(UnprotectedKeyItem, InventoryV3IssueSeverity.Warning,
                    "This key item can be sold or dropped. Confirm that losing it cannot block progression.", item));
            // A key a scene object reacts to (Item Used Listener) needs no action of its own.
            if (usable && item.RecipeToLearn == null && item.GetActions(InventoryItemActionPhase.Use).All(action => action == null) &&
                !HasUsedListener(item))
                issues.Add(new InventoryV3ValidationIssue(MissingUseBehavior, InventoryV3IssueSeverity.Warning,
                    "The item is marked usable but has no recipe, usable action or Item Used Listener in the open scenes.", item));

            return new InventoryV3ValidationResult(issues);
        }

        private static bool HasUsedListener(InventoryItemDefinition item) =>
            UnityEngine.Object.FindObjectsByType<InventoryItemUsedListener>(FindObjectsInactive.Include)
                .Any(listener => listener != null && listener.Item == item);

        public static InventoryV3ValidationResult ValidateController(InventoryV3Controller controller)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (controller == null)
            {
                issues.Add(new InventoryV3ValidationIssue(MissingInventoryController, InventoryV3IssueSeverity.Error,
                    "The inventory controller is missing."));
                return new InventoryV3ValidationResult(issues);
            }

            var serialized = new SerializedObject(controller);
            if (string.IsNullOrWhiteSpace(serialized.FindProperty("containerId")?.stringValue))
                issues.Add(new InventoryV3ValidationIssue(MissingContainerId, InventoryV3IssueSeverity.Error,
                    "A stable container ID is required for coordinated persistence.", controller));
            if (serialized.FindProperty("itemCatalog")?.objectReferenceValue == null)
                issues.Add(new InventoryV3ValidationIssue(MissingCatalog, InventoryV3IssueSeverity.Error,
                    "Assign the item catalog used to resolve saved IDs and runtime additions.", controller));
            if (serialized.FindProperty("theme")?.objectReferenceValue == null)
                issues.Add(new InventoryV3ValidationIssue(MissingTheme, InventoryV3IssueSeverity.Error,
                    "Assign a runtime UI theme.", controller));
            if ((serialized.FindProperty("slotViews")?.arraySize ?? 0) == 0)
                issues.Add(new InventoryV3ValidationIssue(MissingSlotViews, InventoryV3IssueSeverity.Error,
                    "Assign at least one reusable slot view to display the inventory.", controller));
            // The production UI (v2) draws details and actions through its screens, so these v1 views stay empty there.
            bool v1Views = !InventoryV3ProductionUISetupPlanner.IsProductionV2(controller.GetComponentInParent<Canvas>(true));
            if (v1Views && AnyMissing(serialized, "previewIcon", "detailsLabelText", "itemNameText", "itemTypeText",
                    "descriptionText", "statsText", "capacityText", "carryWeightText"))
                issues.Add(new InventoryV3ValidationIssue(MissingCorePresentation, InventoryV3IssueSeverity.Error,
                    "One or more required inventory detail or capacity views are not assigned.", controller));
            if (v1Views && AnyMissing(serialized, "useButton", "dropButton", "sortButton"))
                issues.Add(new InventoryV3ValidationIssue(MissingCoreActions, InventoryV3IssueSeverity.Error,
                    "Use, Drop, and Sort buttons are required by the controller.", controller));
            if (string.IsNullOrWhiteSpace(serialized.FindProperty("saveFileName")?.stringValue))
                issues.Add(new InventoryV3ValidationIssue(InvalidSaveFile, InventoryV3IssueSeverity.Error,
                    "A save filename is required when the controller owns legacy standalone persistence.", controller));

            return new InventoryV3ValidationResult(issues);
        }

        public static InventoryV3ValidationResult ValidateProject(InventoryV3ProjectSnapshot snapshot)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (snapshot == null) return new InventoryV3ValidationResult(issues);

            foreach (IGrouping<string, InventoryItemDefinition> duplicate in snapshot.Items
                         .Where(item => item != null && !string.IsNullOrWhiteSpace(item.ItemId))
                         .GroupBy(item => item.ItemId, StringComparer.Ordinal)
                         .Where(group => group.Count() > 1))
            {
                issues.Add(new InventoryV3ValidationIssue(DuplicateItemId, InventoryV3IssueSeverity.Error,
                    $"Item ID '{duplicate.Key}' is used by {duplicate.Count()} definitions.", duplicate.First()));
            }

            foreach (IGrouping<string, InventoryV3Controller> duplicate in snapshot.Controllers
                         .Select(controller => new
                         {
                             Controller = controller,
                             Id = new SerializedObject(controller).FindProperty("containerId")?.stringValue
                         })
                         .Where(entry => !string.IsNullOrWhiteSpace(entry.Id))
                         .GroupBy(entry => entry.Id, entry => entry.Controller, StringComparer.Ordinal)
                         .Where(group => group.Count() > 1))
            {
                issues.Add(new InventoryV3ValidationIssue(DuplicateContainerId, InventoryV3IssueSeverity.Error,
                    $"Container ID '{duplicate.Key}' is used by {duplicate.Count()} controllers in the active scene.",
                    duplicate.First()));
            }

            if (snapshot.Controllers.Count == 0)
                issues.Add(new InventoryV3ValidationIssue(MissingInventoryController, InventoryV3IssueSeverity.Warning,
                    "The active scene has no Inventory V3 controller."));
            if (snapshot.Controllers.Count > 0 && snapshot.PersistenceCoordinatorCount == 0)
                issues.Add(new InventoryV3ValidationIssue(MissingPersistenceCoordinator, InventoryV3IssueSeverity.Recommendation,
                    "The active scene has inventory but no coordinated persistence owner."));

            foreach (InventoryItemDefinition item in snapshot.Items)
                issues.AddRange(ValidateItem(item).Issues);
            foreach (InventoryV3Controller controller in snapshot.Controllers)
                issues.AddRange(ValidateController(controller).Issues);

            return new InventoryV3ValidationResult(issues);
        }

        private static bool AnyMissing(SerializedObject serialized, params string[] propertyNames)
        {
            return propertyNames.Any(name => serialized.FindProperty(name)?.objectReferenceValue == null);
        }
    }
}
