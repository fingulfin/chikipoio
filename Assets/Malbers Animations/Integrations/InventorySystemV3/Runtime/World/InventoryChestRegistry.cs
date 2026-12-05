using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    public static class InventoryChestRegistry
    {
        private static readonly List<InventoryChest> ChestsInternal = new List<InventoryChest>();
        public static IReadOnlyList<InventoryChest> Chests => ChestsInternal;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => ChestsInternal.Clear();

        internal static void Register(InventoryChest chest)
        {
            if (chest != null && !ChestsInternal.Contains(chest)) ChestsInternal.Add(chest);
        }

        internal static void Unregister(InventoryChest chest) => ChestsInternal.Remove(chest);

        public static int GetTotalQuantity(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return 0;
            int total = 0;
            for (int i = ChestsInternal.Count - 1; i >= 0; i--)
            {
                InventoryChest chest = ChestsInternal[i];
                if (chest == null) { ChestsInternal.RemoveAt(i); continue; }
                if (chest.Container != null) total += chest.Container.GetTotalQuantity(itemId);
            }
            return total;
        }
    }
}
