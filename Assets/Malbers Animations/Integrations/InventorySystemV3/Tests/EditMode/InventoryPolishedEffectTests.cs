using System.IO;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// The shipped polished effects (POLISHED_EFFECTS_PLAN): every prefab is there, drawn in layer order, within its
    /// particle budget, and nothing shipped needs the development tools that built it.
    /// </summary>
    public sealed class InventoryPolishedEffectTests
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        private const int BurstBudget = InventoryV3EffectPrefabs.BurstBudget, AuraBudget = InventoryV3EffectPrefabs.AuraBudget;

        [Test]
        public void ShippedEffects_AllPresent()
        {
            foreach (string path in InventoryV3EffectPrefabs.ShippedPaths())
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(path), Is.Not.Null, path + " ships.");
            Assert.That(AssetDatabase.FindAssets("t:Prefab", new[] { InventoryV3EffectPrefabs.Folder + "/Spells" }).Length, Is.EqualTo(22), "The 22 spell looks ship.");
            Assert.That(Resources.Load<GameObject>(InventoryStatusParticles.ArcFlashResource), Is.Not.Null, "The bolt end flash ships.");
            Assert.That(Resources.Load<Material>(InventoryStatusBolts.GlowMaterialResource), Is.Not.Null, "The bolt glow material ships.");
            Assert.That(Resources.Load<Material>(InventoryStatusBolts.LineMaterialResource), Is.Not.Null, "The bolt line material ships.");
        }

        [Test]
        public void PolishedMaterials_KeepLayerOrder()
        {
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { InventoryV3EffectPrefabs.PolishedMaterialFolder });
            Assert.That(guids, Is.Not.Empty);
            foreach (string guid in guids)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(material.renderQueue, Is.InRange(3000, 3006), material.name + " draws in an effect layer.");
                if (material.HasProperty("_QueueOffset"))
                    Assert.That(material.GetFloat("_QueueOffset"), Is.EqualTo(material.renderQueue - 3000), material.name + " keeps its queue under URP.");
            }
            // In every effect the glow sorts behind and the core in front, whatever the camera angle.
            foreach (string path in InventoryV3EffectPrefabs.ShippedPaths())
                foreach (ParticleSystemRenderer renderer in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<ParticleSystemRenderer>(true))
                    Assert.That(renderer.sortingFudge, Is.EqualTo((3006 - renderer.sharedMaterial.renderQueue) * 10f), path + "/" + renderer.name);
        }

        [Test]
        public void ShippedEffects_StayWithinTheirBudget()
        {
            foreach (string path in InventoryV3EffectPrefabs.ShippedPaths())
            {
                if (path == InventoryV3EffectPrefabs.PoisonCloudPath) continue; // a 4 m zone, not an effect on one character
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                int alive = InventoryV3EffectPrefabs.EstimateParticles(prefab, out bool loops);
                Assert.That(alive, Is.LessThanOrEqualTo(loops ? AuraBudget : BurstBudget), prefab.name + (loops ? " (aura)" : " (burst)"));
            }
        }

        [Test]
        public void NoV3Asset_ReferencesDevFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path) || path.EndsWith(".cs") || path.EndsWith(".md")) continue;
                foreach (string dependency in AssetDatabase.GetDependencies(path, false))
                    Assert.That(dependency.StartsWith("Assets/_InventoryV3Dev"), Is.False, path + " depends on the development folder: " + dependency);
            }
        }

        [Test]
        public void Export_ContainsNoEffectBuilder()
        {
            // The effects are built by development tools that stay out of the package.
            string[] retired = { "InventoryV3ToonEffectBuilder", "InventoryV3ToonTextures", "InventoryV3EffectLookExtras", "InventoryV3SpellPresets", "InventoryV3SpellEnchantments" };
            foreach (System.Type type in typeof(InventoryV3EffectPrefabs).Assembly.GetTypes())
                Assert.That(retired, Does.Not.Contain(type.Name), type.Name + " is development tooling.");
            foreach (string file in Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories))
                if (!file.Replace('\\', '/').Contains("/Tests/")) // tests may read the development docs; shipped code may not
                    Assert.That(File.ReadAllText(file).Contains("_InventoryV3Dev") || File.ReadAllText(file).Contains("Dev.VfxLab"), Is.False,
                    file + " refers to the development tools.");
        }

        [Test]
        public void StartFrom_ListsTheShippedSpells_AndCopiesThem()
        {
            var spells = InventoryV3ShippedSpells.All();
            Assert.That(spells.Count, Is.EqualTo(20), "The 20 shipped spell enchantments.");
            var copy = new InventoryEnchantmentSpell();
            InventoryV3ShippedSpells.Copy(spells[0].Spell, copy);
            Assert.That(copy.spellName, Is.EqualTo(spells[0].Spell.spellName));
            Assert.That(copy.when, Is.EqualTo(spells[0].Spell.when));
            Assert.That(copy.look, Is.EqualTo(spells[0].Spell.look), "Prefab links are copied too.");
            InventoryV3ShippedSpells.Reset(copy);
            Assert.That(copy.IsSet, Is.False, "Blank clears it.");
        }

        [Test]
        public void BloomReady_TurnsOnAndOff()
        {
            bool before = InventoryV3EffectPrefabs.BloomReady;
            try
            {
                Assert.That(InventoryV3EffectPrefabs.SetBloomReady(true), Is.GreaterThan(0));
                Assert.That(InventoryV3EffectPrefabs.BloomReady, Is.True);
                InventoryV3EffectPrefabs.SetBloomReady(false);
                Assert.That(InventoryV3EffectPrefabs.BloomReady, Is.False);
            }
            finally { InventoryV3EffectPrefabs.SetBloomReady(before); }
        }
    }
}
