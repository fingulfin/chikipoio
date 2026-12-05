using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Something another system draws in the top-right corner, such as a quest tracker. Inventory V3's pinned recipes and
    /// toasts move down below it. Register with <see cref="InventoryHudObstructions"/> while it is shown.
    /// </summary>
    public interface IInventoryHudObstruction
    {
        /// <summary>The obstruction's screen rect in pixels (origin bottom left), or false when nothing is shown.</summary>
        bool TryGetScreenRect(out Rect screenRect);
    }

    /// <summary>The registered <see cref="IInventoryHudObstruction"/> providers.</summary>
    public static class InventoryHudObstructions
    {
        private static readonly List<IInventoryHudObstruction> providers = new List<IInventoryHudObstruction>();

        // Play mode without a domain reload keeps statics: providers register again when they enable.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => providers.Clear();

        public static IReadOnlyList<IInventoryHudObstruction> Providers => providers;

        public static void Register(IInventoryHudObstruction provider)
        {
            if (provider != null && !providers.Contains(provider)) providers.Add(provider);
        }

        public static void Unregister(IInventoryHudObstruction provider) => providers.Remove(provider);

        /// <summary>
        /// How far below the top of the screen, in pixels, the lowest obstruction in the top-right quarter reaches, or 0.
        /// </summary>
        public static float TopRightDepth(Vector2 screenSize)
        {
            float depth = 0f;
            for (int i = providers.Count - 1; i >= 0; i--)
            {
                IInventoryHudObstruction provider = providers[i];
                if (provider == null || provider is Object unity && unity == null)
                {
                    providers.RemoveAt(i);
                    continue;
                }
                if (!provider.TryGetScreenRect(out Rect rect) || rect.height <= 1f) continue;
                bool topRight = rect.xMax > screenSize.x * 0.5f && rect.yMax > screenSize.y * 0.5f;
                if (topRight) depth = Mathf.Max(depth, screenSize.y - rect.yMin);
            }
            return depth;
        }
    }
}
