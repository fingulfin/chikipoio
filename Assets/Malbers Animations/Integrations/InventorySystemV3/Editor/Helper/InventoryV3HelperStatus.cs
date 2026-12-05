using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Helper settings shared by everyone on the project (saved in ProjectSettings, so it goes into version control).</summary>
    [FilePath("ProjectSettings/InventoryV3Helper.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class InventoryV3HelperSettings : ScriptableSingleton<InventoryV3HelperSettings>
    {
        [SerializeField] private string contentFolder = string.Empty;
        [SerializeField] private bool welcomed;

        /// <summary>Where Create puts new content (kind subfolders are made inside it). Empty until the first Create asks.</summary>
        public string ContentFolder
        {
            get => contentFolder ?? string.Empty;
            set { contentFolder = value ?? string.Empty; Save(true); }
        }

        /// <summary>True once the Helper has opened by itself for this project.</summary>
        public bool Welcomed
        {
            get => welcomed;
            set { welcomed = value; Save(true); }
        }
    }

    /// <summary>The areas the Helper checks. Health, Home and the side-menu badges all group problems by these.</summary>
    public enum InventoryV3HelperArea { Content, ScenePlayer, Screens, Controls, Saves }

    /// <summary>What the Helper knows about the open scene and project: one snapshot per refresh, shared by every page.</summary>
    public sealed class InventoryV3SceneReport
    {
        public string SceneName;
        public bool SceneHasFile;
        public bool SceneDirty;
        public bool Playing;
        public bool PrefabStage;
        public GameObject Player;
        public int PlayerCandidates;
        public InventoryV3Controller Core;
        public int CoreCount;
        public bool UiReady;
        public bool UiIsV2;
        public bool PlayerReady;
        public string PlayerNote = string.Empty;
        public bool ControlsReady;
        public int ControlsWarnings;
        public bool SavesReady;
        public bool AutoSave;
        public InventoryV3ProjectAuditSnapshot Audit;
        public InventoryV3ProjectSnapshot Project;

        /// <summary>No inventory and no character yet: the scene is a blank canvas.</summary>
        public bool IsFresh => Core == null && Player == null && CoreCount == 0;
        public bool HasInventory => Core != null;
        public bool EverythingReady => HasInventory && UiReady && PlayerReady && ControlsReady && SavesReady && Blocking(InventoryV3HelperArea.Content) == 0;

        public IEnumerable<InventoryV3ValidationIssue> Issues(InventoryV3HelperArea area) =>
            (Audit?.Result.Issues ?? Array.Empty<InventoryV3ValidationIssue>()).Where(issue => InventoryV3HelperStatus.AreaOf(issue) == area);

        /// <summary>Errors and warnings in an area (the things a Fix button is about).</summary>
        public int Blocking(InventoryV3HelperArea area) => Issues(area).Count(issue => issue.Severity >= InventoryV3IssueSeverity.Warning);
        public int Errors(InventoryV3HelperArea area) => Issues(area).Count(issue => issue.Severity == InventoryV3IssueSeverity.Error);
    }

    public static class InventoryV3HelperStatus
    {
        /// <summary>Reads the open scene and the cached project audit. Never changes anything.</summary>
        public static InventoryV3SceneReport Evaluate()
        {
            var report = new InventoryV3SceneReport { Playing = EditorApplication.isPlayingOrWillChangePlaymode };
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            report.PrefabStage = stage != null;
            Scene scene = SceneManager.GetActiveScene();
            report.SceneName = scene.IsValid() && !string.IsNullOrEmpty(scene.name) ? scene.name : "Untitled scene";
            report.SceneHasFile = scene.IsValid() && !string.IsNullOrEmpty(scene.path);
            report.SceneDirty = scene.IsValid() && scene.isDirty;
            // In Play Mode the hierarchy changes constantly and a runtime audit isn't meaningful: keep the last edit-mode one.
            report.Audit = report.Playing && InventoryV3ProjectAuditService.Latest != null
                ? InventoryV3ProjectAuditService.Latest
                : InventoryV3ProjectAuditService.Scan();
            report.Project = report.Audit.Project;
            if (!scene.IsValid() || !scene.isLoaded) return report;

            InventoryV3Controller[] cores = FindInScene<InventoryV3Controller>(scene);
            report.CoreCount = cores.Length;
            report.Core = cores.Length == 1 ? cores[0] : null;
            report.Player = InventoryV3OneClickSetup.FindPlayer(scene, out report.PlayerCandidates);

            if (report.Core != null)
            {
                Canvas canvas = report.Core.GetComponentInParent<Canvas>(true);
                report.UiIsV2 = InventoryV3ProductionUISetupPlanner.IsProductionV2(canvas);
                if (!report.Playing)
                {
                    InventoryV3SetupPlan ui = InventoryV3ProductionUISetupPlanner.Build(report.Core.gameObject);
                    report.UiReady = !ui.HasConflicts && !ui.HasExecutableChanges;
                }
                else report.UiReady = true;
            }

            if (report.Player != null && report.Core != null)
            {
                if (!report.Playing)
                {
                    InventoryV3SetupPlan plan = InventoryV3PlayerSetupPlanner.Build(report.Player, InventoryV3SetupTemplate.FullFeature);
                    report.PlayerReady = !plan.HasConflicts && !plan.HasExecutableChanges;
                    int pending = plan.Steps.Count(step => step.IsExecutable);
                    report.PlayerNote = plan.HasConflicts ? plan.Steps.First(step => step.Kind == InventoryV3SetupOperationKind.Conflict).Title
                        : pending > 0 ? $"{pending} part{(pending == 1 ? string.Empty : "s")} to wire" : "Wired up";
                }
                else { report.PlayerReady = true; report.PlayerNote = "Wired up"; }
            }
            else if (report.Player == null)
                report.PlayerNote = report.PlayerCandidates > 1 ? "Several characters: select one" : "No character yet";
            else report.PlayerNote = "Waiting for the inventory";

            if (report.Core != null)
            {
                InventoryV3ControllerReadinessReport readiness = InventoryV3ControllerReadinessService.Evaluate(report.Core.GetComponentInParent<Canvas>(true));
                report.ControlsReady = readiness.ErrorCount == 0;
                report.ControlsWarnings = readiness.WarningCount;
            }

            InventoryPersistenceCoordinator[] saves = FindInScene<InventoryPersistenceCoordinator>(scene);
            report.SavesReady = saves.Length == 1;
            if (saves.Length == 1)
            {
                SerializedProperty auto = new SerializedObject(saves[0]).FindProperty("autoSave");
                report.AutoSave = auto == null || auto.boolValue;
            }
            return report;
        }

        /// <summary>Which area a validation finding belongs to.</summary>
        public static InventoryV3HelperArea AreaOf(InventoryV3ValidationIssue issue)
        {
            string id = issue?.Id ?? string.Empty;
            if (id == InventoryV3CoreValidationService.PersistenceConflict || id == InventoryV3ValidationService.MissingPersistenceCoordinator ||
                id == InventoryV3ValidationService.InvalidSaveFile || issue?.Context is InventoryPersistenceCoordinator)
                return InventoryV3HelperArea.Saves;
            if (id.StartsWith("INV3-ITEM", StringComparison.Ordinal) || id.StartsWith("INV3-CONTENT", StringComparison.Ordinal) ||
                id.StartsWith("INV3-PROJECT", StringComparison.Ordinal))
                return InventoryV3HelperArea.Content;
            if (id == InventoryV3PresentationValidationService.MissingEventSystem || id == InventoryV3PresentationValidationService.DuplicateEventSystem ||
                id == InventoryV3PresentationValidationService.InvalidNavigation || id.StartsWith("INV3-CONTROLLER-READY", StringComparison.Ordinal) ||
                id == InventoryV3CoreValidationService.InvalidInput)
                return InventoryV3HelperArea.Controls;
            if (id.StartsWith("INV3-PRESENTATION", StringComparison.Ordinal)) return InventoryV3HelperArea.Screens;
            return InventoryV3HelperArea.ScenePlayer;
        }

        public static string AreaTitle(InventoryV3HelperArea area)
        {
            switch (area)
            {
                case InventoryV3HelperArea.Content: return "Content";
                case InventoryV3HelperArea.ScenePlayer: return "Scene & player";
                case InventoryV3HelperArea.Screens: return "Screens & themes";
                case InventoryV3HelperArea.Controls: return "Controls";
                default: return "Saves";
            }
        }

        public static T[] FindInScene<T>(Scene scene) where T : Component =>
            Resources.FindObjectsOfTypeAll<T>().Where(value => value != null && value.gameObject.scene == scene &&
                                                             (value.hideFlags & HideFlags.HideInHierarchy) == 0).ToArray();
    }

    /// <summary>One line of a One-Click Setup result.</summary>
    public sealed class InventoryV3OneClickLine
    {
        public InventoryV3OneClickLine(InventoryV3HelperState state, string label, string detail)
        {
            State = state;
            Label = label;
            Detail = detail ?? string.Empty;
        }

        public InventoryV3HelperState State { get; }
        public string Label { get; }
        public string Detail { get; }
    }

    public sealed class InventoryV3OneClickResult
    {
        public readonly List<InventoryV3OneClickLine> Lines = new List<InventoryV3OneClickLine>();
        public readonly List<string> Log = new List<string>();
        public bool Succeeded = true;
        public GameObject Player;
        public string SceneName;

        internal void Add(InventoryV3HelperState state, string label, string detail)
        {
            Lines.Add(new InventoryV3OneClickLine(state, label, detail));
            if (state == InventoryV3HelperState.Error) Succeeded = false;
        }

        internal void AddReport(InventoryV3SetupReport report)
        {
            if (report == null) return;
            foreach (InventoryV3SetupReportEntry entry in report.Entries)
                if (entry.Status != InventoryV3SetupStepStatus.Skipped)
                    Log.Add($"{entry.Title}: {entry.Message}");
        }
    }

    /// <summary>
    /// One-Click Setup: puts Inventory V3 into the open scene in one step (inventory screens, the player, controls and saves),
    /// optionally with a few things to try. In an empty scene it first runs Animal Controller's own
    /// Create Test Scene (Steve), which is how a fresh scene normally starts.
    /// </summary>
    public static class InventoryV3OneClickSetup
    {
        public const string TestSceneMenu = "Tools/Malbers Animations/Create Test Scene (Steve)";
        private const string TestSceneType = "MalbersAnimations.MalbersACMenu";
        private const string TestSceneMethod = "CreateSampleSceneSteve";

        /// <summary>True when Animal Controller's test-scene tool is in the project.</summary>
        public static bool TestSceneAvailable => FindTestSceneMethod() != null;

        /// <summary>
        /// The character to wire: the only Malbers animal in the scene, or, when there are several, the one already wired,
        /// the one with player input, or the one tagged Player.
        /// </summary>
        public static GameObject FindPlayer(Scene scene, out int candidates)
        {
            MAnimal[] animals = InventoryV3HelperStatus.FindInScene<MAnimal>(scene);
            candidates = animals.Length;
            if (animals.Length == 0) return null;
            if (animals.Length == 1) return animals[0].gameObject;
            MAnimal pick = animals.FirstOrDefault(value => value.GetComponent<MalbersInventoryPlayerBridge>() != null)
                           ?? animals.FirstOrDefault(value => value.CompareTag("Player"));
            if (pick == null)
            {
                MAnimal[] driven = animals.Where(value => InventoryV3PlayerSetupPlanner.ResolveInputSource(value.gameObject) != null).ToArray();
                if (driven.Length == 1) pick = driven[0];
            }
            return pick != null ? pick.gameObject : null;
        }

        /// <summary>Runs Animal Controller's Create Test Scene (Steve) in the open scene, then One-Click Setup.</summary>
        public static InventoryV3OneClickResult SetUpTestScene(bool starterContent)
        {
            var result = new InventoryV3OneClickResult();
            MethodInfo method = FindTestSceneMethod();
            bool created = false;
            try
            {
                if (method != null) { method.Invoke(null, null); created = true; }
                else created = EditorApplication.ExecuteMenuItem(TestSceneMenu);
            }
            catch (Exception exception)
            {
                result.Log.Add("Create Test Scene (Steve) failed: " + (exception.InnerException ?? exception).Message);
            }

            Scene scene = SceneManager.GetActiveScene();
            GameObject player = created ? FindPlayer(scene, out _) : null;
            if (player == null)
            {
                result.Add(InventoryV3HelperState.Error, "Test scene", created
                    ? "Animal Controller made the scene, but no character was found in it."
                    : "Animal Controller's Create Test Scene (Steve) isn't in this project. Add your own character and use Add Inventory V3.");
                return result;
            }

            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            result.Log.Add("Ran Tools > Malbers Animations > Create Test Scene (Steve).");
            bool ready = UseInventorySteve(ref player);
            result.Add(InventoryV3HelperState.Pass, "Test scene", ready
                ? $"Ground and camera from Animal Controller, with {player.name}: Steve set up for Super Item weapons, bows and ammo."
                : $"Ground, camera and {player.name} from Animal Controller.");
            if (ready) result.Log.Add($"Swapped Animal Controller's Steve for {player.name}.");
            Run(player, starterContent, result, testScene: true);
            if (HideMalbersMainUI(scene)) result.Log.Add("Turned off Animal Controller's Main UI: Inventory V3 shows its own health, coins and prompts.");
            return result;
        }

        /// <summary>Animal Controller's HUD prefab, which its test scene adds.</summary>
        public const string MalbersMainUIPath = "Assets/Malbers Animations/Common/Prefabs/UI/Main UI.prefab";

        /// <summary>
        /// Switches off the test scene's Animal Controller HUD (health bar, coins, interact prompt), which would draw over
        /// Inventory V3's own. Only the test-scene setup does this; a customer's own scene is left as it is.
        /// </summary>
        private static bool HideMalbersMainUI(Scene scene)
        {
            bool hidden = false;
            if (!scene.IsValid()) return false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeSelf || !PrefabUtility.IsOutermostPrefabInstanceRoot(root)) continue;
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(root);
                if (source == null || AssetDatabase.GetAssetPath(source) != MalbersMainUIPath) continue;
                Undo.RecordObject(root, "Turn off Animal Controller's Main UI");
                root.SetActive(false);
                hidden = true;
            }
            if (hidden) EditorSceneManager.MarkSceneDirty(scene);
            return hidden;
        }

        /// <summary>Inventory V3's own Steve: Animal Controller's Steve with Super Item, a Pouch and the template's grip, IK and aim.</summary>
        public static readonly string InventoryStevePath = InventoryV3PackagePaths.Combine("Prefabs/Player/Steve Player (Inventory V3).prefab");

        /// <summary>
        /// Replaces the Weapon Manager-era Steve that Animal Controller's test scene adds with Inventory V3's Steve, keeping
        /// the scene's links to it (camera, input). Animal Controller's own prefab is never changed. False when it can't.
        /// </summary>
        private static bool UseInventorySteve(ref GameObject player)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryStevePath);
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(player);
            if (asset == null || root == null || root != player) return false;
            if (PrefabUtility.GetCorrespondingObjectFromSource(root) == asset) return true;

            Vector3 position = root.transform.position;
            Quaternion rotation = root.transform.rotation;
            var settings = new PrefabReplacingSettings
            {
                objectMatchMode = ObjectMatchMode.ByHierarchy,
                // Keeps the links the test scene made, such as Steve's input to the scene's Player Input.
                prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides,
                changeRootNameToAssetName = true
            };
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(root, asset, settings, InteractionMode.AutomatedAction);
            root.transform.SetPositionAndRotation(position, rotation);
            player = root;
            return true;
        }

        /// <summary>Adds or repairs Inventory V3 in the open scene for <paramref name="player"/> (found automatically when null).</summary>
        public static InventoryV3OneClickResult Run(GameObject player, bool starterContent) => Run(player, starterContent, new InventoryV3OneClickResult());

        private static InventoryV3OneClickResult Run(GameObject player, bool starterContent, InventoryV3OneClickResult result, bool testScene = false)
        {
            Scene scene = SceneManager.GetActiveScene();
            result.SceneName = scene.name;
            if (player == null) player = FindPlayer(scene, out _);
            result.Player = player;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Inventory V3 One-Click Setup");

            // 1. Inventory screens (and the inventory itself, which lives on their canvas).
            InventoryV3Controller[] cores = InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(scene);
            if (cores.Length > 1)
            {
                result.Add(InventoryV3HelperState.Error, "Inventory screens", $"This scene has {cores.Length} inventories. Keep one, then run One-Click Setup again.");
                return Finish(result, group);
            }
            InventoryV3SetupPlan uiPlan = InventoryV3ProductionUISetupPlanner.Build(cores.Length == 1 ? cores[0].gameObject : null);
            if (uiPlan.HasConflicts)
                result.Add(InventoryV3HelperState.Error, "Inventory screens", ConflictText(uiPlan));
            else if (uiPlan.HasExecutableChanges)
            {
                InventoryV3SetupReport report = InventoryV3ProductionUISetupPlanner.Execute(cores.Length == 1 ? cores[0].gameObject : null);
                result.AddReport(report);
                result.Add(report.Succeeded ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error, "Inventory screens",
                    report.Succeeded ? (cores.Length == 0 ? "Added the inventory screens and the inventory." : "Repaired the inventory screens.") : FailureText(report));
            }
            else result.Add(InventoryV3HelperState.Pass, "Inventory screens", "Already set up.");

            // 2. The player.
            if (player == null)
                result.Add(InventoryV3HelperState.Warn, "Player", "No character found. Add an Animal Controller character (or select yours) and run One-Click Setup again.");
            else
            {
                InventoryV3SetupPlan playerPlan = InventoryV3PlayerSetupPlanner.Build(player, InventoryV3SetupTemplate.FullFeature);
                if (playerPlan.HasConflicts)
                    result.Add(InventoryV3HelperState.Error, "Player", ConflictText(playerPlan));
                else if (playerPlan.HasExecutableChanges)
                {
                    InventoryV3SetupReport report = InventoryV3PlayerSetupPlanner.Execute(player, InventoryV3SetupTemplate.FullFeature);
                    result.AddReport(report);
                    result.Add(report.Succeeded ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error, "Player",
                        report.Succeeded ? $"{player.name} can open the bag, equip, use and pick things up. Progress saves automatically." : FailureText(report));
                }
                else result.Add(InventoryV3HelperState.Pass, "Player", $"{player.name} is already wired up.");

                // A character from before Super Item (the stock Steve): match the Super Item template so bows and other
                // weapons pose and play their actions as Malbers intended.
                if (InventoryV3SuperItemTemplateMatch.Mismatch(player) != null)
                    result.Add(InventoryV3HelperState.Pass, "Weapons", InventoryV3SuperItemTemplateMatch.Apply(player));

                // A Weapon Manager character (Animal Controller's stock Steve, for example) equips weapons, but bows and
                // ammo are Super Item features.
                if (player.GetComponent<MalbersAnimations.Items.SuperItemManager>() == null)
                    result.Add(InventoryV3HelperState.Info, "Weapons",
                        $"{player.name} uses the Weapon Manager: weapons equip, but bows and ammo from the bag need a Super Item character (for example Animal Controller's Human Player (Super Item)).");

                // Bows raise the Malbers rig's aim camera. Swapping the rig in replaces the scene's cameras, so it is
                // offered (Health has the Fix), never done here.
                if (player.GetComponent<MalbersAnimations.Items.SuperItemManager>() != null && InventoryV3CameraRig.NeedsRig(scene))
                    result.Add(InventoryV3HelperState.Warn, "Camera",
                        "Bows aim off the crosshair with this scene's camera. Health has a Fix that swaps in the Malbers camera rig (it replaces this scene's cameras).");
            }

            // 3. Controls (keyboard, mouse and gamepad navigation).
            InventoryV3SetupPlan controls = InventoryV3ControllerSetupPlanner.Build(null);
            if (controls.HasConflicts)
                result.Add(InventoryV3HelperState.Warn, "Controls", ConflictText(controls));
            else if (controls.HasExecutableChanges)
            {
                InventoryV3SetupReport report = InventoryV3ControllerSetupPlanner.Execute(null);
                result.AddReport(report);
                result.Add(report.Succeeded ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error, "Controls",
                    report.Succeeded ? "Keyboard, mouse and gamepad work in every screen." : FailureText(report));
            }
            else result.Add(InventoryV3HelperState.Pass, "Controls", "Already set up.");

            // 4. Things to try.
            if (starterContent && result.Succeeded && player != null) AddStarterContent(player, result);
            if (testScene && result.Succeeded) GiveTestSceneItsOwnSave(scene, result);

            // 5. Save IDs: the scene and its chests and pickups keep their saved state across scene changes.
            if (InventoryV3PersistentIdTools.Repair(scene, true) > 0)
                result.Log.Add("Gave the scene and its chests and pickups their save IDs, so their state is kept when players change scene.");

            return Finish(result, group);
        }

        /// <summary>
        /// Every scene uses the same save file name by default, so playing a throwaway test scene would overwrite the game's
        /// (or the demo's) save. Test scenes get a file of their own.
        /// </summary>
        private static void GiveTestSceneItsOwnSave(Scene scene, InventoryV3OneClickResult result)
        {
            InventoryPersistenceCoordinator coordinator = InventoryV3HelperStatus.FindInScene<InventoryPersistenceCoordinator>(scene).FirstOrDefault();
            if (coordinator == null) return;
            var serialized = new SerializedObject(coordinator);
            SerializedProperty file = serialized.FindProperty("saveFileName");
            if (file == null) return;
            Undo.RecordObject(coordinator, "Test scene save file");
            file.stringValue = "inventory-v3-test-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json";
            serialized.ApplyModifiedProperties();
            result.Log.Add($"Test scene saves go to {file.stringValue}, so your game's save is never overwritten.");
            result.Add(InventoryV3HelperState.Pass, "Saves", "This test scene has its own save file, so playing it never touches your game's save.");
        }

        private static InventoryV3OneClickResult Finish(InventoryV3OneClickResult result, int group)
        {
            Undo.CollapseUndoOperations(group);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            InventoryV3ProjectScanner.Invalidate();
            return result;
        }

        /// <summary>
        /// Things to try in front of the player: a chest (supplies, a bow and arrows), a shop, some gold, a Forge, a crate
        /// that bursts its loot, and a Haste zone.
        /// </summary>
        private static void AddStarterContent(GameObject player, InventoryV3OneClickResult result)
        {
            Vector3 origin = player.transform.position;
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            int added = 0;

            var chest = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.StorageChest);
            chest.CustomName = "Starter Chest";
            AddSeed(chest, "HealthPotion", 3);
            AddSeed(chest, "RedApple", 4);
            AddSeed(chest, "IronOre", 5);
            AddSeed(chest, "WoodLog", 3);
            AddSeed(chest, "HunterBow", 1);
            AddSeed(chest, "HuntingArrows", 20);
            if (Place(InventoryV3PeripheralKind.StorageChest, chest, origin + forward * 3f + right * 2f, result, out _)) added++;

            InventoryVendorDefinition vendor = FindAsset<InventoryVendorDefinition>("FieldMerchant") ?? FindAsset<InventoryVendorDefinition>(null);
            if (vendor != null)
            {
                var shop = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.Vendor);
                shop.CustomName = "Starter Shop";
                shop.VendorDefinition = vendor;
                if (Place(InventoryV3PeripheralKind.Vendor, shop, origin + forward * 3f - right * 2f, result, out _)) added++;
            }

            InventoryCurrencyDefinition gold = FindAsset<InventoryCurrencyDefinition>("Gold") ?? FindAsset<InventoryCurrencyDefinition>(null);
            if (gold != null)
            {
                var coins = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.CurrencyPickup);
                coins.CustomName = "Starter Gold";
                coins.Currency = gold;
                coins.CurrencyAmount = 50;
                if (Place(InventoryV3PeripheralKind.CurrencyPickup, coins, origin + forward * 1.8f, result, out _)) added++;
            }

            // A Forge: the chest's ore and wood make arrows and an iron sword.
            InventoryStationType forge = FindAsset<InventoryStationType>("InventoryV3ForgeStation");
            if (forge != null)
            {
                var station = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.CookingStation);
                station.CustomName = "Starter Forge";
                if (Place(InventoryV3PeripheralKind.CookingStation, station, origin + forward * 6f + right * 2.5f, result, out GameObject placed))
                {
                    InventoryCraftingStation crafting = placed.GetComponentInChildren<InventoryCraftingStation>(true);
                    if (crafting != null)
                    {
                        var serialized = new SerializedObject(crafting);
                        Undo.RecordObject(crafting, "Set station type");
                        serialized.FindProperty("stationType").objectReferenceValue = forge;
                        serialized.ApplyModifiedProperties();
                    }
                    added++;
                }
            }

            // A crate to break: hit it until its health runs out and its loot bursts onto the ground.
            if (InventoryV3DemoLoot.AddCrate("Starter Supply Crate", origin + forward * 6f - right * 2.5f) != null) added++;

            // A Haste zone: step on the pad to see a status effect land.
            InventoryStatusEffectDefinition haste = FindAsset<InventoryStatusEffectDefinition>("Haste");
            if (haste != null)
            {
                AddEffectZone("Haste Zone (step in)", haste, origin - right * 4.5f + forward * 1.5f);
                added++;
            }

            result.Add(added > 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Things to try",
                added > 0 ? "In front of the player: a chest with supplies and a bow, a shop, some gold, a Forge, a crate to break and a Haste zone."
                    : "The demo items weren't found, so nothing extra was added.");
        }

        private static void AddEffectZone(string name, InventoryStatusEffectDefinition effect, Vector3 position)
        {
            var zone = new GameObject(name, typeof(BoxCollider), typeof(InventoryStatusEffectZone));
            if (Physics.Raycast(position + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) position = hit.point;
            zone.transform.position = position;
            var box = zone.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 2.5f, 3f);
            box.center = new Vector3(0f, 1.25f, 0f);
            zone.GetComponent<InventoryStatusEffectZone>().Configure(new[] { new InventoryStatusEffectApplication(effect) });

            // A flat pad so the zone can be seen; the zone itself is only a trigger.
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pad";
            UnityEngine.Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(zone.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            pad.transform.localScale = new Vector3(3f, 0.01f, 3f);
            Undo.RegisterCreatedObjectUndo(zone, "Add " + name);
        }

        private static bool Place(InventoryV3PeripheralKind kind, InventoryV3PeripheralOptions options, Vector3 position, InventoryV3OneClickResult result,
            out GameObject created)
        {
            created = null;
            options.Placement = InventoryV3PlacementMode.Origin;
            InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(kind, null, options);
            if (plan.HasConflicts || !plan.HasExecutableChanges) return false;
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);
            result.AddReport(report);
            created = Selection.activeGameObject;
            if (!report.Succeeded || created == null) return false;
            Undo.RecordObject(created.transform, "Place " + created.name);
            created.transform.position = position;
            return true;
        }

        private static void AddSeed(InventoryV3PeripheralOptions options, string itemAsset, int quantity)
        {
            InventoryItemDefinition item = FindAsset<InventoryItemDefinition>(itemAsset);
            if (item != null) options.StartingItems.Add(new InventorySeedEntry(item, quantity));
        }

        private static T FindAsset<T>(string name) where T : UnityEngine.Object
        {
            foreach (string guid in AssetDatabase.FindAssets((string.IsNullOrEmpty(name) ? string.Empty : name + " ") + "t:" + typeof(T).Name))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(name) && System.IO.Path.GetFileNameWithoutExtension(path) != name) continue;
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null) return asset;
            }
            return null;
        }

        private static string ConflictText(InventoryV3SetupPlan plan)
        {
            IInventoryV3SetupStep conflict = plan.Steps.FirstOrDefault(step => step.Kind == InventoryV3SetupOperationKind.Conflict);
            return conflict == null ? "Something needs sorting out first." : $"{conflict.Title}: {conflict.Description}";
        }

        private static string FailureText(InventoryV3SetupReport report)
        {
            InventoryV3SetupReportEntry failed = report.Entries.FirstOrDefault(entry => entry.Status == InventoryV3SetupStepStatus.Failed);
            return (failed != null ? $"{failed.Title}: {failed.Message}" : "It didn't finish.") + " Nothing was changed.";
        }

        private static MethodInfo FindTestSceneMethod()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(TestSceneType, false);
                MethodInfo method = type?.GetMethod(TestSceneMethod, BindingFlags.Public | BindingFlags.Static);
                if (method != null) return method;
            }
            return null;
        }
    }
}
