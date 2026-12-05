using System.Collections.Generic;
using MalbersAnimations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The demo's Spell Range (SE-D16): a rack with one pickup for each of the 20 spell enchantments (each already
    /// enchanted: walk up and take it), six practice dummies in a line to cast at, and a 4 m ledge with a ramp for Seismic.
    /// Built in the open scene with undo; never saved for you. Running it again only adds what is missing.
    /// </summary>
    public static class InventoryV3DemoSpellRange
    {
        public const string RootName = "Spell Range";
        public static readonly Vector3 Origin = new Vector3(0f, 0f, 20f);
        private const string DummyPrefabPath = "Assets/Malbers Animations/Common/Prefabs/Interactables/Dummy Bag.prefab";
        private static readonly string Items = InventoryV3QuestForgeThemeAssets.Root + "/Data/Items";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Add Spell Range", priority = 140)]
        private static void FromMenu()
        {
            string result = Apply();
            Debug.Log("[Inventory V3] Spell Range: " + result);
        }

        /// <summary>Adds the Spell Range to the open scene (what is missing). Returns what it did.</summary>
        public static string Apply()
        {
            if (EditorApplication.isPlaying) return "leave Play Mode first.";
            if (InventoryV3ShippedSpells.All().Count == 0) return "the shipped spell enchantments are missing: re-import Inventory V3.";
            var done = new List<string>();
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Add Spell Range");
                root.transform.position = Origin;
                done.Add("the area");
            }

            int dummies = 0;
            for (int i = 0; i < 6; i++)
                if (Dummy(root.transform, "Spell Target " + (i + 1), new Vector3(i % 2 == 0 ? -0.6f : 0.6f, 0f, 4f + i * 2f))) dummies++;
            if (dummies > 0) done.Add(dummies + " practice dummies");
            if (Ledge(root.transform)) done.Add("the Seismic ledge");
            int pickups = Rack(root.transform);
            if (pickups > 0) done.Add(pickups + " spell pickups");

            if (done.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return done.Count == 0 ? "already set up." : "added " + string.Join(", ", done) + ". Save the scene to keep it.";
        }

        // A practice dummy with 200 health that comes back after a while.
        private static bool Dummy(Transform root, string name, Vector3 local)
        {
            if (root.Find(name) != null) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
            if (prefab == null) return false;
            var dummy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(dummy, "Add " + name);
            dummy.name = name;
            dummy.transform.SetParent(root, false);
            dummy.transform.localPosition = local;
            dummy.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var stats = dummy.GetComponent<Stats>();
            if (stats != null)
            {
                var so = new SerializedObject(stats);
                for (int i = 0; i < stats.stats.Count; i++)
                {
                    if (stats.stats[i]?.ID == null || stats.stats[i].ID.name != "Health") continue;
                    string path = $"stats.Array.data[{i}]";
                    Constant(so, path + ".value", 200f);
                    Constant(so, path + ".maxValue", 200f);
                    Flag(so, path + ".DisableOnEmpty", false);
                    Flag(so, path + ".regenerate", true);
                    Constant(so, path + ".RegenRate", 100f);
                    Constant(so, path + ".RegenWaitTime", 6f);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return true;
        }

        // A 4 m block with a ramp up to it: walk up and jump off for Seismic (it casts from 3 m).
        private static bool Ledge(Transform root)
        {
            if (root.Find("Seismic Ledge") != null) return false;
            var ledge = new GameObject("Seismic Ledge");
            Undo.RegisterCreatedObjectUndo(ledge, "Add Seismic Ledge");
            ledge.transform.SetParent(root, false);
            ledge.transform.localPosition = new Vector3(8f, 0f, 6f);
            Material stone = AssetDatabase.LoadAssetAtPath<Material>(InventoryV3QuestForgeThemeAssets.Root + "/Data/Materials/SpellRangeStone.mat");
            if (stone == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                stone = new Material(shader) { name = "SpellRangeStone" };
                Color grey = new Color(0.5f, 0.52f, 0.58f);
                if (stone.HasProperty("_BaseColor")) stone.SetColor("_BaseColor", grey);
                if (stone.HasProperty("_Color")) stone.SetColor("_Color", grey);
                AssetDatabase.CreateAsset(stone, InventoryV3QuestForgeThemeAssets.Root + "/Data/Materials/SpellRangeStone.mat");
            }
            Block(ledge.transform, "Block", new Vector3(0f, 2f, 4f), new Vector3(4f, 4f, 4f), Quaternion.identity, stone);
            const float rise = 4f, length = 9f;
            float angle = Mathf.Asin(rise / length) * Mathf.Rad2Deg;
            float run = Mathf.Sqrt(length * length - rise * rise);
            Block(ledge.transform, "Ramp", new Vector3(0f, rise / 2f - 0.1f, 2f - run / 2f), new Vector3(2.5f, 0.3f, length), Quaternion.Euler(-angle, 0f, 0f), stone);
            return true;
        }

        private static void Block(Transform parent, string name, Vector3 local, Vector3 size, Quaternion rotation, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = local;
            block.transform.localRotation = rotation;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = material;
            block.isStatic = true;
        }

        // One pickup per spell enchantment, in two rows behind the start: melee spells on swords, arrow spells on the bow,
        // the rest on armour (sprinting and landing on the pauldron).
        private static int Rack(Transform root)
        {
            Transform rack = root.Find("Spell Rack");
            if (rack == null)
            {
                var group = new GameObject("Spell Rack");
                Undo.RegisterCreatedObjectUndo(group, "Add Spell Rack");
                group.transform.SetParent(root, false);
                group.transform.localPosition = new Vector3(0f, 0f, -3f);
                rack = group.transform;
            }
            InventoryItemDefinition sword = Item("IronSword"), bow = Item("HunterBow"), armour = Item("HunterArmour"), pauldron = Item("ScoutPauldron");
            int added = 0, index = 0;
            foreach (InventoryEnchantmentDefinition enchantment in InventoryV3ShippedSpells.All())
            {
                int slot = index++;
                InventoryEnchantmentSpell spell = enchantment.Spell;
                InventoryItemDefinition item = spell.NeedsMeleeWeapon ? sword : spell.NeedsRangedWeapon ? bow
                    : spell.when == InventorySpellWhen.WhileSprinting || spell.when == InventorySpellWhen.OnLand ? pauldron : armour;
                if (item == null || !enchantment.Accepts(item)) continue;
                string name = enchantment.DisplayName + " (" + item.DisplayName + ")";
                if (rack.Find(name) != null) continue;
                var options = new InventoryV3PeripheralOptions
                {
                    CustomName = name, Item = item, Quantity = 1,
                    Visual = item.WorldPrefab != null ? InventoryV3VisualMode.Prefab : InventoryV3VisualMode.Primitive, VisualPrefab = item.WorldPrefab
                };
                InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(InventoryV3PeripheralKind.ItemPickup, null, options);
                GameObject pickup = Selection.activeGameObject;
                if (!report.Succeeded || pickup == null || pickup.GetComponent<InventoryWorldItem>() == null) continue;
                pickup.transform.SetParent(rack, false);
                pickup.transform.localPosition = new Vector3(-4.5f + slot % 10, 0.5f, slot < 10 ? 0f : -1.5f);
                var so = new SerializedObject(pickup.GetComponent<InventoryWorldItem>());
                so.FindProperty("enchantment").objectReferenceValue = enchantment;
                so.ApplyModifiedProperties();
                added++;
            }
            return added;
        }

        private static InventoryItemDefinition Item(string file) => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Items}/{file}.asset");

        private static void Constant(SerializedObject so, string path, float value)
        {
            SerializedProperty constant = so.FindProperty(path + ".UseConstant");
            if (constant != null) constant.boolValue = true;
            SerializedProperty property = so.FindProperty(path + ".ConstantValue");
            if (property != null) property.floatValue = value;
        }

        private static void Flag(SerializedObject so, string path, bool value)
        {
            SerializedProperty constant = so.FindProperty(path + ".UseConstant");
            if (constant != null) constant.boolValue = true;
            SerializedProperty property = so.FindProperty(path + ".ConstantValue");
            if (property != null) property.boolValue = value;
        }
    }
}
