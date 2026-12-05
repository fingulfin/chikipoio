using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Notification categories: their styles, the automatic notices, live queue settings, and one manager only.</summary>
    public sealed class InventoryNotificationCategoryPlayModeTests
    {
        private IDisposable storageScope;
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();
        private readonly List<InventoryNotificationEntry> published = new List<InventoryNotificationEntry>();

        private InventoryV3Controller Inventory => InventoryV3Controller.Player;
        private InventoryNotificationManager Manager => InventoryNotificationManager.Instance;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            string root = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            storageScope = InventoryStorageEnvironment.PushScope(root);
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            var styles = ScriptableObject.CreateInstance<InventoryNotificationStyles>();
            styles.ResetToDefaults();
            created.Add(styles);
            Manager.EditorSetCategoryStyles(styles);
            Manager.EditorSetAutomaticNotices(true, true, true, true, true, false);
            Manager.NotificationPublished += published.Add;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            if (Manager != null) Manager.NotificationPublished -= published.Add;
            published.Clear();
            foreach (UnityEngine.Object value in created) if (value != null) UnityEngine.Object.Destroy(value);
            created.Clear();
            yield return InventorySceneChangePlayModeTests.LeaveEmptyScene();
            storageScope?.Dispose();
        }

        [UnityTest]
        public IEnumerator Categories_CanBeTurnedOffAndColourNoticesDifferently()
        {
            InventoryNotificationStyles styles = Manager.CategoryStyles;
            var quest = new InventoryNotificationEntryProbe(Manager, InventoryNotificationCategory.Quest);
            var general = new InventoryNotificationEntryProbe(Manager, InventoryNotificationCategory.General);
            Assert.That(quest.HasAccent, Is.True, "Quest notices use their own theme colour.");
            Assert.That(general.HasAccent, Is.False, "General notices keep the kind's theme colour.");

            styles.Get(InventoryNotificationCategory.ItemRemoved).SetEnabled(false);
            InventoryNotificationHandle hidden = Manager.Notify(new InventoryNotificationRequest(InventoryNotificationKind.Information, "SOLD", "Ore")
                { Category = InventoryNotificationCategory.ItemRemoved });
            Assert.That(string.IsNullOrEmpty(hidden.Id), Is.True, "A category that is off shows nothing.");

            Manager.GetStyle(InventoryNotificationKind.Warning).SetOverride(true, Color.magenta);
            try
            {
                var warning = new InventoryNotificationEntryProbe(Manager, InventoryNotificationCategory.General, InventoryNotificationKind.Warning);
                Assert.That(warning.HasAccent, Is.True, "Override Theme Colour really overrides it.");
                Assert.That(warning.Accent, Is.EqualTo(Color.magenta));
            }
            finally
            {
                Manager.GetStyle(InventoryNotificationKind.Warning).SetOverride(false, Manager.GetStyle(InventoryNotificationKind.Warning).Accent);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AutomaticNotices_SellingMoneyAndQuestRewards()
        {
            InventoryItemDefinition ore = Inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            Inventory.AddItem(ore, 3);
            published.Clear();

            using (InventoryChangeReasons.Begin(InventoryChangeReason.Sell)) Inventory.Container.Remove(ore, 2);
            Assert.That(published.Any(entry => entry.Category == InventoryNotificationCategory.ItemRemoved && entry.Item == ore), Is.True, "Selling says so.");

            yield return null; // the wallet is found on the next frame
            InventoryCurrencyAccount wallet = InventoryCurrencyAccount.Player;
            string gold = wallet.Currencies.First(value => value.DisplayName == "Gold").CurrencyId;
            published.Clear();
            wallet.Ledger.Add(gold, 25);
            Assert.That(published.Any(entry => entry.Category == InventoryNotificationCategory.CurrencyGained && entry.Quantity == 25), Is.True);

            published.Clear();
            InventoryOperationResult granted = InventoryQuestRewardService.Resolve().GrantAtomic(new[] { new InventoryQuestItemReward(ore, 1) },
                new[] { new InventoryQuestCurrencyReward(wallet.Currencies.First(value => value.CurrencyId == gold), 10) });
            Assert.That(granted.Succeeded, Is.True, granted.Message);
            Assert.That(published.Count(entry => entry.Category == InventoryNotificationCategory.Quest), Is.EqualTo(1), "One quest notice...");
            Assert.That(published.Any(entry => entry.Category == InventoryNotificationCategory.ItemAdded || entry.Category == InventoryNotificationCategory.CurrencyGained),
                Is.False, "...instead of one per reward.");
        }

        [UnityTest]
        public IEnumerator QueueSettings_ApplyWhileRunning()
        {
            Manager.ClearAll();
            float until = Time.realtimeSinceStartup + 1f;
            while (Manager.Feed.Entries.Count > 0 && Time.realtimeSinceStartup < until) yield return null;
            Manager.SetQueue(1, 5, 4f);
            Assert.That(Manager.Feed.Capacity, Is.EqualTo(1));
            Manager.Notify(InventoryNotificationKind.Information, "A", "a");
            Manager.Notify(InventoryNotificationKind.Information, "B", "b");
            Assert.That(Manager.Feed.QueuedCount, Is.EqualTo(1));
            Manager.SetQueue(3, 5, 4f);
            Assert.That(Manager.Feed.QueuedCount, Is.Zero, "More room shows the waiting notice straight away.");
            Manager.SetQueue(4, 32, 4f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ASecondManager_SwitchesItselfOff()
        {
            InventoryNotificationManager first = Manager;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("second Inventory Notification Manager"));
            var host = new GameObject("Second notifications");
            created.Add(host);
            InventoryNotificationManager second = host.AddComponent<InventoryNotificationManager>();
            yield return null;
            Assert.That(second.enabled, Is.False);
            Assert.That(InventoryNotificationManager.Instance, Is.SameAs(first));
        }

        /// <summary>Publishes a notice in a category and reads back how it would be coloured.</summary>
        private sealed class InventoryNotificationEntryProbe
        {
            public InventoryNotificationEntryProbe(InventoryNotificationManager manager, InventoryNotificationCategory category,
                InventoryNotificationKind kind = InventoryNotificationKind.Success)
            {
                InventoryNotificationEntry entry = null;
                void Capture(InventoryNotificationEntry value) => entry = value;
                manager.NotificationPublished += Capture;
                manager.Notify(new InventoryNotificationRequest(kind, "Probe " + Guid.NewGuid().ToString("N"), "probe") { Category = category });
                manager.NotificationPublished -= Capture;
                HasAccent = manager.TryGetAccent(entry, null, out InventoryPaletteColor colour);
                Accent = colour.Color;
            }

            public bool HasAccent { get; }
            public Color Accent { get; }
        }
    }
}
