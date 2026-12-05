using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Groups the scenario cards in the Scene tools picker.</summary>
    public enum InventoryV3ScenarioGroup
    {
        WorldInteractable,
        Pickup,
        System
    }

    /// <summary>Inline content fields a scenario can expose before it is created.</summary>
    public enum InventoryV3ContentField
    {
        Capacity,
        StartingItems,
        Item,
        Quantity,
        Currency,
        CurrencyAmount,
        VendorStock,
        LootTable,
        PerfectChance,
        AccountId,
        StartingBalances
    }

    /// <summary>Read-only, customer-facing description of one peripheral scenario. Drives the cards, copy, the
    /// "this will add" component preview, and which inline content fields the Helper renders.</summary>
    public sealed class InventoryV3PeripheralScenario
    {
        public InventoryV3PeripheralScenario(InventoryV3PeripheralKind kind, string title, string icon, string tagline,
            string detail, InventoryV3ScenarioGroup group, string[] addsComponents, InventoryV3ContentField[] contentFields,
            string createLabel)
        {
            Kind = kind;
            Title = title;
            Icon = icon;
            Tagline = tagline;
            Detail = detail;
            Group = group;
            AddsComponents = addsComponents ?? new string[0];
            ContentFields = contentFields ?? new InventoryV3ContentField[0];
            CreateLabel = createLabel;
        }

        public InventoryV3PeripheralKind Kind { get; }
        public string Title { get; }
        public string Icon { get; }
        public string Tagline { get; }
        public string Detail { get; }
        public InventoryV3ScenarioGroup Group { get; }
        public string[] AddsComponents { get; }
        public InventoryV3ContentField[] ContentFields { get; }
        public string CreateLabel { get; }

        public bool Shows(InventoryV3ContentField field) => System.Array.IndexOf(ContentFields, field) >= 0;
    }

    /// <summary>Static scenario metadata for the Scene tools scenario picker.</summary>
    public static class InventoryV3PeripheralCatalog
    {
        private static readonly InventoryV3PeripheralScenario[] Scenarios =
        {
            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.StorageChest, "Storage Chest", "🧰",
                "A container players open to store and take items.",
                "Adds a chest players can open to move items between it and their inventory. Set a capacity and, if you like, some items it starts with.",
                InventoryV3ScenarioGroup.WorldInteractable,
                new[] { "InventoryChest", "BoxCollider", "InventoryWorldInteractable (Chest)", "Malbers interaction bridge" },
                new[] { InventoryV3ContentField.Capacity, InventoryV3ContentField.StartingItems },
                "Create Storage Chest"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.Vendor, "Shop / Vendor", "🪙",
                "A merchant players buy from and sell to.",
                "Adds a shop players can browse. Build its stock and prices inline, or point it at a vendor definition you already have.",
                InventoryV3ScenarioGroup.WorldInteractable,
                new[] { "InventoryVendor", "BoxCollider", "InventoryWorldInteractable (Shop)", "Malbers interaction bridge" },
                new[] { InventoryV3ContentField.VendorStock },
                "Create Shop"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.CookingStation, "Cooking Station", "🍳",
                "A station where players craft with recipes.",
                "Adds a campfire that opens a crafting station, where players cook from the station's recipes.",
                InventoryV3ScenarioGroup.WorldInteractable,
                new[] { "InventoryCookingStation", "InventoryCraftingStation", "BoxCollider", "InventoryWorldInteractable (Cooking)", "Malbers interaction bridge" },
                new InventoryV3ContentField[0],
                "Create Cooking Station"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.LootBag, "Loot Bag", "💰",
                "A dropped bag players open to grab loot.",
                "Adds a lootable bag. Give it a loot table to decide what it contains.",
                InventoryV3ScenarioGroup.WorldInteractable,
                new[] { "InventoryLootBag", "BoxCollider", "InventoryWorldInteractable (Loot)", "Malbers interaction bridge" },
                new[] { InventoryV3ContentField.LootTable },
                "Create Loot Bag"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.ItemPickup, "Item Pickup", "✨",
                "A world item players collect into their inventory.",
                "Adds a pickable world item. Choose the item and how many it grants.",
                InventoryV3ScenarioGroup.Pickup,
                new[] { "InventoryWorldItem", "BoxCollider", "Malbers Pickable", "Malbers pickup bridge" },
                new[] { InventoryV3ContentField.Item, InventoryV3ContentField.Quantity },
                "Create Item Pickup"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.CurrencyPickup, "Currency Pickup", "💎",
                "A coin or gem that adds currency on touch.",
                "Adds a trigger that grants currency to the player's wallet when touched. Choose the currency and amount.",
                InventoryV3ScenarioGroup.Pickup,
                new[] { "InventoryCurrencyPickup", "BoxCollider (trigger)" },
                new[] { InventoryV3ContentField.Currency, InventoryV3ContentField.CurrencyAmount },
                "Create Currency Pickup"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.WorldSpawner, "Loot Spawner", "🎲",
                "Spawns items or loot into the world at runtime.",
                "Adds a spawner that drops items into the scene at runtime. Drive it from a loot table.",
                InventoryV3ScenarioGroup.System,
                new[] { "InventoryWorldSpawner" },
                new[] { InventoryV3ContentField.LootTable },
                "Create Loot Spawner"),

            new InventoryV3PeripheralScenario(InventoryV3PeripheralKind.CurrencyAccount, "Player Wallet", "👛",
                "The player's currency balances (usually one per game).",
                "Adds the wallet that holds the player's currencies. Choose which currencies it tracks and any starting balances.",
                InventoryV3ScenarioGroup.System,
                new[] { "InventoryCurrencyAccount" },
                new[] { InventoryV3ContentField.AccountId, InventoryV3ContentField.StartingBalances },
                "Create Player Wallet"),
        };

        public static IReadOnlyList<InventoryV3PeripheralScenario> All => Scenarios;

        public static IEnumerable<InventoryV3PeripheralScenario> InGroup(InventoryV3ScenarioGroup group) =>
            Scenarios.Where(scenario => scenario.Group == group);

        public static InventoryV3PeripheralScenario Get(InventoryV3PeripheralKind kind) =>
            Scenarios.First(scenario => scenario.Kind == kind);

        public static string GroupTitle(InventoryV3ScenarioGroup group)
        {
            switch (group)
            {
                case InventoryV3ScenarioGroup.WorldInteractable: return "World objects players interact with";
                case InventoryV3ScenarioGroup.Pickup: return "Pickups";
                default: return "Systems";
            }
        }

        /// <summary>The component list shown in the "This will add" preview, including the chosen placeholder.</summary>
        public static IEnumerable<string> ComponentPreview(InventoryV3PeripheralKind kind, InventoryV3VisualMode visual)
        {
            foreach (string component in Get(kind).AddsComponents) yield return component;
            if (visual == InventoryV3VisualMode.Primitive) yield return "Visual placeholder (child cube)";
            else if (visual == InventoryV3VisualMode.Prefab) yield return "Visual (your prefab, as a child)";
        }
    }
}
