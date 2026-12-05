using System.Collections.Generic;
using MalbersAnimations.InputSystem;
using UnityEngine;

namespace MalbersAnimations.Controls.Malbers
{
    /// <summary>
    /// Pauses the Malbers camera's own input (<see cref="MInputLinkLook"/>: look and mouse-wheel zoom) while a product's
    /// screen is open, so scrolling a list doesn't zoom the camera behind it (and a camera frozen by the screen doesn't
    /// jump by the queued zoom when it closes). Several products can hold it at once; the camera input comes back when the
    /// last one lets go, and only what was paused here is turned back on.
    /// </summary>
    public static class MalbersCameraInput
    {
        private static readonly HashSet<object> holders = new HashSet<object>();
        private static readonly List<MInputLinkLook> paused = new List<MInputLinkLook>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            holders.Clear();
            paused.Clear();
        }

        /// <summary>True while any product holds the camera input paused.</summary>
        public static bool IsPaused => holders.Count > 0;

        /// <summary>Pauses the camera input for <paramref name="holder"/> (a screen, a blocker). Safe to call again.</summary>
        public static void Pause(object holder)
        {
            if (holder == null || !holders.Add(holder) || holders.Count > 1) return;
            foreach (MInputLinkLook look in Object.FindObjectsByType<MInputLinkLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (look == null || !look.enabled) continue;
                look.enabled = false;
                paused.Add(look);
                // The camera would otherwise keep turning on the last value it read.
                look.look.Value = Vector2.zero;
                look.OnLookValue.Invoke(Vector2.zero);
            }
        }

        /// <summary>Lets go for <paramref name="holder"/>; the camera input comes back when nothing holds it.</summary>
        public static void Resume(object holder)
        {
            if (holder == null || !holders.Remove(holder) || holders.Count > 0) return;
            foreach (MInputLinkLook look in paused)
                if (look != null) look.enabled = true;
            paused.Clear();
        }
    }
}
