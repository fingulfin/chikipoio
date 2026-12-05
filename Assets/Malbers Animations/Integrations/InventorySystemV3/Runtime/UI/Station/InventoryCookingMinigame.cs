using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Timing minigame shared by recipes whose presentation is Minigame. A marker travels from 0 to 1 over the cook
    /// duration (one-way stops at the end; oscillating bounces between the ends). Finishing while the marker is inside
    /// the perfect window yields the perfect output. Pure and clock-driven so it can be tested without a scene.
    /// </summary>
    public sealed class InventoryCookingMinigame
    {
        public const float WindowMinimum = 0.28f;
        public const float WindowMaximum = 0.88f;

        private float elapsed;
        private bool forward = true;

        public bool IsRunning { get; private set; }
        public InventoryCookingPolicy Policy { get; private set; }
        public float Duration { get; private set; } = 1f;
        public float WindowStart { get; private set; }
        public float WindowEnd { get; private set; }
        /// <summary>Marker position from 0 to 1.</summary>
        public float Normalized => Duration <= 0f ? 1f : Mathf.Clamp01(elapsed / Duration);
        public bool IsInsideWindow => Normalized >= WindowStart && Normalized <= WindowEnd;

        /// <summary>Starts a round. <paramref name="centreSample"/> (0..1) places the perfect window within its allowed range.</summary>
        public void Start(InventoryRecipeDefinition recipe, float centreSample)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            Policy = recipe.CookingPolicy;
            Duration = recipe.CookDuration;
            float width = recipe.PerfectWindowWidth;
            float low = WindowMinimum + width * 0.5f, high = WindowMaximum - width * 0.5f;
            float centre = Mathf.Lerp(low, high, Mathf.Clamp01(centreSample));
            WindowStart = centre - width * 0.5f;
            WindowEnd = centre + width * 0.5f;
            elapsed = 0f;
            forward = true;
            IsRunning = true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRunning || deltaTime <= 0f) return;
            if (Policy == InventoryCookingPolicy.OscillatingTiming)
            {
                elapsed += (forward ? 1f : -1f) * deltaTime;
                if (elapsed >= Duration) { elapsed = Duration; forward = false; }
                else if (elapsed <= 0f) { elapsed = 0f; forward = true; }
            }
            else
            {
                elapsed = Mathf.Min(Duration, elapsed + deltaTime);
            }
        }

        /// <summary>Ends the round and reports whether the marker stopped inside the perfect window.</summary>
        public bool Finish()
        {
            bool perfect = IsRunning && IsInsideWindow;
            IsRunning = false;
            return perfect;
        }

        public void Cancel() => IsRunning = false;
    }
}
