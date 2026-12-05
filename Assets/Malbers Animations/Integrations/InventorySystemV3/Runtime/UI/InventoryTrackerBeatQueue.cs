using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a tracker beat shows.</summary>
    public enum InventoryTrackerBeatType
    {
        /// <summary>A tracked entry's progress changed (3 / 4 → 4 / 4 ore): update the text with a small pulse.</summary>
        Progress,
        /// <summary>A tracked entry is complete (every material gathered): mark it with a tick, pop, and hold.</summary>
        Complete
    }

    /// <summary>One queued tracker moment.</summary>
    public sealed class InventoryTrackerBeat
    {
        public InventoryTrackerBeatType Type;
        /// <summary>The tracked entry, such as a recipe ID.</summary>
        public string Key = string.Empty;
        /// <summary>The text to show once the beat plays.</summary>
        public string Text = string.Empty;
    }

    /// <summary>
    /// Orders HUD tracker beats, following the QuestForge tracker's rules so both HUDs behave alike. Progress beats for
    /// the same entry merge (the latest text wins). A completion replaces waiting progress for its entry, and
    /// completions are never dropped. Over capacity, the oldest progress beat goes first. Pure C#, so it is unit-testable.
    /// </summary>
    public sealed class InventoryTrackerBeatQueue
    {
        public const int DefaultCapacity = 8;

        private readonly List<InventoryTrackerBeat> beats = new List<InventoryTrackerBeat>();

        public InventoryTrackerBeatQueue(int capacity = DefaultCapacity)
        {
            Capacity = capacity < 1 ? 1 : capacity;
        }

        public int Count => beats.Count;
        public int Capacity { get; }
        public IReadOnlyList<InventoryTrackerBeat> Beats => beats;

        public void Enqueue(InventoryTrackerBeat beat)
        {
            if (beat == null) return;
            if (beat.Type == InventoryTrackerBeatType.Progress && beats.Count > 0)
            {
                InventoryTrackerBeat last = beats[beats.Count - 1];
                if (last.Type == InventoryTrackerBeatType.Progress && last.Key == beat.Key)
                {
                    last.Text = beat.Text;
                    return;
                }
            }

            if (beat.Type == InventoryTrackerBeatType.Complete)
                beats.RemoveAll(value => value.Type == InventoryTrackerBeatType.Progress && value.Key == beat.Key);

            beats.Add(beat);
            while (beats.Count > Capacity)
            {
                int oldestProgress = beats.FindIndex(value => value.Type == InventoryTrackerBeatType.Progress);
                if (oldestProgress < 0) break;
                beats.RemoveAt(oldestProgress);
            }
        }

        public bool TryDequeue(out InventoryTrackerBeat beat)
        {
            if (beats.Count == 0)
            {
                beat = null;
                return false;
            }

            beat = beats[0];
            beats.RemoveAt(0);
            return true;
        }

        /// <summary>Drops every waiting beat for an entry that is no longer tracked.</summary>
        public void RemoveKey(string key) => beats.RemoveAll(value => value.Key == key);

        public void Clear() => beats.Clear();
    }
}
