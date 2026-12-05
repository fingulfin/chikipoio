using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Malbers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>A way to repair one finding. <see cref="Automatic"/> fixes can run together under Fix all.</summary>
    public sealed class InventoryV3HelperFix
    {
        public InventoryV3HelperFix(string label, Action apply, bool automatic = true, string key = null)
        {
            Label = label;
            Apply = apply;
            Automatic = automatic;
            Key = key ?? label;
        }

        public string Label { get; }
        public Action Apply { get; }
        public bool Automatic { get; }
        /// <summary>Fixes with the same key do the same work (one scene repair can clear several findings).</summary>
        public string Key { get; }
    }

    /// <summary>
    /// Finds the repair for a validation finding: the setup step that owns the broken wiring (inventory screens, the player,
    /// controls, a chest or shop rig) or a small safe edit on a content asset. Health, Home and the Library all use it.
    /// </summary>
    public static class InventoryV3HelperFixes
    {
        public static InventoryV3HelperFix For(InventoryV3ValidationIssue issue)
        {
            if (issue == null || EditorApplication.isPlayingOrWillChangePlaymode) return null;
            try { return Resolve(issue); }
            catch (Exception) { return null; }
        }

        /// <summary>Runs every automatic fix once (as one Undo step) and returns how many ran.</summary>
        public static int FixAll(IEnumerable<InventoryV3ValidationIssue> issues)
        {
            var seen = new HashSet<string>();
            var fixes = new List<InventoryV3HelperFix>();
            foreach (InventoryV3ValidationIssue issue in issues)
            {
                InventoryV3HelperFix fix = For(issue);
                if (fix != null && fix.Automatic && seen.Add(fix.Key)) fixes.Add(fix);
            }
            if (fixes.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Inventory V3 Fix all");
            int done = 0;
            foreach (InventoryV3HelperFix fix in fixes)
            {
                try { fix.Apply(); done++; }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            Undo.CollapseUndoOperations(group);
            AssetDatabase.SaveAssets();
            InventoryV3ProjectScanner.Invalidate();
            return done;
        }

        /// <summary>Where a finding is, in words ("Item · Rusty Key", "Scene · Cellar Chest").</summary>
        public static string Where(InventoryV3ValidationIssue issue)
        {
            UnityEngine.Object context = issue?.Context;
            if (context == null) return "Project";
            if (EditorUtility.IsPersistent(context))
            {
                InventoryV3ContentType type = InventoryV3ContentTypes.Of(context);
                return (type != null ? type.Title : ObjectNames.NicifyVariableName(context.GetType().Name)) + " · " + InventoryV3ContentTypes.DisplayName(context);
            }
            GameObject go = context as GameObject ?? (context as Component)?.gameObject;
            return go != null ? "Scene · " + go.name : context.name;
        }

        private static InventoryV3HelperFix Resolve(InventoryV3ValidationIssue issue)
        {
            string id = issue.Id;
            UnityEngine.Object context = issue.Context;

            // A status effect's particle prefab was deleted: re-link the library's effects; a shipped prefab that is gone
            // comes back by re-importing Inventory V3 (the effects ship ready-made).
            if (id == InventoryV3ContentValidationService.MissingEffectPrefab)
                return new InventoryV3HelperFix("Re-link effects", () =>
                {
                    InventoryV3StatusEffectLibrary.EnsureLibrary();
                    foreach (string path in InventoryV3EffectPrefabs.ShippedPaths())
                        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                        {
                            EditorUtility.DisplayDialog("Inventory V3", "Some shipped effect prefabs are missing (for example " + System.IO.Path.GetFileName(path) +
                                "). Re-import Inventory V3 from the Package Manager to restore them.", "OK");
                            break;
                        }
                }, key: "effects");

            // Scene-wide gaps: One-Click Setup adds what's missing.
            if (id == InventoryV3ValidationService.MissingInventoryController || id == InventoryV3ValidationService.MissingPersistenceCoordinator)
                return new InventoryV3HelperFix("Run One-Click Setup", () => InventoryV3OneClickSetup.Run(null, false), key: "oneclick");

            // Controls.
            if (InventoryV3HelperStatus.AreaOf(issue) == InventoryV3HelperArea.Controls)
            {
                InventoryV3SetupPlan configure = InventoryV3ControllerSetupPlanner.Build(null);
                if (!configure.HasConflicts && configure.HasExecutableChanges)
                    return new InventoryV3HelperFix("Set up controls", () => InventoryV3ControllerSetupPlanner.Execute(null), key: "controls");
                InventoryV3SetupPlan repair = InventoryV3ControllerSetupPlanner.BuildRepair(null);
                if (!repair.HasConflicts && repair.HasExecutableChanges)
                    return new InventoryV3HelperFix("Repair navigation", () => InventoryV3ControllerSetupPlanner.ExecuteRepair(null), key: "navigation");
            }

            // Themes.
            if (id == InventoryV3PresentationValidationService.ThemeStale || id == InventoryV3PresentationValidationService.ThemeOverrides)
            {
                InventoryThemeScope scope = context as InventoryThemeScope ?? InventoryV3ThemeAssets.FindSceneScope();
                if (scope != null) return new InventoryV3HelperFix("Apply theme", () => InventoryV3ThemeAssets.ApplyToUI(scope), key: "theme:" + scope.GetEntityId());
            }
            if (id == InventoryV3PresentationValidationService.ThemeMissing && context is InventoryUITheme missingTheme)
                return new InventoryV3HelperFix("Fill in", () =>
                {
                    InventoryV3QuestForgeThemeAssets.EnsureFontAsset(out TMPro.TMP_FontAsset font);
                    InventoryV3QuestForgeThemeAssets.FillMissingAssets(missingTheme, font);
                }, key: "themefill:" + missingTheme.GetEntityId());
            // The screens have no theme (never picked, or the one they used was deleted): give them the QuestForge theme.
            if (id == InventoryV3PresentationValidationService.ThemeMissing && context is InventoryThemeScope themeless &&
                InventoryV3ThemeAssets.QuestForgeTheme != null)
                return new InventoryV3HelperFix("Use the QuestForge theme",
                    () => InventoryV3ThemeAssets.ApplyToUI(themeless, InventoryV3ThemeAssets.QuestForgeTheme), key: "themeless:" + themeless.GetEntityId());

            // A Malbers character made before Super Item: match it to the Animal Controller's Super Item template.
            if (id == InventoryV3SuperItemTemplateMatch.IssueId && context is Component matchTarget)
            {
                GameObject character = matchTarget.gameObject;
                return new InventoryV3HelperFix("Match the Super Item template", () => InventoryV3SuperItemTemplateMatch.Apply(character),
                    automatic: false, key: "superitem-template:" + character.GetEntityId());
            }

            // Saves must check recipes against the workbench's catalog (it has every recipe).
            if (id == InventoryV3ProjectAuditService.RecipeCatalogMismatch && context is InventoryPersistenceCoordinator saves &&
                saves.GetComponent<InventoryWorkbench>() is InventoryWorkbench bench)
                return new InventoryV3HelperFix("Use the workbench's recipes", () =>
                {
                    var serialized = new SerializedObject(saves);
                    Undo.RecordObject(saves, "Use the workbench's recipes for saves");
                    serialized.FindProperty("recipeCatalog").objectReferenceValue = new SerializedObject(bench).FindProperty("recipeCatalog").objectReferenceValue;
                    serialized.ApplyModifiedProperties();
                    if (saves.gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(saves.gameObject.scene);
                }, key: "save-recipes:" + saves.GetEntityId());

            // A scene camera without an aim camera: swap in the Malbers rig. Never part of Fix all, because it replaces the cameras.
            if (id == InventoryV3CameraRig.IssueId)
                return new InventoryV3HelperFix("Use the Malbers camera rig", () => Debug.Log("[Inventory V3] " + InventoryV3CameraRig.Apply(UnityEngine.SceneManagement.SceneManager.GetActiveScene())),
                    automatic: false, key: "camera-rig");

            // Content assets: small, safe edits.
            if (context != null && EditorUtility.IsPersistent(context)) return ContentFix(issue, context);

            // Scene objects: the setup step that owns them.
            GameObject target = context as GameObject ?? (context as Component)?.gameObject;
            if (target == null) return null;

            InventoryV3PeripheralKind? kind = PeripheralKindOf(target);
            if (kind.HasValue)
            {
                InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(kind.Value, target, InventoryV3PeripheralOptions.LogicOnly);
                if (!plan.HasConflicts && plan.HasExecutableChanges)
                {
                    InventoryV3PeripheralKind captured = kind.Value;
                    return new InventoryV3HelperFix("Repair", () => InventoryV3PeripheralSetupPlanner.Execute(captured, target, InventoryV3PeripheralOptions.LogicOnly),
                        key: "peripheral:" + target.GetEntityId());
                }
            }

            MAnimal animal = target.GetComponentInParent<MAnimal>(true);
            if (animal != null)
            {
                InventoryV3SetupPlan plan = InventoryV3PlayerSetupPlanner.Build(animal.gameObject, InventoryV3SetupTemplate.FullFeature);
                if (!plan.HasConflicts && plan.HasExecutableChanges)
                    return new InventoryV3HelperFix("Fix player", () => InventoryV3PlayerSetupPlanner.Execute(animal.gameObject, InventoryV3SetupTemplate.FullFeature),
                        key: "player:" + animal.GetEntityId());
            }

            Canvas canvas = target.GetComponentInParent<Canvas>(true);
            InventoryV3Controller core = canvas != null ? canvas.GetComponentInChildren<InventoryV3Controller>(true) : null;
            if (core != null)
            {
                InventoryV3SetupPlan ui = InventoryV3ProductionUISetupPlanner.Build(core.gameObject);
                if (!ui.HasConflicts && ui.HasExecutableChanges)
                    return new InventoryV3HelperFix("Repair screens", () => InventoryV3ProductionUISetupPlanner.Execute(core.gameObject), key: "ui:" + core.GetEntityId());
                // A core-side gap the player step owns (loadout, persistence and state references).
                GameObject player = InventoryV3OneClickSetup.FindPlayer(core.gameObject.scene, out _);
                if (player != null)
                {
                    InventoryV3SetupPlan plan = InventoryV3PlayerSetupPlanner.Build(player, InventoryV3SetupTemplate.FullFeature);
                    if (!plan.HasConflicts && plan.HasExecutableChanges)
                        return new InventoryV3HelperFix("Fix player", () => InventoryV3PlayerSetupPlanner.Execute(player, InventoryV3SetupTemplate.FullFeature),
                            key: "player:" + player.GetEntityId());
                }
            }
            return null;
        }

        private static InventoryV3HelperFix ContentFix(InventoryV3ValidationIssue issue, UnityEngine.Object asset)
        {
            string id = issue.Id;
            string key = id + ":" + asset.GetEntityId();
            if (id == InventoryV3ValidationService.MissingItemId || id == InventoryV3ContentValidationService.MissingStableId)
                return new InventoryV3HelperFix("Give it an ID", () => Edit(asset, serialized =>
                {
                    foreach (string name in InventoryV3ContentAuthoring.StableIdProperties)
                    {
                        SerializedProperty property = serialized.FindProperty(name);
                        if (property != null && property.propertyType == SerializedPropertyType.String && string.IsNullOrWhiteSpace(property.stringValue))
                            property.stringValue = Guid.NewGuid().ToString("N");
                    }
                }), key: key);
            if (id == InventoryV3ValidationService.MissingDisplayName)
                return new InventoryV3HelperFix("Use its file name", () => Edit(asset, serialized =>
                    serialized.FindProperty("displayName").stringValue = ObjectNames.NicifyVariableName(asset.name)), key: key);
            if (id == InventoryV3ValidationService.UnprotectedKeyItem)
                return new InventoryV3HelperFix("Protect it", () => Edit(asset, serialized =>
                {
                    serialized.FindProperty("sellable").boolValue = false;
                    serialized.FindProperty("droppable").boolValue = false;
                    serialized.FindProperty("discardable").boolValue = false;
                }), key: key);
            if (id == InventoryV3ValidationService.DurableStack)
                return new InventoryV3HelperFix("Make it one per slot", () => Edit(asset, serialized => serialized.FindProperty("stackable").boolValue = false), key: key);
            if (id == InventoryV3ValidationService.InvalidStackLimit)
                return new InventoryV3HelperFix("Stack up to 20", () => Edit(asset, serialized => serialized.FindProperty("stackLimit").intValue = 20), key: key);
            if (id == InventoryV3ContentValidationService.NullListReference || id == InventoryV3ContentValidationService.DuplicateListReference)
                return new InventoryV3HelperFix("Remove empty or repeated rows", () => CleanLists(asset), key: "lists:" + asset.GetEntityId());
            if (id == InventoryV3ContentValidationService.MissingSuperItem && InventoryV3ContentRegistrations.SuperItemCatalogs.Count > 0)
                return new InventoryV3HelperFix("Open Super Item catalog", () => InventoryV3HelperUI.Select(InventoryV3ContentRegistrations.SuperItemCatalogs[0]),
                    automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.SharedSuperItemPrefab && asset is InventoryItemDefinition sharing)
                return new InventoryV3HelperFix("Give it its own prefab", () => InventoryV3ContentRegistrations.GiveOwnPrefab(sharing), automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.AmmoNotLinked && asset is InventoryItemDefinition unlinkedAmmo)
                return new InventoryV3HelperFix("Link it to its Pouch reserve", () => InventoryV3Ammo.LinkAmmo(unlinkedAmmo), key: key);
            if (id == InventoryV3ContentValidationService.AmmoWithoutArrowBridge && asset is InventoryItemDefinition bridgelessAmmo)
                return new InventoryV3HelperFix("Give it a V3 projectile", () => InventoryV3Ammo.GiveArrowBridge(bridgelessAmmo), key: key);
            if (id == InventoryV3ContentValidationService.AmmoWithoutType && asset is InventoryItemDefinition typelessAmmo)
                return new InventoryV3HelperFix("Choose its ammo type", () => InventoryV3HelperUI.Select(typelessAmmo), automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.TurnIntoNeedsConsume)
                return new InventoryV3HelperFix("Make it consume on use", () => Edit(asset, serialized => serialized.FindProperty("consumeOnUse").boolValue = true), key: key);
            if (id == InventoryV3ContentValidationService.CurrencyNotInWallet && asset is InventoryCurrencyAction paying && paying.Currency != null)
                return new InventoryV3HelperFix("Add it to the wallet", () => InventoryV3ContentRegistrations.UseInScene(paying.Currency), key: "wallet:" + paying.Currency.GetEntityId());
            if (id == InventoryV3ContentValidationService.TeleportPointMissing && asset is InventoryTeleportAction teleport)
                return new InventoryV3HelperFix("Add a Teleport Point here", () =>
                {
                    InventoryTeleportPoint point = InventoryV3TeleportPoints.AddAtSceneView(teleport.PointName);
                    if (point != null) point.EditorConfigure(teleport.PointId, teleport.PointName);
                }, automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.PairBadSlots)
                return new InventoryV3HelperFix("Open its Also covers list", () => InventoryV3HelperUI.Select(asset), automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.MirroredPairFound && asset is InventoryItemDefinition leftPiece)
                return new InventoryV3HelperFix("Merge into a pair", () =>
                {
                    foreach (InventoryV3ArmourPairs.MirroredPair pair in InventoryV3ArmourPairs.FindMirroredPairs(
                                 AssetDatabase.FindAssets("t:" + nameof(InventoryItemDefinition))
                                     .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))))
                    {
                        if (pair.Left != leftPiece) continue;
                        InventoryItemDefinition merged = InventoryV3ArmourPairs.Merge(pair);
                        if (merged != null) InventoryV3HelperUI.Select(merged);
                        break;
                    }
                }, automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.FeetCoversOneFoot && asset is InventoryItemDefinition oneBoot)
                return new InventoryV3HelperFix("Make it a pair of boots", () =>
                {
                    if (!InventoryV3ArmourPairs.MakeBoots(oneBoot, out string problem)) Debug.LogWarning("[Inventory V3] " + problem, oneBoot);
                }, automatic: false, key: key);
            if (id == InventoryV3ContentValidationService.SlotNotInProfile && InventoryV3ContentRegistrations.ScenePlan(asset).Count > 0)
                return new InventoryV3HelperFix("Add to the scene's profile", () => InventoryV3ContentRegistrations.UseInScene(asset), key: key);
            // A Unity duplicate (Ctrl+D) keeps the original's ID: give this one a new ID and register it like any other copy.
            if (id == InventoryV3ContentValidationService.DuplicateStableId && asset is InventoryItemDefinition duplicate)
                return new InventoryV3HelperFix("Make this the copy (new ID)", () => MakeCopy(duplicate), automatic: false, key: key);
            if (id == InventoryV3ValidationService.MissingIcon)
                return new InventoryV3HelperFix("Choose an icon", () => InventoryV3HelperUI.Select(asset), automatic: false, key: key);
            return null;
        }

        private static void MakeCopy(InventoryItemDefinition copy)
        {
            string oldId = copy.ItemId;
            InventoryItemDefinition original = AssetDatabase.FindAssets("t:" + nameof(InventoryItemDefinition))
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(item => item != null && item != copy && item.ItemId == oldId);
            Edit(copy, serialized => serialized.FindProperty("itemId").stringValue = Guid.NewGuid().ToString("N"));
            InventoryV3ContentRegistrations.CopyFrom(original, copy, InventoryV3CatalogChoice.LikeSource);
        }

        private static void Edit(UnityEngine.Object asset, Action<SerializedObject> change)
        {
            var serialized = new SerializedObject(asset);
            Undo.RecordObject(asset, "Inventory V3 fix");
            change(serialized);
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
        }

        /// <summary>Removes empty and repeated entries from an asset's lists of references.</summary>
        public static void CleanLists(UnityEngine.Object asset)
        {
            Edit(asset, serialized =>
            {
                SerializedProperty property = serialized.GetIterator();
                var arrays = new List<string>();
                while (property.NextVisible(true))
                    if (property.isArray && property.propertyType == SerializedPropertyType.Generic && property.arraySize > 0 &&
                        property.GetArrayElementAtIndex(0).propertyType == SerializedPropertyType.ObjectReference)
                        arrays.Add(property.propertyPath);
                foreach (string path in arrays)
                {
                    SerializedProperty array = serialized.FindProperty(path);
                    var keep = new List<UnityEngine.Object>();
                    for (int i = 0; i < array.arraySize; i++)
                    {
                        UnityEngine.Object value = array.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (value != null && !keep.Contains(value)) keep.Add(value);
                    }
                    if (keep.Count == array.arraySize) continue;
                    array.ClearArray();
                    for (int i = 0; i < keep.Count; i++)
                    {
                        array.InsertArrayElementAtIndex(i);
                        array.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
                    }
                }
            });
        }

        public static InventoryV3PeripheralKind? PeripheralKindOf(GameObject target)
        {
            if (target.GetComponent<InventoryChest>() != null) return InventoryV3PeripheralKind.StorageChest;
            if (target.GetComponent<InventoryVendor>() != null) return InventoryV3PeripheralKind.Vendor;
            if (target.GetComponent<InventoryCookingStation>() != null) return InventoryV3PeripheralKind.CookingStation;
            if (target.GetComponent<InventoryLootBag>() != null) return InventoryV3PeripheralKind.LootBag;
            if (target.GetComponent<InventoryWorldItem>() != null) return InventoryV3PeripheralKind.ItemPickup;
            if (target.GetComponent<InventoryCurrencyPickup>() != null) return InventoryV3PeripheralKind.CurrencyPickup;
            if (target.GetComponent<InventoryWorldSpawner>() != null) return InventoryV3PeripheralKind.WorldSpawner;
            if (target.GetComponent<InventoryCurrencyAccount>() != null && target.GetComponent<Canvas>() == null) return InventoryV3PeripheralKind.CurrencyAccount;
            return null;
        }
    }
}
