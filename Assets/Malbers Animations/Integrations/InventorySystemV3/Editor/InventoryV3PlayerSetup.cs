using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using MalbersAnimations.Utilities;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Builds deterministic, previewable player setup plans for the selected Malbers player.</summary>
    public static class InventoryV3PlayerSetupPlanner
    {
        public static InventoryV3SetupPlan Build(GameObject player, InventoryV3SetupTemplate template)
        {
            var steps = new List<IInventoryV3SetupStep>();
            if (player == null)
            {
                steps.Add(Conflict("PLAYER-PLAYER", "Select a player", "Select the Malbers player root in the Hierarchy.", "Hierarchy selection"));
                return new InventoryV3SetupPlan("Add or repair selected player", template, steps);
            }
            if (!player.scene.IsValid())
            {
                steps.Add(Conflict("PLAYER-SCENE", "Use a scene instance", "Prefab assets must be opened in Prefab Mode before setup.", player.name));
                return new InventoryV3SetupPlan("Add or repair selected player", template, steps);
            }

            MAnimal animal = player.GetComponent<MAnimal>();
            if (animal == null)
                steps.Add(Conflict("PLAYER-MALBERS", "Malbers character required",
                    "The selected root has no MAnimal component. Select the actual Malbers player root.", player.name));

            InventoryV3Controller[] controllers = FindScene<InventoryV3Controller>(player.scene);
            if (controllers.Length != 1)
            {
                steps.Add(Conflict("PLAYER-CORE", "Resolve inventory core ownership",
                    controllers.Length == 0
                        ? "No configured InventoryV3Controller exists in this scene. Create or adopt the production UI/core before wiring a player."
                        : $"The scene has {controllers.Length} InventoryV3Controllers. Keep one authoritative player inventory before setup.",
                    player.scene.name));
                return new InventoryV3SetupPlan("Add or repair selected player", template, steps);
            }

            InventoryV3Controller inventory = controllers[0];
            GameObject core = inventory.gameObject;
            InventoryLoadoutController loadout = core.GetComponent<InventoryLoadoutController>();
            InventoryUIStateCoordinator state = core.GetComponent<InventoryUIStateCoordinator>();
            InventoryInputRouter input = core.GetComponent<InventoryInputRouter>();
            InventoryPersistenceCoordinator[] persistenceOwners = FindScene<InventoryPersistenceCoordinator>(player.scene);
            if (persistenceOwners.Length > 1)
            {
                steps.Add(Conflict("PLAYER-PERSISTENCE", "Resolve persistence authority",
                    $"The scene has {persistenceOwners.Length} InventoryPersistenceCoordinators. Exactly one can own the world save.",
                    player.scene.name));
                return new InventoryV3SetupPlan("Add or repair selected player", template, steps);
            }
            if (persistenceOwners.Length == 1 && persistenceOwners[0].gameObject != core)
            {
                steps.Add(Conflict("PLAYER-PERSISTENCE-OWNER", "Adopt or move persistence authority",
                    $"The unique persistence coordinator is on '{persistenceOwners[0].gameObject.name}', not the inventory core '{core.name}'. Move it deliberately before setup.",
                    persistenceOwners[0].gameObject.name));
                return new InventoryV3SetupPlan("Add or repair selected player", template, steps);
            }

            AddEnsureComponentStep<InventoryLoadoutController>(steps, "PLAYER-LOADOUT", core, "Player loadout",
                "Adds hotbar and equipment ownership beside the authoritative inventory.");
            AddEnsureComponentStep<InventoryActionRunner>(steps, "PLAYER-ACTIONS", core, "Item action runner",
                "Executes typed Use, Equip, Unequip, Drop, and Remove actions with the selected player as actor.");
            AddEnsureComponentStep<InventoryWorldDropService>(steps, "PLAYER-DROPS", core, "World drop service",
                "Provides the inventory's drop boundary without changing authored item prefabs.");
            AddEnsureComponentStep<InventoryInputRouter>(steps, "PLAYER-INPUT", core, "Inventory input router",
                "Adds the rebindable Inventory V3 command boundary. Its safe runtime map remains the fallback.");
            AddEnsureComponentStep<InventoryUIStateCoordinator>(steps, "PLAYER-STATE", core, "UI state coordinator",
                "Owns modal state, cursor policy, and reversible gameplay-input locking.");
            AddEnsureComponentStep<InventoryPersistenceCoordinator>(steps, "PLAYER-SAVE", core, "Persistence coordinator",
                "Adds one authoritative atomic world-save owner when the scene has none.");

            steps.Add(BuildCoreReferenceStep(core, inventory));
            steps.Add(BuildGameplayLockStep(core, player));
            steps.Add(BuildPlayerBridgeStep(player, core, inventory));
            steps.Add(BuildEquipmentBridgeStep(player, core));
            steps.Add(BuildStatReceiverStep(player));
            steps.Add(BuildInteractionBridgeStep(player, core));
            steps.Add(BuildEncumbranceStep(player, core, inventory));
            steps.Add(BuildSuperItemBridgeStep(player, core));
            steps.Add(BuildEnchantmentEffectsStep(player, core, inventory));
            steps.Add(BuildPouchBridgeStep(player, core, inventory));
            steps.Add(BuildSuperItemInputStep(player));
            steps.Add(BuildStatusEffectsStep(player, core, inventory));

            return new InventoryV3SetupPlan("Add or repair Inventory V3 on " + player.name, template, steps);
        }

        public static InventoryV3SetupReport Execute(GameObject player, InventoryV3SetupTemplate template)
        {
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(Build(player, template));
            if (report.Succeeded && player != null && player.scene.IsValid()) EditorSceneManager.MarkSceneDirty(player.scene);
            return report;
        }

        private static IInventoryV3SetupStep BuildCoreReferenceStep(GameObject core, InventoryV3Controller inventory)
        {
            bool NeedsReferences()
            {
                InventoryLoadoutController currentLoadout = core.GetComponent<InventoryLoadoutController>();
                InventoryPersistenceCoordinator currentPersistence = core.GetComponent<InventoryPersistenceCoordinator>();
                return currentLoadout == null || currentPersistence == null ||
                       !ReferenceEquals(Reference(currentLoadout, "inventoryController"), inventory) ||
                       !ReferenceEquals(Reference(currentPersistence, "inventory"), inventory) ||
                       !ReferenceEquals(Reference(currentPersistence, "loadout"), currentLoadout);
            }
            bool pending = NeedsReferences();
            return new DynamicSetupStep("PLAYER-CORE-REFS", "Wire core ownership",
                "Connects loadout and persistence to the unique inventory while preserving optional feature references.", core.name,
                NeedsReferences, pending ? InventoryV3SetupOperationKind.Assign : InventoryV3SetupOperationKind.Skip, context =>
                {
                    InventoryLoadoutController loadout = core.GetComponent<InventoryLoadoutController>();
                    InventoryPersistenceCoordinator persistence = core.GetComponent<InventoryPersistenceCoordinator>();
                    if (loadout == null || persistence == null) return InventoryV3SetupStepResult.Failure("Required core components were not created.");
                    SetReference(context, loadout, "inventoryController", inventory);
                    SetReference(context, persistence, "inventory", inventory);
                    SetReference(context, persistence, "loadout", loadout);
                    SetReference(context, persistence, "features", core.GetComponent<InventoryFeatureShowcaseController>());
                    SetReference(context, persistence, "notifications", core.GetComponent<InventoryNotificationPresenter>());
                    SetReference(context, persistence, "input", core.GetComponent<InventoryInputRouter>());
                    return InventoryV3SetupStepResult.Success("Core inventory, loadout, input, and persistence ownership are connected.");
                });
        }

        private static IInventoryV3SetupStep BuildGameplayLockStep(GameObject core, GameObject player)
        {
            bool NeedsLockRegistration()
            {
                InventoryUIStateCoordinator currentState = core.GetComponent<InventoryUIStateCoordinator>();
                List<MonoBehaviour> targets = GameplayLockTargets(player);
                // The plan is built before its preceding Ensure State step runs. A
                // missing coordinator therefore means this assignment will become
                // executable during the same transaction, not that it should Skip.
                return targets.Count > 0 &&
                       (currentState == null || HasEmptyRows(currentState, "disableWhileScreenOpen") ||
                        targets.Any(target => !ArrayContains(currentState, "disableWhileScreenOpen", target)));
            }
            bool pending = NeedsLockRegistration();
            return new DynamicSetupStep("PLAYER-GAMEPLAY-LOCK", "Register gameplay input lock",
                "Turns off the player's input and camera while an inventory screen is open, without replacing existing entries.", core.name,
                NeedsLockRegistration, pending ? InventoryV3SetupOperationKind.Assign : InventoryV3SetupOperationKind.Skip, context =>
                {
                    InventoryUIStateCoordinator state = core.GetComponent<InventoryUIStateCoordinator>();
                    if (state == null) return InventoryV3SetupStepResult.Failure("UI state coordinator is missing.");
                    List<MonoBehaviour> targets = GameplayLockTargets(player);
                    if (targets.Count == 0) return InventoryV3SetupStepResult.Success("No player input was found; MAnimal locking remains available through the player bridge.");
                    RemoveEmptyRows(context, state, "disableWhileScreenOpen");
                    foreach (MonoBehaviour target in targets) AppendReference(context, state, "disableWhileScreenOpen", target);
                    return InventoryV3SetupStepResult.Success("Player input and the camera pause while Inventory V3 owns focus.");
                });
        }

        private static IInventoryV3SetupStep BuildPlayerBridgeStep(GameObject player, GameObject core, InventoryV3Controller inventory)
        {
            return ComponentRepairStep<MalbersInventoryPlayerBridge>("PLAYER-PLAYER-BRIDGE", "Malbers player bridge", player,
                "Links character lock, inventory, loadout, and UI-state ownership.", (context, bridge) =>
                {
                    SetReference(context, bridge, "inventory", inventory);
                    SetReference(context, bridge, "loadout", core.GetComponent<InventoryLoadoutController>());
                    SetReference(context, bridge, "uiState", core.GetComponent<InventoryUIStateCoordinator>());
                    SetReference(context, bridge, "animal", player.GetComponent<MAnimal>());
                    return InventoryV3SetupStepResult.Success("Player ownership and reversible MAnimal locking are connected.");
                }, bridge => Reference(bridge, "inventory") != inventory || Reference(bridge, "loadout") != core.GetComponent<InventoryLoadoutController>() ||
                             Reference(bridge, "uiState") != core.GetComponent<InventoryUIStateCoordinator>() || Reference(bridge, "animal") != player.GetComponent<MAnimal>());
        }

        private static IInventoryV3SetupStep BuildEquipmentBridgeStep(GameObject player, GameObject core)
        {
            return ComponentRepairStep<MalbersEquipmentBridge>("PLAYER-EQUIPMENT-BRIDGE", "Malbers equipment bridge", player,
                "Connects data-driven equipment slots to Weapon Manager and character presentation anchors.", (context, bridge) =>
                {
                    InventoryLoadoutController loadout = core.GetComponent<InventoryLoadoutController>();
                    SetReference(context, bridge, "loadout", loadout);
                    SetReference(context, bridge, "equipmentProfile", Reference(loadout, "equipmentProfile"));
                    // Super Item presents weapons when the character has it; the Weapon Manager is the legacy path.
                    SetReference(context, bridge, "weaponManager", LegacyWeaponManager(player));
                    SetReference(context, bridge, "characterRoot", player.transform);
                    if (Reference(bridge, "fallbackAnchor") == null) SetReference(context, bridge, "fallbackAnchor", player.transform);
                    return InventoryV3SetupStepResult.Success("Equipment presentation is connected to the selected character.");
                }, bridge => Reference(bridge, "loadout") != core.GetComponent<InventoryLoadoutController>() ||
                             Reference(bridge, "weaponManager") != LegacyWeaponManager(player) || Reference(bridge, "characterRoot") != player.transform);
        }

        private static IInventoryV3SetupStep BuildStatReceiverStep(GameObject player)
        {
            return ComponentRepairStep<MalbersInventoryStatReceiver>("PLAYER-STAT-RECEIVER", "Malbers stat receiver", player,
                "Routes typed stat and combat-modifier item actions into Malbers Stats and damage components.", (context, receiver) =>
                {
                    SetReference(context, receiver, "stats", player.GetComponent<Stats>());
                    return InventoryV3SetupStepResult.Success("Malbers Stats receiver is connected.");
                }, receiver => Reference(receiver, "stats") != player.GetComponent<Stats>());
        }

        private static IInventoryV3SetupStep BuildStatusEffectsStep(GameObject player, GameObject core, InventoryV3Controller inventory)
        {
            bool Needs(InventoryStatusReceiver receiver)
            {
                var so = new SerializedObject(receiver);
                var coordinator = core.GetComponent<InventoryPersistenceCoordinator>();
                return !so.FindProperty("isPlayer").boolValue || so.FindProperty("catalog").objectReferenceValue == null ||
                       so.FindProperty("loadout").objectReferenceValue != core.GetComponent<InventoryLoadoutController>() ||
                       so.FindProperty("inventory").objectReferenceValue != inventory ||
                       player.GetComponent<MAnimal>() != null && player.GetComponent<MalbersStatusTarget>() == null ||
                       coordinator != null && Reference(coordinator, "statusReceiver") != receiver;
            }
            return ComponentRepairStep<InventoryStatusReceiver>("PLAYER-STATUS-EFFECTS", "Status effects", player,
                "Lets the player receive status effects (from items, enemies, and traps), follows the equipment for granted effects and resistances, and saves active effects.",
                (context, receiver) =>
                {
                    InventoryV3StatusEffectLibrary.EnsureLibrary();
                    receiver.Configure(true, InventoryV3StatusEffectLibrary.Catalog, core.GetComponent<InventoryLoadoutController>(), inventory);
                    EditorUtility.SetDirty(receiver);
                    if (player.GetComponent<MAnimal>() != null && player.GetComponent<MalbersStatusTarget>() == null)
                        Undo.AddComponent<MalbersStatusTarget>(player);
                    var coordinator = core.GetComponent<InventoryPersistenceCoordinator>();
                    if (coordinator != null) SetReference(context, coordinator, "statusReceiver", receiver);
                    return InventoryV3SetupStepResult.Success("The player can receive, show, and save status effects.");
                }, Needs);
        }

        private static IInventoryV3SetupStep BuildSuperItemInputStep(GameObject player)
        {
            bool Missing() => player.GetComponent<SuperItemManager>() != null && InventoryV3SuperItemInputRepair.MissingInputs(player).Count > 0;
            return new DynamicSetupStep("PLAYER-SUPERITEM-INPUTS", "Connect Super Item actions to input",
                "Adds the input buttons the Super Item actions use (for example Light Attack and Heavy Attack on Action1) from the Human Player (Super Item) template, so weapons can attack.",
                player.name, Missing, Missing() ? InventoryV3SetupOperationKind.Assign : InventoryV3SetupOperationKind.Skip, context =>
                {
                    string report = InventoryV3SuperItemInputRepair.Repair(player);
                    return InventoryV3SuperItemInputRepair.MissingInputs(player).Count == 0
                        ? InventoryV3SetupStepResult.Success(report)
                        : InventoryV3SetupStepResult.Failure(report);
                });
        }

        /// <summary>The scene's Super Item catalog (on any bridge), else the first one in the project.</summary>
        private static MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog SuperItemCatalog(GameObject player)
        {
            foreach (var bridge in FindScene<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>(player.scene))
                if (Reference(bridge, "catalog") is MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog inScene) return inScene;
            foreach (string guid in AssetDatabase.FindAssets("t:MalbersSuperItemCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (catalog != null) return catalog;
            }
            return null;
        }

        private static IInventoryV3SetupStep BuildSuperItemBridgeStep(GameObject player, GameObject core)
        {
            if (player.GetComponent<SuperItemManager>() == null)
                return new DynamicSetupStep("PLAYER-SUPERITEM-BRIDGE", "Super Item bridge", "Only for characters with a Super Item Manager.",
                    player.name, () => false, InventoryV3SetupOperationKind.Skip, _ => InventoryV3SetupStepResult.Success("No Super Item Manager."));
            return ComponentRepairStep<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>("PLAYER-SUPERITEM-BRIDGE", "Super Item bridge", player,
                "Presents equipped weapons as Super Items (sword, axe, bow) on the character's Super Item Manager.", (context, bridge) =>
                {
                    InventoryLoadoutController loadout = core.GetComponent<InventoryLoadoutController>();
                    SetReference(context, bridge, "loadout", loadout);
                    SetReference(context, bridge, "equipmentProfile", Reference(loadout, "equipmentProfile"));
                    if (Reference(bridge, "catalog") == null) SetReference(context, bridge, "catalog", SuperItemCatalog(player));
                    SetReference(context, bridge, "superItemManager", player.GetComponent<SuperItemManager>());
                    return InventoryV3SetupStepResult.Success("Equipped weapons appear as Super Items.");
                }, bridge => Reference(bridge, "loadout") != core.GetComponent<InventoryLoadoutController>() ||
                             Reference(bridge, "catalog") == null && SuperItemCatalog(player) != null ||
                             Reference(bridge, "superItemManager") != player.GetComponent<SuperItemManager>());
        }

        private static IInventoryV3SetupStep BuildPouchBridgeStep(GameObject player, GameObject core, InventoryV3Controller inventory)
        {
            if (player.GetComponent<PouchManager>() == null)
                return new DynamicSetupStep("PLAYER-POUCH-BRIDGE", "Ammo from the bag", "Only for characters with a Pouch Manager.",
                    player.name, () => false, InventoryV3SetupOperationKind.Skip, _ => InventoryV3SetupStepResult.Success("No Pouch Manager."));
            return ComponentRepairStep<MalbersAnimations.InventorySystem.V3.Malbers.MalbersPouchBridge>("PLAYER-POUCH-BRIDGE", "Ammo from the bag", player,
                "Bows and guns fire the arrows and bullets in the bag, and every shot comes out of it.", (context, bridge) =>
                {
                    var superItems = player.GetComponent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>();
                    SetReference(context, bridge, "inventory", inventory);
                    SetReference(context, bridge, "pouch", player.GetComponent<PouchManager>());
                    SetReference(context, bridge, "loadout", core.GetComponent<InventoryLoadoutController>());
                    SetReference(context, bridge, "superItems", superItems);
                    SetReference(context, bridge, "catalog", superItems != null ? Reference(superItems, "catalog") : SuperItemCatalog(player));
                    return InventoryV3SetupStepResult.Success("Ammo in the bag feeds the character's Pouch.");
                }, bridge => Reference(bridge, "inventory") != inventory || Reference(bridge, "pouch") != player.GetComponent<PouchManager>() ||
                             Reference(bridge, "loadout") != core.GetComponent<InventoryLoadoutController>() ||
                             Reference(bridge, "superItems") != player.GetComponent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>() ||
                             Reference(bridge, "catalog") == null && SuperItemCatalog(player) != null);
        }

        /// <summary>The Weapon Manager to drive, or null when the character uses Super Item (which replaces it).</summary>
        private static MWeaponManager LegacyWeaponManager(GameObject player) =>
            player.GetComponent<SuperItemManager>() != null ? null : player.GetComponent<MWeaponManager>();

        private static IInventoryV3SetupStep BuildEnchantmentEffectsStep(GameObject player, GameObject core, InventoryV3Controller inventory)
        {
            InventoryModificationCatalog Catalog() =>
                UnityEngine.Object.FindAnyObjectByType<InventoryInstanceStats>(FindObjectsInactive.Include) is InventoryInstanceStats stats
                    ? Reference(stats, "rulesProvider") as InventoryModificationCatalog : null;
            return ComponentRepairStep<MalbersEnchantmentEffects>("PLAYER-ENCHANT-EFFECTS", "Malbers enchantment effects", player,
                "Shows enchantment effects on the equipped weapon (for example frost particles) and applies on-hit effects such as a slow.", (context, effects) =>
                {
                    SetReference(context, effects, "inventory", inventory);
                    SetReference(context, effects, "loadout", core.GetComponent<InventoryLoadoutController>());
                    SetReference(context, effects, "catalog", Catalog());
                    SetReference(context, effects, "equipment", player.GetComponent<MalbersEquipmentBridge>());
                    SetReference(context, effects, "superItems", player.GetComponent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>());
                    return InventoryV3SetupStepResult.Success("Enchantment effects follow the equipped weapon.");
                }, effects => Reference(effects, "inventory") != inventory || Reference(effects, "loadout") != core.GetComponent<InventoryLoadoutController>() ||
                              Reference(effects, "equipment") != player.GetComponent<MalbersEquipmentBridge>() ||
                              Reference(effects, "catalog") == null && Catalog() != null);
        }

        private static IInventoryV3SetupStep BuildEncumbranceStep(GameObject player, GameObject core, InventoryV3Controller inventory)
        {
            return ComponentRepairStep<MalbersEncumbranceBridge>("PLAYER-ENCUMBRANCE", "Malbers encumbrance", player,
                "Caps the character's speed at walking and blocks sprinting while the bag is over the carry limit.", (context, bridge) =>
                {
                    SetReference(context, bridge, "inventory", inventory);
                    SetReference(context, bridge, "animal", player.GetComponent<MAnimal>());
                    SetReference(context, bridge, "notifications", core.GetComponent<InventoryNotificationManager>());
                    return InventoryV3SetupStepResult.Success("Carry weight now slows the character when over the limit.");
                }, bridge => Reference(bridge, "inventory") != inventory || Reference(bridge, "animal") != player.GetComponent<MAnimal>() ||
                             Reference(bridge, "notifications") != core.GetComponent<InventoryNotificationManager>());
        }

        private static IInventoryV3SetupStep BuildInteractionBridgeStep(GameObject player, GameObject core)
        {
            return ComponentRepairStep<MalbersInteractionInputBridge>("PLAYER-INTERACTION-BRIDGE", "Malbers interaction input", player,
                "Routes the player's configured Interact input to the single prompt-focused V3 target.", (context, bridge) =>
                {
                    SetReference(context, bridge, "inputSource", ResolveInputSource(player));
                    SetReference(context, bridge, "interactor", player.GetComponentInChildren<MInteractor>(true));
                    SetReference(context, bridge, "presenter", core.GetComponent<InventoryInteractionPresenter>());
                    SetReference(context, bridge, "uiState", core.GetComponent<InventoryUIStateCoordinator>());
                    // The prompt finds the nearest dropped item from the player; without one it measures from the camera,
                    // metres behind the character, so loot at their feet never shows a prompt.
                    InventoryInteractionPresenter presenter = core.GetComponent<InventoryInteractionPresenter>();
                    if (presenter != null) SetReference(context, presenter, "player", player.transform);
                    return InventoryV3SetupStepResult.Success("Focused world interaction is connected where its optional components exist.");
                }, bridge => Reference(bridge, "inputSource") != ResolveInputSource(player) ||
                             Reference(bridge, "interactor") != player.GetComponentInChildren<MInteractor>(true) ||
                             Reference(bridge, "presenter") != core.GetComponent<InventoryInteractionPresenter>() ||
                             Reference(bridge, "uiState") != core.GetComponent<InventoryUIStateCoordinator>() ||
                             core.GetComponent<InventoryInteractionPresenter>() is InventoryInteractionPresenter prompt &&
                             Reference(prompt, "player") != player.transform);
        }

        private static IInventoryV3SetupStep ComponentRepairStep<T>(string id, string title, GameObject owner,
            string description, Func<InventoryV3SetupExecutionContext, T, InventoryV3SetupStepResult> repair,
            Func<T, bool> needsRepair) where T : Component
        {
            T existing = owner.GetComponent<T>();
            InventoryV3SetupOperationKind kind = existing == null ? InventoryV3SetupOperationKind.Create :
                needsRepair(existing) ? InventoryV3SetupOperationKind.Repair : InventoryV3SetupOperationKind.Skip;
            return new DynamicSetupStep(id, title, description, owner.name,
                () => owner.GetComponent<T>() == null || needsRepair(owner.GetComponent<T>()),
                kind,
                context =>
                {
                    T component = owner.GetComponent<T>();
                    if (component == null)
                    {
                        component = Undo.AddComponent<T>(owner);
                    }
                    return repair(context, component);
                });
        }

        private static void AddEnsureComponentStep<T>(ICollection<IInventoryV3SetupStep> steps, string id,
            GameObject owner, string title, string description) where T : Component
        {
            bool missing = owner.GetComponent<T>() == null;
            steps.Add(new DynamicSetupStep(id, title, description, owner.name,
                () => owner.GetComponent<T>() == null,
                missing ? InventoryV3SetupOperationKind.Create : InventoryV3SetupOperationKind.Skip, context =>
                {
                    T component = owner.GetComponent<T>();
                    if (component == null)
                    {
                        component = Undo.AddComponent<T>(owner);
                    }
                    return InventoryV3SetupStepResult.Success($"{ObjectNames.NicifyVariableName(typeof(T).Name)} is present.");
                }));
        }

        private static IInventoryV3SetupStep Conflict(string id, string title, string description, string target) =>
            new DynamicSetupStep(id, title, description, target, () => false, InventoryV3SetupOperationKind.Conflict,
                _ => InventoryV3SetupStepResult.Failure(description));

        private static T[] FindScene<T>(Scene scene) where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(component => component != null && component.gameObject.scene == scene).ToArray();

        private static UnityEngine.Object Reference(UnityEngine.Object target, string property)
        {
            if (target == null) return null;
            return new SerializedObject(target).FindProperty(property)?.objectReferenceValue;
        }

        private static void SetReference(InventoryV3SetupExecutionContext context, UnityEngine.Object target,
            string property, UnityEngine.Object value)
        {
            if (target == null) return;
            var serialized = new SerializedObject(target);
            SerializedProperty reference = serialized.FindProperty(property);
            if (reference == null || reference.objectReferenceValue == value) return;
            context.RecordObject(target);
            reference.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            context.MarkDirty(target);
        }

        /// <summary>The player's input: MalbersInput (classic) or any Malbers input source such as MInputLink (Input System),
        /// which is what Animal Controller's test scenes use.</summary>
        public static MonoBehaviour ResolveInputSource(GameObject player)
        {
            if (player == null) return null;
            global::MalbersAnimations.MalbersInput classic = player.GetComponent<global::MalbersAnimations.MalbersInput>();
            if (classic != null) return classic;
            return player.GetComponents<MonoBehaviour>().FirstOrDefault(value => value is global::MalbersAnimations.IInputSource)
                   ?? player.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(value => value is global::MalbersAnimations.IInputSource);
        }

        // What pauses while a screen is open: the player's input, and the scene's Cinemachine brains so the mouse
        // stops turning the camera (the demo scene does the same).
        private static List<MonoBehaviour> GameplayLockTargets(GameObject player)
        {
            var targets = new List<MonoBehaviour>();
            MonoBehaviour input = ResolveInputSource(player);
            if (input != null) targets.Add(input);
            if (player != null && player.scene.IsValid())
                foreach (GameObject root in player.scene.GetRootGameObjects())
                    foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                        if (behaviour != null && behaviour.GetType().Name == "CinemachineBrain") targets.Add(behaviour);
            return targets;
        }

        private static bool HasEmptyRows(UnityEngine.Object target, string property)
        {
            SerializedProperty array = new SerializedObject(target).FindProperty(property);
            for (int i = 0; array != null && i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) return true;
            return false;
        }

        private static void RemoveEmptyRows(InventoryV3SetupExecutionContext context, UnityEngine.Object target, string property)
        {
            if (!HasEmptyRows(target, property)) return;
            var serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(property);
            context.RecordObject(target);
            for (int i = array.arraySize - 1; i >= 0; i--)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) array.DeleteArrayElementAtIndex(i);
            serialized.ApplyModifiedProperties();
            context.MarkDirty(target);
        }

        private static bool ArrayContains(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            SerializedProperty array = new SerializedObject(target).FindProperty(property);
            for (int i = 0; array != null && i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == value) return true;
            return false;
        }

        private static void AppendReference(InventoryV3SetupExecutionContext context, UnityEngine.Object target,
            string property, UnityEngine.Object value)
        {
            if (value == null || ArrayContains(target, property, value)) return;
            var serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(property);
            if (array == null) return;
            context.RecordObject(target);
            int index = array.arraySize;
            array.InsertArrayElementAtIndex(index);
            array.GetArrayElementAtIndex(index).objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            context.MarkDirty(target);
        }

        private sealed class DynamicSetupStep : IInventoryV3SetupStep
        {
            private readonly Func<bool> needsExecution;
            private readonly Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute;
            public DynamicSetupStep(string id, string title, string description, string target, Func<bool> needsExecution,
                InventoryV3SetupOperationKind kind, Func<InventoryV3SetupExecutionContext, InventoryV3SetupStepResult> execute)
            { Id = id; Title = title; Description = description; Target = target; this.needsExecution = needsExecution; Kind = kind; this.execute = execute; }
            public string Id { get; }
            public string Title { get; }
            public string Description { get; }
            public string Target { get; }
            public InventoryV3SetupOperationKind Kind { get; }
            public bool IsExecutable => Kind != InventoryV3SetupOperationKind.Conflict && needsExecution();
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => execute(context);
        }
    }
}
