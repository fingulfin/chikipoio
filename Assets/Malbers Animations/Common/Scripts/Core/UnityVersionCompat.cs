using UnityEngine;

#if UNITY_6000_0_OR_NEWER
using UnityEngine.Audio;
#else
using AudioResource = UnityEngine.AudioClip;
#endif

namespace MalbersAnimations
{
    /// <summary>
    /// Bridges the Unity 6 API renames so the same scripts compile on Unity 2022.3 LTS and Unity 6.
    /// Rigidbody: velocity/drag/angularDrag (2022) → linearVelocity/linearDamping/angularDamping (6).
    /// AudioSource: clip (2022) → resource (6).
    /// </summary>
    public static class UnityVersionCompat
    {
        /// <summary> Animator update mode that runs in FixedUpdate (Unity 6: Fixed, Unity 2022: AnimatePhysics) </summary>
        public const AnimatorUpdateMode AnimatorFixed =
#if UNITY_6000_0_OR_NEWER
            AnimatorUpdateMode.Fixed;
#else
            AnimatorUpdateMode.AnimatePhysics;
#endif

#if UNITY_6000_0_OR_NEWER
        public static Vector3 GetLinearVelocity(this Rigidbody rb) => rb.linearVelocity;
        public static void SetLinearVelocity(this Rigidbody rb, Vector3 value) => rb.linearVelocity = value;
        public static float GetLinearDamping(this Rigidbody rb) => rb.linearDamping;
        public static void SetLinearDamping(this Rigidbody rb, float value) => rb.linearDamping = value;
        public static float GetAngularDamping(this Rigidbody rb) => rb.angularDamping;
        public static void SetAngularDamping(this Rigidbody rb, float value) => rb.angularDamping = value;

        public static AudioResource GetResource(this AudioSource source) => source.resource;
        public static void SetResource(this AudioSource source, AudioResource value) => source.resource = value;
#else
        public static Vector3 GetLinearVelocity(this Rigidbody rb) => rb.velocity;
        public static void SetLinearVelocity(this Rigidbody rb, Vector3 value) => rb.velocity = value;
        public static float GetLinearDamping(this Rigidbody rb) => rb.drag;
        public static void SetLinearDamping(this Rigidbody rb, float value) => rb.drag = value;
        public static float GetAngularDamping(this Rigidbody rb) => rb.angularDrag;
        public static void SetAngularDamping(this Rigidbody rb, float value) => rb.angularDrag = value;

        public static AudioResource GetResource(this AudioSource source) => source.clip;
        public static void SetResource(this AudioSource source, AudioResource value) => source.clip = value;
#endif
    }
}
