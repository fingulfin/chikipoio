using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The demo's status effects. Data: Ember (Burning) and Stormcall (Stunned) enchantments, Hearty Stew makes you Well
    /// Fed, the Health Potion adds Regeneration, Raw Meat can be eaten with a 25% chance of Poisoned, and the Hunter Armour
    /// resists Chilled; a Cursed Ring (+3 damage, Cursed while worn), Holy Water (lifts curses), a Dizzy Mushroom, a Lucky
    /// Clover (Lucky while worn), and Merchant's Tea (Silver Tongue). Scene: the player's status receiver, a poison-cloud
    /// trap, a smoke-bomb trap (Blinded), a Curiosities chest holding the new items, and Malbers' enemy health bars and
    /// damage numbers. Idempotent.
    /// </summary>
    public static class InventoryV3DemoStatusEffects
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string EmberPath = Data + "/Enchantments/EmberEnchantment.asset";
        public static readonly string StormcallPath = Data + "/Enchantments/StormcallEnchantment.asset";

        /// <summary>The enchantments built on the combat status effects: file, ID, name, text, damage, effect, chance, blade look.</summary>
        private static readonly (string File, string Id, string Title, string Text, float Damage, InventoryStatusEffectPreset Effect, float Chance, string Look)[] MoreEnchantments =
        {
            ("VenomEnchantment", "malbers.v3.demo.enchantment.venom", "Venom",
                "Poison beads on the edge: +2 damage, and every hit poisons the target (stacks up to three).", 2f, InventoryStatusEffectPreset.Poisoned, 1f, "Poison"),
            ("BloodletterEnchantment", "malbers.v3.demo.enchantment.bloodletter", "Bloodletter",
                "A cruel serrated edge: +3 damage, and one hit in two opens a bleeding wound (stacks up to five).", 3f, InventoryStatusEffectPreset.Bleeding, 0.5f, "Blood"),
            ("GlacialEnchantment", "malbers.v3.demo.enchantment.glacial", "Glacial",
                "Deep cold in the steel: +2 damage, and some hits freeze the target in place for a moment.", 2f, InventoryStatusEffectPreset.Frozen, 0.15f, "Frost"),
            ("CracklingEnchantment", "malbers.v3.demo.enchantment.crackling", "Crackling",
                "Sparks dance along the blade: +2 damage, and every hit shocks the target with electric damage (stacks up to three).", 2f, InventoryStatusEffectPreset.Shocked, 1f, "Shock"),
            ("WitheringEnchantment", "malbers.v3.demo.enchantment.withering", "Withering",
                "A sapping curse: +1 damage, and some hits weaken the target so it deals less damage.", 1f, InventoryStatusEffectPreset.Weakened, 0.35f, "Curse"),
            ("SunderingEnchantment", "malbers.v3.demo.enchantment.sundering", "Sundering",
                "Breaks guard and armour: +2 damage, and some hits leave the target vulnerable, taking more damage.", 2f, InventoryStatusEffectPreset.Vulnerable, 0.3f, "Curse"),
            ("GorgonsGazeEnchantment", "malbers.v3.demo.enchantment.gorgons-gaze", "Gorgon's Gaze",
                "A stone-grey sheen: +1 damage, and now and then a hit turns the target to stone for a moment.", 1f, InventoryStatusEffectPreset.Petrified, 0.08f, "Stone"),
            ("MireEnchantment", "malbers.v3.demo.enchantment.mire", "Mire",
                "Clinging mud on the blade: +2 damage, and most hits slow the target down.", 2f, InventoryStatusEffectPreset.Slowed, 0.6f, "Dust"),
        };

        /// <summary>
        /// Enchantments that give the wearer something while the item is equipped: file, ID, name, text, goes on (armour or
        /// weapons), effect granted (or none), resisted tag (or none), resistance percent, icon, look on a weapon.
        /// </summary>
        private static readonly (string File, string Id, string Title, string Text, InventoryItemCategory On, InventoryStatusEffectPreset? Grant,
            string ResistTag, float ResistPercent, InventoryStatusEffectPreset Icon, string Look)[] SelfEnchantments =
        {
            ("StalwartEnchantment", "malbers.v3.demo.enchantment.stalwart", "Stalwart",
                "Braced plates: while worn you are Fortified and take 30% less damage.", InventoryItemCategory.Armour,
                InventoryStatusEffectPreset.Fortified, null, 0f, InventoryStatusEffectPreset.Fortified, null),
            ("SecondWindEnchantment", "malbers.v3.demo.enchantment.second-wind", "Second Wind",
                "Light as a breath: while worn your stamina recovers 20% faster.", InventoryItemCategory.Armour,
                InventoryStatusEffectPreset.WellFed, null, 0f, InventoryStatusEffectPreset.WellFed, null),
            ("FrostwardEnchantment", "malbers.v3.demo.enchantment.frostward", "Frostward",
                "Warm runes in the lining: while worn, cold effects (Chilled, Frozen) last 60% less.", InventoryItemCategory.Armour,
                null, "Cold", 60f, InventoryStatusEffectPreset.Chilled, null),
            ("FortuneEnchantment", "malbers.v3.demo.enchantment.fortune", "Fortune",
                "Stitched with a lucky thread: while worn you are Lucky and loot is more generous.", InventoryItemCategory.Armour,
                InventoryStatusEffectPreset.Lucky, null, 0f, InventoryStatusEffectPreset.Lucky, null),
            ("MerchantsCharmEnchantment", "malbers.v3.demo.enchantment.merchants-charm", "Merchant's Charm",
                "A trader's blessing: while worn you have a Silver Tongue, so vendors sell for less and pay more.", InventoryItemCategory.Armour,
                InventoryStatusEffectPreset.SilverTongue, null, 0f, InventoryStatusEffectPreset.SilverTongue, null),
            ("SwiftnessEnchantment", "malbers.v3.demo.enchantment.swiftness", "Swiftness",
                "A featherlight weapon: while held you have Haste and move 25% faster.", InventoryItemCategory.Weapon,
                InventoryStatusEffectPreset.Haste, null, 0f, InventoryStatusEffectPreset.Haste, "Haste"),
            ("FuryEnchantment", "malbers.v3.demo.enchantment.fury", "Fury",
                "A blood-hungry weapon: while held you are Enraged, dealing 30% more damage but taking 20% more.", InventoryItemCategory.Weapon,
                InventoryStatusEffectPreset.Enraged, null, 0f, InventoryStatusEffectPreset.Enraged, "Rage"),
        };

        /// <summary>Paths of the demo enchantments that give the wearer effects or resistances.</summary>
        public static IEnumerable<string> SelfEnchantmentPaths => SelfEnchantments.Select(value => $"{Data}/Enchantments/{value.File}.asset");

        /// <summary>Paths of every demo enchantment built on status effects.</summary>
        public static IEnumerable<string> StatusEnchantmentPaths =>
            new[] { EmberPath, StormcallPath }.Concat(MoreEnchantments.Select(value => $"{Data}/Enchantments/{value.File}.asset"));
        public const string TrapName = "Poison Cloud Trap";
        public const string EnemyUiName = "Enemy UI (Malbers)";
        private const string EnemyUiPrefab = "Assets/Malbers Animations/Common/Prefabs/Stats/UI/Enemy UI Stats Group.prefab";
        private const string PlayerName = "Steve Player (Inventory V3)";
        public static readonly Vector3 TrapPosition = new Vector3(-4f, 0f, 13f);
        public const string SmokeTrapName = "Smoke Bomb Trap";
        public static readonly Vector3 SmokeTrapPosition = new Vector3(4f, 0f, 14f);
        public const string CuriositiesChestName = "Curiosities Chest";
        public static readonly Vector3 CuriositiesChestPosition = new Vector3(9f, 0f, 12f);
        private static readonly string IconFolder = Root + "/Art/Icons/StatusDemo";

        public const string CursedRingId = "malbers.v3.demo.cursed-ring";
        public const string LuckyCloverId = "malbers.v3.demo.lucky-clover";
        public const string HolyWaterId = "malbers.v3.demo.holy-water";
        public const string DizzyMushroomId = "malbers.v3.demo.dizzy-mushroom";
        public const string MerchantsTeaId = "malbers.v3.demo.merchants-tea";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Status Effects/Apply Demo Status Effects")]
        private static void FromMenu()
        {
            Debug.Log("[Inventory V3] " + ApplyData());
            if (!EditorApplication.isPlaying) Debug.Log("[Inventory V3] " + ApplyScene());
        }

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyData()
        {
            InventoryV3StatusEffectLibrary.EnsureLibrary();
            InventoryStatusEffectDefinition Get(InventoryStatusEffectPreset preset) => InventoryV3StatusEffectLibrary.Get(preset);
            int changed = 0;

            var frostbite = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(Data + "/Enchantments/FrostbiteEnchantment.asset");
            if (EnsureEnchantment(EmberPath, "malbers.v3.demo.enchantment.ember", "Ember",
                    "Embers along the blade: +3 damage, and hits set the target Burning.", 3f, frostbite,
                    InventoryV3EffectPrefabs.Aura(InventoryV3EffectPrefabs.Fire), new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Burning)),
                    InventoryV3StatusEffectLibrary.Icon(InventoryStatusEffectPreset.Burning))) changed++;
            if (EnsureEnchantment(StormcallPath, "malbers.v3.demo.enchantment.stormcall", "Stormcall",
                    "Lightning in the steel: +2 damage, and one hit in five stuns the target.", 2f, frostbite,
                    InventoryV3EffectPrefabs.Aura(InventoryV3EffectPrefabs.Shock), new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Stunned), 0.2f),
                    InventoryV3StatusEffectLibrary.Icon(InventoryStatusEffectPreset.Stunned))) changed++;
            foreach (var value in MoreEnchantments)
            {
                InventoryV3EffectPrefabs.Style look = InventoryV3EffectPrefabs.All.First(style => style.Name == value.Look);
                if (EnsureEnchantment($"{Data}/Enchantments/{value.File}.asset", value.Id, value.Title, value.Text, value.Damage, frostbite,
                        LoadAura(look), new InventoryStatusEffectApplication(Get(value.Effect), value.Chance),
                        InventoryV3StatusEffectLibrary.Icon(value.Effect))) changed++;
            }
            foreach (var value in SelfEnchantments)
                if (EnsureSelfEnchantment(value.File, value.Id, value.Title, value.Text, value.On,
                        value.Grant.HasValue ? Get(value.Grant.Value) : null, value.ResistTag, value.ResistPercent,
                        InventoryV3StatusEffectLibrary.Icon(value.Icon), value.Look, frostbite)) changed++;

            var modifications = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);
            if (modifications != null)
            {
                List<InventoryEnchantmentDefinition> list = modifications.Enchantments.Where(value => value != null).ToList();
                foreach (string path in StatusEnchantmentPaths.Concat(SelfEnchantmentPaths))
                {
                    var enchantment = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path);
                    if (enchantment != null && !list.Contains(enchantment)) { list.Add(enchantment); changed++; }
                }
                modifications.EditorSetEnchantments(list);
                EditorUtility.SetDirty(modifications);
            }

            if (EnsureUseEffect("HeartyStew", "ApplyWellFed", new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.WellFed)), false)) changed++;
            if (EnsureUseEffect("HealthPotion", "ApplyRegeneration", new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Regeneration)), false)) changed++;
            if (EnsureUseEffect("RawMeat", "ApplyRawMeatPoison", new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Poisoned), 0.25f), true)) changed++;

            var armour = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(Data + "/Items/HunterArmour.asset");
            InventoryStatusEffectDefinition chilled = Get(InventoryStatusEffectPreset.Chilled);
            if (armour != null && !armour.StatusResistances.Any(value => value != null && value.effect == chilled))
            {
                armour.SetStatusEffects(armour.OnHitEffects, armour.GrantsWhileEquipped,
                    armour.StatusResistances.Concat(new[] { new InventoryStatusResistance(chilled, 50f) }));
                EditorUtility.SetDirty(armour);
                changed++;
            }

            changed += EnsureCuriosities();
            changed += InventoryV3DemoCombatEffects.ApplyData();
            AssetDatabase.SaveAssets();
            return $"demo status effect data: {changed} changes.";
        }

        // ─── The later effects: five items that show them off ──────────────────────────────────────────────────

        private static int EnsureCuriosities()
        {
            ImportItemIcons();
            InventoryStatusEffectDefinition Get(InventoryStatusEffectPreset preset) => InventoryV3StatusEffectLibrary.Get(preset);
            var accessory = AssetDatabase.LoadAssetAtPath<InventoryEquipmentSlotDefinition>(Data + "/Equipment/accessory.asset");
            var neck = AssetDatabase.LoadAssetAtPath<InventoryEquipmentSlotDefinition>(Data + "/Equipment/neck.asset");
            int changed = 0;

            InventoryItemDefinition ring = EnsureItem("CursedRing", CursedRingId, "Cursed Ring",
                "A ring that hums with dark power: +3 damage. Once worn, it can't be taken off until the curse is lifted (Holy Water does it).",
                "CursedRing", InventoryItemCategory.Armour, InventoryItemRarity.Rare, false, 0.1f, 120, 40,
                InventoryEquipmentSlot.Accessory, accessory, ref changed);
            if (ring != null && ring.GrantsWhileEquipped.Count == 0)
            {
                ring.SetStatusEffects(ring.OnHitEffects, new[] { new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Cursed)) }, ring.StatusResistances);
                ring.EditorSetWorkbenchRules(stats: new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, 3f) }));
                EditorUtility.SetDirty(ring);
                changed++;
            }

            InventoryItemDefinition clover = EnsureItem("LuckyClover", LuckyCloverId, "Lucky Clover",
                "A four-leaf clover on a cord. While you wear it you are Lucky: loot is more generous.",
                "LuckyClover", InventoryItemCategory.Armour, InventoryItemRarity.Uncommon, false, 0.05f, 90, 30,
                InventoryEquipmentSlot.None, neck, ref changed);
            if (clover != null && clover.GrantsWhileEquipped.Count == 0)
            {
                clover.SetStatusEffects(clover.OnHitEffects, new[] { new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Lucky)) }, clover.StatusResistances);
                EditorUtility.SetDirty(clover);
                changed++;
            }

            InventoryItemDefinition water = EnsureItem("HolyWater", HolyWaterId, "Holy Water",
                "Blessed water. Drinking it lifts every curse, including one from a cursed item you are wearing.",
                "HolyWater", InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 0.3f, 40, 12,
                InventoryEquipmentSlot.None, null, ref changed);
            if (water != null && EnsureRemoveCurse(water)) changed++;

            InventoryItemDefinition mushroom = EnsureItem("DizzyMushroom", DizzyMushroomId, "Dizzy Mushroom",
                "Best not eaten: it leaves you Dizzy, with your movement reversed for a few seconds.",
                "DizzyMushroom", InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 0.1f, 8, 2,
                InventoryEquipmentSlot.None, null, ref changed);
            if (mushroom != null && EnsureUseEffect("DizzyMushroom", "ApplyDizzy", new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.Dizzy)), false)) changed++;

            InventoryItemDefinition tea = EnsureItem("MerchantsTea", MerchantsTeaId, "Merchant's Tea",
                "A calming brew traders swear by: gives you a Silver Tongue, so vendors sell for less and pay more for two minutes.",
                "MerchantsTea", InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 0.2f, 30, 10,
                InventoryEquipmentSlot.None, null, ref changed);
            if (tea != null && EnsureUseEffect("MerchantsTea", "ApplySilverTongue", new InventoryStatusEffectApplication(Get(InventoryStatusEffectPreset.SilverTongue)), false)) changed++;

            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            if (catalog != null)
            {
                List<InventoryItemDefinition> items = catalog.Items.Where(value => value != null).ToList();
                int before = items.Count;
                foreach (InventoryItemDefinition item in new[] { ring, clover, water, mushroom, tea })
                    if (item != null && !items.Contains(item)) items.Add(item);
                if (items.Count != before)
                {
                    catalog.EditorSetItems(items);
                    EditorUtility.SetDirty(catalog);
                    changed++;
                }
            }
            return changed;
        }

        internal static InventoryItemDefinition EnsureItem(string file, string id, string title, string text, string icon,
            InventoryItemCategory category, InventoryItemRarity rarity, bool consumable, float weight, int buy, int sell,
            InventoryEquipmentSlot slot, InventoryEquipmentSlotDefinition slotDefinition, ref int changed)
        {
            string path = $"{Data}/Items/{file}.asset";
            var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            if (item != null) return item;
            item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            item.EditorSetData(id, title, text, AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{icon}.png"), category, rarity,
                consumable, consumable ? 10 : 1, weight, consumable, true, consumable ? "Drink or eat it." : string.Empty, slot,
                itemBuyPriceGold: buy, itemSellPriceGold: sell, slotDefinition: slotDefinition);
            AssetDatabase.CreateAsset(item, path);
            changed++;
            return item;
        }

        private static bool EnsureRemoveCurse(InventoryItemDefinition item)
        {
            string actionPath = $"{Data}/Actions/RemoveCurses.asset";
            var action = AssetDatabase.LoadAssetAtPath<InventoryRemoveStatusEffectAction>(actionPath);
            bool changed = false;
            if (action == null)
            {
                action = ScriptableObject.CreateInstance<InventoryRemoveStatusEffectAction>();
                action.SetTargets(null, new[] { "Curse" });
                AssetDatabase.CreateAsset(action, actionPath);
                changed = true;
            }
            var so = new SerializedObject(item);
            SerializedProperty actions = so.FindProperty("useActions");
            for (int i = 0; i < actions.arraySize; i++)
                if (actions.GetArrayElementAtIndex(i).objectReferenceValue == action) return changed;
            actions.InsertArrayElementAtIndex(actions.arraySize);
            actions.GetArrayElementAtIndex(actions.arraySize - 1).objectReferenceValue = action;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        internal static void ImportItemIcons()
        {
            if (!AssetDatabase.IsValidFolder(IconFolder)) AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || importer.textureType == TextureImporterType.Sprite) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        private static bool EnsureSelfEnchantment(string file, string id, string title, string text, InventoryItemCategory on,
            InventoryStatusEffectDefinition grant, string resistTag, float resistPercent, Sprite icon, string look,
            InventoryEnchantmentDefinition template)
        {
            string path = $"{Data}/Enchantments/{file}.asset";
            if (AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path) != null) return false;
            var enchantment = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            enchantment.EditorSetData(id, title, text, new InventoryStatBlock(), true, 1, new[] { on },
                template != null ? template.Materials : null, template != null ? template.CurrencyCosts : null,
                template != null ? template.RequiredStationType : null, icon);
            GameObject blade = string.IsNullOrEmpty(look) ? null : LoadAura(InventoryV3EffectPrefabs.All.First(style => style.Name == look));
            enchantment.EditorSetEffects(blade, null);
            enchantment.EditorSetSelfEffects(grant != null ? new[] { new InventoryStatusEffectApplication(grant) } : null,
                string.IsNullOrEmpty(resistTag) ? null : new[] { new InventoryStatusResistance { tag = resistTag, percent = resistPercent } });
            AssetDatabase.CreateAsset(enchantment, path);
            return true;
        }

        // The blade's looping look: the shipped aura for a style (built if it is missing).
        internal static GameObject LoadAura(InventoryV3EffectPrefabs.Style style)
        {
            var aura = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3EffectPrefabs.AuraPath(style));
            return aura != null ? aura : InventoryV3EffectPrefabs.Aura(style);
        }

        private static bool EnsureEnchantment(string path, string id, string title, string text, float damage,
            InventoryEnchantmentDefinition template, GameObject aura, InventoryStatusEffectApplication hit, Sprite icon)
        {
            var enchantment = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path);
            if (enchantment != null) return false;
            enchantment = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
            enchantment.EditorSetData(id, title, text,
                new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, damage) }), true, 1,
                new[] { InventoryItemCategory.Weapon }, template != null ? template.Materials : null, template != null ? template.CurrencyCosts : null,
                template != null ? template.RequiredStationType : null, icon);
            enchantment.EditorSetEffects(aura, new[] { hit });
            AssetDatabase.CreateAsset(enchantment, path);
            return true;
        }

        internal static bool EnsureUseEffect(string itemName, string actionName, InventoryStatusEffectApplication application, bool makeUsable)
        {
            var item = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>($"{Data}/Items/{itemName}.asset");
            if (item == null || application.effect == null) return false;
            string actionPath = $"{Data}/Actions/{actionName}.asset";
            var action = AssetDatabase.LoadAssetAtPath<InventoryApplyStatusEffectAction>(actionPath);
            bool changed = false;
            if (action == null)
            {
                action = ScriptableObject.CreateInstance<InventoryApplyStatusEffectAction>();
                action.SetEffects(new[] { application });
                AssetDatabase.CreateAsset(action, actionPath);
                changed = true;
            }

            var so = new SerializedObject(item);
            SerializedProperty actions = so.FindProperty("useActions");
            bool present = false;
            for (int i = 0; i < actions.arraySize; i++) present |= actions.GetArrayElementAtIndex(i).objectReferenceValue == action;
            if (!present)
            {
                actions.InsertArrayElementAtIndex(actions.arraySize);
                actions.GetArrayElementAtIndex(actions.arraySize - 1).objectReferenceValue = action;
                changed = true;
            }
            if (makeUsable && !so.FindProperty("usable").boolValue)
            {
                so.FindProperty("usable").boolValue = true;
                so.FindProperty("consumeOnUse").boolValue = true;
                changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        public static string ApplyScene()
        {
            var report = new List<string>();
            GameObject player = GameObject.Find(PlayerName);
            if (player != null && EnsurePlayer(player)) report.Add("player receiver");
            if (EnsureTrap()) report.Add("poison-cloud trap");
            if (EnsureSmokeTrap()) report.Add("smoke-bomb trap");
            if (EnsureCuriositiesChest()) report.Add("Curiosities chest");
            if (EnsureEnemyUi()) report.Add("enemy health bars and damage numbers");
            report.AddRange(InventoryV3DemoCombatEffects.ApplyScene());
            if (report.Count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return report.Count == 0 ? "demo scene status effects already set up." : "demo scene: added " + string.Join(", ", report) + ".";
        }

        /// <summary>The player's receiver (marked as the player, following its equipment) and its Malbers target.</summary>
        public static bool EnsurePlayer(GameObject player)
        {
            bool changed = false;
            var receiver = player.GetComponent<InventoryStatusReceiver>();
            if (receiver == null) { receiver = Undo.AddComponent<InventoryStatusReceiver>(player); changed = true; }
            var inventory = Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include);
            var loadout = Object.FindAnyObjectByType<InventoryLoadoutController>(FindObjectsInactive.Include);
            var so = new SerializedObject(receiver);
            if (!so.FindProperty("isPlayer").boolValue || so.FindProperty("catalog").objectReferenceValue != InventoryV3StatusEffectLibrary.Catalog ||
                so.FindProperty("loadout").objectReferenceValue != loadout || so.FindProperty("inventory").objectReferenceValue != inventory)
            {
                receiver.Configure(true, InventoryV3StatusEffectLibrary.Catalog, loadout, inventory);
                EditorUtility.SetDirty(receiver);
                changed = true;
            }
            if (player.GetComponent<MalbersStatusTarget>() == null) { Undo.AddComponent<MalbersStatusTarget>(player); changed = true; }

            var coordinator = Object.FindAnyObjectByType<InventoryPersistenceCoordinator>(FindObjectsInactive.Include);
            if (coordinator != null)
            {
                var co = new SerializedObject(coordinator);
                if (co.FindProperty("statusReceiver").objectReferenceValue != receiver)
                {
                    co.FindProperty("statusReceiver").objectReferenceValue = receiver;
                    co.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }
            return changed;
        }

        private static bool EnsureTrap()
        {
            if (FindEvenIfOff(TrapName) != null) return false; // switched off on purpose counts as present
            var trap = new GameObject(TrapName);
            Undo.RegisterCreatedObjectUndo(trap, "Poison cloud trap");
            GameObject group = GameObject.Find("Practice Targets");
            if (group != null) trap.transform.SetParent(group.transform, true);
            trap.transform.position = TrapPosition;
            var box = trap.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(4f, 2.5f, 4f);
            box.center = new Vector3(0f, 1.25f, 0f);
            var zone = trap.AddComponent<InventoryStatusEffectZone>();
            zone.Configure(new[] { new InventoryStatusEffectApplication(InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Poisoned)) }, 1f);
            var cloud = (GameObject)PrefabUtility.InstantiatePrefab(InventoryV3EffectPrefabs.PoisonCloud(), trap.transform);
            cloud.transform.localPosition = Vector3.zero;
            return true;
        }

        private static bool EnsureSmokeTrap()
        {
            if (FindEvenIfOff(SmokeTrapName) != null) return false;
            var trap = new GameObject(SmokeTrapName);
            Undo.RegisterCreatedObjectUndo(trap, "Smoke bomb trap");
            GameObject group = GameObject.Find("Practice Targets");
            if (group != null) trap.transform.SetParent(group.transform, true);
            trap.transform.position = SmokeTrapPosition;
            var box = trap.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 2.5f, 3f);
            box.center = new Vector3(0f, 1.25f, 0f);
            var zone = trap.AddComponent<InventoryStatusEffectZone>();
            zone.Configure(new[] { new InventoryStatusEffectApplication(InventoryV3StatusEffectLibrary.Get(InventoryStatusEffectPreset.Blinded)) }, 1f, true);
            var smoke = (GameObject)PrefabUtility.InstantiatePrefab(InventoryV3EffectPrefabs.Aura(InventoryV3EffectPrefabs.Smoke), trap.transform);
            smoke.transform.localPosition = Vector3.zero;
            smoke.transform.localScale = new Vector3(2.5f, 1.5f, 2.5f);
            return true;
        }

        /// <summary>A chest near the practice targets holding the items that show off the later effects.</summary>
        private static bool EnsureCuriositiesChest()
        {
            if (FindEvenIfOff(CuriositiesChestName) != null) return false;
            var options = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.StorageChest);
            options.CustomName = CuriositiesChestName;
            options.Placement = InventoryV3PlacementMode.Origin;
            foreach ((string id, int quantity) in new[] { (CursedRingId, 1), (HolyWaterId, 3), (LuckyCloverId, 1), (DizzyMushroomId, 2), (MerchantsTeaId, 2) })
            {
                InventoryItemDefinition item = FindItem(id);
                if (item != null) options.StartingItems.Add(new InventorySeedEntry(item, quantity));
            }
            if (options.StartingItems.Count == 0) return false;
            InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, null, options);
            if (plan.HasConflicts || !plan.HasExecutableChanges) return false;
            InventoryV3SetupReport report = InventoryV3SetupExecutor.Execute(plan);
            GameObject created = Selection.activeGameObject;
            if (!report.Succeeded || created == null) return false;
            created.transform.position = CuriositiesChestPosition;
            return true;
        }

        /// <summary>A scene object by name, active or switched off (GameObject.Find misses switched-off ones).</summary>
        internal static GameObject FindEvenIfOff(string name)
        {
            GameObject active = GameObject.Find(name);
            if (active != null) return active;
            foreach (Transform transform in Resources.FindObjectsOfTypeAll<Transform>())
                if (transform != null && transform.name == name && transform.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(transform))
                    return transform.gameObject;
            return null;
        }

        internal static InventoryItemDefinition FindItem(string id)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            return catalog != null ? catalog.Items.FirstOrDefault(value => value != null && value.ItemId == id) : null;
        }

        private static bool EnsureEnemyUi()
        {
            if (GameObject.Find(EnemyUiName) != null) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyUiPrefab);
            if (prefab == null) return false;
            var root = new GameObject(EnemyUiName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Undo.RegisterCreatedObjectUndo(root, "Enemy UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // under the inventory UI
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var group = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            var rect = (RectTransform)group.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return true;
        }
    }
}
