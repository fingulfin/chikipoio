using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Station window logic that does not need a scene: the timing minigame and appended enum values.</summary>
    public sealed class InventoryStationWindowTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        [Test]
        public void Minigame_OneWayStopsAtTheEndAndScoresTheWindow()
        {
            InventoryRecipeDefinition recipe = Recipe(InventoryCookingPolicy.OneWayTiming, InventoryRecipeDifficulty.Normal, 2f);
            var minigame = new InventoryCookingMinigame();
            minigame.Start(recipe, 0.5f);

            Assert.That(minigame.IsRunning, Is.True);
            Assert.That(minigame.WindowEnd - minigame.WindowStart, Is.EqualTo(recipe.PerfectWindowWidth).Within(0.0001f));
            Assert.That(minigame.WindowStart, Is.GreaterThanOrEqualTo(InventoryCookingMinigame.WindowMinimum - 0.0001f));
            Assert.That(minigame.WindowEnd, Is.LessThanOrEqualTo(InventoryCookingMinigame.WindowMaximum + 0.0001f));

            minigame.Tick(10f);
            Assert.That(minigame.Normalized, Is.EqualTo(1f), "One-way timing stops at the end.");
            Assert.That(minigame.Finish(), Is.False, "Stopping past the window is a normal result.");
            Assert.That(minigame.IsRunning, Is.False);

            minigame.Start(recipe, 0.5f);
            float centre = (minigame.WindowStart + minigame.WindowEnd) * 0.5f;
            minigame.Tick(centre * recipe.CookDuration);
            Assert.That(minigame.IsInsideWindow, Is.True);
            Assert.That(minigame.Finish(), Is.True, "Stopping inside the window is perfect.");
        }

        [Test]
        public void Minigame_OscillatingBouncesAndCancelScoresNothing()
        {
            InventoryRecipeDefinition recipe = Recipe(InventoryCookingPolicy.OscillatingTiming, InventoryRecipeDifficulty.Hard, 1f);
            var minigame = new InventoryCookingMinigame();
            minigame.Start(recipe, 0f);
            Assert.That(minigame.WindowStart, Is.EqualTo(InventoryCookingMinigame.WindowMinimum).Within(0.0001f),
                "A zero sample places the window at the lowest allowed position.");

            minigame.Tick(1f);
            Assert.That(minigame.Normalized, Is.EqualTo(1f));
            minigame.Tick(0.25f);
            Assert.That(minigame.Normalized, Is.EqualTo(0.75f).Within(0.0001f), "Oscillating timing reverses at the end.");
            minigame.Tick(5f);
            Assert.That(minigame.Normalized, Is.EqualTo(0f), "It reverses again at the start.");

            minigame.Cancel();
            Assert.That(minigame.IsRunning, Is.False);
            Assert.That(minigame.Finish(), Is.False, "A cancelled round never scores.");
        }

        [Test]
        public void AppendedEnumValues_KeepExistingOrdinals()
        {
            Assert.That((int)InventoryUIScreenState.Locked, Is.EqualTo(8));
            Assert.That((int)InventoryUIScreenState.Station, Is.EqualTo(9));
            Assert.That((int)InventoryInputCommand.FocusActions, Is.EqualTo(11));
            Assert.That((int)InventoryInputCommand.Pin, Is.EqualTo(12));
            Assert.That((int)InventoryInputCommand.Secondary, Is.EqualTo(13));
            Assert.That((int)InventoryInteractionKind.Other, Is.EqualTo(7));
            Assert.That((int)InventoryInteractionKind.Station, Is.EqualTo(8));
            Assert.That(InventoryStationWindowController.Roman(2), Is.EqualTo("II"));
        }

        private InventoryRecipeDefinition Recipe(InventoryCookingPolicy policy, InventoryRecipeDifficulty difficulty, float duration)
        {
            var output = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            created.Add(output);
            var recipe = ScriptableObject.CreateInstance<InventoryRecipeDefinition>();
            created.Add(recipe);
            recipe.EditorSetData("r", "r", "r", null, output, output, 1, new InventoryRecipeIngredient[0], duration, true);
            recipe.EditorSetPresentation(InventoryItemRarity.Common, difficulty, policy);
            return recipe;
        }
    }
}
