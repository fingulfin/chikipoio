using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryStationType)), CanEditMultipleObjects]
    public sealed class InventoryStationTypeEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Station Type: which workbench tabs a station offers, and its queue";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                StableId("stationTypeId");
                Fields("displayName", "icon");
            });
            Group(() =>
            {
                Field("tabs");
                // Queues hold Timed recipes, which need the Craft tab.
                SerializedProperty tabs = serializedObject.FindProperty("tabs");
                bool craft = tabs.hasMultipleDifferentValues || (tabs.intValue & (int)InventoryStationTabs.Craft) != 0;
                Field("supportsQueue", show: craft);
                Field("queueSlots", show: craft);
            });
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventorySocketableDefinition)), CanEditMultipleObjects]
    public sealed class InventorySocketableDefinitionEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Gem or Rune: what a backpack item gives once socketed";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                StableId("socketableId");
                Fields("kind", "tier", "item");
            });
            Group(() => Fields("stats", "glyph", "color", "upgradesTo"));
            AssetTools();
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            var socketable = (InventorySocketableDefinition)value;
            var upgrade = new SerializedObject(value).FindProperty("upgradesTo")?.objectReferenceValue as InventorySocketableDefinition;
            if (socketable.Kind == InventorySocketableKind.Gem && upgrade != null && upgrade.Kind != InventorySocketableKind.Gem)
                yield return Problem($"It upgrades to '{upgrade.name}', which is a rune. Gems combine into gems.", value);
        }
    }

    [CustomEditor(typeof(InventoryRuneWordDefinition)), CanEditMultipleObjects]
    public sealed class InventoryRuneWordDefinitionEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Rune Word: a rune sequence that grants a bonus";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                StableId("runeWordId");
                Field("displayName");
            });
            Group(() =>
            {
                Field("sequence");
                if (Single && ((InventoryRuneWordDefinition)target).Sequence.Count > 0)
                    Hint(string.Join(" · ", ((InventoryRuneWordDefinition)target).Sequence.Select(rune => rune != null ? rune.Glyph : "?")));
            });
            Group(() => Fields("validEquipmentSlotIds", "validCategories", "wordBonus"));
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryEnchantmentDefinition)), CanEditMultipleObjects]
    public sealed class InventoryEnchantmentDefinitionEditor : InventoryContentAssetInspector
    {
        private static readonly string[] tabs = { "General", "Requirements", "Effects", "Spell" };

        protected override string Description => "Enchantment: its bonus, uses, requirements and effects";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 3:
                    DrawSpell();
                    break;
                case 1:
                    Group(() => Fields("validCategories", "requiredStationType"));
                    Group(() => Fields("materials", "currencyCosts"));
                    break;
                case 2:
                    Group(() => Field("equippedEffect"));
                    Group(() =>
                    {
                        Field("onHitEffects", "On-hit status effects");
                        Field("chainTargets", "On-hit effects jump to (targets)");
                        Field("chainRadius", "Jump radius (m)");
                        Field("grantsWhileEquipped", "Wearer's effects while equipped");
                        Field("statusResistances", "Wearer's resistances while equipped");
                    });
                    Group(() =>
                    {
                        Field("triggers", "Triggers (when you hit, are struck, kill…)");
                        Field("bonusDamage", "Bonus damage against");
                    });
                    Group(() =>
                    {
                        Field("projectilesPerShot", "Multishot: projectiles a shot");
                        SerializedProperty count = serializedObject.FindProperty("projectilesPerShot");
                        bool multishot = count != null && (count.hasMultipleDifferentValues || count.intValue > 1);
                        Field("extraProjectileDamage", "Extra projectiles' damage (%)", multishot);
                        Field("projectileSpread", "Spread (degrees)", multishot);
                        if (multishot && !count.hasMultipleDifferentValues && count.intValue % 2 == 0)
                            Hint($"{count.intValue} is rounded up to {count.intValue + 1}: odd numbers fan out evenly.");
                        if (multishot) Hint("Goes only on ranged weapons. One ammo a shot; the extra projectiles can't be picked up again.");
                    });
                    if (Single)
                    {
                        string summary = ((InventoryEnchantmentDefinition)target).EffectSummary;
                        if (!string.IsNullOrEmpty(summary)) Info(summary);
                    }
                    break;
                default:
                    Group(() =>
                    {
                        StableId("enchantmentId");
                        Fields("displayName", "icon", "description", "tooltipNote");
                    });
                    Group(() => Field("stats"));
                    Group(() => Fields("permanent", "maxUses"));
                    AssetTools();
                    break;
            }
        }

        private static string[] presetNames;

        private static List<InventoryEnchantmentDefinition> shippedSpells;

        // The spell lives on the enchantment: Start from (a shipped spell, or Blank), When, then what it does; how it moves
        // and looks is folded under Advanced.
        private void DrawSpell()
        {
            if (Find("spell") == null) return;
            Group(() =>
            {
                DrawStartFrom();
                Field("spell.when", "Cast");
                SerializedProperty when = serializedObject.FindProperty("spell.when");
                bool set = when != null && (when.hasMultipleDifferentValues || when.enumValueIndex != 0);
                if (!set) Hint("None: this enchantment casts no spell. Pick a spell under Start from, or pick when it is cast.");
                Field("spell.spellName", "Spell name", set);
                Field("spell.chance", "Chance", set);
                Field("spell.cooldown", "Cooldown (s)", set);
                Field("spell.everyNth", "Every Nth time", set);
                Field("spell.healthPercent", "Health below (%)", set);
                Field("spell.minFallHeight", "Lowest fall (m)", set);
                Field("spell.fullFallHeight", "Full-strength fall (m)", set);
            });
            SerializedProperty cast = serializedObject.FindProperty("spell.when");
            if (cast == null || !cast.hasMultipleDifferentValues && cast.enumValueIndex == 0) return;
            Group("What it does", () =>
            {
                Field("spell.damagePercent", "Damage (% of weapon)");
                Field("spell.flatDamage", "Damage without a weapon");
                Field("spell.damageType", "Damage type");
                Field("spell.hitInterval", "Hits every (s)");
                Field("spell.onHitEffects", "Effects when it hits");
                Field("spell.endEffects", "Effects when it fades");
                Field("spell.casterEffects", "Your effects");
                Field("spell.casterEffectsWhileInside", "Only while you stand in it");
                Field("spell.radius", "Size (radius, m)");
                Field("spell.pullRadius", "Pulls from (m)");
                Field("spell.pullStrength", "Pull strength");
                Field("spell.pushStrength", "Push strength");
                Field("spell.knockDown", "Knocks down");
            });
            Group(() =>
            {
                if (!Foldout("spell.kind", "Advanced")) return;
                Field("spell.kind", "Kind");
                Field("spell.range", "Range (m)");
                Field("spell.lifetime", "Lasts (s)");
                Field("spell.speed", "Speed (m/s)");
                Field("spell.count", "How many");
                Field("spell.homing", "Homing");
                Field("spell.lob", "Lobbed");
                Field("spell.eruptions", "Erupts");
                Field("spell.strikeNearest", "Strikes the nearest");
                Field("spell.endRadius", "Grows to (radius, m)");
                Field("spell.spacing", "Spacing (m)");
                Field("spell.delay", "Delay (s)");
                Field("spell.patchSeconds", "Burning patches (s)");
                Field("spell.endBlastPercent", "End blast (% of weapon)");
                Field("spell.endBlastRadius", "End blast reach (m)");
                Field("spell.look", "Look");
                Field("spell.lookScale", "Look size");
                Field("spell.impact", "Impact");
                Field("spell.patchLook", "Patch look");
                Field("spell.castSound", "Cast sound");
                Field("spell.hitSound", "Hit sound");
            });
            if (Single)
            {
                var enchantment = (InventoryEnchantmentDefinition)target;
                string summary = enchantment.Spell.Describe();
                if (!string.IsNullOrEmpty(summary)) Info(summary);
                if (enchantment.Spell.look == null && enchantment.Spell.impact == null && enchantment.Spell.patchLook == null)
                    Warning("No look: the spell works but can't be seen.");
                if (enchantment.Spell.NeedsMeleeWeapon) Hint("Goes only on melee weapons.");
                else if (enchantment.Spell.NeedsRangedWeapon) Hint("Goes only on ranged weapons (bows).");
                else Hint("Goes on any enchantable gear (armour, boots, rings too).");
            }
        }

        // Start from: fills the whole spell from a shipped spell (or clears it with Blank), with undo. Nothing stays linked.
        private void DrawStartFrom()
        {
            if (presetNames == null)
            {
                shippedSpells = InventoryV3ShippedSpells.All();
                var names = new List<string> { "Start from\u2026", "Blank (no spell)" };
                foreach (InventoryEnchantmentDefinition shipped in shippedSpells) names.Add(shipped.DisplayName);
                presetNames = names.ToArray();
            }
            int chosen = EditorGUILayout.Popup(new GUIContent("Start from", "Fill the whole spell from one of the 20 shipped spells, then change what you like. Blank clears it."), 0, presetNames);
            if (chosen <= 0) return;
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObjects(targets, "Start spell from " + presetNames[chosen]);
            foreach (Object value in targets)
            {
                if (!(value is InventoryEnchantmentDefinition enchantment)) continue;
                if (chosen == 1) InventoryV3ShippedSpells.Reset(enchantment.Spell);
                else if (shippedSpells[chosen - 2] != enchantment) InventoryV3ShippedSpells.Copy(shippedSpells[chosen - 2].Spell, enchantment.Spell);
                EditorUtility.SetDirty(enchantment);
            }
            serializedObject.Update();
            GUI.changed = true;
        }
    }

    [CustomEditor(typeof(InventoryModificationCatalog)), CanEditMultipleObjects]
    public sealed class InventoryModificationCatalogEditor : InventoryContentAssetInspector
    {
        protected override string Description => "Modification Catalog: enhancement, gems, runes and enchantments";

        protected override void DrawTab(int tab)
        {
            Group(() => Field("enhancement"));
            Group(() => Fields("socketables", "runeWords"));
            Group(() => Field("enchantments"));
            Group(() =>
            {
                Fields("unsocketCurrency", "unsocketCost");
                if (Single && serializedObject.FindProperty("unsocketCurrency")?.objectReferenceValue == null)
                    Hint("No currency: removing a gem is free.");
            });
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryEnhancementProfile)), CanEditMultipleObjects]
    public sealed class InventoryEnhancementProfileEditor : InventoryContentAssetInspector
    {
        private static readonly string[] tabs = { "General", "Steps", "Milestones" };

        protected override string Description => "Enhancement: odds, costs and failures per level, and stat growth";
        protected override string[] Tabs => tabs;

        protected override void DrawTab(int tab)
        {
            var profile = (InventoryEnhancementProfile)target;
            switch (tab)
            {
                case 1:
                    Group(() => Field("steps"));
                    break;
                case 2:
                    Group(() => Fields("milestoneLevels", "milestoneMultiplier"));
                    break;
                default:
                    Group(() => Fields("currency", "statMultiplierPerLevel"));
                    Group(() =>
                    {
                        Field("protectionItem");
                        if (Single && !profile.Steps.Any(step => step != null && step.successChance < 1f && step.failure != InventoryEnhancementFailure.Nothing))
                            Hint("No step can drop a level or destroy the item, so the protection item is never used.");
                    });
                    Group(() => Field("flatBonusPerLevel"));
                    AssetTools(("Fill default 10 steps", Single, () => FillDefaultSteps(profile)));
                    break;
            }
        }

        private void FillDefaultSteps(InventoryEnhancementProfile profile)
        {
            if (profile.Steps.Count > 0 && !EditorUtility.DisplayDialog("Replace the enhancement steps?",
                    $"This replaces the {profile.Steps.Count} existing steps with the default ten levels.", "Replace", "Cancel"))
                return;
            InventoryItemDefinition material = profile.Steps
                .Where(step => step?.materials != null)
                .SelectMany(step => step.materials)
                .FirstOrDefault(ingredient => ingredient?.Item != null)?.Item;
            Undo.RecordObject(profile, "Fill default enhancement steps");
            profile.EditorSetData(profile.Currency, InventoryEnhancementProfile.DefaultSteps(material).ToList(), profile.ProtectionItem,
                profile.StatMultiplierPerLevel, profile.MilestoneLevels.ToList(), profile.MilestoneMultiplier, profile.FlatBonusPerLevel);
            EditorUtility.SetDirty(profile);
            serializedObject.Update();
            GUIUtility.ExitGUI();
        }
    }

    /// <summary>An enhancement step: failure only when the roll can fail, cost only when the profile has a currency.</summary>
    [CustomPropertyDrawer(typeof(InventoryEnhancementStep))]
    public sealed class InventoryEnhancementStepDrawer : InventoryContentRowDrawer
    {
        protected override bool Shows(SerializedProperty row, SerializedProperty child)
        {
            if (child.name == "failure") return row.FindPropertyRelative("successChance").floatValue < 1f;
            if (child.name == "cost") return row.serializedObject.FindProperty("currency")?.objectReferenceValue != null;
            return true;
        }

        protected override string Title(SerializedProperty row, GUIContent label)
        {
            float chance = row.FindPropertyRelative("successChance").floatValue;
            string title = $"+{row.FindPropertyRelative("level").intValue}  ·  {chance:P0}";
            if (chance < 1f)
            {
                SerializedProperty failure = row.FindPropertyRelative("failure");
                title += "  ·  on failure: " + failure.enumDisplayNames[failure.enumValueIndex];
            }
            return title;
        }
    }

    [CustomEditor(typeof(InventorySalvageProfile)), CanEditMultipleObjects]
    public sealed class InventorySalvageProfileEditor : InventoryContentAssetInspector
    {
        protected override string Description => "What salvaging gives back, by rarity";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Field("byRarity");
                Hint("An item's own salvage yields replace its rarity's row.");
            });
            Group(() => Fields("bonusPerEnhancementLevel", "returnGems", "bulkMaximumRarity"));
            AssetTools();
        }

        protected override IEnumerable<InventoryV3ValidationIssue> ExtraIssues(Object value)
        {
            SerializedProperty rows = new SerializedObject(value).FindProperty("byRarity");
            var seen = new HashSet<int>();
            for (int i = 0; rows != null && i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                SerializedProperty rarity = row.FindPropertyRelative("rarity");
                if (!seen.Add(rarity.intValue))
                    yield return Problem($"Row {i + 1}: {rarity.enumDisplayNames[rarity.enumValueIndex]} already has a row; only the first is used.", value);
                SerializedProperty yields = row.FindPropertyRelative("yields");
                for (int y = 0; yields != null && y < yields.arraySize; y++)
                {
                    SerializedProperty entry = yields.GetArrayElementAtIndex(y);
                    if (entry.FindPropertyRelative("maximum").intValue < entry.FindPropertyRelative("minimum").intValue)
                        yield return Problem($"Row {i + 1}, yield {y + 1}: the maximum is below the minimum.", value);
                }
            }
        }
    }

    [CustomEditor(typeof(InventoryRepairProfile)), CanEditMultipleObjects]
    public sealed class InventoryRepairProfileEditor : InventoryContentAssetInspector
    {
        protected override string Description => "What repairing costs, per durability point and per item";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Fields("currency", "rates", "defaultCostPerPoint");
                if (Single && serializedObject.FindProperty("currency")?.objectReferenceValue == null)
                    Hint("No currency: repairs cost only the materials below.");
            });
            Group(() => Field("materials"));
            AssetTools();
        }
    }

    [CustomEditor(typeof(InventoryWorkbench)), CanEditMultipleObjects]
    public sealed class InventoryWorkbenchEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Modification" };

        protected override string Description => "Crafting owner: recipe book, station queues and item modification";
        protected override string[] Tabs => tabs;
        protected override bool HasRuntime => true;

        protected override InventoryV3ValidationResult Validate(Object value)
        {
            var serialized = new SerializedObject(value);
            var issues = new List<InventoryV3ValidationIssue>();
            Object progression = serialized.FindProperty("progressionProvider").objectReferenceValue;
            if (progression != null && !(progression is IInventoryCraftingProgression))
                issues.Add(new InventoryV3ValidationIssue(InventoryV3ContentValidationService.InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    $"'{progression.GetType().Name}' is not a crafting progression provider (IInventoryCraftingProgression), so no XP is tracked.", value));
            Object rules = serialized.FindProperty("modificationRules").objectReferenceValue;
            if (rules != null && !(rules is IInventoryModificationRules))
                issues.Add(new InventoryV3ValidationIssue(InventoryV3ContentValidationService.InvalidDefinition, InventoryV3IssueSeverity.Warning,
                    $"'{rules.name}' does not implement IInventoryModificationRules, so gems, runes and enchantments give nothing.", value));
            return new InventoryV3ValidationResult(issues);
        }

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() =>
                {
                    Field("modificationRules");
                    Field("enhancementProfile");
                    SerializedProperty profile = serializedObject.FindProperty("enhancementProfile");
                    if (Single && profile.objectReferenceValue == null)
                    {
                        var catalog = serializedObject.FindProperty("modificationRules").objectReferenceValue as InventoryModificationCatalog;
                        if (catalog != null && catalog.Enhancement != null)
                        {
                            using (new EditorGUI.DisabledScope(true))
                                EditorGUILayout.ObjectField(" ", catalog.Enhancement, typeof(InventoryEnhancementProfile), false);
                            Hint("From the Modification Catalog.");
                        }
                        else Hint("Empty: the Modification Catalog's enhancement profile.");
                    }
                });
                Group(() => Fields("salvageProfile", "repairProfile"));
                return;
            }
            Group(() => Fields("inventory", "recipeCatalog", "currencyAccount", "notifications"));
            Group(() => Fields("clockMode", "progressionProvider"));
        }

        protected override void DrawRuntime()
        {
            var workbench = (InventoryWorkbench)target;
            Readout("Queued work", workbench.HasQueuedWork ? "Yes" : "No");
            Readout("Station queues", workbench.Queues.Count());
            Readout("Clock", workbench.Clock.Now.ToString("0.0"));
        }
    }
}
