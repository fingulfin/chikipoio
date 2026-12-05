using System;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Particle bursts when status effects land: every shipped effect has one, in the right size.</summary>
    public sealed class InventoryStatusParticleTests
    {
        [Test]
        public void EveryShippedEffect_HasABurst_AndPlayerOnlyOnesUseTheSmallOne()
        {
            foreach (InventoryStatusEffectPreset preset in (InventoryStatusEffectPreset[])Enum.GetValues(typeof(InventoryStatusEffectPreset)))
            {
                InventoryStatusEffectDefinition effect = InventoryV3StatusEffectLibrary.Get(preset);
                Assert.That(effect, Is.Not.Null, preset + " ships.");
                Assert.That(effect.AppliedEffect, Is.Not.Null, preset + " has a burst when it lands.");
                string path = AssetDatabase.GetAssetPath(effect.AppliedEffect);
                Assert.That(path, Does.StartWith(InventoryV3EffectPrefabs.Folder), preset + " uses a library burst.");
                Assert.That(effect.AppliedEffect.name.EndsWith("Small", StringComparison.Ordinal), Is.EqualTo(effect.AffectsPlayerOnly),
                    preset + (effect.AffectsPlayerOnly ? " only changes the player, so its burst is the small one." : " uses the full-size burst."));
                // Bloodlust's aura flares on each stack (Addendum C, 12.16); every other shipped effect leaves the pulse off.
                Assert.That(effect.PulseOnStack, Is.EqualTo(preset == InventoryStatusEffectPreset.Bloodlust), preset + ": the stack pulse.");
                foreach (ParticleSystem system in effect.AppliedEffect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Assert.That(system.main.loop, Is.False, preset + ": a burst plays once.");
                    Assert.That(system.main.stopAction, Is.EqualTo(ParticleSystemStopAction.None), preset + ": bursts are pooled, not destroyed.");
                }
            }
        }

        [Test]
        public void ShapedParticles_UseTheirOwnShapes()
        {
            // Each family draws its own polished shape (Art/Particles/Polished): snowflakes, flame tongues, smoke puffs, coins.
            foreach ((InventoryV3EffectPrefabs.Style style, string layer, string shape) in new[]
                     {
                         (InventoryV3EffectPrefabs.Frost, "Flakes", "Polished_Flake"),
                         (InventoryV3EffectPrefabs.Fire, "Flames", "Polished_Flame"),
                         (InventoryV3EffectPrefabs.Smoke, "Puffs", "Polished_Puff_2x2"),
                         (InventoryV3EffectPrefabs.Coin, "Shapes", "Polished_Coin")
                     })
            {
                var burst = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3EffectPrefabs.BurstPath(style));
                Assert.That(burst, Is.Not.Null, style.Name);
                Transform part = burst.transform.Find(layer);
                Assert.That(part, Is.Not.Null, style.Name + " has its " + layer + ".");
                Texture texture = part.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture;
                Assert.That(texture != null ? texture.name : null, Is.EqualTo(shape), style.Name);
            }
            var fire = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3EffectPrefabs.BurstPath(InventoryV3EffectPrefabs.Fire));
            ParticleSystem.TextureSheetAnimationModule sheet = fire.transform.Find("Puffs").GetComponent<ParticleSystem>().textureSheetAnimation;
            Assert.That(sheet.enabled && sheet.numTilesX == 2 && sheet.numTilesY == 2, Is.True, "Fire picks one of its 2×2 puffs.");
        }

        [Test]
        public void BurstOptions_AreSetTogether()
        {
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            try
            {
                Assert.That(effect.BurstScale, Is.EqualTo(1f));
                Assert.That(effect.PulseOnStack, Is.False);
                effect.SetBurstOptions(1.5f, true);
                Assert.That(effect.BurstScale, Is.EqualTo(1.5f));
                Assert.That(effect.PulseOnStack, Is.True);
                effect.SetBurstOptions(0f, false);
                Assert.That(effect.BurstScale, Is.EqualTo(0.1f), "Never below 0.1.");
            }
            finally { Object.DestroyImmediate(effect); }
        }
    }
}
