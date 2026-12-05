using MalbersAnimations.InventorySystem.V3.Integrations;
using NUnit.Framework;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The optional Malbers progression sample compiles in the integration assembly and levels by XP.</summary>
    public sealed class InventoryProgressionSampleTests
    {
        [Test]
        public void LevelFor_DividesXpAndClampsToTheMaximum()
        {
            Assert.That(MalbersCraftingProgression.LevelFor(0f, 100f, 50), Is.Zero);
            Assert.That(MalbersCraftingProgression.LevelFor(99f, 100f, 50), Is.Zero);
            Assert.That(MalbersCraftingProgression.LevelFor(250f, 100f, 50), Is.EqualTo(2));
            Assert.That(MalbersCraftingProgression.LevelFor(99999f, 100f, 50), Is.EqualTo(50));
            Assert.That(MalbersCraftingProgression.LevelFor(-5f, 100f, 50), Is.Zero);
            Assert.That(typeof(IInventoryCraftingProgression).IsAssignableFrom(typeof(MalbersCraftingProgression)), Is.True);
        }
    }
}
