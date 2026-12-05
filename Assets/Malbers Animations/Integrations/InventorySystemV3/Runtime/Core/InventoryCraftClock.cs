using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Which time a workbench's timed queues run on.</summary>
    public enum InventoryCraftClockMode
    {
        /// <summary>Wall-clock time. Queues keep working while the game is closed and catch up on load.</summary>
        RealTime,
        /// <summary>Time spent playing. It is saved with the workbench and does not advance while the game is closed.</summary>
        PlayTime
    }

    /// <summary>A source of time, in seconds, for timed crafting. Only differences between readings matter.</summary>
    public interface IInventoryGameClock
    {
        double Now { get; }
    }

    /// <summary>Wall-clock seconds (UTC), so time passed while the game was closed counts.</summary>
    public sealed class InventoryRealTimeClock : IInventoryGameClock
    {
        public double Now => DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond;
    }

    /// <summary>Seconds of play, advanced by its owner and restored from saves.</summary>
    public sealed class InventoryPlayTimeClock : IInventoryGameClock
    {
        public double Now { get; set; }

        public void Advance(double seconds)
        {
            if (seconds > 0) Now += seconds;
        }
    }
}
