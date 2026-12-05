#if MALBERS_QUESTFORGE
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Tests
{
    /// <summary>The bridge attaches itself at runtime, so it never has to be saved into V3's shipped prefabs and scenes.</summary>
    public sealed class InventoryQuestForgeAutoBridgeTests
    {
        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        [Test]
        public void Attach_AddsTheBridgeAndHudObstructionOnce()
        {
            host = new GameObject("Screens");
            var screens = host.AddComponent<InventoryUIStateCoordinator>();
            InventoryQuestForgeAutoBridge.Attach(screens);
            InventoryQuestForgeAutoBridge.Attach(screens);
            Assert.That(host.GetComponents<InventoryQuestForgeScreenBridge>().Length, Is.EqualTo(1));
            Assert.That(host.GetComponents<InventoryQuestForgeHudObstruction>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Attach_LeavesAHandPlacedBridgeAlone()
        {
            host = new GameObject("Screens");
            var screens = host.AddComponent<InventoryUIStateCoordinator>();
            var bridge = host.AddComponent<InventoryQuestForgeScreenBridge>();
            bridge.enabled = false;
            InventoryQuestForgeAutoBridge.Attach(screens);
            Assert.That(host.GetComponents<InventoryQuestForgeScreenBridge>(), Is.EqualTo(new[] { bridge }));
            Assert.That(host.GetComponent<InventoryQuestForgeHudObstruction>(), Is.Null);
        }
    }
}
#endif
