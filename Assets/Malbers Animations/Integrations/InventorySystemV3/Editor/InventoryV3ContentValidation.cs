using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Read-only content validation for content definitions and typed action assets.</summary>
    public static class InventoryV3ContentValidationService
    {
        public const string MissingStableId = "INV3-CONTENT-001";
        public const string DuplicateStableId = "INV3-CONTENT-002";
        public const string NullListReference = "INV3-CONTENT-003";
        public const string DuplicateListReference = "INV3-CONTENT-004";
        public const string InvalidDefinition = "INV3-CONTENT-005";
        public const string IncompatibleAction = "INV3-CONTENT-006";
        public const string MissingSuperItem = "INV3-CONTENT-007";
        public const string SharedSuperItemPrefab = "INV3-CONTENT-008";
        public const string SlotNotInProfile = "INV3-CONTENT-009";
        public const string ActionIncomplete = "INV3-CONTENT-010";
        public const string TurnIntoNeedsConsume = "INV3-CONTENT-011";
        public const string CurrencyNotInWallet = "INV3-CONTENT-012";
        public const string TeleportPointMissing = "INV3-CONTENT-013";
        public const string BagOverCap = "INV3-CONTENT-014";
        public const string AmmoWithoutType = "INV3-CONTENT-015";
        public const string AmmoNotLinked = "INV3-CONTENT-016";
        public const string RangedWithoutAmmo = "INV3-CONTENT-017";
        public const string AmmoWithoutArrowBridge = "INV3-CONTENT-018";
        /// <summary>A status effect's particle prefab was deleted (the reference is missing, not empty).</summary>
        public const string MissingEffectPrefab = "INV3-CONTENT-019";
        /// <summary>A status effect's particle prefab is far heavier than the shipped effects (more than twice their particle budget).</summary>
        public const string HeavyEffectPrefab = "INV3-CONTENT-020";
        /// <summary>A pair's Also covers list is wrong: a weapon slot, its own slot, a repeat, or a slot not in the profile.</summary>
        public const string PairBadSlots = "INV3-CONTENT-021";
        /// <summary>A left and a right single item look like one pair; offers to merge them into a new pair item.</summary>
        public const string MirroredPairFound = "INV3-CONTENT-022";
        /// <summary>An item on the old Feet slot type covers only the right foot; offers to make it a pair of boots.</summary>
        public const string FeetCoversOneFoot = "INV3-CONTENT-023";

        public static InventoryV3ValidationResult Validate(UnityEngine.Object target)
        {
            if (target is InventoryItemDefinition item) return ValidateItem(item);
            if (target is InventoryItemAction action) return ValidateAction(action);
            if (target is InventoryItemCatalog itemCatalog) return ValidateCatalog(itemCatalog, "items", "itemId");
            if (target is InventoryRecipeCatalog recipeCatalog) return ValidateCatalog(recipeCatalog, "recipes", "recipeId");
            if (target is InventoryCapacityProfile capacity) return ValidateCapacity(capacity);
            if (target is InventoryEquipmentSlotDefinition slot) return ValidateSlot(slot);
            if (target is InventoryEquipmentProfile equipment) return ValidateCatalog(equipment, "slots", "slotId");
            if (target is InventoryCurrencyDefinition currency) return ValidateIdentity(currency, "currencyId");
            if (target is InventoryRecipeDefinition recipe) return ValidateRecipe(recipe);
            if (target is InventoryVendorDefinition vendor) return ValidateVendor(vendor);
            if (target is InventoryLootTable loot) return ValidateLoot(loot);
            if (target is InventoryStationType station) return ValidateStationType(station);
            if (target is InventorySocketableDefinition socketable) return ValidateSocketable(socketable);
            if (target is InventoryRuneWordDefinition word) return ValidateRuneWord(word);
            if (target is InventoryEnchantmentDefinition enchantment) return ValidateEnchantment(enchantment);
            if (target is InventoryModificationCatalog modificationCatalog) return ValidateModificationCatalog(modificationCatalog);
            if (target is InventoryStatusEffectDefinition statusEffect) return ValidateStatusEffect(statusEffect);
            if (target is InventoryStatusEffectCatalog statusCatalog) return ValidateStatusCatalog(statusCatalog);
            if (target is InventoryStatusReaction reaction) return ValidateReaction(reaction);
            return new InventoryV3ValidationResult(Array.Empty<InventoryV3ValidationIssue>());
        }

        private static InventoryV3ValidationResult ValidateItem(InventoryItemDefinition item)
        {
            var issues = new List<InventoryV3ValidationIssue>(InventoryV3ValidationService.ValidateItem(item).Issues);
            if (item == null) return new InventoryV3ValidationResult(issues);
            AddDuplicateIdentityIssue(item, "itemId", issues);

            var serialized = new SerializedObject(item);
            foreach (InventoryItemActionPhase phase in Enum.GetValues(typeof(InventoryItemActionPhase)))
            {
                string name = InventoryItemDefinition.ActionFieldName(phase);
                SerializedProperty list = serialized.FindProperty(name);
                AddListIntegrityIssues(item, list, $"{phase} action", issues);
                if (list == null) continue;
                for (int i = 0; i < list.arraySize; i++)
                {
                    var action = list.GetArrayElementAtIndex(i).objectReferenceValue as InventoryItemAction;
                    if (action is InventoryDurabilityAction && !item.UsesDurability)
                        issues.Add(Issue(IncompatibleAction, InventoryV3IssueSeverity.Error,
                            $"{phase} action {i + 1} changes durability, but this item has no durability.", item));
                    if ((phase == InventoryItemActionPhase.Equip || phase == InventoryItemActionPhase.Unequip) && !item.IsEquippable)
                        issues.Add(Issue(IncompatibleAction, InventoryV3IssueSeverity.Error,
                            $"{phase} actions require an equipment-slot assignment.", item));
                }
            }
            if (item.Junk && !item.Sellable)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    "Marked as junk but can't be sold, so Select junk never picks it.", item));
            AddStartingEnchantmentIssues(item, issues);
            AddSuperItemIssues(item, issues);
            AddPairIssues(item, issues);
            // Turn into replaces the used item, so the item has to be used up.
            if (!item.ConsumeOnUse && item.GetActions(InventoryItemActionPhase.Use).Any(action => action is InventoryTurnIntoAction))
                issues.Add(Issue(TurnIntoNeedsConsume, InventoryV3IssueSeverity.Error,
                    "It turns into another item when used, so it has to be Consume on use (otherwise using it is always refused).", item));
            AddStatusListIssues(item, item.OnHitEffects, "On-hit effect", issues);
            AddStatusListIssues(item, item.GrantsWhileEquipped, "Equipped effect", issues);
            AddTriggerIssues(item, item.Triggers, issues);
            if ((item.GrantsWhileEquipped.Count > 0 || item.StatusResistances.Count > 0) && !item.IsEquippable)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    "Equipped effects and resistances only work while the item is equipped, but it has no equipment slot.", item));
            for (int i = 0; i < item.StatusResistances.Count; i++)
            {
                InventoryStatusResistance resistance = item.StatusResistances[i];
                if (resistance != null && resistance.effect == null && string.IsNullOrWhiteSpace(resistance.tag))
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                        $"Resistance {i + 1} names no effect or tag, so it protects against nothing.", item));
            }
            return new InventoryV3ValidationResult(issues);
        }

        // Armour that covers two slots: a wrong Also covers list, a left/right pair of singles that could be one item, and
        // old Feet items that only ever covered the right foot.
        private static void AddPairIssues(InventoryItemDefinition item, List<InventoryV3ValidationIssue> issues)
        {
            if (!item.IsEquippable) return;
            InventoryEquipmentProfile profile = ProfileWith(item.EquipmentSlotDefinition);
            string problem = InventoryV3ArmourPairs.CoverageProblem(item, profile);
            if (problem != null)
                issues.Add(Issue(PairBadSlots, InventoryV3IssueSeverity.Error,
                    $"It can't be worn as a pair: {problem}. Fix its Also covers list.", item));

            if (!item.IsMultiSlot && item.EquipmentSlotId.StartsWith("left-") && EditorUtility.IsPersistent(item))
            {
                IEnumerable<InventoryItemDefinition> candidates = AssetDatabase.FindAssets("t:" + nameof(InventoryItemDefinition))
                    .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(other => other != null && other != item && other.EquipmentSlotId == "right-" + item.EquipmentSlotId.Substring(5));
                foreach (InventoryV3ArmourPairs.MirroredPair pair in InventoryV3ArmourPairs.FindMirroredPairs(new[] { item }.Concat(candidates)))
                {
                    if (pair.Left != item || PairExists(pair)) continue;
                    issues.Add(Issue(MirroredPairFound, InventoryV3IssueSeverity.Recommendation,
                        $"{pair.Left.DisplayName} and {pair.Right.DisplayName} look like one pair. Players would collect, sell and repair them " +
                        $"separately. Merge makes a new pair item, {pair.Name}, and leaves both as they are.", item));
                    break;
                }
            }

            if (InventoryV3ArmourPairs.IsLegacyFeetSingle(item, profile))
                issues.Add(Issue(FeetCoversOneFoot, InventoryV3IssueSeverity.Recommendation,
                    "It uses the old Feet slot, which covers only the right foot. Make it a pair of boots to cover both feet.", item));
        }

        // A merged pair already made from these two: same left slot, covers the right slot, and named as the merge would.
        private static bool PairExists(InventoryV3ArmourPairs.MirroredPair pair) =>
            AssetDatabase.FindAssets("t:" + nameof(InventoryItemDefinition))
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Any(other => other != null && other.IsMultiSlot && other.EquipmentSlotId == pair.Left.EquipmentSlotId &&
                              other.AlsoCoversSlot(pair.Right.EquipmentSlotId) &&
                              string.Equals(other.DisplayName, pair.Name, StringComparison.OrdinalIgnoreCase));

        private static List<InventoryEquipmentProfile> cachedProfiles;
        private static double cachedProfilesAt = -10d;

        // Every item is checked in one pass, so the project's profiles are looked up once a second, not once per item.
        private static InventoryEquipmentProfile ProfileWith(InventoryEquipmentSlotDefinition slot)
        {
            if (slot == null) return null;
            if (cachedProfiles == null || EditorApplication.timeSinceStartup - cachedProfilesAt > 1d)
            {
                cachedProfiles = AssetDatabase.FindAssets("t:" + nameof(InventoryEquipmentProfile))
                    .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryEquipmentProfile>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(profile => profile != null).ToList();
                cachedProfilesAt = EditorApplication.timeSinceStartup;
            }
            return cachedProfiles.FirstOrDefault(profile => profile != null && profile.Slots.Contains(slot));
        }

        // Enchantment bonuses are looked up by ID in a modification catalog, so one missing from every catalog does nothing.
        private static void AddStartingEnchantmentIssues(InventoryItemDefinition item, List<InventoryV3ValidationIssue> issues)
        {
            InventoryEnchantmentDefinition enchantment = item.StartingEnchantment;
            if (enchantment == null) return;
            bool listed = AssetDatabase.FindAssets($"t:{nameof(InventoryModificationCatalog)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(AssetDatabase.GUIDToAssetPath(guid)))
                .Any(catalog => catalog != null && catalog.Enchantments.Contains(enchantment));
            if (!listed)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    $"Starting enchantment {enchantment.DisplayName} isn't in any Modification Catalog, so it gives no bonus. Add it to your catalog's Enchantments.", item));
            if (item.CanEnchant && !enchantment.Accepts(item))
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                    $"Starting enchantment {enchantment.DisplayName} isn't meant for {item.Category} items, so a station can't reapply it.", item));
        }

        // Bows and their arrows: ammo needs a kind and a Pouch reserve, a bow needs something to fire, and the projectile
        // needs the arrow bridge to carry the bow's upgrades.
        private static void AddAmmoIssues(InventoryItemDefinition item, List<InventoryV3ValidationIssue> issues)
        {
            if (item.Category == InventoryItemCategory.Ammo && item.AmmoType == null)
                issues.Add(Issue(AmmoWithoutType, InventoryV3IssueSeverity.Warning,
                    "This ammo has no ammo type, so no bow or gun can fire it. Choose one (for example Arrow).", item));
            if (item.IsRangedWeapon && EditorUtility.IsPersistent(item) && !InventoryV3Ammo.AnyAmmoOfType(item.FiresAmmo))
                issues.Add(Issue(RangedWithoutAmmo, InventoryV3IssueSeverity.Recommendation,
                    $"It fires {item.FiresAmmo.PluralName}, but no item is {item.FiresAmmo.DisplayName} ammo yet. Make some with the Ammo card.", item));
            if (!item.IsAmmo || !EditorUtility.IsPersistent(item) || InventoryV3ContentRegistrations.SuperItemCatalogs.Count == 0) return;
            MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog.AmmoEntry entry = InventoryV3Ammo.AmmoEntry(item, out _);
            if (entry == null)
                issues.Add(Issue(AmmoNotLinked, InventoryV3IssueSeverity.Warning,
                    "This ammo feeds no Pouch reserve, so Malbers bows and guns can't fire it. Link it in your Super Item catalog's Ammo list.", item));
            else if (entry.projectilePrefab != null && entry.projectilePrefab.GetComponent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersArrowBridge>() == null)
                issues.Add(Issue(AmmoWithoutArrowBridge, InventoryV3IssueSeverity.Recommendation,
                    $"Its projectile '{entry.projectilePrefab.name}' has no arrow bridge, so shots skip the bow's upgrades and enchantment and can't be picked up again.", item));
        }

        // Malbers weapons are linked by item ID in a Super Item catalog, so a weapon made outside the copy tools equips
        // nothing until it has an entry. Only checked for saved assets in projects that use a Super Item catalog.
        private static void AddSuperItemIssues(InventoryItemDefinition item, List<InventoryV3ValidationIssue> issues)
        {
            AddAmmoIssues(item, issues);
            if (!EditorUtility.IsPersistent(item) || InventoryV3ContentRegistrations.SuperItemCatalogs.Count == 0) return;
            if (InventoryV3ContentRegistrations.SuperItemEntry(item, out _) == null)
            {
                if (item.Category == InventoryItemCategory.Weapon && item.IsEquippable)
                    issues.Add(Issue(MissingSuperItem, InventoryV3IssueSeverity.Warning,
                        "This weapon has no Super Item, so equipping it shows nothing. Link it in your Super Item catalog.", item));
                return;
            }
            string owner = InventoryV3ContentRegistrations.PrefabOwnerIfShared(item);
            if (owner != null)
                issues.Add(Issue(SharedSuperItemPrefab, InventoryV3IssueSeverity.Recommendation,
                    $"It shares its Super Item prefab with '{owner}', so scene pickups of that prefab give '{owner}'. Give it its own prefab.", item));
        }

        // Actions that depend on the open scene: the wallet a currency goes in, a teleport destination, the bag's cap.
        private static void AddScenePlaceIssues(InventoryItemAction action, List<InventoryV3ValidationIssue> issues)
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            switch (action)
            {
                case InventoryCurrencyAction currency when currency.Currency != null:
                    InventoryCurrencyAccount[] wallets = InventoryV3HelperStatus.FindInScene<InventoryCurrencyAccount>(scene);
                    if (wallets.Length > 0 && !wallets.Any(wallet => wallet.Currencies.Contains(currency.Currency)))
                        issues.Add(Issue(CurrencyNotInWallet, InventoryV3IssueSeverity.Warning,
                            $"{currency.Currency.DisplayName} isn't in the open scene's wallet, so this can't give or take it there.", action));
                    break;
                case InventoryTeleportAction teleport when !string.IsNullOrWhiteSpace(teleport.PointId):
                    if (InventoryV3TeleportPoints.Find(teleport.PointId) == null)
                        issues.Add(Issue(TeleportPointMissing, InventoryV3IssueSeverity.Recommendation,
                            $"No {teleport.PointName} Teleport Point in the open scenes. Using it here is refused (fine if it's in another scene).", action));
                    break;
                case InventoryGrowBagAction grow when grow.ExtraSlots > 0:
                    foreach (InventoryV3Controller controller in InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(scene))
                    {
                        var profile = new SerializedObject(controller).FindProperty("capacityProfile")?.objectReferenceValue as InventoryCapacityProfile;
                        if (profile != null && profile.MaxExtraSlots > 0 && grow.ExtraSlots > profile.MaxExtraSlots)
                            issues.Add(Issue(BagOverCap, InventoryV3IssueSeverity.Warning,
                                $"It adds {grow.ExtraSlots} slots but {profile.name} allows only {profile.MaxExtraSlots} extra, so it's always refused.", action));
                    }
                    break;
            }
        }

        // A character only has the slots its equipment profile lists, so a slot in no profile can never be used.
        private static InventoryV3ValidationResult ValidateSlot(InventoryEquipmentSlotDefinition slot)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(slot, "slotId").Issues);
            if (EditorUtility.IsPersistent(slot) && !AssetDatabase.FindAssets("t:" + nameof(InventoryEquipmentProfile))
                    .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryEquipmentProfile>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Any(profile => profile != null && profile.Slots.Contains(slot)))
                issues.Add(Issue(SlotNotInProfile, InventoryV3IssueSeverity.Warning,
                    "No equipment profile has this slot, so no character can use it. Add it to your character's equipment profile.", slot));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateAction(InventoryItemAction action)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            if (action == null) return new InventoryV3ValidationResult(issues);
            var serialized = new SerializedObject(action);
            if (action is InventoryModifyStatAction &&
                string.IsNullOrWhiteSpace(serialized.FindProperty("statId")?.stringValue))
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                    "A stat action requires the receiver's stable stat ID.", action));
            if (!string.IsNullOrEmpty(action.SetupProblem))
                issues.Add(Issue(ActionIncomplete, InventoryV3IssueSeverity.Error, action.SetupProblem + " Until then, using the item is refused.", action));
            AddScenePlaceIssues(action, issues);
            if (action is InventoryLearnRecipeAction && serialized.FindProperty("recipe")?.objectReferenceValue == null)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                    "No fixed recipe is assigned; this action will use the invoking item's Recipe To Learn value.", action));
            if (action is InventoryActionSequence)
            {
                SerializedProperty actions = serialized.FindProperty("actions");
                AddListIntegrityIssues(action, actions, "nested action", issues);
                for (int i = 0; actions != null && i < actions.arraySize; i++)
                    if (actions.GetArrayElementAtIndex(i).objectReferenceValue == action)
                        issues.Add(Issue(IncompatibleAction, InventoryV3IssueSeverity.Error,
                            "An action sequence cannot contain itself.", action));
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateIdentity(UnityEngine.Object target, string propertyName)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            SerializedProperty id = new SerializedObject(target).FindProperty(propertyName);
            if (id == null || string.IsNullOrWhiteSpace(id.stringValue))
                issues.Add(Issue(MissingStableId, InventoryV3IssueSeverity.Error,
                    "A stable ID is required for persistence and cross-asset references.", target));
            else AddDuplicateIdentityIssue(target, propertyName, issues);
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateCatalog(UnityEngine.Object target, string listName, string idName)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            SerializedProperty list = new SerializedObject(target).FindProperty(listName);
            AddListIntegrityIssues(target, list, ObjectNames.NicifyVariableName(listName), issues);
            if (list != null)
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.arraySize; i++)
                {
                    UnityEngine.Object entry = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (entry == null) continue;
                    string id = new SerializedObject(entry).FindProperty(idName)?.stringValue;
                    if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                        issues.Add(Issue(DuplicateStableId, InventoryV3IssueSeverity.Error,
                            $"The catalog contains more than one definition with ID '{id}'.", target));
                }
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateCapacity(InventoryCapacityProfile profile)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(profile);
            int global = serialized.FindProperty("globalCapacity")?.intValue ?? 0;
            int page = serialized.FindProperty("inventoryPageSize")?.intValue ?? 0;
            if (global < 1 || page < 1)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                    "Global capacity and page size must both be at least one.", profile));
            if (page > global)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    "Page size exceeds global capacity, so some visible cells can never contain an item.", profile));
            SerializedProperty limits = serialized.FindProperty("categoryLimits");
            var categories = new HashSet<int>();
            for (int i = 0; limits != null && i < limits.arraySize; i++)
            {
                SerializedProperty entry = limits.GetArrayElementAtIndex(i);
                int category = entry.FindPropertyRelative("category").enumValueIndex;
                int limit = entry.FindPropertyRelative("slotLimit").intValue;
                if (!categories.Add(category)) issues.Add(Issue(DuplicateListReference, InventoryV3IssueSeverity.Error,
                    "Each category can have only one capacity override.", profile));
                if (limit > global) issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    "A category limit exceeds global capacity and will be constrained by the container.", profile));
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateRecipe(InventoryRecipeDefinition recipe)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(recipe, "recipeId").Issues);
            var serialized = new SerializedObject(recipe);
            if (serialized.FindProperty("output")?.objectReferenceValue == null)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "A recipe requires an output item.", recipe));
            SerializedProperty ingredients = serialized.FindProperty("ingredients");
            if (ingredients == null || ingredients.arraySize == 0)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, "The recipe has no ingredients.", recipe));
            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; ingredients != null && i < ingredients.arraySize; i++)
            {
                SerializedProperty entry = ingredients.GetArrayElementAtIndex(i);
                UnityEngine.Object item = entry.FindPropertyRelative("item").objectReferenceValue;
                if (item == null) issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error,
                    $"Ingredient {i + 1} has no item.", recipe));
                else if (!seen.Add(item)) issues.Add(Issue(DuplicateListReference, InventoryV3IssueSeverity.Warning,
                    "The same ingredient appears more than once; combine its quantities for clearer authoring.", recipe));
                if (entry.FindPropertyRelative("quantity").intValue < 1)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                        $"Ingredient {i + 1} must require at least one item.", recipe));
            }
            SerializedProperty costs = serialized.FindProperty("currencyCosts");
            for (int i = 0; costs != null && i < costs.arraySize; i++)
                if (costs.GetArrayElementAtIndex(i).FindPropertyRelative("currency").objectReferenceValue == null)
                    issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Currency cost {i + 1} has no currency.", recipe));
            SerializedProperty byproducts = serialized.FindProperty("byproducts");
            for (int i = 0; byproducts != null && i < byproducts.arraySize; i++)
                if (byproducts.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue == null)
                    issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Byproduct {i + 1} has no item.", recipe));
            if (recipe.PreserveInstance)
            {
                if (recipe.Output != null && recipe.Output.Stackable)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                        "Upgrade recipes must produce a non-stackable item so the ingredient's instance can carry over.", recipe));
                if (!recipe.Ingredients.Any(value => value?.Item != null && !value.Item.Stackable))
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                        "Upgrade recipes need a non-stackable ingredient whose instance becomes the output.", recipe));
            }
            if (recipe.FirstPickupItem != null && recipe.FirstPickupItem == recipe.Output)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    "The recipe is learned by picking up its own output, so crafting could never teach it first.", recipe));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateVendor(InventoryVendorDefinition vendor)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(vendor, "vendorId").Issues);
            var serialized = new SerializedObject(vendor);
            SerializedProperty stock = serialized.FindProperty("stock");
            for (int i = 0; stock != null && i < stock.arraySize; i++)
            {
                SerializedProperty entry = stock.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("item").objectReferenceValue == null)
                    issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Stock row {i + 1} has no item.", vendor));
                SerializedProperty prices = entry.FindPropertyRelative("prices");
                if (prices == null || prices.arraySize == 0)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, $"Stock row {i + 1} has no price.", vendor));
                for (int p = 0; prices != null && p < prices.arraySize; p++)
                {
                    SerializedProperty price = prices.GetArrayElementAtIndex(p);
                    if (price.FindPropertyRelative("currency").objectReferenceValue == null)
                        issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error,
                            $"Stock row {i + 1}, price {p + 1} has no currency.", vendor));
                    if (price.FindPropertyRelative("amount").longValue <= 0)
                        issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                            $"Stock row {i + 1}, price {p + 1} is free. Confirm this is intentional.", vendor));
                }
            }
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateLoot(InventoryLootTable table)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(table, "tableId").Issues);
            var serialized = new SerializedObject(table);
            SerializedProperty entries = serialized.FindProperty("entries");
            if (entries == null || entries.arraySize == 0)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, "The loot table has no entries.", table));
            bool weighted = serialized.FindProperty("strategy")?.enumValueIndex == (int)InventoryLootStrategy.WeightedRolls;
            float totalWeight = 0f;
            for (int i = 0; entries != null && i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                var kind = (InventoryLootRowKind)(entry.FindPropertyRelative("kind")?.enumValueIndex ?? 0);
                bool always = entry.FindPropertyRelative("alwaysDrops")?.boolValue == true && kind != InventoryLootRowKind.Nothing;
                switch (kind)
                {
                    case InventoryLootRowKind.Item:
                        if (entry.FindPropertyRelative("item").objectReferenceValue == null)
                            issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Loot row {i + 1} has no item.", table));
                        break;
                    case InventoryLootRowKind.Currency:
                        if (entry.FindPropertyRelative("currency").objectReferenceValue == null)
                            issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Loot row {i + 1} is a Currency row with no currency.", table));
                        break;
                    case InventoryLootRowKind.Table:
                        if (entry.FindPropertyRelative("table").objectReferenceValue == null)
                            issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"Loot row {i + 1} is a Table row with no table.", table));
                        break;
                    case InventoryLootRowKind.Nothing:
                        if (!weighted)
                            issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                                $"Loot row {i + 1} is a Nothing row, which only means something in a Weighted Rolls table.", table));
                        break;
                }
                if (kind == InventoryLootRowKind.Item && table.Entries.Count > i && table.Entries[i].Upgrades.IsActive &&
                    !InventoryLootUpgrades.CanUpgrade(table.Entries[i].Item))
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                        $"Loot row {i + 1} has upgrades, but {(table.Entries[i].Item != null ? table.Entries[i].Item.name : "its item")} can't be enhanced, socketed or enchanted.", table));
                float weight = entry.FindPropertyRelative("weight").floatValue;
                if (!always) totalWeight += Mathf.Max(0f, weight);
                if (weighted && !always && weight <= 0f)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                        $"Loot row {i + 1} can never be selected because its weight is zero.", table));
                int minimum = entry.FindPropertyRelative("minimumQuantity").intValue;
                int maximum = entry.FindPropertyRelative("maximumQuantity").intValue;
                if (minimum < 1 || maximum < minimum)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                        $"Loot row {i + 1} has an invalid quantity range.", table));
            }
            bool allAlways = table.Entries.Count > 0 && table.Entries.All(value => value != null && value.AlwaysDrops);
            if (weighted && entries != null && entries.arraySize > 0 && totalWeight <= 0f && !allAlways)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                    "A weighted loot table needs at least one positive weight.", table));
            if (table.ContainsLoop())
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                    "This loot table contains itself through a Table row, so that row can never finish rolling.", table));
            return new InventoryV3ValidationResult(issues);
        }

        private static void AddDuplicateIdentityIssue(UnityEngine.Object target, string idName,
            ICollection<InventoryV3ValidationIssue> issues)
        {
            string id;
            using (var serialized = new SerializedObject(target)) id = serialized.FindProperty(idName)?.stringValue;
            if (string.IsNullOrWhiteSpace(id)) return;
            IdentityCounts(target.GetType(), idName).TryGetValue(id, out int duplicates);
            if (duplicates > 1) issues.Add(Issue(DuplicateStableId, InventoryV3IssueSeverity.Error,
                $"Stable ID '{id}' is shared by {duplicates} {ObjectNames.NicifyVariableName(target.GetType().Name)} assets.", target));
        }

        // Stable-ID counts per asset type, shared by every validation within a second so a project-wide health check reads
        // each asset once instead of once per asset. Any project change clears it.
        private static readonly Dictionary<string, Dictionary<string, int>> IdentityCountCache =
            new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        private static double identityCountStamp = double.MinValue;
        private static bool identityCacheHooked;

        private static Dictionary<string, int> IdentityCounts(Type type, string idName)
        {
            if (!identityCacheHooked)
            {
                identityCacheHooked = true;
                EditorApplication.projectChanged += () => IdentityCountCache.Clear();
            }

            double now = EditorApplication.timeSinceStartup;
            if (now - identityCountStamp > 1.0)
            {
                IdentityCountCache.Clear();
                identityCountStamp = now;
            }

            string key = type.FullName + "|" + idName;
            if (IdentityCountCache.TryGetValue(key, out Dictionary<string, int> counts)) return counts;
            counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets($"t:{type.Name}"))
            {
                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type);
                if (asset == null) continue;
                using (var serialized = new SerializedObject(asset))
                {
                    string value = serialized.FindProperty(idName)?.stringValue;
                    if (string.IsNullOrWhiteSpace(value)) continue;
                    counts.TryGetValue(value, out int count);
                    counts[value] = count + 1;
                }
            }
            IdentityCountCache[key] = counts;
            return counts;
        }

        private static void AddListIntegrityIssues(UnityEngine.Object target, SerializedProperty list, string label,
            ICollection<InventoryV3ValidationIssue> issues)
        {
            if (list == null || !list.isArray) return;
            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < list.arraySize; i++)
            {
                UnityEngine.Object value = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (value == null) issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error,
                    $"{ObjectNames.NicifyVariableName(label)} row {i + 1} is missing its reference.", target));
                else if (!seen.Add(value)) issues.Add(Issue(DuplicateListReference, InventoryV3IssueSeverity.Warning,
                    $"'{value.name}' appears more than once in {ObjectNames.NicifyVariableName(label)}.", target));
            }
        }

        private static InventoryV3ValidationResult ValidateStationType(InventoryStationType station)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(station, "stationTypeId").Issues);
            if (station.Tabs == InventoryStationTabs.None)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "The station offers no tabs, so its window would be empty.", station));
            if (station.SupportsQueue && !station.Offers(InventoryStationTabs.Craft))
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, "Queues hold timed recipes, but the station has no Craft tab.", station));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateSocketable(InventorySocketableDefinition socketable)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(socketable, "socketableId").Issues);
            if (socketable.Item == null)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "A gem or rune needs the backpack item it stands for.", socketable));
            else if (!socketable.Item.Stackable)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, "Gems and runes are usually stackable items.", socketable));
            if (socketable.Stats.IsEmpty)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation, "It gives no bonus when socketed.", socketable));
            for (InventorySocketableDefinition next = socketable.UpgradesTo, guard = socketable; next != null; next = next.UpgradesTo)
            {
                if (next != guard) continue;
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "The gem upgrade chain loops back on itself.", socketable));
                break;
            }

            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateRuneWord(InventoryRuneWordDefinition word)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(word, "runeWordId").Issues);
            if (word.Sequence.Count == 0)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "A rune word needs a sequence of runes.", word));
            if (word.Sequence.Any(rune => rune == null || rune.Kind != InventorySocketableKind.Rune))
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "Every entry in the sequence must be a rune.", word));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateEnchantment(InventoryEnchantmentDefinition enchantment)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(enchantment, "enchantmentId").Issues);
            // Triggers (Thorns, Phoenix...), bonus damage and extra arrows (Multishot, Volley) are bonuses too.
            bool triggers = enchantment.Triggers.Any(trigger => trigger != null && trigger.HasEffects);
            if (enchantment.Stats.IsEmpty && !enchantment.HasOnHitEffects && !enchantment.HasSelfEffects && !enchantment.HasSpell &&
                !triggers && enchantment.BonusDamage.Count == 0 && !enchantment.IsMultishot)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, "The enchantment gives no bonus.", enchantment));
            AddSpellIssues(enchantment, issues);
            if (enchantment.RequiredStationType != null && !enchantment.RequiredStationType.Offers(InventoryStationTabs.Enchant))
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error, "Its required station type has no Enchant tab.", enchantment));
            AddStatusListIssues(enchantment, enchantment.OnHitEffects, "On-hit effect", issues);
            AddStatusListIssues(enchantment, enchantment.GrantsWhileEquipped, "Equipped effect", issues);
            AddTriggerIssues(enchantment, enchantment.Triggers, issues);
            var multishot = new SerializedObject(enchantment).FindProperty("projectilesPerShot");
            if (multishot != null && multishot.intValue > 1 && multishot.intValue % 2 == 0)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                    $"Multishot is {multishot.intValue}: it is rounded up to {multishot.intValue + 1}, because an even number can't fan out evenly.", enchantment));
            for (int i = 0; i < enchantment.StatusResistances.Count; i++)
            {
                InventoryStatusResistance resistance = enchantment.StatusResistances[i];
                if (resistance != null && resistance.effect == null && string.IsNullOrWhiteSpace(resistance.tag))
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                        $"Resistance {i + 1} names no effect or tag, so it protects against nothing.", enchantment));
            }
            return new InventoryV3ValidationResult(issues);
        }

        // A spell that can't be seen, does nothing, or fires on every swing with no limit.
        private static void AddSpellIssues(InventoryEnchantmentDefinition enchantment, List<InventoryV3ValidationIssue> issues)
        {
            if (!enchantment.HasSpell) return;
            InventoryEnchantmentSpell spell = enchantment.Spell;
            AddStatusListIssues(enchantment, spell.OnHitEffects, "Spell on-hit effect", issues);
            AddStatusListIssues(enchantment, spell.EndEffects, "Spell end effect", issues);
            AddStatusListIssues(enchantment, spell.CasterEffects, "Spell effect on you", issues);
            if (spell.look == null && spell.impact == null && spell.patchLook == null)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                    $"Its spell {spell.spellName} has no look, impact or patch look, so it works but can't be seen. Pick one on the Spell tab (shipped looks are in Prefabs/Effects/Spells).", enchantment));
            bool damages = spell.damagePercent > 0f || spell.flatDamage > 0f || spell.endBlastPercent > 0f;
            bool effects = spell.OnHitEffects.Any(value => value?.effect != null) || spell.EndEffects.Any(value => value?.effect != null) ||
                           spell.CasterEffects.Any(value => value?.effect != null);
            if (!damages && !effects && spell.pullStrength <= 0f && spell.pushStrength <= 0f)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    $"Its spell {spell.spellName} deals no damage and applies no effects, so it does nothing.", enchantment));
            bool everySwing = spell.when == InventorySpellWhen.OnSwing || spell.when == InventorySpellWhen.OnHit || spell.when == InventorySpellWhen.OnBowHit;
            if (everySwing && spell.cooldown <= 0f && spell.chance >= 0.999f && spell.everyNth <= 1)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                    $"Its spell {spell.spellName} is cast on every {(spell.when == InventorySpellWhen.OnSwing ? "swing" : "hit")} with no cooldown or chance. Spells are capped at {InventorySpellCaster.MaxPerCaster} at once, but a cooldown keeps it special.", enchantment));
        }

        private static InventoryV3ValidationResult ValidateStatusEffect(InventoryStatusEffectDefinition effect)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(effect, "effectId").Issues);
            AddDuplicateIdentityIssue(effect, "effectId", issues);
            foreach (string problem in effect.Validate())
                if (!string.IsNullOrWhiteSpace(effect.EffectId) || problem != "It has no ID.")
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, problem, effect));
            var serialized = new SerializedObject(effect);
            foreach ((string property, string label) in new[] { ("activeEffect", "Effect while active"), ("appliedEffect", "Effect when applied") })
            {
                SerializedProperty field = serialized.FindProperty(property);
                if (field != null && field.objectReferenceValue == null && field.objectReferenceEntityIdValue != default)
                    issues.Add(Issue(MissingEffectPrefab, InventoryV3IssueSeverity.Warning,
                        $"{label} points at a particle prefab that was deleted, so nothing shows. Fix re-links the shipped effects; re-import Inventory V3 if a shipped one is gone.", effect));
                if (field != null && field.objectReferenceValue is GameObject prefab)
                {
                    int particles = InventoryV3EffectPrefabs.EstimateParticles(prefab, out bool loops);
                    int budget = loops ? InventoryV3EffectPrefabs.AuraBudget : InventoryV3EffectPrefabs.BurstBudget;
                    if (particles > budget * 2)
                        issues.Add(Issue(HeavyEffectPrefab, InventoryV3IssueSeverity.Recommendation,
                            $"{label} ({prefab.name}) can have about {particles} particles at once; the shipped {(loops ? "auras" : "bursts")} stay under {budget}. On a crowd of enemies that adds up: fewer, bigger particles look as good.", effect));
                }
            }
            return new InventoryV3ValidationResult(issues);
        }

        // Triggers: one with no effects does nothing; Lifesteal on an item that only damages over time never heals.
        private static void AddTriggerIssues(UnityEngine.Object owner, IReadOnlyList<InventoryStatusTrigger> triggers, List<InventoryV3ValidationIssue> issues)
        {
            if (triggers == null) return;
            for (int i = 0; i < triggers.Count; i++)
            {
                InventoryStatusTrigger trigger = triggers[i];
                if (trigger == null || !trigger.HasEffects)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, $"Trigger {i + 1} has no effects, so it does nothing.", owner));
                else if (trigger.when == InventoryStatusTriggerWhen.AHitWouldKillMe && trigger.cooldown <= 0f)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                        $"Trigger {i + 1} saves the wearer from death with no cooldown, so they can never die while wearing it.", owner));
            }
        }

        private static InventoryV3ValidationResult ValidateStatusCatalog(InventoryStatusEffectCatalog catalog)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateCatalog(catalog, "effects", "effectId").Issues);
            AddListIntegrityIssues(catalog, new SerializedObject(catalog).FindProperty("reactions"), "reaction", issues);
            // A reaction tag no effect in the catalog has can never match.
            var tags = new HashSet<string>(catalog.Effects.Where(effect => effect != null).SelectMany(effect => effect.Tags), StringComparer.OrdinalIgnoreCase);
            foreach (InventoryStatusReaction reaction in catalog.Reactions.Where(value => value != null))
                foreach (string tag in new[] { reaction.HasEffect == null ? reaction.HasTag : null,
                             reaction.Trigger == InventoryStatusReactionTrigger.ReceivesEffect && reaction.ReceivesEffect == null ? reaction.ReceivesTag : null })
                    if (!string.IsNullOrWhiteSpace(tag) && !tags.Contains(tag))
                        issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning,
                            $"Reaction '{reaction.DisplayName}' looks for the tag '{tag}', but no effect in this catalog has it, so it never happens.", catalog));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationResult ValidateReaction(InventoryStatusReaction reaction)
        {
            var issues = new List<InventoryV3ValidationIssue>(ValidateIdentity(reaction, "reactionId").Issues);
            AddDuplicateIdentityIssue(reaction, "reactionId", issues);
            foreach (string problem in reaction.Validate())
                if (!string.IsNullOrWhiteSpace(reaction.ReactionId) || problem != "It has no ID.")
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, problem, reaction));
            AddStatusListIssues(reaction, reaction.Apply, "Applied effect", issues);
            return new InventoryV3ValidationResult(issues);
        }

        private static void AddStatusListIssues(UnityEngine.Object owner, IReadOnlyList<InventoryStatusEffectApplication> list, string label,
            List<InventoryV3ValidationIssue> issues)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                InventoryStatusEffectApplication entry = list[i];
                if (entry == null || entry.effect == null)
                    issues.Add(Issue(NullListReference, InventoryV3IssueSeverity.Error, $"{label} {i + 1} has no status effect assigned.", owner));
                else if (entry.chance <= 0f)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Warning, $"{label} {i + 1} ({entry.effect.DisplayName}) has a 0% chance, so it never applies.", owner));
                else if (label.StartsWith("On-hit", StringComparison.Ordinal) && entry.effect.AffectsPlayerOnly)
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation,
                        $"{label} {i + 1} ({entry.effect.DisplayName}) only affects the player, so on the enemies this hits it shows but does nothing.", owner));
            }
        }

        private static InventoryV3ValidationResult ValidateModificationCatalog(InventoryModificationCatalog catalog)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            var serialized = new SerializedObject(catalog);
            AddListIntegrityIssues(catalog, serialized.FindProperty("socketables"), "gem or rune", issues);
            AddListIntegrityIssues(catalog, serialized.FindProperty("runeWords"), "rune word", issues);
            AddListIntegrityIssues(catalog, serialized.FindProperty("enchantments"), "enchantment", issues);
            foreach (InventoryRuneWordDefinition word in catalog.RuneWords.Where(value => value != null))
                foreach (InventorySocketableDefinition rune in word.Sequence.Where(value => value != null && !catalog.Socketables.Contains(value)))
                    issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Error,
                        $"Rune word '{word.DisplayName}' uses '{rune.DisplayName}', which is not in this catalog.", catalog));
            if (catalog.Enhancement == null)
                issues.Add(Issue(InvalidDefinition, InventoryV3IssueSeverity.Recommendation, "No enhancement profile: enhancement adds no stats.", catalog));
            return new InventoryV3ValidationResult(issues);
        }

        private static InventoryV3ValidationIssue Issue(string id, InventoryV3IssueSeverity severity,
            string message, UnityEngine.Object context) => new InventoryV3ValidationIssue(id, severity, message, context);
    }
}
