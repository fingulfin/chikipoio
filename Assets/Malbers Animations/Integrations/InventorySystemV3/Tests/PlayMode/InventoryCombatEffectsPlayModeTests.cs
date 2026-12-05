using System;
using System.Collections;
using System.IO;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Addendum C in the demo, on real Malbers characters: shields and cheat-death take over a real Malbers hit (the S18
    /// spike), struck triggers find the attacker from Malbers' damager, kills give credit, reactions show their callout,
    /// and the Effects Codex lists every effect, enchantment and reaction.
    /// </summary>
    public sealed class InventoryCombatEffectsPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;
        private float timeScale;
        private InputSettings.BackgroundBehavior inputBackgroundBehavior;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            timeScale = Time.timeScale;
            inputBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, $"InventoryV3.Tests.{identity}");
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadDemo()
        {
            yield return null;
            Time.timeScale = timeScale;
            InputSystem.settings.backgroundBehavior = inputBackgroundBehavior;
            storageScope?.Dispose();
            storageScope = null;
            string expectedParent = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expectedParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        private static InventoryStatusReceiver Player()
        {
            InventoryStatusReceiver player = InventoryStatusReceiver.Player;
            Assert.That(player, Is.Not.Null, "The demo player has a status receiver.");
            return player;
        }

        private static InventoryStatusEffectDefinition Effect(InventoryStatusEffectPreset preset)
        {
            InventoryStatusEffectDefinition effect = Player().Catalog.GetById(InventoryStatusEffectPresets.Id(preset));
            Assert.That(effect, Is.Not.Null, preset + " is in the catalog.");
            return effect;
        }

        private static IMStat Health(GameObject character)
        {
            Stats stats = character.GetComponentInChildren<Stats>(true);
            Assert.That(stats, Is.Not.Null, character.name + " has Malbers stats.");
            IMStat health = stats.Stat_Get("Health");
            Assert.That(health, Is.Not.Null, character.name + " has a Health stat.");
            return health;
        }

        // A hit through Malbers' own damage path, as a weapon's damager would send it.
        private static void MalbersHit(GameObject target, GameObject damager, float amount)
        {
            MDamageable damageable = target.GetComponentInChildren<MDamageable>(true);
            Assert.That(damageable, Is.Not.Null, target.name + " can be damaged.");
            IMStat health = Health(target);
            damageable.ReceiveDamage(Vector3.forward, target.transform.position + Vector3.up, damager, new StatModifier(health.ID, amount),
                false, null, false, null, false);
        }

        private static GameObject Bag()
        {
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null, "The demo has a dummy bag.");
            return InventoryStatusEffects.ResolveCharacter(bag) ?? bag;
        }

        [UnityTest]
        public IEnumerator Shield_TakesOverARealMalbersHit_AndGivesTheMultiplierBack()
        {
            InventoryStatusReceiver player = Player();
            yield return null;
            MDamageable damageable = player.GetComponentInChildren<MDamageable>(true);
            float multiplier = damageable.multiplier.Value;
            IMStat health = Health(player.gameObject);
            health.SetValue(health.MaxValue);
            float full = health.Value;

            Assert.That(player.Apply(new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Barrier))), Is.EqualTo(InventoryStatusApplyResult.Applied));
            Assert.That(player.GetComponent<MalbersStatusTarget>().Guarding, Is.True, "A shield takes over the damage.");
            Assert.That(damageable.multiplier.Value, Is.EqualTo(0f), "Malbers applies nothing itself while guarding.");

            MalbersHit(player.gameObject, Bag(), 30f);
            yield return null;
            Assert.That(health.Value, Is.EqualTo(full).Within(0.01f), "The shield absorbed the whole hit.");
            Assert.That(player.Totals.ShieldPoints, Is.EqualTo(20f).Within(0.01f));

            MalbersHit(player.gameObject, Bag(), 30f);
            yield return null;
            Assert.That(health.Value, Is.EqualTo(full - 10f).Within(0.01f), "20 absorbed, 10 got through.");
            Assert.That(player.Totals.ShieldPoints, Is.EqualTo(0f));
            Assert.That(player.GetComponent<MalbersStatusTarget>().Guarding, Is.False);
            Assert.That(damageable.multiplier.Value, Is.EqualTo(multiplier).Within(0.0001f), "The multiplier is back exactly.");
        }

        [UnityTest]
        public IEnumerator Phoenix_LeavesOneHealthOnALethalMalbersHit_OncePerCooldown()
        {
            InventoryStatusReceiver player = Player();
            yield return null;
            player.SetTriggers(new[]
            {
                new InventoryStatusTrigger(InventoryStatusTriggerWhen.AHitWouldKillMe, InventoryStatusTriggerTarget.Me, 1f, 300f,
                    new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Reborn)))
            });
            yield return null;
            player.Tick(0.01f);
            IMStat health = Health(player.gameObject);
            health.SetValue(health.MaxValue);
            Assert.That(player.Totals.CanCheatDeath, Is.True);
            Assert.That(player.GetComponent<MalbersStatusTarget>().Guarding, Is.True);

            MalbersHit(player.gameObject, Bag(), health.MaxValue * 5f);
            yield return null;
            Assert.That(health.Value, Is.EqualTo(health.MinValue + 1f).Within(0.01f), "Saved on 1 health.");
            Assert.That(player.Has(Effect(InventoryStatusEffectPreset.Reborn)), Is.True);
            Assert.That(player.Totals.CanCheatDeath, Is.False, "Cooling down.");
            player.SetTriggers(null);
        }

        [UnityTest]
        public IEnumerator Thorns_FindTheAttackerFromMalbersDamager()
        {
            InventoryStatusReceiver player = Player();
            yield return null;
            InventoryStatusEffectDefinition bleeding = Effect(InventoryStatusEffectPreset.Bleeding);
            player.SetTriggers(new[]
            {
                new InventoryStatusTrigger(InventoryStatusTriggerWhen.IAmStruck, InventoryStatusTriggerTarget.TheOther, 1f, 1f, new InventoryStatusEffectApplication(bleeding))
            });
            GameObject bag = Bag();
            MalbersHit(player.gameObject, bag, 5f);
            yield return null;
            InventoryStatusReceiver bagStatus = bag.GetComponent<InventoryStatusReceiver>();
            Assert.That(bagStatus, Is.Not.Null);
            Assert.That(bagStatus.Has(bleeding), Is.True, "Whoever struck the wearer bleeds.");
            player.SetTriggers(null);
        }

        [UnityTest]
        public IEnumerator Electrocuted_HappensOnTheBag_AndShowsItsCallout()
        {
            GameObject bag = Bag();
            yield return null;
            InventoryStatusWorldDisplay display = UnityEngine.Object.FindAnyObjectByType<InventoryStatusWorldDisplay>();
            Assert.That(display, Is.Not.Null, "The demo has the world status display.");
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Soaked)));
            InventoryStatusApplyResult result = InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Shocked)));
            Assert.That(result, Is.EqualTo(InventoryStatusApplyResult.Reacted));
            InventoryStatusReceiver status = bag.GetComponent<InventoryStatusReceiver>();
            Assert.That(status.Has(Effect(InventoryStatusEffectPreset.Electrocuted)), Is.True);
            Assert.That(status.Has(Effect(InventoryStatusEffectPreset.Soaked)), Is.False);
            yield return null;
            Assert.That(display.LastWord, Is.EqualTo("Electrocuted!"));
        }

        [UnityTest]
        public IEnumerator ToxicFumes_LeavesACloudThatGoesAway()
        {
            GameObject bag = Bag();
            yield return null;
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Poisoned)));
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(Effect(InventoryStatusEffectPreset.Burning)));
            yield return null;
            GameObject cloud = GameObject.Find("Toxic Fumes (Area)");
            Assert.That(cloud, Is.Not.Null, "The reaction left its cloud.");
            Assert.That(cloud.GetComponent<InventoryStatusEffectZone>(), Is.Not.Null);
            yield return new WaitForSeconds(4.3f);
            Assert.That(GameObject.Find("Toxic Fumes (Area)") == null, Is.True, "The cloud goes away after its seconds.");
        }

        [UnityTest]
        public IEnumerator Codex_ListsEverything_AndTriesAnEffectOnThePlayer()
        {
            InventoryStatusReceiver player = Player();
            yield return null;
            InventoryFeatureShowcaseController features = UnityEngine.Object.FindAnyObjectByType<InventoryFeatureShowcaseController>(FindObjectsInactive.Include);
            Assert.That(features, Is.Not.Null);
            features.OpenFeature(InventoryEffectsCodexScreen.CodexFeatureIndex);
            yield return null;
            InventoryEffectsCodexScreen codex = UnityEngine.Object.FindAnyObjectByType<InventoryEffectsCodexScreen>(FindObjectsInactive.Include);
            Assert.That(codex, Is.Not.Null);
            Assert.That(codex.IsOpen, Is.True, "Feature 15 opens the Codex.");
            Assert.That(codex.DeveloperTools, Is.True, "The demo turns on its Try it buttons.");

            codex.ShowSection(0);
            Assert.That(codex.ShownCount, Is.EqualTo(player.Catalog.Effects.Count(value => value != null)));
            codex.Select(0);
            Assert.That(codex.DetailText, Does.Contain("WHAT IT DOES"));
            codex.ShowSection(1);
            Assert.That(codex.ShownCount, Is.GreaterThanOrEqualTo(48), "Every demo enchantment is listed.");
            codex.ShowSection(2);
            Assert.That(codex.ShownCount, Is.EqualTo(15));

            codex.ShowSection(0);
            int barrier = Enumerable.Range(0, codex.ShownCount).First(i => { codex.Select(i); return codex.SelectedTitle == "Barrier"; });
            codex.Select(barrier);
            InventoryKitButton apply = codex.GetComponentsInChildren<InventoryKitButton>(true).First(button => button.name == "Primary");
            apply.button.onClick.Invoke();
            Assert.That(player.Has(Effect(InventoryStatusEffectPreset.Barrier)), Is.True, "Apply to me works.");
            features.BackOrCloseFeature();
            yield return null;
            Assert.That(codex.IsOpen, Is.False);
            player.Clear();
        }
    }
}
