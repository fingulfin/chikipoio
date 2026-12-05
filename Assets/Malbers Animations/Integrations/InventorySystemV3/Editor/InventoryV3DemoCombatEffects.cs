using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = MalbersAnimations.InventorySystem.V3.InventoryStatusEffectPreset;
using WhenT = MalbersAnimations.InventorySystem.V3.InventoryStatusTriggerWhen;
using ToT = MalbersAnimations.InventorySystem.V3.InventoryStatusTriggerTarget;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The demo's Addendum C content: 16 weapon and 12 armour enchantments built on triggers, bonus damage and chains; seven
    /// consumables (Barrier Potion, Iron Skin Elixir, Unstoppable Draught, Purifying Salts, Fireproof Tonic, Vampire's Kiss,
    /// Spoiled Meat) and Vigour on Hearty Stew; the five demo reactions in the status catalog; and in the scene an Alchemy
    /// Chest with the consumables and a Reactions Range (water, shock, fire and frost pads), switched off until you turn it
    /// on. Called from Apply Demo Status Effects. Idempotent: existing assets keep their tuned values.
    /// </summary>
    public static class InventoryV3DemoCombatEffects
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        private static readonly string Data = Root + "/Data";
        public static readonly string ReactionFolder = InventoryV3StatusEffectLibrary.Folder + "/Reactions";
        private static readonly string EnchantIcons = Root + "/UI/Enchantments";

        public const string RangeName = "Reactions Range";
        public const string AlchemyChestName = "Alchemy Chest";

        // ─── Enchantments ───────────────────────────────────────────────────────────────────────────────────────

        private sealed class Spec
        {
            public string File, Id, Title, Text;
            public bool Armour;
            public float Damage;
            public string Look;
            public string Icon; // a preset name (its status icon) or "Enchant_<Name>"
            public int CostScale = 1; // a rare one costs more
            public System.Action<InventoryEnchantmentDefinition, System.Func<P, InventoryStatusEffectDefinition>> Setup;
        }

        private static InventoryStatusEffectApplication A(InventoryStatusEffectDefinition effect, float chance = 1f, float seconds = 0f) =>
            new InventoryStatusEffectApplication(effect, chance, seconds);

        private static Spec Weapon(string title, float damage, string look, string icon, string text,
            System.Action<InventoryEnchantmentDefinition, System.Func<P, InventoryStatusEffectDefinition>> setup) =>
            new Spec { Title = title, Damage = damage, Look = look, Icon = icon, Text = text, Setup = setup };

        private static Spec Armour(string title, string icon, string text,
            System.Action<InventoryEnchantmentDefinition, System.Func<P, InventoryStatusEffectDefinition>> setup) =>
            new Spec { Title = title, Armour = true, Icon = icon, Text = text, Setup = setup };

        private static readonly Spec[] Enchantments =
        {
            // Weapons: offence.
            Weapon("Rotting", 2f, "Rot", "Festering", "A festering edge: +2 damage, and hits leave Festering wounds that halve healing.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Festering)) })),
            Weapon("Doombringer", 2f, "Doom", "Doomed", "A dread blade: +2 damage, and one hit in ten dooms the target to a heavy blow a few seconds later.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Doomed), 0.1f) })),
            Weapon("Keen Eye", 2f, "Exposed", "Exposed", "Finds the gap in any guard: +2 damage, and some hits leave the target Exposed to a much harder next hit.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Exposed), 0.25f) })),
            Weapon("Hamstring", 2f, "Dust", "Hamstrung", "Aims low: +2 damage, and some hits hamstring the target, slowing it and its stamina.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Hamstrung), 0.3f) })),
            Weapon("Enfeebling", 1f, "Curse", "Frail", "A sapping curse: +1 damage, and some hits leave the target Frail, with less maximum health.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Frail), 0.25f) })),
            Weapon("Plaguebearer", 2f, "Plague", "Plague", "Carries a sickness: +2 damage, and some hits spread a Plague that jumps to others when the target dies.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Plague), 0.2f) })),
            Weapon("Tidal", 2f, "Wet", "Soaked", "The weight of the sea: +2 damage, and every hit Soaks the target, ready for lightning.",
                (e, G) => e.EditorSetEffects(null, new[] { A(G(P.Soaked)) })),
            Weapon("Thunderstrike", 2f, "Electrocute", "Enchant_Thunderstrike", "Lightning leaps from the blade to whoever stands close: +2 damage, and some hits Shock the target and up to two more nearby.",
                (e, G) => { e.EditorSetEffects(null, new[] { A(G(P.Shocked), 0.15f) }); e.EditorSetTriggers(null, null, 2, 5f); }),
            Weapon("Executioner", 2f, "Rage", "Enchant_Executioner", "Finishes what was started: +2 damage, and +50% damage against targets under 25% health.",
                (e, G) => e.EditorSetTriggers(null, new[] { new InventoryBonusDamage(InventoryBonusDamageCondition.TargetHealthBelow, 50f, 25f) })),
            Weapon("Kindling", 2f, "Fire", "Burning", "Feeds on flame: +2 damage, and +30% damage against anything that is burning.",
                (e, G) => e.EditorSetTriggers(null, new[] { new InventoryBonusDamage(InventoryBonusDamageCondition.TargetHasTag, 30f, 25f, "Fire") })),
            Weapon("Vampiric", 1f, "Vampiric", "Vampirism", "A thirsty blade: +1 damage, and while held you heal 10% of the damage you deal.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.Vampirism)) }, null)),
            Weapon("Bloodlust", 2f, "Rage", "Bloodlust", "Each hit feeds the next: +2 damage, and every hit gives you a stack of Bloodlust (+5% damage, up to five).",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IHitSomething, ToT.Me, 1f, 0f, A(G(P.Bloodlust))) })),
            Weapon("Battle Trance", 2f, "Haste", "BattleTrance", "Gets you moving: +2 damage, and one hit in five puts you in a Battle Trance.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IHitSomething, ToT.Me, 0.2f, 0f, A(G(P.BattleTrance))) })),
            Weapon("Soul Harvest", 2f, "Doom", "Enchant_SoulHarvest", "Takes something from the fallen: +2 damage, and each kill gives you Regeneration for 5 seconds.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IKillSomething, ToT.Me, 1f, 0f, A(G(P.Regeneration), 1f, 5f)) })),
            Weapon("Reaper's Haste", 2f, "Haste", "Haste", "On to the next: +2 damage, and each kill gives you Haste for 6 seconds.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IKillSomething, ToT.Me, 1f, 0f, A(G(P.Haste), 1f, 6f)) })),
            Weapon("Duellist", 2f, "Riposte", "Riposte", "Answers every blow: +2 damage, and when you are struck your next hit soon after deals +50%.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IAmStruck, ToT.Me, 1f, 0f, A(G(P.Riposte))) })),

            // Ranged weapons: Multishot (and its rare variant). Only bows, crossbows and guns accept them.
            Weapon("Multishot", 0f, "Haste", "Enchant_Multishot", "Three arrows leave the string at once, fanned out: the extra two deal 60% damage. One arrow a shot, and the extras can't be picked up.",
                (e, G) => e.EditorSetMultishot(3, 60f, 8f)),
            new Spec { Title = "Volley", Damage = 0f, Look = "Haste", Icon = "Enchant_Volley", CostScale = 3,
                Text = "A rare enchantment: five arrows at once in a wide fan, the extra four at 60% damage. One arrow a shot, and the extras can't be picked up.",
                Setup = (e, G) => e.EditorSetMultishot(5, 60f, 12f) },

            // Armour and jewellery: defence.
            Armour("Thorns", "Enchant_Thorns", "Barbed plates: whoever strikes you starts Bleeding.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IAmStruck, ToT.TheOther, 1f, 1f, A(G(P.Bleeding))) })),
            Armour("Frost Armour", "Chilled", "Rimed with frost: whoever strikes you is Chilled.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IAmStruck, ToT.TheOther, 1f, 1f, A(G(P.Chilled))) })),
            Armour("Static Field", "Shocked", "Crackles at a touch: whoever strikes you has an even chance of being Shocked.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.IAmStruck, ToT.TheOther, 0.5f, 1f, A(G(P.Shocked))) })),
            Armour("Last Stand", "LastStand", "When your health falls below 20% you make a Last Stand: far less damage taken and some healing. Once every 2 minutes.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.MyHealthFallsBelow, ToT.Me, 1f, 120f, A(G(P.LastStand))) { healthPercent = 20f } })),
            Armour("Desperation", "Desperation", "While your health is below 30% you hit 25% harder.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.MyHealthFallsBelow, ToT.Me, 1f, 0f, A(G(P.Desperation))) { healthPercent = 30f } })),
            Armour("Phoenix", "Reborn", "Rises from the ashes: a hit that would kill you leaves you on 1 health, Reborn behind a shield. Once every 5 minutes.",
                (e, G) => e.EditorSetTriggers(new[] { new InventoryStatusTrigger(WhenT.AHitWouldKillMe, ToT.Me, 1f, 300f, A(G(P.Reborn))) })),
            Armour("Warding", "Ward", "A ward that soaks up 20 damage and refills when you avoid being hit for a while.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.Ward)) }, null)),
            Armour("Elusive", "Evasive", "Light as air: while worn, 15% of hits miss you completely.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.Evasive)) }, null)),
            Armour("Iron Will", "IronWill", "While worn, 30% of the damage you take comes out of your stamina instead of your health.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.IronWill)) }, null)),
            Armour("Vigorous", "Vigour", "While worn your maximum health is 20% higher.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.Vigour)) }, null)),
            Armour("Blessed", "Blessed", "While worn, healing does 25% more and curses can't touch you.",
                (e, G) => e.EditorSetSelfEffects(new[] { A(G(P.Blessed)) }, null)),
            Armour("Unyielding", "Unstoppable", "While worn, effects that hold you back (frozen, stunned, slowed, dizzy…) last half as long.",
                (e, G) => e.EditorSetSelfEffects(null, new[] { new InventoryStatusResistance { tag = "Control", percent = 50f } })),
        };

        private static string Slug(string title) => new string(title.ToLowerInvariant().Where(ch => char.IsLetterOrDigit(ch) || ch == ' ').ToArray()).Replace(' ', '-');
        private static string FileOf(string title) => new string(title.Where(char.IsLetterOrDigit).ToArray()) + "Enchantment";

        /// <summary>Paths of the Addendum C demo enchantments.</summary>
        public static IEnumerable<string> EnchantmentPaths => Enchantments.Select(spec => $"{Data}/Enchantments/{FileOf(spec.Title)}.asset");

        public static int ApplyData()
        {
            int changed = 0;
            InventoryStatusEffectDefinition Get(P preset) => InventoryV3StatusEffectLibrary.Get(preset);
            ImportIcons(EnchantIcons);
            var frostbite = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(Data + "/Enchantments/FrostbiteEnchantment.asset");
            var made = new List<InventoryEnchantmentDefinition>();
            foreach (Spec spec in Enchantments)
            {
                string path = $"{Data}/Enchantments/{FileOf(spec.Title)}.asset";
                var enchantment = AssetDatabase.LoadAssetAtPath<InventoryEnchantmentDefinition>(path);
                if (enchantment == null)
                {
                    enchantment = ScriptableObject.CreateInstance<InventoryEnchantmentDefinition>();
                    var bonus = spec.Damage > 0f
                        ? new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, spec.Damage) })
                        : new InventoryStatBlock();
                    IEnumerable<InventoryRecipeIngredient> materials = frostbite != null
                        ? frostbite.Materials.Where(value => value?.Item != null).Select(value => new InventoryRecipeIngredient(value.Item, value.Quantity * spec.CostScale))
                        : null;
                    IEnumerable<InventoryCurrencyPrice> costs = frostbite != null
                        ? frostbite.CurrencyCosts.Where(value => value?.Currency != null).Select(value => new InventoryCurrencyPrice(value.Currency, value.Amount * spec.CostScale))
                        : null;
                    enchantment.EditorSetData("malbers.v3.demo.enchantment." + Slug(spec.Title), spec.Title, spec.Text, bonus, true, 1,
                        new[] { spec.Armour ? InventoryItemCategory.Armour : InventoryItemCategory.Weapon },
                        materials, costs, frostbite != null ? frostbite.RequiredStationType : null, IconFor(spec.Icon));
                    spec.Setup(enchantment, Get);
                    // A weapon's glow along the blade, like Frostbite's frost (set after Setup, which may set on-hit effects).
                    if (!spec.Armour && !string.IsNullOrEmpty(spec.Look))
                    {
                        GameObject glow = InventoryV3DemoStatusEffects.LoadAura(InventoryV3EffectPrefabs.All.First(style => style.Name == spec.Look));
                        enchantment.EditorSetEffects(glow, enchantment.OnHitEffects);
                    }
                    AssetDatabase.CreateAsset(enchantment, path);
                    changed++;
                }
                made.Add(enchantment);
            }

            var modifications = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);
            if (modifications != null)
            {
                List<InventoryEnchantmentDefinition> list = modifications.Enchantments.Where(value => value != null).ToList();
                int before = list.Count;
                foreach (InventoryEnchantmentDefinition enchantment in made) if (!list.Contains(enchantment)) list.Add(enchantment);
                if (list.Count != before)
                {
                    modifications.EditorSetEnchantments(list);
                    EditorUtility.SetDirty(modifications);
                    changed++;
                }
            }

            changed += EnsureConsumables(Get);
            changed += EnsureReactions(Get);
            return changed;
        }

        private static Sprite IconFor(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return null;
            if (icon.StartsWith("Enchant_", System.StringComparison.Ordinal))
                return AssetDatabase.LoadAssetAtPath<Sprite>($"{EnchantIcons}/{icon}.png");
            return System.Enum.TryParse(icon, out P preset) ? InventoryV3StatusEffectLibrary.Icon(preset) : null;
        }

        private static void ImportIcons(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || importer.textureType == TextureImporterType.Sprite && importer.alphaIsTransparency) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        // ─── Consumables ────────────────────────────────────────────────────────────────────────────────────────

        public const string BarrierPotionId = "malbers.v3.demo.barrier-potion";
        public const string IronSkinElixirId = "malbers.v3.demo.iron-skin-elixir";
        public const string UnstoppableDraughtId = "malbers.v3.demo.unstoppable-draught";
        public const string PurifyingSaltsId = "malbers.v3.demo.purifying-salts";
        public const string FireproofTonicId = "malbers.v3.demo.fireproof-tonic";
        public const string VampiresKissId = "malbers.v3.demo.vampires-kiss";
        public const string SpoiledMeatId = "malbers.v3.demo.spoiled-meat";

        private static readonly (string File, string Id, string Title, string Text, InventoryItemRarity Rarity, int Buy, int Sell, P Effect, float Chance, float Seconds)[] Consumables =
        {
            ("BarrierPotion", BarrierPotionId, "Barrier Potion", "A shimmering blue draught: a Barrier soaks up the next 50 damage for 10 seconds.",
                InventoryItemRarity.Uncommon, 45, 15, P.Barrier, 1f, 0f),
            ("IronSkinElixir", IronSkinElixirId, "Iron Skin Elixir", "Tastes of rust: for 15 seconds your skin soaks up 30 physical damage. Fire, ice and poison still hurt.",
                InventoryItemRarity.Uncommon, 40, 12, P.IronSkin, 1f, 0f),
            ("UnstoppableDraught", UnstoppableDraughtId, "Unstoppable Draught", "Shakes off anything holding you back (frozen, stunned, slowed, dizzy) and keeps it off for 5 seconds.",
                InventoryItemRarity.Rare, 60, 20, P.Unstoppable, 1f, 0f),
            ("PurifyingSalts", PurifyingSaltsId, "Purifying Salts", "Washes away poison, sickness and curses, and keeps them away for 10 seconds.",
                InventoryItemRarity.Uncommon, 35, 10, P.Purified, 1f, 0f),
            ("FireproofTonic", FireproofTonicId, "Fireproof Tonic", "Puts out the flames, and for a minute fire effects barely last.",
                InventoryItemRarity.Uncommon, 30, 10, P.Fireproof, 1f, 0f),
            ("VampiresKiss", VampiresKissId, "Vampire's Kiss", "A dark red cordial: for 30 seconds you heal 10% of the damage you deal.",
                InventoryItemRarity.Rare, 70, 22, P.Vampirism, 1f, 30f),
            ("SpoiledMeat", SpoiledMeatId, "Spoiled Meat", "Best not eaten: one bite in two leaves you Nauseous, unable to keep food down for a while.",
                InventoryItemRarity.Common, 2, 1, P.Nauseous, 0.5f, 0f),
        };

        public static IEnumerable<string> ConsumableIds => Consumables.Select(value => value.Id);

        private static int EnsureConsumables(System.Func<P, InventoryStatusEffectDefinition> get)
        {
            InventoryV3DemoStatusEffects.ImportItemIcons();
            int changed = 0;
            var items = new List<InventoryItemDefinition>();
            foreach (var value in Consumables)
            {
                InventoryItemDefinition item = InventoryV3DemoStatusEffects.EnsureItem(value.File, value.Id, value.Title, value.Text, value.File,
                    InventoryItemCategory.Consumable, value.Rarity, true, 0.2f, value.Buy, value.Sell, InventoryEquipmentSlot.None, null, ref changed);
                if (item == null) continue;
                items.Add(item);
                if (InventoryV3DemoStatusEffects.EnsureUseEffect(value.File, "Apply" + value.File,
                        new InventoryStatusEffectApplication(get(value.Effect), value.Chance, value.Seconds), false)) changed++;
            }
            // Hearty Stew is food that also gives Vigour for a minute.
            if (InventoryV3DemoStatusEffects.EnsureUseEffect("HeartyStew", "ApplyVigour",
                    new InventoryStatusEffectApplication(get(P.Vigour), 1f, 60f), false)) changed++;

            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Data + "/InventoryV3DemoCatalog.asset");
            if (catalog != null)
            {
                List<InventoryItemDefinition> listed = catalog.Items.Where(value => value != null).ToList();
                int before = listed.Count;
                foreach (InventoryItemDefinition item in items) if (!listed.Contains(item)) listed.Add(item);
                if (listed.Count != before)
                {
                    catalog.EditorSetItems(listed);
                    EditorUtility.SetDirty(catalog);
                    changed++;
                }
            }
            return changed;
        }

        // ─── Reactions ──────────────────────────────────────────────────────────────────────────────────────────

        public static string ReactionPath(string file) => $"{ReactionFolder}/{file}.asset";

        /// <summary>
        /// The demo reactions in catalog order (the first match wins): Cleansing Fire comes before Toxic Fumes, so Plague (Poison
        /// and Disease) set alight burns out rather than leaving a cloud; the shield reactions come after Electrocuted.
        /// </summary>
        public static readonly string[] ReactionFiles =
        {
            "Electrocuted", "Superconduct", "FlashFreeze", "BoggedDown", "Thawed", "Doused", "CleansingFire", "ToxicFumes", "DoomIgnited",
            "SepticWound", "Shatter", "Crumble", "Grounded", "Deflected", "Sanctified"
        };

        private static int EnsureReactions(System.Func<P, InventoryStatusEffectDefinition> get)
        {
            System.IO.Directory.CreateDirectory(ReactionFolder);
            int changed = 0;
            var reactions = new List<InventoryStatusReaction>();
            GameObject Burst(InventoryV3EffectPrefabs.Style style) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3EffectPrefabs.BurstPath(style)) ?? InventoryV3EffectPrefabs.Burst(style);

            InventoryStatusReaction Ensure(string file, System.Action<InventoryStatusReaction> fill)
            {
                string path = ReactionPath(file);
                var reaction = AssetDatabase.LoadAssetAtPath<InventoryStatusReaction>(path);
                if (reaction == null)
                {
                    reaction = ScriptableObject.CreateInstance<InventoryStatusReaction>();
                    fill(reaction);
                    AssetDatabase.CreateAsset(reaction, path);
                    changed++;
                }
                reactions.Add(reaction);
                return reaction;
            }

            Ensure("Electrocuted", r =>
            {
                r.SetData("malbers.v3.reaction.electrocuted", "Electrocuted", "Lightning through water: a soaked target that is shocked is electrocuted.",
                    new Color(1f, 0.86f, 0.3f), get(P.Soaked), null, InventoryStatusReactionTrigger.ReceivesEffect, null, "Shock", false,
                    true, true, new[] { new InventoryStatusEffectApplication(get(P.Electrocuted)) }, 0f, "Electric", "Electrocuted!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Electrocuted), Burst(InventoryV3EffectPrefabs.Electrocute));
            });
            Ensure("Thawed", r =>
            {
                r.SetData("malbers.v3.reaction.thawed", "Thawed", "Fire and ice cancel out in a puff of steam.",
                    new Color(0.86f, 0.92f, 1f), null, "Cold", InventoryStatusReactionTrigger.ReceivesEffect, null, "Fire", true,
                    true, true, null, 0f, string.Empty, "Thawed!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Chilled), Burst(InventoryV3EffectPrefabs.Steam));
            });
            Ensure("Doused", r =>
            {
                r.SetData("malbers.v3.reaction.doused", "Doused", "A soaked target won't catch fire: the flames hiss out.",
                    new Color(0.6f, 0.78f, 0.96f), get(P.Soaked), null, InventoryStatusReactionTrigger.ReceivesEffect, null, "Fire", false,
                    false, true, null, 0f, string.Empty, "Doused!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Soaked), Burst(InventoryV3EffectPrefabs.Steam));
            });
            Ensure("Shatter", r =>
            {
                r.SetData("malbers.v3.reaction.shatter", "Shatter", "A frozen target shatters when it is hit.",
                    new Color(0.7f, 0.92f, 1f), get(P.Frozen), null, InventoryStatusReactionTrigger.WeaponHit, null, null, false,
                    true, false, null, 25f, "Ice", "Shatter!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Frozen), Burst(InventoryV3EffectPrefabs.Shatter));
            });
            Ensure("ToxicFumes", r =>
            {
                r.SetData("malbers.v3.reaction.toxic-fumes", "Toxic Fumes", "Poison set alight leaves a choking cloud behind.",
                    new Color(0.56f, 0.8f, 0.3f), null, "Poison", InventoryStatusReactionTrigger.ReceivesEffect, null, "Fire", false,
                    true, false, null, 0f, string.Empty, "Toxic Fumes!");
                r.SetArea(new[] { new InventoryStatusEffectApplication(get(P.Poisoned)) }, 3f, 4f, InventoryV3EffectPrefabs.PoisonCloud());
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Poisoned), Burst(InventoryV3EffectPrefabs.Poison));
            });

            Ensure("FlashFreeze", r =>
            {
                r.SetData("malbers.v3.reaction.flash-freeze", "Flash Freeze", "Water freezes solid: a soaked target that is chilled is frozen in place.",
                    new Color(0.7f, 0.92f, 1f), get(P.Soaked), null, InventoryStatusReactionTrigger.ReceivesEffect, null, "Cold", false,
                    true, false, new[] { new InventoryStatusEffectApplication(get(P.Frozen), 1f, 2f) }, 0f, string.Empty, "Flash Freeze!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Frozen), Burst(InventoryV3EffectPrefabs.Ice));
            });
            Ensure("Superconduct", r =>
            {
                r.SetData("malbers.v3.reaction.superconduct", "Superconduct", "Cold and lightning together leave the target's guard wide open.",
                    new Color(0.66f, 0.8f, 1f), null, "Cold", InventoryStatusReactionTrigger.ReceivesEffect, null, "Shock", true,
                    true, false, new[] { new InventoryStatusEffectApplication(get(P.Vulnerable), 1f, 6f) }, 0f, string.Empty, "Superconduct!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Vulnerable), Burst(InventoryV3EffectPrefabs.Electrocute));
            });
            Ensure("Crumble", r =>
            {
                r.SetData("malbers.v3.reaction.crumble", "Crumble", "A target turned to stone crumbles when it is hit.",
                    new Color(0.76f, 0.72f, 0.66f), get(P.Petrified), null, InventoryStatusReactionTrigger.WeaponHit, null, null, false,
                    true, false, null, 30f, "Rock", "Crumble!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Petrified), Burst(InventoryV3EffectPrefabs.Stone));
            });
            Ensure("SepticWound", r =>
            {
                r.SetData("malbers.v3.reaction.septic-wound", "Septic Wound", "Poison in an open wound festers: healing halves, and the poison bites.",
                    new Color(0.6f, 0.62f, 0.26f), null, "Bleed", InventoryStatusReactionTrigger.ReceivesEffect, null, "Poison", true,
                    false, false, new[] { new InventoryStatusEffectApplication(get(P.Festering)) }, 10f, "Poison", "Septic Wound!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Festering), Burst(InventoryV3EffectPrefabs.Blood));
            });
            Ensure("DoomIgnited", r =>
            {
                r.SetData("malbers.v3.reaction.doom-ignited", "Doom Ignited", "Fire sets the doom off early: the heavy blow lands at once.",
                    new Color(0.7f, 0.4f, 0.96f), get(P.Doomed), null, InventoryStatusReactionTrigger.ReceivesEffect, null, "Fire", false,
                    true, false, null, 40f, "Magic", "Doom Ignited!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Doomed), Burst(InventoryV3EffectPrefabs.Doom));
            });
            Ensure("BoggedDown", r =>
            {
                r.SetData("malbers.v3.reaction.bogged-down", "Bogged Down", "Wet ground turns to mud: a soaked target that is slowed is hamstrung.",
                    new Color(0.62f, 0.52f, 0.4f), get(P.Soaked), null, InventoryStatusReactionTrigger.ReceivesEffect, null, "Slow", false,
                    true, false, new[] { new InventoryStatusEffectApplication(get(P.Hamstrung)) }, 0f, string.Empty, "Bogged Down!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Hamstrung), Burst(InventoryV3EffectPrefabs.Dust));
            });
            Ensure("CleansingFire", r =>
            {
                r.SetData("malbers.v3.reaction.cleansing-fire", "Cleansing Fire", "Fire burns a sickness out. The flames still land.",
                    new Color(1f, 0.7f, 0.36f), null, "Disease", InventoryStatusReactionTrigger.ReceivesEffect, null, "Fire", false,
                    true, false, null, 0f, string.Empty, "Cleansing Fire!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Purified), Burst(InventoryV3EffectPrefabs.Fire));
            });
            Ensure("Grounded", r =>
            {
                r.SetData("malbers.v3.reaction.grounded", "Grounded", "A shield takes the lightning: the shock never lands.",
                    new Color(0.62f, 0.8f, 1f), null, "Shield", InventoryStatusReactionTrigger.ReceivesEffect, null, "Shock", false,
                    false, true, null, 0f, string.Empty, "Grounded!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Barrier), Burst(InventoryV3EffectPrefabs.Shield));
            });
            Ensure("Deflected", r =>
            {
                r.SetData("malbers.v3.reaction.deflected", "Deflected", "A shield turns the blade: the cut never opens.",
                    new Color(0.78f, 0.84f, 0.92f), null, "Shield", InventoryStatusReactionTrigger.ReceivesEffect, null, "Bleed", false,
                    false, true, null, 0f, string.Empty, "Deflected!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.IronSkin), Burst(InventoryV3EffectPrefabs.Guard));
            });
            Ensure("Sanctified", r =>
            {
                r.SetData("malbers.v3.reaction.sanctified", "Sanctified", "Holy light burns away a curse before it can take hold.",
                    new Color(1f, 0.92f, 0.6f), null, "Holy", InventoryStatusReactionTrigger.ReceivesEffect, null, "Curse", false,
                    false, true, null, 0f, string.Empty, "Sanctified!");
                r.SetVisuals(InventoryV3StatusEffectLibrary.Icon(P.Blessed), Burst(InventoryV3EffectPrefabs.Holy));
            });

            InventoryStatusEffectCatalog catalog = InventoryV3StatusEffectLibrary.Catalog;
            if (catalog != null)
            {
                var ordered = ReactionFiles.Select(file => AssetDatabase.LoadAssetAtPath<InventoryStatusReaction>(ReactionPath(file)))
                    .Where(value => value != null).ToList();
                List<InventoryStatusReaction> current = catalog.Reactions.Where(value => value != null).ToList();
                ordered.AddRange(current.Where(value => !ordered.Contains(value)));
                if (!ordered.SequenceEqual(current))
                {
                    catalog.SetReactions(ordered);
                    EditorUtility.SetDirty(catalog);
                    changed++;
                }
            }
            return changed;
        }

        // ─── Scene ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The Alchemy Chest, and the Reactions Range (off until you turn it on). Returns what it added.</summary>
        public static List<string> ApplyScene()
        {
            var report = new List<string>();
            if (EnsureRange()) report.Add("Reactions Range (off; turn it on to try the reactions)");
            if (EnsureAlchemyChest()) report.Add("Alchemy Chest");
            if (InventoryV3EffectsCodexSetup.EnsureInScene()) report.Add("Effects Codex");
            return report;
        }

        private static Vector3 Anchor()
        {
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            if (bag != null) return bag.transform.position + new Vector3(0f, 0f, 8f);
            return InventoryV3DemoStatusEffects.CuriositiesChestPosition + new Vector3(4f, 0f, 4f);
        }

        private static bool EnsureRange()
        {
            if (InventoryV3DemoStatusEffects.FindEvenIfOff(RangeName) != null) return false;
            var range = new GameObject(RangeName);
            Undo.RegisterCreatedObjectUndo(range, "Reactions Range");
            GameObject group = GameObject.Find("Practice Targets");
            if (group != null) range.transform.SetParent(group.transform, true);
            range.transform.position = Anchor();
            InventoryStatusEffectDefinition Get(P preset) => InventoryV3StatusEffectLibrary.Get(preset);
            Pad(range.transform, "Water Puddle (Soaked)", new Vector3(-4.5f, 0f, 0f), Get(P.Soaked), InventoryV3EffectPrefabs.Wet);
            Pad(range.transform, "Shock Pad (Shocked)", new Vector3(-1.5f, 0f, 0f), Get(P.Shocked), InventoryV3EffectPrefabs.Shock);
            Pad(range.transform, "Fire Pit (Burning)", new Vector3(1.5f, 0f, 0f), Get(P.Burning), InventoryV3EffectPrefabs.Fire);
            Pad(range.transform, "Frost Pad (Frozen)", new Vector3(4.5f, 0f, 0f), Get(P.Frozen), InventoryV3EffectPrefabs.Frost);
            // Off by default, like the other demo traps: turn it on in the Hierarchy to try the reactions.
            range.SetActive(false);
            return true;
        }

        private static void Pad(Transform parent, string name, Vector3 offset, InventoryStatusEffectDefinition effect, InventoryV3EffectPrefabs.Style look)
        {
            var pad = new GameObject(name);
            pad.transform.SetParent(parent, false);
            pad.transform.localPosition = offset;
            var box = pad.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.2f, 2.5f, 2.2f);
            box.center = new Vector3(0f, 1.25f, 0f);
            var zone = pad.AddComponent<InventoryStatusEffectZone>();
            zone.Configure(new[] { new InventoryStatusEffectApplication(effect) }, 1f);
            var aura = (GameObject)PrefabUtility.InstantiatePrefab(InventoryV3DemoStatusEffects.LoadAura(look), pad.transform);
            aura.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            aura.transform.localScale = new Vector3(2f, 0.4f, 2f);
        }

        private static bool EnsureAlchemyChest()
        {
            if (InventoryV3DemoStatusEffects.FindEvenIfOff(AlchemyChestName) != null) return false;
            var options = InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.StorageChest);
            options.CustomName = AlchemyChestName;
            options.Placement = InventoryV3PlacementMode.Origin;
            foreach (string id in ConsumableIds)
            {
                InventoryItemDefinition item = InventoryV3DemoStatusEffects.FindItem(id);
                if (item != null) options.StartingItems.Add(new InventorySeedEntry(item, id == SpoiledMeatId ? 2 : 3));
            }
            if (options.StartingItems.Count == 0) return false;
            InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(InventoryV3PeripheralKind.StorageChest, null, options);
            if (plan.HasConflicts || !plan.HasExecutableChanges) return false;
            InventoryV3SetupReport result = InventoryV3SetupExecutor.Execute(plan);
            GameObject created = Selection.activeGameObject;
            if (!result.Succeeded || created == null) return false;
            created.transform.position = InventoryV3DemoStatusEffects.CuriositiesChestPosition + new Vector3(2.5f, 0f, 0f);
            return true;
        }
    }
}
