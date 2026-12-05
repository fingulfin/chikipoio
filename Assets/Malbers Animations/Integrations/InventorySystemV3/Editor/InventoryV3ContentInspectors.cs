using System;
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Base for content-asset inspectors: content validation plus the asset tools row.</summary>
    public abstract class InventoryContentAssetInspector : InventoryV3Inspector
    {
        protected override InventoryV3ValidationResult Validate(Object value) =>
            With(InventoryV3ContentValidationService.Validate(value), ExtraIssues(value));

        /// <summary>Checks the content validation service doesn't make, for this asset type.</summary>
        protected virtual IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value) => Enumerable.Empty<InventoryV3ValidationIssue>();

        protected static InventoryV3ValidationResult With(InventoryV3ValidationResult result, IEnumerable<InventoryV3ValidationIssue> extra) =>
            new InventoryV3ValidationResult((result?.Issues ?? Enumerable.Empty<InventoryV3ValidationIssue>()).Concat(extra));

        protected static InventoryV3ValidationIssue Problem(string message, Object context,
            InventoryV3IssueSeverity severity = InventoryV3IssueSeverity.Warning) =>
            new InventoryV3ValidationIssue(InventoryV3ContentValidationService.InvalidDefinition, severity, message, context);

        /// <summary>Create Variant, Find References, Add to Catalog (when the asset has one) and Open Helper.</summary>
        protected void AssetTools(params (string label, bool enabled, Action action)[] extra)
        {
            bool available = Single && EditorUtility.IsPersistent(target);
            var buttons = new List<(string, bool, Action)>(extra)
            {
                ("Create Variant", available, () => { InventoryV3ContentAuthoring.CreateVariant(target); GUIUtility.ExitGUI(); }),
                ("Find References", available, () => { InventoryV3ContentAuthoring.SelectReferences(target); GUIUtility.ExitGUI(); })
            };
            if (InventoryV3ContentAuthoring.CatalogTypeFor(target) != null)
                buttons.Add(("Add to Catalog", available, () => InventoryV3ContentAuthoring.ShowAddToCatalogMenu(target)));
            buttons.Add(("Open Helper", true, InventoryV3HelperWindow.Open));
            Tools(buttons.ToArray());
        }

        /// <summary>Marks fields as reachable without drawing them (for a closed foldout).</summary>
        protected void Reach(params string[] names)
        {
            foreach (string name in names) Field(name, show: false);
        }
    }

    [CustomEditor(typeof(InventoryItemAction), true), CanEditMultipleObjects]
    public sealed class InventoryItemActionEditor : InventoryContentAssetInspector
    {
        protected override string Description =>
            "Item action: " + ObjectNames.NicifyVariableName(target.GetType().Name.Replace("Inventory", string.Empty).Replace("Malbers", string.Empty));

        protected override string Note => Single ? ((InventoryItemAction)target).Description : null;

        protected override void DrawTab(int tab)
        {
            if (Single && target is InventoryTeleportAction teleport) Group(() => TeleportPicker(teleport));
            Group(() => RemainingFields());
            AssetTools();
        }

        // Teleport: pick a Teleport Point from the open scenes instead of typing its ID.
        private void TeleportPicker(InventoryTeleportAction teleport)
        {
            System.Collections.Generic.List<InventoryTeleportPoint> points = InventoryV3TeleportPoints.InOpenScenes();
            if (points.Count == 0)
            {
                EditorGUILayout.HelpBox("No Teleport Points in the open scenes. Add one (the player arrives facing its blue arrow).", MessageType.Info);
            }
            else
            {
                string[] labels = points.Select(point => $"{point.DisplayName} · {point.gameObject.scene.name}").ToArray();
                int current = points.FindIndex(point => point.PointId == teleport.PointId);
                int picked = EditorGUILayout.Popup("Destination", current, labels);
                if (picked != current && picked >= 0)
                {
                    serializedObject.FindProperty("pointId").stringValue = points[picked].PointId;
                    serializedObject.FindProperty("pointName").stringValue = points[picked].DisplayName;
                    serializedObject.ApplyModifiedProperties();
                }
            }
            if (GUILayout.Button("Add a Teleport Point where the Scene view looks"))
            {
                InventoryTeleportPoint point = InventoryV3TeleportPoints.AddAtSceneView(string.IsNullOrWhiteSpace(teleport.PointName) ? "Home" : teleport.PointName);
                if (point != null)
                {
                    serializedObject.FindProperty("pointId").stringValue = point.PointId;
                    serializedObject.FindProperty("pointName").stringValue = point.DisplayName;
                    serializedObject.ApplyModifiedProperties();
                }
            }
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            var serialized = new SerializedObject(value);
            if (value is InventoryRemoveStatusEffectAction &&
                (serialized.FindProperty("effects")?.arraySize ?? 0) == 0 && (serialized.FindProperty("tags")?.arraySize ?? 0) == 0)
                yield return Problem("It names no effect and no tag, so it removes nothing.", value);
            if (value is MalbersReactionItemAction && (serialized.FindProperty("reaction.reactions")?.arraySize ?? 0) == 0)
                yield return Problem("It has no reactions, so it does nothing.", value);
            if (value is InventoryActionSequence && Contains((InventoryActionSequence)value, (InventoryActionSequence)value, 0))
                yield return Problem("The sequence contains itself through a nested sequence, so it stops after 16 levels.", value);
        }

        private static bool Contains(InventoryActionSequence root, InventoryActionSequence sequence, int depth)
        {
            if (depth > 16) return true;
            SerializedProperty actions = new SerializedObject(sequence).FindProperty("actions");
            for (int i = 0; actions != null && i < actions.arraySize; i++)
            {
                if (!(actions.GetArrayElementAtIndex(i).objectReferenceValue is InventoryActionSequence nested)) continue;
                if (depth > 0 && nested == root) return true;
                if (nested != sequence && Contains(root, nested, depth + 1)) return true;
            }
            return false;
        }
    }

    [CustomEditor(typeof(InventoryItemCatalog)), CanEditMultipleObjects]
    public sealed class InventoryItemCatalogEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Item Catalog: every item the saves, shops and recipes look up by ID";

        protected override void DrawTab(int tab)
        {
            Group(() => Field("items"));
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryRecipeCatalog)), CanEditMultipleObjects]
    public sealed class InventoryRecipeCatalogEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Recipe Catalog: every recipe the books and stations look up by ID";

        protected override void DrawTab(int tab)
        {
            Group(() => Field("recipes"));
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryCapacityProfile)), CanEditMultipleObjects]
    public sealed class InventoryCapacityProfileEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Slots, pages, hotbar size, category limits and carry weight";

        protected override void DrawTab(int tab)
        {
            Group(() => Fields("globalCapacity", "inventoryPageSize", "hotbarCapacity"));
            Group(() =>
            {
                Field("categoryLimits");
                Hint("A Slot Limit of 0 means no limit for that category.");
            });
            Group(() =>
            {
                Field("maxCarryWeight");
                Field("overLimit");
                if (serializedObject.FindProperty("maxCarryWeight")?.floatValue <= 0f) Hint("0: no carry limit (the total weight is still shown).");
            });
            Group(() =>
            {
                Field("maxExtraSlots");
                Hint("Backpack upgrades (the Bigger Bag item action) add at most this many slots. 0: no cap.");
            });
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryEquipmentSlotDefinition)), CanEditMultipleObjects]
    public sealed class InventoryEquipmentSlotDefinitionEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Equipment Slot: its ID and how the character shows what is worn";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                StableId("slotId");
                Fields("displayName", "legacySlot", "armourSlot");
            });
            Group(() =>
            {
                Field("presentationMode");
                Field("characterAnchorName", "Character Anchor");
            });
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryEquipmentProfile)), CanEditMultipleObjects]
    public sealed class InventoryEquipmentProfileEditor : InventoryContentAssetInspector
    {
        protected override string Description => "The equipment slots a character's loadout has";

        protected override void DrawTab(int tab)
        {
            Group(() => Field("slots"));
            AssetTools();
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            var profile = (InventoryEquipmentProfile)value;
            foreach (IGrouping<InventoryEquipmentSlot, InventoryEquipmentSlotDefinition> twins in profile.Slots
                .Where(slot => slot != null && slot.LegacySlot != InventoryEquipmentSlot.None).GroupBy(slot => slot.LegacySlot))
                if (twins.Count() > 1)
                    yield return Problem($"More than one slot uses the legacy slot {twins.Key}; legacy lookups find only the first.", value);
        }
    }

    [CustomEditor(typeof(InventoryRecipeDefinition)), CanEditMultipleObjects]
    public sealed class InventoryRecipeDefinitionEditor : InventoryContentAssetInspector
    {
        private static readonly string[] tabs = { "General", "Crafting", "Costs", "Discovery" };

        protected override string Description => "Recipe: ingredients to output, how it is crafted, costs and discovery";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1:
                    Group(() => Fields("stationTypes", "minimumStationTier"));
                    Group(DrawPresentation);
                    break;
                case 2:
                    Group(() => Fields("currencyCosts", "byproducts", "preserveInstance"));
                    break;
                case 3:
                    Group(() => Fields("firstPickupItem", "progressionDisciplineId", "progressionXp"));
                    Group(() => Field("craftedActions"));
                    break;
                default:
                    Group(() =>
                    {
                        StableId("recipeId");
                        Fields("displayName", "icon", "rarity", "learnedByDefault", "description");
                    });
                    Group(() => Fields("output", "outputQuantity", "ingredients", "perfectOutput"));
                    AssetTools();
                    break;
            }
        }

        private void DrawPresentation()
        {
            Fields("presentation", "cookingPolicy", "difficulty", "instantPerfectChance", "timedDuration");
            SerializedProperty presentation = serializedObject.FindProperty("presentation");
            SerializedProperty policy = serializedObject.FindProperty("cookingPolicy");
            SerializedProperty timed = serializedObject.FindProperty("timedDuration");
            bool mixed = presentation.hasMultipleDifferentValues || policy.hasMultipleDifferentValues || timed.hasMultipleDifferentValues;
            bool minigame = presentation.intValue == (int)InventoryCraftPresentation.Minigame;
            bool timing = minigame && policy.intValue != (int)InventoryCookingPolicy.InstantChance;
            bool timedFallback = presentation.intValue == (int)InventoryCraftPresentation.Timed && timed.floatValue <= 0f;
            Field("cookDuration", show: mixed || timing || timedFallback);
            if (Single && timing && target is InventoryRecipeDefinition recipe)
                Info($"Perfect timing window: {recipe.PerfectWindowWidth:P0}");
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            var serialized = new SerializedObject(value);
            SerializedProperty rows = serialized.FindProperty("byproducts");
            for (int i = 0; rows != null && i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                if (row.FindPropertyRelative("maximumQuantity").intValue < row.FindPropertyRelative("minimumQuantity").intValue)
                    yield return Problem($"Byproduct {i + 1}: the maximum is below the minimum, so the minimum is used.", value);
            }
        }
    }

    [CustomEditor(typeof(InventoryCurrencyDefinition)), CanEditMultipleObjects]
    public sealed class InventoryCurrencyDefinitionEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Currency: its ID, icon, balance cap and gold exchange rate";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                StableId("currencyId");
                Fields("displayName", "icon");
            });
            Group(() =>
            {
                Fields("maximumBalance", "goldExchangeRate");
                SerializedProperty rate = serializedObject.FindProperty("goldExchangeRate");
                if (rate != null && !rate.hasMultipleDifferentValues)
                    Info($"1 gold = {Mathf.Max(0.0001f, rate.floatValue):0.####} units of this currency.");
            });
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryVendorDefinition)), CanEditMultipleObjects]
    public sealed class InventoryVendorDefinitionEditor : InventoryContentAssetInspector
    {
        private static readonly string[] tabs = { "General", "Stock" };

        protected override string Description => "Vendor: who sells what, at which prices and restocks";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() =>
                {
                    Field("stock");
                    Hint("An initial stock of -1 means unlimited. Each row shows its resolved price.");
                });
                return;
            }
            Group(() =>
            {
                StableId("vendorId");
                Fields("displayName", "portrait");
            });
            Group(() => Fields("buyMarkupPercent", "sellRatePercent"));
            AssetTools();
        }
    }

    /// <summary>A vendor stock row: restock settings only for finite stock, Any/All only with several prices, and the price it resolves to.</summary>
    [CustomPropertyDrawer(typeof(InventoryVendorEntryDefinition))]
    public sealed class InventoryVendorEntryDrawer : InventoryContentRowDrawer
    {
        private static readonly string[] restockFields = { "restock", "restockIntervalSeconds", "restockMode", "restockAmount" };

        protected override bool Shows(SerializedProperty row, SerializedProperty child)
        {
            if (restockFields.Contains(child.name)) return row.FindPropertyRelative("initialStock").intValue >= 0;
            if (child.name == "requirementMode") return row.FindPropertyRelative("prices").arraySize > 1;
            if (child.name == "sellPriceGold")
                return row.FindPropertyRelative("item").objectReferenceValue is InventoryItemDefinition item && item.Sellable;
            return true;
        }

        protected override string Title(SerializedProperty row, GUIContent label)
        {
            Object item = row.FindPropertyRelative("item").objectReferenceValue;
            int stock = row.FindPropertyRelative("initialStock").intValue;
            return $"{(item != null ? item.name : label.text)}  ·  {(stock < 0 ? "unlimited" : stock + " in stock")}";
        }

        protected override string Info(SerializedProperty row)
        {
            SerializedProperty prices = row.FindPropertyRelative("prices");
            var values = new List<string>();
            for (int i = 0; i < prices.arraySize; i++)
            {
                SerializedProperty price = prices.GetArrayElementAtIndex(i);
                Object currency = price.FindPropertyRelative("currency").objectReferenceValue;
                values.Add($"{price.FindPropertyRelative("amount").longValue} {(currency != null ? currency.name : "(no currency)")}");
            }
            if (values.Count == 0) return "Price: none";
            bool all = row.FindPropertyRelative("requirementMode").intValue == (int)InventoryCurrencyRequirementMode.All;
            return "Price: " + string.Join(all ? " + " : " or ", values);
        }
    }

    [CustomEditor(typeof(InventorySellValueProfile)), CanEditMultipleObjects]
    public sealed class InventorySellValueProfileEditor : InventoryContentAssetInspector
    {
        protected override string Description => "What condition and upgrades add to an item's sell price";

        protected override void DrawTab(int tab)
        {
            Group(() => Field("brokenFactor"));
            Group(() =>
            {
                Fields("percentPerEnhancementLevel", "modificationCatalog", "socketShare", "enchantmentShare");
                if (Single && serializedObject.FindProperty("modificationCatalog")?.objectReferenceValue == null)
                    Hint("Without a modification catalog, gems, runes and enchantments add nothing.");
            });
            AssetTools();
        }
    }

    /// <summary>
    /// A foldout row for a serializable class: the header names the row, the fields below honour [InventoryShowIf] and
    /// <see cref="Shows"/>, and an optional grey line under them shows derived information.
    /// </summary>
    public abstract class InventoryContentRowDrawer : PropertyDrawer
    {
        private static float Line => EditorGUIUtility.singleLineHeight;
        private static float Space => EditorGUIUtility.standardVerticalSpacing;

        /// <summary>Editor-side rules that depend on something other than a sibling field.</summary>
        protected virtual bool Shows(SerializedProperty row, SerializedProperty child) => true;
        protected abstract string Title(SerializedProperty row, GUIContent label);
        protected virtual string Info(SerializedProperty row) => null;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded) return Line;
            float height = Line;
            foreach (SerializedProperty child in Visible(property))
                height += Space + EditorGUI.GetPropertyHeight(child, true);
            if (!string.IsNullOrEmpty(Info(property))) height += Space + Line;
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var rect = new Rect(position.x, position.y, position.width, Line);
            property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, Title(property, label), true);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                foreach (SerializedProperty child in Visible(property))
                {
                    rect.y = rect.yMax + Space;
                    rect.height = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(rect, child, true);
                }
                string info = Info(property);
                if (!string.IsNullOrEmpty(info))
                {
                    rect.y = rect.yMax + Space;
                    rect.height = Line;
                    EditorGUI.LabelField(rect, info, EditorStyles.miniLabel);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }

        private IEnumerable<SerializedProperty> Visible(SerializedProperty row)
        {
            SerializedProperty child = row.Copy();
            SerializedProperty end = row.GetEndProperty();
            bool enter = true;
            while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
            {
                enter = false;
                if (Shows(row, child) && InventoryShowIf.IsShown(child, out _)) yield return child.Copy();
            }
        }
    }
}
