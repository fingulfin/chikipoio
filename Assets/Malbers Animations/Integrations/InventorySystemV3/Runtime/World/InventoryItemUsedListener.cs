using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Put on a scene object that reacts when an item is used: a door that opens when the Cellar Key is used near it, a
    /// shrine that lights when an offering is used. It hears every use of that item (bag, hotbar or a sequence), so the item
    /// needs no action at all. Wire <b>On Used</b> to the door as usual.
    /// </summary>
    [AddComponentMenu("Malbers Animations/Inventory V3/Item Used Listener")]
    [InventoryDescription("Reacts when an item is used near it (a key opens this door)")]
    public sealed class InventoryItemUsedListener : MonoBehaviour
    {
        [Tooltip("The item whose use this reacts to.")]
        [SerializeField] private InventoryItemDefinition item;
        [Tooltip("Only react when the one using it is this close (metres). 0 reacts anywhere.")]
        [SerializeField, Min(0f)] private float range = 3f;
        [Tooltip("React only the first time.")]
        [SerializeField] private bool onceOnly;
        [SerializeField] private UnityEvent onUsed = new UnityEvent();
        [Tooltip("Also passes the one who used it.")]
        [SerializeField] private UnityEvent<GameObject> onUsedBy = new UnityEvent<GameObject>();

        private bool fired;

        public InventoryItemDefinition Item => item;
        public float Range => range;
        public UnityEvent OnUsed => onUsed;
        public bool HasFired => fired;

        private void OnEnable() => InventoryItemEvents.Used += HandleUsed;
        private void OnDisable() => InventoryItemEvents.Used -= HandleUsed;

        private void HandleUsed(InventoryItemDefinition used, GameObject actor)
        {
            if (item == null || used != item || onceOnly && fired) return;
            if (range > 0f && (actor == null || (actor.transform.position - transform.position).sqrMagnitude > range * range)) return;
            fired = true;
            onUsed.Invoke();
            onUsedBy.Invoke(actor);
        }

        private void OnDrawGizmosSelected()
        {
            if (range <= 0f) return;
            Gizmos.color = new Color(1f, 0.85f, 0.25f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, range);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryItemDefinition value, float distance, bool once = false)
        {
            item = value;
            range = Mathf.Max(0f, distance);
            onceOnly = once;
        }
#endif
    }
}
