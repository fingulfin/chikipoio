using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryInteractionKind
    {
        Item,
        Chest,
        Loot,
        Shop,
        Cooking,
        Currency,
        Dialogue,
        Other,
        // Appended: never reorder, values are serialized.
        Station
    }

    [DisallowMultipleComponent]
    public sealed class InventoryWorldInteractable : MonoBehaviour
    {
        [SerializeField] private InventoryInteractionKind kind;
        [SerializeField] private string title = "Interact";
        [SerializeField, TextArea] private string description;
        [SerializeField] private InventoryWorldItem worldItem;
        [SerializeField] private InventoryChest chest;
        [SerializeField] private InventoryLootBag lootBag;
        [SerializeField] private InventoryVendor vendor;
        [SerializeField] private InventoryCookingStation cookingStation;
        [SerializeField] private InventoryCraftingStation craftingStation;
        [SerializeField] private InventoryCurrencyPickup currencyPickup;
        [SerializeField] private UnityEvent onInteract = new UnityEvent();

        public InventoryInteractionKind Kind => kind;
        public string Title => title;
        public string Description => description;
        public InventoryChest Chest => chest;
        public InventoryCraftingStation CraftingStation => craftingStation;
        public InventoryVendor Vendor => vendor;
        public InventoryLootBag LootBag => lootBag;

        /// <summary>Uses the target that matches <see cref="Kind"/> (a target left over from another kind is ignored), then raises On Interact.</summary>
        public void Interact()
        {
            switch (kind)
            {
                case InventoryInteractionKind.Item: if (worldItem != null) worldItem.PickUp(); break;
                case InventoryInteractionKind.Chest: if (chest != null) chest.Open(); break;
                case InventoryInteractionKind.Loot: if (lootBag != null) lootBag.Open(); break;
                case InventoryInteractionKind.Shop: if (vendor != null) vendor.Open(); break;
                case InventoryInteractionKind.Cooking: if (cookingStation != null) cookingStation.Open(); break;
                case InventoryInteractionKind.Station: if (craftingStation != null) craftingStation.Open(); break;
                case InventoryInteractionKind.Currency: if (currencyPickup != null) currencyPickup.Collect(); break;
            }
            onInteract.Invoke();
        }

        /// <summary>Sets what this opens, for interactables created at runtime (loot bags and bodies).</summary>
        public void Configure(
            InventoryInteractionKind interactionKind,
            string displayTitle,
            string detail,
            Component target)
        {
            kind = interactionKind;
            title = displayTitle;
            description = detail;
            worldItem = target as InventoryWorldItem;
            chest = target as InventoryChest;
            lootBag = target as InventoryLootBag;
            vendor = target as InventoryVendor;
            cookingStation = target as InventoryCookingStation;
            craftingStation = target as InventoryCraftingStation;
            currencyPickup = target as InventoryCurrencyPickup;
        }

        /// <summary>A bag or body title that follows what it holds, set by the prompt card.</summary>
        public void SetTitle(string value) => title = value;

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryInteractionKind interactionKind,
            string displayTitle,
            string detail,
            Component target)
        {
            kind = interactionKind;
            title = displayTitle;
            description = detail;
            worldItem = target as InventoryWorldItem;
            chest = target as InventoryChest;
            lootBag = target as InventoryLootBag;
            vendor = target as InventoryVendor;
            cookingStation = target as InventoryCookingStation;
            craftingStation = target as InventoryCraftingStation;
            currencyPickup = target as InventoryCurrencyPickup;
        }
#endif
    }
}
