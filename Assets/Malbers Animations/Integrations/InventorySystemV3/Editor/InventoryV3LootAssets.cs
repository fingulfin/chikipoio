using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Builds the assets loot needs to work with no setup: the shipped loot bag, the rarity beacon textures and materials,
    /// the Legendary chime, and the Loot Settings in a Resources folder. Safe to run again: it repairs what's missing and
    /// keeps what you changed on the settings.
    /// </summary>
    public static class InventoryV3LootAssets
    {
        public static string Root => InventoryV3PackagePaths.Root;
        public static string ArtFolder => Root + "/Art/Loot";
        public static string BagPrefabPath => Root + "/Prefabs/Loot/Loot Bag.prefab";
        public static string SettingsPath => Root + "/Resources/" + InventoryLootSettings.ResourcePath + ".asset";
        public static string GlowTexturePath => ArtFolder + "/Loot_Glow.png";
        public static string BeamTexturePath => ArtFolder + "/Loot_Beam.png";
        public static string GlowMaterialPath => ArtFolder + "/LootGlow.mat";
        public static string BeamMaterialPath => ArtFolder + "/LootBeam.mat";
        public static string ChimePath => ArtFolder + "/LootLegendary.wav";
        public static string BagVisualPath => Root + "/Prefabs/Demo/Visuals/Loot Bag Visual.prefab";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Rebuild Loot Assets")]
        public static void RebuildMenu()
        {
            InventoryLootSettings settings = Ensure();
            Selection.activeObject = settings;
            Debug.Log("[Inventory V3] Loot assets are ready: " + SettingsPath);
        }

        /// <summary>Creates or repairs the loot assets and returns the shipped Loot Settings.</summary>
        public static InventoryLootSettings Ensure()
        {
            Directory.CreateDirectory(ArtFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(BagPrefabPath));
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));

            Texture2D glow = EnsureTexture(GlowTexturePath, GlowPixel);
            Texture2D beam = EnsureTexture(BeamTexturePath, BeamPixel);
            Material glowMaterial = EnsureMaterial(GlowMaterialPath, glow);
            Material beamMaterial = EnsureMaterial(BeamMaterialPath, beam);
            AudioClip chime = EnsureChime();
            InventoryLootBag bag = EnsureBagPrefab();

            var settings = AssetDatabase.LoadAssetAtPath<InventoryLootSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<InventoryLootSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            var so = new SerializedObject(settings);
            void SetIfEmpty(string property, Object value)
            {
                SerializedProperty field = so.FindProperty(property);
                if (field != null && field.objectReferenceValue == null) field.objectReferenceValue = value;
            }
            SetIfEmpty("lootBagPrefab", bag);
            SetIfEmpty("glowMaterial", glowMaterial);
            SetIfEmpty("beamMaterial", beamMaterial);
            SetIfEmpty("legendarySound", chime);
            FillWorldEffects(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        /// <summary>The shipped Loot Settings, or null before <see cref="Ensure"/> has run.</summary>
        public static InventoryLootSettings Settings => AssetDatabase.LoadAssetAtPath<InventoryLootSettings>(SettingsPath);

        // ─── Textures ──────────────────────────────────────────────────────────────────────────────────────────

        private static float GlowPixel(float u, float v)
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float r = Mathf.Sqrt(x * x + y * y);
            float soft = Mathf.Clamp01(1f - r);
            // A soft disc with a slightly brighter ring near its edge, like light pooling round the item.
            return Mathf.Clamp01(soft * soft * 0.85f + Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.12f, 2f)) * 0.35f * soft);
        }

        private static float BeamPixel(float u, float v)
        {
            float x = u * 2f - 1f;
            float core = Mathf.Exp(-x * x / 0.02f);
            float halo = Mathf.Exp(-x * x / 0.18f) * 0.45f;
            return Mathf.Clamp01(core + halo);
        }

        private static Texture2D EnsureTexture(string path, Func<float, float, float> alpha)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha((x + 0.5f) / size, (y + 0.5f) / size) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ─── Materials (additive, the particle shader the status effects use: no new shaders) ─────────────────

        private static Material EnsureMaterial(string path, Texture texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            if (created)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            }
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            // Alpha blended rather than additive, so the rarity colour still reads on light ground and in daylight.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            if (created) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        // ─── The Legendary chime: a short bell, written as a WAV so nothing needs importing from elsewhere ────

        private static AudioClip EnsureChime()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ChimePath);
            if (clip != null) return clip;
            const int rate = 44100;
            const float seconds = 1.4f;
            int count = (int)(rate * seconds);
            var samples = new short[count];
            float[] notes = { 783.99f, 1046.5f, 1318.51f, 1567.98f };
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float value = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float start = n * 0.07f;
                    if (t < start) continue;
                    float local = t - start;
                    float envelope = Mathf.Exp(-local * 3.2f) * Mathf.Clamp01(local * 400f);
                    float tone = Mathf.Sin(2f * Mathf.PI * notes[n] * local) + 0.35f * Mathf.Sin(2f * Mathf.PI * notes[n] * 2.76f * local) * Mathf.Exp(-local * 6f);
                    value += tone * envelope * 0.22f;
                }
                samples[i] = (short)(Mathf.Clamp(value, -1f, 1f) * short.MaxValue);
            }

            using (var stream = new FileStream(ChimePath, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + count * 2);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(count * 2);
                foreach (short sample in samples) writer.Write(sample);
            }
            AssetDatabase.ImportAsset(ChimePath);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(ChimePath);
        }

        // ─── The shipped bag ───────────────────────────────────────────────────────────────────────────────────

        private static InventoryLootBag EnsureBagPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<InventoryLootBag>(BagPrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("Loot Bag");
            try
            {
                int itemLayer = LayerMask.NameToLayer("Item");
                if (itemLayer >= 0) root.layer = itemLayer;
                var visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BagVisualPath);
                if (visualPrefab != null)
                {
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, root.transform);
                    visual.name = "Visual";
                    visual.transform.localPosition = Vector3.zero;
                }
                else
                {
                    GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Object.DestroyImmediate(capsule.GetComponent<Collider>());
                    capsule.name = "Visual";
                    capsule.transform.SetParent(root.transform, false);
                    capsule.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                    capsule.transform.localScale = new Vector3(0.55f, 0.3f, 0.55f);
                }

                var collider = root.AddComponent<CapsuleCollider>();
                collider.center = new Vector3(0f, 0.35f, 0f);
                collider.radius = 0.35f;
                collider.height = 0.8f;
                InventoryLootBag bag = root.AddComponent<InventoryLootBag>();
                var bagSo = new SerializedObject(bag);
                bagSo.FindProperty("despawnPolicy").enumValueIndex = (int)InventoryLootDespawnPolicy.Never;
                bagSo.FindProperty("destroyWhenEmpty").boolValue = true;
                bagSo.ApplyModifiedPropertiesWithoutUndo();
                var interactable = root.AddComponent<InventoryWorldInteractable>();
                interactable.Configure(InventoryInteractionKind.Loot, "Loot Bag", string.Empty, bag);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BagPrefabPath);
                return prefab.GetComponent<InventoryLootBag>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Fills the loot settings' empty world effect fields with the shipped effects.</summary>
        public static void FillWorldEffects(SerializedObject settings)
        {
            void SetIfEmpty(string property, string path)
            {
                SerializedProperty field = settings.FindProperty(property);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (field != null && field.objectReferenceValue == null && prefab != null) field.objectReferenceValue = prefab;
            }
            SetIfEmpty("pickupEffect", InventoryV3EffectPrefabs.BurstPath(InventoryV3EffectPrefabs.Pickup));
            SetIfEmpty("landingEffect", InventoryV3EffectPrefabs.BurstPath(InventoryV3EffectPrefabs.LootLand));
            SetIfEmpty("legendaryEffect", InventoryV3EffectPrefabs.BurstPath(InventoryV3EffectPrefabs.LegendaryDrop));
            SetIfEmpty("beaconGlints", InventoryV3EffectPrefabs.AuraPath(InventoryV3EffectPrefabs.BeaconGlints));
        }
    }
}
