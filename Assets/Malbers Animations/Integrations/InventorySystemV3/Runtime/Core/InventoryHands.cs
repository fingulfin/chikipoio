using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Something that can say the player's hands are busy (attacking, aiming, drawing a weapon).</summary>
    public interface IInventoryHandsBusy
    {
        bool HandsBusy { get; }
    }

    /// <summary>
    /// Whether the player can change weapons right now. Integrations register while enabled; the Malbers Super Item
    /// bridge does. Swapping hands during gameplay waits until the hands are free.
    /// </summary>
    public static class InventoryHands
    {
        private static readonly List<IInventoryHandsBusy> sources = new List<IInventoryHandsBusy>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => sources.Clear();

        public static void Register(IInventoryHandsBusy source)
        {
            if (source != null && !sources.Contains(source)) sources.Add(source);
        }

        public static void Unregister(IInventoryHandsBusy source) => sources.Remove(source);

        public static bool Busy
        {
            get
            {
                for (int i = sources.Count - 1; i >= 0; i--)
                {
                    if (sources[i] is Object unity && unity == null) { sources.RemoveAt(i); continue; }
                    if (sources[i].HandsBusy) return true;
                }
                return false;
            }
        }
    }
}
