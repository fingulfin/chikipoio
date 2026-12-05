using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Saves &amp; Scenes: this scene's identity, save IDs and doors to other scenes, the save system, what's in its save
    /// file (read only), the save slots and the save folder.
    /// </summary>
    public sealed class InventoryV3SavesPage : InventoryV3HelperPage
    {
        public const string PageId = "saves";

        private InventoryV3HelperSection body;

        public override string Id => PageId;
        public override string Title => "Saves & Scenes";
        public override string Icon => "save";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.CheckAndTest;

        protected override void BuildPage()
        {
            Content.Add(Header("Saves & Scenes", "Where the game keeps the player's bag, chests, wallets and shops between sessions, and how this scene hands the player to the next one. Reading a save here never changes it.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Refresh", () => Frame.RefreshNow(), icon: "refresh"));
            actions.Add(InventoryV3HelperUI.Btn("Open save folder", () => EditorUtility.RevealInFinder(SaveFolder), icon: "folder"));
            body = Section(FillBody);
        }

        public override void Refresh() => body.Rebuild();

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            InventoryV3SceneReport s = status;
            Badge = s == null ? 0 : s.Blocking(InventoryV3HelperArea.Saves);
            BadgeIsError = s != null && s.Errors(InventoryV3HelperArea.Saves) > 0;
        }

        private static string SaveFolder => InventoryV3Saves.Root;

        private void FillBody(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            FillScene(host);
            InventoryPersistenceCoordinator[] coordinators = InventoryV3HelperStatus.FindInScene<InventoryPersistenceCoordinator>(SceneManager.GetActiveScene());
            VisualElement system = InventoryV3HelperUI.Panel("Save system in this scene", out Label meta);
            if (coordinators.Length == 0)
            {
                system.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "No save system", "Nothing is kept between sessions yet."));
                if (s.HasInventory && s.Player != null)
                    system.Add(InventoryV3HelperUI.Btn("Add a save system", () => Do(() => InventoryV3PlayerSetupPlanner.Execute(s.Player, InventoryV3SetupTemplate.FullFeature)), InventoryV3HelperButton.Primary, icon: "plus"));
                else
                    system.Add(InventoryV3HelperUI.Note("It's added with the player by One-Click Setup on Home."));
                host.Add(system);
            }
            else
            {
                InventoryPersistenceCoordinator coordinator = coordinators[0];
                var serialized = new SerializedObject(coordinator);
                meta.text = coordinator.gameObject.name;
                bool auto = serialized.FindProperty("autoSave")?.boolValue ?? true;
                bool load = serialized.FindProperty("loadOnStart")?.boolValue ?? true;
                bool protectedFile = (serialized.FindProperty("protection")?.enumValueIndex ?? 0) == (int)InventorySaveProtection.AuthenticatedPassphrase;
                system.Add(InventoryV3HelperUI.StatusRow(coordinators.Length == 1 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Error,
                    coordinators.Length == 1 ? "One save system" : $"{coordinators.Length} save systems — keep one", "Saves the bag, loadout, chests, wallets, shops and crafting in one file."));
                system.Add(InventoryV3HelperUI.StatusRow(auto ? InventoryV3HelperState.Pass : InventoryV3HelperState.Info, auto ? "Saves automatically" : "Saves only when your game asks",
                    load ? "Loads when the scene starts." : "Doesn't load by itself."));
                system.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, protectedFile ? "Protected (encrypted)" : "Plain file", protectedFile ? "Players can't edit it." : "Readable JSON — handy while developing."));
                InventoryV3HelperUI.MarkFirst(system);
                system.Add(InventoryV3HelperUI.Btn("Settings", () => InventoryV3HelperUI.Select(coordinator), small: true));
                host.Add(system);

                InventoryV3SaveMetadata save = InventoryV3SaveMetadataService.Inspect(coordinator);
                VisualElement file = InventoryV3HelperUI.Panel("Save file", out Label fileMeta);
                fileMeta.text = Path.GetFileName(save.Path);
                if (!save.Exists)
                    file.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "No save file yet", "Play the scene and it's created the first time the game saves."));
                else
                {
                    string summary = save.IsEncrypted ? "Protected save — its contents stay private"
                        : save.IsReadable && save.CommitIsComplete ? "The save is complete and readable"
                        : save.IsReadable ? "The save looks incomplete (it may have been cut short)" : save.Message;
                    file.Add(InventoryV3HelperUI.StatusRow(save.IsReadable ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, summary,
                        $"{Size(save.Bytes)} · saved {save.LastWriteUtc?.ToLocalTime():d MMM HH:mm}"));
                    if (save.IsReadable && !save.IsEncrypted)
                    {
                        var counts = InventoryV3HelperUI.Box("hlp-counts", "hlp-counts--wide");
                        counts.Add(InventoryV3HelperUI.CountTile(save.PlayerOccupiedSlots.ToString(), "Items in bag"));
                        counts.Add(InventoryV3HelperUI.CountTile(save.ChestCount.ToString(), "Chests"));
                        counts.Add(InventoryV3HelperUI.CountTile(save.AccountCount.ToString(), "Wallets"));
                        counts.Add(InventoryV3HelperUI.CountTile(save.VendorCount.ToString(), "Shops"));
                        counts.Add(InventoryV3HelperUI.CountTile(save.LootBagCount.ToString(), "Loot bags"));
                        counts.Add(InventoryV3HelperUI.CountTile(save.SchemaVersion.ToString(), "Format version"));
                        counts.style.marginTop = 8;
                        file.Add(counts);
                    }
                    if (save.TemporaryExists || save.BackupExists)
                        file.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, "A recovery copy is next to the save",
                            "The game was stopped mid-save once. The next successful save cleans it up."));
                    file.Add(InventoryV3HelperUI.Btn("Show file", () => EditorUtility.RevealInFinder(save.Path), small: true, icon: "folder"));
                }
                InventoryV3HelperUI.MarkFirst(file);
                host.Add(file);
            }

            FillSlots(host);

            VisualElement folder = InventoryV3HelperUI.Panel("Save folder", out Label folderMeta);
            folderMeta.text = SaveFolder;
            string[] files = Directory.Exists(SaveFolder) ? Directory.GetFiles(SaveFolder).OrderByDescending(File.GetLastWriteTimeUtc).Take(20).ToArray() : Array.Empty<string>();
            if (files.Length == 0) folder.Add(InventoryV3HelperUI.Note("No save files yet. Play the scene and save to create one."));
            foreach (string path in files)
            {
                string captured = path;
                var info = new FileInfo(path);
                folder.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, info.Name, $"{info.LastWriteTime:d MMM HH:mm} · {Size(info.Length)}", null,
                    InventoryV3HelperUI.Btn("Show", () => EditorUtility.RevealInFinder(captured), InventoryV3HelperButton.Link)));
            }
            InventoryV3HelperUI.MarkFirst(folder);
            host.Add(folder);
        }

        /// <summary>This scene's identity, its objects' save IDs, and its doors to other scenes.</summary>
        private void FillScene(VisualElement host)
        {
            Scene scene = SceneManager.GetActiveScene();
            VisualElement panel = InventoryV3HelperUI.Panel("This scene", out Label meta);
            meta.text = scene.name;
            bool identity = InventoryV3HelperStatus.FindInScene<InventorySceneIdentity>(scene).Length > 0;
            List<InventoryV3PersistentIdTools.Entry> entries = InventoryV3PersistentIdTools.Entries(scene);
            int missing = entries.Count(entry => string.IsNullOrWhiteSpace(entry.Id));
            int duplicated = InventoryV3PersistentIdTools.Duplicates(scene).Sum(group => group.Count - 1);
            List<string> sharedShops = InventoryV3PersistentIdTools.DuplicateVendors(scene);

            panel.Add(InventoryV3HelperUI.StatusRow(identity ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                identity ? "The scene has its own save ID" : "No scene identity yet",
                identity ? "Chests, shops and pickups here are saved under this scene, so other scenes can't overwrite them."
                         : "It's added when the scene is saved, or press Fix below."));
            bool idsOk = missing == 0 && duplicated == 0;
            panel.Add(InventoryV3HelperUI.StatusRow(idsOk ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                idsOk ? $"{entries.Count} saved objects, every ID unique" : $"{missing} missing and {duplicated} duplicated save IDs",
                idsOk ? "Chests, pickups, loot bags and spawners each remember their own state."
                      : "Copies of a chest or pickup share an ID, so they would share one saved state. Fixing gives each its own."));
            if (sharedShops.Count > 0)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, $"{sharedShops.Count} shop definition(s) used by more than one shop here",
                    "Those shops share their stock in the save. Give each shop its own Shop asset if they should differ."));
            if (!identity || !idsOk)
                panel.Add(InventoryV3HelperUI.Btn("Fix save IDs", () => Do(() => InventoryV3PersistentIdTools.RepairOpenScenes()), InventoryV3HelperButton.Primary, icon: "wrench"));

            InventorySceneTransition[] doors = InventoryV3HelperStatus.FindInScene<InventorySceneTransition>(scene);
            string[] built = EditorBuildSettings.scenes.Where(value => value.enabled).Select(value => Path.GetFileNameWithoutExtension(value.path)).ToArray();
            if (doors.Length == 0)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "No doors to other scenes",
                    "The player's bag, equipment, money and effects travel with them. Add a door, or call InventoryV3Session.LoadScene from your own loader."));
            foreach (InventorySceneTransition door in doors)
            {
                InventorySceneTransition captured = door;
                string target = new SerializedObject(door).FindProperty("sceneName")?.stringValue ?? string.Empty;
                bool known = !string.IsNullOrWhiteSpace(target) && built.Contains(target);
                panel.Add(InventoryV3HelperUI.StatusRow(known ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                    $"{door.name} → {(string.IsNullOrWhiteSpace(target) ? "(no scene set)" : target)}",
                    known ? "Saves, then loads the scene." : "Add that scene to Build Settings, or the door can't load it.", null,
                    InventoryV3HelperUI.Btn("Select", () => InventoryV3HelperUI.Select(captured), InventoryV3HelperButton.Link)));
            }
            panel.Add(InventoryV3HelperUI.Btn("Add a door to another scene", () => Do(() => AddDoor()), small: true, icon: "plus"));
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        /// <summary>A trigger box that saves and loads the next scene when the player walks in. Pick the scene on it.</summary>
        public static InventorySceneTransition AddDoor()
        {
            var door = new GameObject("Scene Door");
            Undo.RegisterCreatedObjectUndo(door, "Add Scene Door");
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) door.transform.position = view.pivot;
            var box = door.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2f, 2.5f, 1f);
            box.center = new Vector3(0f, 1.25f, 0f);
            var transition = door.AddComponent<InventorySceneTransition>();
            var serialized = new SerializedObject(transition);
            SerializedProperty trigger = serialized.FindProperty("loadOnTriggerEnter");
            if (trigger != null) trigger.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeGameObject = door;
            return transition;
        }

        /// <summary>The save slots on this computer; the one in use is marked.</summary>
        private void FillSlots(VisualElement host)
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Save slots", out Label meta);
            meta.text = "In use: " + InventoryV3Saves.ActiveSlot;
            IReadOnlyList<string> slots = InventoryV3Saves.List();
            if (slots.Count == 0)
                panel.Add(InventoryV3HelperUI.Note("No saved games yet. Each slot is a separate game: InventoryV3Saves.SetSlot and NewGame switch between them."));
            foreach (string slot in slots)
            {
                string path = InventoryV3Saves.PathFor(slot);
                var info = new FileInfo(path);
                string captured = path;
                panel.Add(InventoryV3HelperUI.StatusRow(slot == InventoryV3Saves.ActiveSlot ? InventoryV3HelperState.Pass : InventoryV3HelperState.Info,
                    slot + (slot == InventoryV3Saves.ActiveSlot ? " (in use)" : string.Empty),
                    info.Exists ? $"{info.LastWriteTime:d MMM HH:mm} · {Size(info.Length)}" : "empty", null,
                    InventoryV3HelperUI.Btn("Show", () => EditorUtility.RevealInFinder(captured), InventoryV3HelperButton.Link)));
            }
            string settings = InventoryV3Settings.PathFor();
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "Settings (shared by every slot)",
                File.Exists(settings) ? "Control rebinds and the chosen theme." : "Created the first time a player changes a control or theme."));
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        private static string Size(long bytes) =>
            bytes < 1024 ? bytes + " B" : bytes < 1024 * 1024 ? (bytes / 1024f).ToString("0.0") + " KB" : (bytes / (1024f * 1024f)).ToString("0.0") + " MB";
    }
}
