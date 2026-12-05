using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryLoadoutController)), CanEditMultipleObjects]
    public sealed class InventoryLoadoutControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "References", "Events" };

        protected override string Description => "Hotbar and equipment for the player's inventory";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(() => Fields("hotbarViews", "previousHotbarPageButton", "nextHotbarPageButton", "hotbarPageLabel"));
                    Group(() => Fields("equipButton", "unequipButton", "addToHotbarButton", "offHandEquipButton", "equipmentStatusText"));
                    break;
                case 2:
                    Group(() => Fields("onItemEquipped", "onItemUnequipped", "onHandsSwapped", "onHotbarActivated"));
                    break;
                default:
                    Group(() =>
                    {
                        Fields("inventoryController", "capacityProfile", "hotbarCapacity", "equipmentProfile");
                        SerializedProperty profile = serializedObject.FindProperty("capacityProfile");
                        if (!profile.hasMultipleDifferentValues && profile.objectReferenceValue is InventoryCapacityProfile capacity)
                            Hint($"The capacity profile gives the hotbar {capacity.HotbarCapacity} slots.");
                    });
                    Group(() => Field("initialHotbarItems"));
                    Group(DrawPersistence);
                    Tools(CoreInspectorLayout.PlayerSetup);
                    break;
            }
        }

        private void DrawPersistence()
        {
            bool coordinated = targets.OfType<Component>().Any(value => value.GetComponent<InventoryPersistenceCoordinator>() != null);
            SerializedProperty load = serializedObject.FindProperty("loadExistingSaveOnStart");
            SerializedProperty save = serializedObject.FindProperty("autoSave");
            bool usesFile = load.boolValue || save.boolValue || load.hasMultipleDifferentValues || save.hasMultipleDifferentValues;
            using (new EditorGUI.DisabledScope(coordinated))
            {
                Fields("loadExistingSaveOnStart", "autoSave");
                Field("saveFileName", show: coordinated || usesFile);
            }
            if (coordinated) Hint("Saved by the Persistence Coordinator on this object.");
        }
    }

    [CustomEditor(typeof(InventoryInputRouter)), CanEditMultipleObjects]
    public sealed class InventoryInputRouterEditor : InventoryV3Inspector
    {
        protected override string Description => "Rebindable inventory controls for keyboard, mouse and gamepad";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("actions", "Input Actions");
                SerializedProperty actions = serializedObject.FindProperty("actions");
                var asset = actions.hasMultipleDifferentValues ? null : actions.objectReferenceValue as InputActionAsset;
                StringPopup("actionMapName", asset != null ? asset.actionMaps.Select(map => map.name).ToArray() : null, "Action Map");
                if (asset != null)
                    Hint("The asset is never modified. If it has no map with this name, the built-in keyboard and gamepad map is used.");
            });
            Group(() =>
            {
                Field("repeatDelay", "Initial Repeat Delay");
                Field("repeatRate", "Held Repeat Rate");
                Field("persistBindingOverrides");
            });
            Tools(CoreInspectorLayout.PlayerSetup);
        }
    }

    [CustomEditor(typeof(InventoryUIStateCoordinator)), CanEditMultipleObjects]
    public sealed class InventoryUIStateCoordinatorEditor : InventoryV3Inspector
    {
        protected override string Description => "Owns the open inventory screen, gameplay locks and the cursor";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Fields("disableWhileScreenOpen", "manageCursor");
                Hint("These behaviours are turned off while a screen is open and restored when the last one closes. " +
                     "The Malbers Player Bridge locks the character's movement itself.");
            });
            Group(() => Field("onStateChanged"));
            Tools(CoreInspectorLayout.PlayerSetup);
        }

        protected override void DrawRuntime()
        {
            var state = (InventoryUIStateCoordinator)target;
            Readout("State", state.CurrentState);
            Readout("Blocks gameplay", state.BlocksGameplay);
        }
    }

    [CustomEditor(typeof(InventoryPersistenceCoordinator)), CanEditMultipleObjects]
    public sealed class InventoryPersistenceCoordinatorEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Storage" };

        protected override string Description => "Saves and loads the player and the world as one file";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Fields("saveFileName", "loadOnStart"));
                Group(() => Fields("autoSave", "autoSaveDelay"));
                Group(() => Fields("protection", "keyProvider"));
                return;
            }

            Group(() =>
            {
                AutoField("inventory", "the inventory on this object");
                AutoField("loadout", "the loadout on this object");
                AutoField("features", "the feature screens on this object");
                AutoField("notifications", "the notification presenter on this object");
                AutoField("input", "the input router on this object");
                Field("recipeCatalog");
                AutoField("workbench", "the workbench on this object");
                AutoField("statusReceiver", "the status receiver marked as the player");
            });

            var coordinator = (InventoryPersistenceCoordinator)target;
            bool live = Application.isPlaying && Single;
            Tools(new (string label, bool enabled, Action action)[]
            {
                ("Save Now", live, () => coordinator.Save()),
                ("Load Now", live, () => coordinator.Load())
            }.Concat(CoreInspectorLayout.PlayerSetup).ToArray());
        }

        protected override void DrawRuntime()
        {
            var coordinator = (InventoryPersistenceCoordinator)target;
            InventoryPersistenceResult last = coordinator.LastResult;
            Readout("Path", coordinator.SavePath);
            Readout("Save exists", coordinator.SaveExists);
            Readout("Last result", last.Message == null ? null : (last.Succeeded ? "Done: " : "Failed: ") + last.Message);
            Readout("Play time", TimeSpan.FromSeconds(coordinator.PlaySeconds).ToString(@"h\:mm\:ss"));
        }
    }
}
