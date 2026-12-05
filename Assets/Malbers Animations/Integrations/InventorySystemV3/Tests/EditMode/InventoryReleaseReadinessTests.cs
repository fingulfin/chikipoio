using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryReleaseReadinessTests
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            InventoryLocalization.SetResolver(null);
            foreach (UnityEngine.Object value in created)
                if (value != null) UnityEngine.Object.DestroyImmediate(value);
            created.Clear();
        }

        [TestCase(1, 1)]
        [TestCase(7, 3)]
        [TestCase(20, 6)]
        [TestCase(125, 25)]
        [TestCase(257, 32)]
        public void ArbitraryCapacityAndPageRowsExposeEveryIndex(int capacity, int pageSize)
        {
            var container = new InventoryContainer(capacity);
            var page = new InventoryPageModel(pageSize);
            page.SetItemCount(container.Capacity);

            var visited = new HashSet<int>();
            for (int pageIndex = 0; pageIndex < page.PageCount; pageIndex++)
            {
                Assert.That(page.SetPage(pageIndex), Is.True.Or.False);
                for (int row = 0; row < pageSize; row++)
                {
                    int source = page.GetSourceIndex(row);
                    if (source >= 0) visited.Add(source);
                }
            }

            Assert.That(visited.Count, Is.EqualTo(capacity));
            Assert.That(visited, Does.Contain(0));
            Assert.That(visited, Does.Contain(capacity - 1));
        }

        [Test]
        public void Version_IsAReleaseNumber()
        {
            Assert.That(InventoryV3Version.Version, Does.Match(@"^\d+\.\d+\.\d+$"),
                "InventoryV3Version.Version must be major.minor.patch, e.g. 3.0.0.");
        }

        [Test]
        public void ManualAndDescendingSortRespectPlayerOrder()
        {
            InventoryItemDefinition alpha = CreateItem("alpha", "Alpha", InventoryItemCategory.General);
            InventoryItemDefinition zulu = CreateItem("zulu", "Zulu", InventoryItemCategory.General);
            var container = new InventoryContainer(3);
            container.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, alpha, 1),
                new InventorySlotSnapshot(2, zulu, 1)
            }, out _);

            container.Sort(InventorySortMode.Manual);
            Assert.That(container.GetSlot(0).Definition, Is.SameAs(alpha));
            Assert.That(container.GetSlot(1).IsEmpty, Is.True);
            Assert.That(container.GetSlot(2).Definition, Is.SameAs(zulu));

            container.Sort(InventorySortMode.NameDescending);
            Assert.That(container.GetSlot(0).Definition, Is.SameAs(zulu));
            Assert.That(container.GetSlot(1).Definition, Is.SameAs(alpha));
        }

        [Test]
        public void SlotLockBlocksMovesAndSortingWithoutMutation()
        {
            InventoryItemDefinition alpha = CreateItem("alpha", "Alpha", InventoryItemCategory.General);
            InventoryItemDefinition zulu = CreateItem("zulu", "Zulu", InventoryItemCategory.General);
            var container = new InventoryContainer(2);
            container.TryRestore(new[]
            {
                new InventorySlotSnapshot(0, zulu, 1),
                new InventorySlotSnapshot(1, alpha, 1)
            }, out _);
            container.SetSlotRearrangementLocked(true);

            InventoryOperationResult move = container.Move(0, 1);
            container.Sort(InventorySortMode.NameAscending);

            Assert.That(move.Succeeded, Is.False);
            Assert.That(container.GetSlot(0).Definition, Is.SameAs(zulu));
            Assert.That(container.GetSlot(1).Definition, Is.SameAs(alpha));
        }

        [Test]
        public void DefinitionNameAndCategoryRemovalAreDeterministic()
        {
            InventoryItemDefinition apple = CreateItem("apple", "Shared", InventoryItemCategory.Consumable, true, 20);
            InventoryItemDefinition ore = CreateItem("ore", "Ore", InventoryItemCategory.Resource, true, 20);
            InventoryItemDefinition duplicate = CreateItem("duplicate", "Shared", InventoryItemCategory.General);
            var container = new InventoryContainer(5);
            container.Add(apple, 5);
            container.Add(ore, 4);

            Assert.That(container.Remove(apple, 2).QuantityChanged, Is.EqualTo(2));
            Assert.That(container.RemoveByDisplayName("Ore", 1).QuantityChanged, Is.EqualTo(1));
            container.Add(duplicate, 1);
            Assert.That(container.RemoveByDisplayName("Shared", 1).Succeeded, Is.False);
            int cleared = container.ClearWhere(item => item.Category == InventoryItemCategory.Resource);
            Assert.That(cleared, Is.EqualTo(3));
            Assert.That(container.GetTotalQuantity("apple"), Is.EqualTo(3));
        }

        [Test]
        public void StorageScopeNamespacesFilesAndPreferencesThenRestoresDefaults()
        {
            string defaultRoot = InventoryStorageEnvironment.PersistentRoot;
            string defaultKey = InventoryStorageEnvironment.PreferenceKey("sample");
            string scopedRoot = Path.Combine(Path.GetTempPath(), "inventory-v3-release-" + Guid.NewGuid().ToString("N"));
            using (InventoryStorageEnvironment.PushScope(scopedRoot, "ReleaseValidation"))
            {
                Assert.That(InventoryStorageEnvironment.PersistentRoot, Is.EqualTo(Path.GetFullPath(scopedRoot)));
                Assert.That(InventoryStorageEnvironment.PreferenceKey("sample"), Is.EqualTo("ReleaseValidation.sample"));
            }
            Assert.That(InventoryStorageEnvironment.PersistentRoot, Is.EqualTo(defaultRoot));
            Assert.That(InventoryStorageEnvironment.PreferenceKey("sample"), Is.EqualTo(defaultKey));
        }

        [Test]
        public void LocalizationBoundaryUsesResolverAndFallsBackToSourceText()
        {
            InventoryLocalization.SetResolver(new PrefixResolver());
            Assert.That(InventoryLocalization.Get("inventory.use", "Use"), Is.EqualTo("LOC:inventory.use"));
            InventoryLocalization.SetResolver(null);
            Assert.That(InventoryLocalization.Get("inventory.use", "Use"), Is.EqualTo("Use"));
        }

        [Test]
        public void SafeAreaConvertsPixelBoundsToNormalizedAnchors()
        {
            GameObject owner = Track(new GameObject("Safe Area", typeof(RectTransform), typeof(InventorySafeArea)));
            RectTransform rect = owner.GetComponent<RectTransform>();
            InventorySafeArea safe = owner.GetComponent<InventorySafeArea>();
            safe.EditorConfigure(rect);
            safe.Apply(new Rect(Screen.width * 0.1f, Screen.height * 0.2f, Screen.width * 0.8f, Screen.height * 0.6f));
            Assert.That(rect.anchorMin.x, Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(rect.anchorMin.y, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(rect.anchorMax.x, Is.EqualTo(0.9f).Within(0.001f));
            Assert.That(rect.anchorMax.y, Is.EqualTo(0.8f).Within(0.001f));
        }

        private InventoryItemDefinition CreateItem(
            string id, string displayName, InventoryItemCategory category, bool stackable = false, int stackLimit = 1)
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, displayName, string.Empty, null, category, InventoryItemRarity.Common,
                stackable, stackLimit, 1f, false, true, string.Empty);
            return item;
        }

        private T Track<T>(T value) where T : UnityEngine.Object
        {
            created.Add(value);
            return value;
        }

        private sealed class PrefixResolver : IInventoryTextResolver
        {
            public string Resolve(string key, string fallback) => "LOC:" + key;
        }
    }
}
