#if MALBERS_QUESTFORGE
using System.IO;
using System.Security.Cryptography;
using MalbersAnimations.InventorySystem.V3.QuestForge.Editor;
using MalbersAnimations.QuestForge;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Tests
{
    /// <summary>SHOPS_PLAN S8: Apply QuestForge Shop Demo sets up a scene, is idempotent, and changes nothing in QuestForge.</summary>
    public sealed class InventoryQuestForgeShopDemoTests
    {
        private Scene scene;

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        [Test]
        public void ShopDemo_SetsUpTheSupplyTrader_Idempotently_WithoutChangingQuestForge()
        {
            string[] questForgeFiles =
            {
                InventoryQuestForgeShopDemo.ManagersPrefabPath, InventoryQuestForgeShopDemo.MerchantsPath, InventoryQuestForgeShopDemo.TobiasPath
            };
            string[] before = System.Array.ConvertAll(questForgeFiles, Hash);

            scene = EditorSceneManager.NewPreviewScene();
            var definition = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(
                "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Vendors/SupplyTrader.asset");
            Assert.That(definition, Is.Not.Null);
            var trader = new GameObject("Supply Trader");
            SceneManager.MoveGameObjectToScene(trader, scene);
            trader.AddComponent<InventoryVendor>().EditorConfigure(definition, null, null, null, null, null);

            string first = InventoryQuestForgeShopDemo.ApplyTo(scene);
            StringAssert.DoesNotContain(": 0 changes", first);
            FactionManager factions = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (factions == null) factions = root.GetComponentInChildren<FactionManager>(true);
            Assert.That(factions, Is.Not.Null, "The managers were added to the scene.");
            var tobias = AssetDatabase.LoadAssetAtPath<CharacterRelationshipProfile>(InventoryQuestForgeShopDemo.TobiasPath);
            Assert.That(factions.allFactions, Does.Contain(AssetDatabase.LoadAssetAtPath<Faction>(InventoryQuestForgeShopDemo.MerchantsPath)));
            var reputation = trader.GetComponent<InventoryQuestForgeVendorReputation>();
            Assert.That(reputation, Is.Not.Null);
            Assert.That(reputation.Character, Is.EqualTo(tobias));
            Assert.That(InventoryQuestForgeVendorReputationEditor.Problems(reputation), Is.Empty, "The demo setup has no problems.");

            Assert.That(InventoryQuestForgeShopDemo.ApplyTo(scene), Is.EqualTo("QuestForge shop demo: 0 changes."), "Idempotent.");
            string[] after = System.Array.ConvertAll(questForgeFiles, Hash);
            CollectionAssert.AreEqual(before, after, "No QuestForge file changed.");
        }

        [Test]
        public void Inspector_ListsSetupProblems()
        {
            scene = EditorSceneManager.NewPreviewScene();
            var go = new GameObject("Vendor");
            SceneManager.MoveGameObjectToScene(go, scene);
            InventoryQuestForgeVendorReputation reputation = go.AddComponent<InventoryQuestForgeVendorReputation>();
            Assert.That(InventoryQuestForgeVendorReputationEditor.Problems(reputation), Has.Some.StartsWith("Nobody to answer to"));
            reputation.EditorConfigure(null, AssetDatabase.LoadAssetAtPath<Faction>(InventoryQuestForgeShopDemo.MerchantsPath));
            reputation.EditorSetTierOverrides(new[] { new InventoryQuestForgeVendorReputation.TierPricing { tierId = "not_a_tier" } });
            Assert.That(InventoryQuestForgeVendorReputationEditor.Problems(reputation), Has.Some.Contains("not_a_tier"));
        }

        private static string Hash(string assetPath)
        {
            string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            using (var sha = SHA256.Create()) return System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(full)));
        }
    }
}
#endif
