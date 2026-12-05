using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public static class InventoryAccessibility
    {
        public static event Action<string, string> Announced;
        public static void Announce(string semanticId, string text) => Announced?.Invoke(semanticId, text);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Announced = null;
    }

}
