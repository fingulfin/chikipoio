using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Converts Malbers Pickable.OnPicked into a V3 inventory pickup without introducing
    /// any V2 inventory component or item asset dependency.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Pickable), typeof(InventoryWorldItem))]
    public sealed class MalbersWorldPickupBridge : MonoBehaviour
    {
        private Pickable pickable;
        private InventoryWorldItem worldItem;

        private void Awake()
        {
            pickable = GetComponent<Pickable>();
            worldItem = GetComponent<InventoryWorldItem>();
        }

        private void OnEnable()
        {
            if (pickable != null) pickable.OnPicked.AddListener(HandlePicked);
        }

        private void OnDisable()
        {
            if (pickable != null) pickable.OnPicked.RemoveListener(HandlePicked);
        }

        private void HandlePicked(GameObject collector)
        {
            MalbersInventoryPlayerBridge player = collector != null
                ? collector.GetComponentInParent<MalbersInventoryPlayerBridge>() ??
                  collector.GetComponentInChildren<MalbersInventoryPlayerBridge>()
                : null;
            InventoryV3Controller inventory = player != null
                ? player.Inventory
                : collector != null
                    ? collector.GetComponentInParent<InventoryV3Controller>() ??
                      collector.GetComponentInChildren<InventoryV3Controller>()
                    : null;
            if (inventory != null) worldItem.PickUpInto(inventory);
            else worldItem.PickUp();
        }
    }
}
