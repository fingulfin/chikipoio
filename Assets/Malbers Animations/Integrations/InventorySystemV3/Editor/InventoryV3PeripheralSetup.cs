using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Malbers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3PeripheralKind
    {
        StorageChest,
        Vendor,
        CookingStation,
        LootBag,
        ItemPickup,
        CurrencyPickup,
        WorldSpawner,
        CurrencyAccount
    }

    /// <summary>Creates or adopts one peripheral rig without inventing ambiguous content choices.</summary>
    public static class InventoryV3PeripheralSetupPlanner
    {
        public static InventoryV3SetupPlan Build(InventoryV3PeripheralKind kind, GameObject selected) =>
            Build(kind, selected, InventoryV3PeripheralOptions.LogicOnly);

        public static InventoryV3SetupPlan Build(InventoryV3PeripheralKind kind, GameObject selected, InventoryV3PeripheralOptions options)
        {
            options = options ?? InventoryV3PeripheralOptions.LogicOnly;
            var steps = new List<IInventoryV3SetupStep>();
            Scene scene = selected != null ? selected.scene : SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                steps.Add(Conflict("PERIPHERAL-SCENE", "Open a scene or Prefab Mode", "Peripheral rigs require a loaded editable scene.", "No scene"));
                return new InventoryV3SetupPlan("Create or repair " + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
            }
            if (selected != null && !selected.scene.IsValid())
            {
                steps.Add(Conflict("PERIPHERAL-TARGET", "Use a scene or Prefab Mode object", "Project prefab assets must be opened in Prefab Mode before repair.", selected.name));
                return new InventoryV3SetupPlan("Create or repair " + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
            }

            InventoryV3Controller[] controllers = FindScene<InventoryV3Controller>(scene);
            bool prefabMode = PrefabStageUtility.GetCurrentPrefabStage()?.scene == scene;
            bool needsCore = kind != InventoryV3PeripheralKind.CurrencyAccount;
            if (needsCore && (controllers.Length > 1 || (controllers.Length == 0 && !prefabMode)))
            {
                steps.Add(Conflict("PERIPHERAL-CORE", "Resolve inventory core ownership",
                    controllers.Length == 0 ? "No Inventory V3 core exists in this scene. Create or adopt the core before adding peripherals."
                        : $"The scene has {controllers.Length} Inventory V3 controllers. Keep one authoritative player inventory.", scene.name));
                return new InventoryV3SetupPlan("Create or repair " + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
            }

            GameObject target = selected;
            if (kind == InventoryV3PeripheralKind.CurrencyAccount && target == null && controllers.Length == 1)
            {
                InventoryCurrencyAccount account = controllers[0].GetComponent<InventoryCurrencyAccount>();
                if (account != null) target = account.gameObject;
            }
            if (target != null && HasConflictingPrimary(target, kind, out string conflict))
            {
                steps.Add(Conflict("PERIPHERAL-PRIMARY", "Choose a dedicated peripheral object", conflict, target.name));
                return new InventoryV3SetupPlan("Create or repair " + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
            }
            if (target != null && HasDuplicateStableIdentity(target, kind, scene, out string identity))
            {
                steps.Add(Conflict("PERIPHERAL-IDENTITY", "Resolve duplicate persistent identity",
                    $"Stable ID '{identity}' already belongs to another {Display(kind)}. Choose which object keeps the saved identity before repair.", target.name));
                return new InventoryV3SetupPlan("Create or repair " + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
            }

            var context = new RigContext(kind, target, scene, controllers.SingleOrDefault(), prefabMode, options);
            bool create = target == null;
            bool repair = create || NeedsInfrastructure(context);
            steps.Add(new PeripheralRigStep(context,
                create ? InventoryV3SetupOperationKind.Create : repair ? InventoryV3SetupOperationKind.Repair : InventoryV3SetupOperationKind.Skip));
            return new InventoryV3SetupPlan((create ? "Create " : "Repair ") + Display(kind), InventoryV3SetupTemplate.FullFeature, steps);
        }

        public static InventoryV3SetupReport Execute(InventoryV3PeripheralKind kind, GameObject selected) =>
            Execute(kind, selected, InventoryV3PeripheralOptions.LogicOnly);

        public static InventoryV3SetupReport Execute(InventoryV3PeripheralKind kind, GameObject selected, InventoryV3PeripheralOptions options) =>
            InventoryV3SetupExecutor.Execute(Build(kind, selected, options));

        private static bool NeedsInfrastructure(RigContext rig)
        {
            if (rig.Target == null || Primary(rig.Target, rig.Kind) == null) return true;
            if (rig.Options.WantsVisual && !HasVisual(rig.Target)) return true;
            if (rig.Options.HasSeedContent(rig.Kind) && !ContentApplied(rig)) return true;
            Component component = Primary(rig.Target, rig.Kind);
            InventoryV3Controller core = rig.Core;
            if (IsInteractive(rig.Kind))
            {
                InventoryWorldInteractable interaction = rig.Target.GetComponent<InventoryWorldInteractable>();
                MalbersWorldInteractionBridge bridge = rig.Target.GetComponent<MalbersWorldInteractionBridge>();
                string targetProperty = InteractionTargetProperty(rig.Kind);
                if (rig.Target.GetComponent<Collider>() == null || interaction == null || bridge == null ||
                    interaction.Kind != InteractionKind(rig.Kind) ||
                    (targetProperty.Length > 0 && Reference(interaction, targetProperty) != component) ||
                    Reference(bridge, "inventoryInteraction") != interaction ||
                    Reference(bridge, "presenter") != core?.GetComponent<InventoryInteractionPresenter>()) return true;
            }
            if (rig.Kind == InventoryV3PeripheralKind.ItemPickup &&
                (rig.Target.GetComponent<Collider>() == null || rig.Target.GetComponent<Pickable>() == null ||
                 rig.Target.GetComponent<MalbersWorldPickupBridge>() == null)) return true;
            if (rig.Kind == InventoryV3PeripheralKind.CurrencyPickup && rig.Target.GetComponent<Collider>() == null) return true;
            switch (rig.Kind)
            {
                case InventoryV3PeripheralKind.StorageChest:
                    return MissingIdentity(component, "chestId") || (!rig.PrefabMode && (Missing(component, "catalog") || Missing(component, "coordinator")));
                case InventoryV3PeripheralKind.Vendor:
                    return !rig.PrefabMode && (Missing(component, "playerCurrencyAccount") || Missing(component, "playerInventory") || Missing(component, "featureShowcase") ||
                           new SerializedObject(component).FindProperty("currencies")?.arraySize == 0);
                case InventoryV3PeripheralKind.CookingStation:
                {
                    // A campfire opens its crafting station, which needs the scene's station window when one exists.
                    var station = rig.Target.GetComponent<InventoryCraftingStation>();
                    if (station == null || MissingIdentity(station, "stationId")) return true;
                    return !rig.PrefabMode && Missing(station, "window") &&
                           UnityEngine.Object.FindAnyObjectByType<InventoryStationWindowController>(FindObjectsInactive.Include) != null;
                }
                case InventoryV3PeripheralKind.LootBag: return MissingIdentity(component, "persistentId") || (!rig.PrefabMode && Missing(component, "featureShowcase"));
                case InventoryV3PeripheralKind.ItemPickup: return !rig.PrefabMode && Missing(component, "targetInventory");
                case InventoryV3PeripheralKind.CurrencyPickup:
                    if (rig.PrefabMode) return false;
                    InventoryCurrencyAccount pickupAccount = Reference(component, "account") as InventoryCurrencyAccount;
                    return pickupAccount == null || (Missing(component, "currency") && new SerializedObject(pickupAccount).FindProperty("currencies")?.arraySize == 1);
                case InventoryV3PeripheralKind.WorldSpawner:
                    return Missing(component, "spawnOrigin") || (!rig.PrefabMode && (Missing(component, "dropService") || Missing(component, "autoLootInventory")));
                case InventoryV3PeripheralKind.CurrencyAccount: return MissingIdentity(component, "accountId");
                default: return core == null;
            }
        }

        private static InventoryV3SetupStepResult Configure(InventoryV3SetupExecutionContext undo, RigContext rig)
        {
            GameObject target = rig.Target;
            if (target == null)
            {
                target = new GameObject(ResolveName(rig));
                SceneManager.MoveGameObjectToScene(target, rig.Scene);
                undo.RegisterCreatedObject(target);
                rig.Target = target;
                ApplyPlacement(target, rig.Options);
            }

            Component primary = Primary(target, rig.Kind);
            bool createdPrimary = primary == null;
            if (createdPrimary) primary = AddPrimary(target, rig.Kind);
            if (primary == null) return InventoryV3SetupStepResult.Failure("The peripheral component could not be created.");
            InventoryV3Controller inventory = rig.Core;
            InventoryFeatureShowcaseController showcase = inventory != null ? inventory.GetComponent<InventoryFeatureShowcaseController>() : null;
            InventoryInteractionPresenter presenter = inventory != null ? inventory.GetComponent<InventoryInteractionPresenter>() : null;
            InventoryCurrencyAccount account = inventory != null ? inventory.GetComponent<InventoryCurrencyAccount>() : FindScene<InventoryCurrencyAccount>(rig.Scene).FirstOrDefault();

            switch (rig.Kind)
            {
                case InventoryV3PeripheralKind.StorageChest:
                    EnsureIdentity(undo, primary, "chestId", "chest", createdPrimary);
                    SetReference(undo, primary, "catalog", inventory?.Catalog);
                    SetReference(undo, primary, "coordinator", inventory != null ? inventory.GetComponent<InventoryChestCoordinator>() : null);
                    break;
                case InventoryV3PeripheralKind.Vendor:
                    SetReference(undo, primary, "playerCurrencyAccount", account);
                    SetReference(undo, primary, "playerInventory", inventory);
                    SetReference(undo, primary, "featureShowcase", showcase);
                    PopulateCurrenciesFromAccount(undo, primary, account);
                    break;
                case InventoryV3PeripheralKind.CookingStation:
                {
                    var station = primary.GetComponent<InventoryCraftingStation>();
                    if (station == null) station = Undo.AddComponent<InventoryCraftingStation>(primary.gameObject);
                    EnsureIdentity(undo, station, "stationId", "station");
                    var window = UnityEngine.Object.FindAnyObjectByType<InventoryStationWindowController>(FindObjectsInactive.Include);
                    if (window != null && window.gameObject.scene == primary.gameObject.scene) SetReference(undo, station, "window", window);
                    break;
                }
                case InventoryV3PeripheralKind.LootBag:
                    EnsureIdentity(undo, primary, "persistentId", "loot", createdPrimary);
                    SetReference(undo, primary, "featureShowcase", showcase);
                    break;
                case InventoryV3PeripheralKind.ItemPickup:
                    SetReference(undo, primary, "targetInventory", inventory);
                    break;
                case InventoryV3PeripheralKind.CurrencyPickup:
                    SetReference(undo, primary, "account", account);
                    SetReference(undo, primary, "featureShowcase", showcase);
                    PopulateCurrencyFromAccount(undo, primary, account);
                    break;
                case InventoryV3PeripheralKind.WorldSpawner:
                    SetReference(undo, primary, "dropService", inventory != null ? inventory.GetComponent<InventoryWorldDropService>() : null);
                    SetReference(undo, primary, "autoLootInventory", inventory);
                    SetReference(undo, primary, "spawnOrigin", target.transform);
                    if (createdPrimary)
                    {
                        // A new spawner works at once: it drops its loot when the scene starts (once, remembered in saves).
                        undo.RecordObject(primary);
                        var spawnerSo = new SerializedObject(primary);
                        spawnerSo.FindProperty("spawnOnStart").boolValue = true;
                        spawnerSo.ApplyModifiedPropertiesWithoutUndo();
                        undo.MarkDirty(primary);
                    }
                    break;
                case InventoryV3PeripheralKind.CurrencyAccount:
                    EnsureIdentity(undo, primary, "accountId", "account", createdPrimary);
                    break;
            }

            // Seed the customer-provided content (capacity, items, stock, currency…) so the object works immediately.
            if (rig.Options.HasSeedContent(rig.Kind)) ApplyContent(undo, rig, primary, inventory, showcase, account);

            if (IsInteractive(rig.Kind)) ConfigureInteraction(undo, rig.Kind, target, primary, presenter);
            else if (rig.Kind == InventoryV3PeripheralKind.ItemPickup) ConfigureItemPickup(target, primary as InventoryWorldItem);
            else if (rig.Kind == InventoryV3PeripheralKind.CurrencyPickup) ConfigureCurrencyTrigger(target);

            // Give the object a visible placeholder (or the customer's prefab) and fit the collider to it.
            if (rig.Options.WantsVisual) AddVisual(undo, target, rig.Options);
            SizeColliderToVisual(undo, target);

            EditorSceneManager.MarkSceneDirty(rig.Scene);
            Selection.activeGameObject = target;
            return InventoryV3SetupStepResult.Success(BuildSuccessMessage(rig));
        }

        private static void ConfigureInteraction(InventoryV3SetupExecutionContext undo, InventoryV3PeripheralKind kind,
            GameObject target, Component primary, InventoryInteractionPresenter presenter)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null) collider = Undo.AddComponent<BoxCollider>(target);
            InventoryWorldInteractable interaction = target.GetComponent<InventoryWorldInteractable>();
            if (interaction == null) interaction = Undo.AddComponent<InventoryWorldInteractable>(target);
            undo.RecordObject(interaction);
            interaction.EditorConfigure(InteractionKind(kind), InteractionTitle(kind), InteractionDescription(kind), primary);
            undo.MarkDirty(interaction);
            MalbersWorldInteractionBridge bridge = target.GetComponent<MalbersWorldInteractionBridge>();
            if (bridge == null) bridge = Undo.AddComponent<MalbersWorldInteractionBridge>(target);
            undo.RecordObject(bridge);
            bridge.EditorConfigure(interaction, presenter);
            undo.MarkDirty(bridge);
            // A Malbers Interactor only notices its Layer mask (Steve's: Animal and Item), so chests, shops and stations go
            // on the Item layer like pickups and the demo's interactables; on Default they never show a prompt.
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0 && target.layer != itemLayer)
            {
                undo.RecordObject(target);
                target.layer = itemLayer;
                undo.MarkDirty(target);
            }
        }

        private static void ConfigureItemPickup(GameObject target, InventoryWorldItem worldItem)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null) collider = Undo.AddComponent<BoxCollider>(target);
            Pickable pickable = target.GetComponent<Pickable>();
            if (pickable == null) pickable = Undo.AddComponent<Pickable>(target);
            pickable.Collectable = true;
            pickable.AutoPick = false;
            pickable.ByAnimation = false;
            pickable.DestroyOnPick = false;
            pickable.Amount = worldItem != null ? worldItem.Quantity : 1;
            pickable.m_colliders = target.GetComponents<Collider>();
            if (target.GetComponent<MalbersWorldPickupBridge>() == null) Undo.AddComponent<MalbersWorldPickupBridge>(target);
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0) target.layer = itemLayer;
            EditorUtility.SetDirty(pickable);
        }

        private static void ConfigureCurrencyTrigger(GameObject target)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null) collider = Undo.AddComponent<BoxCollider>(target);
            collider.isTrigger = true;
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0) target.layer = itemLayer;
            EditorUtility.SetDirty(collider);
        }

        private static Component AddPrimary(GameObject target, InventoryV3PeripheralKind kind)
        {
            switch (kind)
            {
                case InventoryV3PeripheralKind.StorageChest: return Undo.AddComponent<InventoryChest>(target);
                case InventoryV3PeripheralKind.Vendor: return Undo.AddComponent<InventoryVendor>(target);
                case InventoryV3PeripheralKind.CookingStation: return Undo.AddComponent<InventoryCookingStation>(target);
                case InventoryV3PeripheralKind.LootBag: return Undo.AddComponent<InventoryLootBag>(target);
                case InventoryV3PeripheralKind.ItemPickup: return Undo.AddComponent<InventoryWorldItem>(target);
                case InventoryV3PeripheralKind.CurrencyPickup: return Undo.AddComponent<InventoryCurrencyPickup>(target);
                case InventoryV3PeripheralKind.WorldSpawner: return Undo.AddComponent<InventoryWorldSpawner>(target);
                case InventoryV3PeripheralKind.CurrencyAccount: return Undo.AddComponent<InventoryCurrencyAccount>(target);
                default: return null;
            }
        }

        private static Component Primary(GameObject target, InventoryV3PeripheralKind kind)
        {
            if (target == null) return null;
            switch (kind)
            {
                case InventoryV3PeripheralKind.StorageChest: return target.GetComponent<InventoryChest>();
                case InventoryV3PeripheralKind.Vendor: return target.GetComponent<InventoryVendor>();
                case InventoryV3PeripheralKind.CookingStation: return target.GetComponent<InventoryCookingStation>();
                case InventoryV3PeripheralKind.LootBag: return target.GetComponent<InventoryLootBag>();
                case InventoryV3PeripheralKind.ItemPickup: return target.GetComponent<InventoryWorldItem>();
                case InventoryV3PeripheralKind.CurrencyPickup: return target.GetComponent<InventoryCurrencyPickup>();
                case InventoryV3PeripheralKind.WorldSpawner: return target.GetComponent<InventoryWorldSpawner>();
                case InventoryV3PeripheralKind.CurrencyAccount: return target.GetComponent<InventoryCurrencyAccount>();
                default: return null;
            }
        }

        private static bool HasConflictingPrimary(GameObject target, InventoryV3PeripheralKind kind, out string message)
        {
            Type expected = PrimaryType(kind);
            Component conflict = target.GetComponents<Component>().FirstOrDefault(value => value != null &&
                PrimaryTypes.Contains(value.GetType()) && value.GetType() != expected);
            message = conflict == null ? null : $"'{target.name}' already owns {ObjectNames.NicifyVariableName(conflict.GetType().Name)}. Keep each persistent/interactable peripheral on a dedicated object.";
            return conflict != null;
        }

        private static bool HasDuplicateStableIdentity(GameObject target, InventoryV3PeripheralKind kind, Scene scene, out string identity)
        {
            identity = null;
            Component primary = Primary(target, kind);
            if (primary == null) return false;
            string property = kind == InventoryV3PeripheralKind.StorageChest ? "chestId" :
                kind == InventoryV3PeripheralKind.LootBag ? "persistentId" :
                kind == InventoryV3PeripheralKind.CurrencyAccount ? "accountId" : null;
            if (property == null) return false;
            identity = new SerializedObject(primary).FindProperty(property)?.stringValue;
            if (string.IsNullOrWhiteSpace(identity)) return false;
            string comparedIdentity = identity;
            return Resources.FindObjectsOfTypeAll<Component>().Count(other => other != null && other != primary &&
                other.gameObject.scene == scene && other.GetType() == primary.GetType() &&
                new SerializedObject(other).FindProperty(property)?.stringValue == comparedIdentity) > 0;
        }

        private static readonly HashSet<Type> PrimaryTypes = new HashSet<Type>
        {
            typeof(InventoryChest), typeof(InventoryVendor), typeof(InventoryCookingStation), typeof(InventoryLootBag),
            typeof(InventoryWorldItem), typeof(InventoryCurrencyPickup), typeof(InventoryWorldSpawner), typeof(InventoryCurrencyAccount)
        };

        private static Type PrimaryType(InventoryV3PeripheralKind kind)
        {
            switch (kind)
            {
                case InventoryV3PeripheralKind.StorageChest: return typeof(InventoryChest);
                case InventoryV3PeripheralKind.Vendor: return typeof(InventoryVendor);
                case InventoryV3PeripheralKind.CookingStation: return typeof(InventoryCookingStation);
                case InventoryV3PeripheralKind.LootBag: return typeof(InventoryLootBag);
                case InventoryV3PeripheralKind.ItemPickup: return typeof(InventoryWorldItem);
                case InventoryV3PeripheralKind.CurrencyPickup: return typeof(InventoryCurrencyPickup);
                case InventoryV3PeripheralKind.WorldSpawner: return typeof(InventoryWorldSpawner);
                default: return typeof(InventoryCurrencyAccount);
            }
        }

        private static void EnsureIdentity(InventoryV3SetupExecutionContext undo, Component target, string property, string prefix,
            bool replaceComponentDefault = false)
        {
            var so = new SerializedObject(target);
            SerializedProperty id = so.FindProperty(property);
            if (id == null || (!replaceComponentDefault && !string.IsNullOrWhiteSpace(id.stringValue))) return;
            undo.RecordObject(target);
            id.stringValue = $"inv3.{prefix}.{Guid.NewGuid():N}";
            so.ApplyModifiedProperties(); undo.MarkDirty(target);
        }

        private static void SetReference(InventoryV3SetupExecutionContext undo, Component target, string property, UnityEngine.Object value)
        {
            if (target == null || value == null) return;
            var so = new SerializedObject(target); SerializedProperty reference = so.FindProperty(property);
            if (reference == null || reference.objectReferenceValue == value) return;
            undo.RecordObject(target); reference.objectReferenceValue = value; so.ApplyModifiedProperties(); undo.MarkDirty(target);
        }

        private static void PopulateCurrenciesFromAccount(InventoryV3SetupExecutionContext undo, Component vendor, InventoryCurrencyAccount account)
        {
            if (account == null) return;
            var vendorSo = new SerializedObject(vendor); SerializedProperty destination = vendorSo.FindProperty("currencies");
            SerializedProperty source = new SerializedObject(account).FindProperty("currencies");
            if (destination == null || source == null || destination.arraySize > 0 || source.arraySize == 0) return;
            undo.RecordObject(vendor); destination.arraySize = source.arraySize;
            for (int i = 0; i < source.arraySize; i++) destination.GetArrayElementAtIndex(i).objectReferenceValue = source.GetArrayElementAtIndex(i).objectReferenceValue;
            vendorSo.ApplyModifiedProperties(); undo.MarkDirty(vendor);
        }

        private static void PopulateCurrencyFromAccount(InventoryV3SetupExecutionContext undo, Component pickup, InventoryCurrencyAccount account)
        {
            if (account == null || !Missing(pickup, "currency")) return;
            SerializedProperty currencies = new SerializedObject(account).FindProperty("currencies");
            if (currencies?.arraySize == 1) SetReference(undo, pickup, "currency", currencies.GetArrayElementAtIndex(0).objectReferenceValue);
        }

        private static bool Missing(Component target, string property) => target == null || new SerializedObject(target).FindProperty(property)?.objectReferenceValue == null;
        private static bool MissingIdentity(Component target, string property) => target == null || string.IsNullOrWhiteSpace(new SerializedObject(target).FindProperty(property)?.stringValue);
        private static UnityEngine.Object Reference(Component target, string property) => target == null ? null : new SerializedObject(target).FindProperty(property)?.objectReferenceValue;
        private static bool IsInteractive(InventoryV3PeripheralKind kind) => kind == InventoryV3PeripheralKind.StorageChest || kind == InventoryV3PeripheralKind.Vendor || kind == InventoryV3PeripheralKind.CookingStation || kind == InventoryV3PeripheralKind.LootBag;
        private static string InteractionTargetProperty(InventoryV3PeripheralKind kind) => kind == InventoryV3PeripheralKind.StorageChest ? "chest" : kind == InventoryV3PeripheralKind.Vendor ? "vendor" : kind == InventoryV3PeripheralKind.CookingStation ? "cookingStation" : kind == InventoryV3PeripheralKind.LootBag ? "lootBag" : kind == InventoryV3PeripheralKind.CurrencyPickup ? "currencyPickup" : "worldItem";
        private static InventoryInteractionKind InteractionKind(InventoryV3PeripheralKind kind) => kind == InventoryV3PeripheralKind.StorageChest ? InventoryInteractionKind.Chest : kind == InventoryV3PeripheralKind.Vendor ? InventoryInteractionKind.Shop : kind == InventoryV3PeripheralKind.CookingStation ? InventoryInteractionKind.Cooking : kind == InventoryV3PeripheralKind.LootBag ? InventoryInteractionKind.Loot : kind == InventoryV3PeripheralKind.CurrencyPickup ? InventoryInteractionKind.Currency : InventoryInteractionKind.Item;
        private static string InteractionTitle(InventoryV3PeripheralKind kind) => kind == InventoryV3PeripheralKind.StorageChest ? "Open Storage" : kind == InventoryV3PeripheralKind.Vendor ? "Browse Shop" : kind == InventoryV3PeripheralKind.CookingStation ? "Cook" : kind == InventoryV3PeripheralKind.LootBag ? "Inspect Loot" : kind == InventoryV3PeripheralKind.CurrencyPickup ? "Collect Currency" : "Pick Up Item";
        private static string InteractionDescription(InventoryV3PeripheralKind kind) => $"Interact with this {Display(kind).ToLowerInvariant()}.";
        private static string DefaultName(InventoryV3PeripheralKind kind) => "Inventory V3 " + Display(kind);
        private static string Display(InventoryV3PeripheralKind kind) => ObjectNames.NicifyVariableName(kind.ToString());
        private static T[] FindScene<T>(Scene scene) where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(value => value != null && value.gameObject.scene == scene).ToArray();
        private static IInventoryV3SetupStep Conflict(string id, string title, string description, string target) => new ConflictStep(id, title, description, target);

        // ---- Scenario extras: naming, placement, content seeding, and a visible placeholder ----

        private static string ResolveName(RigContext rig)
        {
            if (!string.IsNullOrWhiteSpace(rig.Options.CustomName)) return rig.Options.CustomName.Trim();
            if (rig.Kind == InventoryV3PeripheralKind.ItemPickup && rig.Options.Item != null)
                return rig.Options.Item.DisplayName + " Pickup";
            if (rig.Kind == InventoryV3PeripheralKind.CurrencyPickup && rig.Options.Currency != null)
                return rig.Options.Currency.DisplayName + " Pickup";
            return DefaultName(rig.Kind);
        }

        private static void ApplyPlacement(GameObject target, InventoryV3PeripheralOptions options)
        {
            if (options.Placement != InventoryV3PlacementMode.SceneViewPivot) return;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) target.transform.position = view.pivot;
        }

        private static void ApplyContent(InventoryV3SetupExecutionContext undo, RigContext rig, Component primary,
            InventoryV3Controller inventory, InventoryFeatureShowcaseController showcase, InventoryCurrencyAccount account)
        {
            InventoryV3PeripheralOptions options = rig.Options;
            switch (rig.Kind)
            {
                case InventoryV3PeripheralKind.StorageChest:
                    InventoryChest chest = (InventoryChest)primary;
                    InventoryChestCoordinator coordinator = inventory != null ? inventory.GetComponent<InventoryChestCoordinator>() : null;
                    undo.RecordObject(chest);
                    chest.EditorConfigure(StringValue(chest, "chestId"), options.Capacity ?? IntValue(chest, "capacity"),
                        inventory != null ? inventory.Catalog : null, coordinator, options.StartingItems);
                    undo.MarkDirty(chest);
                    break;
                case InventoryV3PeripheralKind.Vendor:
                    SetReference(undo, primary, "definition", options.VendorDefinition);
                    break;
                case InventoryV3PeripheralKind.CookingStation:
                    // Cooking quality is set on the station's recipes; the campfire only opens the station.
                    break;
                case InventoryV3PeripheralKind.LootBag:
                    SetReference(undo, primary, "lootTable", options.LootTable);
                    break;
                case InventoryV3PeripheralKind.ItemPickup:
                    InventoryWorldItem worldItem = (InventoryWorldItem)primary;
                    undo.RecordObject(worldItem);
                    worldItem.EditorConfigure(options.Item, options.Quantity, inventory);
                    undo.MarkDirty(worldItem);
                    break;
                case InventoryV3PeripheralKind.CurrencyPickup:
                    InventoryCurrencyPickup pickup = (InventoryCurrencyPickup)primary;
                    undo.RecordObject(pickup);
                    pickup.EditorConfigure(account, options.Currency, options.CurrencyAmount, showcase, false);
                    undo.MarkDirty(pickup);
                    break;
                case InventoryV3PeripheralKind.WorldSpawner:
                    SetReference(undo, primary, "lootTable", options.LootTable);
                    break;
                case InventoryV3PeripheralKind.CurrencyAccount:
                    InventoryCurrencyAccount created = (InventoryCurrencyAccount)primary;
                    string id = string.IsNullOrWhiteSpace(options.AccountId) ? StringValue(created, "accountId") : options.AccountId;
                    undo.RecordObject(created);
                    created.EditorConfigure(id, options.Currencies, options.StartingBalances);
                    undo.MarkDirty(created);
                    break;
            }
        }

        private static bool ContentApplied(RigContext rig)
        {
            Component primary = Primary(rig.Target, rig.Kind);
            if (primary == null) return false;
            InventoryV3PeripheralOptions options = rig.Options;
            switch (rig.Kind)
            {
                case InventoryV3PeripheralKind.StorageChest:
                    return (!options.Capacity.HasValue || IntValue(primary, "capacity") == options.Capacity.Value) &&
                           ArraySize(primary, "startingItems") >= options.StartingItems.Count;
                case InventoryV3PeripheralKind.Vendor: return Reference(primary, "definition") == options.VendorDefinition;
                case InventoryV3PeripheralKind.CookingStation: return true;
                case InventoryV3PeripheralKind.LootBag: return Reference(primary, "lootTable") == options.LootTable;
                case InventoryV3PeripheralKind.ItemPickup:
                    return Reference(primary, "item") == options.Item && IntValue(primary, "quantity") == options.Quantity;
                case InventoryV3PeripheralKind.CurrencyPickup:
                    return Reference(primary, "currency") == options.Currency && LongValue(primary, "amount") == options.CurrencyAmount;
                case InventoryV3PeripheralKind.WorldSpawner: return Reference(primary, "lootTable") == options.LootTable;
                case InventoryV3PeripheralKind.CurrencyAccount:
                    return ArraySize(primary, "currencies") >= options.Currencies.Count &&
                           ArraySize(primary, "startingBalances") >= options.StartingBalances.Count;
                default: return true;
            }
        }

        private static bool HasVisual(GameObject target) => target != null && target.GetComponentInChildren<Renderer>() != null;

        private static void AddVisual(InventoryV3SetupExecutionContext undo, GameObject target, InventoryV3PeripheralOptions options)
        {
            if (HasVisual(target)) return;
            GameObject visual = null;
            if (options.Visual == InventoryV3VisualMode.Prefab && options.VisualPrefab != null)
                visual = PrefabUtility.InstantiatePrefab(options.VisualPrefab, target.scene) as GameObject;
            else if (options.Visual == InventoryV3VisualMode.Primitive)
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Collider primitiveCollider = visual.GetComponent<Collider>();
                if (primitiveCollider != null) UnityEngine.Object.DestroyImmediate(primitiveCollider);
            }
            if (visual == null) return;
            visual.name = "Visual";
            undo.RegisterCreatedObject(visual);
            if (options.Visual == InventoryV3VisualMode.Prefab) KeepLooksOnly(visual);
            Undo.SetTransformParent(visual.transform, target.transform, "Add Peripheral Visual");
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            if (options.Visual == InventoryV3VisualMode.Primitive) visual.transform.localScale = Vector3.one * 0.6f;
            undo.MarkDirty(visual);
        }

        /// <summary>
        /// An item's world prefab is a full pickup (item, interaction, Pickable, collider, Rigidbody). As another pickup's
        /// visual it would be a second, item-less pickup that falls away from its parent, so only its meshes are kept.
        /// Components another one requires are removed after it, over a few passes.
        /// </summary>
        internal static void KeepLooksOnly(GameObject visual)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                bool removed = false;
                foreach (Component component in visual.GetComponentsInChildren<Component>(true))
                {
                    if (!(component is MonoBehaviour || component is Collider || component is Rigidbody)) continue;
                    if (IsRequiredByAnother(component)) continue;
                    UnityEngine.Object.DestroyImmediate(component);
                    removed = true;
                }
                if (!removed) return;
            }
        }

        private static bool IsRequiredByAnother(Component component)
        {
            Type type = component.GetType();
            foreach (Component other in component.GetComponents<Component>())
            {
                if (other == null || other == component) continue;
                foreach (RequireComponent require in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if (Requires(require.m_Type0, type) || Requires(require.m_Type1, type) || Requires(require.m_Type2, type)) return true;
            }
            return false;
        }

        private static bool Requires(Type required, Type type) => required != null && required.IsAssignableFrom(type);

        private static void SizeColliderToVisual(InventoryV3SetupExecutionContext undo, GameObject target)
        {
            BoxCollider box = target.GetComponent<BoxCollider>();
            Renderer renderer = target.GetComponentInChildren<Renderer>();
            if (box == null || renderer == null) return;
            Bounds bounds = renderer.bounds;
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            foreach (Renderer other in renderers) bounds.Encapsulate(other.bounds);
            Vector3 size = target.transform.InverseTransformVector(bounds.size);
            undo.RecordObject(box);
            box.center = target.transform.InverseTransformPoint(bounds.center);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            undo.MarkDirty(box);
        }

        private static string BuildSuccessMessage(RigContext rig)
        {
            string name = rig.Target != null ? rig.Target.name : Display(rig.Kind);
            return rig.Options.HasSeedContent(rig.Kind)
                ? $"{name} is ready to use. Fine-tune anything else on its inspector."
                : $"{name} is set up. Assign any content it needs (highlighted on its inspector) to finish.";
        }

        private static void SetFloat(InventoryV3SetupExecutionContext undo, Component target, string property, float value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            SerializedProperty field = so.FindProperty(property);
            if (field == null || Mathf.Approximately(field.floatValue, value)) return;
            undo.RecordObject(target); field.floatValue = value; so.ApplyModifiedProperties(); undo.MarkDirty(target);
        }

        private static int IntValue(Component target, string property) => target == null ? 0 : new SerializedObject(target).FindProperty(property)?.intValue ?? 0;
        private static long LongValue(Component target, string property) => target == null ? 0 : new SerializedObject(target).FindProperty(property)?.longValue ?? 0;
        private static float FloatValue(Component target, string property) => target == null ? 0f : new SerializedObject(target).FindProperty(property)?.floatValue ?? 0f;
        private static string StringValue(Component target, string property) => target == null ? string.Empty : new SerializedObject(target).FindProperty(property)?.stringValue ?? string.Empty;
        private static int ArraySize(Component target, string property) => target == null ? 0 : new SerializedObject(target).FindProperty(property)?.arraySize ?? 0;

        private sealed class RigContext
        {
            public RigContext(InventoryV3PeripheralKind kind, GameObject target, Scene scene, InventoryV3Controller core, bool prefabMode, InventoryV3PeripheralOptions options) { Kind = kind; Target = target; Scene = scene; Core = core; PrefabMode = prefabMode; Options = options ?? InventoryV3PeripheralOptions.LogicOnly; }
            public InventoryV3PeripheralKind Kind; public GameObject Target; public Scene Scene; public InventoryV3Controller Core; public bool PrefabMode; public InventoryV3PeripheralOptions Options;
        }

        private sealed class PeripheralRigStep : IInventoryV3SetupStep
        {
            private readonly RigContext rig;
            public PeripheralRigStep(RigContext value, InventoryV3SetupOperationKind kind) { rig = value; Kind = kind; }
            public string Id => "PERIPHERAL-RIG-" + rig.Kind.ToString().ToUpperInvariant();
            public string Title => (Kind == InventoryV3SetupOperationKind.Create ? "Create " : "Repair ") + Display(rig.Kind);
            public string Description => rig.Options.HasSeedContent(rig.Kind) || rig.Options.WantsVisual
                ? "Creates the object with its components and collider, seeds the content you set, adds a visible placeholder, and wires it to the scene's inventory."
                : "Creates or adopts the component, collider, interaction and Malbers bridge, then wires it to the scene's inventory, wallet, drop and persistence authorities without replacing authored content.";
            public string Target => rig.Target != null ? rig.Target.name : rig.Scene.name;
            public InventoryV3SetupOperationKind Kind { get; }
            public bool IsExecutable => Kind != InventoryV3SetupOperationKind.Skip && NeedsInfrastructure(rig);
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => Configure(context, rig);
        }

        private sealed class ConflictStep : IInventoryV3SetupStep
        {
            public ConflictStep(string id, string title, string description, string target) { Id = id; Title = title; Description = description; Target = target; }
            public string Id { get; } public string Title { get; } public string Description { get; } public string Target { get; }
            public InventoryV3SetupOperationKind Kind => InventoryV3SetupOperationKind.Conflict;
            public bool IsExecutable => false;
            public InventoryV3SetupStepResult Execute(InventoryV3SetupExecutionContext context) => InventoryV3SetupStepResult.Failure(Description);
        }
    }
}
