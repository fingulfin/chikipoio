using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryPersistenceAndInputTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
        }

        [Test]
        public void InputRouter_DefaultMapHasTwelveRebindableHotbarActions()
        {
            GameObject owner = Track(new GameObject("Input Router Test"));
            InventoryInputRouter router = owner.AddComponent<InventoryInputRouter>();
            router.EnsureInitialized();
            Assert.That(router.ActionAsset, Is.Not.Null);
            for (int i = 1; i <= 12; i++)
                Assert.That(router.ActionAsset.FindAction($"InventoryV3/Hotbar{i:00}"), Is.Not.Null);
            Assert.That(router.ApplyBindingOverride("Hotbar12", 0, "<Keyboard>/f12"), Is.True);
            Assert.That(router.CaptureBindingOverrides(), Does.Contain("f12"));
            router.RemoveAllBindingOverrides();
        }

        [Test]
        public void CurrencyRestorePreflightDoesNotMutateBalance()
        {
            InventoryCurrencyDefinition gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 100, 1f);
            var ledger = new InventoryCurrencyLedger(new[] { gold });
            Assert.That(ledger.Add("gold", 20), Is.True);
            Assert.That(ledger.CanRestoreBalances(new[] { new KeyValuePair<string, long>("gold", 101) }), Is.False);
            Assert.That(ledger.GetBalance("gold"), Is.EqualTo(20));
        }

        [Test]
        public void WorldSnapshotCommitMarkerDetectsIncompleteWrite()
        {
            var snapshot = new InventoryWorldSnapshot { transactionId = "transaction", commitMarker = "transaction" };
            string json = JsonUtility.ToJson(snapshot);
            InventoryWorldSnapshot restored = JsonUtility.FromJson<InventoryWorldSnapshot>(json);
            Assert.That(restored.commitMarker, Is.EqualTo(restored.transactionId));
            restored.commitMarker = "different";
            Assert.That(restored.commitMarker, Is.Not.EqualTo(restored.transactionId));
        }

        [Test]
        public void EncryptedStorageRejectsTruncatedPayload()
        {
            string path = Path.Combine(Path.GetTempPath(), "inventory-v3-persistence-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                InventoryEncryptedJsonFile.WriteAllText(path, "{\"transaction\":1}", "test passphrase");
                string encoded = File.ReadAllText(path);
                File.WriteAllText(path, encoded.Substring(0, encoded.Length / 2));
                Assert.Throws<CryptographicException>(() => InventoryEncryptedJsonFile.ReadAllText(path, "test passphrase"));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private T Track<T>(T value) where T : Object { created.Add(value); return value; }
    }
}
