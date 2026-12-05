using System.Linq;
using NUnit.Framework;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Tracker beat ordering, which follows the QuestForge tracker's rules.</summary>
    public sealed class InventoryTrackerTests
    {
        [Test]
        public void ProgressBeatsForTheSameEntryMergeAndTheLatestTextWins()
        {
            var queue = new InventoryTrackerBeatQueue();
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "sword", "1 / 4"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "sword", "2 / 4"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "axe", "1 / 2"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "sword", "3 / 4"));

            Assert.That(queue.Beats.Select(beat => beat.Text), Is.EqualTo(new[] { "2 / 4", "1 / 2", "3 / 4" }),
                "Only back-to-back progress for one entry merges, so order across entries is kept.");
        }

        [Test]
        public void CompletionReplacesWaitingProgressAndIsNeverDropped()
        {
            var queue = new InventoryTrackerBeatQueue(3);
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "sword", "3 / 4"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "axe", "1 / 2"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Complete, "sword", "4 / 4"));
            Assert.That(queue.Beats.Select(beat => beat.Key + ":" + beat.Type),
                Is.EqualTo(new[] { "axe:Progress", "sword:Complete" }));

            queue.Enqueue(Beat(InventoryTrackerBeatType.Complete, "axe", "2 / 2"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Complete, "bow", "1 / 1"));
            queue.Enqueue(Beat(InventoryTrackerBeatType.Complete, "arrows", "5 / 5"));
            Assert.That(queue.Count, Is.EqualTo(4), "Completions stay even over capacity.");
            Assert.That(queue.Beats.All(beat => beat.Type == InventoryTrackerBeatType.Complete), Is.True);

            queue.Enqueue(Beat(InventoryTrackerBeatType.Progress, "shield", "1 / 3"));
            Assert.That(queue.Beats.Any(beat => beat.Key == "shield"), Is.False, "Over capacity, progress goes first.");

            queue.RemoveKey("bow");
            Assert.That(queue.TryDequeue(out InventoryTrackerBeat first), Is.True);
            Assert.That(first.Key, Is.EqualTo("sword"));
            Assert.That(queue.Beats.Select(beat => beat.Key), Is.EqualTo(new[] { "axe", "arrows" }));
        }

        [Test]
        public void DefaultCapacityMatchesTheQuestForgeTracker()
        {
            Assert.That(new InventoryTrackerBeatQueue().Capacity, Is.EqualTo(8));
            Assert.That(new InventoryTrackerBeatQueue(0).Capacity, Is.EqualTo(1));
        }

        private static InventoryTrackerBeat Beat(InventoryTrackerBeatType type, string key, string text) =>
            new InventoryTrackerBeat { Type = type, Key = key, Text = text };
    }
}
