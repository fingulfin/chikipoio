using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Read-only peripheral validation shared by peripheral inspectors and Scene Tools.</summary>
    public static class InventoryV3PeripheralValidationService
    {
        public const string MissingIdentity = "INV3-PERIPHERAL-001";
        public const string DuplicateIdentity = "INV3-PERIPHERAL-002";
        public const string MissingCore = "INV3-PERIPHERAL-003";
        public const string MissingContent = "INV3-PERIPHERAL-004";
        public const string MissingInteraction = "INV3-PERIPHERAL-005";
        public const string MissingCollider = "INV3-PERIPHERAL-006";
        public const string InvalidDelivery = "INV3-PERIPHERAL-007";
        public const string InvalidCamera = "INV3-PERIPHERAL-008";
        public const string InvalidConfiguration = "INV3-PERIPHERAL-009";
        public const string MissingCoordinator = "INV3-PERIPHERAL-010";
        public const string PersistenceConflict = "INV3-PERIPHERAL-011";
        public const string MissingBridge = "INV3-PERIPHERAL-012";
        public const string NoDeathSource = "INV3-PERIPHERAL-013";
        public const string ItemListOverridesTable = "INV3-PERIPHERAL-014";

        public static InventoryV3ValidationResult Validate(UnityEngine.Object target)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            switch (target)
            {
                case InventoryChest value: ValidateChest(value, issues); break;
                case InventoryChestCoordinator value: ValidateChestCoordinator(value, issues); break;
                case InventoryVendor value: ValidateVendor(value, issues); break;
                case InventoryCurrencyAccount value: ValidateCurrencyAccount(value, issues); break;
                case InventoryCookingStation value: ValidateCooking(value, issues); break;
                case InventoryLootBag value: ValidateLootBag(value, issues); break;
                case InventoryWorldSpawner value: ValidateSpawner(value, issues); break;
                case InventoryLootDrop value: ValidateLootDrop(value, issues); break;
                case InventoryWorldItem value: ValidateWorldItem(value, issues); break;
                case InventoryCurrencyPickup value: ValidateCurrencyPickup(value, issues); break;
                case InventoryWorldInteractable value: ValidateInteractable(value, issues); break;
                case InventoryShopCameraHook value: ValidateCamera(value, issues); break;
                case MalbersWorldInteractionBridge value: ValidateBridge(value, issues); break;
                case InventoryCraftingStation value: ValidateCraftingStation(value, issues); break;
                case InventoryStatusEffectZone value: ValidateStatusZone(value, issues); break;
                case InventoryLootSettings value: ValidateLootSettings(value, issues); break;
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static void ValidateChest(InventoryChest value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            Identity(value, "chestId", Resources.FindObjectsOfTypeAll<InventoryChest>()
                .Where(other => SameScene(value, other)), other => other.ChestId, "chest", issues);
            RequireReference(so, "catalog", value, "Assign the item catalog used to restore and seed this chest.", issues);
            RequireReference(so, "coordinator", value, "Assign the scene's Inventory Chest Coordinator.", issues, MissingCoordinator);
            int capacity = so.FindProperty("capacity")?.intValue ?? 0;
            if (capacity < 1) Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error,
                "Chest capacity must be at least one slot.", value);
            ValidateSeedList(so.FindProperty("startingItems"), value, issues);
            ValidateInteractiveRig(value, InventoryInteractionKind.Chest, issues);
        }

        private static void ValidateChestCoordinator(InventoryChestCoordinator value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            RequireReference(so, "playerInventory", value, "Assign the authoritative player inventory.", issues, MissingCore);
            RequireReference(so, "featureShowcase", value, "Assign the UI feature coordinator that presents both chest grids.", issues, MissingCoordinator);
        }

        private static void ValidateVendor(InventoryVendor value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            RequireReference(so, "definition", value, "Assign a vendor definition containing stable identity, stock, and prices.", issues);
            RequireReference(so, "playerCurrencyAccount", value, "Assign the player's currency account.", issues, MissingCoordinator);
            RequireReference(so, "playerInventory", value, "Assign the authoritative player inventory.", issues, MissingCore);
            RequireReference(so, "featureShowcase", value, "Assign the shop UI coordinator.", issues, MissingCoordinator);
            // The vendor's own currencies only build a fallback wallet, used when no player account is assigned.
            if (so.FindProperty("playerCurrencyAccount")?.objectReferenceValue == null)
            {
                if ((so.FindProperty("currencies")?.arraySize ?? 0) == 0)
                    Add(issues, MissingContent, InventoryV3IssueSeverity.Error, "Add at least one accepted vendor currency.", value);
                ValidateObjectArray(so.FindProperty("currencies"), value, "Vendor currencies", issues);
            }
            ValidateInteractiveRig(value, InventoryInteractionKind.Shop, issues);
            var definition = so.FindProperty("definition")?.objectReferenceValue as InventoryVendorDefinition;
            if (definition != null && !string.IsNullOrWhiteSpace(definition.VendorId))
            {
                int duplicates = Resources.FindObjectsOfTypeAll<InventoryVendor>()
                    .Count(other => SameScene(value, other) && other.VendorId == definition.VendorId);
                if (duplicates > 1) Add(issues, DuplicateIdentity, InventoryV3IssueSeverity.Error,
                    $"Vendor ID '{definition.VendorId}' is used by {duplicates} scene vendors.", value);
            }
            if (so.FindProperty("cameraHook")?.objectReferenceValue == null)
                Add(issues, InvalidCamera, InventoryV3IssueSeverity.Recommendation,
                    "No shop camera hook is assigned. The shop works, but will keep the gameplay camera.", value);
        }

        private static void ValidateCurrencyAccount(InventoryCurrencyAccount value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            Identity(value, "accountId", Resources.FindObjectsOfTypeAll<InventoryCurrencyAccount>()
                .Where(other => SameScene(value, other)), other => other.AccountId, "currency account", issues);
            SerializedProperty currencies = so.FindProperty("currencies");
            if ((currencies?.arraySize ?? 0) == 0)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Error, "Add at least one currency to this account.", value);
            ValidateObjectArray(currencies, value, "Account currencies", issues);
            ValidateCurrencySeeds(so, value, issues);
        }

        private static void ValidateCooking(InventoryCookingStation value, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (value.Station == null)
                Add(issues, MissingCoordinator, InventoryV3IssueSeverity.Error,
                    "Add an Inventory Crafting Station to this campfire; cooking happens in its station window.", value);
            ValidateInteractiveRig(value, InventoryInteractionKind.Cooking, issues);
        }

        private static void ValidateLootBag(InventoryLootBag value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            Identity(value, "persistentId", Resources.FindObjectsOfTypeAll<InventoryLootBag>()
                .Where(other => SameScene(value, other)), other => other.PersistentId, "loot bag", issues);
            // The Loot screen and the distance target (the player) are found at runtime when left empty.
            if (so.FindProperty("lootTable")?.objectReferenceValue == null)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Recommendation,
                    "No loot table is assigned. This is valid only when another system calls Initialize with runtime loot.", value);
            ValidateInteractiveRig(value, InventoryInteractionKind.Loot, issues);
        }

        private static void ValidateSpawner(InventoryWorldSpawner value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            SerializedProperty table = so.FindProperty("lootTable");
            SerializedProperty entries = so.FindProperty("itemEntries");
            bool hasEntries = entries != null && Enumerable.Range(0, entries.arraySize)
                .Any(i => entries.GetArrayElementAtIndex(i).FindPropertyRelative("item")?.objectReferenceValue != null);
            if (table?.objectReferenceValue == null && !hasEntries)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Error,
                    "Assign a loot table or at least one valid generic spawn entry.", value);
            // The drop service, the bag and the target inventory are found at runtime when left empty.
            if (table?.objectReferenceValue != null && hasEntries)
                Add(issues, ItemListOverridesTable, InventoryV3IssueSeverity.Warning,
                    "The item list has entries, so the loot table is ignored. Clear the list to use the table.", value);
            if (table?.objectReferenceValue is InventoryLootTable loot && loot.ContainsLoop())
                Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error, $"The loot table '{loot.name}' contains itself.", value);
        }

        private static void ValidateLootDrop(InventoryLootDrop value, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (value.LootTable == null)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Error, "Pick the loot table this drops.", value);
            else if (value.LootTable.ContainsLoop())
                Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error, $"The loot table '{value.LootTable.name}' contains itself.", value);
            if (!value.DeathInfo.Found && value.GetComponent<InventoryWorldSpawner>() == null)
                Add(issues, NoDeathSource, InventoryV3IssueSeverity.Warning,
                    "No Death state or Health stat was found on this object, so it drops only when something calls Drop() (for example a UnityEvent on a trap).", value);
        }

        private static void ValidateWorldItem(InventoryWorldItem value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            // An empty target inventory is the player's: the inspector shows that as a hint, not a problem.
            RequireReference(so, "item", value, "Assign the item definition represented by this pickup.", issues);
            if ((so.FindProperty("quantity")?.intValue ?? 0) < 1)
                Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error, "Pickup quantity must be at least one.", value);
            if (value.GetComponent<Collider>() == null)
                Add(issues, MissingCollider, InventoryV3IssueSeverity.Error, "Item pickups require a Collider for Malbers Pickable.", value);
            if (value.GetComponent<MalbersWorldPickupBridge>() == null)
                Add(issues, MissingBridge, InventoryV3IssueSeverity.Error,
                    "Add the Malbers world-pickup bridge so Pickable transfers into Inventory V3.", value);
        }

        private static void ValidateCurrencyPickup(InventoryCurrencyPickup value, ICollection<InventoryV3ValidationIssue> issues)
        {
            // An empty account is the player's wallet: the inspector shows that as a hint, not a problem.
            var so = new SerializedObject(value);
            RequireReference(so, "currency", value, "Assign the collected currency definition.", issues);
            if ((so.FindProperty("amount")?.longValue ?? 0) < 1)
                Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error, "Currency pickup amount must be at least one.", value);
            Collider collider = value.GetComponent<Collider>();
            if (collider == null)
                Add(issues, MissingCollider, InventoryV3IssueSeverity.Error, "Currency pickups require a trigger Collider or focused interaction rig.", value);
            else if (!collider.isTrigger && value.GetComponent<InventoryWorldInteractable>() == null)
                Add(issues, MissingInteraction, InventoryV3IssueSeverity.Error,
                    "Use a trigger Collider for automatic collection or add a focused Currency interaction.", value);
        }

        private static void ValidateInteractable(InventoryWorldInteractable value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            if (string.IsNullOrWhiteSpace(so.FindProperty("title")?.stringValue))
                Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Warning, "Give this interaction a player-facing title.", value);
            string property = TargetProperty(value.Kind);
            if (!string.IsNullOrEmpty(property) && so.FindProperty(property)?.objectReferenceValue == null)
                Add(issues, MissingInteraction, InventoryV3IssueSeverity.Error,
                    $"The {value.Kind} interaction has no matching action target.", value);
            if (value.GetComponent<Collider>() == null)
                Add(issues, MissingCollider, InventoryV3IssueSeverity.Error, "World interactions require a Collider for focus detection.", value);
            if (value.GetComponent<MalbersWorldInteractionBridge>() == null &&
                !(value.Kind == InventoryInteractionKind.Item && value.GetComponent<MalbersWorldPickupBridge>() != null))
                Add(issues, MissingBridge, InventoryV3IssueSeverity.Error,
                    "Add the Malbers world-interaction bridge so MInteractor can focus and invoke this object.", value);
        }

        private static void ValidateCamera(InventoryShopCameraHook value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            Camera gameplay = so.FindProperty("gameplayCamera")?.objectReferenceValue as Camera;
            Camera shop = so.FindProperty("shopCamera")?.objectReferenceValue as Camera;
            if (gameplay == null || shop == null)
                Add(issues, InvalidCamera, InventoryV3IssueSeverity.Warning,
                    "Assign both gameplay and dedicated shop cameras, or remove the optional camera hook.", value);
            else if (gameplay == shop)
                Add(issues, InvalidCamera, InventoryV3IssueSeverity.Error, "Gameplay and shop cameras must be different objects.", value);
            if (so.FindProperty("alignPlayer")?.boolValue == true &&
                (so.FindProperty("playerRoot")?.objectReferenceValue == null || so.FindProperty("alignmentTarget")?.objectReferenceValue == null))
                Add(issues, InvalidCamera, InventoryV3IssueSeverity.Warning,
                    "Player alignment is enabled but the player or alignment target is missing.", value);
        }

        private static void ValidateBridge(MalbersWorldInteractionBridge value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            RequireReference(so, "inventoryInteraction", value, "Assign the Inventory V3 world interaction on this object.", issues, MissingInteraction);
            RequireReference(so, "presenter", value, "Assign the scene interaction presenter so prompts follow focus.", issues, MissingCoordinator);
        }

        private static void ValidateCraftingStation(InventoryCraftingStation value, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (value.StationType == null)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Error,
                    "Pick a station type. It decides which recipes and workbench tabs this station offers.", value);
        }

        private static void ValidateStatusZone(InventoryStatusEffectZone value, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (!value.GetComponents<Collider>().Any(collider => collider.isTrigger))
                Add(issues, MissingCollider, InventoryV3IssueSeverity.Error,
                    "Add a Collider with Is Trigger on, so things walking in are noticed.", value);
            if (value.Effects.Count == 0 || value.Effects.All(effect => effect?.effect == null))
                Add(issues, MissingContent, InventoryV3IssueSeverity.Warning, "Add the status effects this zone applies.", value);
        }

        private static void ValidateLootSettings(InventoryLootSettings value, ICollection<InventoryV3ValidationIssue> issues)
        {
            var so = new SerializedObject(value);
            if (so.FindProperty("beacons")?.boolValue != true) return;
            if (so.FindProperty("glowMaterial")?.objectReferenceValue == null)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Warning, "No glow material: ground glows are not drawn.", value);
            bool beams = so.FindProperty("rareBeam")?.boolValue == true || so.FindProperty("epicBeam")?.boolValue == true ||
                         so.FindProperty("legendaryBeam")?.boolValue == true;
            if (beams && so.FindProperty("beamMaterial")?.objectReferenceValue == null)
                Add(issues, MissingContent, InventoryV3IssueSeverity.Warning, "No beam material: rarity beams are not drawn.", value);
        }

        private static void ValidateInteractiveRig(Component value, InventoryInteractionKind expected, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (value.GetComponent<Collider>() == null)
                Add(issues, MissingCollider, InventoryV3IssueSeverity.Error, "Add a Collider for interaction focus or trigger collection.", value);
            InventoryWorldInteractable interaction = value.GetComponent<InventoryWorldInteractable>();
            // Cooking stations became crafting stations, so a campfire rig may carry the Station kind.
            bool kindMatches = interaction != null && (interaction.Kind == expected ||
                (expected == InventoryInteractionKind.Cooking && interaction.Kind == InventoryInteractionKind.Station));
            if (!kindMatches)
                Add(issues, MissingInteraction, InventoryV3IssueSeverity.Error,
                    $"Add or repair the {expected} Inventory World Interactable on this object.", value);
            if (value.GetComponent<MalbersWorldInteractionBridge>() == null)
                Add(issues, MissingBridge, InventoryV3IssueSeverity.Error,
                    "Add the Malbers interaction bridge used by MInteractor.", value);
        }

        private static void Identity<T>(Component value, string property, IEnumerable<T> sceneValues,
            Func<T, string> getId, string label, ICollection<InventoryV3ValidationIssue> issues) where T : Component
        {
            string id = new SerializedObject(value).FindProperty(property)?.stringValue;
            if (string.IsNullOrWhiteSpace(id))
                Add(issues, MissingIdentity, InventoryV3IssueSeverity.Error,
                    $"A stable {label} ID is required for coordinated persistence.", value);
            else
            {
                int count = sceneValues.Count(other => string.Equals(getId(other), id, StringComparison.Ordinal));
                if (count > 1) Add(issues, DuplicateIdentity, InventoryV3IssueSeverity.Error,
                    $"The {label} ID '{id}' is used {count} times in this scene.", value);
            }
        }

        private static void ValidateSeedList(SerializedProperty list, UnityEngine.Object context, ICollection<InventoryV3ValidationIssue> issues)
        {
            if (list == null) return;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty row = list.GetArrayElementAtIndex(i);
                if (row.FindPropertyRelative("item")?.objectReferenceValue == null ||
                    (row.FindPropertyRelative("quantity")?.intValue ?? 0) < 1)
                    Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error,
                        $"Starting item {i + 1} requires an item and positive quantity.", context);
            }
        }

        private static void ValidateCurrencySeeds(SerializedObject so, UnityEngine.Object context, ICollection<InventoryV3ValidationIssue> issues)
        {
            SerializedProperty rows = so.FindProperty("startingBalances");
            if (rows == null) return;
            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                if (row.FindPropertyRelative("currency")?.objectReferenceValue == null ||
                    (row.FindPropertyRelative("balance")?.longValue ?? -1) < 0)
                    Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error,
                        $"Starting balance {i + 1} requires a currency and non-negative amount.", context);
            }
        }

        private static void ValidateObjectArray(SerializedProperty list, UnityEngine.Object context, string label,
            ICollection<InventoryV3ValidationIssue> issues)
        {
            if (list == null) return;
            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < list.arraySize; i++)
            {
                UnityEngine.Object reference = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (reference == null || !seen.Add(reference))
                    Add(issues, InvalidConfiguration, InventoryV3IssueSeverity.Error,
                        $"{label} entry {i + 1} is missing or duplicated.", context);
            }
        }

        private static void RequireReference(SerializedObject so, string property, UnityEngine.Object context,
            string message, ICollection<InventoryV3ValidationIssue> issues, string id = MissingContent)
        {
            if (so.FindProperty(property)?.objectReferenceValue == null)
                Add(issues, id, InventoryV3IssueSeverity.Error, message, context);
        }

        /// <summary>The target field an interaction of <paramref name="kind"/> uses; empty for Dialogue and Other.</summary>
        internal static string TargetProperty(InventoryInteractionKind kind)
        {
            switch (kind)
            {
                case InventoryInteractionKind.Item: return "worldItem";
                case InventoryInteractionKind.Chest: return "chest";
                case InventoryInteractionKind.Loot: return "lootBag";
                case InventoryInteractionKind.Shop: return "vendor";
                case InventoryInteractionKind.Cooking: return "cookingStation";
                case InventoryInteractionKind.Currency: return "currencyPickup";
                case InventoryInteractionKind.Station: return "craftingStation";
                default: return string.Empty;
            }
        }

        private static bool SameScene(Component first, Component second) =>
            first != null && second != null && first.gameObject.scene.IsValid() && first.gameObject.scene == second.gameObject.scene;

        private static void Add(ICollection<InventoryV3ValidationIssue> issues, string id,
            InventoryV3IssueSeverity severity, string message, UnityEngine.Object context) =>
            issues.Add(new InventoryV3ValidationIssue(id, severity, message, context));
    }
}
