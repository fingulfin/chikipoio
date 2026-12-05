using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Upgrade popups: the report built around each enhance, enchant and socket outcome matches what the services did,
    /// the feed only shows what the theme allows, the modal queue keeps one modal at a time, and the view fills each block.
    /// </summary>
    public sealed class InventoryUpgradePopupTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly InventoryEnhancementService enhancement = new InventoryEnhancementService();
        private readonly InventoryEnchantingService enchanting = new InventoryEnchantingService();
        private readonly InventorySocketingService socketing = new InventorySocketingService();
        private InventoryItemDefinition sword, ore, charm, dust, elItem, ithItem, rubyItem;
        private InventoryCurrencyDefinition gold;
        private InventoryEnchantmentDefinition frost, ember;
        private InventorySocketableDefinition el, ith, ruby;
        private InventoryRuneWordDefinition steel;
        private InventoryStationType table;
        private InventoryModificationCatalog catalog;

        [SetUp]
        public void SetUp()
        {
            sword = Item("sword", InventoryItemCategory.Weapon, false);
            sword.EditorSetWorkbenchRules(enhance: true, maxLevel: 10, sockets: 2, runeSlots: 2, enchant: true,
                stats: InventoryStatBlock.Of("Strength", 10f));
            ore = Item("ore", InventoryItemCategory.Resource, true);
            charm = Item("charm", InventoryItemCategory.Resource, true);
            dust = Item("dust", InventoryItemCategory.Resource, true);
            elItem = Item("el", InventoryItemCategory.Resource, true);
            ithItem = Item("ith", InventoryItemCategory.Resource, true);
            rubyItem = Item("ruby", InventoryItemCategory.Resource, true);
            gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100000, 1f);
            table = Track(ScriptableObject.CreateInstance<InventoryStationType>());
            table.EditorSetData("table", "Table", InventoryStationTabs.Enchant);
            frost = Enchantment("frost", "Frostbite", InventoryStatBlock.Of("Strength", 5f));
            ember = Enchantment("ember", "Ember", InventoryStatBlock.Of("Strength", 3f));
            el = Socketable("rune.el", InventorySocketableKind.Rune, elItem, InventoryStatBlock.Of("Light", 1f));
            ith = Socketable("rune.ith", InventorySocketableKind.Rune, ithItem, InventoryStatBlock.Of("Speed", 1f));
            ruby = Socketable("gem.ruby", InventorySocketableKind.Gem, rubyItem, InventoryStatBlock.Of("Fire", 4f));
            steel = Track(ScriptableObject.CreateInstance<InventoryRuneWordDefinition>());
            steel.EditorSetData("word.steel", "Steel", new[] { el, ith }, InventoryStatBlock.Of("Strength", 3f), new[] { sword.EquipmentSlotId });
            catalog = Track(ScriptableObject.CreateInstance<InventoryModificationCatalog>());
            catalog.EditorSetSockets(new[] { el, ith, ruby }, new[] { steel }, gold, 25);
            catalog.EditorSetEnchantments(new[] { frost, ember });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        // ─── Reports: enhance ───────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void Enhance_Success_ReportsTheNewLevelTheStatsAndTheCosts()
        {
            InventoryEnhancementProfile profile = Profile(Step(4, 1f, InventoryEnhancementFailure.Nothing));
            (InventoryContainer bag, string id) = Bag(3);
            InventoryCurrencyLedger ledger = Ledger(100);
            InventoryUpgradeReport report = Enhance(bag, profile, ledger, false, out InventoryStationOperationResult result);

            Assert.That(result.PreviousLevel, Is.EqualTo(3));
            Assert.That(report.Kind, Is.EqualTo(InventoryUpgradeKind.Enhance));
            Assert.That(report.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Upgraded));
            Assert.That(report.PreviousLevel, Is.EqualTo(3));
            Assert.That(report.ResultingLevel, Is.EqualTo(4));
            Assert.That(report.MaxLevel, Is.EqualTo(10));
            Assert.That(report.IsFailure, Is.False);
            Assert.That(report.InstanceId, Is.EqualTo(id));
            Assert.That(report.DisplayNameBefore, Is.EqualTo("sword +3"));
            Assert.That(report.DisplayNameAfter, Is.EqualTo("sword +4"));
            AssertStatsMatchTheStatService(report);
            Assert.That(report.StatLines.Single().Key, Is.EqualTo("Strength"));
            Assert.That(report.StatLines.Single().Delta, Is.GreaterThan(0f));
            Assert.That(report.Consumed.Select(cost => cost.Name), Is.EquivalentTo(new[] { "ore", "Gold" }));
            Assert.That(report.Consumed.Single(cost => cost.IsCurrency).Amount, Is.EqualTo(10));
        }

        [Test]
        public void Enhance_SoftFailure_IsAKeptFailureWithItsChanceAndNoStatChange()
        {
            InventoryEnhancementProfile profile = Profile(Step(3, 0f, InventoryEnhancementFailure.Nothing), Step(6, 0.5f, InventoryEnhancementFailure.DropOne));
            (InventoryContainer bag, _) = Bag(2);
            InventoryUpgradeReport report = Enhance(bag, profile, Ledger(100), false, out _);
            Assert.That(report.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Kept));
            Assert.That(report.IsFailure, Is.True);
            Assert.That(report.IsLoss, Is.False);
            Assert.That(report.ResultingLevel, Is.EqualTo(2));
            Assert.That(report.SuccessChance, Is.Zero);
            Assert.That(report.FirstRiskyLevel, Is.EqualTo(6), "The profile's first level that can drop.");
            Assert.That(report.StatLines, Is.Empty);
            Assert.That(report.Consumed, Is.Not.Empty, "The materials were still used.");
        }

        [Test]
        public void Enhance_DropAndCharmSave_AreReportedAsDifferentOutcomes()
        {
            InventoryEnhancementProfile profile = Profile(Step(7, 0f, InventoryEnhancementFailure.DropOne));
            (InventoryContainer bag, _) = Bag(6);
            bag.Add(charm, 1);
            InventoryUpgradeReport saved = Enhance(bag, profile, Ledger(100), true, out _);
            Assert.That(saved.Outcome, Is.EqualTo(InventoryUpgradeOutcome.ProtectedByCharm));
            Assert.That(saved.ProtectionUsed, Is.True);
            Assert.That(saved.ProtectionItem, Is.SameAs(charm));
            Assert.That(saved.Consumed.Any(cost => cost.Item == charm), Is.True, "The charm is listed as used.");
            Assert.That(saved.ResultingLevel, Is.EqualTo(6));

            InventoryUpgradeReport dropped = Enhance(bag, profile, Ledger(100), false, out _);
            Assert.That(dropped.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Dropped));
            Assert.That(dropped.IsLoss, Is.True);
            Assert.That(dropped.PreviousLevel, Is.EqualTo(6));
            Assert.That(dropped.ResultingLevel, Is.EqualTo(5));
            Assert.That(dropped.StatLines.Single().Delta, Is.LessThan(0f), "The lost level shows as a loss.");
            AssertStatsMatchTheStatService(dropped);
        }

        [Test]
        public void Enhance_Destroyed_KeepsTheSnapshotOfAnItemThatIsGone()
        {
            InventoryEnhancementProfile profile = Profile(Step(2, 0f, InventoryEnhancementFailure.Destroy));
            (InventoryContainer bag, string id) = Bag(1);
            InventoryUpgradeReport report = Enhance(bag, profile, Ledger(100), false, out _);
            Assert.That(bag.ContainsInstance(id), Is.False);
            Assert.That(report.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Destroyed));
            Assert.That(report.IsDestroyed, Is.True);
            Assert.That(report.Item, Is.SameAs(sword), "The item is still known.");
            Assert.That(report.DisplayNameBefore, Is.EqualTo("sword +1"));
            Assert.That(report.StatLines, Is.Empty);
        }

        [Test]
        public void Builder_GivesNothingForABlockedOperation()
        {
            InventoryEnhancementProfile profile = Profile(Step(1, 1f, InventoryEnhancementFailure.Nothing));
            (InventoryContainer bag, _) = Bag(0);
            InventoryCurrencyLedger poor = Ledger(1);
            InventoryItemOperationPreview preview = enhancement.Preview(bag, 0, profile, poor);
            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enhance, bag, 0, catalog, preview, profile);
            InventoryStationOperationResult result = enhancement.Execute(bag, 0, profile, poor);
            Assert.That(result.Succeeded, Is.False);
            Assert.That(capture.Complete(bag, result), Is.Null);
        }

        // ─── Reports: enchant and sockets ───────────────────────────────────────────────────────────────────────

        [Test]
        public void Enchant_FirstAndReplacing_NameTheEnchantments()
        {
            (InventoryContainer bag, string id) = Bag(0);
            InventoryCurrencyLedger ledger = Ledger(100);
            InventoryUpgradeReport first = Enchant(bag, ember, ledger, out _);
            Assert.That(first.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Enchanted));
            Assert.That(first.Enchantment, Is.SameAs(ember));
            Assert.That(first.ReplacedEnchantment, Is.Null);
            AssertStatsMatchTheStatService(first);

            InventoryUpgradeReport second = Enchant(bag, frost, ledger, out InventoryStationOperationResult result);
            Assert.That(result.ReplacedEnchantmentId, Is.EqualTo("ember"));
            Assert.That(second.Outcome, Is.EqualTo(InventoryUpgradeOutcome.ReplacedEnchantment));
            Assert.That(second.Enchantment, Is.SameAs(frost));
            Assert.That(second.ReplacedEnchantment, Is.SameAs(ember));
            Assert.That(second.ReplacedEnchantmentName, Is.EqualTo("Ember"));
            Assert.That(second.StatLines.Single().Delta, Is.EqualTo(2f).Within(0.001f), "Frostbite +5 replaces Ember +3.");

            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enchant, bag, bag.FindByInstanceId(id), catalog);
            bag.SetModifications(id, bag.GetSlot(bag.FindByInstanceId(id)).Modifications.WithoutEnchantment());
            Assert.That(capture.Complete(bag), Is.Null, "Removing an enchantment keeps its toast.");
        }

        [Test]
        public void Socket_GemRuneAndRuneWord_AreEachReportedOnce()
        {
            (InventoryContainer bag, string id) = Bag(0);
            bag.Add(rubyItem, 1);
            bag.Add(elItem, 1);
            bag.Add(ithItem, 1);
            InventoryCurrencyLedger ledger = Ledger(100);

            InventoryUpgradeReport gem = Socket(bag, new InventorySocketChoice(InventorySocketAction.SocketGem, 0, ruby), ledger);
            Assert.That(gem.Outcome, Is.EqualTo(InventoryUpgradeOutcome.GemSocketed));
            Assert.That(gem.Socketable, Is.SameAs(ruby));
            Assert.That(gem.SocketIndex, Is.Zero);
            Assert.That(gem.SocketsFilled, Is.EqualTo(1));
            Assert.That(gem.SocketsTotal, Is.EqualTo(2));
            Assert.That(gem.IsRune, Is.False);

            InventoryUpgradeReport rune = Socket(bag, new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, el), ledger);
            Assert.That(rune.Outcome, Is.EqualTo(InventoryUpgradeOutcome.RuneSocketed));
            Assert.That(rune.IsRune, Is.True);
            Assert.That(rune.SocketsFilled, Is.EqualTo(1));
            Assert.That(rune.SocketsTotal, Is.EqualTo(2), "Runes count rune slots, not gem sockets.");
            Assert.That(rune.RuneWord, Is.Null);

            InventoryUpgradeReport word = Socket(bag, new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, ith), ledger);
            Assert.That(word.Outcome, Is.EqualTo(InventoryUpgradeOutcome.RuneWordCompleted), "One report for the rune that spells the word.");
            Assert.That(word.RuneWord, Is.SameAs(steel));
            Assert.That(word.Socketable, Is.SameAs(ith));
            Assert.That(word.DisplayNameAfter, Is.EqualTo("sword · Steel"));
            AssertStatsMatchTheStatService(word);

            var remove = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Socket, bag, bag.FindByInstanceId(id), catalog);
            Assert.That(socketing.Execute(bag, bag.FindByInstanceId(id), new InventorySocketChoice(InventorySocketAction.RemoveGem, 0, ruby), catalog, ledger).Succeeded, Is.True);
            Assert.That(remove.Complete(bag), Is.Null, "Taking a gem out keeps its toast.");
        }

        [Test]
        public void ItemActionPath_ReadsTheOutcomeFromTheLevels()
        {
            (InventoryContainer bag, string id) = Bag(2);
            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enhance, bag, 0, catalog);
            bag.SetModifications(id, InventoryItemModifications.None.WithEnhancementLevel(3));
            InventoryUpgradeReport report = capture.Complete(bag);
            Assert.That(report.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Upgraded));
            Assert.That(report.ResultingLevel, Is.EqualTo(3));
            Assert.That(report.SuccessChance, Is.EqualTo(1f));

            var unchanged = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enhance, bag, 0, catalog);
            Assert.That(unchanged.Complete(bag), Is.Null, "Nothing changed, nothing to show.");
        }

        // ─── Feed, theme switches, modal queue ──────────────────────────────────────────────────────────────────

        [Test]
        public void Feed_ShowsOnlyWhatAHandlerAccepts_AndRaisesItsEvents()
        {
            var feed = new InventoryUpgradeFeed();
            var handler = new RecordingHandler();
            var published = new List<InventoryUpgradeReport>();
            feed.Published += published.Add;
            InventoryUpgradeReport report = SampleReport(InventoryUpgradeOutcome.Upgraded);
            try
            {
                Assert.That(feed.Publish(report), Is.False, "No handler: the caller toasts instead.");
                InventoryUpgradeFeed.RegisterHandler(handler);
                Assert.That(feed.WillShow(report), Is.True);
                Assert.That(feed.Publish(report), Is.True);
                Assert.That(handler.Shown, Is.EqualTo(new[] { report }));
                handler.Accept = false;
                Assert.That(feed.Publish(report), Is.False);
                Assert.That(published.Count, Is.EqualTo(3), "Published is raised whether or not it shows.");
            }
            finally
            {
                InventoryUpgradeFeed.UnregisterHandler(handler);
            }
        }

        [Test]
        public void Theme_SwitchesPerKindAndForFailures()
        {
            var theme = Track(ScriptableObject.CreateInstance<InventoryUITheme>());
            InventoryUpgradeReport upgraded = SampleReport(InventoryUpgradeOutcome.Upgraded);
            InventoryUpgradeReport failed = SampleReport(InventoryUpgradeOutcome.Kept);
            Assert.That(theme.ShowUpgradePopups, Is.True, "On by default.");
            Assert.That(theme.UpgradePopupInputLock, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(theme.UpgradePopupAutoClose, Is.Zero, "Waits for Dismiss by default.");
            Assert.That(theme.ShowsUpgradePopup(upgraded), Is.True);
            Assert.That(theme.ShowsUpgradePopup(failed), Is.True, "Failures show by default.");
            theme.SetUpgradePopupFailures(false);
            Assert.That(theme.ShowsUpgradePopup(failed), Is.False);
            Assert.That(theme.ShowsUpgradePopup(upgraded), Is.True);
            theme.SetUpgradePopupSwitch(InventoryUpgradeKind.Enhance, false);
            Assert.That(theme.ShowsUpgradePopup(upgraded), Is.False);
            Assert.That(theme.ShowsUpgradePopup(InventoryUpgradeKind.Enchant), Is.True);
            theme.SetShowUpgradePopups(false);
            Assert.That(theme.ShowsUpgradePopup(InventoryUpgradeKind.Enchant), Is.False);
        }

        [Test]
        public void ModalQueue_KeepsOneModalAtATime()
        {
            object first = new object(), second = new object();
            int released = 0;
            System.Action<InventoryUIStateCoordinator> count = _ => released++;
            InventoryModalQueue.Released += count;
            try
            {
                Assert.That(InventoryModalQueue.TryAcquire(null, first), Is.True);
                Assert.That(InventoryModalQueue.TryAcquire(null, first), Is.True, "The holder may take it again.");
                Assert.That(InventoryModalQueue.TryAcquire(null, second), Is.False);
                InventoryModalQueue.Release(null, second);
                Assert.That(InventoryModalQueue.IsHeldBy(null, first), Is.True, "Only the holder releases.");
                InventoryModalQueue.Release(null, first);
                Assert.That(released, Is.EqualTo(1));
                Assert.That(InventoryModalQueue.TryAcquire(null, second), Is.True);
            }
            finally
            {
                InventoryModalQueue.Release(null, first);
                InventoryModalQueue.Release(null, second);
                InventoryModalQueue.Released -= count;
            }
        }

        [Test]
        public void NotificationCategories_UpgradesIsAppended()
        {
            Assert.That((int)InventoryNotificationCategory.System, Is.EqualTo(9), "Existing values keep their numbers.");
            Assert.That((int)InventoryNotificationCategory.Upgrades, Is.EqualTo(10));
            var styles = Track(ScriptableObject.CreateInstance<InventoryNotificationStyles>());
            styles.ResetToDefaults();
            Assert.That(styles.Get(InventoryNotificationCategory.Upgrades), Is.Not.Null);
            Assert.That(InventoryStationWindowController.UpgradeToastKind(SampleReport(InventoryUpgradeOutcome.Kept)), Is.EqualTo(InventoryNotificationKind.Warning),
                "A failed roll is never toasted as a success.");
            Assert.That(InventoryStationWindowController.UpgradeToastKind(SampleReport(InventoryUpgradeOutcome.Destroyed)), Is.EqualTo(InventoryNotificationKind.Error));
            Assert.That(InventoryStationWindowController.UpgradeToastKind(SampleReport(InventoryUpgradeOutcome.Upgraded)), Is.EqualTo(InventoryNotificationKind.Success));
        }

        // ─── View ───────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void View_ShowsOneBlockPerKind_WithThemeRoles()
        {
            var theme = Track(ScriptableObject.CreateInstance<InventoryUITheme>());
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            created.Add(canvas);
            InventoryUpgradePopupView view = InventoryUpgradePopupView.Build((RectTransform)canvas.transform, theme);
            Assert.That(view.IsOpen, Is.False, "It starts hidden.");

            InventoryEnhancementProfile profile = Profile(Step(4, 1f, InventoryEnhancementFailure.Nothing), Step(5, 0f, InventoryEnhancementFailure.DropOne));
            (InventoryContainer bag, _) = Bag(3);
            InventoryUpgradeReport up = Enhance(bag, profile, Ledger(100), false, out _);
            view.Bind(up, 1, 1);
            Assert.That(view.IsOpen, Is.True);
            Assert.That(view.eyebrow.text, Is.EqualTo("ENHANCED"));
            Assert.That(view.badgeText.text, Is.EqualTo("+4"));
            Assert.That(view.title.text, Does.Contain("+4"));
            Assert.That(view.levelBlock.gameObject.activeSelf, Is.True);
            Assert.That(view.track.Cast<Transform>().Count(child => child.gameObject.activeSelf), Is.EqualTo(10), "One diamond per level.");
            Assert.That(view.reasonBox.gameObject.activeSelf, Is.False);
            Assert.That(view.enchantCard.gameObject.activeSelf, Is.False);
            Assert.That(view.socketBlock.gameObject.activeSelf, Is.False);
            Assert.That(view.stats.Count, Is.EqualTo(up.StatLines.Count));
            Assert.That(view.counter.gameObject.activeSelf, Is.False, "No counter for a single result.");
            Assert.That((Color)view.accentRule.color, Is.EqualTo(theme.AccentColor));

            InventoryUpgradeReport dropped = Enhance(bag, profile, Ledger(100), false, out _);
            view.Bind(dropped, 1, 2);
            Assert.That(view.eyebrow.text, Is.EqualTo("ENHANCEMENT FAILED"));
            Assert.That(view.reasonBox.gameObject.activeSelf, Is.True);
            Assert.That(view.reasonText.text, Does.Contain("+4 to +3"));
            Assert.That(view.counter.text, Is.EqualTo("1 / 2"));
            Assert.That((Color)view.accentRule.color, Is.EqualTo(theme.LossColor));

            InventoryUpgradeReport enchanted = Enchant(bag, frost, Ledger(100), out _);
            view.Bind(enchanted, 1, 1);
            Assert.That(view.eyebrow.text, Is.EqualTo("ENCHANTED"));
            Assert.That(view.enchantCard.gameObject.activeSelf, Is.True);
            Assert.That(view.enchantName.text, Is.EqualTo("Frostbite"));
            Assert.That(view.levelBlock.gameObject.activeSelf, Is.False);
            Assert.That(view.title.text, Does.Contain("of Frostbite"));

            bag.Add(elItem, 1);
            bag.Add(ithItem, 1);
            Socket(bag, new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, el), Ledger(100));
            InventoryUpgradeReport word = Socket(bag, new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, ith), Ledger(100));
            view.Bind(word, 1, 1);
            Assert.That(view.eyebrow.text, Is.EqualTo("RUNE WORD COMPLETE"));
            Assert.That(view.wordBlock.gameObject.activeSelf, Is.True);
            Assert.That(view.wordName.text, Is.EqualTo("Steel"));
            Assert.That(view.wordSequence.text, Is.EqualTo("rune.el + rune.ith").Or.EqualTo("el + ith"));
            Assert.That(view.badgeText.text, Is.EqualTo("FULL"), "Every rune slot is filled.");
            Assert.That(view.socketRow.GetComponentsInChildren<TMPro.TMP_Text>().Select(text => text.text), Is.EqualTo(new[] { "el", "ith" }),
                "Each slot shows its rune's glyph, named from the report's own catalog.");
            view.Hide();
            Assert.That(view.IsOpen, Is.False);
        }

        [Test]
        public void Craft_ReportsTheOutputItsCountByproductsAndCosts_AndTheViewShowsThem()
        {
            var result = InventoryStationOperationResult.Success("Crafted");
            result.Produced.Add(new InventoryProducedItem(sword, 1, false));
            result.Produced.Add(new InventoryProducedItem(sword, 2, false));
            result.Produced.Add(new InventoryProducedItem(dust, 3, true));
            InventoryUpgradeReport report = InventoryUpgradeReportBuilder.ForCraft(result, null, null, perfect: true);
            Assert.That(report.Kind, Is.EqualTo(InventoryUpgradeKind.Craft));
            Assert.That(report.Outcome, Is.EqualTo(InventoryUpgradeOutcome.PerfectCraft));
            Assert.That(report.Item, Is.SameAs(sword));
            Assert.That(report.Quantity, Is.EqualTo(3), "Rows of the same output add up.");
            Assert.That(report.Byproducts.Single().Item, Is.SameAs(dust));
            Assert.That(InventoryUpgradeReportBuilder.ForCraft(InventoryStationOperationResult.Failure(InventoryStationBlockReason.MissingItems, "no"), null), Is.Null);

            var theme = Track(ScriptableObject.CreateInstance<InventoryUITheme>());
            Assert.That(theme.ShowsUpgradePopup(report), Is.True, "Crafts show by default.");
            theme.SetUpgradePopupSwitch(InventoryUpgradeKind.Craft, false);
            Assert.That(theme.ShowsUpgradePopup(report), Is.False);

            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            created.Add(canvas);
            InventoryUpgradePopupView view = InventoryUpgradePopupView.Build((RectTransform)canvas.transform, theme);
            view.Bind(report, 1, 1);
            Assert.That(view.eyebrow.text, Is.EqualTo("PERFECT CRAFT"));
            Assert.That(view.badgeText.text, Is.EqualTo("×3"));
            Assert.That(view.replacedText.gameObject.activeSelf, Is.True);
            Assert.That(view.replacedText.text, Does.Contain("dust ×3"));
            Assert.That(view.levelBlock.gameObject.activeSelf || view.enchantCard.gameObject.activeSelf || view.socketBlock.gameObject.activeSelf, Is.False);
            Assert.That(view.prompts, Is.Not.Null, "The footer has the prompt bar.");
            Assert.That(view.prompts.GetGlyphText(0), Is.Not.Empty, "Dismiss has its key or button.");
            Assert.That(view.prompts.GetGlyphText(1), Is.Not.Empty, "Close has its key or button.");
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private sealed class RecordingHandler : IInventoryUpgradeReportHandler
        {
            public bool Accept = true;
            public readonly List<InventoryUpgradeReport> Shown = new List<InventoryUpgradeReport>();
            public bool Handles(InventoryUpgradeFeed feed, InventoryUpgradeReport report) => Accept;
            public void Show(InventoryUpgradeReport report) => Shown.Add(report);
        }

        private InventoryUpgradeReport SampleReport(InventoryUpgradeOutcome outcome)
        {
            // Real rolls: certain success, certain soft failure, certain destruction.
            InventoryEnhancementStep step = outcome == InventoryUpgradeOutcome.Upgraded ? Step(2, 1f, InventoryEnhancementFailure.Nothing)
                : outcome == InventoryUpgradeOutcome.Destroyed ? Step(2, 0f, InventoryEnhancementFailure.Destroy)
                : Step(2, 0f, InventoryEnhancementFailure.Nothing);
            (InventoryContainer bag, _) = Bag(1);
            InventoryUpgradeReport report = Enhance(bag, Profile(step), Ledger(100), false, out _);
            Assert.That(report.Outcome, Is.EqualTo(outcome));
            return report;
        }

        private void AssertStatsMatchTheStatService(InventoryUpgradeReport report)
        {
            var service = new InventoryInstanceStatService(catalog);
            InventoryStatTotals before = service.Compute(report.Item, 100, report.ModificationsBefore);
            InventoryStatTotals after = service.Compute(report.Item, 100, report.ModificationsAfter);
            foreach (InventoryItemComparison.Line line in report.StatLines)
            {
                Assert.That(line.From, Is.EqualTo(InventoryItemComparison.Value(before, line.Key)).Within(0.001f), line.Key);
                Assert.That(line.To, Is.EqualTo(InventoryItemComparison.Value(after, line.Key)).Within(0.001f), line.Key);
            }
            int changed = InventoryItemComparison.Compare(after, before).Count(line => !Mathf.Approximately(line.Delta, 0f));
            Assert.That(report.StatLines.Count, Is.EqualTo(changed), "Exactly the stats that changed.");
        }

        private InventoryUpgradeReport Enhance(InventoryContainer bag, InventoryEnhancementProfile profile, InventoryCurrencyLedger ledger,
            bool protect, out InventoryStationOperationResult result)
        {
            catalog.EditorSetEnhancement(profile);
            InventoryItemOperationPreview preview = enhancement.Preview(bag, 0, profile, ledger, protect);
            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enhance, bag, 0, catalog, preview, profile);
            result = enhancement.Execute(bag, 0, profile, ledger, protect, new System.Random(3));
            Assert.That(result.Succeeded, Is.True, result.Message);
            return capture.Complete(bag, result);
        }

        private InventoryUpgradeReport Enchant(InventoryContainer bag, InventoryEnchantmentDefinition what, InventoryCurrencyLedger ledger,
            out InventoryStationOperationResult result)
        {
            int slot = Enumerable.Range(0, bag.Capacity).First(index => !bag.GetSlot(index).IsEmpty && bag.GetSlot(index).Definition == sword);
            bag.Add(dust, 2);
            InventoryItemOperationPreview preview = enchanting.Preview(bag, slot, what, ledger, table, catalog);
            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enchant, bag, slot, catalog, preview);
            result = enchanting.Execute(bag, slot, what, ledger, table, catalog);
            Assert.That(result.Succeeded, Is.True, result.Message);
            return capture.Complete(bag, result);
        }

        private InventoryUpgradeReport Socket(InventoryContainer bag, InventorySocketChoice choice, InventoryCurrencyLedger ledger)
        {
            int slot = Enumerable.Range(0, bag.Capacity).First(index => !bag.GetSlot(index).IsEmpty && bag.GetSlot(index).Definition == sword);
            InventoryItemOperationPreview preview = socketing.Preview(bag, slot, choice, catalog, ledger);
            var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Socket, bag, slot, catalog, preview);
            InventoryStationOperationResult result = socketing.Execute(bag, slot, choice, catalog, ledger);
            Assert.That(result.Succeeded, Is.True, result.Message);
            return capture.Complete(bag, result);
        }

        private InventoryEnhancementStep Step(int level, float chance, InventoryEnhancementFailure failure) => new InventoryEnhancementStep
        {
            level = level,
            successChance = chance,
            failure = failure,
            cost = 10,
            materials = new List<InventoryRecipeIngredient> { new InventoryRecipeIngredient(ore, 1) }
        };

        private InventoryEnhancementProfile Profile(params InventoryEnhancementStep[] steps)
        {
            var profile = Track(ScriptableObject.CreateInstance<InventoryEnhancementProfile>());
            profile.EditorSetData(gold, steps, charm, 0.1f);
            return profile;
        }

        private (InventoryContainer bag, string id) Bag(int level)
        {
            var bag = new InventoryContainer(12);
            bag.Add(sword, 1);
            bag.Add(ore, 20);
            string id = bag.GetSlot(0).InstanceId;
            if (level > 0) bag.SetModifications(id, InventoryItemModifications.None.WithEnhancementLevel(level));
            return (bag, id);
        }

        private InventoryCurrencyLedger Ledger(long balance)
        {
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            ledger.Add("gold", balance);
            return ledger;
        }

        private InventoryEnchantmentDefinition Enchantment(string id, string title, InventoryStatBlock stats)
        {
            var enchantment = Track(ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>());
            enchantment.EditorSetData(id, title, title + " text", stats, true, 1, new[] { InventoryItemCategory.Weapon },
                new[] { new InventoryRecipeIngredient(dust, 2) }, new[] { new InventoryCurrencyPrice(gold, 40) });
            return enchantment;
        }

        private InventorySocketableDefinition Socketable(string id, InventorySocketableKind kind, InventoryItemDefinition item, InventoryStatBlock stats)
        {
            var socketable = Track(ScriptableObject.CreateInstance<InventorySocketableDefinition>());
            socketable.EditorSetData(id, kind, item, stats, null, InventoryGemTier.Normal, null);
            return socketable;
        }

        private InventoryItemDefinition Item(string id, InventoryItemCategory category, bool stackable)
        {
            var item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, id, id, null, category, InventoryItemRarity.Common, stackable, stackable ? 99 : 1, 1f, false, true,
                string.Empty, stackable ? InventoryEquipmentSlot.None : InventoryEquipmentSlot.MainHand, true, true, 0, 0, stackable ? 0 : 100);
            return item;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
