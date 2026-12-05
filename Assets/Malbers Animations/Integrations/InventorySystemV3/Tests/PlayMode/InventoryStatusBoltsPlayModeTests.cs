using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Lightning bolts (POLISHED_EFFECTS_PLAN, PE4): pooled, staggered, styled, and gone when they end.</summary>
    public sealed class InventoryStatusBoltsPlayModeTests
    {
        private GameObject host;

        [TearDown]
        public void Clean()
        {
            if (host != null) Object.Destroy(host);
        }

        private InventoryStatusParticles Player()
        {
            host = new GameObject("Bolt Test");
            return host.AddComponent<InventoryStatusParticles>();
        }

        [UnityTest]
        public IEnumerator Arc_DrawsThreeLayers_ThenGoesBackToThePool()
        {
            InventoryStatusParticles player = Player();
            player.PlayArc(new Vector3(0f, 50f, 0f), new Vector3(3f, 50f, 0f), new Color(1f, 0.95f, 0.5f));
            Assert.That(player.ArcCount, Is.EqualTo(1));
            yield return null;
            LineRenderer[] lines = host.GetComponentsInChildren<LineRenderer>();
            Assert.That(lines.Length, Is.GreaterThanOrEqualTo(3), "Glow, body and core.");
            Assert.That(lines[0].sharedMaterial, Is.EqualTo(Resources.Load<Material>(InventoryStatusBolts.GlowMaterialResource)), "No Shader.Find at runtime.");
            Assert.That(lines[1].sharedMaterial, Is.EqualTo(Resources.Load<Material>(InventoryStatusBolts.LineMaterialResource)));
            Assert.That(lines[0].enabled && lines[1].enabled && lines[2].enabled, Is.True, "Full bright at once.");
            yield return new WaitForSeconds(0.6f);
            Assert.That(player.ArcCount, Is.EqualTo(0), "Gone after its time.");
            Assert.That(host.GetComponentsInChildren<LineRenderer>().Length, Is.EqualTo(0), "Back in the pool (inactive).");

            player.PlayArc(new Vector3(0f, 50f, 0f), new Vector3(3f, 50f, 0f), Color.white);
            yield return null;
            Assert.That(host.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(lines.Length), "The pooled bolt is reused, not a new one.");
        }

        [UnityTest]
        public IEnumerator ChainBolts_StrikeOneAfterAnother()
        {
            InventoryStatusParticles player = Player();
            player.PlayArc(new Vector3(0f, 50f, 0f), new Vector3(3f, 50f, 0f), Color.white, 0f);
            player.PlayArc(new Vector3(0f, 50f, 0f), new Vector3(0f, 50f, 3f), Color.white, 0.3f);
            yield return null;
            int lit = 0;
            foreach (LineRenderer line in host.GetComponentsInChildren<LineRenderer>()) if (line.enabled) lit++;
            Assert.That(player.ArcCount, Is.EqualTo(2));
            Assert.That(lit, Is.LessThanOrEqualTo(3 * 4), "Only the first bolt (and its forks) is drawn; the second waits.");
            yield return new WaitForSeconds(0.35f);
            Assert.That(player.ArcCount, Is.EqualTo(2), "The second is still striking.");
        }

        [UnityTest]
        public IEnumerator SkyBolt_Plays_AndFlashesWhereItLands()
        {
            InventoryStatusParticles player = Player();
            int before = player.PlayedCount;
            player.PlayBolt(new Vector3(0f, 62f, 0f), new Vector3(0f, 50f, 0f), Color.white, InventoryBoltStyle.Sky);
            yield return null;
            yield return null;
            Assert.That(player.ArcCount, Is.EqualTo(1));
            Assert.That(player.PlayedCount, Is.GreaterThan(before), "A flash plays where it lands.");
            Assert.That(player.LastPosition.y, Is.GreaterThan(50f), "On the side facing the sky, not inside the body.");
        }
    }
}
