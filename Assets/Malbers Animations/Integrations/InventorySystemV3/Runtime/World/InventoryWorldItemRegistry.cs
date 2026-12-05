using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Domain-reload-safe registry of active world item pickups. Pickups register on enable and
    /// unregister on disable so proximity systems (world pickup prompts, nearest-target resolution)
    /// can enumerate them without per-frame physics scans. This registry never owns item state; it
    /// only tracks which pickups are currently present in the scene.
    /// </summary>
    public static class InventoryWorldItemRegistry
    {
        private static readonly List<InventoryWorldItem> items = new List<InventoryWorldItem>();

        public static IReadOnlyList<InventoryWorldItem> Items => items;

        public static void Register(InventoryWorldItem item)
        {
            if (item != null && !items.Contains(item)) items.Add(item);
        }

        public static void Unregister(InventoryWorldItem item)
        {
            items.Remove(item);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => items.Clear();
    }
}
