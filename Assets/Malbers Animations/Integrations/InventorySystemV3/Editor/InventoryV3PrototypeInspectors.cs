using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryItemDefinition)), CanEditMultipleObjects]
    public sealed class InventoryItemDefinitionEditor : InventoryContentAssetInspector
    {
        private const float PreviewSize = 64f;
        private static readonly string[] tabs = { "General", "Equipment", "Trade", "Workbench", "Actions" };

        protected override string Description => "Item Definition: identity, rules, trade and equipment";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1: DrawEquipment(); break;
                case 2:
                    Group(() => Fields("buyPriceGold", "sellable", "junk", "sellPriceGold", "sellCurrency"));
                    break;
                case 3: DrawWorkbench(); break;
                case 4: DrawActions(); break;
                default: DrawGeneral(); break;
            }
        }

        private void DrawGeneral()
        {
            Group(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        StableId("itemId");
                        Fields("displayName", "subtitle", "icon", "category", "rarity");
                    }
                    if (Single) DrawPreview((InventoryItemDefinition)target);
                }
                Field("description");
                Field("tooltipNote");
            });
            Group(() =>
            {
                bool forced = Flag("maxDurability") || Equippable;
                DrivenField("stackable", "Equipment and items with durability can't stack.", forced);
                Fields("stackLimit", "weight", "maxDurability", "droppable", "discardable");
            });
            Group(() =>
            {
                Fields("usable", "consumeOnUse", "useDescription");
                Field("canUseOnHotbar", show: Flag("usable") || Equippable);
                SerializedProperty category = serializedObject.FindProperty("category");
                Field("recipeToLearn", show: Flag("usable") || category.hasMultipleDifferentValues ||
                                             category.intValue == (int)InventoryItemCategory.Recipe);
            });
            AssetTools();
        }

        private void DrawEquipment()
        {
            bool equippable = Equippable;
            Group(() =>
            {
                Fields("equipmentSlotDefinition", "equipmentSlot");
                Field("twoHanded", show: equippable);
                Field("equipmentPrefab", show: equippable);
                Field("worldPrefab");
            });
            // Armour that covers two slots (a pair of boots or gloves): presets, the list, and what it covers.
            Group("Pair", () => DrawPair(equippable));
            Group(() =>
            {
                Field("onHitEffects", show: equippable);
                Field("grantsWhileEquipped", show: equippable);
                Field("statusResistances", show: equippable);
                Field("triggers", show: equippable);
                Field("bonusDamage", show: equippable);
                Field("chainTargets", show: equippable);
                Field("chainRadius", show: equippable);
                if (!equippable) Hint("Status effects work while the item is equipped. Choose an equipment slot to set them.");
            });
            // Bows and their arrows: a weapon says what it fires, an ammo item says what it is.
            SerializedProperty category = serializedObject.FindProperty("category");
            bool mixed = category.hasMultipleDifferentValues;
            bool ammoItem = mixed || category.intValue == (int)InventoryItemCategory.Ammo || Set("ammoType");
            bool weapon = mixed || category.intValue == (int)InventoryItemCategory.Weapon || Set("firesAmmo");
            Group(() =>
            {
                Field("firesAmmo", show: weapon);
                Field("durabilityPerShot", show: weapon);
                Field("ammoType", show: ammoItem);
                Field("recoverChance", show: ammoItem);
                Field("brokenResult", show: ammoItem);
                if (!ammoItem && !weapon) Hint("Ammo settings are for Weapon and Ammo items.");
                else if (ammoItem && !Set("ammoType")) Hint("Choose its ammo type so bows and guns that fire it can use it.");
            });
        }

        // True when an object field is set (or differs across the selection).
        private bool Set(string name)
        {
            SerializedProperty property = serializedObject.FindProperty(name);
            return property != null && (property.hasMultipleDifferentValues || property.objectReferenceValue != null);
        }

        private void DrawWorkbench()
        {
            Group(() =>
            {
                Fields("socketCount", "runeSlotCount", "canEnhance", "maxEnhancementLevel", "canEnchant", "startingEnchantment");
                SerializedProperty stackable = serializedObject.FindProperty("stackable");
                if (!stackable.hasMultipleDifferentValues && stackable.boolValue)
                    Hint("Sockets, rune slots, enhancement and enchanting need a non-stackable item.");
            });
            Group(() => Fields("salvageable", "salvageYields"));
            Group(() => Field("baseStats"));
        }

        private void DrawActions()
        {
            bool available = Single && EditorUtility.IsPersistent(target);
            Group(() =>
            {
                foreach (InventoryItemActionPhase phase in Enum.GetValues(typeof(InventoryItemActionPhase)))
                {
                    Field(InventoryItemDefinition.ActionFieldName(phase));
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(!available))
                            if (GUILayout.Button($"New {phase} Action", EditorStyles.miniButton, GUILayout.Width(150)))
                                ShowCreateActionMenu(phase);
                    }
                }
            });
        }

        private static void DrawPreview(InventoryItemDefinition item)
        {
            Rect rect = GUILayoutUtility.GetRect(PreviewSize, PreviewSize, GUILayout.Width(PreviewSize), GUILayout.Height(PreviewSize));
            GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
            Object source = item.Icon != null ? item.Icon : item.EquipmentPrefab != null ? item.EquipmentPrefab : (Object)item.WorldPrefab;
            if (source == null) return;
            Texture preview = AssetPreview.GetAssetPreview(source);
            if (preview == null && AssetPreview.IsLoadingAssetPreview(source.GetEntityId())) HandleUtility.Repaint();
            if (preview == null) preview = AssetPreview.GetMiniThumbnail(source);
            if (preview != null) GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
        }

        private void ShowCreateActionMenu(InventoryItemActionPhase phase)
        {
            var menu = new GenericMenu();
            foreach (Type actionType in InventoryV3ContentAuthoring.GetActionTypes())
            {
                Type captured = actionType;
                menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(actionType.Name)), false,
                    () => InventoryV3ContentAuthoring.CreateActionForItem((InventoryItemDefinition)target, phase, captured));
            }
            menu.ShowAsContext();
        }

        /// <summary>True when the flag is on (or a number is above zero) for any selected item.</summary>
        private bool Flag(string name)
        {
            SerializedProperty property = serializedObject.FindProperty(name);
            if (property == null) return false;
            if (property.hasMultipleDifferentValues) return true;
            return property.propertyType == SerializedPropertyType.Boolean ? property.boolValue : property.intValue > 0;
        }

        private void DrawPair(bool equippable)
        {
            if (serializedObject.isEditingMultipleObjects || !equippable)
            {
                Fields("alsoCovers", "sideVisuals");
                if (!equippable) Hint("Choose an equipment slot first. A pair is worn in its slot and also covers these.");
                return;
            }
            var item = (InventoryItemDefinition)target;
            InventoryV3ArmourPairs.Preset current = InventoryV3ArmourPairs.Match(item);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (InventoryV3ArmourPairs.Preset preset in InventoryV3ArmourPairs.Presets)
                {
                    bool on = preset.Id == current.Id;
                    if (GUILayout.Toggle(on, preset.Label, EditorStyles.miniButton) == on || on) continue;
                    serializedObject.ApplyModifiedProperties();
                    Undo.RecordObject(item, "Choose what it covers");
                    if (!InventoryV3ArmourPairs.Apply(item, preset, out string problem)) Debug.LogWarning("[Inventory V3] " + problem, item);
                    EditorUtility.SetDirty(item);
                    serializedObject.Update();
                }
            }
            Field("alsoCovers");
            Field("sideVisuals");
            if (item.IsMultiSlot)
                Hint("Covers: " + string.Join(", ", item.CoveredSlotIds.Select(id => InventoryEquipmentCoverage.SlotName(id, null))) +
                     ". One item: one bag slot, one durability, and its stats count once.");
            else
                Hint("Worn in one slot. Choose a pair to cover both feet, hands, shoulders, lower arms or lower legs with one item.");
        }

        private bool Equippable
        {
            get
            {
                SerializedProperty definition = serializedObject.FindProperty("equipmentSlotDefinition");
                SerializedProperty legacy = serializedObject.FindProperty("equipmentSlot");
                return definition.hasMultipleDifferentValues || legacy.hasMultipleDifferentValues ||
                       definition.objectReferenceValue != null || legacy.intValue != (int)InventoryEquipmentSlot.None;
            }
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            IReadOnlyList<InventorySalvageYield> yields = ((InventoryItemDefinition)value).SalvageYields;
            for (int i = 0; i < yields.Count; i++)
                if (yields[i] != null && yields[i].maximum < yields[i].minimum)
                    yield return Problem($"Salvage yield {i + 1}: the maximum is below the minimum.", value);
        }
    }

    [CustomEditor(typeof(InventoryV3Controller)), CanEditMultipleObjects]
    public sealed class InventoryV3ControllerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "References", "Events" };

        protected override string Description => "The player's inventory: its items, capacity, grid and saves";
        protected override string[] Tabs => tabs;

        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3CoreValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(() => Fields("slotViews", "previousPageButton", "nextPageButton", "pageLabelText"));
                    Group(() =>
                    {
                        Field("legacyDetails");
                        Fields("previewIcon", "detailsLabelText", "itemNameText", "subtitleText", "itemTypeText", "descriptionText",
                            "itemPreviewOutline", "statsText", "capacityText", "carryWeightText");
                        Fields("useButton", "dropButton", "sortButton");
                    });
                    break;
                case 2:
                    Group(() => Fields("onItemUsed", "onItemDropped", "onItemDeleted", "onItemBroken"));
                    break;
                default:
                    Group(() =>
                    {
                        Fields("containerId", "capacityProfile", "capacity", "itemCatalog");
                        ThemeField("theme");
                    });
                    Group(() => Field("initialItems"));
                    Group(DrawPersistence);
                    Tools(("Add / Repair Selected Player", true, InventoryV3HelperWindow.OpenProjectSetup),
                        ("Open Helper", true, InventoryV3HelperWindow.Open),
                        ("Open demo validation", true, InventoryV3SetupWindow.OpenWindow));
                    break;
            }
        }

        private void DrawPersistence()
        {
            bool coordinated = targets.OfType<Component>().Any(component => component.GetComponent<InventoryPersistenceCoordinator>() != null);
            SerializedProperty load = serializedObject.FindProperty("loadExistingSaveOnStart");
            SerializedProperty save = serializedObject.FindProperty("autoSave");
            bool usesFile = load.hasMultipleDifferentValues || save.hasMultipleDifferentValues || load.boolValue || save.boolValue;
            using (new EditorGUI.DisabledScope(coordinated))
            {
                Fields("loadExistingSaveOnStart", "autoSave");
                Field("saveFileName", show: usesFile);
            }
            if (coordinated) Hint("Saved by the Persistence Coordinator on this object.");
        }
    }

    [CustomEditor(typeof(InventorySceneIdentity)), CanEditMultipleObjects]
    public sealed class InventorySceneIdentityEditor : InventoryV3Inspector
    {
        protected override string Description => "Gives this scene a permanent ID for its saved chests, shops and pickups";

        protected override void DrawTab(int tab) => Group(() => StableId("sceneId", "Scene ID"));
    }

    [CustomEditor(typeof(InventorySceneTransition)), CanEditMultipleObjects]
    public sealed class InventorySceneTransitionEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Changes scene the inventory-safe way";
        protected override string[] Tabs => tabs;

        private static List<string> BuildScenes => EditorBuildSettings.scenes
            .Where(scene => scene.enabled && !string.IsNullOrEmpty(scene.path))
            .Select(scene => Path.GetFileNameWithoutExtension(scene.path)).ToList();

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var transition = (InventorySceneTransition)value;
            var serialized = new SerializedObject(value);
            var issues = new List<InventoryV3ValidationIssue>();
            string scene = transition.SceneName;
            if (!string.IsNullOrWhiteSpace(scene) && !BuildScenes.Contains(scene))
                issues.Add(new InventoryV3ValidationIssue("INV3-SCENE-001", InventoryV3IssueSeverity.Warning,
                    $"'{scene}' is not an enabled scene in the Build Settings, so it can't be loaded.", value));
            if (serialized.FindProperty("loadOnTriggerEnter").boolValue && !transition.GetComponents<Collider>().Any(collider => collider.isTrigger))
                issues.Add(new InventoryV3ValidationIssue("INV3-SCENE-002", InventoryV3IssueSeverity.Warning,
                    "Load On Trigger Enter needs a trigger collider on this object.", value));
            return new InventoryV3ValidationResult(issues);
        }

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() => Field("onLoading"));
                return;
            }
            Group(() =>
            {
                StringPopup("sceneName", BuildScenes);
                Fields("mode", "loadInBackground");
            });
            Group(() => Fields("loadOnTriggerEnter", "player", "playerTag"));
            Tools(("Build Settings", true, BuildPlayerWindow.ShowBuildPlayerWindow));
        }
    }

    [CustomEditor(typeof(InventoryV2SaveImporter)), CanEditMultipleObjects]
    public sealed class InventoryV2SaveImporterEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "V2 file", "Events" };

        protected override string Description => "Imports a player's Inventory V2 save the first time they play";
        protected override string[] Tabs => tabs;
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(() => Field("v2SavePath"));
                    bool open = Foldout("encryptionKey", "Custom V2 key");
                    if (open)
                        Group(() =>
                        {
                            Fields("encryptionKey", "encryptionIV");
                            Hint("Only needed if your project changed the AES key in V2's JSONDataService.cs.");
                        });
                    else
                    {
                        Field("encryptionKey", show: false);
                        Field("encryptionIV", show: false);
                    }
                    break;
                case 2:
                    Group(() => Fields("onImported", "onFailed"));
                    break;
                default:
                    Group(() =>
                    {
                        AutoField("coordinator", "the Persistence Coordinator on this object or a parent, else the first in the scene");
                        AutoField("itemCatalog", "the inventory's item catalog");
                        AutoField("recipeCatalog", "the recipe book's catalog");
                        AutoField("playerAccount", "the currency account the inventory uses");
                    });
                    Group(() =>
                    {
                        Field("chests");
                        Hint("A V2 chest that isn't listed goes into the V3 chest whose ID is \"v2-chest-\" plus its name.");
                    });
                    break;
            }
        }

        protected override void DrawRuntime()
        {
            var importer = (InventoryV2SaveImporter)target;
            Readout("V2 save", importer.V2SaveFullPath);
            Readout("V2 save exists", File.Exists(importer.V2SaveFullPath) ? "Yes" : "No");
            Readout("Last import", importer.LastReport != null ? importer.LastReport.ToString() : "Not run yet");
        }
    }
}
