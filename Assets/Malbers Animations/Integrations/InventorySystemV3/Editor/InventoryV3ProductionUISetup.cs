using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Preview-first creation/adoption of the shipped all-workflow Inventory V3 uGUI template.</summary>
    public static class InventoryV3ProductionUISetupPlanner
    {
        /// <summary>
        /// The original (v1) production UI. It is only the build source that the production UI (v2) is generated
        /// from (see InventoryV3ProductionUIv2Setup); new scenes are never given it, because it does not follow themes.
        /// </summary>
        public static readonly string TemplatePath = InventoryV3PackagePaths.Combine("Prefabs/InventoryV3ProductionUI_v1.prefab");
        /// <summary>The production UI (v2) template, used for new scenes by default.</summary>
        public static readonly string TemplatePathV2 = InventoryV3PackagePaths.Combine("Prefabs/InventoryV3ProductionUI_v2.prefab");
        /// <summary>Every new scene gets the production UI (v2).</summary>
        public static string CreationTemplatePath => TemplatePathV2;

        internal static bool IsProductionV2(Canvas canvas)
        {
            var showcase = canvas != null ? canvas.GetComponent<InventoryFeatureShowcaseController>() : null;
            return showcase != null && !showcase.LegacyPresentation;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Refresh Production UI Template")]
        public static void RefreshProductionTemplate()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TemplatePath);
            if (root == null) throw new InvalidOperationException("The Inventory V3 production UI template is missing.");
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                InventoryPrimaryActionsController actions = canvas != null
                    ? canvas.GetComponent<InventoryPrimaryActionsController>()
                    : null;
                if (canvas == null || actions == null)
                    throw new InvalidOperationException("The production template has no Inventory V3 primary action surface.");

                var serialized = new SerializedObject(actions);
                SerializedProperty offHand = serialized.FindProperty("offHandButton");
                Button assigned = offHand?.objectReferenceValue as Button;
                if (assigned == null)
                {
                    Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
                    assigned = buttons.FirstOrDefault(value => value.name == "Off Hand Button");
                    Button equip = buttons.FirstOrDefault(value => value.name == "Equip Button");
                    if (assigned == null && equip != null && equip.transform.parent != null)
                    {
                        GameObject clone = UnityEngine.Object.Instantiate(equip.gameObject, equip.transform.parent);
                        clone.name = "Off Hand Button";
                        clone.transform.SetSiblingIndex(equip.transform.GetSiblingIndex() + 1);
                        TMP_Text tmp = clone.GetComponentInChildren<TMP_Text>(true);
                        if (tmp != null) tmp.text = "EQUIP OFF HAND";
                        Text legacy = clone.GetComponentInChildren<Text>(true);
                        if (legacy != null) legacy.text = "EQUIP OFF HAND";
                        assigned = clone.GetComponent<Button>();
                    }
                    if (offHand != null) offHand.objectReferenceValue = assigned;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                RectTransform grid = canvas.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(value => value.name == "Primary Action Grid");
                if (grid != null && grid.sizeDelta.y < 194f)
                    grid.sizeDelta = new Vector2(grid.sizeDelta.x, 194f);

                Button sortButton = canvas.GetComponentsInChildren<Button>(true)
                    .FirstOrDefault(value => value.name == "Sort Button");
                if (sortButton != null)
                {
                    TMP_Text sortLabel = sortButton.GetComponentInChildren<TMP_Text>(true);
                    if (sortLabel != null)
                    {
                        sortLabel.text = "SORT";
                        InventoryLocalizedText localized = sortLabel.GetComponent<InventoryLocalizedText>();
                        if (localized != null)
                        {
                            var localizedSerialized = new SerializedObject(localized);
                            SerializedProperty fallback = localizedSerialized.FindProperty("fallback");
                            if (fallback != null) fallback.stringValue = "SORT";
                            localizedSerialized.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }

                InventoryV3NavigationSetup.Configure(canvas);

                PrefabUtility.SaveAsPrefabAsset(root, TemplatePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static InventoryV3SetupPlan Build(GameObject selected)
        {
            Scene scene = selected != null && selected.scene.IsValid() ? selected.scene : SceneManager.GetActiveScene();
            var steps = new List<IInventoryV3SetupStep>();
            if (!scene.IsValid() || !scene.isLoaded)
                return ConflictPlan("PRESENTATION-SCENE", "Open an editable scene", "Production UI setup requires a loaded scene or an open Prefab Stage.", "No active scene");

            InventoryV3Controller[] controllers = FindScene<InventoryV3Controller>(scene);
            Canvas target = ResolveCanvas(selected);
            bool prefabMode = PrefabStageUtility.GetCurrentPrefabStage()?.scene == scene;

            if (selected == null && controllers.Length == 1) target = controllers[0].GetComponentInParent<Canvas>();
            if (controllers.Length > 1)
                return ConflictPlan("PRESENTATION-CORE", "Resolve inventory authority", $"The target scene has {controllers.Length} Inventory V3 controllers. Keep exactly one before adopting UI.", scene.name);
            if (selected != null && target == null)
                return ConflictPlan("PRESENTATION-TARGET", "Select a production UI root", "Select the Canvas, its Inventory V3 UI parent, or a child of that Canvas.", selected.name);
            if (target != null && controllers.Length == 1 && controllers[0].gameObject != target.gameObject)
                return ConflictPlan("PRESENTATION-CORE", "Resolve inventory authority", $"The selected Canvas does not own the scene's unique controller on '{controllers[0].name}'.", target.name);

            bool create = target == null;
            if (create && prefabMode)
                return ConflictPlan("PRESENTATION-PREFAB-CREATE", "Select the prefab root", "In Prefab Mode, adopt or repair the open prefab root. Scene-template instantiation is intentionally unavailable.", scene.name);
            if (create && AssetDatabase.LoadAssetAtPath<GameObject>(CreationTemplatePath) == null)
                return ConflictPlan("PRESENTATION-TEMPLATE", "Production UI template is missing", $"Restore the package asset at {CreationTemplatePath} before creating a production UI.", scene.name);
            if (!create && !IsProductionV2(target) && target.transform.Find("Inventory Window") == null)
                return ConflictPlan("PRESENTATION-HIERARCHY", "Use a compatible UI hierarchy", "The selected Canvas has no 'Inventory Window'. Preserve this custom Canvas and instantiate the production template in a clean scene instead of guessing its layout.", target.name);
            if (!create && HasDuplicateEventSystems(scene))
                return ConflictPlan("PRESENTATION-EVENTSYSTEM", "Resolve EventSystem authority", "Multiple EventSystems already exist. Keep one before repairing production UI input.", scene.name);

            bool pending = create || NeedsRepair(target);
            steps.Add(new PresentationSetupStep(create, target, scene, pending));
            return new InventoryV3SetupPlan(create ? "Create production Inventory V3 UI" : "Repair production Inventory V3 UI",
                InventoryV3SetupTemplate.FullFeature, steps);
        }

        public static InventoryV3SetupReport Execute(GameObject selected)
        {
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(Build(selected));
            if (report.Succeeded)
            {
                Scene scene = Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid()
                    ? Selection.activeGameObject.scene : SceneManager.GetActiveScene();
                if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            }
            return report;
        }

        private static bool NeedsRepair(Canvas canvas)
        {
            if (canvas == null || canvas.GetComponent<CanvasScaler>() == null || canvas.GetComponent<GraphicRaycaster>() == null) return true;
            EventSystem[] systems = FindScene<EventSystem>(canvas.gameObject.scene);
            if (systems.Length != 1) return true;
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.ValidateCanvas(canvas);
            return result.ErrorCount > 0 || result.WarningCount > 0 || HasDeterministicReferenceGap(canvas);
        }

        private static bool HasDeterministicReferenceGap(Canvas canvas)
        {
            InventoryV3Controller inventory = canvas.GetComponent<InventoryV3Controller>();
            InventoryLoadoutController loadout = canvas.GetComponent<InventoryLoadoutController>();
            InventoryFeatureShowcaseController features = canvas.GetComponent<InventoryFeatureShowcaseController>();
            InventoryInputRouter input = canvas.GetComponent<InventoryInputRouter>();
            InventoryUIStateCoordinator state = canvas.GetComponent<InventoryUIStateCoordinator>();
            InventoryCurrencyAccount account = canvas.GetComponent<InventoryCurrencyAccount>();
            InventoryNotificationManager manager = canvas.GetComponent<InventoryNotificationManager>();
            InventoryNotificationPresenter notificationView = canvas.GetComponent<InventoryNotificationPresenter>();
            return inventory == null || loadout == null || features == null || input == null || state == null || account == null ||
                   manager == null || notificationView == null ||
                   Reference(loadout, "inventoryController") != inventory || Reference(features, "inventoryController") != inventory ||
                   Reference(features, "loadoutController") != loadout || Reference(features, "currencyAccount") != account ||
                   Reference(features, "notificationManager") != manager || Reference(manager, "inventory") != inventory ||
                   Reference(manager, "featureState") != features || Reference(manager, "presenter") != notificationView ||
                   Reference(notificationView, "manager") != manager ||
                   (!IsProductionV2(canvas) && Reference(canvas.GetComponent<InventoryPrimaryActionsController>(), "offHandButton") == null) ||
                   canvas.GetComponent<InventoryWindowController>() == null || canvas.GetComponent<InventoryInteractionPresenter>() == null;
        }

        private static InventoryV3SetupStepResult Configure(InventoryV3SetupExecutionContext context, bool create, Canvas existing, Scene scene)
        {
            GameObject root;
            Canvas canvas = existing;
            if (create)
            {
                GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(CreationTemplatePath);
                if (template == null) return InventoryV3SetupStepResult.Failure("The production UI template could not be loaded.");
                root = PrefabUtility.InstantiatePrefab(template, scene) as GameObject;
                if (root == null) return InventoryV3SetupStepResult.Failure("Unity could not instantiate the production UI template.");
                context.RegisterCreatedObject(root);
                root.name = "Inventory V3 Production UI";
                canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return InventoryV3SetupStepResult.Failure("The production template contains no Canvas.");
            }
            else root = canvas.transform.root.gameObject;

            if (canvas.GetComponent<CanvasScaler>() == null) Undo.AddComponent<CanvasScaler>(canvas.gameObject);
            if (canvas.GetComponent<GraphicRaycaster>() == null) Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);
            if (canvas.GetComponent<InventoryNotificationPresenter>() == null) Undo.AddComponent<InventoryNotificationPresenter>(canvas.gameObject);
            if (canvas.GetComponent<InventoryNotificationManager>() == null) Undo.AddComponent<InventoryNotificationManager>(canvas.gameObject);
            EnsureEventSystem(context, root, scene);
            Camera camera = EnsureCamera(context, scene);
            EnsureLight(context, scene);
            WireDeterministicReferences(context, canvas, camera, scene);
            // The production UI builds its own navigation; the path-based setup is for the original UI.
            if (!IsProductionV2(canvas)) InventoryV3NavigationSetup.Configure(canvas);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(scene);
            InventoryV3ValidationResult result = InventoryV3PresentationValidationService.ValidateCanvas(canvas);
            if (result.HasBlockingErrors)
                return InventoryV3SetupStepResult.Failure("The generated UI still has blocking validation issues: " +
                    string.Join(" | ", result.Issues.Where(issue => issue.Severity == InventoryV3IssueSeverity.Error).Take(4).Select(issue => issue.Message)));
            return InventoryV3SetupStepResult.Success(create
                ? "Created the complete Inventory V3 UI/core, camera, lighting, EventSystem, focus, accessibility, localization, and optional-integration surfaces."
                : "Repaired deterministic production UI references without replacing authored layout or content.");
        }

        // The V3 UI action asset (copied from the Malbers input asset, amended for A=Submit/B=Cancel). Assigned to the
        // Input System UI module so the EventSystem works under New-Input-only projects.
        private static readonly string UiActionAssetPath =
            InventoryV3PackagePaths.Combine("Runtime/Input/InventoryV3 Inputs.inputactions");

        private static void EnsureEventSystem(InventoryV3SetupExecutionContext context, GameObject root, Scene scene)
        {
            EventSystem[] systems = FindScene<EventSystem>(scene);
            EventSystem embedded = root.GetComponentInChildren<EventSystem>(true);
            if (systems.Length > 1 && embedded != null)
            {
                EventSystem external = systems.FirstOrDefault(value => value != embedded);
                if (external != null) { context.DestroyObject(embedded.gameObject); systems = FindScene<EventSystem>(scene); }
            }

            Type inputModule = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule", false))
                .FirstOrDefault(type => type != null);

            if (systems.Length > 0)
            {
                // Adopt the existing EventSystem, but upgrade a legacy StandaloneInputModule to the Input System UI
                // module so the UI works without the legacy Input Manager (New-Input-only projects).
                if (inputModule != null) EnsureInputSystemUiModule(systems[0].gameObject, inputModule);
                return;
            }

            var owner = new GameObject("Inventory V3 EventSystem", typeof(EventSystem));
            SceneManager.MoveGameObjectToScene(owner, scene); context.RegisterCreatedObject(owner);
            if (inputModule != null) EnsureInputSystemUiModule(owner, inputModule);
            else Undo.AddComponent<StandaloneInputModule>(owner);
        }

        // Ensures the given EventSystem owner uses the Input System UI module wired to the V3 UI action asset.
        // Removes a legacy StandaloneInputModule if present, and only assigns the asset when none is set (never
        // clobbers a customer's own UI action asset). Reflection keeps the Editor assembly free of a hard Input
        // System dependency, matching the existing pattern in this file.
        private static void EnsureInputSystemUiModule(GameObject owner, Type inputModuleType)
        {
            StandaloneInputModule legacy = owner.GetComponent<StandaloneInputModule>();
            if (legacy != null) Undo.DestroyObjectImmediate(legacy);

            Component module = owner.GetComponent(inputModuleType);
            if (module == null) module = Undo.AddComponent(owner, inputModuleType);

            System.Reflection.PropertyInfo assetProperty = inputModuleType.GetProperty("actionsAsset");
            if (assetProperty == null) return;
            // Unity's default UI actions count as empty: Unity adds them to every EventSystem, and their Navigate includes
            // the right stick (which should scroll the details, not move the slot).
            UnityEngine.Object current = assetProperty.GetValue(module, null) as UnityEngine.Object;
            if (current != null && !InventoryV3ControllerReadinessService.IsUnityDefaultUIActions(current)) return;

            Type assetType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("UnityEngine.InputSystem.InputActionAsset", false))
                .FirstOrDefault(type => type != null);
            if (assetType == null) return;

            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath(UiActionAssetPath, assetType);
            if (asset != null) assetProperty.SetValue(module, asset, null);
        }

        private static Camera EnsureCamera(InventoryV3SetupExecutionContext context, Scene scene)
        {
            Camera[] cameras = FindScene<Camera>(scene);
            Camera camera = cameras.FirstOrDefault(value => value.CompareTag("MainCamera")) ?? cameras.FirstOrDefault();
            if (camera != null) return camera;
            var owner = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            SceneManager.MoveGameObjectToScene(owner, scene); context.RegisterCreatedObject(owner);
            owner.tag = "MainCamera"; owner.transform.position = new Vector3(0f, 2f, -10f);
            return owner.GetComponent<Camera>();
        }

        private static void EnsureLight(InventoryV3SetupExecutionContext context, Scene scene)
        {
            if (FindScene<Light>(scene).Any(value => value.type == LightType.Directional)) return;
            var owner = new GameObject("Directional Light", typeof(Light));
            SceneManager.MoveGameObjectToScene(owner, scene); context.RegisterCreatedObject(owner);
            Light light = owner.GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 1f;
            owner.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void WireDeterministicReferences(InventoryV3SetupExecutionContext context, Canvas canvas, Camera camera, Scene scene)
        {
            GameObject owner = canvas.gameObject;
            InventoryV3Controller inventory = owner.GetComponent<InventoryV3Controller>();
            InventoryLoadoutController loadout = owner.GetComponent<InventoryLoadoutController>();
            InventoryFeatureShowcaseController features = owner.GetComponent<InventoryFeatureShowcaseController>();
            InventoryInputRouter input = owner.GetComponent<InventoryInputRouter>();
            InventoryUIStateCoordinator state = owner.GetComponent<InventoryUIStateCoordinator>();
            InventoryCurrencyAccount account = owner.GetComponent<InventoryCurrencyAccount>();
            InventoryNotificationPresenter notifications = owner.GetComponent<InventoryNotificationPresenter>();
            InventoryNotificationManager notificationManager = owner.GetComponent<InventoryNotificationManager>();
            InventoryPrimaryActionsController primaryActions = owner.GetComponent<InventoryPrimaryActionsController>();
            Button offHandButton = EnsureOffHandButton(context, canvas);

            SetReference(context, loadout, "inventoryController", inventory);
            SetReference(context, features, "inventoryController", inventory); SetReference(context, features, "loadoutController", loadout); SetReference(context, features, "currencyAccount", account); SetReference(context, features, "notificationManager", notificationManager);
            SetReference(context, owner.GetComponent<InventoryWindowController>(), "tabs", owner.GetComponent<InventoryTabController>());
            SetReference(context, owner.GetComponent<InventoryWindowController>(), "loadout", loadout); SetReference(context, owner.GetComponent<InventoryWindowController>(), "featureShowcase", features); SetReference(context, owner.GetComponent<InventoryWindowController>(), "input", input);
            SetReference(context, owner.GetComponent<InventoryTabController>(), "inventory", inventory);
            SetReference(context, owner.GetComponent<InventorySortDropdownController>(), "inventory", inventory);
            SetReference(context, primaryActions, "inventory", inventory); SetReference(context, primaryActions, "loadout", loadout);
            SetReference(context, primaryActions, "features", features); SetReference(context, primaryActions, "offHandButton", offHandButton);
            SetReference(context, owner.GetComponent<InventoryGridHoverController>(), "inventory", inventory);
            SetReference(context, owner.GetComponent<InventoryUIFocusController>(), "stateCoordinator", state); SetReference(context, owner.GetComponent<InventoryUIFocusController>(), "input", input);
            SetReference(context, notificationManager, "inventory", inventory); SetReference(context, notificationManager, "featureState", features); SetReference(context, notificationManager, "presenter", notifications);
            SetReference(context, notifications, "manager", notificationManager); SetReference(context, notifications, "featureState", features); SetReference(context, notifications, "inventory", inventory);
            InventoryChestCoordinator chestCoordinator = owner.GetComponent<InventoryChestCoordinator>();
            SetReference(context, chestCoordinator, "playerInventory", inventory);
            SetReference(context, chestCoordinator, "featureShowcase", features);
            SetReference(context, chestCoordinator, "transferQuantitySlider", canvas.transform.Find(
                "V3 Feature Mockups/03 Chest Storage/Window/Transfer Quantity Slider")?.GetComponent<Slider>());
            SetReference(context, owner.GetComponent<InventoryActionRunner>(), "actor", FindActor(scene) ?? owner); SetReference(context, owner.GetComponent<InventoryActionRunner>(), "featureState", features);
            InventoryInteractionPresenter presenter = owner.GetComponent<InventoryInteractionPresenter>();
            SetReference(context, presenter, "interactionCamera", camera); SetReference(context, presenter, "input", input); SetReference(context, presenter, "uiState", state);
            SetReference(context, owner.GetComponent<InventoryQuestForgeAdapter>(), "inventory", inventory);
            SetReference(context, owner.GetComponent<InventoryQuestForgeAdapter>(), "questReceiver", FindQuestReceiver(scene));
            SetReference(context, owner.GetComponent<InventoryQuestRewardService>(), "inventory", inventory); SetReference(context, owner.GetComponent<InventoryQuestRewardService>(), "currencyAccount", account);
            InventoryPersistenceCoordinator persistence = owner.GetComponent<InventoryPersistenceCoordinator>();
            SetReference(context, persistence, "inventory", inventory); SetReference(context, persistence, "loadout", loadout); SetReference(context, persistence, "features", features); SetReference(context, persistence, "notifications", notifications); SetReference(context, persistence, "input", input);
            // Saves check learned recipes against this catalog, so it must be the workbench's (every recipe, including
            // gem-combine ones). The showcase's catalog only has the original cooking recipes.
            SetReference(context, persistence, "recipeCatalog", Reference(owner.GetComponent<InventoryWorkbench>(), "recipeCatalog") ?? Reference(features, "recipeCatalog"));
            foreach (InventorySafeArea safe in canvas.GetComponentsInChildren<InventorySafeArea>(true))
                if (Reference(safe, "target") == null) SetReference(context, safe, "target", safe.transform as RectTransform);
        }

        private static GameObject FindActor(Scene scene)
        {
            Type animalType = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("MalbersAnimations.Controller.MAnimal", false)).FirstOrDefault(type => type != null);
            if (animalType == null) return null;
            Component[] animals = Resources.FindObjectsOfTypeAll(animalType).OfType<Component>().Where(value => value.gameObject.scene == scene).ToArray();
            return animals.Length == 1 ? animals[0].gameObject : null;
        }

        private static Component FindQuestReceiver(Scene scene)
        {
            var candidates = new List<Component>();
            foreach (string name in new[] { "MalbersAnimations.QuestForge.QuestEventReporter", "MalbersAnimations.QuestForge.QuestManager", "QuestEventReporter", "QuestManager" })
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(name, false); if (type == null || !typeof(Component).IsAssignableFrom(type)) continue;
                candidates.AddRange(Resources.FindObjectsOfTypeAll(type).OfType<Component>().Where(value => value.gameObject.scene == scene));
            }
            Component[] unique = candidates.Distinct().ToArray(); return unique.Length == 1 ? unique[0] : null;
        }

        private static Button EnsureOffHandButton(InventoryV3SetupExecutionContext context, Canvas canvas)
        {
            InventoryPrimaryActionsController actions = canvas.GetComponent<InventoryPrimaryActionsController>();
            Button assigned = Reference(actions, "offHandButton") as Button;
            if (assigned != null) return assigned;

            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            Button existing = buttons.FirstOrDefault(value => value.name == "Off Hand Button");
            if (existing != null) return existing;

            Button equip = buttons.FirstOrDefault(value => value.name == "Equip Button");
            if (equip == null || equip.transform.parent == null) return null;

            GameObject clone = UnityEngine.Object.Instantiate(equip.gameObject, equip.transform.parent);
            context.RegisterCreatedObject(clone);
            clone.name = "Off Hand Button";
            clone.transform.SetSiblingIndex(equip.transform.GetSiblingIndex() + 1);
            TMP_Text tmp = clone.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = "EQUIP OFF HAND";
            Text legacy = clone.GetComponentInChildren<Text>(true);
            if (legacy != null) legacy.text = "EQUIP OFF HAND";
            return clone.GetComponent<Button>();
        }

        private static Canvas ResolveCanvas(GameObject selected)
        {
            if (selected == null) return null;
            Canvas canvas = selected.GetComponent<Canvas>();
            if (canvas != null) return canvas;
            canvas = selected.GetComponentInParent<Canvas>();
            if (canvas != null) return canvas;
            return selected.GetComponentInChildren<Canvas>(true);
        }

        private static bool HasDuplicateEventSystems(Scene scene) => FindScene<EventSystem>(scene).Length > 1;
        private static T[] FindScene<T>(Scene scene) where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(value => value != null && value.gameObject.scene == scene).ToArray();
        private static UnityEngine.Object Reference(UnityEngine.Object target, string property) => target == null ? null : new SerializedObject(target).FindProperty(property)?.objectReferenceValue;
        private static void SetReference(InventoryV3SetupExecutionContext context, UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            if (target == null || value == null) return; var so = new SerializedObject(target); SerializedProperty reference = so.FindProperty(property);
            if (reference == null || reference.objectReferenceValue == value) return; context.RecordObject(target); reference.objectReferenceValue = value; so.ApplyModifiedProperties(); context.MarkDirty(target);
        }

        private static InventoryV3SetupPlan ConflictPlan(string id, string title, string description, string target) =>
            new InventoryV3SetupPlan("Create or repair production Inventory V3 UI", InventoryV3SetupTemplate.FullFeature,
                new[] { new InventoryV3PreviewSetupStep(id, title, description, target, InventoryV3SetupOperationKind.Conflict) });

        private sealed class PresentationSetupStep : IInventoryV3SetupStep
        {
            private readonly bool create; private readonly Canvas target; private readonly Scene scene; private readonly bool pending;
            public PresentationSetupStep(bool create, Canvas target, Scene scene, bool pending) { this.create = create; this.target = target; this.scene = scene; this.pending = pending; }
            public string Id => "PRESENTATION-PRODUCTION-UI";
            public string Title => create ? "Create complete production UI" : "Adopt and repair production UI";
            public string Description => create
                ? "Instantiates the shipped all-workflow UI/core template, keeps one EventSystem, and supplies a camera/light in an otherwise empty scene."
                : "Repairs only deterministic authorities, camera, focus, persistence, accessibility/safe-area and optional-integration references; authored layout and content are preserved.";
            public string Target => target != null ? target.name : scene.name;
            public InventoryV3SetupOperationKind Kind => !pending ? InventoryV3SetupOperationKind.Skip : create ? InventoryV3SetupOperationKind.Create : InventoryV3SetupOperationKind.Repair;
            public bool IsExecutable => pending;
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => Configure(context, create, target, scene);
        }
    }
}
