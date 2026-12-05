using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>One kind of content the Helper can create and list (a Weapon, a Recipe, a Shop...).</summary>
    public sealed class InventoryV3ContentType
    {
        public InventoryV3ContentType(string id, string title, string icon, string detail, string group, Type assetType,
            string subfolder, string[] fields, InventoryItemCategory? category = null)
        {
            Id = id;
            Title = title;
            Icon = icon;
            Detail = detail;
            Group = group;
            AssetType = assetType;
            Subfolder = subfolder;
            Fields = fields ?? Array.Empty<string>();
            Category = category;
        }

        public string Id { get; }
        public string Title { get; }
        public string Icon { get; }
        public string Detail { get; }
        public string Group { get; }
        public Type AssetType { get; }
        public string Subfolder { get; }
        /// <summary>The fields the Create form and the Library detail pane show, by serialized name.</summary>
        public string[] Fields { get; }
        /// <summary>For items: the category this card creates and lists.</summary>
        public InventoryItemCategory? Category { get; }
        public bool IsItem => AssetType == typeof(InventoryItemDefinition);
        public bool IsAction => AssetType == typeof(InventoryItemAction);

        public bool Matches(Object asset)
        {
            if (asset == null || !AssetType.IsInstanceOfType(asset)) return false;
            if (!Category.HasValue) return true;
            InventoryItemCategory category = ((InventoryItemDefinition)asset).Category;
            if (Category == InventoryItemCategory.Resource) return category == InventoryItemCategory.Resource || category == InventoryItemCategory.General;
            if (Category == InventoryItemCategory.KeyItem) return category == InventoryItemCategory.KeyItem || category == InventoryItemCategory.Recipe;
            return category == Category.Value;
        }
    }

    /// <summary>The content kinds shown on Create and in the Library, with friendly names, icons and key fields.</summary>
    public static class InventoryV3ContentTypes
    {
        public const string Items = "ITEMS";
        public const string Crafting = "CRAFTING";
        public const string World = "WORLD & EFFECTS";
        public const string Settings = "SETTINGS & CATALOGS";

        private static readonly string[] ItemCommon = { "icon", "rarity", "description" };
        private static readonly string[] Prices = { "buyPriceGold", "sellPriceGold", "weight" };

        public static readonly IReadOnlyList<InventoryV3ContentType> All = new[]
        {
            new InventoryV3ContentType("weapon", "Weapon", "sword", "Swords, bows, staffs", Items, typeof(InventoryItemDefinition), "Items/Weapons",
                ItemCommon.Concat(new[] { "equipmentSlotDefinition", "twoHanded", "baseStats", "maxDurability", "socketCount" }).Concat(Prices).ToArray(), InventoryItemCategory.Weapon),
            new InventoryV3ContentType("ammo", "Ammo", "pin", "Arrows, bolts, bullets", Items, typeof(InventoryItemDefinition), "Items/Ammo",
                ItemCommon.Concat(new[] { "ammoType", "stackLimit", "recoverChance", "brokenResult", "baseStats" }).Concat(Prices).ToArray(), InventoryItemCategory.Ammo),
            new InventoryV3ContentType("armour", "Armour", "shield", "Helmets, chest, boots", Items, typeof(InventoryItemDefinition), "Items/Armour",
                ItemCommon.Concat(new[] { "equipmentSlotDefinition", "alsoCovers", "equipmentPrefab", "sideVisuals", "baseStats", "maxDurability" }).Concat(Prices).ToArray(), InventoryItemCategory.Armour),
            new InventoryV3ContentType("consumable", "Consumable", "flask", "Potions, food, scrolls", Items, typeof(InventoryItemDefinition), "Items/Consumables",
                ItemCommon.Concat(new[] { "stackLimit", "useActions", "consumeOnUse" }).Concat(Prices).ToArray(), InventoryItemCategory.Consumable),
            new InventoryV3ContentType("material", "Material", "ore", "Crafting ingredients", Items, typeof(InventoryItemDefinition), "Items/Materials",
                ItemCommon.Concat(new[] { "stackLimit" }).Concat(Prices).ToArray(), InventoryItemCategory.Resource),
            new InventoryV3ContentType("key", "Key item", "key", "Quest items, keys", Items, typeof(InventoryItemDefinition), "Items/Key Items",
                ItemCommon, InventoryItemCategory.KeyItem),
            new InventoryV3ContentType("currency", "Currency", "coin", "Gold, gems, tokens", Items, typeof(InventoryCurrencyDefinition), "Currencies",
                new[] { "icon", "maximumBalance", "goldExchangeRate" }),
            new InventoryV3ContentType("recipe", "Recipe", "scroll", "What makes what", Crafting, typeof(InventoryRecipeDefinition), "Recipes",
                new[] { "output", "outputQuantity", "ingredients", "stationTypes", "cookDuration", "learnedByDefault" }),
            new InventoryV3ContentType("station", "Station", "hammer", "Forge, campfire, table", Crafting, typeof(InventoryStationType), "Stations",
                new[] { "icon", "tabs", "supportsQueue", "queueSlots" }),
            new InventoryV3ContentType("socketable", "Gem or rune", "gem", "Goes in sockets", Crafting, typeof(InventorySocketableDefinition), "Gems and Runes",
                new[] { "kind", "tier", "item", "stats" }),
            new InventoryV3ContentType("enchantment", "Enchantment", "spark", "Magic on gear", Crafting, typeof(InventoryEnchantmentDefinition), "Enchantments",
                new[] { "icon", "description", "stats", "validCategories", "materials" }),
            new InventoryV3ContentType("shop", "Shop", "store", "Stock and prices", World, typeof(InventoryVendorDefinition), "Shops",
                new[] { "stock", "buyMarkupPercent", "sellRatePercent" }),
            new InventoryV3ContentType("loot", "Loot table", "dice", "Random drops", World, typeof(InventoryLootTable), "Loot",
                new[] { "strategy", "entries", "minimumRolls", "maximumRolls" }),
            new InventoryV3ContentType("effect", "Status effect", "flame", "Burning, frozen, haste", World, typeof(InventoryStatusEffectDefinition), "Status Effects",
                new[] { "icon", "category", "duration", "modifiers", "description" }),
            new InventoryV3ContentType("reaction", "Status reaction", "spark", "Soaked + Shocked = Electrocuted", World, typeof(InventoryStatusReaction), "Status Effects/Reactions",
                new[] { "icon", "hasTag", "receivesTag", "apply", "burstDamage" }),
            new InventoryV3ContentType("action", "Item action", "bolt", "What using it does", World, typeof(InventoryItemAction), "Item Actions",
                Array.Empty<string>()),
        }.Concat(SettingsTypes()).ToArray();

        /// <summary>
        /// Profiles, slots and catalogs. Their Create form shows every setting, since they are small. QuestForge types are
        /// found by name so this assembly never references QuestForge; they appear only when the integration is on.
        /// </summary>
        private static IEnumerable<InventoryV3ContentType> SettingsTypes()
        {
            yield return new InventoryV3ContentType("equipment-slot", "Equipment slot", "user", "A place gear goes (Ring 2...)", Settings, typeof(InventoryEquipmentSlotDefinition), "Settings/Equipment", null);
            yield return new InventoryV3ContentType("equipment-profile", "Equipment profile", "user", "Which slots a character has", Settings, typeof(InventoryEquipmentProfile), "Settings/Equipment", null);
            yield return new InventoryV3ContentType("capacity", "Capacity profile", "bag", "Bag size and carry limit", Settings, typeof(InventoryCapacityProfile), "Settings", null);
            yield return new InventoryV3ContentType("sell-value", "Sell value profile", "coin", "What shops pay for used gear", Settings, typeof(InventorySellValueProfile), "Settings", null);
            yield return new InventoryV3ContentType("repair", "Repair profile", "wrench", "Repair costs", Settings, typeof(InventoryRepairProfile), "Settings", null);
            yield return new InventoryV3ContentType("salvage", "Salvage profile", "hammer", "What taking gear apart gives", Settings, typeof(InventorySalvageProfile), "Settings", null);
            yield return new InventoryV3ContentType("enhancement", "Enhancement profile", "star", "Upgrade levels and costs", Settings, typeof(InventoryEnhancementProfile), "Settings", null);
            yield return new InventoryV3ContentType("runeword-create", "Rune word", "gem", "Runes in order give a bonus", Settings, typeof(InventoryRuneWordDefinition), "Gems and Runes", null);
            yield return new InventoryV3ContentType("notification-styles", "Notification styles", "bell", "Look of item, money, quest notices", Settings, typeof(InventoryNotificationStyles), "Settings", null);
            yield return new InventoryV3ContentType("item-catalog", "Item catalog", "list", "Items the game can load", Settings, typeof(InventoryItemCatalog), "Catalogs", null);
            yield return new InventoryV3ContentType("recipe-catalog", "Recipe catalog", "list", "Recipes the game knows", Settings, typeof(InventoryRecipeCatalog), "Catalogs", null);
            yield return new InventoryV3ContentType("modification-catalog", "Modification catalog", "list", "Gems, runes and enchantments", Settings, typeof(InventoryModificationCatalog), "Catalogs", null);
            yield return new InventoryV3ContentType("effect-catalog", "Status effect catalog", "list", "Effects the game can apply", Settings, typeof(InventoryStatusEffectCatalog), "Catalogs", null);
            yield return new InventoryV3ContentType("super-items", "Super Item catalog", "sword", "Malbers weapons for items (hand, two-handed)", Settings, typeof(MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog), "Settings/Malbers", null);
            // The damage type map is not offered: the game only reads the one shipped in Resources, so a second one would do
            // nothing. It is still listed (under Other) and edited in the Library.
            Type questReward = FindType("MalbersAnimations.InventorySystem.V3.QuestForge.InventoryQuestForgeReward");
            if (questReward != null)
                yield return new InventoryV3ContentType("quest-reward", "Quest reward", "flag", "Items and money a quest gives", Settings, questReward, "Quests", null);
            Type questDelivery = FindType("MalbersAnimations.InventorySystem.V3.QuestForge.InventoryQuestForgeDelivery");
            if (questDelivery != null)
                yield return new InventoryV3ContentType("quest-delivery", "Quest delivery", "flag", "Items a quest takes (turn-in)", Settings, questDelivery, "Quests", null);
        }

        private static Type FindType(string fullName)
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }

        /// <summary>True when the Create form shows every setting of this kind rather than a chosen few.</summary>
        public static bool ShowsAllFields(InventoryV3ContentType type) => type != null && type.Group == Settings;

        /// <summary>Library-only kinds (listed and editable, but made on Create through a card above or in the Inspector).</summary>
        private static readonly InventoryV3ContentType[] Other =
        {
            new InventoryV3ContentType("item", "Item", "tag", "Other items", Items, typeof(InventoryItemDefinition), "Items", ItemCommon.Concat(Prices).ToArray()),
            new InventoryV3ContentType("runeword", "Rune word", "gem", "Rune combinations", Crafting, typeof(InventoryRuneWordDefinition), "Gems and Runes", Array.Empty<string>()),
            new InventoryV3ContentType("catalog", "Catalog", "list", "Lists the game can load", "OTHER", typeof(ScriptableObject), "Catalogs", Array.Empty<string>()),
            new InventoryV3ContentType("profile", "Settings", "sliders", "Profiles and slots", "OTHER", typeof(ScriptableObject), "Settings", Array.Empty<string>()),
        };

        public static InventoryV3ContentType Get(string id) => All.Concat(Other).FirstOrDefault(type => type.Id == id);

        /// <summary>The kind an asset is listed as.</summary>
        public static InventoryV3ContentType Of(Object asset)
        {
            if (asset == null) return null;
            InventoryV3ContentType match = All.FirstOrDefault(type => !type.IsAction && type.Matches(asset));
            if (match != null) return match;
            if (asset is InventoryItemAction) return Get("action");
            if (asset is InventoryItemDefinition) return Get("item");
            if (asset is InventoryRuneWordDefinition) return Get("runeword");
            if (asset is InventoryItemCatalog || asset is InventoryRecipeCatalog || asset is InventoryModificationCatalog || asset is InventoryStatusEffectCatalog)
                return Get("catalog");
            return Get("profile");
        }

        /// <summary>The player-facing name (display name when it has one, otherwise the asset name).</summary>
        public static string DisplayName(Object asset)
        {
            if (asset == null) return string.Empty;
            SerializedProperty property = new SerializedObject(asset).FindProperty("displayName");
            return property != null && property.propertyType == SerializedPropertyType.String && !string.IsNullOrWhiteSpace(property.stringValue)
                ? property.stringValue : asset.name;
        }

        /// <summary>A short line of what the asset is, for the Library's Details column.</summary>
        public static string Details(Object asset)
        {
            switch (asset)
            {
                case InventoryItemDefinition item:
                    var parts = new List<string> { ObjectNames.NicifyVariableName(item.Rarity.ToString()) };
                    if (item.Stackable) parts.Add("stacks " + item.StackLimit);
                    if (item.MaxDurability > 0) parts.Add(item.MaxDurability + " durability");
                    if (item.SellPriceGold > 0) parts.Add("sells " + item.SellPriceGold);
                    return string.Join(" · ", parts);
                case InventoryRecipeDefinition recipe:
                    return (recipe.Output != null ? "makes " + DisplayName(recipe.Output) : "no output yet") + " · " + recipe.Ingredients.Count + " ingredient" + (recipe.Ingredients.Count == 1 ? string.Empty : "s");
                case InventoryVendorDefinition vendor:
                    return vendor.Stock.Count + " item" + (vendor.Stock.Count == 1 ? string.Empty : "s") + " for sale";
                case InventoryLootTable table:
                    int drops = new SerializedObject(table).FindProperty("entries")?.arraySize ?? 0;
                    return drops + " possible drop" + (drops == 1 ? string.Empty : "s");
                case InventoryStatusEffectDefinition effect:
                    return (effect.IsBuff ? "Helpful" : "Harmful") + " · " + (effect.IsPermanent ? "until removed" : effect.Duration.ToString("0.#") + " s");
                case InventoryEnchantmentDefinition enchantment:
                    return EnchantmentDetails(enchantment);
                case InventoryStatusReaction reaction:
                    return reaction.HasLabel + " + " + reaction.ReceivesLabel + " · " + string.Join(" ", reaction.DescribeResult().Take(2));
                case InventoryItemAction action:
                    return action.Description;
                default:
                    return ObjectNames.NicifyVariableName(asset.GetType().Name.Replace("Inventory", string.Empty).Replace("Definition", string.Empty));
            }
        }

        /// <summary>"Weapon · +3 damage · Hits apply Burning (100%)": what an enchantment goes on and does, in one line.</summary>
        public static string EnchantmentDetails(InventoryEnchantmentDefinition enchantment)
        {
            var parts = new List<string>();
            SerializedProperty categories = new SerializedObject(enchantment).FindProperty("validCategories");
            var on = new List<string>();
            for (int i = 0; categories != null && i < categories.arraySize; i++)
                on.Add(ObjectNames.NicifyVariableName(((InventoryItemCategory)categories.GetArrayElementAtIndex(i).enumValueIndex).ToString()));
            parts.Add(on.Count == 0 ? "Any gear" : string.Join(", ", on));
            if (enchantment.HasSpell) parts.Add("Spell · " + enchantment.Spell.WhenText()); // spell enchantments stand out in the Library
            foreach (InventoryCombatBonus bonus in enchantment.Stats.combat)
                if (bonus != null && bonus.modifier == InventoryCombatModifier.Damage && Mathf.Abs(bonus.value) > 0.001f)
                    parts.Add((bonus.value > 0f ? "+" : string.Empty) + bonus.value.ToString("0.#") + " damage");
            string summary = enchantment.EffectSummary;
            if (!string.IsNullOrEmpty(summary))
            {
                int end = summary.IndexOf(". ", StringComparison.Ordinal);
                parts.Add(end > 0 ? summary.Substring(0, end + 1) : summary);
            }
            return string.Join(" · ", parts);
        }

        /// <summary>Shipped assets of this kind the Create form can start from (the demo's, in the package Data folder).</summary>
        public static List<Object> Templates(InventoryV3ContentType type)
        {
            var result = new List<Object>();
            if (type == null || type.IsAction) return result;
            string data = InventoryV3HelperDocs.PackageRoot + "/Data";
            foreach (string guid in AssetDatabase.FindAssets("t:" + type.AssetType.Name, new[] { data }))
            {
                Object asset = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type.AssetType);
                if (type.Matches(asset)) result.Add(asset);
            }
            return result.OrderBy(asset => DisplayName(asset), StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Catalogs that could hold a new asset of this kind, the one the scene uses first.</summary>
        public static List<Object> Catalogs(Object definition)
        {
            Type catalogType = InventoryV3ContentAuthoring.CatalogTypeFor(definition);
            if (catalogType == null) return new List<Object>();
            List<Object> catalogs = AssetDatabase.FindAssets("t:" + catalogType.Name)
                .Select(guid => AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), catalogType))
                .Where(asset => asset != null).OrderBy(asset => asset.name, StringComparer.OrdinalIgnoreCase).ToList();
            Object preferred = SceneCatalog(catalogType);
            if (preferred != null && catalogs.Remove(preferred)) catalogs.Insert(0, preferred);
            return catalogs;
        }

        /// <summary>The catalog of that type the open scene actually uses, if any.</summary>
        public static Object SceneCatalog(Type catalogType)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            if (catalogType == typeof(InventoryItemCatalog))
                foreach (InventoryV3Controller controller in InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(scene))
                {
                    Object catalog = new SerializedObject(controller).FindProperty("itemCatalog")?.objectReferenceValue;
                    if (catalog != null) return catalog;
                }
            if (catalogType == typeof(InventoryRecipeCatalog))
                foreach (InventoryWorkbench workbench in InventoryV3HelperStatus.FindInScene<InventoryWorkbench>(scene))
                {
                    Object catalog = new SerializedObject(workbench).FindProperty("recipeCatalog")?.objectReferenceValue;
                    if (catalog != null) return catalog;
                }
            if (catalogType == typeof(InventoryStatusEffectCatalog)) return InventoryV3StatusEffectLibrary.Catalog;
            // Any other kind (the modification catalog): the first one a scene component holds.
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null) continue;
                    SerializedProperty property = new SerializedObject(behaviour).GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null &&
                            catalogType.IsInstanceOfType(property.objectReferenceValue))
                            return property.objectReferenceValue;
                }
            return null;
        }

        /// <summary>True when the asset is listed in at least one catalog of its kind (or its kind has no catalog).</summary>
        public static bool IsInAnyCatalog(Object definition)
        {
            Type catalogType = InventoryV3ContentAuthoring.CatalogTypeFor(definition);
            if (catalogType == null) return true;
            return AssetDatabase.FindAssets("t:" + catalogType.Name)
                .Select(guid => AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), catalogType))
                .Any(catalog => catalog != null && InventoryV3ContentAuthoring.CatalogContains(catalog, definition));
        }

        /// <summary>Makes sure a folder path exists under Assets, creating each missing part.</summary>
        public static string EnsureFolder(string path)
        {
            path = (path ?? string.Empty).Replace('\\', '/').TrimEnd('/');
            if (!path.StartsWith("Assets", StringComparison.Ordinal)) path = "Assets/" + path.TrimStart('/');
            if (AssetDatabase.IsValidFolder(path)) return path;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
            return path;
        }

        /// <summary>The content folder suggested the first time (Assets/[Product name]/Inventory).</summary>
        public static string SuggestedContentFolder()
        {
            string product = string.Concat((PlayerSettings.productName ?? "Game").Where(c => char.IsLetterOrDigit(c) || c == ' ')).Trim();
            if (string.IsNullOrEmpty(product)) product = "Game";
            return "Assets/" + product + "/Inventory";
        }

        public static string FileName(string name)
        {
            string clean = string.Concat((name ?? string.Empty).Where(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0)).Trim();
            return string.IsNullOrEmpty(clean) ? "New Content" : clean;
        }
    }

    /// <summary>
    /// "Used by": which content and scene objects point at an asset. Built once per project/scene change from the Inventory V3
    /// definitions and the Inventory V3 components in the open scene (other components are skipped to keep it fast).
    /// </summary>
    public static class InventoryV3ReferenceIndex
    {
        private static Dictionary<Object, List<Object>> index;
        private static int revision = -1;

        public static IReadOnlyList<Object> UsedBy(Object target)
        {
            if (target == null) return Array.Empty<Object>();
            Ensure();
            return index.TryGetValue(target, out List<Object> users) ? users : (IReadOnlyList<Object>)Array.Empty<Object>();
        }

        public static void Invalidate() => revision = -1;

        private static void Ensure()
        {
            if (index != null && revision == InventoryV3ProjectScanner.Revision) return;
            revision = InventoryV3ProjectScanner.Revision;
            index = new Dictionary<Object, List<Object>>();
            foreach (Object asset in InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.All)) Scan(asset, asset);
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null) continue;
                    string ns = behaviour.GetType().Namespace ?? string.Empty;
                    if (!ns.StartsWith("MalbersAnimations.InventorySystem.V3", StringComparison.Ordinal)) continue;
                    Scan(behaviour, behaviour.gameObject);
                }
        }

        private static void Scan(Object source, Object owner)
        {
            var serialized = new SerializedObject(source);
            SerializedProperty property = serialized.GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                Object value = property.objectReferenceValue;
                if (value == null || value == source || !EditorUtility.IsPersistent(value) || property.name == "m_Script") continue;
                if (!index.TryGetValue(value, out List<Object> users)) index[value] = users = new List<Object>();
                if (!users.Contains(owner)) users.Add(owner);
            }
        }
    }
}
