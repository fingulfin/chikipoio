using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Connects status effects to any character without code: each change is a UnityEvent (speed multiplier, damage
    /// a second, rooted, stunned…) you can wire to your own components.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Status Effects (UnityEvents)")]
    public sealed class InventoryStatusUnityEventsTarget : MonoBehaviour, IInventoryStatusTarget
    {
        [Serializable] public sealed class FloatEvent : UnityEngine.Events.UnityEvent<float> { }
        [Serializable] public sealed class BoolEvent : UnityEngine.Events.UnityEvent<bool> { }
        [Serializable] public sealed class TickEvent : UnityEngine.Events.UnityEvent<string, float> { }

        [Tooltip("Movement speed multiplier (1 is normal).")]
        public FloatEvent onMoveMultiplier = new FloatEvent();
        public BoolEvent onRooted = new BoolEvent();
        public BoolEvent onStunned = new BoolEvent();
        [Tooltip("Damage dealt multiplier (1 is normal).")]
        public FloatEvent onDamageDealtMultiplier = new FloatEvent();
        [Tooltip("Damage taken multiplier (1 is normal).")]
        public FloatEvent onDamageTakenMultiplier = new FloatEvent();
        [Tooltip("Damage from an effect: the stat and the amount, once a second.")]
        public TickEvent onTickDamage = new TickEvent();
        [Tooltip("Healing from an effect: the stat and the amount, once a second.")]
        public TickEvent onTickHeal = new TickEvent();

        public void ApplyTotals(InventoryStatusTotals totals)
        {
            if (totals == null) return;
            onMoveMultiplier.Invoke(totals.MoveMultiplier);
            onRooted.Invoke(totals.Rooted);
            onStunned.Invoke(totals.Stunned);
            onDamageDealtMultiplier.Invoke(totals.DamageDealtMultiplier);
            onDamageTakenMultiplier.Invoke(totals.DamageTakenMultiplier);
        }

        public void ApplyTick(in InventoryStatusTick tick)
        {
            if (tick.IsHeal) onTickHeal.Invoke(tick.StatId, tick.Amount);
            else onTickDamage.Invoke(tick.StatId, tick.Amount);
        }
    }
}
