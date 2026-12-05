using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Armour that covers two slots: the Create card presets (Pair of boots, gloves, greaves, bracers, pauldrons), finding
    /// the slot assets they need, and the health-check helpers that spot a left/right pair of single items and merge them
    /// into one pair item (the originals are left alone).
    /// </summary>
    public static class InventoryV3ArmourPairs
    {
        /// <summary>One Create preset: the slot the item is worn in and the slot it also covers.</summary>
        public readonly struct Preset
        {
            public Preset(string id, string label, string slot, string alsoCovers, string noun)
            {
                Id = id;
                Label = label;
                Slot = slot;
                AlsoCovers = alsoCovers;
                Noun = noun;
            }

            public string Id { get; }
            public string Label { get; }
            public string Slot { get; }
            public string AlsoCovers { get; }
            /// <summary>What a pair of this kind is usually called, for names: "Boots".</summary>
            public string Noun { get; }
            public bool IsPair => !string.IsNullOrEmpty(AlsoCovers);
        }

        public static readonly IReadOnlyList<Preset> Presets = new[]
        {
            new Preset("single", "Single piece", null, null, null),
            new Preset("boots", "Pair of boots", "left-foot", "right-foot", "Boots"),
            new Preset("gloves", "Pair of gloves", "left-hand", "right-hand", "Gloves"),
            new Preset("greaves", "Greaves", "left-lower-leg", "right-lower-leg", "Greaves"),
            new Preset("bracers", "Bracers", "left-lower-arm", "right-lower-arm", "Bracers"),
            new Preset("pauldrons", "Pauldrons", "left-shoulder", "right-shoulder", "Pauldrons"),
        };

        /// <summary>The preset an item matches now, or the single-piece preset.</summary>
        public static Preset Match(InventoryItemDefinition item)
        {
            if (item != null && item.IsMultiSlot)
                foreach (Preset preset in Presets)
                    if (preset.IsPair && item.EquipmentSlotId == preset.Slot && item.AlsoCoversSlot(preset.AlsoCovers)) return preset;
            return Presets[0];
        }

        /// <summary>
        /// Sets Slot and Also covers from a preset on an item (or a Create draft). Single piece clears Also covers and
        /// leaves the slot as it is. Returns false when a slot asset the preset needs can't be found.
        /// </summary>
        public static bool Apply(InventoryItemDefinition item, Preset preset, out string problem)
        {
            problem = null;
            if (item == null) { problem = "No item."; return false; }
            var serialized = new SerializedObject(item);
            SerializedProperty also = serialized.FindProperty("alsoCovers");
            if (!preset.IsPair)
            {
                also.ClearArray();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }
            InventoryEquipmentSlotDefinition main = FindSlot(preset.Slot);
            InventoryEquipmentSlotDefinition other = FindSlot(preset.AlsoCovers);
            if (main == null || other == null)
            {
                problem = $"The {(main == null ? preset.Slot : preset.AlsoCovers)} slot isn't in this project. Add it in Settings → Equipment slot.";
                return false;
            }
            serialized.FindProperty("equipmentSlotDefinition").objectReferenceValue = main;
            serialized.FindProperty("equipmentSlot").enumValueIndex = (int)InventoryEquipmentSlot.None;
            also.ClearArray();
            also.InsertArrayElementAtIndex(0);
            also.GetArrayElementAtIndex(0).objectReferenceValue = other;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// The slot asset for an id: the open scene's equipment profile first, then the profile shipped with V3, then any
        /// slot asset in the project.
        /// </summary>
        public static InventoryEquipmentSlotDefinition FindSlot(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId)) return null;
            foreach (InventoryLoadoutController loadout in Object.FindObjectsByType<InventoryLoadoutController>(FindObjectsInactive.Include))
            {
                InventoryEquipmentSlotDefinition found = loadout.EquipmentProfile != null ? loadout.EquipmentProfile.Find(slotId) : null;
                if (found != null) return found;
            }
            InventoryEquipmentSlotDefinition fallback = null;
            foreach (string guid in AssetDatabase.FindAssets("t:InventoryEquipmentSlotDefinition"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var slot = AssetDatabase.LoadAssetAtPath<InventoryEquipmentSlotDefinition>(path);
                if (slot == null || slot.SlotId != slotId) continue;
                if (path.Contains("/InventorySystemV3/Data/Equipment/")) return slot;
                if (fallback == null) fallback = slot;
            }
            return fallback;
        }

        // ─── Health checks ──────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// What is wrong with an item's Also covers list, or null: a weapon slot, its own slot, a slot listed twice, a slot
        /// that is not an armour slot, or one missing from the profile.
        /// </summary>
        public static string CoverageProblem(InventoryItemDefinition item, InventoryEquipmentProfile profile)
        {
            if (item == null || item.AlsoCovers.Count == 0) return null;
            if (!item.IsEquippable) return "it covers more slots but has no slot of its own";
            var seen = new HashSet<string>();
            foreach (InventoryEquipmentSlotDefinition slot in item.AlsoCovers)
            {
                if (slot == null) return "its Also covers list has an empty entry";
                if (slot.SlotId == item.EquipmentSlotId) return $"it lists its own slot ({slot.DisplayName}) under Also covers";
                if (!seen.Add(slot.SlotId)) return $"it lists {slot.DisplayName} twice";
                if (slot.LegacySlot == InventoryEquipmentSlot.MainHand || slot.LegacySlot == InventoryEquipmentSlot.OffHand ||
                    slot.PresentationMode == InventoryEquipmentPresentationMode.WeaponManager || !slot.ArmourSlot)
                    return $"{slot.DisplayName} is a weapon slot; pairs cover armour slots only (two-handed weapons use Two Handed)";
                if (profile != null && profile.Find(slot.SlotId) == null) return $"{slot.DisplayName} isn't in the equipment profile";
            }
            InventoryEquipmentSlotDefinition own = item.EquipmentSlotDefinition;
            if (own != null && (!own.ArmourSlot || own.PresentationMode == InventoryEquipmentPresentationMode.WeaponManager))
                return $"its own slot, {own.DisplayName}, is a weapon slot; pairs cover armour slots only";
            if (item.TwoHanded) return "it is two-handed and also covers more slots; use one or the other";
            return null;
        }

        /// <summary>A left single and a right single that look like one pair: mirrored slots and matching names.</summary>
        public readonly struct MirroredPair
        {
            public MirroredPair(InventoryItemDefinition left, InventoryItemDefinition right, string name)
            {
                Left = left;
                Right = right;
                Name = name;
            }

            public InventoryItemDefinition Left { get; }
            public InventoryItemDefinition Right { get; }
            /// <summary>The name the merged pair would get, for example "Iron Boots".</summary>
            public string Name { get; }
        }

        /// <summary>
        /// Left/right single items that match: one worn in a left-X slot, one in right-X, and the same name once "Left"/"L"
        /// and "Right"/"R" are taken out. Items that are already pairs, or are already merged into a pair, are skipped.
        /// </summary>
        public static List<MirroredPair> FindMirroredPairs(IEnumerable<InventoryItemDefinition> items)
        {
            var list = (items ?? Array.Empty<InventoryItemDefinition>()).Where(item => item != null && item.IsEquippable && !item.IsMultiSlot).ToList();
            var result = new List<MirroredPair>();
            foreach (InventoryItemDefinition left in list.Where(item => item.EquipmentSlotId.StartsWith("left-")))
            {
                string part = left.EquipmentSlotId.Substring(5);
                string leftBase = BaseName(left.DisplayName, "left", "l");
                if (leftBase == null) continue;
                foreach (InventoryItemDefinition right in list.Where(item => item.EquipmentSlotId == "right-" + part))
                {
                    string rightBase = BaseName(right.DisplayName, "right", "r");
                    if (rightBase == null || !string.Equals(leftBase, rightBase, StringComparison.OrdinalIgnoreCase)) continue;
                    result.Add(new MirroredPair(left, right, PairName(leftBase, part)));
                }
            }
            return result;
        }

        // "Left Boot" → "boot", "Boot_L" → "boot", "Iron Boot (Right)" → "iron boot"; null when the name has no side word.
        private static string BaseName(string name, string sideWord, string sideLetter)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string[] tokens = System.Text.RegularExpressions.Regex.Split(name.Trim().ToLowerInvariant(), "[\\s_\\-()\\[\\]]+")
                .Where(token => token.Length > 0).ToArray();
            int side = Array.FindIndex(tokens, token => token == sideWord || token == sideLetter);
            if (side < 0 || tokens.Length < 2) return null;
            return string.Join(" ", tokens.Where((token, index) => index != side));
        }

        private static string PairName(string baseName, string part)
        {
            string title = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(baseName);
            // "Iron Boot" → "Iron Boots"; names already plural stay as they are.
            return title.EndsWith("s") ? title : title + "s";
        }

        /// <summary>
        /// Makes a new pair item from a matching left and right single: a copy of the left one, worn in its slot and also
        /// covering the right one's, using the left mesh for the left side and the right mesh for the right side. The
        /// originals are not changed, so saves and shops that use them keep working. Returns the new item.
        /// </summary>
        public static InventoryItemDefinition Merge(MirroredPair pair)
        {
            if (pair.Left == null || pair.Right == null) return null;
            string leftPath = AssetDatabase.GetAssetPath(pair.Left);
            string folder = string.IsNullOrEmpty(leftPath) ? "Assets" : Path.GetDirectoryName(leftPath).Replace('\\', '/');
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + InventoryV3ContentTypes.FileName(pair.Name) + ".asset");
            InventoryItemDefinition merged = Object.Instantiate(pair.Left);
            merged.name = Path.GetFileNameWithoutExtension(path);
            var serialized = new SerializedObject(merged);
            serialized.FindProperty("itemId").stringValue = Guid.NewGuid().ToString("N");
            serialized.FindProperty("displayName").stringValue = pair.Name;
            serialized.FindProperty("weight").floatValue = pair.Left.Weight + pair.Right.Weight;
            serialized.FindProperty("buyPriceGold").intValue = pair.Left.BuyPriceGold + pair.Right.BuyPriceGold;
            serialized.FindProperty("sellPriceGold").intValue = pair.Left.SellPriceGold + pair.Right.SellPriceGold;
            SerializedProperty also = serialized.FindProperty("alsoCovers");
            also.ClearArray();
            also.InsertArrayElementAtIndex(0);
            also.GetArrayElementAtIndex(0).objectReferenceValue = pair.Right.EquipmentSlotDefinition;
            SerializedProperty sides = serialized.FindProperty("sideVisuals");
            sides.ClearArray();
            if (pair.Left.EquipmentPrefab != null || pair.Right.EquipmentPrefab != null)
            {
                AddSide(sides, pair.Left.EquipmentSlotDefinition, pair.Left.EquipmentPrefab);
                AddSide(sides, pair.Right.EquipmentSlotDefinition, pair.Right.EquipmentPrefab);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(merged, path);
            InventoryV3ContentRegistrations.AddToCatalogs(merged, pair.Left);
            AssetDatabase.SaveAssets();
            return merged;
        }

        private static void AddSide(SerializedProperty sides, InventoryEquipmentSlotDefinition slot, GameObject prefab)
        {
            if (slot == null || prefab == null) return;
            int index = sides.arraySize;
            sides.InsertArrayElementAtIndex(index);
            SerializedProperty side = sides.GetArrayElementAtIndex(index);
            side.FindPropertyRelative("slot").objectReferenceValue = slot;
            side.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        }

        /// <summary>True for an item on the legacy Feet slot type that covers only the right foot.</summary>
        public static bool IsLegacyFeetSingle(InventoryItemDefinition item, InventoryEquipmentProfile profile) =>
            item != null && item.EquipmentSlotDefinition == null && item.EquipmentSlot == InventoryEquipmentSlot.Feet && !item.IsMultiSlot &&
            (profile == null || profile.Find("left-foot") != null && profile.Find("right-foot") != null);

        /// <summary>Makes a legacy Feet item a pair of boots: Slot Left Foot, also covers Right Foot.</summary>
        public static bool MakeBoots(InventoryItemDefinition item, out string problem)
        {
            Undo.RecordObject(item, "Make a pair of boots");
            bool ok = Apply(item, Presets.First(preset => preset.Id == "boots"), out problem);
            if (ok) EditorUtility.SetDirty(item);
            return ok;
        }
    }
}
