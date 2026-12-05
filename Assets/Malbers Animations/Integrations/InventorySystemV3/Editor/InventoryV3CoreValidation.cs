using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public static class InventoryV3CoreValidationService
    {
        public const string MissingReference = "INV3-CORE-001";
        public const string InvalidIdentity = "INV3-CORE-002";
        public const string InvalidCapacity = "INV3-CORE-003";
        public const string InvalidStartingContent = "INV3-CORE-004";
        public const string PersistenceConflict = "INV3-CORE-005";
        public const string InvalidInput = "INV3-CORE-006";
        public const string InvalidEquipmentMapping = "INV3-CORE-007";
        public const string InvalidProtection = "INV3-CORE-008";

        public static InventoryV3ValidationResult Validate(UnityEngine.Object target)
        {
            if (target is InventoryV3Controller controller) return ValidateController(controller);
            if (target is InventoryLoadoutController loadout) return ValidateLoadout(loadout);
            if (target is InventoryInputRouter input) return ValidateInput(input);
            if (target is InventoryUIStateCoordinator state) return ValidateState(state);
            if (target is InventoryPersistenceCoordinator persistence) return ValidatePersistence(persistence);
            string type = target?.GetType().Name;
            if (type == "MalbersInventoryPlayerBridge") return ValidateReferences(target, "inventory", "loadout", "uiState", "animal");
            if (type == "MalbersEquipmentBridge") return ValidateEquipmentBridge(target);
            if (type == "MalbersInventoryStatReceiver")
                return target is Component receiver && receiver.GetComponentInParent<MalbersAnimations.Stats>(true) != null
                    ? new InventoryV3ValidationResult(new List<InventoryV3ValidationIssue>())
                    : ValidateReferences(target, "stats");
            if (type == "MalbersInteractionInputBridge") return ValidateInteractionInput(target);
            return new InventoryV3ValidationResult(Array.Empty<InventoryV3ValidationIssue>());
        }

        public static InventoryV3ValidationResult ValidatePlayer(GameObject player)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (player == null)
            {
                issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Error, "Select a player GameObject.", null));
                return new InventoryV3ValidationResult(issues);
            }
            string[] bridges = { "MalbersInventoryPlayerBridge", "MalbersEquipmentBridge", "MalbersInventoryStatReceiver", "MalbersInteractionInputBridge" };
            foreach (string bridge in bridges)
            {
                Component component = player.GetComponents<Component>().FirstOrDefault(value => value != null && value.GetType().Name == bridge);
                if (component == null) issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Warning,
                    $"{ObjectNames.NicifyVariableName(bridge)} is not installed on the selected player.", player));
                else issues.AddRange(Validate(component).Issues);
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateController(InventoryV3Controller controller)
        {
            var issues = new List<InventoryV3ValidationIssue>(InventoryV3ValidationService.ValidateController(controller).Issues);
            var serialized = new SerializedObject(controller);
            string id = serialized.FindProperty("containerId")?.stringValue;
            int duplicateIds = FindScene<InventoryV3Controller>(controller).Count(value => string.Equals(
                new SerializedObject(value).FindProperty("containerId")?.stringValue, id, StringComparison.Ordinal));
            if (!string.IsNullOrWhiteSpace(id) && duplicateIds > 1)
                issues.Add(Issue(InvalidIdentity, InventoryV3IssueSeverity.Error,
                    $"Container ID '{id}' is used by {duplicateIds} controllers in this scene.", controller));

            int resolvedCapacity = serialized.FindProperty("capacityProfile")?.objectReferenceValue is InventoryCapacityProfile profile
                ? profile.GlobalCapacity : Mathf.Max(1, serialized.FindProperty("capacity")?.intValue ?? 1);
            SerializedProperty seeds = serialized.FindProperty("initialItems");
            int total = 0;
            for (int i = 0; seeds != null && i < seeds.arraySize; i++)
            {
                SerializedProperty seed = seeds.GetArrayElementAtIndex(i);
                if (seed.FindPropertyRelative("item").objectReferenceValue == null)
                    issues.Add(Issue(InvalidStartingContent, InventoryV3IssueSeverity.Error, $"Starting item row {i + 1} has no item.", controller));
                total += Mathf.Max(1, seed.FindPropertyRelative("quantity").intValue);
            }
            if (total > resolvedCapacity)
                issues.Add(Issue(InvalidStartingContent, InventoryV3IssueSeverity.Warning,
                    $"Starting quantity {total} exceeds resolved capacity {resolvedCapacity}; stack rules determine whether seeding succeeds.", controller));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateLoadout(InventoryLoadoutController loadout)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(loadout);
            Require(serialized, loadout, issues, "inventoryController", "Authoritative inventory");
            Require(serialized, loadout, issues, "equipmentProfile", "Equipment profile");
            int capacity = serialized.FindProperty("capacityProfile")?.objectReferenceValue is InventoryCapacityProfile profile
                ? profile.HotbarCapacity : Mathf.Max(1, serialized.FindProperty("hotbarCapacity")?.intValue ?? 1);
            int views = serialized.FindProperty("hotbarViews")?.arraySize ?? 0;
            if (views == 0) issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Error, "At least one hotbar view is required.", loadout));
            if (capacity < views) issues.Add(Issue(InvalidCapacity, InventoryV3IssueSeverity.Information,
                $"The hotbar holds {capacity} items, so {views - capacity} of its {views} slots stay hidden.", loadout));
            SerializedProperty initial = serialized.FindProperty("initialHotbarItems");
            if ((initial?.arraySize ?? 0) > capacity) issues.Add(Issue(InvalidStartingContent, InventoryV3IssueSeverity.Warning,
                "Initial hotbar assignments exceed resolved hotbar capacity.", loadout));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateInput(InventoryInputRouter input)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(input);
            string map = serialized.FindProperty("actionMapName")?.stringValue;
            if (string.IsNullOrWhiteSpace(map)) issues.Add(Issue(InvalidInput, InventoryV3IssueSeverity.Error,
                "The input action-map name cannot be empty.", input));
            if (serialized.FindProperty("actions")?.objectReferenceValue == null)
                issues.Add(Issue(InvalidInput, InventoryV3IssueSeverity.Information,
                    "No InputActionAsset is assigned. The tested keyboard/gamepad fallback map will be created at runtime.", input));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateState(InventoryUIStateCoordinator state)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            SerializedProperty list = new SerializedObject(state).FindProperty("disableWhileScreenOpen");
            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                UnityEngine.Object value = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (value == null) issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Warning,
                    $"Gameplay lock row {i + 1} is missing its Behaviour.", state));
                else if (!seen.Add(value)) issues.Add(Issue(InvalidEquipmentMapping, InventoryV3IssueSeverity.Warning,
                    $"'{value.name}' appears more than once in the gameplay-lock list.", state));
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidatePersistence(InventoryPersistenceCoordinator persistence)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(persistence);
            // Empty references are found on the same GameObject at runtime.
            if (persistence.GetComponent<InventoryV3Controller>() == null) Require(serialized, persistence, issues, "inventory", "Inventory");
            if (persistence.GetComponent<InventoryLoadoutController>() == null) Require(serialized, persistence, issues, "loadout", "Loadout");
            if (string.IsNullOrWhiteSpace(serialized.FindProperty("saveFileName")?.stringValue))
                issues.Add(Issue(InvalidIdentity, InventoryV3IssueSeverity.Error, "A world-save filename is required.", persistence));
            int owners = FindScene<InventoryPersistenceCoordinator>(persistence).Length;
            if (owners > 1) issues.Add(Issue(PersistenceConflict, InventoryV3IssueSeverity.Error,
                $"The scene contains {owners} persistence coordinators. Exactly one can be authoritative.", persistence));
            if (persistence.Protection == InventorySaveProtection.AuthenticatedPassphrase && !persistence.CanEncrypt)
                issues.Add(Issue(InvalidProtection, InventoryV3IssueSeverity.Error,
                    "Passphrase protection needs a Key Provider: a component that implements IInventorySaveKeyProvider.", persistence));
            return new InventoryV3ValidationResult(issues);
        }

        // The profile is optional: without one, only the main-hand Weapon Manager is presented (IR-D11).
        private static InventoryV3ValidationResult ValidateEquipmentBridge(UnityEngine.Object target)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateReferences(target, "loadout", "characterRoot").Issues);
            if (new SerializedObject(target).FindProperty("equipmentProfile")?.objectReferenceValue == null)
                issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Information,
                    "No equipment profile: only the main-hand Weapon Manager is used.", target));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateInteractionInput(UnityEngine.Object target)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateReferences(target, "inputSource", "presenter", "uiState").Issues);
            UnityEngine.Object source = new SerializedObject(target).FindProperty("inputSource")?.objectReferenceValue;
            if (source != null && !(source is IInputSource))
                issues.Add(Issue(InvalidInput, InventoryV3IssueSeverity.Error,
                    $"'{source.GetType().Name}' is not a Malbers input source. Assign the character's Malbers Input or MInputLink.", target));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateReferences(UnityEngine.Object target, params string[] names)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(target);
            foreach (string name in names) Require(serialized, target, issues, name, ObjectNames.NicifyVariableName(name));
            return new InventoryV3ValidationResult(issues);
        }

        private static void Require(SerializedObject serialized, UnityEngine.Object context,
            ICollection<InventoryV3ValidationIssue> issues, string property, string label)
        {
            if (serialized.FindProperty(property)?.objectReferenceValue == null)
                issues.Add(Issue(MissingReference, InventoryV3IssueSeverity.Error, $"{label} is not assigned.", context));
        }

        private static T[] FindScene<T>(Component context) where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == context.gameObject.scene).ToArray();

        private static InventoryV3ValidationIssue Issue(string id, InventoryV3IssueSeverity severity,
            string message, UnityEngine.Object context) => new InventoryV3ValidationIssue(id, severity, message, context);
    }
}
