using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The shipped spell enchantments (Data/Enchantments, listed in the shipped modification catalog): the spells
    /// "Start from" copies and the demo's Spell Range lays out. Copying fills every field of the spell from the shipped
    /// one; nothing stays linked.
    /// </summary>
    public static class InventoryV3ShippedSpells
    {
        public const string IdPrefix = "malbers.v3.enchantment.";
        public static readonly string CatalogPath = InventoryV3QuestForgeThemeAssets.Root + "/Data/InventoryV3ModificationCatalog.asset";

        /// <summary>The shipped spell enchantments, in catalog order.</summary>
        public static List<InventoryEnchantmentDefinition> All()
        {
            var spells = new List<InventoryEnchantmentDefinition>();
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(CatalogPath);
            if (catalog == null) return spells;
            SerializedProperty list = new SerializedObject(catalog).FindProperty("enchantments");
            for (int i = 0; list != null && i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is InventoryEnchantmentDefinition enchantment &&
                    enchantment.EnchantmentId != null && enchantment.EnchantmentId.StartsWith(IdPrefix, System.StringComparison.Ordinal) &&
                    enchantment.Spell != null && enchantment.Spell.IsSet)
                    spells.Add(enchantment);
            return spells;
        }

        /// <summary>Fills <paramref name="spell"/> with a copy of <paramref name="from"/> (every field).</summary>
        public static void Copy(InventoryEnchantmentSpell from, InventoryEnchantmentSpell spell)
        {
            if (from == null || spell == null) return;
            Reset(spell);
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(from), spell);
        }

        /// <summary>Puts every field back to its default (the Blank start).</summary>
        public static void Reset(InventoryEnchantmentSpell spell)
        {
            if (spell == null) return;
            var blank = new InventoryEnchantmentSpell();
            foreach (FieldInfo field in typeof(InventoryEnchantmentSpell).GetFields())
            {
                object value = field.GetValue(blank);
                if (value is List<InventoryStatusEffectApplication>) value = new List<InventoryStatusEffectApplication>();
                field.SetValue(spell, value);
            }
        }
    }
}
