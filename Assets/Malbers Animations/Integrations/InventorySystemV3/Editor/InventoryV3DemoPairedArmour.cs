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
    /// The paired armour demo: Leather Boots (one item on both feet, with a little Chill resistance) and Leather Gloves (one
    /// item on both hands, +2 damage from a firmer grip). The boots wear Malbers' own Steve shoes in V3's leather; the
    /// gloves are a shell made from Steve's hands, saved as a V3 mesh. Both get white glyph icons, are sold by the Weapon
    /// Smith and can be forged at the workbench. Nothing under Animal Controller or Common is changed. Safe to run again.
    /// </summary>
    public static class InventoryV3DemoPairedArmour
    {
        private static readonly string Root = InventoryV3PackagePaths.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string EquipmentFolder = Root + "/Prefabs/Equipment";
        public static readonly string IconFolder = Root + "/Art/Icons";
        public static readonly string BootsPath = Data + "/Items/LeatherBoots.asset";
        public static readonly string GlovesPath = Data + "/Items/LeatherGloves.asset";
        public static readonly string BootsPrefabPath = EquipmentFolder + "/Leather Boots.prefab";
        public static readonly string GlovesPrefabPath = EquipmentFolder + "/Leather Gloves.prefab";
        public static readonly string GlovesMeshPath = Root + "/Art/Models/Leather Gloves Mesh.asset";
        public const string BootsId = "malbers.v3.demo.leather-boots";
        public const string GlovesId = "malbers.v3.demo.leather-gloves";
        private const string ShoesModelPath = "Assets/Malbers Animations/Animal Controller/Human/Model/Cloth/Steve_Shoes.fbx";
        private const string SteveModelPath = "Assets/Malbers Animations/Animal Controller/Human/Model/Steve_v2.fbx";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Apply Demo Paired Armour")]
        private static void FromMenu() => Debug.Log("[Inventory V3] " + ApplyData());

        private static InventoryItemDefinition Item(string file) => AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Data}/Items/{file}.asset");

        public static string ApplyData()
        {
            var report = new List<string>();
            Material leather = AssetDatabase.LoadAssetAtPath<Material>(Data + "/Materials/LootLeather.mat");
            Sprite bootsIcon = EnsureIcon("LeatherBoots", BootsGlyph, report);
            Sprite glovesIcon = EnsureIcon("LeatherGloves", GlovesGlyph, report);
            GameObject bootsPrefab = EnsureBootsPrefab(leather, report);
            GameObject glovesPrefab = EnsureGlovesPrefab(leather, report);

            var chilled = AssetDatabase.LoadAssetAtPath<InventoryStatusEffectDefinition>(Data + "/StatusEffects/Chilled.asset");
            InventoryItemDefinition boots = EnsureItem(BootsPath, BootsId, "Leather Boots", "Oiled leather. Keeps the cold out.",
                "boots", bootsIcon, bootsPrefab, 1.2f, 90, 35, 120, new InventoryStatBlock(), report);
            if (boots != null && chilled != null && boots.StatusResistances.Count == 0)
            {
                var serialized = new SerializedObject(boots);
                SerializedProperty resist = serialized.FindProperty("statusResistances");
                resist.InsertArrayElementAtIndex(0);
                resist.GetArrayElementAtIndex(0).FindPropertyRelative("effect").objectReferenceValue = chilled;
                resist.GetArrayElementAtIndex(0).FindPropertyRelative("tag").stringValue = string.Empty;
                resist.GetArrayElementAtIndex(0).FindPropertyRelative("percent").floatValue = 15f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(boots);
            }
            InventoryItemDefinition gloves = EnsureItem(GlovesPath, GlovesId, "Leather Gloves", "Soft leather. A firmer grip hits harder.",
                "gloves", glovesIcon, glovesPrefab, 0.5f, 60, 22, 80,
                new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, 2f) }), report);

            AddToCatalog(boots, gloves, report);
            AddToSmith(boots, 90, report);
            AddToSmith(gloves, 60, report);
            EnsureRecipe(boots, "ForgeLeatherBootsRecipe", "malbers.v3.demo.recipe.forge-leather-boots", "Leather Boots",
                "Stitched from hide with iron buckles. Makes one pair.", 2, report);
            EnsureRecipe(gloves, "ForgeLeatherGlovesRecipe", "malbers.v3.demo.recipe.forge-leather-gloves", "Leather Gloves",
                "Stitched from hide. Makes one pair.", 1, report);
            AssetDatabase.SaveAssets();
            return "Demo paired armour: " + (report.Count > 0 ? string.Join(", ", report) : "already up to date") + ".";
        }

        // ─── Items ──────────────────────────────────────────────────────────────────────────────────────────────

        private static InventoryItemDefinition EnsureItem(string path, string id, string name, string description, string preset,
            Sprite icon, GameObject prefab, float weight, int buy, int sell, int durability, InventoryStatBlock stats, List<string> report)
        {
            var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            if (item != null) return item;
            InventoryV3ArmourPairs.Preset pair = InventoryV3ArmourPairs.Presets.First(value => value.Id == preset);
            InventoryEquipmentSlotDefinition slot = InventoryV3ArmourPairs.FindSlot(pair.Slot);
            if (slot == null) return null;
            item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, name, description, icon, InventoryItemCategory.Armour, InventoryItemRarity.Uncommon,
                false, 1, weight, false, true, string.Empty, InventoryEquipmentSlot.None, true, true, buy, sell, durability, true,
                null, prefab, null, slot, null, "PROTECTIVE GEAR");
            item.EditorSetWorkbenchRules(0, 1, true, 5, true, true, stats);
            if (!InventoryV3ArmourPairs.Apply(item, pair, out string problem)) Debug.LogWarning("[Inventory V3] " + problem);
            AssetDatabase.CreateAsset(item, path);
            report.Add(name);
            return item;
        }

        private static void AddToCatalog(InventoryItemDefinition boots, InventoryItemDefinition gloves, List<string> report)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            if (catalog == null) return;
            var items = catalog.Items.Where(value => value != null).ToList();
            bool changed = false;
            foreach (InventoryItemDefinition item in new[] { boots, gloves })
                if (item != null && !items.Contains(item)) { items.Add(item); changed = true; }
            if (!changed) return;
            catalog.EditorSetItems(items);
            EditorUtility.SetDirty(catalog);
            report.Add("listed in the demo catalog");
        }

        private static void AddToSmith(InventoryItemDefinition item, int price, List<string> report)
        {
            var smith = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(Data + "/Vendors/WeaponSmith.asset");
            var gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Data + "/Currencies/Gold.asset");
            if (smith == null || item == null || gold == null || smith.Stock.Any(entry => entry != null && entry.Item == item)) return;
            var stock = smith.Stock.Where(entry => entry != null).ToList();
            stock.Add(new InventoryVendorEntryDefinition(item, 3, InventoryCurrencyRequirementMode.Any,
                new[] { new InventoryCurrencyPrice(gold, price) }));
            smith.EditorSetData(smith.VendorId, smith.DisplayName, stock);
            EditorUtility.SetDirty(smith);
            report.Add($"the Weapon Smith sells {item.DisplayName}");
        }

        private static void EnsureRecipe(InventoryItemDefinition output, string file, string id, string name, string description,
            int hides, List<string> report)
        {
            string path = $"{Data}/Recipes/{file}.asset";
            if (output == null) return;
            var recipe = AssetDatabase.LoadAssetAtPath<InventoryRecipeDefinition>(path);
            if (recipe != null)
            {
                // Already made: only make sure the workbench still lists it (the demo configurator rewrites the catalog).
                if (ListAtWorkbench(recipe)) report.Add($"the {name} recipe re-listed at the workbench");
                return;
            }
            if (!AssetDatabase.CopyAsset(Data + "/Recipes/ForgeScoutPauldronRecipe.asset", path)) return;
            recipe = AssetDatabase.LoadAssetAtPath<InventoryRecipeDefinition>(path);
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("recipeId").stringValue = id;
            serialized.FindProperty("displayName").stringValue = name;
            serialized.FindProperty("description").stringValue = description;
            serialized.FindProperty("output").objectReferenceValue = output;
            SerializedProperty perfect = serialized.FindProperty("perfectOutput");
            if (perfect != null) perfect.objectReferenceValue = output;
            // Hide (raw meat stands in for it in the demo) and an iron buckle.
            SerializedProperty ingredients = serialized.FindProperty("ingredients");
            ingredients.ClearArray();
            AddIngredient(ingredients, Item("RawMeat"), hides);
            AddIngredient(ingredients, Item("IronOre"), 1);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ListAtWorkbench(recipe);
            report.Add($"a {name} recipe at the workbench");
        }

        // Adds the recipe to the workbench catalog when it is missing. True when it had to be added.
        private static bool ListAtWorkbench(InventoryRecipeDefinition recipe)
        {
            var recipes = AssetDatabase.LoadAssetAtPath<InventoryRecipeCatalog>(Data + "/InventoryV3WorkbenchRecipeCatalog.asset");
            if (recipes == null || recipe == null) return false;
            var list = new SerializedObject(recipes);
            SerializedProperty rows = list.FindProperty("recipes");
            if (rows == null) return false;
            for (int i = 0; i < rows.arraySize; i++)
                if (rows.GetArrayElementAtIndex(i).objectReferenceValue == recipe) return false;
            rows.InsertArrayElementAtIndex(rows.arraySize);
            rows.GetArrayElementAtIndex(rows.arraySize - 1).objectReferenceValue = recipe;
            list.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void AddIngredient(SerializedProperty ingredients, InventoryItemDefinition item, int quantity)
        {
            if (item == null) return;
            int index = ingredients.arraySize;
            ingredients.InsertArrayElementAtIndex(index);
            SerializedProperty row = ingredients.GetArrayElementAtIndex(index);
            row.FindPropertyRelative("item").objectReferenceValue = item;
            row.FindPropertyRelative("quantity").intValue = quantity;
        }

        // ─── Visuals ────────────────────────────────────────────────────────────────────────────────────────────

        // Malbers' Steve shoes: one skinned mesh over both feet, in V3's leather. A variant of the model, so the FBX is untouched.
        private static GameObject EnsureBootsPrefab(Material leather, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BootsPrefabPath);
            if (existing != null) return existing;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ShoesModelPath);
            if (model == null) return null;
            InventoryV3Ammo.EnsureFolder(EquipmentFolder);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = "Leather Boots";
                foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (leather != null) renderer.sharedMaterial = leather;
                    renderer.updateWhenOffscreen = true;
                }
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, BootsPrefabPath, out bool success);
                if (success) report.Add("boots mesh (Steve's shoes)");
                return success ? saved : null;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // A glove shell: the triangles of Steve's body skinned mostly to the hands and fingers, pushed out a few millimetres,
        // with the same bones. The prefab carries empty transforms named like Steve's bones; equipping rebinds them by name.
        private static GameObject EnsureGlovesPrefab(Material leather, List<string> report)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(GlovesPrefabPath);
            if (existing != null) return existing;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(SteveModelPath);
            SkinnedMeshRenderer body = model != null
                ? model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(renderer => renderer.name == "Steve_Body")
                : null;
            if (body == null || body.sharedMesh == null) return null;

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(GlovesMeshPath);
            if (mesh == null)
            {
                mesh = BuildGloveMesh(body);
                if (mesh == null) return null;
                AssetDatabase.CreateAsset(mesh, GlovesMeshPath);
                report.Add("gloves mesh (from Steve's hands)");
            }

            InventoryV3Ammo.EnsureFolder(EquipmentFolder);
            var root = new GameObject("Leather Gloves");
            try
            {
                var bones = new Transform[body.bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i] = new GameObject(body.bones[i] != null ? body.bones[i].name : "Bone " + i).transform;
                    bones[i].SetParent(root.transform, false);
                }
                var renderer = root.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.sharedMaterial = leather;
                renderer.bones = bones;
                Transform hand = bones.FirstOrDefault(bone => bone.name == "R_L Hand");
                renderer.rootBone = hand != null ? hand : bones[0];
                renderer.updateWhenOffscreen = true;
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, GlovesPrefabPath, out bool success);
                return success ? saved : null;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The glove shell for a body: hand-weighted triangles, inflated along their normals.</summary>
        public static Mesh BuildGloveMesh(SkinnedMeshRenderer body, float minimumHandWeight = 0.45f, float inflate = 0.006f)
        {
            Mesh source = body.sharedMesh;
            var handBones = new HashSet<int>();
            for (int i = 0; i < body.bones.Length; i++)
            {
                string name = body.bones[i] != null ? body.bones[i].name : string.Empty;
                if (name.EndsWith(" Hand") || name.Contains("Finger")) handBones.Add(i);
            }
            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector2[] uvs = source.uv;
            BoneWeight[] weights = source.boneWeights;
            var handWeight = new float[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                BoneWeight w = weights[v];
                float sum = 0f;
                if (handBones.Contains(w.boneIndex0)) sum += w.weight0;
                if (handBones.Contains(w.boneIndex1)) sum += w.weight1;
                if (handBones.Contains(w.boneIndex2)) sum += w.weight2;
                if (handBones.Contains(w.boneIndex3)) sum += w.weight3;
                handWeight[v] = sum;
            }

            int[] triangles = source.triangles;
            var remap = new Dictionary<int, int>();
            var newVertices = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newUvs = new List<Vector2>();
            var newWeights = new List<BoneWeight>();
            var newTriangles = new List<int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (Mathf.Min(handWeight[a], Mathf.Min(handWeight[b], handWeight[c])) < minimumHandWeight) continue;
                foreach (int index in new[] { a, b, c })
                {
                    if (!remap.TryGetValue(index, out int mapped))
                    {
                        mapped = newVertices.Count;
                        remap[index] = mapped;
                        Vector3 normal = normals.Length > index ? normals[index] : Vector3.zero;
                        newVertices.Add(vertices[index] + normal * inflate);
                        newNormals.Add(normal);
                        newUvs.Add(uvs.Length > index ? uvs[index] : Vector2.zero);
                        newWeights.Add(weights[index]);
                    }
                    newTriangles.Add(mapped);
                }
            }
            if (newTriangles.Count == 0) return null;
            var mesh = new Mesh { name = "Leather Gloves Mesh" };
            mesh.SetVertices(newVertices);
            mesh.SetNormals(newNormals);
            mesh.SetUVs(0, newUvs);
            mesh.boneWeights = newWeights.ToArray();
            mesh.bindposes = source.bindposes;
            mesh.SetTriangles(newTriangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ─── Icons (white glyphs, like the shipped weapon icons) ────────────────────────────────────────────────

        private const int IconSize = 256;

        private static Sprite EnsureIcon(string file, Func<float, float, bool> glyph, List<string> report)
        {
            string path = $"{IconFolder}/{file}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[IconSize * IconSize];
            const int samples = 4;
            for (int y = 0; y < IconSize; y++)
            for (int x = 0; x < IconSize; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                for (int sx = 0; sx < samples; sx++)
                    if (glyph((x + (sx + 0.5f) / samples) / IconSize, (y + (sy + 0.5f) / samples) / IconSize)) inside++;
                pixels[y * IconSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(inside * 255f / (samples * samples)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            report.Add(file + " icon");
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // Two boots, the back one offset up and right, with a gap where they overlap; each has a sole and a cuff line.
        private static readonly Vector2[] Boot =
        {
            new Vector2(0.14f, 0.86f), new Vector2(0.40f, 0.86f), new Vector2(0.40f, 0.44f), new Vector2(0.60f, 0.35f),
            new Vector2(0.69f, 0.26f), new Vector2(0.69f, 0.10f), new Vector2(0.14f, 0.10f)
        };

        public static bool BootsGlyph(float u, float v)
        {
            if (InBoot(u, v, 0f, 0f)) return true;
            // The back boot, cut away around the front one.
            return InBoot(u, v, 0.18f, 0.06f) && !InBoot(u, v, 0f, 0f) && DistanceToBoot(u, v) > 0.035f;
        }

        private static bool InBoot(float u, float v, float dx, float dy)
        {
            float x = u - dx, y = v - dy;
            if (!Inside(Boot, x, y)) return false;
            bool sole = y > 0.17f && y < 0.195f;
            bool cuff = y > 0.75f && y < 0.775f;
            return !sole && !cuff;
        }

        private static float DistanceToBoot(float u, float v)
        {
            if (Inside(Boot, u, v)) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < Boot.Length; i++)
                best = Mathf.Min(best, Segment(u, v, Boot[i], Boot[(i + 1) % Boot.Length]));
            return best;
        }

        // Two gloves, mirrored: a palm with a cuff, four fingers and a thumb each.
        public static bool GlovesGlyph(float u, float v) => Glove(u, v) || Glove(1f - u, v);

        private static bool Glove(float u, float v)
        {
            const float left = 0.08f, right = 0.34f, radius = 0.034f;
            bool cuff = u >= left && u <= right && v >= 0.10f && v <= 0.21f;
            bool palm = u >= left && u <= right && v >= 0.235f && v <= 0.54f;
            bool fingers =
                Segment(u, v, new Vector2(0.115f, 0.52f), new Vector2(0.115f, 0.74f)) <= radius ||
                Segment(u, v, new Vector2(0.18f, 0.52f), new Vector2(0.18f, 0.84f)) <= radius ||
                Segment(u, v, new Vector2(0.245f, 0.52f), new Vector2(0.245f, 0.80f)) <= radius ||
                Segment(u, v, new Vector2(0.305f, 0.52f), new Vector2(0.305f, 0.70f)) <= radius;
            bool thumb = Segment(u, v, new Vector2(0.33f, 0.36f), new Vector2(0.43f, 0.52f)) <= radius + 0.004f;
            return cuff || palm || fingers || thumb;
        }

        private static bool Inside(Vector2[] polygon, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if ((polygon[i].y > y) != (polygon[j].y > y) &&
                    x < (polygon[j].x - polygon[i].x) * (y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        private static float Segment(float x, float y, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a, p = new Vector2(x, y);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + t * ab);
        }
    }
}
