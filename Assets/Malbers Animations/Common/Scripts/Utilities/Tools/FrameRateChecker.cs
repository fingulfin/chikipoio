// Last Change: 11/2/2026 10:34am
using UnityEngine;

namespace MalbersAnimations.Utilities
{
    /// <summary>
    /// https://x.com/AlexStrook/status/1732240011431383275?s=20
    /// Testing Framerates   </summary>
    [AddComponentMenu("Malbers/Utilities/Frame Rate")]
    public class FrameRateChecker : MonoBehaviour
    {
        [HelpBox]
        public string Description = "Shorcuts to limit your game framerate (Shift+F1/F2/F3/F4/F5/F6  for 10/20/30/60/120/Reset fps)";

        /// <summary> Shift + F1..F6 sets the target frame rate to 10/20/30/60/120/default (Editor only) </summary>
        void Update()
        {
#if UNITY_EDITOR
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.LeftShift))
            {
                if (Input.GetKeyDown(KeyCode.F1))
                    Application.targetFrameRate = 10;
                if (Input.GetKeyDown(KeyCode.F2))
                    Application.targetFrameRate = 20;
                if (Input.GetKeyDown(KeyCode.F3))
                    Application.targetFrameRate = 30;
                if (Input.GetKeyDown(KeyCode.F4))
                    Application.targetFrameRate = 60;
                if (Input.GetKeyDown(KeyCode.F5))
                    Application.targetFrameRate = 120;
                if (Input.GetKeyDown(KeyCode.F6))
                    Application.targetFrameRate = 0;
            }
#elif ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (keyboard != null && keyboard.leftShiftKey.isPressed)
            {
                if (keyboard.f1Key.wasPressedThisFrame)
                    Application.targetFrameRate = 10;
                if (keyboard.f2Key.wasPressedThisFrame)
                    Application.targetFrameRate = 20;
                if (keyboard.f3Key.wasPressedThisFrame)
                    Application.targetFrameRate = 30;
                if (keyboard.f4Key.wasPressedThisFrame)
                    Application.targetFrameRate = 60;
                if (keyboard.f5Key.wasPressedThisFrame)
                    Application.targetFrameRate = 120;
                if (keyboard.f6Key.wasPressedThisFrame)
                    Application.targetFrameRate = 0;
            }
#endif
#endif
        }
    }
}
