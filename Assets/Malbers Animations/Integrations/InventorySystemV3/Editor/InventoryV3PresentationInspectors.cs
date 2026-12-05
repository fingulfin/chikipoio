using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Shared drawing for the presentation inspectors.</summary>
    internal static class InventoryPresentationInspectorParts
    {
        public static bool On(SerializedObject so, string name)
        {
            SerializedProperty property = so.FindProperty(name);
            return property != null && (property.hasMultipleDifferentValues || property.boolValue);
        }

        public static bool Assigned(SerializedObject so, string name)
        {
            SerializedProperty property = so.FindProperty(name);
            return property != null && (property.hasMultipleDifferentValues || property.objectReferenceValue != null);
        }

        public static InventoryV3ValidationResult With(InventoryV3ValidationResult result, params InventoryV3ValidationIssue[] extra) =>
            extra.Length == 0 ? result : new InventoryV3ValidationResult(result.Issues.Concat(extra));
    }

    [CustomEditor(typeof(InventoryFeatureShowcaseController)), CanEditMultipleObjects]
    public sealed class InventoryFeatureShowcaseControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] legacyTabs = { "General", "References", "Events" };
        private static readonly string[] productionTabs = { "General", "Events" };

        protected override string Description => "Feature screens: chest, shop, cooking, loot, wallet, hotbar and selling";
        protected override string[] Tabs => InventoryPresentationInspectorParts.On(serializedObject, "legacyPresentation") ? legacyTabs : productionTabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            string[] names = Tabs;
            switch (names[Mathf.Clamp(tab, 0, names.Length - 1)])
            {
                case "References":
                    Group(() => Fields("featureMockupRoot", "openFeaturesButton", "featureRoots"));
                    Group(() => Fields("playerChestPage", "chestPage", "shopPage", "lootPage", "walletPage", "hotbarPage", "sellPage", "vendorPriceList"));
                    break;
                case "Events":
                    Group(() => Fields("onItemAcquired", "onItemSold", "onItemCrafted"));
                    break;
                default:
                    DrawGeneral();
                    break;
            }
        }

        private void DrawGeneral()
        {
            Group(() => Fields("inventoryController", "loadoutController", "currencyAccount", "notificationManager"));
            Group(() =>
            {
                Fields("workbench", "recipeCatalog");
                if (InventoryPresentationInspectorParts.Assigned(serializedObject, "workbench"))
                    Hint("The Workbench's recipe book is used instead of this catalog.");
                Field("cookingStation");
            });
            Group(() => Fields("legacyPresentation", "featureScreens"));
            Group(() => Fields("dynamicCurrencies", "shopItems"));
            Group(() =>
            {
                bool coordinated = targets.Any(value => ((Component)value).GetComponent<InventoryPersistenceCoordinator>() != null);
                using (new EditorGUI.DisabledScope(coordinated))
                {
                    Fields("loadExistingSaveOnStart", "autoSave");
                    Field("saveFileName", show: InventoryPresentationInspectorParts.On(serializedObject, "autoSave") ||
                        InventoryPresentationInspectorParts.On(serializedObject, "loadExistingSaveOnStart"));
                }
                if (coordinated) Hint("Saved by the Persistence Coordinator on this object.");
            });
            Tools(("Open Production UI Setup", true, () => InventoryV3HelperWindow.OpenPresentationSetup()));
        }
    }

    [CustomEditor(typeof(InventoryWindowController)), CanEditMultipleObjects]
    public sealed class InventoryWindowControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "References", "Events" };

        protected override string Description => "Opens, closes and backs out of the inventory window";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.Validate(value);
            SerializedProperty layers = new SerializedObject(value).FindProperty("layers");
            var extra = new System.Collections.Generic.List<InventoryV3ValidationIssue>();
            for (int i = 0; layers != null && i < layers.arraySize; i++)
            {
                Object layer = layers.GetArrayElementAtIndex(i).objectReferenceValue;
                if (layer != null && !(layer is IInventoryWindowLayer))
                    extra.Add(new InventoryV3ValidationIssue("INV3-PRESENTATION-WINDOW-LAYER", InventoryV3IssueSeverity.Warning,
                        $"Layer {i + 1} ('{layer.name}') is not a window layer, such as the loadout or controls screen, so it is ignored.", value));
            }
            return InventoryPresentationInspectorParts.With(result, extra.ToArray());
        }

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    Group(() => Fields("inventoryWindow", "closeButton", "openOnStart"));
                    break;
                case 1:
                    Group(() => Fields("tabs", "loadout", "featureShowcase", "stationWindow", "input"));
                    Group(() =>
                    {
                        AutoField("focusController", "the focus controller on this object");
                        AutoField("itemActions", "found under the window");
                        Field("layers");
                    });
                    break;
                default:
                    Group(() => Fields("onOpened", "onClosed"));
                    break;
            }
        }
    }

    [CustomEditor(typeof(InventoryUIFocusController)), CanEditMultipleObjects]
    public sealed class InventoryUIFocusControllerEditor : InventoryV3Inspector
    {
        protected override string Description => "Restores controller focus for each inventory screen";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("stateCoordinator", "input"));
            Group(() => Field("contexts"));
            if (Single) DrawFocusWarnings((InventoryUIFocusController)target);
            Tools(("Open Controller Setup", true, () => InventoryV3HelperWindow.OpenControllerSetup()));
        }

        private void DrawFocusWarnings(InventoryUIFocusController focus)
        {
            if (!InventoryPresentationInspectorParts.Assigned(serializedObject, "input"))
                Warning("No input router is assigned; controller device changes will not re-home focus.");
            if (!InventoryPresentationInspectorParts.Assigned(serializedObject, "stateCoordinator"))
                Warning("No UI state coordinator is assigned; focus will not follow screen-state changes.");

            Canvas canvas = focus.GetComponentInParent<Canvas>();
            GameObject canvasRoot = canvas != null ? canvas.gameObject : null;
            SerializedProperty contexts = serializedObject.FindProperty("contexts");
            for (int i = 0; contexts != null && i < contexts.arraySize; i++)
            {
                SerializedProperty element = contexts.GetArrayElementAtIndex(i);
                SerializedProperty stateProp = element.FindPropertyRelative("state");
                string stateName = stateProp.enumDisplayNames[stateProp.enumValueIndex];
                GameObject root = element.FindPropertyRelative("root").objectReferenceValue as GameObject;
                Selectable first = element.FindPropertyRelative("firstSelection").objectReferenceValue as Selectable;
                if (root == null)
                    Warning($"'{stateName}' has no context root; focus falls back to the whole canvas.");
                else if (canvasRoot != null && root == canvasRoot)
                    Warning($"'{stateName}' uses the entire canvas as its focus root. Point it at the specific screen so focus and back-out stay contained.");
                if (first == null)
                    Info($"'{stateName}' has no explicit first control; the root's first navigable control is used. Assign one for fully deterministic focus.");
                else if (first.navigation.mode == Navigation.Mode.None || first.name.IndexOf("Backdrop", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    Warning($"'{stateName}' first control '{first.name}' is a backdrop or non-navigable; controller focus would be stuck. Choose a real control.");
            }

            if (canvas != null && canvas.GetComponent<InventoryWindowController>() == null && focus.GetComponent<InventoryWindowController>() == null)
                Warning("No Inventory Window Controller was found to own the Cancel/back-out policy for these screens.");

            UnityEngine.EventSystems.EventSystem[] systems = Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include);
            UnityEngine.EventSystems.EventSystem eventSystem = systems.Length > 0 ? systems[0] : null;
            if (eventSystem != null)
            {
                System.Type moduleType = InventoryV3ControllerReadinessService.InputSystemUiModuleType();
                bool hasNewModule = moduleType != null && eventSystem.GetComponent(moduleType) != null;
                bool hasLegacyModule = eventSystem.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>() != null;
                if (hasLegacyModule && !hasNewModule)
                    Warning("The EventSystem uses only the legacy StandaloneInputModule; gamepad focus will not work under New-Input projects. Run Controller Setup to upgrade it.");
            }
        }
    }

    [CustomEditor(typeof(InventoryPagedCollectionView)), CanEditMultipleObjects]
    public sealed class InventoryPagedCollectionViewEditor : InventoryV3Inspector
    {
        protected override string Description => "Pooled rows with page buttons";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("pageSize");
                AutoField("rowTemplate", "the first pooled row is copied");
                Field("rowPool");
                Hint("The pool grows to the page size at runtime.");
            });
            Group(() => Fields("previousButton", "nextButton", "pageLabel"));
        }
    }

    [CustomEditor(typeof(InventoryVendorPriceListView)), CanEditMultipleObjects]
    public sealed class InventoryVendorPriceListViewEditor : InventoryV3Inspector
    {
        protected override string Description => "Pooled currency buttons for a vendor's price";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("buttonTemplate", "buttonPool"));
            Group(() => Fields("normalColor", "selectedColor"));
        }
    }

    [CustomEditor(typeof(InventoryResponsiveLayout)), CanEditMultipleObjects]
    public sealed class InventoryResponsiveLayoutEditor : InventoryV3Inspector
    {
        protected override string Description => "Scales the inventory windows to fit the canvas";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("canvasRect", "primaryWindow", "featureWindows"));
            Group(() => Fields("horizontalMargin", "verticalMargin", "primaryBottomReserve"));
        }
    }

    [CustomEditor(typeof(InventorySafeArea)), CanEditMultipleObjects]
    public sealed class InventorySafeAreaEditor : InventoryV3Inspector
    {
        protected override string Description => "Keeps this UI inside the device's safe area";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("target", "horizontal", "vertical"));
            if (!InventoryPresentationInspectorParts.On(serializedObject, "horizontal") && !InventoryPresentationInspectorParts.On(serializedObject, "vertical"))
                Warning("Horizontal and Vertical are both off, so the safe area changes nothing.");
        }
    }

    [CustomEditor(typeof(InventoryTabController)), CanEditMultipleObjects]
    public sealed class InventoryTabControllerEditor : InventoryV3Inspector
    {
        protected override string Description => "Inventory category tabs";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("inventory", "tabButtons", "activeTabLabel"));
            Group(() => Fields("tintButtons", "normalColor", "selectedColor"));
        }
    }

    [CustomEditor(typeof(InventorySortDropdownController)), CanEditMultipleObjects]
    public sealed class InventorySortDropdownControllerEditor : InventoryV3Inspector
    {
        protected override string Description => "Sort menu: one button per sort mode";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("inventory", "toggleButton", "menuRoot"));
            Group(DrawOptions);
        }

        // Buttons and modes pair by index, so they are drawn and resized together.
        private void DrawOptions()
        {
            SerializedProperty buttons = Find("optionButtons"), modes = Find("optionModes");
            if (buttons == null || modes == null) return;
            if (!Single)
            {
                Fields("optionButtons", "optionModes");
                return;
            }
            int rows = Mathf.Max(buttons.arraySize, modes.arraySize);
            EditorGUI.BeginChangeCheck();
            int count = EditorGUILayout.DelayedIntField(new GUIContent("Options", "Each button sorts by the mode beside it."), rows);
            if (EditorGUI.EndChangeCheck()) buttons.arraySize = modes.arraySize = Mathf.Clamp(count, 0, 32);
            for (int i = 0; i < rows; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField((i + 1).ToString(), GUILayout.Width(18f));
                    if (i < buttons.arraySize) EditorGUILayout.PropertyField(buttons.GetArrayElementAtIndex(i), GUIContent.none);
                    else EditorGUILayout.LabelField("(no button)", InventoryV3InspectorStyle.HintStyle);
                    if (i < modes.arraySize) EditorGUILayout.PropertyField(modes.GetArrayElementAtIndex(i), GUIContent.none);
                    else EditorGUILayout.LabelField("(no mode)", InventoryV3InspectorStyle.HintStyle);
                }
            }
        }
    }

    [CustomEditor(typeof(InventoryPrimaryActionsController)), CanEditMultipleObjects]
    public sealed class InventoryPrimaryActionsControllerEditor : InventoryV3Inspector
    {
        protected override string Description => "Routes the selected item's action buttons";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("inventory", "loadout", "features"));
            Group(() => Fields("equipButton", "offHandButton", "unequipButton", "hotbarButton", "splitButton", "deleteButton", "sellButton"));
        }
    }

    [CustomEditor(typeof(InventoryDialogueController)), CanEditMultipleObjects]
    public sealed class InventoryDialogueControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "References", "Events" };

        protected override string Description => "Merchant dialogue, typed out one character at a time";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 0) Group(() => Fields("speaker", "lines", "characterDelay"));
            else if (tab == 1) Group(() => Fields("speakerText", "dialogueText", "advanceButton"));
            else Group(() => Fields("onDialogueStarted", "onDialogueCompleted"));
        }
    }

    [CustomEditor(typeof(InventoryLocalizedText)), CanEditMultipleObjects]
    public sealed class InventoryLocalizedTextEditor : InventoryV3Inspector
    {
        protected override string Description => "Localizes one text by its key";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() => Fields("target", "key", "fallback"));
    }

    [CustomEditor(typeof(InventoryAccessibilityNode)), CanEditMultipleObjects]
    public sealed class InventoryAccessibilityNodeEditor : InventoryV3Inspector
    {
        protected override string Description => "Announces this control for accessibility";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() =>
        {
            Fields("semanticId", "labelSource", "fallbackLabel");
            Hint("The fallback is read when the label source is empty.");
        });
    }

    [CustomEditor(typeof(InventoryDescriptionScroller)), CanEditMultipleObjects]
    public sealed class InventoryDescriptionScrollerEditor : InventoryV3Inspector
    {
        protected override string Description => "Scrolls long item descriptions inside their viewport";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("text", "viewport"));
            Group(() => Fields("delay", "speed"));
        }
    }

    [CustomEditor(typeof(InventoryGridHoverController)), CanEditMultipleObjects]
    public sealed class InventoryGridHoverControllerEditor : InventoryV3Inspector
    {
        protected override string Description => "Remembers the last hovered inventory slot";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() => Field("inventory"));
    }

    [CustomEditor(typeof(InventoryChestSlotDragHandler)), CanEditMultipleObjects]
    public sealed class InventoryChestSlotDragHandlerEditor : InventoryV3Inspector
    {
        protected override string Description => "Drag and drop for one chest row";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() =>
        {
            Fields("coordinator", "page", "grid");
            bool paged = InventoryPresentationInspectorParts.Assigned(serializedObject, "page");
            Field("localIndex", paged ? "Row In Page" : "Slot Index");
        });
    }

    [CustomEditor(typeof(InventoryActionRunner)), CanEditMultipleObjects]
    public sealed class InventoryActionRunnerEditor : InventoryV3Inspector
    {
        protected override string Description => "Actor and feature context for item actions";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() => Fields("actor", "featureState"));
    }

    [CustomEditor(typeof(InventoryPinnedRecipeTracker)), CanEditMultipleObjects]
    public sealed class InventoryPinnedRecipeTrackerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Motion", "References" };

        protected override string Description => "HUD list of pinned recipes and their progress";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var so = new SerializedObject(value);
            if (!so.FindProperty("hideWhileScreenOpen").boolValue || so.FindProperty("uiState").objectReferenceValue != null) return null;
            return new InventoryV3ValidationResult(new[] { new InventoryV3ValidationIssue("INV3-PRESENTATION-TRACKER-STATE", InventoryV3IssueSeverity.Warning,
                "Hide While Screen Open needs a UI State (References) to know when a screen is open.", value) });
        }

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    Group(() => Fields("offset", "width", "maximumShown", "hideWhileScreenOpen"));
                    break;
                case 1:
                    Group(() => Fields("maxQueuedBeats", "completedHoldSeconds"));
                    Group(() => Fields("reduceMotion", "completedPopScale", "markSeconds", "progressPulseScale", "progressPulseSeconds"));
                    break;
                default:
                    Group(() =>
                    {
                        Fields("workbench", "loadout", "uiState");
                        ThemeField("theme");
                    });
                    break;
            }
        }
    }

    [CustomEditor(typeof(InventoryQuestForgeAdapter)), CanEditMultipleObjects]
    public sealed class InventoryQuestForgeAdapterEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Reports the items the player collects to QuestForge";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Fields("onItemCollected", "onItemCollectedWithQuantity"));
                return;
            }
            Group(() =>
            {
                AutoField("inventory", "the inventory on this object");
                AutoField("questReceiver", "a QuestEventReporter or QuestManager is found in the scene. The events fire either way.");
            });
            Group(() =>
            {
                Field("countedReasons");
                Hint("Chest withdrawals, loading a save and moving items never count.");
            });
        }
    }

    [CustomEditor(typeof(InventoryQuestRewardService)), CanEditMultipleObjects]
    public sealed class InventoryQuestRewardServiceEditor : InventoryV3Inspector
    {
        protected override string Description => "Grants quest rewards to the inventory and wallet in one step";

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PresentationValidationService.Validate(value);

        protected override void DrawTab(int tab) => Group(() =>
        {
            AutoField("inventory", "the player's inventory");
            AutoField("currencyAccount", "the player's wallet");
        });
    }
}
