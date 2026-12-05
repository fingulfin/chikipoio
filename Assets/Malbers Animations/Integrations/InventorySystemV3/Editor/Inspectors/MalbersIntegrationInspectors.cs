using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(MalbersInventoryPlayerBridge)), CanEditMultipleObjects]
    public sealed class MalbersInventoryPlayerBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Links a Malbers character to the Inventory V3 player";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("animal");
                Hint("Locks this animal's movement and camera while an inventory screen is open.");
            });
            Group(() => Fields("inventory", "loadout", "uiState"));
            Tools(CoreInspectorLayout.PlayerSetup);
        }

        protected override void DrawRuntime()
        {
            var bridge = (MalbersInventoryPlayerBridge)target;
            Readout("Gameplay locked", bridge.IsGameplayLocked);
            Readout("Release pending", bridge.IsReleasePending);
        }
    }

    [CustomEditor(typeof(MalbersEquipmentBridge)), CanEditMultipleObjects]
    public sealed class MalbersEquipmentBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Shows the equipped loadout on the Malbers character";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            SerializedProperty profileProperty = serializedObject.FindProperty("equipmentProfile");
            bool mixed = profileProperty.hasMultipleDifferentValues;
            var profile = mixed ? null : profileProperty.objectReferenceValue as InventoryEquipmentProfile;
            bool weaponManager = mixed || profile == null || Uses(profile, InventoryEquipmentPresentationMode.WeaponManager);
            bool anchors = mixed || Uses(profile, InventoryEquipmentPresentationMode.UnskinnedPrefab) ||
                           Uses(profile, InventoryEquipmentPresentationMode.SkinnedMesh);

            Group(() => Fields("loadout", "equipmentProfile", "superItemCatalog"));
            Group(() =>
            {
                Field("weaponManager", show: weaponManager);
                Field("characterRoot");
                Field("fallbackAnchor", show: anchors);
                if (profile != null && !weaponManager)
                    Hint("No slot in the profile uses the Weapon Manager.");
            });
            Tools(CoreInspectorLayout.PlayerSetup);
        }

        private static bool Uses(InventoryEquipmentProfile profile, InventoryEquipmentPresentationMode mode) =>
            profile != null && profile.Slots.Any(slot => slot != null && slot.PresentationMode == mode);

        protected override void DrawRuntime()
        {
            var bridge = (MalbersEquipmentBridge)target;
            Readout("Main-hand weapon", string.IsNullOrEmpty(bridge.ActiveWeaponItemId) ? null : bridge.ActiveWeaponItemId);
            Readout("Live visuals", bridge.VisualInstanceCount);
            Readout("Weapons in holsters", bridge.ManagesHolsteredWeapons);
        }
    }

    [CustomEditor(typeof(MalbersInventoryStatReceiver)), CanEditMultipleObjects]
    public sealed class MalbersInventoryStatReceiverEditor : InventoryV3Inspector
    {
        private static readonly string[] runtimeTotals = { "damageModifier", "criticalChanceModifier", "criticalMultiplierModifier" };

        protected override string Description => "Receives item stat and combat bonuses on the Malbers character";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;
        public override IEnumerable<string> Omitted => runtimeTotals;

        protected override void DrawTab(int tab)
        {
            Group(() => Field("stats"));
            bool superItems = targets.OfType<Component>().Any(value =>
                value.GetComponentInChildren<SuperItemManager>(true) != null || value.GetComponentInChildren<MalbersSuperItemBridge>(true) != null);
            CoreInspectorLayout.GroupIf(superItems, () =>
            {
                StringPopup("superItemDamageStat", CoreInspectorLookups.StatIds, show: superItems);
                Field("superItemCheckSeconds", show: superItems);
            });
            Tools(CoreInspectorLayout.PlayerSetup);
        }

        protected override void DrawRuntime()
        {
            var receiver = (MalbersInventoryStatReceiver)target;
            Readout("Damage", receiver.DamageModifier.ToString("+0.##;-0.##;0"));
            Readout("Critical chance", receiver.CriticalChanceModifier.ToString("+0.##;-0.##;0"));
            Readout("Critical multiplier", receiver.CriticalMultiplierModifier.ToString("+0.##;-0.##;0"));
        }
    }

    [CustomEditor(typeof(MalbersInteractionInputBridge)), CanEditMultipleObjects]
    public sealed class MalbersInteractionInputBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Sends the character's Interact button to the prompted target";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("inputSource");
                StringPopup("inputName", ActionNames());
                Field("interactor");
            });
            Group(() => Fields("presenter", "uiState"));
            Tools(CoreInspectorLayout.PlayerSetup);
        }

        private string[] ActionNames()
        {
            SerializedProperty source = serializedObject.FindProperty("inputSource");
            if (source.hasMultipleDifferentValues || !(source.objectReferenceValue is MonoBehaviour behaviour)) return null;
            PlayerInput player = behaviour.GetComponentInParent<PlayerInput>();
            if (player == null) player = behaviour.GetComponentInChildren<PlayerInput>();
            if (player == null || player.actions == null) return null;
            return player.actions.Select(action => action.name).Distinct().OrderBy(name => name).ToArray();
        }

        protected override void DrawRuntime()
        {
            InputAction action = ((MalbersInteractionInputBridge)target).Action;
            Readout("Listening to", action != null ? action.name : "the input source's row");
        }
    }

    [CustomEditor(typeof(MalbersWorldPickupBridge)), CanEditMultipleObjects]
    public sealed class MalbersWorldPickupBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Turns a Malbers Pickable into an Inventory V3 pickup";

        protected override void DrawTab(int tab) =>
            Hint("Picks this World Item up into the collector's inventory when the Pickable is picked. No setup is needed.");
    }

    [CustomEditor(typeof(MalbersSuperItemBridge)), CanEditMultipleObjects]
    public sealed class MalbersSuperItemBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Equips catalogued items as Malbers Super Items";
        protected override bool HasRuntime => true;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var bridge = (MalbersSuperItemBridge)value;
            var serialized = new SerializedObject(bridge);
            var issues = new List<InventoryV3ValidationIssue>();
            foreach (string name in new[] { "loadout", "equipmentProfile", "catalog" })
                if (serialized.FindProperty(name).objectReferenceValue == null)
                    issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-001", InventoryV3IssueSeverity.Error,
                        $"{ObjectNames.NicifyVariableName(name)} is not assigned, so nothing is equipped.", bridge));

            MAnimal animal = bridge.GetComponentInParent<MAnimal>();
            Transform root = animal != null ? animal.transform : bridge.transform.root;
            foreach (MalbersEquipmentBridge equipment in root.GetComponentsInChildren<MalbersEquipmentBridge>(true))
                if (new SerializedObject(equipment).FindProperty("superItemCatalog").objectReferenceValue == null)
                    issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-002", InventoryV3IssueSeverity.Warning,
                        $"The Equipment Bridge on '{equipment.name}' has no Super Item catalog, so both bridges would show the same items. Give it this catalog.", bridge));
            return CoreInspectorLookups.Result(issues);
        }

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("loadout", "equipmentProfile", "catalog"));
            Group(() =>
            {
                AutoField("superItemManager", "the Super Item Manager on this object");
                SerializedProperty catalogProperty = serializedObject.FindProperty("catalog");
                var catalog = catalogProperty.hasMultipleDifferentValues ? null : catalogProperty.objectReferenceValue as MalbersSuperItemCatalog;
                bool holstered = catalog != null && catalog.Entries.Count > 0 && catalog.Entries.All(entry => entry == null || entry.equipToHolsterFirst);
                DrivenField("fastEquip", "Every catalogued item goes to its holster first, so it is drawn from there.", holstered);
            });
        }

        protected override void DrawRuntime()
        {
            var bridge = (MalbersSuperItemBridge)target;
            Readout("Equipped Super Items", bridge.EquippedInstanceCount);
            Readout("Hands busy", bridge.HandsBusy);
            Readout("Uses holsters", bridge.UsesHolsters);
        }
    }

    [CustomEditor(typeof(MalbersSuperItemCatalog))]
    public sealed class MalbersSuperItemCatalogEditor : InventoryV3Inspector
    {
        private CoreInspectorList entries;
        private CoreInspectorList ammo;
        private static readonly string[] tabs = { "Weapons", "Ammo" };

        protected override string Description => "Maps inventory items to Malbers Super Item prefabs and Pouch ammo";
        protected override string[] Tabs => tabs;

        private void OnEnable()
        {
            entries = new CoreInspectorList("Super Items", (rect, entry, index) =>
            {
                Rect[] columns = CoreInspectorList.Columns(rect, 1f, 1f);
                CoreInspectorList.Popup(columns[0], entry.FindPropertyRelative("inventoryItemId"), InventoryV3InspectorLookups.ItemIds);
                EditorGUI.PropertyField(columns[1], entry.FindPropertyRelative("superItemPrefab"), GUIContent.none);
            });
            ammo = new CoreInspectorList("Ammo (item | Pouch reserve | projectile)", (rect, entry, index) =>
            {
                Rect[] columns = CoreInspectorList.Columns(rect, 1f, 0.7f, 1f);
                CoreInspectorList.Popup(columns[0], entry.FindPropertyRelative("inventoryItemId"), InventoryV3InspectorLookups.ItemIds);
                EditorGUI.PropertyField(columns[1], entry.FindPropertyRelative("projectileId"), GUIContent.none);
                EditorGUI.PropertyField(columns[2], entry.FindPropertyRelative("projectilePrefab"), GUIContent.none);
            });
        }

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var catalog = (MalbersSuperItemCatalog)value;
            var issues = new List<InventoryV3ValidationIssue>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var prefabs = new HashSet<SuperItem>();
            for (int i = 0; i < catalog.Entries.Count; i++)
            {
                MalbersSuperItemCatalog.Entry entry = catalog.Entries[i];
                if (entry == null) continue;
                if (string.IsNullOrWhiteSpace(entry.inventoryItemId))
                    issues.Add(Issue(InventoryV3IssueSeverity.Error, $"Entry {i + 1} has no item."));
                else if (!ids.Add(entry.inventoryItemId))
                    issues.Add(Issue(InventoryV3IssueSeverity.Error, $"Item '{entry.inventoryItemId}' is listed more than once."));
                else if (!InventoryV3InspectorLookups.ItemIds.Contains(entry.inventoryItemId))
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning, $"Entry {i + 1}: no item has the ID '{entry.inventoryItemId}'."));
                if (entry.superItemPrefab == null)
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning, $"Entry {i + 1} has no Super Item prefab, so it is never equipped."));
                else if (!prefabs.Add(entry.superItemPrefab))
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning, $"Prefab '{entry.superItemPrefab.name}' is listed more than once."));
            }
            var ammoIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.Ammo.Count; i++)
            {
                MalbersSuperItemCatalog.AmmoEntry entry = catalog.Ammo[i];
                if (entry == null) continue;
                if (string.IsNullOrWhiteSpace(entry.inventoryItemId))
                    issues.Add(Issue(InventoryV3IssueSeverity.Error, $"Ammo {i + 1} has no item."));
                else if (!ammoIds.Add(entry.inventoryItemId))
                    issues.Add(Issue(InventoryV3IssueSeverity.Error, $"Ammo item '{entry.inventoryItemId}' is listed more than once."));
                if (entry.projectileId == null)
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning, $"Ammo {i + 1} has no Pouch reserve (Projectile ID), so no weapon fires it."));
                if (entry.projectilePrefab != null && entry.projectilePrefab.GetComponent<MalbersArrowBridge>() == null)
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning,
                        $"Ammo {i + 1}: '{entry.projectilePrefab.name}' has no Malbers Arrow Bridge, so its shots skip the bow's enchantment and can't be picked up again."));
            }
            return CoreInspectorLookups.Result(issues);

            InventoryV3ValidationIssue Issue(InventoryV3IssueSeverity severity, string message) =>
                new InventoryV3ValidationIssue("INV3-MALBERS-003", severity, message, catalog);
        }

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                ammo.Draw(Find("ammo"));
                SerializedProperty chosen = ammo.Selected;
                if (chosen == null)
                {
                    Hint("Each ammo item feeds a Pouch reserve: the Projectile ID the bow's Fire actions use (Arrow). Several items can feed one reserve; the one the player chose flies.");
                    return;
                }
                string ammoPath = chosen.propertyPath;
                Group(() =>
                {
                    ItemIdPopup(ammoPath + ".inventoryItemId", "Item");
                    Fields(ammoPath + ".projectileId", ammoPath + ".projectilePrefab");
                });
                return;
            }
            entries.Draw(Find("entries"));
            SerializedProperty selected = entries.Selected;
            if (selected == null)
            {
                Hint("Select an entry to edit it.");
                return;
            }
            string path = selected.propertyPath;
            Group(() =>
            {
                ItemIdPopup(path + ".inventoryItemId", "Item");
                Field(path + ".superItemPrefab");
            });
            Group(() => Fields(path + ".equipToHolsterFirst", path + ".twoHanded", path + ".equipPoint", path + ".holster"));
            if (Foldout(path + ".superItemId", "Advanced")) Group(() => Field(path + ".superItemId"));
        }
    }

    [CustomEditor(typeof(MalbersSuperItemPickupBridge)), CanEditMultipleObjects]
    public sealed class MalbersSuperItemPickupBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Puts a Super Item pickup into the inventory";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                ItemIdPopup("inventoryItemIdOverride", "Item ID Override");
                Fields("catalog", "superItemPrefab", "quantity");
                if (!Single) return;
                string id = ((MalbersSuperItemPickupBridge)target).ResolvedItemId;
                if (string.IsNullOrWhiteSpace(id)) Warning("Adds nothing: pick an item ID, or a catalog and a prefab it lists.");
                else Info("Adds: " + id);
            });
            Group(() =>
            {
                AutoField("targetInventory", "the collector's inventory, else the first in the scene");
                Field("destroyOnCollect");
                if (Single && ((Component)target).GetComponent<Pickable>() == null)
                    Hint("No Pickable on this object: call Collect() from your own interaction.");
            });
        }
    }

    [CustomEditor(typeof(MalbersEncumbranceBridge)), CanEditMultipleObjects]
    public sealed class MalbersEncumbranceBridgeEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Slows the Malbers character while the bag is too heavy";
        protected override string[] Tabs => tabs;
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Fields("onOverweight", "onRecovered"));
                return;
            }
            Group(() =>
            {
                AutoField("inventory", "the first inventory in the scene");
                AutoField("animal", "the animal this object belongs to");
                Field("notifications");
            });
            Group(() =>
            {
                StringPopup("speedSet", SpeedSets());
                Fields("overweightTopIndex", "blockSprint");
            });
        }

        private string[] SpeedSets()
        {
            SerializedProperty property = serializedObject.FindProperty("animal");
            if (property.hasMultipleDifferentValues) return null;
            var animal = property.objectReferenceValue as MAnimal;
            if (animal == null) animal = ((Component)target).GetComponentInParent<MAnimal>();
            return animal != null && animal.speedSets != null
                ? animal.speedSets.Where(set => set != null && !string.IsNullOrEmpty(set.name)).Select(set => set.name).ToArray()
                : null;
        }

        protected override void DrawRuntime() => Readout("Over the carry limit", ((MalbersEncumbranceBridge)target).IsEncumbered);
    }

    [CustomEditor(typeof(MalbersPouchBridge)), CanEditMultipleObjects]
    public sealed class MalbersPouchBridgeEditor : InventoryV3Inspector
    {
        private CoreInspectorList bindings;

        protected override string Description => "Keeps Malbers Pouch ammo in step with the inventory";

        private void OnEnable() => bindings = new CoreInspectorList("Ammo (item | projectile)", (rect, binding, index) =>
        {
            Rect[] columns = CoreInspectorList.Columns(rect, 1f, 1f);
            CoreInspectorList.Popup(columns[0], binding.FindPropertyRelative("inventoryItemId"), InventoryV3InspectorLookups.ItemIds);
            EditorGUI.PropertyField(columns[1], binding.FindPropertyRelative("projectileId"), GUIContent.none);
        });

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var issues = new List<InventoryV3ValidationIssue>();
            SerializedProperty rows = new SerializedObject(value).FindProperty("bindings");
            var items = new HashSet<string>(StringComparer.Ordinal);
            var projectiles = new HashSet<Object>();
            for (int i = 0; rows != null && i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                string item = row.FindPropertyRelative("inventoryItemId").stringValue;
                Object projectile = row.FindPropertyRelative("projectileId").objectReferenceValue;
                if (string.IsNullOrWhiteSpace(item) || projectile == null)
                    issues.Add(Issue(InventoryV3IssueSeverity.Warning, $"Binding {i + 1} is incomplete, so it is skipped."));
                else if (!items.Add(item) || !projectiles.Add(projectile))
                    issues.Add(Issue(InventoryV3IssueSeverity.Error, $"Binding {i + 1} repeats an item or projectile. Each may be bound once."));
            }
            return CoreInspectorLookups.Result(issues);

            InventoryV3ValidationIssue Issue(InventoryV3IssueSeverity severity, string message) =>
                new InventoryV3ValidationIssue("INV3-MALBERS-004", severity, message, value);
        }

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("inventory");
                AutoField("pouch", "the Pouch Manager on this object");
                AutoField("superItems", "the Super Item bridge on this object");
                AutoField("catalog", "the Super Item bridge's catalog");
                AutoField("loadout", "the inventory's loadout");
            });
            SerializedProperty rows = Find("bindings");
            if (Foldout("bindings", "Older setups: per-character bindings"))
            {
                bindings.Draw(rows);
                if (rows != null && !rows.hasMultipleDifferentValues && rows.arraySize == 0)
                    Hint("Leave empty: ammo comes from the Super Item catalog's Ammo list.");
            }
        }
    }

    [CustomEditor(typeof(MalbersArrowBridge)), CanEditMultipleObjects]
    public sealed class MalbersArrowBridgeEditor : InventoryV3AutoInspector { }

    [CustomEditor(typeof(MalbersEnchantmentEffects)), CanEditMultipleObjects]
    public sealed class MalbersEnchantmentEffectsEditor : InventoryV3Inspector
    {
        protected override string Description => "Shows enchantments on equipped Malbers weapons";
        protected override bool HasRuntime => true;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var effects = (MalbersEnchantmentEffects)value;
            var serialized = new SerializedObject(effects);
            var issues = new List<InventoryV3ValidationIssue>();
            if (serialized.FindProperty("catalog").objectReferenceValue == null)
                issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-005", InventoryV3IssueSeverity.Warning,
                    "No modification catalog: enchantments are ignored and only the items' own on-hit effects run.", effects));
            bool bridge = serialized.FindProperty("equipment").objectReferenceValue != null ||
                          serialized.FindProperty("superItems").objectReferenceValue != null ||
                          effects.GetComponent<MalbersEquipmentBridge>() != null || effects.GetComponent<MalbersSuperItemBridge>() != null;
            if (!bridge)
                issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-005", InventoryV3IssueSeverity.Error,
                    "No Equipment Bridge or Super Item Bridge, so there is nothing to attach effects to.", effects));
            return CoreInspectorLookups.Result(issues);
        }

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("inventory", "loadout", "catalog"));
            Group(() =>
            {
                AutoField("equipment", "the Equipment Bridge on this object");
                AutoField("superItems", "the Super Item Bridge on this object");
                Field("refreshSeconds");
            });
        }

        protected override void DrawRuntime() => Readout("Effects attached", ((MalbersEnchantmentEffects)target).AttachedCount);
    }

    [CustomEditor(typeof(MalbersCraftingProgression)), CanEditMultipleObjects]
    public sealed class MalbersCraftingProgressionEditor : InventoryV3Inspector
    {
        private CoreInspectorList disciplines;

        protected override string Description => "Crafting disciplines stored as Malbers stats";

        private void OnEnable() => disciplines = new CoreInspectorList("Disciplines (discipline | stat)", (rect, discipline, index) =>
        {
            Rect[] columns = CoreInspectorList.Columns(rect, 1f, 1f);
            EditorGUI.PropertyField(columns[0], discipline.FindPropertyRelative("disciplineId"), GUIContent.none);
            CoreInspectorList.Popup(columns[1], discipline.FindPropertyRelative("statName"), StatNames());
        });

        private Stats ResolvedStats(Object value)
        {
            var stats = new SerializedObject(value).FindProperty("stats").objectReferenceValue as Stats;
            return stats != null ? stats : ((Component)value).GetComponentInParent<Stats>();
        }

        private IReadOnlyList<string> StatNames() => CoreInspectorLookups.StatNames(Single ? ResolvedStats(target) : null);

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var progression = (MalbersCraftingProgression)value;
            Stats stats = ResolvedStats(value);
            var names = stats != null ? new HashSet<string>(CoreInspectorLookups.StatNames(stats)) : null;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var issues = new List<InventoryV3ValidationIssue>();
            foreach (MalbersCraftingProgression.Discipline discipline in progression.Disciplines)
            {
                if (discipline == null) continue;
                if (!string.IsNullOrWhiteSpace(discipline.disciplineId) && !ids.Add(discipline.disciplineId))
                    issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-006", InventoryV3IssueSeverity.Warning,
                        $"Discipline '{discipline.disciplineId}' is listed more than once; only the first counts.", value));
                if (names != null && !names.Contains(discipline.statName))
                    issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-006", InventoryV3IssueSeverity.Warning,
                        $"'{discipline.statName}' isn't a stat on {stats.name}, so '{discipline.disciplineId}' earns nothing.", value));
            }
            if (stats == null)
                issues.Add(new InventoryV3ValidationIssue("INV3-MALBERS-006", InventoryV3IssueSeverity.Warning,
                    "No Malbers Stats here or above, so no discipline can store its XP.", value));
            return CoreInspectorLookups.Result(issues);
        }

        protected override void DrawTab(int tab)
        {
            Group(() => AutoField("stats", "the Stats on this object or above it"));
            disciplines.Draw(Find("disciplines"));
            SerializedProperty selected = disciplines.Selected;
            if (selected == null) return;
            string path = selected.propertyPath;
            Group(() =>
            {
                Field(path + ".disciplineId");
                StringPopup(path + ".statName", StatNames());
                Fields(path + ".xpPerLevel", path + ".maxLevel", path + ".qualityPerLevel");
            });
        }
    }

    [CustomEditor(typeof(MalbersDamageTypeMap))]
    public sealed class MalbersDamageTypeMapEditor : InventoryV3Inspector
    {
        private CoreInspectorList entries;

        protected override string Description => "Maps status damage types to Malbers elements";

        private void OnEnable() => entries = new CoreInspectorList("Damage types (type | element)", (rect, entry, index) =>
        {
            Rect[] columns = CoreInspectorList.Columns(rect, 1f, 1f);
            CoreInspectorList.Popup(columns[0], entry.FindPropertyRelative("damageType"), CoreInspectorLookups.DamageTypes);
            EditorGUI.PropertyField(columns[1], entry.FindPropertyRelative("element"), GUIContent.none);
        });

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var map = (MalbersDamageTypeMap)value;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var issues = new List<InventoryV3ValidationIssue>();
            for (int i = 0; i < map.Entries.Count; i++)
            {
                MalbersDamageTypeMap.Entry entry = map.Entries[i];
                if (entry == null) continue;
                if (string.IsNullOrWhiteSpace(entry.damageType))
                    issues.Add(Issue($"Entry {i + 1} has no damage type."));
                else if (!seen.Add(entry.damageType))
                    issues.Add(Issue($"'{entry.damageType}' is listed more than once; only the first counts."));
                if (entry.element == null) issues.Add(Issue($"Entry {i + 1} has no element, so it is ignored."));
            }
            return CoreInspectorLookups.Result(issues);

            InventoryV3ValidationIssue Issue(string message) =>
                new InventoryV3ValidationIssue("INV3-MALBERS-007", InventoryV3IssueSeverity.Warning, message, map);
        }

        protected override void DrawTab(int tab)
        {
            string path = AssetDatabase.GetAssetPath(target);
            bool found = target.name == MalbersDamageTypeMap.ResourceName && path.Replace('\\', '/').Contains("/Resources/");
            if (found) Hint("Found automatically: it is in a Resources folder and named '" + MalbersDamageTypeMap.ResourceName + "'.");
            else if (!string.IsNullOrEmpty(path))
                Info("Only a map named '" + MalbersDamageTypeMap.ResourceName + "' in a Resources folder is used.");
            entries.Draw(Find("entries"));
        }
    }

    [CustomEditor(typeof(MalbersSpellBridge)), CanEditMultipleObjects]
    public sealed class MalbersSpellBridgeEditor : InventoryV3Inspector
    {
        protected override string Description => "Tells enchantment spells when the character swings";
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() => Field("effects", "Enchantment effects"));
            Hint("Added automatically to the character's Animator object, before the first attack. No setup is needed.");
        }

        protected override void DrawRuntime() => Readout("Swings", ((MalbersSpellBridge)target).SwingCount);
    }

    [CustomEditor(typeof(MalbersStatusTarget)), CanEditMultipleObjects]
    public sealed class MalbersStatusTargetEditor : InventoryV3Inspector
    {
        protected override string Description => "Applies status effects to a Malbers character";
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab) =>
            Hint("Added automatically to Malbers characters that receive status effects. No setup is needed.");

        protected override void DrawRuntime()
        {
            var status = (MalbersStatusTarget)target;
            Readout("Move multiplier", status.AppliedMoveMultiplier.ToString("0.##"));
            Readout("Movement locked", status.HoldsMovementLock);
            Readout("Input locked", status.HoldsInputLock);
            Readout("Steering input", status.SteeringInput);
        }
    }
}
