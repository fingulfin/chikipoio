using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The loot table inspector: one Type column, only the fields that row type uses (the rules live on the row's fields),
    /// an Upgrades foldout on gear, and Test roll / Simulate 1,000 to check the odds without playing.
    /// </summary>
    [CustomEditor(typeof(InventoryLootTable)), CanEditMultipleObjects]
    public sealed class InventoryLootTableEditor : InventoryV3Inspector
    {
        private const float LuckyChance = 1.25f;
        private const int LuckyRolls = 1;
        private static readonly string[] tabs = { "General", "Rows", "Test" };

        private enum ResultView { None, Test, Simulate }

        private ResultView view;
        private bool lucky;
        private int testSeed;
        private IReadOnlyList<InventoryLootRoll> testRoll;
        private LootSimulation simulation;

        protected override string Description => "What drops: items, currency, other tables or nothing";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3ContentValidationService.Validate(value);

        private bool Weighted => (Find("strategy")?.intValue ?? 0) == (int)InventoryLootStrategy.WeightedRolls;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1: DrawRowsTab(); break;
                case 2: DrawTestTab(); break;
                default: DrawGeneral(); break;
            }
        }

        private void DrawGeneral()
        {
            Group(() =>
            {
                StableId("tableId", "Table ID");
                Field("strategy");
                DrawRolls();
                Hint(Weighted
                    ? "Each roll picks rows by weight. Always rows drop on top."
                    : "Every row rolls its own chance. Always rows drop every time.");
            });

            if (!Single) return;
            Tools(
                ("Create Variant", EditorUtility.IsPersistent(target), () => InventoryV3ContentAuthoring.CreateVariant(target)),
                ("Find References", EditorUtility.IsPersistent(target), () => InventoryV3ContentAuthoring.SelectReferences(target)));
        }

        private void DrawRolls()
        {
            SerializedProperty min = Find("minimumRolls");
            SerializedProperty max = Find("maximumRolls");
            SerializedProperty duplicates = Find("allowDuplicates");
            if (min == null || max == null || duplicates == null || !InventoryShowIf.IsShown(min, out _)) return;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("Rolls", "How many rows are picked each time."));
            min.intValue = Mathf.Max(0, EditorGUILayout.IntField(min.intValue, GUILayout.Width(48)));
            GUILayout.Label("to", GUILayout.Width(18));
            max.intValue = Mathf.Max(min.intValue, EditorGUILayout.IntField(max.intValue, GUILayout.Width(48)));
            GUILayout.Space(10);
            duplicates.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Allow duplicates", "A row can be picked more than once."), duplicates.boolValue);
            EditorGUILayout.EndHorizontal();
        }

        // ─── Rows ──────────────────────────────────────────────────────────────────────────────────────────────

        private void DrawRowsTab()
        {
            if (!Single)
            {
                Group(() => Field("entries"));
                return;
            }
            bool weighted = Weighted;
            Group(() => DrawRows(weighted));
        }

        private void DrawRows(bool weighted)
        {
            SerializedProperty entries = Find("entries");
            if (entries == null) return;
            float total = 0f;
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                if (!IsAlways(entry)) total += Mathf.Max(0f, entry.FindPropertyRelative("weight").floatValue);
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Type", EditorStyles.miniLabel, GUILayout.Width(78));
            GUILayout.Label("Drops", EditorStyles.miniLabel, GUILayout.MinWidth(80));
            GUILayout.Label(weighted ? "Weight" : "Chance", EditorStyles.miniLabel, GUILayout.Width(56));
            GUILayout.Label("Amount", EditorStyles.miniLabel, GUILayout.Width(84));
            GUILayout.Label("Always", EditorStyles.miniLabel, GUILayout.Width(44));
            GUILayout.Label(weighted ? "Share" : string.Empty, EditorStyles.miniLabel, GUILayout.Width(44));
            GUILayout.Space(20);
            EditorGUILayout.EndHorizontal();

            int remove = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                SerializedProperty kind = entry.FindPropertyRelative("kind");
                var rowKind = (InventoryLootRowKind)kind.enumValueIndex;
                // Nothing rows only exist in weighted tables.
                if (!weighted && rowKind == InventoryLootRowKind.Nothing) continue;

                EditorGUILayout.BeginHorizontal();
                var chosen = (InventoryLootRowKind)EditorGUILayout.EnumPopup((InventoryLootRowKind)kind.enumValueIndex, GUILayout.Width(78));
                if (!weighted && chosen == InventoryLootRowKind.Nothing) chosen = rowKind;
                kind.enumValueIndex = (int)chosen;
                SerializedProperty alwaysProperty = entry.FindPropertyRelative("alwaysDrops");
                if (chosen == InventoryLootRowKind.Nothing) alwaysProperty.boolValue = false;

                // Each cell follows the [InventoryShowIf] rules on the row's fields.
                if (!ObjectCell(entry, "item", typeof(InventoryItemDefinition)) &&
                    !ObjectCell(entry, "currency", typeof(InventoryCurrencyDefinition)) &&
                    !ObjectCell(entry, "table", typeof(InventoryLootTable)))
                    GUILayout.Label("no drop", EditorStyles.centeredGreyMiniLabel, GUILayout.MinWidth(80));

                SerializedProperty weight = entry.FindPropertyRelative("weight");
                bool always = IsAlways(entry);
                if (!InventoryShowIf.IsShown(weight, out _)) GUILayout.Label("—", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(56));
                else if (weighted) weight.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(weight.floatValue, GUILayout.Width(56)));
                else
                {
                    SerializedProperty chance = entry.FindPropertyRelative("chance");
                    chance.floatValue = Mathf.Clamp01(EditorGUILayout.FloatField(Mathf.Round(chance.floatValue * 1000f) / 10f, GUILayout.Width(44)) / 100f);
                    GUILayout.Label("%", GUILayout.Width(10));
                }

                SerializedProperty min = entry.FindPropertyRelative("minimumQuantity");
                if (InventoryShowIf.IsShown(min, out _))
                {
                    SerializedProperty max = entry.FindPropertyRelative("maximumQuantity");
                    min.intValue = Mathf.Max(1, EditorGUILayout.IntField(min.intValue, GUILayout.Width(36)));
                    GUILayout.Label("–", GUILayout.Width(8));
                    max.intValue = Mathf.Max(min.intValue, EditorGUILayout.IntField(max.intValue, GUILayout.Width(36)));
                }
                else GUILayout.Label("—", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(84));

                if (!InventoryShowIf.IsShown(alwaysProperty, out _)) GUILayout.Space(48);
                else
                {
                    GUILayout.Space(14);
                    alwaysProperty.boolValue = EditorGUILayout.Toggle(alwaysProperty.boolValue, GUILayout.Width(30));
                }

                string share = always ? "Always" : weighted && total > 0f ? $"{Mathf.Max(0f, weight.floatValue) / total:P0}" : string.Empty;
                GUIStyle shareStyle = always ? AlwaysStyle : EditorStyles.miniLabel;
                GUILayout.Label(share, shareStyle, GUILayout.Width(44));
                if (GUILayout.Button(new GUIContent("×", "Remove this row"), EditorStyles.miniButton, GUILayout.Width(20))) remove = i;
                EditorGUILayout.EndHorizontal();

                if (InventoryShowIf.IsShown(entry.FindPropertyRelative("upgrades"), out _)) DrawUpgrades(entry, i);
            }

            if (remove >= 0) entries.DeleteArrayElementAtIndex(remove);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add row", GUILayout.Width(90)))
            {
                entries.arraySize++;
                SerializedProperty added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                added.FindPropertyRelative("kind").enumValueIndex = 0;
                added.FindPropertyRelative("item").objectReferenceValue = null;
                added.FindPropertyRelative("currency").objectReferenceValue = null;
                added.FindPropertyRelative("table").objectReferenceValue = null;
                added.FindPropertyRelative("weight").floatValue = 1f;
                added.FindPropertyRelative("chance").floatValue = 1f;
                added.FindPropertyRelative("minimumQuantity").intValue = 1;
                added.FindPropertyRelative("maximumQuantity").intValue = 1;
                added.FindPropertyRelative("alwaysDrops").boolValue = false;
                ResetUpgrades(added.FindPropertyRelative("upgrades"));
            }
            EditorGUILayout.EndHorizontal();

            var table = (InventoryLootTable)target;
            if (table.ContainsLoop())
                EditorGUILayout.HelpBox("This table contains itself through a Table row. That row is skipped when rolling.", MessageType.Error);
        }

        private static GUIStyle alwaysStyle;
        private static GUIStyle AlwaysStyle => alwaysStyle ?? (alwaysStyle = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = new Color(0.5f, 0.8f, 0.45f) } });

        private static bool IsAlways(SerializedProperty entry) =>
            entry.FindPropertyRelative("alwaysDrops").boolValue && entry.FindPropertyRelative("kind").enumValueIndex != (int)InventoryLootRowKind.Nothing;

        /// <summary>Draws the row's object cell when its show-if rule passes; false when it is hidden.</summary>
        private static bool ObjectCell(SerializedProperty entry, string name, System.Type type)
        {
            SerializedProperty property = entry.FindPropertyRelative(name);
            if (!InventoryShowIf.IsShown(property, out _)) return false;
            property.objectReferenceValue = EditorGUILayout.ObjectField(property.objectReferenceValue, type, false, GUILayout.MinWidth(80));
            return true;
        }

        private void DrawUpgrades(SerializedProperty entry, int index)
        {
            // Which upgrade groups show depends on the item's own rules, so that part stays here.
            var item = entry.FindPropertyRelative("item").objectReferenceValue as InventoryItemDefinition;
            if (!InventoryLootUpgrades.CanUpgrade(item)) return;
            SerializedProperty upgrades = entry.FindPropertyRelative("upgrades");
            string key = $"InventoryV3.LootUpgrades.{target.GetEntityId()}.{index}";
            bool active = upgrades.FindPropertyRelative("enhancementChance").floatValue > 0f ||
                          upgrades.FindPropertyRelative("gemChance").floatValue > 0f ||
                          upgrades.FindPropertyRelative("enchantmentChance").floatValue > 0f;
            EditorGUI.indentLevel++;
            bool open = EditorGUILayout.Foldout(SessionState.GetBool(key, false), active ? "Upgrades (on)" : "Upgrades", true);
            SessionState.SetBool(key, open);
            if (open)
            {
                EditorGUI.indentLevel++;
                if (item.CanEnhance)
                {
                    EditorGUILayout.BeginHorizontal();
                    Percent(upgrades.FindPropertyRelative("enhancementChance"), "Enhancement", "Chance it comes enhanced.");
                    SerializedProperty min = upgrades.FindPropertyRelative("minimumLevel");
                    if (InventoryShowIf.IsShown(min, out _))
                    {
                        SerializedProperty max = upgrades.FindPropertyRelative("maximumLevel");
                        GUILayout.Label("level", GUILayout.Width(34));
                        min.intValue = Mathf.Max(1, EditorGUILayout.IntField(min.intValue, GUILayout.Width(36)));
                        GUILayout.Label("to", GUILayout.Width(18));
                        max.intValue = Mathf.Max(min.intValue, EditorGUILayout.IntField(max.intValue, GUILayout.Width(36)));
                    }
                    EditorGUILayout.EndHorizontal();
                }
                if (item.SocketCount > 0)
                {
                    Percent(upgrades.FindPropertyRelative("gemChance"), "Gem", "Chance it comes with a gem in its first socket.");
                    SerializedProperty gems = upgrades.FindPropertyRelative("gems");
                    if (InventoryShowIf.IsShown(gems, out _))
                        EditorGUILayout.PropertyField(gems, new GUIContent("Gems", "Empty: any gem in the modification catalog."), true);
                }
                if (item.CanEnchant)
                {
                    Percent(upgrades.FindPropertyRelative("enchantmentChance"), "Enchantment", "Chance it comes enchanted.");
                    SerializedProperty enchantments = upgrades.FindPropertyRelative("enchantments");
                    if (InventoryShowIf.IsShown(enchantments, out _))
                        EditorGUILayout.PropertyField(enchantments,
                            new GUIContent("Enchantments", "Empty: any enchantment in the modification catalog that suits this item."), true);
                }
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Apply to all rows", "Copy these upgrades to every gear row."), EditorStyles.miniButton, GUILayout.Width(120)))
                    ApplyToAll(index);
                EditorGUILayout.EndHorizontal();
                EditorGUI.indentLevel--;
            }
            EditorGUI.indentLevel--;
        }

        private static void Percent(SerializedProperty property, string label, string tooltip)
        {
            float value = EditorGUILayout.FloatField(new GUIContent(label + " %", tooltip), Mathf.Round(property.floatValue * 1000f) / 10f);
            property.floatValue = Mathf.Clamp01(value / 100f);
        }

        private void ApplyToAll(int from)
        {
            serializedObject.ApplyModifiedProperties();
            var table = (InventoryLootTable)target;
            InventoryLootUpgrades source = table.Entries[from].Upgrades;
            Undo.RecordObject(table, "Apply loot upgrades to all rows");
            foreach (InventoryLootTableEntry entry in table.Entries)
                if (entry != null && entry != table.Entries[from] && InventoryLootUpgrades.CanUpgrade(entry.Item)) entry.WithUpgrades(source.Clone());
            EditorUtility.SetDirty(table);
            serializedObject.Update();
        }

        private static void ResetUpgrades(SerializedProperty upgrades)
        {
            if (upgrades == null) return;
            upgrades.FindPropertyRelative("enhancementChance").floatValue = 0f;
            upgrades.FindPropertyRelative("minimumLevel").intValue = 1;
            upgrades.FindPropertyRelative("maximumLevel").intValue = 3;
            upgrades.FindPropertyRelative("gemChance").floatValue = 0f;
            upgrades.FindPropertyRelative("gems").arraySize = 0;
            upgrades.FindPropertyRelative("enchantmentChance").floatValue = 0f;
            upgrades.FindPropertyRelative("enchantments").arraySize = 0;
        }

        // ─── Testing ───────────────────────────────────────────────────────────────────────────────────────────

        private void DrawTestTab()
        {
            if (!Single)
            {
                Hint("Select one table to check its odds.");
                return;
            }

            var table = (InventoryLootTable)target;
            Group(() =>
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent("Test roll", "Roll once and show what drops."), InventoryV3InspectorStyle.ToolButton, GUILayout.Width(90)))
                {
                    serializedObject.ApplyModifiedProperties();
                    testSeed = Random.Range(1, int.MaxValue);
                    view = ResultView.Test;
                    Recalculate(table);
                }
                if (GUILayout.Button(new GUIContent("Simulate 1,000", "Roll a thousand times and show how often each thing drops."), InventoryV3InspectorStyle.ToolButton, GUILayout.Width(110)))
                {
                    serializedObject.ApplyModifiedProperties();
                    view = ResultView.Simulate;
                    Recalculate(table);
                }
                GUILayout.FlexibleSpace();
                bool nextLucky = EditorGUILayout.ToggleLeft(new GUIContent("With Lucky", "Compare with the Lucky status effect (25% better chances, one extra roll)."), lucky, GUILayout.Width(90));
                if (nextLucky != lucky) { lucky = nextLucky; Recalculate(table); }
                EditorGUILayout.EndHorizontal();
            });

            if (view == ResultView.Test && testRoll != null) DrawTestRoll();
            if (view == ResultView.Simulate && simulation != null) DrawSimulation();
        }

        private void Recalculate(InventoryLootTable table)
        {
            InventoryModificationCatalog catalog = FindCatalog();
            float chance = lucky ? LuckyChance : 1f;
            int extra = lucky ? LuckyRolls : 0;
            if (view == ResultView.Test) testRoll = table.Roll(testSeed, chance, extra, catalog);
            if (view == ResultView.Simulate) simulation = LootSimulation.Run(table, 1000, chance, extra, catalog);
        }

        private static InventoryModificationCatalog FindCatalog()
        {
            InventoryLootSettings settings = InventoryV3LootAssets.Settings;
            if (settings != null && settings.ModificationCatalog != null) return settings.ModificationCatalog;
            string guid = AssetDatabase.FindAssets("t:InventoryModificationCatalog").FirstOrDefault();
            return guid != null ? AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }

        private void DrawTestRoll()
        {
            var text = new System.Text.StringBuilder($"Roll #{testSeed}{(lucky ? " with Lucky" : string.Empty)}\n");
            if (testRoll.Count == 0) text.Append("Nothing dropped.");
            foreach (InventoryLootRoll roll in testRoll) text.Append("•  ").Append(LootSimulation.Label(roll)).Append('\n');
            EditorGUILayout.HelpBox(text.ToString().TrimEnd(), MessageType.Info);
        }

        private void DrawSimulation()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"1,000 rolls{(lucky ? " with Lucky" : string.Empty)}", EditorStyles.boldLabel);
            foreach (LootSimulation.Line line in simulation.Lines)
            {
                Rect row = EditorGUILayout.GetControlRect(false, 16f);
                Rect name = new Rect(row.x, row.y, Mathf.Min(170f, row.width * 0.4f), row.height);
                Rect bar = new Rect(name.xMax + 4f, row.y + 4f, Mathf.Max(0f, (row.width - name.width - 120f) * line.Rate), row.height - 8f);
                EditorGUI.LabelField(name, line.Name);
                EditorGUI.DrawRect(bar, new Color(0.23f, 0.43f, 0.62f));
                EditorGUI.LabelField(new Rect(row.xMax - 112f, row.y, 112f, row.height),
                    $"{line.Rate:P0}  ·  avg {line.AverageAmount:0.#}", EditorStyles.miniLabel);
            }
            var footer = new List<string> { $"Nothing at all: {simulation.NothingRate:P0}" };
            foreach (KeyValuePair<string, float> gold in simulation.AverageCurrency) footer.Add($"Average {gold.Key}: {gold.Value:0.#}");
            if (simulation.GearDrops > 0) footer.Add($"Gear upgraded: {simulation.UpgradedRate:P0} of drops");
            EditorGUILayout.LabelField(string.Join("   ·   ", footer), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }
    }

    /// <summary>Project-wide loot settings: the default bag, rarity beacons, the drop burst and hold to take all.</summary>
    [CustomEditor(typeof(InventoryLootSettings)), CanEditMultipleObjects]
    public sealed class InventoryLootSettingsEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Beacons", "Drop burst", "Effects" };

        protected override string Description => "Loot defaults for the whole project: bags, beacons and the drop burst";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1: DrawBeacons(); break;
                case 2: DrawBurst(); break;
                case 3: DrawEffects(); break;
                default: DrawGeneral(); break;
            }
        }

        private void DrawGeneral()
        {
            if (Single) Info(ActiveLine((InventoryLootSettings)target));
            Group(() =>
            {
                Fields("lootBagPrefab", "otherBagPrefabs");
                AutoField("modificationCatalog", "the scene's item stats rules");
            });
            Group(() =>
            {
                Field("holdToTakeAll");
                SerializedProperty hold = Find("holdToTakeAll");
                if (hold != null && !hold.hasMultipleDifferentValues && hold.floatValue <= 0f) Hint("0: hold to take all is off.");
            });
        }

        private static string ActiveLine(InventoryLootSettings settings)
        {
            if (InventoryLootSettings.Override == settings) return "This is the active settings asset (set from code as the override).";
            if (Resources.Load<InventoryLootSettings>(InventoryLootSettings.ResourcePath) == settings)
                return $"This is the active settings asset (Resources/{InventoryLootSettings.ResourcePath}).";
            return $"Not in use. The asset at Resources/{InventoryLootSettings.ResourcePath} is: edit that one, or set InventoryLootSettings.Override from code.";
        }

        private void DrawBeacons()
        {
            SerializedProperty beacons = Find("beacons");
            bool on = beacons == null || beacons.hasMultipleDifferentValues || beacons.boolValue;
            Group(() =>
            {
                Fields("beacons", "uncommonGlow", "rareBeam", "epicBeam", "legendaryBeam");
                if (!on) Hint("Beacons are off: dropped loot shows no glow or beam.");
            });
            if (!on) return;

            bool rareOrEpic = AnyOn("rareBeam") || AnyOn("epicBeam");
            bool anyBeam = rareOrEpic || AnyOn("legendaryBeam");
            Group(() => Fields("strength", "glowSize", "maxBeacons"));
            Group(() => Fields("useThemeColours", "uncommonColour", "rareColour", "epicColour", "legendaryColour"));
            Group(() =>
            {
                Field("beamHeight", show: rareOrEpic);
                Field("legendaryBeamHeight");
                Field("beamWidth", show: anyBeam);
            });
            Group(() => Fields("legendarySound", "legendaryVolume"));
            Group(() =>
            {
                Field("glowMaterial");
                Field("beamMaterial", show: anyBeam);
            });
        }

        private void DrawEffects()
        {
            Group(() =>
            {
                Fields("pickupEffect", "landingEffect", "legendaryEffect", "beaconGlints");
                Hint("Particle effects played in the world. The shipped ones follow the effect look (Status Effects > Effect Look). Empty plays nothing.");
            });
        }

        private void DrawBurst()
        {
            SerializedProperty duration = Find("burstDuration");
            bool arcs = duration == null || duration.hasMultipleDifferentValues || duration.floatValue > 0.05f + 0.0001f;
            Group(() =>
            {
                Field("burstDuration");
                Field("arcHeight", show: arcs);
                if (!arcs) Hint("At the shortest duration loot is placed at once, without an arc.");
            });
            Group(() => Fields("scatterRadius", "groundLayers"));
        }

        private bool AnyOn(string name)
        {
            SerializedProperty property = Find(name);
            return property == null || property.hasMultipleDifferentValues || property.boolValue;
        }
    }

    /// <summary>Many rolls of a table, summarised: how often each thing drops, the average amounts, and nothing at all.</summary>
    public sealed class LootSimulation
    {
        public sealed class Line
        {
            public string Name;
            public float Rate;
            public float AverageAmount;
        }

        public readonly List<Line> Lines = new List<Line>();
        public readonly Dictionary<string, float> AverageCurrency = new Dictionary<string, float>();
        public float NothingRate;
        public int GearDrops;
        public float UpgradedRate;

        public static LootSimulation Run(InventoryLootTable table, int count, float chance, int extraRolls, InventoryModificationCatalog catalog)
        {
            var result = new LootSimulation();
            var hits = new Dictionary<string, int>();
            var amounts = new Dictionary<string, long>();
            var currency = new Dictionary<string, long>();
            int nothing = 0, upgraded = 0;
            int start = Random.Range(1, 1000000);
            for (int i = 0; i < count; i++)
            {
                IReadOnlyList<InventoryLootRoll> rolls = table.Roll(start + i, chance, extraRolls, catalog);
                if (rolls.Count == 0) nothing++;
                var seen = new HashSet<string>();
                foreach (InventoryLootRoll roll in rolls)
                {
                    string key = roll.IsCurrency ? roll.Currency.DisplayName : roll.Item.DisplayName;
                    if (seen.Add(key)) hits[key] = hits.TryGetValue(key, out int h) ? h + 1 : 1;
                    amounts[key] = (amounts.TryGetValue(key, out long a) ? a : 0) + roll.Quantity;
                    if (roll.IsCurrency) currency[key] = (currency.TryGetValue(key, out long c) ? c : 0) + roll.Quantity;
                    else if (InventoryLootUpgrades.CanUpgrade(roll.Item))
                    {
                        result.GearDrops++;
                        if (!roll.Modifications.IsEmpty) upgraded++;
                    }
                }
            }
            foreach (KeyValuePair<string, int> hit in hits.OrderByDescending(value => value.Value))
                result.Lines.Add(new Line { Name = hit.Key, Rate = hit.Value / (float)count, AverageAmount = amounts[hit.Key] / (float)hit.Value });
            foreach (KeyValuePair<string, long> total in currency) result.AverageCurrency[total.Key] = total.Value / (float)count;
            result.NothingRate = nothing / (float)count;
            result.UpgradedRate = result.GearDrops > 0 ? upgraded / (float)result.GearDrops : 0f;
            return result;
        }

        public static string Label(InventoryLootRoll roll)
        {
            if (roll.IsCurrency) return $"{roll.Currency.DisplayName} ×{roll.Quantity}";
            string text = roll.Item.DisplayName + (roll.Quantity > 1 ? " ×" + roll.Quantity : string.Empty);
            InventoryItemModifications mods = roll.Modifications;
            if (mods.EnhancementLevel > 0) text += "  +" + mods.EnhancementLevel;
            if (mods.GemCount > 0) text += "  · gem " + string.Join(", ", mods.GemIds.Where(id => !string.IsNullOrEmpty(id)));
            if (mods.HasEnchantment) text += "  · " + mods.EnchantmentId;
            return text;
        }
    }
}
