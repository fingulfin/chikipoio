using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryHelperEditorTests
    {
        private string temporaryDirectory;
        private string temporaryAssetFolder;

        [SetUp]
        public void SetUp()
        {
            StageUtility.GoToMainStage();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            temporaryDirectory = Path.Combine(Path.GetTempPath(), "InventoryV3HelperTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryDirectory);
            temporaryAssetFolder = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/Helper-" + Guid.NewGuid().ToString("N");
            InventoryV3ProjectScanner.Invalidate();
        }

        [TearDown]
        public void TearDown()
        {
            StageUtility.GoToMainStage();
            if (AssetDatabase.IsValidFolder(temporaryAssetFolder)) AssetDatabase.DeleteAsset(temporaryAssetFolder);
            if (Directory.Exists(temporaryDirectory)) Directory.Delete(temporaryDirectory, true);
            InventoryV3ProjectScanner.Invalidate();
            Undo.ClearAll();
        }

        [Test]
        public void FullAudit_IsReadOnlyCachedAndInvalidatedWithTheProjectScanner()
        {
            var controller = new GameObject("Core").AddComponent<InventoryV3Controller>();
            string before = EditorJsonUtility.ToJson(controller);
            bool dirtyBefore = controller.gameObject.scene.isDirty;
            InventoryV3ProjectAuditSnapshot first = InventoryV3ProjectAuditService.Scan(true);
            InventoryV3ProjectAuditSnapshot second = InventoryV3ProjectAuditService.Scan();
            Assert.That(second, Is.SameAs(first));
            Assert.That(EditorJsonUtility.ToJson(controller), Is.EqualTo(before));
            Assert.That(controller.gameObject.scene.isDirty, Is.EqualTo(dirtyBefore));
            InventoryV3ProjectScanner.Invalidate();
            Assert.That(InventoryV3ProjectAuditService.HasCachedSnapshot, Is.False);
            UnityEngine.Object.DestroyImmediate(controller.gameObject);
        }

        [Test]
        public void ContentCreation_GeneratesAStableIdentityInTheRequestedFolder()
        {
            string parent = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests";
            AssetDatabase.CreateFolder(parent, Path.GetFileName(temporaryAssetFolder));
            var item = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.Items, temporaryAssetFolder) as InventoryItemDefinition;
            Assert.That(item, Is.Not.Null);
            Assert.That(item.ItemId, Is.Not.Empty);
            Assert.That(AssetDatabase.GetAssetPath(item), Does.StartWith(temporaryAssetFolder));
            Assert.That(InventoryV3ContentValidationService.Validate(item).Issues,
                Has.None.Matches<InventoryV3ValidationIssue>(issue => issue.Id == InventoryV3ContentValidationService.MissingStableId));
        }

        [Test]
        public void WorkbenchContent_CanBeCreatedAndBrowsedFromTheHelper()
        {
            string parent = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests";
            AssetDatabase.CreateFolder(parent, Path.GetFileName(temporaryAssetFolder));
            var station = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.StationTypes, temporaryAssetFolder) as InventoryStationType;
            var gem = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.Socketables, temporaryAssetFolder) as InventorySocketableDefinition;
            var word = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.RuneWords, temporaryAssetFolder) as InventoryRuneWordDefinition;
            var enchantment = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.Enchantments, temporaryAssetFolder) as InventoryEnchantmentDefinition;
            var catalog = InventoryV3ProjectAuditService.CreateContent(InventoryV3ContentKind.ModificationCatalogs, temporaryAssetFolder) as InventoryModificationCatalog;

            Assert.That(station, Is.Not.Null);
            Assert.That(station.StationTypeId, Is.Not.Empty, "Stable identities are generated immediately.");
            Assert.That(gem.SocketableId, Is.Not.Empty);
            Assert.That(word.RuneWordId, Is.Not.Empty);
            Assert.That(enchantment.EnchantmentId, Is.Not.Empty);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.WorkbenchProfiles, string.Empty)
                .Any(value => value is InventoryEnhancementProfile), Is.True, "The demo enhancement profile is browsable.");
        }

        [Test]
        public void DemoWorkbenchContent_ValidatesWithoutErrors()
        {
            int checkedAssets = 0;
            foreach (InventoryV3ContentKind kind in new[]
                     {
                         InventoryV3ContentKind.StationTypes, InventoryV3ContentKind.Socketables, InventoryV3ContentKind.RuneWords,
                         InventoryV3ContentKind.Enchantments, InventoryV3ContentKind.ModificationCatalogs
                     })
            {
                foreach (UnityEngine.Object asset in InventoryV3ProjectAuditService.FindContent(kind, string.Empty))
                {
                    checkedAssets++;
                    string[] errors = InventoryV3ContentValidationService.Validate(asset).Issues
                        .Where(issue => issue.Severity == InventoryV3IssueSeverity.Error).Select(issue => issue.Message).ToArray();
                    Assert.That(errors, Is.Empty, $"{asset.name}: {string.Join("; ", errors)}");
                }
            }

            Assert.That(checkedAssets, Is.GreaterThanOrEqualTo(15), "Stations, gems, runes, rune words, enchantments, and the catalog.");
            var broken = ScriptableObject.CreateInstance<InventoryRuneWordDefinition>();
            try
            {
                Assert.That(InventoryV3ContentValidationService.Validate(broken).Issues.Any(issue => issue.Severity == InventoryV3IssueSeverity.Error),
                    Is.True, "A rune word without an ID or runes is an error.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(broken);
            }
        }

        [Test]
        public void StatusEffectLibrary_IsBrowsableCompleteAndValid()
        {
            var effects = InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.StatusEffects, string.Empty)
                .OfType<InventoryStatusEffectDefinition>().ToArray();
            var catalog = InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.StatusEffectCatalogs, string.Empty)
                .OfType<InventoryStatusEffectCatalog>().FirstOrDefault();
            Assert.That(catalog, Is.Not.Null, "The shipped status effect catalog is browsable.");
            foreach (InventoryStatusEffectPreset preset in Enum.GetValues(typeof(InventoryStatusEffectPreset)))
            {
                InventoryStatusEffectDefinition shipped = effects.FirstOrDefault(effect => effect.EffectId == InventoryStatusEffectPresets.Id(preset));
                Assert.That(shipped, Is.Not.Null, $"{preset} ships as an asset.");
                Assert.That(catalog.Contains(shipped), Is.True, $"{preset} is in the catalog.");
                var issues = InventoryV3ContentValidationService.Validate(shipped).Issues;
                Assert.That(issues, Is.Empty, $"{preset}: {string.Join("; ", issues.Select(issue => issue.Message))}");
            }
            Assert.That(InventoryV3ContentValidationService.Validate(catalog).Issues.Where(issue => issue.Severity == InventoryV3IssueSeverity.Error), Is.Empty);

            var blank = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            try
            {
                Assert.That(InventoryV3ContentValidationService.Validate(blank).Issues.Any(issue => issue.Message.Contains("changes nothing")), Is.True,
                    "An effect with no modifiers is flagged.");
                item.SetStatusEffects(new[] { new InventoryStatusEffectApplication(null) }, null, null);
                Assert.That(InventoryV3ContentValidationService.Validate(item).Issues.Any(issue =>
                    issue.Severity == InventoryV3IssueSeverity.Error && issue.Message.Contains("no status effect")), Is.True,
                    "An on-hit entry without an effect is an error.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(blank);
                UnityEngine.Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void SaveMetadata_ReportsCommittedPlainWorldWithoutChangingTheFile()
        {
            string path = Path.Combine(temporaryDirectory, "world.json");
            var snapshot = new InventoryWorldSnapshot
            {
                schemaVersion = InventoryPersistenceCoordinator.CurrentSchemaVersion,
                transactionId = "transaction",
                commitMarker = "transaction",
                utcTicks = new DateTime(2026, 9, 11, 8, 0, 0, DateTimeKind.Utc).Ticks,
                player = new InventorySaveData(),
                loadout = new InventoryLoadoutSaveData()
            };
            snapshot.player.slots.Add(new InventorySlotSaveData { slotIndex = 0, itemId = "test", quantity = 2 });
            File.WriteAllText(path, JsonUtility.ToJson(snapshot, true));
            byte[] before = File.ReadAllBytes(path);
            InventoryV3SaveMetadata metadata = InventoryV3SaveMetadataService.InspectPath(path, false);
            Assert.That(metadata.Exists, Is.True);
            Assert.That(metadata.IsReadable, Is.True);
            Assert.That(metadata.IsEncrypted, Is.False);
            Assert.That(metadata.CommitIsComplete, Is.True);
            Assert.That(metadata.PlayerOccupiedSlots, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }

        [Test]
        public void SaveMetadata_RecognizesEncryptedPayloadWithoutAKeyOrDecryption()
        {
            string path = Path.Combine(temporaryDirectory, "protected.json");
            InventoryEncryptedJsonFile.WriteAllText(path, "{\"secret\":true}", "test-passphrase");
            byte[] before = File.ReadAllBytes(path);
            InventoryV3SaveMetadata metadata = InventoryV3SaveMetadataService.InspectPath(path, true);
            Assert.That(metadata.Exists, Is.True);
            Assert.That(metadata.IsEncrypted, Is.True);
            Assert.That(metadata.IsReadable, Is.True);
            Assert.That(metadata.Message, Does.Contain("not decrypted").IgnoreCase);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }

        [Test]
        public void SaveMetadata_ReportsRecoveryFilesAndCorruptJsonWithoutThrowing()
        {
            string path = Path.Combine(temporaryDirectory, "broken.json");
            File.WriteAllText(path, "not-json");
            File.WriteAllText(path + ".tmp", "recovery");
            InventoryV3SaveMetadata metadata = InventoryV3SaveMetadataService.InspectPath(path, false);
            Assert.That(metadata.Exists, Is.True);
            Assert.That(metadata.IsReadable, Is.False);
            Assert.That(metadata.TemporaryExists, Is.True);
            Assert.That(metadata.Message, Does.Contain("failed").IgnoreCase);
        }

        [Test]
        public void SupportReport_IsRepeatableSupportReadableAndExplicitlyWritable()
        {
            InventoryV3ProjectAuditSnapshot audit = InventoryV3ProjectAuditService.Scan(true);
            string markdown = InventoryV3SupportReportService.BuildMarkdown(audit);
            Assert.That(markdown, Does.Contain("# Inventory V3 Project Health Report"));
            Assert.That(markdown, Does.Contain("## Release readiness"));
            Assert.That(markdown, Does.Contain("## Findings"));
            string path = Path.Combine(temporaryDirectory, "report.md");
            InventoryV3SupportReportService.Write(path, audit);
            Assert.That(File.ReadAllText(path), Is.EqualTo(markdown).Or.Contains("# Inventory V3 Project Health Report"));
        }

        [Test]
        public void ReleaseReadiness_ReportsUnsavedSceneInsteadOfGuessingAReleasePass()
        {
            InventoryV3ProjectAuditSnapshot audit = InventoryV3ProjectAuditService.Scan(true);
            InventoryV3ReleaseReadiness release = InventoryV3ReleaseReadinessService.Evaluate(audit);
            Assert.That(SceneManager.GetActiveScene().path, Is.Empty);
            Assert.That(release.ActiveSceneInBuild, Is.False);
            Assert.That(release.IsReady, Is.False);
            Assert.That(release.TemplatePresent, Is.True);
        }

        [Test]
        public void EveryHelperPage_RendersWithoutMutationOrException()
        {
            InventoryV3HelperWindow.Open();
            InventoryV3HelperWindow window = EditorWindow.GetWindow<InventoryV3HelperWindow>();
            try
            {
                if (window.Frame == null) window.CreateGUI();
                InventoryV3HelperFrame frame = window.Frame;
                Assert.That(frame, Is.Not.Null);
                Assert.That(frame.Pages.Select(page => page.Id), Is.EqualTo(new[]
                    { "home", "create", "library", "scene", "screens", "controls", "health", "playtest", "saves", "v3-check", "tools", "bug" }));
                foreach (InventoryV3HelperPage page in frame.Pages)
                {
                    Assert.DoesNotThrow(() => frame.Select(page.Id), page.Id);
                    Assert.That(page.Root.contentContainer.childCount, Is.GreaterThan(1), page.Id + " draws something.");
                }
                frame.RefreshNow();
                Assert.That(SceneManager.GetActiveScene().isDirty, Is.False, "Looking at the Helper never changes the scene.");
            }
            finally { window.Close(); }
        }
    }
}
