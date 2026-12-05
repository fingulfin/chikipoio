using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Pure presentation and optional-integration validation shared by inspectors and setup.</summary>
    public static class InventoryV3PresentationValidationService
    {
        public const string MissingReference = "INV3-PRESENTATION-001";
        public const string EmptyCollection = "INV3-PRESENTATION-002";
        public const string InvalidPairing = "INV3-PRESENTATION-003";
        public const string MissingEventSystem = "INV3-PRESENTATION-004";
        public const string DuplicateEventSystem = "INV3-PRESENTATION-005";
        public const string InvalidNavigation = "INV3-PRESENTATION-006";
        public const string MissingAccessibility = "INV3-PRESENTATION-007";
        public const string MissingLocalization = "INV3-PRESENTATION-008";
        public const string MissingDependency = "INV3-PRESENTATION-009";
        public const string InvalidCanvas = "INV3-PRESENTATION-010";
        public const string MissingTemplate = "INV3-PRESENTATION-011";
        public const string ThemeContrast = "INV3-PRESENTATION-012";
        public const string ThemeStale = "INV3-PRESENTATION-013";
        public const string ThemeOverrides = "INV3-PRESENTATION-014";
        public const string ThemeMissing = "INV3-PRESENTATION-015";

        public static InventoryV3ValidationResult Validate(UnityEngine.Object target)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (target == null) return new InventoryV3ValidationResult(issues);
            // Every rule below is about an Inventory V3 type: skip the rest of the scene (thousands of components) cheaply.
            if (target is Component && !(target.GetType().Namespace ?? string.Empty).StartsWith("MalbersAnimations.InventorySystem", StringComparison.Ordinal))
                return new InventoryV3ValidationResult(issues);
            var so = new SerializedObject(target);

            if (target is InventoryUITheme)
            {
                RecommendMissing(issues, so, target, "slotBackground", "Assign a slot background sprite so empty and occupied states share the intended visual language.");
                RecommendMissing(issues, so, target, "selectionCorners", "Assign a selection-corners sprite so focus is not communicated by colour alone.");
                var theme = (InventoryUITheme)target;
                if (theme.FocusFrameColor.a < 0.2f)
                    Add(issues, InvalidPairing, InventoryV3IssueSeverity.Warning, "The gamepad focus frame colour is nearly transparent, so controller focus will be hard to see.", target);
                foreach (InventoryThemeContrastResult failure in InventoryThemeContrast.Failures(theme))
                    Add(issues, ThemeContrast, InventoryV3IssueSeverity.Recommendation, "Low contrast: " + failure + ".", target);
            }
            else if (target is InventoryThemeScope scope)
                ValidateThemeScope(scope, issues);
            else if (IsProductionUI(target))
                ValidateProductionUI(target, so, issues);
            else if (target is InventoryFeatureShowcaseController)
            {
                Require(issues, so, target, "inventoryController", "Inventory controller");
                Require(issues, so, target, "loadoutController", "Loadout controller");
                Require(issues, so, target, "recipeCatalog", "Recipe catalog");
                Require(issues, so, target, "currencyAccount", "Currency account");
                Require(issues, so, target, "featureMockupRoot", "Feature-window root");
                RequireArray(issues, so, target, "featureRoots", "feature windows");
                foreach (string page in new[] { "playerChestPage", "chestPage", "shopPage", "lootPage", "walletPage", "hotbarPage", "sellPage" })
                    Require(issues, so, target, page, ObjectNames.NicifyVariableName(page));
            }
            else if (target is InventoryInteractionPresenter)
            {
                if (so.FindProperty("interactionCamera")?.objectReferenceValue == null)
                    Add(issues, MissingReference, IsPrefabContents(target) ? InventoryV3IssueSeverity.Recommendation : InventoryV3IssueSeverity.Error,
                        IsPrefabContents(target) ? "Assign the scene interaction camera after instantiating this UI prefab." : "Interaction camera is not assigned.", target);
                Require(issues, so, target, "promptRoot", "Prompt root");
                if (so.FindProperty("card")?.objectReferenceValue == null)
                {
                    Require(issues, so, target, "title", "Prompt title");
                    Require(issues, so, target, "description", "Prompt description");
                }
                bool directInput = so.FindProperty("handleDirectInput")?.boolValue ?? true;
                if (directInput && so.FindProperty("input")?.objectReferenceValue == null && ((Component)target).GetComponent<InventoryInputRouter>() == null)
                    Add(issues, MissingReference, InventoryV3IssueSeverity.Error, "Inventory input router is not assigned and no same-object fallback exists.", target);
                if (directInput && so.FindProperty("uiState")?.objectReferenceValue == null && ((Component)target).GetComponent<InventoryUIStateCoordinator>() == null)
                    Add(issues, MissingReference, InventoryV3IssueSeverity.Error, "UI state coordinator is required when the presenter handles direct input.", target);
            }
            else if (target is InventoryNotificationPresenter)
            {
                bool modal = so.FindProperty("firstTimeModal")?.objectReferenceValue != null;
                foreach (string property in modal
                    ? new[] { "manager", "inventory", "notificationRoot" }
                    : new[] { "manager", "inventory", "notificationRoot", "firstTimePanel", "firstTimeTitle", "firstTimeBody", "firstTimeIcon", "firstTimeClose" })
                    Require(issues, so, target, property, ObjectNames.NicifyVariableName(property));
                RequireArray(issues, so, target, "notificationRows", "notification rows");
            }
            else if (target is InventoryNotificationManager)
            {
                foreach (string property in new[] { "inventory", "featureState", "presenter" })
                    Require(issues, so, target, property, ObjectNames.NicifyVariableName(property));
                int visible = so.FindProperty("maximumVisibleNotifications")?.intValue ?? 0;
                InventoryNotificationPresenter notificationView = ((Component)target).GetComponent<InventoryNotificationPresenter>();
                int rows = notificationView != null
                    ? new SerializedObject(notificationView).FindProperty("notificationRows")?.arraySize ?? 0
                    : 0;
                if (rows < visible) Add(issues, EmptyCollection, InventoryV3IssueSeverity.Warning,
                    $"The manager allows {visible} visible notifications but only {rows} authored rows exist. Runtime can grow the pool; one-click repair can author it explicitly.", target);
            }
            else if (target is InventoryPagedCollectionView)
            {
                if ((so.FindProperty("rowPool")?.arraySize ?? 0) == 0)
                    Require(issues, so, target, "rowTemplate", "Reusable row template");
                RequireArray(issues, so, target, "rowPool", "pooled rows");
                Require(issues, so, target, "previousButton", "Previous-page button");
                Require(issues, so, target, "nextButton", "Next-page button");
                Require(issues, so, target, "pageLabel", "Page label");
            }
            else if (target is InventoryResponsiveLayout)
            {
                Require(issues, so, target, "canvasRect", "Canvas rect");
                Require(issues, so, target, "primaryWindow", "Primary inventory window");
                RequireArray(issues, so, target, "featureWindows", "responsive feature windows");
            }
            else if (target is InventorySafeArea)
                Require(issues, so, target, "target", "Safe-area target");
            else if (target is InventoryUIFocusController)
            {
                Require(issues, so, target, "stateCoordinator", "UI state coordinator");
                Require(issues, so, target, "input", "Input router");
                RequireArray(issues, so, target, "contexts", "focus contexts");
                SerializedProperty contexts = so.FindProperty("contexts");
                var states = new HashSet<int>();
                for (int i = 0; contexts != null && i < contexts.arraySize; i++)
                {
                    SerializedProperty row = contexts.GetArrayElementAtIndex(i);
                    int state = row.FindPropertyRelative("state")?.enumValueIndex ?? -1;
                    if (!states.Add(state)) Add(issues, InvalidNavigation, InventoryV3IssueSeverity.Error,
                        "Each screen state may have only one deterministic focus context.", target);
                    if (row.FindPropertyRelative("root")?.objectReferenceValue == null)
                        Add(issues, InvalidNavigation, InventoryV3IssueSeverity.Error, $"Focus context {i + 1} has no screen root.", target);
                }
            }
            else if (target is InventoryWindowController)
            {
                RequireMany(issues, so, target, "inventoryWindow", "closeButton", "tabs", "loadout", "featureShowcase");
                if (so.FindProperty("input")?.objectReferenceValue == null && ((Component)target).GetComponent<InventoryInputRouter>() == null)
                    Add(issues, MissingReference, InventoryV3IssueSeverity.Error, "Input is not assigned and no same-object InventoryInputRouter fallback exists.", target);
            }
            else if (target is InventoryTabController)
            {
                Require(issues, so, target, "inventory", "Inventory controller");
                RequireExactArray(issues, so, target, "tabButtons", 5, "five inventory category buttons");
                Require(issues, so, target, "activeTabLabel", "Active-category label");
            }
            else if (target is InventorySortDropdownController)
            {
                RequireMany(issues, so, target, "inventory", "toggleButton", "menuRoot");
                int buttons = RequireArray(issues, so, target, "optionButtons", "sort option buttons");
                int modes = RequireArray(issues, so, target, "optionModes", "sort option modes");
                if (buttons != modes) Add(issues, InvalidPairing, InventoryV3IssueSeverity.Error,
                    $"Sort options have {buttons} buttons but {modes} modes. These arrays must align by index.", target);
            }
            else if (target is InventoryPrimaryActionsController)
                RequireMany(issues, so, target, "inventory", "loadout", "features", "equipButton", "offHandButton",
                    "unequipButton", "hotbarButton", "splitButton", "deleteButton", "sellButton");
            else if (target is InventoryDialogueController)
                RequireMany(issues, so, target, "speakerText", "dialogueText", "advanceButton");
            else if (target is InventoryLocalizedText)
            {
                Require(issues, so, target, "target", "Localized TextMeshPro target");
                if (string.IsNullOrWhiteSpace(so.FindProperty("key")?.stringValue))
                    Add(issues, MissingLocalization, InventoryV3IssueSeverity.Warning, "Assign a stable localization key; the visible TextMeshPro value remains the fallback.", target);
            }
            else if (target is InventoryAccessibilityNode)
            {
                if (string.IsNullOrWhiteSpace(so.FindProperty("semanticId")?.stringValue))
                    Add(issues, MissingAccessibility, InventoryV3IssueSeverity.Error, "Assign a stable semantic ID for announcements and accessibility diagnostics.", target);
                bool label = so.FindProperty("labelSource")?.objectReferenceValue != null;
                bool fallback = !string.IsNullOrWhiteSpace(so.FindProperty("fallbackLabel")?.stringValue);
                if (!label && !fallback) Add(issues, MissingAccessibility, InventoryV3IssueSeverity.Warning,
                    "Assign a label source or fallback label so this control can be announced.", target);
            }
            else if (target is InventoryVendorPriceListView)
            {
                Require(issues, so, target, "buttonTemplate", "Price-button template");
                RequireArray(issues, so, target, "buttonPool", "price buttons");
            }
            else if (target is InventoryDescriptionScroller)
                RequireMany(issues, so, target, "text", "viewport");
            else if (target is InventoryGridHoverController)
                Require(issues, so, target, "inventory", "Inventory controller");
            else if (target is InventoryChestSlotDragHandler)
                RequireMany(issues, so, target, "coordinator", "page");
            else if (target is InventoryActionRunner)
            {
                if (so.FindProperty("actor")?.objectReferenceValue == null)
                    Add(issues, MissingReference, IsPrefabContents(target) ? InventoryV3IssueSeverity.Recommendation : InventoryV3IssueSeverity.Error,
                        IsPrefabContents(target) ? "The setup workflow assigns a scene player or the UI root as the action actor." : "Actor is not assigned.", target);
                Require(issues, so, target, "featureState", "Feature state");
            }
            else if (target is InventoryQuestForgeAdapter)
            {
                Require(issues, so, target, "inventory", "Inventory controller");
                bool installed = TypeExists("MalbersAnimations.QuestForge.QuestManager") || TypeExists("QuestManager");
                if (installed && so.FindProperty("questReceiver")?.objectReferenceValue == null)
                    Add(issues, MissingDependency, InventoryV3IssueSeverity.Recommendation,
                        "QuestForge is installed but no QuestEventReporter or QuestManager is assigned. Scene setup can assign an unambiguous receiver.", target);
            }
            else if (target is InventoryQuestRewardService)
            {
                // Both references are optional: unassigned, the service uses the player's inventory and wallet.
            }

            return new InventoryV3ValidationResult(issues);
        }

        public static InventoryV3ValidationResult ValidateCanvas(Canvas canvas)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (canvas == null)
            {
                Add(issues, InvalidCanvas, InventoryV3IssueSeverity.Error, "Select a Canvas or Inventory V3 UI root.");
                return new InventoryV3ValidationResult(issues);
            }
            if (canvas.GetComponent<CanvasScaler>() == null) Add(issues, InvalidCanvas, InventoryV3IssueSeverity.Error, "The production Canvas needs a Canvas Scaler.", canvas);
            if (canvas.GetComponent<GraphicRaycaster>() == null) Add(issues, InvalidCanvas, InventoryV3IssueSeverity.Error, "The production Canvas needs a Graphic Raycaster.", canvas);
            if (canvas.GetComponent<InventoryV3Controller>() == null) Add(issues, InvalidCanvas, InventoryV3IssueSeverity.Error, "The Canvas does not own an Inventory V3 controller.", canvas);
            EventSystem[] systems = Resources.FindObjectsOfTypeAll<EventSystem>().Where(value => value != null && value.gameObject.scene == canvas.gameObject.scene).ToArray();
            if (systems.Length == 0) Add(issues, MissingEventSystem, InventoryV3IssueSeverity.Error, "The scene has no EventSystem for mouse, keyboard, or gamepad UI input.", canvas);
            if (systems.Length > 1) Add(issues, DuplicateEventSystem, InventoryV3IssueSeverity.Error, $"The scene has {systems.Length} EventSystems. Keep one input authority.", canvas);
            foreach (Component component in canvas.GetComponentsInChildren<Component>(true).Where(IsPresentationComponent))
                issues.AddRange(Validate(component).Issues);
            return new InventoryV3ValidationResult(issues);
        }

        /// <summary>True for a component on a production UI (v2) canvas, whose presentation is built from screens.</summary>
        public static bool IsProductionUI(UnityEngine.Object target)
        {
            if (!(target is Component component) || target is InventoryUITheme) return false;
            var showcase = component.GetComponentInParent<InventoryFeatureShowcaseController>(true);
            return showcase != null && !showcase.LegacyPresentation;
        }

        // Production UI rules: services must be wired; the original presentation's windows, pages, and buttons are not used.
        private static void ValidateProductionUI(UnityEngine.Object target, SerializedObject so, List<InventoryV3ValidationIssue> issues)
        {
            switch (target)
            {
                case InventoryFeatureShowcaseController _:
                    RequireMany(issues, so, target, "inventoryController", "loadoutController", "recipeCatalog", "currencyAccount");
                    RequireArray(issues, so, target, "featureScreens", "production feature screens");
                    break;
                case InventoryInteractionPresenter _:
                    if (so.FindProperty("interactionCamera")?.objectReferenceValue == null)
                        Add(issues, MissingReference, IsPrefabContents(target) ? InventoryV3IssueSeverity.Recommendation : InventoryV3IssueSeverity.Error,
                            IsPrefabContents(target) ? "Assign the scene interaction camera after instantiating this UI prefab." : "Interaction camera is not assigned.", target);
                    RequireMany(issues, so, target, "promptRoot", "card");
                    break;
                case InventoryNotificationPresenter _:
                    RequireMany(issues, so, target, "manager", "inventory", "notificationRoot", "firstTimeModal");
                    RequireArray(issues, so, target, "notificationRows", "notification rows");
                    break;
                case InventoryNotificationManager _:
                    RequireMany(issues, so, target, "inventory", "featureState", "presenter");
                    break;
                case InventoryUIFocusController _:
                    RequireMany(issues, so, target, "stateCoordinator", "input");
                    RequireArray(issues, so, target, "contexts", "focus contexts");
                    break;
                case InventoryWindowController _:
                    if (so.FindProperty("input")?.objectReferenceValue == null && ((Component)target).GetComponent<InventoryInputRouter>() == null)
                        Add(issues, MissingReference, InventoryV3IssueSeverity.Error, "Input is not assigned and no same-object InventoryInputRouter fallback exists.", target);
                    break;
                case InventoryTabController _:
                    Require(issues, so, target, "inventory", "Inventory controller");
                    break;
                case InventoryPrimaryActionsController _:
                    RequireMany(issues, so, target, "inventory", "loadout", "features");
                    break;
                case InventoryDialogueController _:
                    RequireMany(issues, so, target, "speakerText", "dialogueText", "advanceButton");
                    break;
                case InventorySafeArea _:
                    Require(issues, so, target, "target", "Safe-area target");
                    break;
                case InventorySortDropdownController _:
                    RequireMany(issues, so, target, "inventory", "toggleButton", "menuRoot");
                    break;
                case InventoryActionRunner _:
                    Require(issues, so, target, "inventory", "Inventory controller");
                    break;
            }
        }

        private static void ValidateThemeScope(InventoryThemeScope scope, List<InventoryV3ValidationIssue> issues)
        {
            if (scope.Theme == null)
            {
                Add(issues, ThemeMissing, InventoryV3IssueSeverity.Warning, "The UI's Inventory Theme Scope has no theme. Pick one on the Helper's Themes page.", scope);
                return;
            }
            if (!Application.isPlaying && scope.IsStale)
                Add(issues, ThemeStale, InventoryV3IssueSeverity.Recommendation,
                    $"{scope.Theme.name} changed since this UI was coloured. It updates when you press Play; press Apply to UI on the Themes page to see it in the editor.", scope);
            if (!IsPrefabContents(scope))
            {
                GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(scope.gameObject);
                int overrides = root != null ? InventoryV3ThemeAssets.CountThemeOverrides(root) : 0;
                if (overrides > 0)
                    Add(issues, ThemeOverrides, InventoryV3IssueSeverity.Warning,
                        $"{overrides} themed colour(s) are overridden in this scene and would pin old colours. Press Apply to UI on the Themes page to clear them.", scope);
            }
        }

        public static bool IsPresentationComponent(Component value) => value is InventoryThemeScope ||
            value is InventoryFeatureShowcaseController || value is InventoryInteractionPresenter || value is InventoryNotificationManager || value is InventoryNotificationPresenter ||
            value is InventoryPagedCollectionView || value is InventoryResponsiveLayout || value is InventorySafeArea || value is InventoryUIFocusController ||
            value is InventoryWindowController || value is InventoryTabController || value is InventorySortDropdownController || value is InventoryPrimaryActionsController ||
            value is InventoryDialogueController || value is InventoryLocalizedText || value is InventoryAccessibilityNode || value is InventoryVendorPriceListView ||
            value is InventoryDescriptionScroller || value is InventoryGridHoverController || value is InventoryChestSlotDragHandler || value is InventoryActionRunner ||
            value is InventoryQuestForgeAdapter || value is InventoryQuestRewardService;

        private static void RequireMany(List<InventoryV3ValidationIssue> issues, SerializedObject so, UnityEngine.Object target, params string[] properties)
        { foreach (string property in properties) Require(issues, so, target, property, ObjectNames.NicifyVariableName(property)); }

        private static void Require(List<InventoryV3ValidationIssue> issues, SerializedObject so, UnityEngine.Object target, string property, string label)
        {
            SerializedProperty value = so.FindProperty(property);
            if (value != null && value.propertyType == SerializedPropertyType.ObjectReference && value.objectReferenceValue == null)
                Add(issues, MissingReference, InventoryV3IssueSeverity.Error, $"{label} is not assigned.", target);
        }

        private static void RecommendMissing(List<InventoryV3ValidationIssue> issues, SerializedObject so, UnityEngine.Object target, string property, string message)
        {
            if (so.FindProperty(property)?.objectReferenceValue == null) Add(issues, MissingReference, InventoryV3IssueSeverity.Recommendation, message, target);
        }

        private static int RequireArray(List<InventoryV3ValidationIssue> issues, SerializedObject so, UnityEngine.Object target, string property, string label)
        {
            SerializedProperty value = so.FindProperty(property); int count = value?.arraySize ?? 0;
            if (count == 0) Add(issues, EmptyCollection, InventoryV3IssueSeverity.Error, $"Assign one or more {label}.", target);
            else for (int i = 0; i < count; i++)
                if (value.GetArrayElementAtIndex(i).propertyType == SerializedPropertyType.ObjectReference && value.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    Add(issues, EmptyCollection, InventoryV3IssueSeverity.Error, $"{ObjectNames.NicifyVariableName(property)} contains a missing entry at index {i}.", target);
            return count;
        }

        private static void RequireExactArray(List<InventoryV3ValidationIssue> issues, SerializedObject so, UnityEngine.Object target, string property, int count, string label)
        {
            int actual = RequireArray(issues, so, target, property, label);
            if (actual != count) Add(issues, InvalidPairing, InventoryV3IssueSeverity.Error, $"Expected {count} {label}, but found {actual}.", target);
        }

        private static bool TypeExists(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetType(fullName, false) != null);
        private static bool IsPrefabContents(UnityEngine.Object target)
        {
            Component component = target as Component;
            return EditorUtility.IsPersistent(target) || (component != null &&
                (PrefabStageUtility.GetPrefabStage(component.gameObject) != null ||
                 component.gameObject.scene.path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)));
        }
        private static void Add(ICollection<InventoryV3ValidationIssue> issues, string id, InventoryV3IssueSeverity severity, string message, UnityEngine.Object context = null) =>
            issues.Add(new InventoryV3ValidationIssue(id, severity, message, context));
    }
}
