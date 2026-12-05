using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3ContentKind
    {
        All,
        Items,
        Recipes,
        Currencies,
        Vendors,
        LootTables,
        Catalogs,
        CapacityProfiles,
        EquipmentProfiles,
        EquipmentSlots,
        ItemActions,
        // Appended: workbench content.
        StationTypes,
        Socketables,
        RuneWords,
        Enchantments,
        WorkbenchProfiles,
        ModificationCatalogs,
        // Appended: status effects.
        StatusEffects,
        StatusEffectCatalogs,
        // Appended: reactions.
        StatusReactions
    }

    public sealed class InventoryV3ProjectAuditSnapshot
    {
        public InventoryV3ProjectAuditSnapshot(InventoryV3ProjectSnapshot project, IEnumerable<InventoryV3ValidationIssue> issues,
            DateTime scannedAtUtc, bool wasCancelled, int assetsChecked, int sceneObjectsChecked)
        {
            Project = project;
            Result = new InventoryV3ValidationResult(issues);
            ScannedAtUtc = scannedAtUtc;
            WasCancelled = wasCancelled;
            AssetsChecked = assetsChecked;
            SceneObjectsChecked = sceneObjectsChecked;
        }

        public InventoryV3ProjectSnapshot Project { get; }
        public InventoryV3ValidationResult Result { get; }
        public DateTime ScannedAtUtc { get; }
        public bool WasCancelled { get; }
        public int AssetsChecked { get; }
        public int SceneObjectsChecked { get; }
    }

    /// <summary>Explicit, cached, read-only project audit across content assets and the active scene.</summary>
    public static class InventoryV3ProjectAuditService
    {
        /// <summary>Saves check learned recipes against a different catalog from the workbench's.</summary>
        public const string RecipeCatalogMismatch = "INV3-SAVE-RECIPES-001";

        private static InventoryV3ProjectAuditSnapshot cached;
        private static int cachedRevision = -1;

        // Content-asset findings only change when assets do, so scene edits reuse them instead of reloading every asset.
        private static List<InventoryV3ValidationIssue> cachedContentIssues;
        private static int cachedContentAssets;
        private static int cachedContentRevision = -1;

        public static bool HasCachedSnapshot => cached != null && cachedRevision == InventoryV3ProjectScanner.Revision;

        /// <summary>The last audit, even if the scene has changed since (null before the first scan).</summary>
        public static InventoryV3ProjectAuditSnapshot Latest => cached;

        public static InventoryV3ProjectAuditSnapshot Scan(bool force = false, bool showProgress = false)
        {
            if (!force && HasCachedSnapshot) return cached;
            InventoryV3ProjectSnapshot project = InventoryV3ProjectScanner.Scan(force);
            var issues = new List<InventoryV3ValidationIssue>(InventoryV3ValidationService.ValidateProject(project).Issues);
            bool reuseContent = !force && cachedContentIssues != null && cachedContentRevision == InventoryV3ProjectScanner.ContentRevision;
            UnityEngine.Object[] assets = reuseContent ? Array.Empty<UnityEngine.Object>() : FindContent(InventoryV3ContentKind.All).ToArray();
            Scene active = SceneManager.GetActiveScene();
            var paths = new Dictionary<Transform, string>();
            Component[] sceneObjects = Resources.FindObjectsOfTypeAll<Component>()
                .Where(value => value != null && value.gameObject.scene == active)
                .OrderBy(value => value.GetType().FullName, StringComparer.Ordinal)
                .ThenBy(value => InventoryV3ProjectScanner.GetHierarchyPath(value.transform, paths), StringComparer.Ordinal)
                .ToArray();
            bool cancelled = false;
            int assetsChecked = 0;
            int sceneChecked = 0;
            int total = Mathf.Max(1, assets.Length + sceneObjects.Length);
            try
            {
                if (reuseContent)
                {
                    issues.AddRange(cachedContentIssues);
                    assetsChecked = cachedContentAssets;
                }
                else
                {
                    var contentIssues = new List<InventoryV3ValidationIssue>();
                    foreach (UnityEngine.Object asset in assets)
                    {
                        if (showProgress && EditorUtility.DisplayCancelableProgressBar("Inventory V3 health check",
                                $"Validating {asset.name}", (assetsChecked + sceneChecked) / (float)total)) { cancelled = true; break; }
                        contentIssues.AddRange(InventoryV3ContentValidationService.Validate(asset).Issues);
                        assetsChecked++;
                    }
                    issues.AddRange(contentIssues);
                    if (!cancelled)
                    {
                        cachedContentIssues = contentIssues;
                        cachedContentAssets = assetsChecked;
                        cachedContentRevision = InventoryV3ProjectScanner.ContentRevision;
                    }
                }

                if (!cancelled)
                {
                    foreach (Component component in sceneObjects)
                    {
                        if (showProgress && EditorUtility.DisplayCancelableProgressBar("Inventory V3 health check",
                                $"Validating {component.GetType().Name}", (assetsChecked + sceneChecked) / (float)total)) { cancelled = true; break; }
                        issues.AddRange(InventoryV3CoreValidationService.Validate(component).Issues);
                        issues.AddRange(InventoryV3PeripheralValidationService.Validate(component).Issues);
                        issues.AddRange(InventoryV3PresentationValidationService.Validate(component).Issues);
                        sceneChecked++;
                    }

                    AddSceneIntegrationDiagnostics(active, sceneObjects, issues);
                }
            }
            finally
            {
                if (showProgress) EditorUtility.ClearProgressBar();
            }

            issues = issues.GroupBy(IssueKey, StringComparer.Ordinal).Select(group => group.First()).ToList();
            cached = new InventoryV3ProjectAuditSnapshot(project, issues, DateTime.UtcNow, cancelled, assetsChecked, sceneChecked);
            cachedRevision = InventoryV3ProjectScanner.Revision;
            return cached;
        }

        private static void AddSceneIntegrationDiagnostics(Scene scene, Component[] components,
            List<InventoryV3ValidationIssue> issues)
        {
            AudioListener[] activeListeners = components.OfType<AudioListener>()
                .Where(value => value.enabled && value.gameObject.activeInHierarchy).ToArray();
            if (activeListeners.Length > 1)
                issues.Add(new InventoryV3ValidationIssue("INV3-SCENE-AUDIO-001", InventoryV3IssueSeverity.Warning,
                    $"The active scene has {activeListeners.Length} enabled Audio Listeners. Keep exactly one enabled listener.",
                    activeListeners[1]));

            bool hasInventory = components.OfType<InventoryV3Controller>().Any();
            if (!hasInventory) return;
            if (components.OfType<SuperItemManager>().Any() && !components.OfType<MalbersSuperItemBridge>().Any())
                issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-SUPERITEM-001", InventoryV3IssueSeverity.Warning,
                    "A Super Item Manager is present, but no Inventory V3 Super Item Bridge is configured.",
                    components.OfType<SuperItemManager>().First()));
            foreach (SuperItemManager manager in components.OfType<SuperItemManager>())
            {
                string mismatch = InventoryV3SuperItemTemplateMatch.Mismatch(manager.gameObject);
                if (mismatch != null)
                    issues.Add(new InventoryV3ValidationIssue(InventoryV3SuperItemTemplateMatch.IssueId, InventoryV3IssueSeverity.Warning,
                        $"{manager.name} was set up before Super Item: {mismatch}. Bows and some weapons won't pose or play their actions as Malbers intended.",
                        manager));
            }
            // The save checks learned recipes against the coordinator's catalog: if the workbench knows recipes that catalog
            // doesn't, learning one makes every later save fail to load.
            foreach (InventoryPersistenceCoordinator coordinator in components.OfType<InventoryPersistenceCoordinator>())
            {
                InventoryWorkbench bench = coordinator.GetComponent<InventoryWorkbench>();
                var saves = new SerializedObject(coordinator).FindProperty("recipeCatalog")?.objectReferenceValue as InventoryRecipeCatalog;
                var crafts = bench != null ? new SerializedObject(bench).FindProperty("recipeCatalog")?.objectReferenceValue as InventoryRecipeCatalog : null;
                if (crafts != null && saves != crafts)
                    issues.Add(new InventoryV3ValidationIssue(RecipeCatalogMismatch, InventoryV3IssueSeverity.Error,
                        $"Saves check recipes against {(saves != null ? saves.name : "no catalog")}, but the workbench uses {crafts.name}. A save with a recipe learned at a station would be rejected on load.",
                        coordinator));
            }
            foreach (var bridge in components.OfType<MalbersAnimations.InventorySystem.V3.Integrations.MalbersInventoryPlayerBridge>())
                if (bridge.GetComponent<SuperItemManager>() == null)
                    issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-SUPERITEM-003", InventoryV3IssueSeverity.Recommendation,
                        $"{bridge.name} uses the Weapon Manager. Weapons equip, but bows and ammo from the bag need a Super Item character (for example Animal Controller's Human Player (Super Item)).",
                        bridge));
            // Bows raise the rig's aim camera themselves; a single third-person camera has none, so the shot lands off the crosshair.
            if (components.OfType<SuperItemManager>().Any() && InventoryV3CameraRig.NeedsRig(scene))
                issues.Add(new InventoryV3ValidationIssue(InventoryV3CameraRig.IssueId, InventoryV3IssueSeverity.Warning,
                    "The scene's camera has no aim camera, so bows aim off the crosshair. Use the Malbers camera rig (Cameras CM3), which replaces the scene's cameras.",
                    components.FirstOrDefault(value => value != null && value.GetType().Name == "CinemachineBrain")));
            if (components.OfType<PouchManager>().Any() && !components.OfType<MalbersPouchBridge>().Any())
                issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-POUCH-001", InventoryV3IssueSeverity.Warning,
                    "A Pouch Manager is present, but no Inventory V3 Pouch Bridge is configured.",
                    components.OfType<PouchManager>().First()));
            foreach (var effects in components.OfType<MalbersAnimations.InventorySystem.V3.Integrations.MalbersEnchantmentEffects>())
                AddSpellDiagnostics(effects, issues);
            if (string.Equals(scene.name, "InventoryV3Demo", StringComparison.Ordinal) &&
                !components.OfType<MalbersSuperItemPickupBridge>().Any())
                issues.Add(new InventoryV3ValidationIssue("INV3-DEMO-SUPERITEM-PICKUP-001",
                    InventoryV3IssueSeverity.Recommendation,
                    "The Inventory V3 demo has no configured Super Item pickup example.",
                    components.OfType<InventoryV3Controller>().First()));
        }

        // Spell enchantments need nothing set up, but some moments depend on the character: swings need attack animations that
        // open a hit window (Malbers' Attack Trigger behaviour), and combo finishers need a Combo Manager.
        private static void AddSpellDiagnostics(MalbersAnimations.InventorySystem.V3.Integrations.MalbersEnchantmentEffects effects,
            List<InventoryV3ValidationIssue> issues)
        {
            var catalog = new SerializedObject(effects).FindProperty("catalog")?.objectReferenceValue as InventoryModificationCatalog;
            if (catalog == null) return;
            var whens = new HashSet<InventorySpellWhen>(catalog.Enchantments.Where(value => value != null && value.HasSpell).Select(value => value.Spell.when));
            if (whens.Count == 0) return;
            bool swings = whens.Contains(InventorySpellWhen.OnSwing) || whens.Contains(InventorySpellWhen.OnChargedAttack) || whens.Contains(InventorySpellWhen.OnComboFinisher);
            var animal = effects.GetComponentInParent<MalbersAnimations.Controller.MAnimal>();
            Animator animator = animal != null && animal.Anim != null ? animal.Anim : effects.GetComponentInChildren<Animator>(true);
            if (swings && AttackWindows(animator) == 0)
                issues.Add(new InventoryV3ValidationIssue("INV3-SPELL-001", InventoryV3IssueSeverity.Warning,
                    $"{effects.name}'s animations never open a hit window (no Attack Trigger behaviour), so On swing, charged-attack and combo spells never cast. " +
                    "Add Malbers' Attack Trigger behaviour to the attack states, or call Malbers Enchantment Effects > HandleSwing from your attack code.", effects));
            if (whens.Contains(InventorySpellWhen.OnComboFinisher) && (animal == null || animal.GetComponentInChildren<MalbersAnimations.Controller.ComboManager>(true) == null))
                issues.Add(new InventoryV3ValidationIssue("INV3-SPELL-002", InventoryV3IssueSeverity.Recommendation,
                    $"{effects.name} has no Combo Manager, so combo-finisher spells (Earthsplitter, Tempest) never cast. Every other spell works.", effects));
        }

        // Attack states that open a hit window, in the character's Animator Controller.
        private static int AttackWindows(Animator animator)
        {
            if (animator == null) return 0;
            var controller = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            if (controller == null && animator.runtimeAnimatorController is AnimatorOverrideController overrides)
                controller = overrides.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            if (controller == null) return -1; // can't tell: don't warn
            int count = 0;
            var machines = new Stack<UnityEditor.Animations.AnimatorStateMachine>();
            foreach (UnityEditor.Animations.AnimatorControllerLayer layer in controller.layers) machines.Push(layer.stateMachine);
            while (machines.Count > 0)
            {
                UnityEditor.Animations.AnimatorStateMachine machine = machines.Pop();
                foreach (UnityEditor.Animations.ChildAnimatorState state in machine.states)
                    foreach (StateMachineBehaviour behaviour in state.state.behaviours)
                        if (behaviour != null && behaviour.GetType().Name.StartsWith("AttackTrigger", StringComparison.Ordinal)) count++;
                foreach (UnityEditor.Animations.ChildAnimatorStateMachine child in machine.stateMachines) machines.Push(child.stateMachine);
            }
            return count;
        }

        public static void Invalidate()
        {
            cached = null;
            cachedRevision = -1;
            cachedContentIssues = null;
            cachedContentRevision = -1;
        }

        public static IReadOnlyList<UnityEngine.Object> FindContent(InventoryV3ContentKind kind, string search = null)
        {
            IEnumerable<Type> types = ContentTypes(kind);
            var found = new Dictionary<int, UnityEngine.Object>();
            foreach (Type type in types)
            {
                foreach (string guid in AssetDatabase.FindAssets($"t:{type.Name}"))
                {
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null && type.IsInstanceOfType(asset)) found[asset.GetEntityId().GetHashCode()] = asset;
                }
            }
            return found.Values
                .Where(asset => string.IsNullOrWhiteSpace(search) || asset.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(asset => asset.GetType().Name, StringComparer.Ordinal)
                .ThenBy(asset => asset.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        public static ScriptableObject CreateContent(InventoryV3ContentKind kind, string folder = null)
        {
            Type type = CreatableType(kind);
            if (type == null) return null;
            string targetFolder = ResolveFolder(folder);
            if (!AssetDatabase.IsValidFolder(targetFolder)) return null;
            ScriptableObject asset = ScriptableObject.CreateInstance(type);
            string label = ObjectNames.NicifyVariableName(type.Name.Replace("Inventory", string.Empty).Replace("Definition", string.Empty));
            asset.name = "New " + label;
            SerializedObject serialized = new SerializedObject(asset);
            string stableId = Guid.NewGuid().ToString("N");
            foreach (string id in new[] { "itemId", "recipeId", "currencyId", "vendorId", "tableId", "slotId",
                         "stationTypeId", "socketableId", "runeWordId", "enchantmentId", "effectId" })
            {
                SerializedProperty property = serialized.FindProperty(id);
                if (property != null) { property.stringValue = stableId; break; }
            }
            SerializedProperty display = serialized.FindProperty("displayName");
            if (display != null) display.stringValue = asset.name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{targetFolder}/{asset.name}.asset");
            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(asset, "Create Inventory V3 content");
            AssetDatabase.SaveAssets();
            InventoryV3ProjectScanner.Invalidate();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            return asset;
        }

        private static string ResolveFolder(string requested)
        {
            if (!string.IsNullOrWhiteSpace(requested) && AssetDatabase.IsValidFolder(requested)) return requested;
            string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!string.IsNullOrWhiteSpace(selected) && AssetDatabase.IsValidFolder(selected)) return selected;
            return InventoryV3PackagePaths.Combine("Data");
        }

        private static Type CreatableType(InventoryV3ContentKind kind)
        {
            switch (kind)
            {
                case InventoryV3ContentKind.Items: return typeof(InventoryItemDefinition);
                case InventoryV3ContentKind.Recipes: return typeof(InventoryRecipeDefinition);
                case InventoryV3ContentKind.Currencies: return typeof(InventoryCurrencyDefinition);
                case InventoryV3ContentKind.Vendors: return typeof(InventoryVendorDefinition);
                case InventoryV3ContentKind.LootTables: return typeof(InventoryLootTable);
                case InventoryV3ContentKind.Catalogs: return typeof(InventoryItemCatalog);
                case InventoryV3ContentKind.CapacityProfiles: return typeof(InventoryCapacityProfile);
                case InventoryV3ContentKind.EquipmentProfiles: return typeof(InventoryEquipmentProfile);
                case InventoryV3ContentKind.EquipmentSlots: return typeof(InventoryEquipmentSlotDefinition);
                case InventoryV3ContentKind.StationTypes: return typeof(InventoryStationType);
                case InventoryV3ContentKind.Socketables: return typeof(InventorySocketableDefinition);
                case InventoryV3ContentKind.RuneWords: return typeof(InventoryRuneWordDefinition);
                case InventoryV3ContentKind.Enchantments: return typeof(InventoryEnchantmentDefinition);
                case InventoryV3ContentKind.ModificationCatalogs: return typeof(InventoryModificationCatalog);
                case InventoryV3ContentKind.StatusEffects: return typeof(InventoryStatusEffectDefinition);
                case InventoryV3ContentKind.StatusEffectCatalogs: return typeof(InventoryStatusEffectCatalog);
                case InventoryV3ContentKind.StatusReactions: return typeof(InventoryStatusReaction);
                default: return null;
            }
        }

        private static IEnumerable<Type> ContentTypes(InventoryV3ContentKind kind)
        {
            if (kind == InventoryV3ContentKind.All)
                return Enum.GetValues(typeof(InventoryV3ContentKind)).Cast<InventoryV3ContentKind>()
                    .Where(value => value != InventoryV3ContentKind.All).SelectMany(ContentTypes).Distinct();
            if (kind == InventoryV3ContentKind.ItemActions)
                return TypeCache.GetTypesDerivedFrom<InventoryItemAction>().Where(type => !type.IsAbstract);
            if (kind == InventoryV3ContentKind.Catalogs) return new[] { typeof(InventoryItemCatalog), typeof(InventoryRecipeCatalog) };
            if (kind == InventoryV3ContentKind.WorkbenchProfiles)
                return new[] { typeof(InventorySalvageProfile), typeof(InventoryRepairProfile), typeof(InventoryEnhancementProfile) };
            Type one = CreatableType(kind);
            return one == null ? Array.Empty<Type>() : new[] { one };
        }

        private static string IssueKey(InventoryV3ValidationIssue issue) =>
            $"{issue.Id}|{issue.Context?.GetEntityId().GetHashCode() ?? 0}|{issue.Message}";
    }

    public sealed class InventoryV3SaveMetadata
    {
        public string Path { get; internal set; }
        public bool Exists { get; internal set; }
        public bool IsEncrypted { get; internal set; }
        public bool IsReadable { get; internal set; }
        public bool CommitIsComplete { get; internal set; }
        public long Bytes { get; internal set; }
        public DateTime? LastWriteUtc { get; internal set; }
        public int SchemaVersion { get; internal set; }
        public DateTime? SnapshotUtc { get; internal set; }
        public int PlayerOccupiedSlots { get; internal set; }
        public int ChestCount { get; internal set; }
        public int AccountCount { get; internal set; }
        public int VendorCount { get; internal set; }
        public int LootBagCount { get; internal set; }
        public bool TemporaryExists { get; internal set; }
        public bool BackupExists { get; internal set; }
        public string Message { get; internal set; }
    }

    public static class InventoryV3SaveMetadataService
    {
        private const long MaximumInspectionBytes = 8L * 1024L * 1024L;
        private static readonly byte[] EncryptedHeader = Encoding.ASCII.GetBytes("MIV3E1");

        public static InventoryV3SaveMetadata Inspect(InventoryPersistenceCoordinator coordinator)
        {
            if (coordinator == null) return new InventoryV3SaveMetadata { Message = "Select the scene's persistence coordinator." };
            SerializedObject serialized = new SerializedObject(coordinator);
            string fileName = serialized.FindProperty("saveFileName")?.stringValue;
            string path = System.IO.Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", fileName ?? string.Empty);
            bool expectedEncrypted = (serialized.FindProperty("protection")?.enumValueIndex ?? 0) == (int)InventorySaveProtection.AuthenticatedPassphrase;
            return InspectPath(path, expectedEncrypted);
        }

        public static InventoryV3SaveMetadata InspectPath(string path, bool expectedEncrypted)
        {
            var result = new InventoryV3SaveMetadata { Path = path ?? string.Empty, Message = "No save exists at the configured path." };
            if (string.IsNullOrWhiteSpace(path)) return result;
            result.TemporaryExists = File.Exists(path + ".tmp");
            result.BackupExists = File.Exists(path + ".bak");
            if (!File.Exists(path)) return result;
            result.Exists = true;
            try
            {
                var info = new FileInfo(path);
                result.Bytes = info.Length;
                result.LastWriteUtc = info.LastWriteTimeUtc;
                if (info.Length > MaximumInspectionBytes)
                {
                    result.Message = "Save exceeds the 8 MB read-only inspection limit.";
                    return result;
                }
                string text = File.ReadAllText(path);
                result.IsEncrypted = IsEncryptedPayload(text);
                if (result.IsEncrypted || expectedEncrypted)
                {
                    result.IsReadable = result.IsEncrypted;
                    result.Message = result.IsEncrypted
                        ? "Authenticated encrypted save detected. Contents were not decrypted and no key was requested."
                        : "Protection is configured, but this file does not contain an Inventory V3 encrypted header.";
                    return result;
                }
                InventoryWorldSnapshot snapshot = JsonUtility.FromJson<InventoryWorldSnapshot>(text);
                if (snapshot == null) throw new InvalidDataException("JSON did not contain an Inventory V3 world snapshot.");
                result.IsReadable = true;
                result.SchemaVersion = snapshot.schemaVersion;
                result.CommitIsComplete = !string.IsNullOrWhiteSpace(snapshot.transactionId) && snapshot.transactionId == snapshot.commitMarker;
                if (snapshot.utcTicks > 0) result.SnapshotUtc = new DateTime(snapshot.utcTicks, DateTimeKind.Utc);
                result.PlayerOccupiedSlots = snapshot.player?.slots?.Count ?? 0;
                result.ChestCount = snapshot.chests?.Count ?? 0;
                result.AccountCount = snapshot.accounts?.Count ?? 0;
                result.VendorCount = snapshot.vendors?.Count ?? 0;
                result.LootBagCount = snapshot.lootBags?.Count ?? 0;
                result.Message = result.CommitIsComplete ? "Readable committed Inventory V3 world snapshot." : "Snapshot is incomplete or its commit marker does not match.";
            }
            catch (Exception exception)
            {
                result.Message = "Read-only inspection failed: " + exception.Message;
            }
            return result;
        }

        private static bool IsEncryptedPayload(string text)
        {
            try
            {
                byte[] payload = Convert.FromBase64String(text);
                return payload.Length >= EncryptedHeader.Length && EncryptedHeader.SequenceEqual(payload.Take(EncryptedHeader.Length));
            }
            catch (FormatException) { return false; }
        }
    }

    public sealed class InventoryV3ReleaseReadiness
    {
        public bool ActiveSceneInBuild { get; internal set; }
        public bool TemplatePresent { get; internal set; }
        public bool QuestForgeConsistent { get; internal set; }
        public int EnabledSceneCount { get; internal set; }
        public int HealthScore { get; internal set; }
        public int BlockingErrors { get; internal set; }
        public string BuildTarget { get; internal set; }
        public bool IsReady => ActiveSceneInBuild && TemplatePresent && QuestForgeConsistent && BlockingErrors == 0;
    }

    public static class InventoryV3ReleaseReadinessService
    {
        public static InventoryV3ReleaseReadiness Evaluate(InventoryV3ProjectAuditSnapshot audit)
        {
            string activePath = SceneManager.GetActiveScene().path;
            bool qfInstalled = InventoryQuestForgeIntegrationMenu.IsInstalled;
            bool qfEnabled = InventoryQuestForgeIntegrationMenu.IsEnabled;
            return new InventoryV3ReleaseReadiness
            {
                ActiveSceneInBuild = !string.IsNullOrWhiteSpace(activePath) && EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == activePath),
                EnabledSceneCount = EditorBuildSettings.scenes.Count(scene => scene.enabled),
                TemplatePresent = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3ProductionUISetupPlanner.CreationTemplatePath) != null,
                QuestForgeConsistent = !qfEnabled || qfInstalled,
                HealthScore = audit?.Result.HealthScore ?? 0,
                BlockingErrors = audit?.Result.ErrorCount ?? 1,
                BuildTarget = EditorUserBuildSettings.activeBuildTarget.ToString()
            };
        }
    }

    public static class InventoryV3SupportReportService
    {
        public static string BuildMarkdown(InventoryV3ProjectAuditSnapshot audit, InventoryV3SaveMetadata save = null)
        {
            if (audit == null) throw new ArgumentNullException(nameof(audit));
            InventoryV3ReleaseReadiness release = InventoryV3ReleaseReadinessService.Evaluate(audit);
            var text = new StringBuilder();
            text.AppendLine("# Inventory V3 Project Health Report").AppendLine();
            text.AppendLine($"- Generated (UTC): {DateTime.UtcNow:O}");
            text.AppendLine($"- Unity: {Application.unityVersion}");
            text.AppendLine($"- Active scene: {Escape(SceneManager.GetActiveScene().path)}");
            text.AppendLine($"- Build target: {release.BuildTarget}");
            text.AppendLine($"- Health score: {audit.Result.HealthScore}/100");
            text.AppendLine($"- Result: {(release.IsReady ? "Ready for release validation" : "Needs review")}");
            text.AppendLine($"- Scan: {audit.AssetsChecked} assets, {audit.SceneObjectsChecked} scene components{(audit.WasCancelled ? " (cancelled)" : string.Empty)}").AppendLine();
            text.AppendLine("## Project summary").AppendLine();
            text.AppendLine("| Items | Recipes | Currencies | Vendors | Loot tables | Controllers | Persistence owners |");
            text.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
            InventoryV3ProjectSnapshot p = audit.Project;
            text.AppendLine($"| {p.Items.Count} | {p.RecipeCount} | {p.CurrencyCount} | {p.VendorCount} | {p.LootTableCount} | {p.Controllers.Count} | {p.PersistenceCoordinatorCount} |").AppendLine();
            text.AppendLine("## Release readiness").AppendLine();
            text.AppendLine($"- Active scene enabled in Build Settings: {Yes(release.ActiveSceneInBuild)}");
            text.AppendLine($"- Production UI template present: {Yes(release.TemplatePresent)}");
            text.AppendLine($"- QuestForge package/symbol consistent: {Yes(release.QuestForgeConsistent)}");
            text.AppendLine($"- Enabled build scenes: {release.EnabledSceneCount}").AppendLine();
            if (save != null)
            {
                text.AppendLine("## Save metadata").AppendLine();
                text.AppendLine($"- Path: `{Escape(save.Path)}`");
                text.AppendLine($"- Exists: {Yes(save.Exists)}");
                text.AppendLine($"- Encrypted: {Yes(save.IsEncrypted)}");
                text.AppendLine($"- Schema: {save.SchemaVersion}");
                text.AppendLine($"- Commit complete: {Yes(save.CommitIsComplete)}");
                text.AppendLine($"- Temporary/backup present: {Yes(save.TemporaryExists || save.BackupExists)}").AppendLine();
            }
            text.AppendLine("## Findings").AppendLine();
            if (audit.Result.Issues.Count == 0) text.AppendLine("No findings.");
            else
            {
                text.AppendLine("| Severity | ID | Context | Finding |").AppendLine("|---|---|---|---|");
                foreach (InventoryV3ValidationIssue issue in audit.Result.Issues)
                    text.AppendLine($"| {issue.Severity} | {Escape(issue.Id)} | {Escape(Context(issue.Context))} | {Escape(issue.Message)} |");
            }
            return text.ToString();
        }

        public static void ExportWithDialog(InventoryV3ProjectAuditSnapshot audit, InventoryV3SaveMetadata save = null)
        {
            string path = EditorUtility.SaveFilePanel("Export Inventory V3 health report", Application.dataPath, "InventoryV3-Health-Report", "md");
            if (string.IsNullOrWhiteSpace(path)) return;
            File.WriteAllText(path, BuildMarkdown(audit, save), new UTF8Encoding(false));
            EditorUtility.RevealInFinder(path);
        }

        public static void Write(string path, InventoryV3ProjectAuditSnapshot audit, InventoryV3SaveMetadata save = null) =>
            File.WriteAllText(path, BuildMarkdown(audit, save), new UTF8Encoding(false));

        private static string Context(UnityEngine.Object value)
        {
            if (value == null) return "Project";
            string path = AssetDatabase.GetAssetPath(value);
            if (!string.IsNullOrWhiteSpace(path)) return path;
            if (value is Component component) return component.gameObject.scene.name + ":" + component.gameObject.name;
            if (value is GameObject gameObject) return gameObject.scene.name + ":" + gameObject.name;
            return value.name;
        }
        private static string Yes(bool value) => value ? "Yes" : "No";
        private static string Escape(string value) => (value ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
