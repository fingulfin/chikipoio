using System.Linq;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Inventory V2 is deprecated: V3 must work in a project where the V2 folder does not exist.</summary>
    public sealed class InventoryV3IndependenceTests
    {
        [Test]
        public void Package_HasNoInventoryV2Dependencies()
        {
            string[] findings = InventoryV3IndependenceCheck.Run()
                .Where(value => value.Problem == InventoryV3IndependenceCheck.Problem.InventoryV2)
                .Select(value => value.ToString()).ToArray();
            Assert.That(findings, Is.Empty, string.Join("\n", findings));
        }

        [Test]
        public void Package_OnlyDependsOnAllowedRoots()
        {
            string[] findings = InventoryV3IndependenceCheck.Run()
                .Where(value => value.Problem == InventoryV3IndependenceCheck.Problem.OutsideAllowedRoots)
                .Select(value => value.ToString()).ToArray();
            Assert.That(findings, Is.Empty, string.Join("\n", findings));
        }

        // A customer without QuestForge got missing scripts on the production UI prefab: nothing shipped may need it.
        [Test]
        public void Package_NeedsNothingFromQuestForge()
        {
            string[] findings = InventoryV3IndependenceCheck.Run()
                .Where(value => value.Problem == InventoryV3IndependenceCheck.Problem.QuestForgeOnly)
                .Select(value => value.ToString()).ToArray();
            Assert.That(findings, Is.Empty, string.Join("\n", findings));
        }

        [Test]
        public void Classify_FlagsQuestForgeAssets()
        {
            Assert.That(InventoryV3IndependenceCheck.Classify(InventoryV3IndependenceCheck.QuestForgeRoot + "Scripts/QuestSystem/QuestManager.cs"),
                Is.EqualTo(InventoryV3IndependenceCheck.Problem.QuestForgeOnly));
        }

        [TestCase("#if MALBERS_QUESTFORGE\nusing UnityEngine;\nclass A : MonoBehaviour { }\n#endif\n", true)]
        [TestCase("\r\n#if MALBERS_QUESTFORGE\r\nclass A { }\r\n#endif // MALBERS_QUESTFORGE\r\n", true)]
        [TestCase("using UnityEngine;\n#if MALBERS_QUESTFORGE\nusing X;\n#endif\nclass A : MonoBehaviour { }\n", false)]
        [TestCase("class A { }\n", false)]
        public void QuestForgeOnlySource_IsAWholeFileBehindTheSymbol(string source, bool expected)
        {
            Assert.That(InventoryV3IndependenceCheck.IsQuestForgeOnlySource(source), Is.EqualTo(expected));
        }

        [TestCase(InventoryV3IndependenceCheck.InventoryV2Root + "Items/Icons/Apple.png", InventoryV3IndependenceCheck.Problem.InventoryV2)]
        [TestCase("Assets/SomeOtherAsset/Thing.prefab", InventoryV3IndependenceCheck.Problem.OutsideAllowedRoots)]
        public void Classify_FlagsV2AndUnknownRoots(string path, InventoryV3IndependenceCheck.Problem expected)
        {
            Assert.That(InventoryV3IndependenceCheck.Classify(path), Is.EqualTo(expected));
        }

        [TestCase("Assets/Malbers Animations/Common/Prefabs/Weapons/Sword.prefab")]
        [TestCase("Assets/Malbers Animations/Animal Controller/Super Item/Super Items/Items/Axe (SI).prefab")]
        [TestCase("Assets/TextMesh Pro/Shaders/TMP_SDF-Mobile.shader")]
        public void Classify_AllowsAnimalControllerAndTextMeshPro(string path)
        {
            Assert.That(InventoryV3IndependenceCheck.Classify(path), Is.Null);
        }

        [Test]
        public void PackagePaths_ResolveToTheFolderHoldingTheEditorAssembly()
        {
            string root = InventoryV3PackagePaths.Root;
            Assert.That(UnityEditor.AssetDatabase.IsValidFolder(root), Is.True, root);
            Assert.That(UnityEditor.AssetDatabase.AssetPathToGUID(root + "/Editor/MalbersAnimations.InventoryV3.Editor.asmdef"),
                Is.EqualTo(InventoryV3PackagePaths.EditorAssemblyGuid));
            Assert.That(InventoryV3PackagePaths.Combine("/Data/Items"), Is.EqualTo(root + "/Data/Items"));
        }

        [Test]
        public void Requirements_EveryCheckOffersAFix()
        {
            var requirements = InventoryV3Requirements.Check();
            Assert.That(requirements.Count, Is.EqualTo(4));
            foreach (InventoryV3Requirement requirement in requirements)
            {
                Assert.That(requirement.Fix, Is.Not.Null, requirement.Name);
                Assert.That(requirement.FixLabel, Is.Not.Empty, requirement.Name);
                Assert.That(requirement.Detail, Is.Not.Empty, requirement.Name);
            }
        }

        [Test]
        public void Classify_DoesNotMistakeV3ForV2()
        {
            Assert.That(InventoryV3IndependenceCheck.Classify("Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Items/RedApple.asset"),
                Is.Not.EqualTo(InventoryV3IndependenceCheck.Problem.InventoryV2));
        }
    }
}
