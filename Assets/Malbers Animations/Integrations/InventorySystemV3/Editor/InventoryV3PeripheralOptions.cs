using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Where a newly created peripheral object is placed.</summary>
    public enum InventoryV3PlacementMode
    {
        Origin,
        SceneViewPivot
    }

    /// <summary>What visible placeholder (if any) a newly created peripheral object gets.</summary>
    public enum InventoryV3VisualMode
    {
        None,
        Primitive,
        Prefab
    }

    /// <summary>
    /// Customer-facing choices for a scenario-created peripheral: an optional name, where it is placed, a visible
    /// placeholder, and the content that makes the object actually work. A fresh (LogicOnly) instance carries no
    /// content and reproduces the legacy logic-only rig exactly, so the parameterless planner path is unchanged.
    /// </summary>
    public sealed class InventoryV3PeripheralOptions
    {
        public string CustomName;
        public InventoryV3PlacementMode Placement = InventoryV3PlacementMode.Origin;
        public InventoryV3VisualMode Visual = InventoryV3VisualMode.None;
        public GameObject VisualPrefab;

        // Content — only the fields relevant to the chosen kind are read, and only when populated (a non-null asset,
        // a non-empty list, or a nullable scalar with a value). Everything null/empty means "legacy, do not seed".
        public int? Capacity;                                         // StorageChest
        public readonly List<InventorySeedEntry> StartingItems = new List<InventorySeedEntry>();
        public InventoryItemDefinition Item;                          // ItemPickup / single-item spawner
        public int Quantity = 1;                                      // ItemPickup (applied with Item)
        public InventoryCurrencyDefinition Currency;                 // CurrencyPickup
        public long CurrencyAmount = 1;                               // CurrencyPickup (applied with Currency)
        public InventoryVendorDefinition VendorDefinition;           // Vendor
        public InventoryLootTable LootTable;                          // LootBag / WorldSpawner
        public float? PerfectChance;                                 // CookingStation
        public string AccountId = "player";                          // CurrencyAccount (applied with balances/currencies)
        public readonly List<InventoryCurrencyDefinition> Currencies = new List<InventoryCurrencyDefinition>();
        public readonly List<InventoryCurrencySeed> StartingBalances = new List<InventoryCurrencySeed>();

        /// <summary>Legacy behaviour: no content, no visual, created at the world origin.</summary>
        public static InventoryV3PeripheralOptions LogicOnly => new InventoryV3PeripheralOptions();

        /// <summary>Friendly defaults the Helper seeds the UI with: visible placeholder, placed at the Scene view.</summary>
        public static InventoryV3PeripheralOptions DefaultForUi(InventoryV3PeripheralKind kind)
        {
            var options = new InventoryV3PeripheralOptions
            {
                Placement = InventoryV3PlacementMode.SceneViewPivot,
                Visual = InventoryV3VisualMode.Primitive
            };
            switch (kind)
            {
                case InventoryV3PeripheralKind.StorageChest:
                    options.Capacity = 20;
                    break;
                case InventoryV3PeripheralKind.CurrencyAccount:
                    // A non-visual system component: keep it invisible and at the origin like the legacy rig.
                    options.Placement = InventoryV3PlacementMode.Origin;
                    options.Visual = InventoryV3VisualMode.None;
                    break;
            }
            return options;
        }

        /// <summary>True when the customer supplied content this kind can seed (so create/repair should apply it).</summary>
        public bool HasSeedContent(InventoryV3PeripheralKind kind)
        {
            switch (kind)
            {
                case InventoryV3PeripheralKind.StorageChest: return Capacity.HasValue || StartingItems.Count > 0;
                case InventoryV3PeripheralKind.Vendor: return VendorDefinition != null;
                case InventoryV3PeripheralKind.CookingStation: return PerfectChance.HasValue;
                case InventoryV3PeripheralKind.LootBag: return LootTable != null;
                case InventoryV3PeripheralKind.ItemPickup: return Item != null;
                case InventoryV3PeripheralKind.CurrencyPickup: return Currency != null;
                case InventoryV3PeripheralKind.WorldSpawner: return LootTable != null;
                case InventoryV3PeripheralKind.CurrencyAccount: return Currencies.Count > 0 || StartingBalances.Count > 0;
                default: return false;
            }
        }

        public bool WantsVisual => Visual != InventoryV3VisualMode.None;
    }
}
