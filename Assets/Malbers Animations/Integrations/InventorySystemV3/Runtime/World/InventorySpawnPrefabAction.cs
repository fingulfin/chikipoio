using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that places a prefab in front of the player: a campfire kit places a campfire, a flare fires a flare.
    /// It lands on the ground (the same check as dropped loot). Spawned objects belong to the game and aren't saved.
    /// </summary>
    [CreateAssetMenu(fileName = "Spawn", menuName = "Malbers/Inventory V3/Actions/Spawn", order = 67)]
    public sealed class InventorySpawnPrefabAction : InventoryItemAction
    {
        [SerializeField] private GameObject prefab;
        [Tooltip("Metres in front of the player.")]
        [SerializeField, Min(0f)] private float distance = 2f;
        [Tooltip("Metres above the spot (or above the ground).")]
        [SerializeField] private float height;
        [Tooltip("Put it on the ground under that spot.")]
        [SerializeField] private bool onGround = true;
        [Tooltip("Turn it to face the player.")]
        [SerializeField] private bool facePlayer = true;
        [Tooltip("Removed after this many seconds. 0 keeps it.")]
        [SerializeField, Min(0f)] private float lifetime;

        public GameObject Prefab => prefab;

        public override string Description => prefab == null
            ? InventoryLocalization.Get("inventory-v3.action.spawn.none", "Places a prefab (choose one).")
            : InventoryLocalization.Format("inventory-v3.action.spawn", "Places {0}.", prefab.name);

        public override string SetupProblem => prefab == null ? "Choose the prefab to place." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            reason = prefab == null ? "Choose the prefab to place." : string.Empty;
            return prefab != null;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            if (prefab == null) return;
            Transform player = InventoryLootRuntime.PlayerTransform;
            if (player == null && context.Actor != null) player = context.Actor.transform;
            Vector3 origin = player != null ? player.position : Vector3.zero;
            Vector3 forward = player != null ? Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Vector3 spot = origin + forward * distance;
            spot = onGround ? InventoryLootDeliveryService.GroundPoint(spot, origin, context.Actor, 0f) + Vector3.up * height : spot + Vector3.up * height;
            Quaternion rotation = facePlayer ? Quaternion.LookRotation(-forward, Vector3.up) : Quaternion.LookRotation(forward, Vector3.up);
            GameObject placed = Instantiate(prefab, spot, rotation);
            if (lifetime > 0f) Destroy(placed, lifetime);
        }

#if UNITY_EDITOR
        public void EditorSet(GameObject value, float metres = 2f, bool ground = true, float seconds = 0f)
        {
            prefab = value;
            distance = metres;
            onGround = ground;
            lifetime = seconds;
        }
#endif
    }
}
