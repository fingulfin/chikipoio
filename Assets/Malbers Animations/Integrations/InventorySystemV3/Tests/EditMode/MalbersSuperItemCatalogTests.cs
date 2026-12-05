using System.Collections.Generic;
using System.Text.RegularExpressions;
using MalbersAnimations.InventorySystem.V3.Malbers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class MalbersSuperItemCatalogTests
    {
        private static MalbersSuperItemCatalog BuildCatalog(params string[] itemIds)
        {
            var catalog = ScriptableObject.CreateInstance<MalbersSuperItemCatalog>();
            var entries = new List<MalbersSuperItemCatalog.Entry>();
            foreach (string id in itemIds)
                entries.Add(new MalbersSuperItemCatalog.Entry { inventoryItemId = id });
            catalog.EditorSetEntries(entries);
            return catalog;
        }

        [Test]
        public void TryGetByItemId_ReturnsEntryForKnownId()
        {
            MalbersSuperItemCatalog catalog = BuildCatalog(
                "malbers.v3.demo.woodcutter-axe", "malbers.v3.demo.hunter-bow");

            Assert.That(catalog.TryGetByItemId("malbers.v3.demo.hunter-bow", out MalbersSuperItemCatalog.Entry entry), Is.True);
            Assert.That(entry.inventoryItemId, Is.EqualTo("malbers.v3.demo.hunter-bow"));

            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void TryGetByItemId_ReturnsFalseForUnknownOrEmpty()
        {
            MalbersSuperItemCatalog catalog = BuildCatalog("malbers.v3.demo.woodcutter-axe");

            Assert.That(catalog.TryGetByItemId("missing.id", out _), Is.False);
            Assert.That(catalog.TryGetByItemId(string.Empty, out _), Is.False);
            Assert.That(catalog.TryGetByItemId(null, out _), Is.False);

            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void Contains_MatchesAuthoredIds()
        {
            MalbersSuperItemCatalog catalog = BuildCatalog("malbers.v3.demo.woodcutter-axe");

            Assert.That(catalog.Contains("malbers.v3.demo.woodcutter-axe"), Is.True);
            Assert.That(catalog.Contains("malbers.v3.demo.iron-sword"), Is.False);

            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void DuplicateItemId_KeepsFirstEntryAndWarns()
        {
            var first = new MalbersSuperItemCatalog.Entry { inventoryItemId = "dup", twoHanded = false };
            var second = new MalbersSuperItemCatalog.Entry { inventoryItemId = "dup", twoHanded = true };
            var catalog = ScriptableObject.CreateInstance<MalbersSuperItemCatalog>();

            LogAssert.Expect(LogType.Warning, new Regex("Duplicate inventory item ID"));
            catalog.EditorSetEntries(new List<MalbersSuperItemCatalog.Entry> { first, second });

            Assert.That(catalog.TryGetByItemId("dup", out MalbersSuperItemCatalog.Entry entry), Is.True);
            Assert.That(entry.twoHanded, Is.False, "The first entry should win when an inventory ID is duplicated.");

            Object.DestroyImmediate(catalog);
        }

        [Test]
        public void TryGetBySuperItemPrefab_ReturnsFalseForNull()
        {
            // Reverse resolution keys on a specific prefab (not the shared weapon category); null yields no match.
            MalbersSuperItemCatalog catalog = BuildCatalog("malbers.v3.demo.woodcutter-axe");
            Assert.That(catalog.TryGetBySuperItemPrefab(null, out _), Is.False);
            Object.DestroyImmediate(catalog);
        }
    }
}
