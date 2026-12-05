using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The shipped status effects: one asset per preset (with icon and visuals), the catalog saves use, and the map from
    /// damage types to Malbers Elements. Also the Create menu that makes a finished effect from a preset in one click.
    /// Idempotent: existing effects keep their tuned values; only missing pieces are filled in.
    /// </summary>
    public static class InventoryV3StatusEffectLibrary
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        public static readonly string Folder = Root + "/Data/StatusEffects";
        public static readonly string CatalogPath = Folder + "/InventoryV3 Status Effects.asset";
        public static readonly string IconFolder = Root + "/UI/StatusEffects";
        public static readonly string DamageMapPath = Root + "/Integrations/Malbers/Resources/" + MalbersDamageTypeMap.ResourceName + ".asset";
        private const string ElementFolder = "Assets/Malbers Animations/Common/Assets/Stats/Stats Element";
        private static readonly string[] DamageTypes = { "Ice", "Fire", "Poison", "Electric", "Nature", "Water", "Air", "Rock", "Magic" };

        public static string EffectPath(InventoryStatusEffectPreset preset) => $"{Folder}/{InventoryStatusEffectPresets.DisplayName(preset)}.asset";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Status Effects/Create Or Repair Effect Library")]
        private static void EnsureFromMenu() => Debug.Log("[Inventory V3] " + EnsureLibrary());

        /// <summary>Creates or repairs every shipped effect, the catalog, and the damage type map. Returns a summary.</summary>
        public static string EnsureLibrary()
        {
            ImportIcons();
            Directory.CreateDirectory(Folder);
            int created = 0, repaired = 0;
            var effects = new List<InventoryStatusEffectDefinition>();
            foreach (InventoryStatusEffectPreset preset in (InventoryStatusEffectPreset[])Enum.GetValues(typeof(InventoryStatusEffectPreset)))
            {
                string path = EffectPath(preset);
                var effect = AssetDatabase.LoadAssetAtPath<InventoryStatusEffectDefinition>(path);
                if (effect == null)
                {
                    effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
                    InventoryStatusEffectPresets.Apply(effect, preset);
                    AssetDatabase.CreateAsset(effect, path);
                    created++;
                }
                if (FillLook(effect, preset)) repaired++;
                if (SyncTags(effect, preset)) repaired++;
                effects.Add(effect);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<InventoryStatusEffectCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<InventoryStatusEffectCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            List<InventoryStatusEffectDefinition> listed = catalog.Effects.Where(value => value != null).ToList();
            foreach (InventoryStatusEffectDefinition effect in effects) if (!listed.Contains(effect)) listed.Add(effect);
            catalog.SetEffects(listed);
            EditorUtility.SetDirty(catalog);

            EnsureDamageTypeMap();
            AssetDatabase.SaveAssets();
            return $"status effect library: {created} created, {repaired} given icons or visuals, {catalog.Effects.Count} in the catalog.";
        }

        public static InventoryStatusEffectDefinition Get(InventoryStatusEffectPreset preset) =>
            AssetDatabase.LoadAssetAtPath<InventoryStatusEffectDefinition>(EffectPath(preset));

        public static InventoryStatusEffectCatalog Catalog => AssetDatabase.LoadAssetAtPath<InventoryStatusEffectCatalog>(CatalogPath);

        /// <summary>
        /// Gives an effect its preset's icon and particles. Empty slots are filled, and particles the library made (in
        /// Prefabs/Effects) follow the library's current choice; particles you picked yourself are kept. Returns true when
        /// anything changed.
        /// </summary>
        public static bool FillLook(InventoryStatusEffectDefinition effect, InventoryStatusEffectPreset preset)
        {
            if (effect == null) return false;
            Sprite icon = effect.Icon != null ? effect.Icon : Icon(preset);
            Looks(preset, out GameObject whileActive, out GameObject whenApplied);
            GameObject active = Mine(effect.ActiveEffect) ? whileActive : effect.ActiveEffect;
            GameObject applied = Mine(effect.AppliedEffect) ? whenApplied : effect.AppliedEffect;
            if (icon == effect.Icon && active == effect.ActiveEffect && applied == effect.AppliedEffect) return false;
            effect.SetVisuals(icon, active, applied);
            EditorUtility.SetDirty(effect);
            return true;
        }

        /// <summary>
        /// Adds tags a preset gained in a later version (Control on Frozen, Stunned, Petrified, Slowed and Dizzy) to the shipped
        /// effect. Only adds; tags you added or removed for other reasons are kept, and tuned values are never touched.
        /// </summary>
        public static bool SyncTags(InventoryStatusEffectDefinition effect, InventoryStatusEffectPreset preset)
        {
            if (effect == null || effect.EffectId != InventoryStatusEffectPresets.Id(preset)) return false;
            var reference = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            try
            {
                InventoryStatusEffectPresets.Apply(reference, preset);
                List<string> missing = reference.Tags.Where(tag => !effect.HasTag(tag)).ToList();
                bool pulse = preset == InventoryStatusEffectPreset.Bloodlust && !effect.PulseOnStack && effect.ActiveEffect != null;
                if (missing.Count == 0 && !pulse) return false;
                if (missing.Count > 0)
                {
                    var so = new SerializedObject(effect);
                    SerializedProperty tags = so.FindProperty("tags");
                    foreach (string tag in missing)
                    {
                        tags.InsertArrayElementAtIndex(tags.arraySize);
                        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                if (pulse) effect.SetBurstOptions(effect.BurstScale, true);
                EditorUtility.SetDirty(effect);
                return true;
            }
            finally { UnityEngine.Object.DestroyImmediate(reference); }
        }

        // Empty, or made by the library (so it may be replaced by the library's current choice).
        private static bool Mine(GameObject prefab)
        {
            if (prefab == null) return true;
            string path = AssetDatabase.GetAssetPath(prefab);
            return path.StartsWith(InventoryV3EffectPrefabs.Folder + "/", StringComparison.Ordinal);
        }

        public static Sprite Icon(InventoryStatusEffectPreset preset) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/Status_{InventoryStatusEffectPresets.FileName(preset)}.png");

        /// <summary>The particle style of a preset's looping effect and of its burst (every preset has a burst).</summary>
        public static void Styles(InventoryStatusEffectPreset preset, out InventoryV3EffectPrefabs.Style aura, out InventoryV3EffectPrefabs.Style burst)
        {
            aura = null;
            burst = null;
            switch (preset)
            {
                case InventoryStatusEffectPreset.Chilled: aura = burst = InventoryV3EffectPrefabs.Frost; break;
                case InventoryStatusEffectPreset.Frozen: aura = InventoryV3EffectPrefabs.Frost; burst = InventoryV3EffectPrefabs.Ice; break;
                case InventoryStatusEffectPreset.Burning: aura = burst = InventoryV3EffectPrefabs.Fire; break;
                case InventoryStatusEffectPreset.Poisoned: aura = burst = InventoryV3EffectPrefabs.Poison; break;
                case InventoryStatusEffectPreset.Bleeding: aura = burst = InventoryV3EffectPrefabs.Blood; break;
                case InventoryStatusEffectPreset.Stunned:
                case InventoryStatusEffectPreset.Shocked: aura = burst = InventoryV3EffectPrefabs.Shock; break;
                case InventoryStatusEffectPreset.Weakened:
                case InventoryStatusEffectPreset.Vulnerable:
                case InventoryStatusEffectPreset.Cursed: aura = burst = InventoryV3EffectPrefabs.Curse; break;
                case InventoryStatusEffectPreset.Haste: aura = burst = InventoryV3EffectPrefabs.Haste; break;
                case InventoryStatusEffectPreset.Regeneration: aura = burst = InventoryV3EffectPrefabs.Regeneration; break;
                case InventoryStatusEffectPreset.WellFed: burst = InventoryV3EffectPrefabs.Nourish; break;
                case InventoryStatusEffectPreset.Slowed:
                case InventoryStatusEffectPreset.Exhausted:
                case InventoryStatusEffectPreset.Overburdened: aura = burst = InventoryV3EffectPrefabs.Dust; break;
                case InventoryStatusEffectPreset.Enraged:
                case InventoryStatusEffectPreset.Frenzy: aura = burst = InventoryV3EffectPrefabs.Rage; break;
                case InventoryStatusEffectPreset.Fortified: aura = burst = InventoryV3EffectPrefabs.Guard; break;
                case InventoryStatusEffectPreset.Petrified: aura = burst = InventoryV3EffectPrefabs.Stone; break;
                case InventoryStatusEffectPreset.Blinded: aura = burst = InventoryV3EffectPrefabs.Smoke; break;
                case InventoryStatusEffectPreset.Drunk:
                case InventoryStatusEffectPreset.Hallucinating:
                case InventoryStatusEffectPreset.Dizzy: aura = burst = InventoryV3EffectPrefabs.Mind; break;
                case InventoryStatusEffectPreset.Deafened: burst = InventoryV3EffectPrefabs.Sound; break;
                case InventoryStatusEffectPreset.Butterfingers: burst = InventoryV3EffectPrefabs.Clumsy; break;
                case InventoryStatusEffectPreset.Silenced: burst = InventoryV3EffectPrefabs.Hush; break;
                case InventoryStatusEffectPreset.Corroded: aura = InventoryV3EffectPrefabs.Poison; burst = InventoryV3EffectPrefabs.Drip; break;
                case InventoryStatusEffectPreset.Lucky: aura = burst = InventoryV3EffectPrefabs.Luck; break;
                case InventoryStatusEffectPreset.SilverTongue: burst = InventoryV3EffectPrefabs.Coin; break;
                case InventoryStatusEffectPreset.Scholar: burst = InventoryV3EffectPrefabs.Knowledge; break;
                // Addendum C.
                case InventoryStatusEffectPreset.Festering: aura = burst = InventoryV3EffectPrefabs.Rot; break;
                case InventoryStatusEffectPreset.Doomed: aura = burst = InventoryV3EffectPrefabs.Doom; break;
                case InventoryStatusEffectPreset.Exposed: aura = burst = InventoryV3EffectPrefabs.Exposed; break;
                case InventoryStatusEffectPreset.Hamstrung: aura = burst = InventoryV3EffectPrefabs.Dust; break;
                case InventoryStatusEffectPreset.Frail: aura = burst = InventoryV3EffectPrefabs.Curse; break;
                case InventoryStatusEffectPreset.Plague: aura = burst = InventoryV3EffectPrefabs.Plague; break;
                case InventoryStatusEffectPreset.Soaked: aura = burst = InventoryV3EffectPrefabs.Wet; break;
                case InventoryStatusEffectPreset.Electrocuted: aura = burst = InventoryV3EffectPrefabs.Electrocute; break;
                case InventoryStatusEffectPreset.Nauseous: burst = InventoryV3EffectPrefabs.Drip; break;
                case InventoryStatusEffectPreset.Barrier: aura = burst = InventoryV3EffectPrefabs.Shield; break;
                case InventoryStatusEffectPreset.Ward: aura = burst = InventoryV3EffectPrefabs.Ward; break;
                case InventoryStatusEffectPreset.IronSkin: aura = burst = InventoryV3EffectPrefabs.IronSkin; break;
                case InventoryStatusEffectPreset.Reborn: aura = InventoryV3EffectPrefabs.Shield; burst = InventoryV3EffectPrefabs.Reborn; break;
                case InventoryStatusEffectPreset.Vigour: aura = burst = InventoryV3EffectPrefabs.Vigour; break;
                case InventoryStatusEffectPreset.Unstoppable: aura = burst = InventoryV3EffectPrefabs.Unstoppable; break;
                case InventoryStatusEffectPreset.Purified:
                case InventoryStatusEffectPreset.Blessed: aura = burst = InventoryV3EffectPrefabs.Holy; break;
                case InventoryStatusEffectPreset.Fireproof: aura = burst = InventoryV3EffectPrefabs.Fireward; break;
                case InventoryStatusEffectPreset.Bloodlust:
                case InventoryStatusEffectPreset.Desperation: aura = burst = InventoryV3EffectPrefabs.Rage; break;
                case InventoryStatusEffectPreset.BattleTrance: aura = burst = InventoryV3EffectPrefabs.Haste; break;
                case InventoryStatusEffectPreset.LastStand: aura = InventoryV3EffectPrefabs.Guard; burst = InventoryV3EffectPrefabs.Regeneration; break;
                case InventoryStatusEffectPreset.Evasive: aura = burst = InventoryV3EffectPrefabs.Evasive; break;
                case InventoryStatusEffectPreset.IronWill: aura = burst = InventoryV3EffectPrefabs.Guard; break;
                case InventoryStatusEffectPreset.Riposte: aura = burst = InventoryV3EffectPrefabs.Riposte; break;
                case InventoryStatusEffectPreset.Vampirism: aura = burst = InventoryV3EffectPrefabs.Vampiric; break;
            }
        }

        /// <summary>True when a preset's burst is the small variant (its effect only changes the player).</summary>
        public static bool SmallBurst(InventoryStatusEffectPreset preset)
        {
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            try
            {
                InventoryStatusEffectPresets.Apply(effect, preset);
                return effect.AffectsPlayerOnly;
            }
            finally { UnityEngine.Object.DestroyImmediate(effect); }
        }

        private static void Looks(InventoryStatusEffectPreset preset, out GameObject whileActive, out GameObject whenApplied)
        {
            Styles(preset, out InventoryV3EffectPrefabs.Style aura, out InventoryV3EffectPrefabs.Style burst);
            bool small = SmallBurst(preset);
            whileActive = aura != null ? LoadOrBuild(InventoryV3EffectPrefabs.AuraPath(aura), () => InventoryV3EffectPrefabs.Aura(aura)) : null;
            whenApplied = burst != null ? LoadOrBuild(InventoryV3EffectPrefabs.BurstPath(burst, small), () => InventoryV3EffectPrefabs.Burst(burst, small)) : null;
        }

        private static GameObject LoadOrBuild(string path, Func<GameObject> build)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return existing != null ? existing : build();
        }

        private static void ImportIcons()
        {
            if (!AssetDatabase.IsValidFolder(IconFolder)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                if (importer.textureType == TextureImporterType.Sprite && importer.alphaIsTransparency) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureDamageTypeMap()
        {
            var map = AssetDatabase.LoadAssetAtPath<MalbersDamageTypeMap>(DamageMapPath);
            if (map == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DamageMapPath));
                map = ScriptableObject.CreateInstance<MalbersDamageTypeMap>();
                AssetDatabase.CreateAsset(map, DamageMapPath);
            }
            var entries = map.Entries.Where(entry => entry != null && entry.element != null).ToList();
            foreach (string type in DamageTypes)
            {
                if (entries.Any(entry => string.Equals(entry.damageType, type, StringComparison.OrdinalIgnoreCase))) continue;
                var element = AssetDatabase.LoadAssetAtPath<StatElement>($"{ElementFolder}/{type}.asset");
                if (element != null) entries.Add(new MalbersDamageTypeMap.Entry { damageType = type, element = element });
            }
            map.SetEntries(entries);
            EditorUtility.SetDirty(map);
        }

        // ─── Create menu: a finished effect from a preset, in the selected folder ───────────────────────────────

        internal static InventoryStatusEffectDefinition CreateFromPreset(InventoryStatusEffectPreset preset)
        {
            string folder = SelectedFolder();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{InventoryStatusEffectPresets.DisplayName(preset)}.asset");
            var effect = ScriptableObject.CreateInstance<InventoryStatusEffectDefinition>();
            // A new ID, so a copy never shares one with the shipped effect.
            InventoryStatusEffectPresets.Apply(effect, preset, Guid.NewGuid().ToString("N"));
            AssetDatabase.CreateAsset(effect, path);
            FillLook(effect, preset);
            InventoryStatusEffectCatalog catalog = Catalog;
            if (catalog != null)
            {
                catalog.SetEffects(catalog.Effects.Concat(new[] { effect }));
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssets();
            Selection.activeObject = effect;
            EditorGUIUtility.PingObject(effect);
            return effect;
        }

        private static string SelectedFolder()
        {
            string path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : string.Empty;
            if (string.IsNullOrEmpty(path)) return "Assets";
            return AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path).Replace('\\', '/');
        }

        private const string CreateMenu = "Assets/Create/Malbers/Inventory V3/Status Effect/";
        [MenuItem(CreateMenu + "Chilled", false, 40)] private static void CreateChilled() => CreateFromPreset(InventoryStatusEffectPreset.Chilled);
        [MenuItem(CreateMenu + "Frozen", false, 40)] private static void CreateFrozen() => CreateFromPreset(InventoryStatusEffectPreset.Frozen);
        [MenuItem(CreateMenu + "Burning", false, 40)] private static void CreateBurning() => CreateFromPreset(InventoryStatusEffectPreset.Burning);
        [MenuItem(CreateMenu + "Poisoned", false, 40)] private static void CreatePoisoned() => CreateFromPreset(InventoryStatusEffectPreset.Poisoned);
        [MenuItem(CreateMenu + "Bleeding", false, 40)] private static void CreateBleeding() => CreateFromPreset(InventoryStatusEffectPreset.Bleeding);
        [MenuItem(CreateMenu + "Stunned", false, 40)] private static void CreateStunned() => CreateFromPreset(InventoryStatusEffectPreset.Stunned);
        [MenuItem(CreateMenu + "Weakened", false, 40)] private static void CreateWeakened() => CreateFromPreset(InventoryStatusEffectPreset.Weakened);
        [MenuItem(CreateMenu + "Vulnerable", false, 40)] private static void CreateVulnerable() => CreateFromPreset(InventoryStatusEffectPreset.Vulnerable);
        [MenuItem(CreateMenu + "Haste", false, 41)] private static void CreateHaste() => CreateFromPreset(InventoryStatusEffectPreset.Haste);
        [MenuItem(CreateMenu + "Regeneration", false, 41)] private static void CreateRegeneration() => CreateFromPreset(InventoryStatusEffectPreset.Regeneration);
        [MenuItem(CreateMenu + "Well Fed", false, 41)] private static void CreateWellFed() => CreateFromPreset(InventoryStatusEffectPreset.WellFed);
        [MenuItem(CreateMenu + "Slowed", false, 40)] private static void CreateSlowed() => CreateFromPreset(InventoryStatusEffectPreset.Slowed);
        [MenuItem(CreateMenu + "Enraged", false, 41)] private static void CreateEnraged() => CreateFromPreset(InventoryStatusEffectPreset.Enraged);
        [MenuItem(CreateMenu + "Fortified", false, 41)] private static void CreateFortified() => CreateFromPreset(InventoryStatusEffectPreset.Fortified);
        [MenuItem(CreateMenu + "Exhausted", false, 40)] private static void CreateExhausted() => CreateFromPreset(InventoryStatusEffectPreset.Exhausted);
        [MenuItem(CreateMenu + "Shocked", false, 40)] private static void CreateShocked() => CreateFromPreset(InventoryStatusEffectPreset.Shocked);
        [MenuItem(CreateMenu + "Frenzy", false, 41)] private static void CreateFrenzy() => CreateFromPreset(InventoryStatusEffectPreset.Frenzy);
        [MenuItem(CreateMenu + "Petrified", false, 40)] private static void CreatePetrified() => CreateFromPreset(InventoryStatusEffectPreset.Petrified);
        [MenuItem(CreateMenu + "Blinded", false, 42)] private static void CreateBlinded() => CreateFromPreset(InventoryStatusEffectPreset.Blinded);
        [MenuItem(CreateMenu + "Drunk", false, 42)] private static void CreateDrunk() => CreateFromPreset(InventoryStatusEffectPreset.Drunk);
        [MenuItem(CreateMenu + "Hallucinating", false, 42)] private static void CreateHallucinating() => CreateFromPreset(InventoryStatusEffectPreset.Hallucinating);
        [MenuItem(CreateMenu + "Deafened", false, 42)] private static void CreateDeafened() => CreateFromPreset(InventoryStatusEffectPreset.Deafened);
        [MenuItem(CreateMenu + "Dizzy", false, 42)] private static void CreateDizzy() => CreateFromPreset(InventoryStatusEffectPreset.Dizzy);
        [MenuItem(CreateMenu + "Butterfingers", false, 43)] private static void CreateButterfingers() => CreateFromPreset(InventoryStatusEffectPreset.Butterfingers);
        [MenuItem(CreateMenu + "Silenced", false, 43)] private static void CreateSilenced() => CreateFromPreset(InventoryStatusEffectPreset.Silenced);
        [MenuItem(CreateMenu + "Cursed", false, 43)] private static void CreateCursed() => CreateFromPreset(InventoryStatusEffectPreset.Cursed);
        [MenuItem(CreateMenu + "Corroded", false, 43)] private static void CreateCorroded() => CreateFromPreset(InventoryStatusEffectPreset.Corroded);
        [MenuItem(CreateMenu + "Overburdened", false, 43)] private static void CreateOverburdened() => CreateFromPreset(InventoryStatusEffectPreset.Overburdened);
        [MenuItem(CreateMenu + "Lucky", false, 44)] private static void CreateLucky() => CreateFromPreset(InventoryStatusEffectPreset.Lucky);
        [MenuItem(CreateMenu + "Silver Tongue", false, 44)] private static void CreateSilverTongue() => CreateFromPreset(InventoryStatusEffectPreset.SilverTongue);
        [MenuItem(CreateMenu + "Scholar", false, 44)] private static void CreateScholar() => CreateFromPreset(InventoryStatusEffectPreset.Scholar);
        [MenuItem(CreateMenu + "Festering", false, 45)] private static void CreateFestering() => CreateFromPreset(InventoryStatusEffectPreset.Festering);
        [MenuItem(CreateMenu + "Doomed", false, 45)] private static void CreateDoomed() => CreateFromPreset(InventoryStatusEffectPreset.Doomed);
        [MenuItem(CreateMenu + "Exposed", false, 45)] private static void CreateExposed() => CreateFromPreset(InventoryStatusEffectPreset.Exposed);
        [MenuItem(CreateMenu + "Hamstrung", false, 45)] private static void CreateHamstrung() => CreateFromPreset(InventoryStatusEffectPreset.Hamstrung);
        [MenuItem(CreateMenu + "Frail", false, 45)] private static void CreateFrail() => CreateFromPreset(InventoryStatusEffectPreset.Frail);
        [MenuItem(CreateMenu + "Plague", false, 45)] private static void CreatePlague() => CreateFromPreset(InventoryStatusEffectPreset.Plague);
        [MenuItem(CreateMenu + "Soaked", false, 45)] private static void CreateSoaked() => CreateFromPreset(InventoryStatusEffectPreset.Soaked);
        [MenuItem(CreateMenu + "Electrocuted", false, 45)] private static void CreateElectrocuted() => CreateFromPreset(InventoryStatusEffectPreset.Electrocuted);
        [MenuItem(CreateMenu + "Nauseous", false, 45)] private static void CreateNauseous() => CreateFromPreset(InventoryStatusEffectPreset.Nauseous);
        [MenuItem(CreateMenu + "Barrier", false, 46)] private static void CreateBarrier() => CreateFromPreset(InventoryStatusEffectPreset.Barrier);
        [MenuItem(CreateMenu + "Ward", false, 46)] private static void CreateWard() => CreateFromPreset(InventoryStatusEffectPreset.Ward);
        [MenuItem(CreateMenu + "Iron Skin", false, 46)] private static void CreateIronSkin() => CreateFromPreset(InventoryStatusEffectPreset.IronSkin);
        [MenuItem(CreateMenu + "Reborn", false, 46)] private static void CreateReborn() => CreateFromPreset(InventoryStatusEffectPreset.Reborn);
        [MenuItem(CreateMenu + "Vigour", false, 46)] private static void CreateVigour() => CreateFromPreset(InventoryStatusEffectPreset.Vigour);
        [MenuItem(CreateMenu + "Unstoppable", false, 46)] private static void CreateUnstoppable() => CreateFromPreset(InventoryStatusEffectPreset.Unstoppable);
        [MenuItem(CreateMenu + "Purified", false, 46)] private static void CreatePurified() => CreateFromPreset(InventoryStatusEffectPreset.Purified);
        [MenuItem(CreateMenu + "Fireproof", false, 46)] private static void CreateFireproof() => CreateFromPreset(InventoryStatusEffectPreset.Fireproof);
        [MenuItem(CreateMenu + "Blessed", false, 46)] private static void CreateBlessed() => CreateFromPreset(InventoryStatusEffectPreset.Blessed);
        [MenuItem(CreateMenu + "Bloodlust", false, 47)] private static void CreateBloodlust() => CreateFromPreset(InventoryStatusEffectPreset.Bloodlust);
        [MenuItem(CreateMenu + "Battle Trance", false, 47)] private static void CreateBattleTrance() => CreateFromPreset(InventoryStatusEffectPreset.BattleTrance);
        [MenuItem(CreateMenu + "Last Stand", false, 47)] private static void CreateLastStand() => CreateFromPreset(InventoryStatusEffectPreset.LastStand);
        [MenuItem(CreateMenu + "Desperation", false, 47)] private static void CreateDesperation() => CreateFromPreset(InventoryStatusEffectPreset.Desperation);
        [MenuItem(CreateMenu + "Evasive", false, 47)] private static void CreateEvasive() => CreateFromPreset(InventoryStatusEffectPreset.Evasive);
        [MenuItem(CreateMenu + "Iron Will", false, 47)] private static void CreateIronWill() => CreateFromPreset(InventoryStatusEffectPreset.IronWill);
        [MenuItem(CreateMenu + "Riposte", false, 47)] private static void CreateRiposte() => CreateFromPreset(InventoryStatusEffectPreset.Riposte);
        [MenuItem(CreateMenu + "Vampirism", false, 47)] private static void CreateVampirism() => CreateFromPreset(InventoryStatusEffectPreset.Vampirism);
    }
}
