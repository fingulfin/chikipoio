using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryWorldDropService : MonoBehaviour
    {
        [SerializeField] private Transform dropOrigin;
        [SerializeField] private Vector3 localOffset = new Vector3(0f, 0.5f, 1.2f);
        [SerializeField] private float outwardForce = 1.5f;
        [Tooltip("Inventory spawned pickups are collected back into. Auto-resolved when left empty.")]
        [SerializeField] private InventoryV3Controller targetInventory;

        private InventoryV3Controller ResolveTargetInventory()
        {
            if (targetInventory != null) return targetInventory;
            targetInventory = GetComponent<InventoryV3Controller>();
            if (targetInventory == null) targetInventory = FindAnyObjectByType<InventoryV3Controller>();
            return targetInventory;
        }

        public InventoryWorldItem Spawn(
            InventoryItemDefinition item,
            int quantity,
            int durability,
            string instanceId,
            long acquiredOrder = 0)
        {
            if (item == null || quantity <= 0)
            {
                return null;
            }

            Transform origin = dropOrigin != null ? dropOrigin : transform;
            Vector3 position = origin.TransformPoint(localOffset);
            return SpawnAt(item, quantity, durability, instanceId, position, origin.rotation, origin.forward,
                acquiredOrder);
        }

        public InventoryWorldItem SpawnAt(
            InventoryItemDefinition item,
            int quantity,
            int durability,
            string instanceId,
            Vector3 position,
            Quaternion rotation,
            Vector3 outwardDirection,
            long acquiredOrder = 0)
        {
            if (item == null || quantity <= 0)
            {
                return null;
            }

            InventoryWorldItem worldItem = CreateWorldItem(item, position, rotation);
            worldItem.Initialize(item, quantity, durability, instanceId, ResolveTargetInventory(), acquiredOrder);
            Rigidbody body = worldItem.GetComponent<Rigidbody>();
            if (body != null && outwardForce > 0f)
            {
                body.AddForce(outwardDirection.normalized * outwardForce, ForceMode.VelocityChange);
            }

            return worldItem;
        }

        /// <summary>The item's world prefab (or a plain stand-in) with an Inventory World Item on it, not yet initialised.</summary>
        public static InventoryWorldItem CreateWorldItem(InventoryItemDefinition item, Vector3 position, Quaternion rotation)
        {
            if (item == null) return null;
            GameObject instance = item.WorldPrefab != null
                ? Instantiate(item.WorldPrefab, position, rotation)
                : CreateFallback(item, position);
            InventoryWorldItem worldItem = instance.GetComponent<InventoryWorldItem>();
            if (worldItem == null) worldItem = instance.AddComponent<InventoryWorldItem>();
            // Every dropped item can be picked up again, even one without an authored prefab.
            if (instance.GetComponent<InventoryWorldInteractable>() == null)
                instance.AddComponent<InventoryWorldInteractable>().Configure(InventoryInteractionKind.Item, item.DisplayName, string.Empty, worldItem);
            return worldItem;
        }

        private static GameObject CreateFallback(InventoryItemDefinition item, Vector3 position)
        {
            // When an item has no authored world prefab, drop a small solid 3D object so it still
            // reads as a real world item rather than a flat 2D sprite lying on the ground. The
            // preferred path is an authored WorldPrefab; this is only a safety net.
            GameObject result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = item.DisplayName + " World Item";
            result.transform.position = position;
            result.transform.localScale = Vector3.one * 0.3f;
            result.transform.rotation = Random.rotationUniform;

            Renderer renderer = result.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color tint = new Color(0.62f, 0.56f, 0.48f, 1f);
                Material material = renderer.material;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            }

            result.AddComponent<Rigidbody>();
            return result;
        }

#if UNITY_EDITOR
        public void EditorConfigure(Transform origin)
        {
            dropOrigin = origin;
        }
#endif
    }
}
