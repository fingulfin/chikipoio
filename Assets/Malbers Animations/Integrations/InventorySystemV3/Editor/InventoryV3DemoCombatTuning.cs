using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Demo combat numbers and the Frostbite effects. Weapons carry their damage as base stats, so enhancement scales it;
    /// gems, runes, rune words, and enchantments add damage points; Frostbite chills the blade (particles) and slows
    /// what it hits. Idempotent: running it again changes nothing.
    /// </summary>
    public static class InventoryV3DemoCombatTuning
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        public static readonly string FrostAuraPath = InventoryV3EffectPrefabs.Folder + "/FrostAura.prefab";
        public static readonly string FrostHitPath = InventoryV3EffectPrefabs.Folder + "/FrostHitBurst.prefab";
        public const float WeaponBaseDamage = 10f;
        public static readonly string SuperItemCatalogPath = Root + "/Data/InventoryV3SuperItemCatalog.asset";
        public const string SwordSuperItemPath = "Assets/Malbers Animations/Animal Controller/Super Item/Super Items/Items/Sword (SI).prefab";
        public const string IronSwordId = "malbers.v3.demo.iron-sword";

        private static readonly string[] Weapons = { "IronSword", "HunterBow", "WoodcutterAxe" };
        private static readonly string EquipBonus = Root + "/Data/Actions/EquipDamageBonus.asset";
        private static readonly string UnequipBonus = Root + "/Data/Actions/UnequipDamageBonus.asset";

        // Damage points per source (critical chance and multiplier values are already on the right scale).
        private static readonly Dictionary<string, float> DamagePoints = new Dictionary<string, float>
        {
            { "Socketables/ChippedRubySocketable", 2f },
            { "Socketables/RubySocketable", 4f },
            { "Socketables/PerfectRubySocketable", 8f },
            { "Socketables/ElRuneSocketable", 1f },
            { "Socketables/TirRuneSocketable", 1f },
            { "RuneWords/SteelRuneWord", 3f },
            { "Enchantments/FrostbiteEnchantment", 5f },
            { "Profiles/InventoryV3EnhancementProfile", 1f }
        };

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Apply Demo Combat Tuning")]
        public static void ApplyFromMenu() => Debug.Log("[Inventory V3] " + Apply());

        public static string Apply()
        {
            int changed = 0;
            Object equip = AssetDatabase.LoadAssetAtPath<Object>(EquipBonus);
            Object unequip = AssetDatabase.LoadAssetAtPath<Object>(UnequipBonus);
            foreach (string weapon in Weapons)
            {
                var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Root}/Data/Items/{weapon}.asset");
                if (item == null) continue;
                var so = new SerializedObject(item);
                bool dirty = SetCombat(so.FindProperty("baseStats.combat"), InventoryCombatModifier.Damage, WeaponBaseDamage);
                dirty |= RemoveReference(so.FindProperty("equipActions"), equip);
                dirty |= RemoveReference(so.FindProperty("unequipActions"), unequip);
                if (dirty) { so.ApplyModifiedPropertiesWithoutUndo(); changed++; }
            }

            foreach (KeyValuePair<string, float> pair in DamagePoints)
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{Root}/Data/{pair.Key}.asset");
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                SerializedProperty block = so.FindProperty("stats.combat") ?? so.FindProperty("wordBonus.combat") ?? so.FindProperty("flatBonusPerLevel.combat");
                if (SetCombat(block, InventoryCombatModifier.Damage, pair.Value)) { so.ApplyModifiedPropertiesWithoutUndo(); changed++; }
            }

            // Frostbite: frost along the blade, and hits apply Chilled (40% slower for 2.5 s) through the status system.
            InventoryV3StatusEffectLibrary.EnsureLibrary();
            GameObject aura = InventoryV3EffectPrefabs.Aura(InventoryV3EffectPrefabs.Frost);
            InventoryStatusEffectDefinition chilled = InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Chilled);
            var frostbite = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>($"{Root}/Data/Enchantments/FrostbiteEnchantment.asset");
            if (frostbite != null && chilled != null)
            {
                const string description = "A permanent chill along the blade: +5 damage, and every hit leaves the target Chilled.";
                bool hasChill = frostbite.OnHitEffects.Count == 1 && frostbite.OnHitEffects[0]?.effect == chilled &&
                                Mathf.Approximately(frostbite.OnHitEffects[0].chance, 1f);
                if (frostbite.EquippedEffect != aura || !hasChill || frostbite.Description != description)
                {
                    frostbite.EditorSetEffects(aura, new[] { new InventoryStatusEffectApplication(chilled) });
                    var so = new SerializedObject(frostbite);
                    so.FindProperty("description").stringValue = description;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(frostbite);
                    changed++;
                }
            }

            // Every demo weapon is a Super Item; the Iron Sword uses the Malbers Sword Super Item (same sword model).
            if (EnsureSuperItemEntry(IronSwordId, SwordSuperItemPath)) changed++;

            AssetDatabase.SaveAssets();
            return $"demo combat tuning: {changed} assets updated.";
        }

        private static bool EnsureSuperItemEntry(string itemId, string prefabPath)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SuperItemCatalogPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var superItem = prefab != null ? prefab.GetComponent<MalbersAnimations.Items.SuperItem>() : null;
            if (catalog == null || superItem == null) return false;
            var so = new SerializedObject(catalog);
            SerializedProperty entries = so.FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("inventoryItemId").stringValue != itemId) continue;
                if (entry.FindPropertyRelative("superItemPrefab").objectReferenceValue == superItem) return false;
                entry.FindPropertyRelative("superItemPrefab").objectReferenceValue = superItem;
                so.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }

            entries.InsertArrayElementAtIndex(entries.arraySize);
            SerializedProperty added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            added.FindPropertyRelative("inventoryItemId").stringValue = itemId;
            added.FindPropertyRelative("superItemPrefab").objectReferenceValue = superItem;
            added.FindPropertyRelative("superItemId").objectReferenceValue = null;
            added.FindPropertyRelative("equipToHolsterFirst").boolValue = false;
            added.FindPropertyRelative("twoHanded").boolValue = false;
            added.FindPropertyRelative("equipPoint").objectReferenceValue = null;
            added.FindPropertyRelative("holster").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static bool SetCombat(SerializedProperty list, InventoryCombatModifier modifier, float value)
        {
            if (list == null || !list.isArray) return false;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("modifier").enumValueIndex != (int)modifier) continue;
                SerializedProperty amount = entry.FindPropertyRelative("value");
                if (Mathf.Approximately(amount.floatValue, value)) return false;
                amount.floatValue = value;
                return true;
            }

            list.InsertArrayElementAtIndex(list.arraySize);
            SerializedProperty added = list.GetArrayElementAtIndex(list.arraySize - 1);
            added.FindPropertyRelative("modifier").enumValueIndex = (int)modifier;
            added.FindPropertyRelative("value").floatValue = value;
            return true;
        }

        private static bool RemoveReference(SerializedProperty list, Object target)
        {
            if (list == null || target == null) return false;
            bool removed = false;
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue != target) continue;
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
                removed = true;
            }

            return removed;
        }
    }
}
