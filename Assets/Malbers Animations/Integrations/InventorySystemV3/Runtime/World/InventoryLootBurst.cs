using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Flies one piece of dropped loot along a short arc from where it dropped to the spot it lands on, then hands it back
    /// to physics. The landing spot is found on the ground before it flies, so loot never falls through floors. With
    /// reduced motion the loot is placed at once.
    /// </summary>
    [InventoryDescription("Flies dropped loot to where it lands, added at runtime")]
    [DisallowMultipleComponent]
    public sealed class InventoryLootBurst : MonoBehaviour
    {
        private static readonly HashSet<Component> flying = new HashSet<Component>();

        private Vector3 from;
        private Vector3 to;
        private float delay;
        private float duration;
        private float height;
        private float elapsed;
        private Vector3 spin;
        private Rigidbody body;
        private bool wasKinematic;
        private Component owner;
        private Action landed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => flying.Clear();

        /// <summary>True while the item is still in the air.</summary>
        public static bool IsFlying(Component value) => value != null && flying.Contains(value);

        /// <summary>
        /// Flies <paramref name="target"/> from <paramref name="start"/> to <paramref name="landing"/>. <paramref name="onLanded"/>
        /// runs when it lands (at once with reduced motion).
        /// </summary>
        public static void Launch(Component target, Vector3 start, Vector3 landing, float startDelay, Action onLanded)
        {
            if (target == null) return;
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (InventoryMotion.Reduced() || settings.BurstDuration <= 0.05f || !Application.isPlaying)
            {
                target.transform.position = landing;
                onLanded?.Invoke();
                return;
            }

            InventoryLootBurst burst = target.gameObject.AddComponent<InventoryLootBurst>();
            burst.owner = target;
            burst.from = start;
            burst.to = landing;
            burst.delay = Mathf.Max(0f, startDelay);
            burst.duration = settings.BurstDuration;
            burst.height = settings.ArcHeight;
            burst.landed = onLanded;
            burst.spin = new Vector3(UnityEngine.Random.Range(-360f, 360f), UnityEngine.Random.Range(-540f, 540f), 0f);
            burst.body = target.GetComponent<Rigidbody>();
            if (burst.body != null)
            {
                burst.wasKinematic = burst.body.isKinematic;
                burst.body.isKinematic = true;
            }
            target.transform.position = start;
            flying.Add(target);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01((elapsed - delay) / duration);
            // A parabola from start to landing, peaking above the higher of the two.
            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += height * 4f * t * (1f - t);
            transform.position = position;
            if (t > 0f && t < 1f) transform.Rotate(spin * Time.deltaTime, Space.Self);
            if (t >= 1f) Land();
        }

        private void Land()
        {
            transform.position = to;
            if (body != null)
            {
                body.isKinematic = wasKinematic;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            flying.Remove(owner);
            InventoryWorldEffects.Landed(to);
            Action callback = landed;
            landed = null;
            Destroy(this);
            callback?.Invoke();
        }

        private void OnDestroy()
        {
            // Destroyed mid-air (picked up, scene unloaded): still lands where it was going.
            if (landed == null) return;
            flying.Remove(owner);
            if (owner != null) owner.transform.position = to;
            Action callback = landed;
            landed = null;
            callback?.Invoke();
        }
    }
}
