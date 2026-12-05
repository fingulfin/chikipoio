using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.Items;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Utilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public static class InventoryV3DemoConfigurator
    {
        private static readonly string Root = InventoryV3PackagePaths.Root;
        private static readonly string ItemRoot = Root + "/Data/Items";
        private static readonly string RecipeRoot = Root + "/Data/Recipes";
        private static readonly string ThemeRoot = Root + "/Data/Themes";
        private static readonly string CurrencyRoot = Root + "/Data/Currencies";
        private static readonly string LootRoot = Root + "/Data/Loot";
        private static readonly string VendorRoot = Root + "/Data/Vendors";
        private static readonly string MaterialRoot = Root + "/Data/Materials";
        private static readonly string EquipmentRoot = Root + "/Data/Equipment";
        private static readonly string ActionRoot = Root + "/Data/Actions";
        private static readonly string EquipmentPrefabRoot = Root + "/Prefabs/Equipment";
        private static readonly string IconRoot = Root + "/Art/Icons/";
        private static readonly string DemoVisualRoot = Root + "/Prefabs/Demo/Visuals/";
        // Animal Controller's own Steve, stripped to a visual by EnsureSanitizedVisual.
        // World height of a merchant's name: just above the head of the Steve model they use.
        private const float VendorLabelHeight = 2.15f;
        // World scale of the Malbers chest model on the demo's chests.
        private const float ChestModelScale = 1.15f;
        private const string VendorVisualPath ="Assets/Malbers Animations/Animal Controller/Human/Old Prefabs/Steve (Old).prefab";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Demo/Configure Functional Demo")]
        public static void ConfigureDemoScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "InventoryV3Demo")
            {
                Debug.LogError("[Inventory V3] Open InventoryV3Demo before running the configurator.");
                return;
            }

            Canvas canvas = Resources.FindObjectsOfTypeAll<Canvas>()
                .FirstOrDefault(candidate => candidate.gameObject.scene == scene && candidate.name == "Inventory V3 Canvas");
            if (canvas == null)
            {
                Debug.LogError("[Inventory V3] Inventory V3 Canvas was not found.");
                return;
            }

            ConfigureSuperItemCatalogData();

            EnsureFolder(Root + "/Data");
            EnsureFolder(ItemRoot);
            EnsureFolder(RecipeRoot);
            EnsureFolder(ThemeRoot);
            EnsureFolder(CurrencyRoot);
            EnsureFolder(LootRoot);
            EnsureFolder(VendorRoot);
            EnsureFolder(MaterialRoot);
            EnsureFolder(EquipmentRoot);
            EnsureFolder(ActionRoot);
            EnsureFolder(Root + "/Prefabs");
            EnsureFolder(EquipmentPrefabRoot);
            CreateEquipmentTestPrefabs();

            InventoryEquipmentProfile equipmentProfile = CreateEquipmentProfile();
            InventoryEquipmentSlotDefinition mainHandSlot = equipmentProfile.Find("main-hand");
            InventoryEquipmentSlotDefinition chestSlot = equipmentProfile.Find("chest");

            InventoryItemDefinition apple = CreateOrUpdateItem(
                "Red Apple", "malbers.v3.demo.red-apple", "A crisp field apple. Restores a small amount of health when used.",
                "Apple.png", InventoryItemCategory.Consumable, InventoryItemRarity.Common, true, 20, 0.2f, true, true,
                "Restore 10 health.", InventoryEquipmentSlot.None, true, true, 6, 2);
            InventoryItemDefinition sword = CreateOrUpdateItem(
                "Iron Sword", "malbers.v3.demo.iron-sword", "A dependable iron blade intended for close combat.",
                "Sword.png", InventoryItemCategory.Weapon, InventoryItemRarity.Rare, false, 1, 4f, false, true,
                string.Empty, InventoryEquipmentSlot.MainHand, true, true, 180, 75, 100, mainHandSlot);
            InventoryItemDefinition ore = CreateOrUpdateItem(
                "Iron Ore", "malbers.v3.demo.iron-ore", "Raw crafting material gathered from mineral deposits.",
                "OreItem.png", InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 50, 0.5f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, 12, 4);
            InventoryItemDefinition axe = CreateOrUpdateItem(
                "Woodcutter Axe", "malbers.v3.demo.woodcutter-axe", "A balanced tool that can also serve as a simple weapon.",
                "Axe.png", InventoryItemCategory.Weapon, InventoryItemRarity.Uncommon, false, 1, 3.2f, false, true,
                string.Empty, InventoryEquipmentSlot.MainHand, true, true, 90, 35, 80, mainHandSlot);
            InventoryItemDefinition key = CreateOrUpdateItem(
                "Ancient Key", "malbers.v3.demo.ancient-key", "An old key marked with an unfamiliar crest.",
                "KeyItem.png", InventoryItemCategory.KeyItem, InventoryItemRarity.Legendary, false, 1, 0.1f, false, false,
                string.Empty, InventoryEquipmentSlot.None, false, false, 180, 0);
            InventoryItemDefinition potion = CreateOrUpdateItem(
                "Health Potion", "malbers.v3.demo.health-potion", "A concentrated restorative potion for difficult journeys.",
                "BakedApple.png", InventoryItemCategory.Consumable, InventoryItemRarity.Epic, true, 10, 0.35f, true, true,
                "Restore 35 health.", InventoryEquipmentSlot.None, true, true, 25, 12);
            InventoryItemDefinition wood = CreateOrUpdateItem(
                "Wood Log", "malbers.v3.demo.wood-log", "Dry timber used as fuel and a basic crafting material.",
                "LowPolyLog.png", InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 50, 0.6f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, 5, 2);
            InventoryItemDefinition meat = CreateOrUpdateItem(
                "Raw Meat", "malbers.v3.demo.raw-meat", "Fresh meat suitable for campfire recipes.",
                "MeatItem.png", InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 0.4f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, 14, 5);
            InventoryItemDefinition bakedApple = CreateOrUpdateItem(
                "Baked Apple", "malbers.v3.demo.baked-apple", "A warm snack that restores health over time.",
                "BakedApple.png", InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 20, 0.25f, true, true,
                "Restore 18 health over time.", InventoryEquipmentSlot.None, true, true, 18, 7);
            InventoryItemDefinition stew = CreateOrUpdateItem(
                "Hearty Stew", "malbers.v3.demo.hearty-stew", "A filling stew that restores health and stamina.",
                "MeatItem.png", InventoryItemCategory.Consumable, InventoryItemRarity.Rare, true, 10, 0.6f, true, true,
                "Restore 45 health and stamina.", InventoryEquipmentSlot.None, true, true, 42, 16);
            InventoryItemDefinition roast = CreateOrUpdateItem(
                "Perfect Roast", "malbers.v3.demo.perfect-roast", "Perfectly timed roast with enhanced restorative effects.",
                "MeatItem.png", InventoryItemCategory.Consumable, InventoryItemRarity.Epic, true, 10, 0.5f, true, true,
                "Restore 70 health and stamina.", InventoryEquipmentSlot.None, true, true, 80, 30);
            InventoryItemDefinition bow = CreateOrUpdateItem(
                "Hunter Bow", "malbers.v3.demo.hunter-bow", "A rare hunting bow recovered from a bandit cache.",
                "bow.png", InventoryItemCategory.Weapon, InventoryItemRarity.Rare, false, 1, 2.8f, false, true,
                string.Empty, InventoryEquipmentSlot.MainHand, true, true, 260, 110, 100, mainHandSlot);
            InventoryItemDefinition armour = CreateOrUpdateItem(
                "Hunter Armour", "malbers.v3.demo.hunter-armour", "Reinforced hunter armour offering reliable protection.",
                "Bar 1.png", InventoryItemCategory.Armour, InventoryItemRarity.Rare, false, 1, 6.5f, false, true,
                string.Empty, InventoryEquipmentSlot.Chest, true, true, 420, 180, 150, chestSlot);
            InventoryItemDefinition pauldron = CreateOrUpdateItem(
                "Scout Pauldron", "malbers.v3.demo.scout-pauldron", "A lightweight unskinned shoulder guard used to verify anchor-based equipment.",
                "Bar 1.png", InventoryItemCategory.Armour, InventoryItemRarity.Uncommon, false, 1, 1.2f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, 120, 45, 90, equipmentProfile.Find("right-shoulder"));
            InventoryItemDefinition arrows = CreateOrUpdateItem(
                "Hunting Arrows", "malbers.v3.demo.hunting-arrows", "Straight shafts with iron tips. About half can be picked up again after a shot.",
                "bow.png", InventoryItemCategory.Ammo, InventoryItemRarity.Common, true, 99, 0.05f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, 3, 1);

            var definitions = new[]
            {
                apple, sword, ore, axe, key, potion, wood, meat, bakedApple, stew, roast, bow, armour, pauldron, arrows
            };
            ConfigureDemoActions(apple, potion, stew, roast, sword, axe, bow);
            InventoryItemCatalog catalog = LoadOrCreate<InventoryItemCatalog>(Root + "/Data/InventoryV3DemoCatalog.asset");
            catalog.EditorSetItems(definitions);
            EditorUtility.SetDirty(catalog);

            InventoryRecipeDefinition bakedAppleRecipe = CreateOrUpdateRecipe(
                "BakedAppleRecipe", "malbers.v3.demo.recipe.baked-apple", "Baked Apple",
                "Warm snack that restores health over time.", bakedApple, potion, 1,
                new[] { new InventoryRecipeIngredient(apple, 2), new InventoryRecipeIngredient(wood, 1) }, 2f, false);
            InventoryRecipeDefinition stewRecipe = CreateOrUpdateRecipe(
                "HeartyStewRecipe", "malbers.v3.demo.recipe.hearty-stew", "Hearty Stew",
                "Slow-cooked meat and herbs for a restorative meal.", stew, roast, 1,
                new[] { new InventoryRecipeIngredient(meat, 2), new InventoryRecipeIngredient(wood, 1) }, 3f, true);
            InventoryRecipeDefinition tonicRecipe = CreateOrUpdateRecipe(
                "HealthTonicRecipe", "malbers.v3.demo.recipe.health-tonic", "Health Tonic",
                "Refine fruit and minerals into a concentrated tonic.", potion, potion, 1,
                new[] { new InventoryRecipeIngredient(apple, 1), new InventoryRecipeIngredient(ore, 1) }, 2.5f, true);
            InventoryRecipeDefinition roastRecipe = CreateOrUpdateRecipe(
                "PerfectRoastRecipe", "malbers.v3.demo.recipe.perfect-roast", "Perfect Roast",
                "A demanding roast whose quality depends on precise timing.", roast, roast, 1,
                new[] { new InventoryRecipeIngredient(meat, 3), new InventoryRecipeIngredient(wood, 2) }, 3.5f, true);
            bakedAppleRecipe.EditorSetPresentation(InventoryItemRarity.Common, InventoryRecipeDifficulty.Easy,
                InventoryCookingPolicy.OneWayTiming);
            stewRecipe.EditorSetPresentation(InventoryItemRarity.Uncommon, InventoryRecipeDifficulty.Normal,
                InventoryCookingPolicy.OscillatingTiming);
            tonicRecipe.EditorSetPresentation(InventoryItemRarity.Rare, InventoryRecipeDifficulty.Normal,
                InventoryCookingPolicy.InstantChance, 0.2f);
            roastRecipe.EditorSetPresentation(InventoryItemRarity.Epic, InventoryRecipeDifficulty.Expert,
                InventoryCookingPolicy.OscillatingTiming);
            InventoryRecipeCatalog recipeCatalog = LoadOrCreate<InventoryRecipeCatalog>(
                Root + "/Data/InventoryV3DemoRecipeCatalog.asset");
            recipeCatalog.EditorSetRecipes(new[] { bakedAppleRecipe, stewRecipe, tonicRecipe, roastRecipe });
            EditorUtility.SetDirty(recipeCatalog);

            InventoryItemDefinition recipeScroll = CreateOrUpdateItem(
                "Baked Apple Recipe", "malbers.v3.demo.baked-apple-recipe",
                "A field recipe describing how to bake apples over a small fire.",
                "BakedApple.png", InventoryItemCategory.Recipe, InventoryItemRarity.Uncommon,
                false, 1, 0.05f, true, false, "Learn the Baked Apple recipe.",
                InventoryEquipmentSlot.None, true, false);
            recipeScroll.EditorSetRecipeToLearn(bakedAppleRecipe);
            EditorUtility.SetDirty(recipeScroll);
            catalog.EditorSetItems(definitions.Concat(new[] { recipeScroll }));
            EditorUtility.SetDirty(catalog);

            InventoryCurrencyDefinition gold = LoadOrCreate<InventoryCurrencyDefinition>($"{CurrencyRoot}/Gold.asset");
            gold.EditorSetData("malbers.v3.currency.gold", "Gold", null, 999999, 1f);
            InventoryCurrencyDefinition silver = LoadOrCreate<InventoryCurrencyDefinition>($"{CurrencyRoot}/Silver.asset");
            silver.EditorSetData("malbers.v3.currency.silver", "Silver", null, 9999999, 0.1f);
            InventoryCurrencyDefinition bronze = LoadOrCreate<InventoryCurrencyDefinition>($"{CurrencyRoot}/Bronze.asset");
            bronze.EditorSetData("malbers.v3.currency.bronze", "Bronze", null, 99999999, 0.025f);
            InventoryCurrencyDefinition token = LoadOrCreate<InventoryCurrencyDefinition>($"{CurrencyRoot}/GuildToken.asset");
            token.EditorSetData("malbers.v3.currency.guild-token", "Guild Token", null, 9999, 5f);
            InventoryCurrencyDefinition[] currencies = { gold, silver, bronze, token };
            foreach (InventoryCurrencyDefinition currency in currencies) EditorUtility.SetDirty(currency);

            InventoryCurrencyAccount currencyAccount = canvas.GetComponent<InventoryCurrencyAccount>();
            if (currencyAccount == null) currencyAccount = Undo.AddComponent<InventoryCurrencyAccount>(canvas.gameObject);
            currencyAccount.EditorConfigure("inventory-v3-demo-player", currencies, new[]
            {
                new InventoryCurrencySeed(gold, 500),
                new InventoryCurrencySeed(silver, 2500),
                new InventoryCurrencySeed(bronze, 10000),
                new InventoryCurrencySeed(token, 5)
            });
            EditorUtility.SetDirty(currencyAccount);

            InventoryUITheme theme = LoadOrCreate<InventoryUITheme>(ThemeRoot + "/InventoryV3FieldTheme.asset");
            theme.EditorSetAssets(
                AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Frame 42.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selectors.png"));
            EditorUtility.SetDirty(theme);

            InventoryCapacityProfile capacityProfile = LoadOrCreate<InventoryCapacityProfile>(Root + "/Data/InventoryV3DemoCapacity.asset");
            capacityProfile.EditorSetData(125, 20, 8, new[]
            {
                new InventoryCategoryCapacity(InventoryTabCategory.General, 25),
                new InventoryCategoryCapacity(InventoryTabCategory.Weapons, 25),
                new InventoryCategoryCapacity(InventoryTabCategory.Armour, 25),
                new InventoryCategoryCapacity(InventoryTabCategory.Resources, 25),
                new InventoryCategoryCapacity(InventoryTabCategory.KeyItems, 25)
            });
            EditorUtility.SetDirty(capacityProfile);

            Transform inventoryWindow = canvas.transform.Find("Inventory Window");
            Transform grid = inventoryWindow?.Find("Inventory Grid Panel/Slot Grid");
            if (inventoryWindow == null || grid == null || grid.childCount < 20)
            {
                Debug.LogError("[Inventory V3] The primary inventory hierarchy is incomplete.");
                return;
            }

            InventoryV3Controller controller = canvas.GetComponent<InventoryV3Controller>();
            if (controller == null)
            {
                controller = Undo.AddComponent<InventoryV3Controller>(canvas.gameObject);
            }

            var views = new InventorySlotView[20];
            Transform iconTemplate = grid.GetChild(0).Find("Item Icon");
            Transform quantityTemplate = grid.GetChild(0).Find("Quantity");
            if (iconTemplate == null || quantityTemplate == null)
            {
                Debug.LogError("[Inventory V3] Slot 1 cannot be used as the empty-slot visual template.");
                return;
            }

            for (int i = 0; i < views.Length; i++)
            {
                Transform slot = grid.GetChild(i);
                Image background = slot.GetComponent<Image>();
                Button button = slot.GetComponent<Button>();
                if (button == null)
                {
                    button = Undo.AddComponent<Button>(slot.gameObject);
                }

                button.targetGraphic = background;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.Automatic;
                button.navigation = navigation;

                InventorySlotView view = slot.GetComponent<InventorySlotView>();
                if (view == null)
                {
                    view = Undo.AddComponent<InventorySlotView>(slot.gameObject);
                }

                Transform itemIconTransform = EnsureChildClone(slot, iconTemplate);
                Transform quantityTransform = EnsureChildClone(slot, quantityTemplate);
                Image itemIcon = itemIconTransform.GetComponent<Image>();
                Text quantity = quantityTransform.GetComponent<Text>();
                Text index = slot.Find("Index")?.GetComponent<Text>();
                if (itemIcon == null || quantity == null || index == null)
                {
                    Debug.LogError($"[Inventory V3] Slot {i + 1} is missing a required visual reference.");
                    return;
                }

                itemIcon.gameObject.SetActive(true);
                itemIcon.enabled = i < 8;
                quantity.gameObject.SetActive(i < 8);
                Transform placeholder = itemIcon.transform.Find("Item Initial");
                if (placeholder != null)
                {
                    placeholder.gameObject.SetActive(false);
                }

                Transform staticSelection = slot.Find("Production Selection Corners");
                if (staticSelection != null)
                {
                    staticSelection.gameObject.SetActive(false);
                }

                // "Production Rarity Edge" is a static mockup duplicate of the code-driven "Runtime Rarity Edge"
                // (identical top bar, but with a baked colour). Left active it paints a colour on every slot,
                // including empty ones, so turn it off — only the runtime edge should be visible.
                Transform staticRarity = slot.Find("Production Rarity Edge");
                if (staticRarity != null)
                {
                    staticRarity.gameObject.SetActive(false);
                }

                Transform legacySelection = slot.Find("Runtime Selection Corners");
                if (legacySelection != null)
                {
                    Undo.DestroyObjectImmediate(legacySelection.gameObject);
                }

                Image runtimeSelection = EnsureImage(slot, "Runtime Selection Frame");
                Stretch(runtimeSelection.rectTransform, 0f);
                runtimeSelection.sprite = null;
                runtimeSelection.color = Color.clear;
                runtimeSelection.preserveAspect = false;
                runtimeSelection.raycastTarget = false;
                runtimeSelection.enabled = false;
                EnsureSelectionLineFrame(runtimeSelection.rectTransform, theme.SelectedSlotColor);

                Image rarityEdge = EnsureImage(slot, "Runtime Rarity Edge");
                RectTransform rarityRect = rarityEdge.rectTransform;
                rarityRect.anchorMin = new Vector2(0f, 1f);
                rarityRect.anchorMax = new Vector2(1f, 1f);
                rarityRect.pivot = new Vector2(0.5f, 1f);
                rarityRect.anchoredPosition = Vector2.zero;
                rarityRect.sizeDelta = new Vector2(0f, 3f);
                rarityEdge.raycastTarget = false;
                rarityEdge.enabled = false;

                Image equippedIndicator = EnsureEquippedIndicator(slot);
                view.EditorConfigure(i, button, background, itemIcon, quantity, index, runtimeSelection, rarityEdge, equippedIndicator);
                EditorUtility.SetDirty(view);
                views[i] = view;
            }

            Image preview = inventoryWindow.Find("Item Details Panel/Item Preview/Production Item Artwork")?.GetComponent<Image>();
            Text detailsLabel = inventoryWindow.Find("Item Details Panel/Details Label")?.GetComponent<Text>();
            Text itemName = inventoryWindow.Find("Item Details Panel/Item Name")?.GetComponent<Text>();
            Text subtitle = EnsureItemSubtitle(inventoryWindow.Find("Item Details Panel"), itemName);
            Text itemType = inventoryWindow.Find("Item Details Panel/Item Type")?.GetComponent<Text>();
            Text description = (inventoryWindow.Find("Item Details Panel/Description") ??
                                inventoryWindow.Find("Item Details Panel/Description Viewport/Description"))?.GetComponent<Text>();
            Text stats = inventoryWindow.Find("Item Details Panel/Stats")?.GetComponent<Text>();
            Text capacity = inventoryWindow.Find("Header/Capacity")?.GetComponent<Text>();
            Text weight = inventoryWindow.Find("Category Rail/Carry Weight")?.GetComponent<Text>();
            Button use = inventoryWindow.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(button => button.name == "Use Button");
            Button drop = inventoryWindow.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(button => button.name == "Drop Button");
            Button sort = inventoryWindow.Find("Inventory Grid Panel/Sort Button")?.GetComponent<Button>();
            PagerControls inventoryPager = EnsurePager(grid, "Inventory Pager");

            if (new Object[] { preview, detailsLabel, itemName, itemType, description, stats, capacity, weight, use, drop, sort }
                .Any(reference => reference == null))
            {
                Debug.LogError("[Inventory V3] One or more primary inventory references are missing.");
                return;
            }

            var seeds = new[]
            {
                new InventorySeedEntry(apple, 12),
                new InventorySeedEntry(sword, 1),
                new InventorySeedEntry(ore, 16),
                new InventorySeedEntry(axe, 1),
                new InventorySeedEntry(key, 1),
                new InventorySeedEntry(potion, 4),
                new InventorySeedEntry(wood, 8),
                new InventorySeedEntry(meat, 6)
                ,new InventorySeedEntry(armour, 1)
                ,new InventorySeedEntry(pauldron, 1)
                ,new InventorySeedEntry(recipeScroll, 1)
                ,new InventorySeedEntry(arrows, 24)
            };

            controller.EditorConfigure(
                capacityProfile.GlobalCapacity, catalog, theme, views, seeds, preview, detailsLabel, itemName, subtitle, itemType, description, stats,
                capacity, weight, use, drop, sort, capacityProfile,
                inventoryPager.Previous, inventoryPager.Next, inventoryPager.Label);
            EditorUtility.SetDirty(controller);

            if (!ConfigureLoadout(canvas.transform, controller, capacityProfile, new[] { apple, sword, ore, axe }))
            {
                return;
            }

            InventoryLoadoutController loadout = canvas.GetComponent<InventoryLoadoutController>();
            loadout.EditorConfigureEquipmentProfile(equipmentProfile);
            if (!ConfigureFeatureShowcase(
                    canvas.transform, controller, loadout, recipeCatalog,
                    new[] { potion, sword, armour, key }, currencyAccount, currencies))
            {
                return;
            }

            InventoryFeatureShowcaseController featureShowcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
            if (!ConfigureProductionShell(canvas.transform, controller, loadout, featureShowcase))
            {
                return;
            }

            ConfigureMalbersPlayer(canvas, controller, loadout, equipmentProfile);

            ConfigureWorldDemo(
                canvas, controller, featureShowcase, catalog,
                apple, sword, ore, potion, wood, meat, bow, armour, key,
                currencyAccount, gold, silver, bronze, token);
            EnsureSingleAudioListener();
            PolishProductionPrefabPeripheralUI();
            // Bows and arrows: ammo type, Broadhead Arrows, V3 arrows and their catalog links (the steps above rewrite the
            // item catalog and the Weapon Smith, so this runs after them).
            Debug.Log("[Inventory V3] " + InventoryV3DemoBows.ApplyData());
            // Paired armour: Leather Boots and Leather Gloves, also re-listed after the catalog and Weapon Smith are rewritten.
            Debug.Log("[Inventory V3] " + InventoryV3DemoPairedArmour.ApplyData());
            EnsureDemoInBuildSettings(scene.path);

            PrefabUtility.RecordPrefabInstancePropertyModifications(canvas.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[Inventory V3] Production demo configured: inventory, loadout, utilities, chest, commerce, crafting, loot, wallet, notifications, persistence, and interaction states wired.",
                controller);
        }

        private static void ConfigureSuperItemCatalogData()
        {
            MalbersSuperItemCatalog itemCatalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(
                Root + "/Data/InventoryV3SuperItemCatalog.asset");
            if (itemCatalog == null) return;
            var serialized = new SerializedObject(itemCatalog);
            SerializedProperty entries = serialized.FindProperty("entries");
            if (entries == null) return;
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("inventoryItemId")?.stringValue != "malbers.v3.demo.hunter-bow")
                    continue;
                entry.FindPropertyRelative("twoHanded").boolValue = true;
                break;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(itemCatalog);
        }

        private static void EnsureSingleAudioListener()
        {
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
            AudioListener authority = Camera.main != null ? Camera.main.GetComponent<AudioListener>() : null;
            if (authority == null) authority = listeners.FirstOrDefault(value => value != null && value.enabled && value.gameObject.activeInHierarchy)
                                              ?? listeners.FirstOrDefault(value => value != null);
            foreach (AudioListener listener in listeners)
            {
                if (listener == null) continue;
                bool shouldEnable = listener == authority;
                if (listener.enabled == shouldEnable) continue;
                Undo.RecordObject(listener, "Configure Inventory V3 audio listener");
                listener.enabled = shouldEnable;
                EditorUtility.SetDirty(listener);
            }
        }

        private static void EnsureDemoInBuildSettings(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return;
            var scenes = EditorBuildSettings.scenes.ToList();
            int index = scenes.FindIndex(entry => entry.path == scenePath);
            if (index >= 0)
            {
                if (!scenes[index].enabled) scenes[index] = new EditorBuildSettingsScene(scenePath, true);
            }
            else
            {
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void ConfigureWorldDemo(
            Canvas canvas,
            InventoryV3Controller inventory,
            InventoryFeatureShowcaseController showcase,
            InventoryItemCatalog catalog,
            InventoryItemDefinition apple,
            InventoryItemDefinition sword,
            InventoryItemDefinition ore,
            InventoryItemDefinition potion,
            InventoryItemDefinition wood,
            InventoryItemDefinition meat,
            InventoryItemDefinition bow,
            InventoryItemDefinition armour,
            InventoryItemDefinition key,
            InventoryCurrencyAccount account,
            InventoryCurrencyDefinition gold,
            InventoryCurrencyDefinition silver,
            InventoryCurrencyDefinition bronze,
            InventoryCurrencyDefinition token)
        {
            GameObject legacyTestSetup = GameObject.Find("V3 Test Setup");
            if (legacyTestSetup != null) legacyTestSetup.SetActive(false);
            InventoryChestCoordinator chestCoordinator = canvas.GetComponent<InventoryChestCoordinator>();
            Camera camera = Camera.main;

            InventoryLootTable lootTable = LoadOrCreate<InventoryLootTable>($"{LootRoot}/BanditCache.asset");
            lootTable.EditorSetData(new[]
            {
                new InventoryLootTableEntry(ore, 4f, 2, 8),
                new InventoryLootTableEntry(potion, 2f, 1, 2),
                new InventoryLootTableEntry(bow, 0.5f, 1, 1)
            }, 2, 3, false);
            lootTable.EditorSetContract("malbers.v3.loot.bandit-cache", InventoryLootStrategy.WeightedRolls);
            EditorUtility.SetDirty(lootTable);

            InventoryVendorDefinition vendorDefinition = LoadOrCreate<InventoryVendorDefinition>($"{VendorRoot}/FieldMerchant.asset");
            vendorDefinition.EditorSetData("malbers.v3.vendor.field-merchant", "Field Merchant", new[]
            {
                new InventoryVendorEntryDefinition(potion, 12, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 25), new InventoryCurrencyPrice(silver, 250), new InventoryCurrencyPrice(bronze, 1000) }),
                new InventoryVendorEntryDefinition(sword, 2, InventoryCurrencyRequirementMode.All,
                    new[] { new InventoryCurrencyPrice(gold, 150), new InventoryCurrencyPrice(token, 2) }),
                new InventoryVendorEntryDefinition(armour, 1, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 420), new InventoryCurrencyPrice(silver, 4200) }),
                new InventoryVendorEntryDefinition(key, 1, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(token, 3) })
            });
            EditorUtility.SetDirty(vendorDefinition);

            InventoryVendorDefinition weaponVendorDefinition = LoadOrCreate<InventoryVendorDefinition>($"{VendorRoot}/WeaponSmith.asset");
            weaponVendorDefinition.EditorSetData("malbers.v3.vendor.weapon-smith", "Weapon Smith", new[]
            {
                new InventoryVendorEntryDefinition(sword, 4, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 150), new InventoryCurrencyPrice(silver, 1500) }),
                new InventoryVendorEntryDefinition(bow, 3, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 120), new InventoryCurrencyPrice(token, 1) })
            });
            EditorUtility.SetDirty(weaponVendorDefinition);
            InventoryVendorDefinition supplyVendorDefinition = LoadOrCreate<InventoryVendorDefinition>($"{VendorRoot}/SupplyTrader.asset");
            supplyVendorDefinition.EditorSetData("malbers.v3.vendor.supply-trader", "Supply Trader", new[]
            {
                new InventoryVendorEntryDefinition(potion, -1, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 25), new InventoryCurrencyPrice(bronze, 1000) }),
                new InventoryVendorEntryDefinition(ore, 25, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(silver, 80) }),
                new InventoryVendorEntryDefinition(wood, 30, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(bronze, 120) })
            });
            EditorUtility.SetDirty(supplyVendorDefinition);

            Transform root = GameObject.Find("Inventory V3 World Demo")?.transform;
            if (root == null)
            {
                var rootObject = new GameObject("Inventory V3 World Demo");
                Undo.RegisterCreatedObjectUndo(rootObject, "Create Inventory V3 world demo");
                root = rootObject.transform;
            }

            ConfigureDemoEnvironment(root);

            ConfigureInteractionPrompt(canvas, camera);

            Material teal = LoadOrCreateMaterial("ChestTeal", new Color32(24, 104, 102, 255), 0.22f, 0.56f);
            Material steel = LoadOrCreateMaterial("PickupSteel", new Color32(95, 137, 148, 255), 0.75f, 0.68f);
            Material leather = LoadOrCreateMaterial("LootLeather", new Color32(105, 53, 45, 255), 0.05f, 0.28f);
            Material brass = LoadOrCreateMaterial("VendorBrass", new Color32(166, 111, 42, 255), 0.62f, 0.58f);
            Material ember = LoadOrCreateMaterial("CampfireEmber", new Color32(207, 68, 24, 255), 0.05f, 0.38f,
                new Color(2.4f, 0.34f, 0.04f));
            Material goldCoin = LoadOrCreateMaterial("CurrencyGold", new Color32(238, 183, 55, 255), 0.85f, 0.72f);
            Material silverCoin = LoadOrCreateMaterial("CurrencySilver", new Color32(177, 198, 207, 255), 0.9f, 0.78f);
            Material bronzeCoin = LoadOrCreateMaterial("CurrencyBronze", new Color32(181, 105, 54, 255), 0.78f, 0.58f);
            Material tokenCoin = LoadOrCreateMaterial("CurrencyToken", new Color32(115, 224, 192, 255), 0.7f, 0.68f);

            // The playground environment is the floor; the old switched-off Ground slab is no longer built.
            RemovePlaceholders(root, "Ground");

            ConfigureChestObject(root, "Chest - General", new Vector3(5.22f, 0f, 5.26f),
                "inventory-v3-demo-general", catalog, chestCoordinator,
                new[] { new InventorySeedEntry(potion, 3), new InventorySeedEntry(apple, 10) }, teal, "GENERAL CACHE");
            ConfigureChestObject(root, "Chest - Weapons", new Vector3(-0.61f, 0f, 2.31f),
                "inventory-v3-demo-weapons", catalog, chestCoordinator,
                new[] { new InventorySeedEntry(sword, 1), new InventorySeedEntry(bow, 1) }, teal, "WEAPON LOCKER");
            ConfigureChestObject(root, "Chest - Resources", new Vector3(3.21f, 0f, 2.36f),
                "inventory-v3-demo-resources", catalog, chestCoordinator,
                new[] { new InventorySeedEntry(ore, 20), new InventorySeedEntry(wood, 12), new InventorySeedEntry(meat, 5) }, teal, "SUPPLY CRATE");

            GameObject pickupObject = EnsureWorldPrimitive(root, "World Pickup - Iron Ore", PrimitiveType.Sphere,
                new Vector3(8.6f, 0.15f, 26.5f), Vector3.one * 0.45f);
            InventoryWorldItem pickup = EnsureComponent<InventoryWorldItem>(pickupObject);
            SetMaterial(pickupObject, steel);
            EnsureSanitizedVisual(
                pickupObject, DemoVisualRoot + "Iron Ore Visual.prefab",
                Vector3.zero, Vector3.one * 1.35f);
            EnsureWorldLabel(pickupObject.transform, "IRON ORE", 1.25f, new Color32(135, 221, 214, 255));
            pickup.EditorConfigure(ore, 5, inventory);
            ConfigureMalbersCollectable(pickupObject, pickup);
            EnsureInteractable(pickupObject, InventoryInteractionKind.Item, "Pick up Iron Ore", "Adds five ore to the active inventory.", pickup);

            ConfigureCurrencyPickup(root, "Currency Pickup - Gold", new Vector3(8.4f, 0.05f, 28.2f),
                account, gold, 100, showcase, goldCoin);
            ConfigureCurrencyPickup(root, "Currency Pickup - Silver", new Vector3(9.5f, 0.05f, 28.2f),
                account, silver, 250, showcase, silverCoin);
            ConfigureCurrencyPickup(root, "Currency Pickup - Bronze", new Vector3(10.6f, 0.05f, 28.2f),
                account, bronze, 1000, showcase, bronzeCoin);
            ConfigureCurrencyPickup(root, "Currency Pickup - Guild Token", new Vector3(11.7f, 0.05f, 28.2f),
                account, token, 2, showcase, tokenCoin);

            GameObject lootObject = EnsureWorldPrimitive(root, "Loot Bag - Bandit Cache", PrimitiveType.Capsule,
                new Vector3(10.4f, 0.15f, 25.1f), new Vector3(0.65f, 0.45f, 0.65f));
            InventoryLootBag loot = EnsureComponent<InventoryLootBag>(lootObject);
            SetMaterial(lootObject, leather);
            EnsureDetailPrimitive(lootObject.transform, "Leather Tie", PrimitiveType.Cylinder,
                new Vector3(0f, 1.05f, 0f), new Vector3(0.55f, 0.12f, 0.55f), brass);
            EnsureSanitizedVisual(
                lootObject, DemoVisualRoot + "Loot Bag Visual.prefab",
                Vector3.zero, Vector3.one * 1.2f);
            Transform lootVisual = lootObject.transform.Find("Production Visual");
            if (lootVisual != null)
                foreach (Renderer renderer in lootVisual.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterial = leather;
            EnsureWorldLabel(lootObject.transform, "BANDIT CACHE", 1.65f, new Color32(244, 184, 126, 255));
            loot.EditorConfigure(lootTable, showcase, InventoryLootDespawnPolicy.Never, camera != null ? camera.transform : null);
            EnsureInteractable(lootObject, InventoryInteractionKind.Loot, "Open Bandit Cache", "Weighted loot with deterministic table rules.", loot);

            InventoryWorldDropService dropService = canvas.GetComponent<InventoryWorldDropService>();
            ConfigureLootSpawner(root, "Loot Spawner - Scattered", new Vector3(1.6f, 0f, 5.5f), lootTable,
                InventoryLootDelivery.ScatteredWorldDrops, dropService, loot, inventory, ore, potion);
            ConfigureLootSpawner(root, "Loot Spawner - Bag", new Vector3(2.8f, 0f, 5.5f), lootTable,
                InventoryLootDelivery.SingularLootBag, dropService, loot, inventory, ore, potion);
            ConfigureLootSpawner(root, "Loot Spawner - Auto Loot", new Vector3(4f, 0f, 5.5f), lootTable,
                InventoryLootDelivery.DirectAutoLoot, dropService, loot, inventory, ore, potion);

            GameObject vendorObject = EnsureWorldPrimitive(root, "Vendor - Field Merchant", PrimitiveType.Cylinder,
                new Vector3(-10f, 0.05f, 16.73f), new Vector3(0.75f, 1.25f, 0.75f));
            InventoryVendor vendor = EnsureComponent<InventoryVendor>(vendorObject);
            SetMaterial(vendorObject, brass);
            if (EnsureSanitizedVisual(vendorObject,
                    VendorVisualPath,
                    Vector3.zero, new Vector3(1.333f, 0.8f, 1.333f)))
                RemovePlaceholders(vendorObject.transform, "Merchant Head", "Merchant Pack");
            else
            {
                EnsureDetailPrimitive(vendorObject.transform, "Merchant Head", PrimitiveType.Sphere,
                    new Vector3(0f, 1.25f, 0f), Vector3.one * 0.72f, leather);
                EnsureDetailPrimitive(vendorObject.transform, "Merchant Pack", PrimitiveType.Cube,
                    new Vector3(0f, 0.1f, 0.72f), new Vector3(0.85f, 0.65f, 0.35f), teal);
            }
            EnsureWorldLabel(vendorObject.transform, "FIELD MERCHANT", VendorLabelHeight, new Color32(255, 211, 126, 255));
            InventoryShopCameraHook cameraHook = EnsureComponent<InventoryShopCameraHook>(vendorObject);
            Transform shopCameraTransform = vendorObject.transform.Find("Shop Camera");
            if (shopCameraTransform == null)
            {
                var cameraObject = new GameObject("Shop Camera", typeof(Camera));
                Undo.RegisterCreatedObjectUndo(cameraObject, "Create Inventory V3 shop camera");
                shopCameraTransform = cameraObject.transform;
                shopCameraTransform.SetParent(vendorObject.transform, false);
            }
            shopCameraTransform.localPosition = new Vector3(2.8f, 2.1f, -3.4f);
            shopCameraTransform.LookAt(vendorObject.transform.position + Vector3.up * 1.1f);
            Camera shopCamera = shopCameraTransform.GetComponent<Camera>();
            EnsureRenderPipelineCameraData(shopCamera);
            shopCamera.enabled = false;
            shopCamera.depth = camera != null ? camera.depth + 1f : 1f;
            Transform player = GameObject.Find("Steve Player (Inventory V3)")?.transform;
            cameraHook.EditorConfigure(camera, shopCamera, player, vendorObject.transform);
            vendor.EditorConfigure(vendorDefinition, new[] { gold, silver, token }, gold, account, inventory, showcase, cameraHook);
            EnsureInteractable(vendorObject, InventoryInteractionKind.Shop, "Talk to Field Merchant", "Buy, sell, finite stock, and multi-currency pricing.", vendor);
            ConfigureAdditionalVendor(root, "Vendor - Weapon Smith", new Vector3(-9.98f, 0.05f, 11.6f),
                weaponVendorDefinition, new[] { gold, silver, token }, gold, account, inventory, showcase,
                camera, brass, leather);
            ConfigureAdditionalVendor(root, "Vendor - Supply Trader", new Vector3(-7.2f, 0.05f, 19.2f),
                supplyVendorDefinition, new[] { gold, silver, bronze }, gold, account, inventory, showcase,
                camera, teal, leather);

            GameObject cookingObject = EnsureWorldPrimitive(root, "Cooking Station - Campfire", PrimitiveType.Cylinder,
                new Vector3(2.7f, 0f, 7.4f), new Vector3(1.2f, 0.25f, 1.2f));
            InventoryCookingStation cooking = EnsureComponent<InventoryCookingStation>(cookingObject);
            SetMaterial(cookingObject, ember);
            EnsureDetailPrimitive(cookingObject.transform, "Fire Core", PrimitiveType.Sphere,
                new Vector3(0f, 1.3f, 0f), new Vector3(0.48f, 0.9f, 0.48f), ember);
            EnsureDetailPrimitive(cookingObject.transform, "Log A", PrimitiveType.Cube,
                new Vector3(0f, 0.65f, 0f), new Vector3(1.1f, 0.22f, 0.28f), leather);
            Transform logB = EnsureDetailPrimitive(cookingObject.transform, "Log B", PrimitiveType.Cube,
                new Vector3(0f, 0.68f, 0f), new Vector3(1.1f, 0.22f, 0.28f), leather).transform;
            logB.localRotation = Quaternion.Euler(0f, 90f, 0f);
            EnsureWorldLabel(cookingObject.transform, "CAMPFIRE", 2.75f, new Color32(255, 166, 94, 255));
            cooking.EditorConfigure(showcase, 0.15f);
            EnsureInteractable(cookingObject, InventoryInteractionKind.Cooking, "Use Campfire", "Cook recipes manually or use the skip-minigame path.", cooking);

            ConfigureSuperItemPickupExample(root, inventory, steel);

            ConfigureWorldLighting(root);

        }

        private static void ConfigureSuperItemPickupExample(Transform root, InventoryV3Controller inventory, Material material)
        {
            MalbersSuperItemCatalog itemCatalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(
                Root + "/Data/InventoryV3SuperItemCatalog.asset");
            MalbersSuperItemCatalog.Entry entry = itemCatalog?.Entries
                .FirstOrDefault(value => value?.superItemPrefab != null && !string.IsNullOrWhiteSpace(value.inventoryItemId));
            if (entry == null) return;

            GameObject pickup = EnsureWorldPrimitive(root, "Super Item Pickup - Woodcutter Axe", PrimitiveType.Cube,
                new Vector3(7.2f, 0.2f, 26.5f), new Vector3(0.55f, 0.22f, 1.1f));
            SetMaterial(pickup, material);
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0) pickup.layer = itemLayer;

            string prefabPath = AssetDatabase.GetAssetPath(entry.superItemPrefab);
            if (!string.IsNullOrWhiteSpace(prefabPath))
                EnsureSanitizedVisual(pickup, prefabPath, Vector3.zero, Vector3.one);
            EnsureWorldLabel(pickup.transform, "SUPER ITEM PICKUP", 1.25f, new Color32(135, 221, 214, 255));

            Pickable pickable = EnsureComponent<Pickable>(pickup);
            pickable.Collectable = true;
            pickable.AutoPick = false;
            pickable.ByAnimation = false;
            pickable.DestroyOnPick = false;
            pickable.Amount = 1;
            pickable.m_colliders = pickup.GetComponents<Collider>();
            EditorUtility.SetDirty(pickable);

            MalbersSuperItemPickupBridge bridge = EnsureComponent<MalbersSuperItemPickupBridge>(pickup);
            bridge.EditorConfigure(itemCatalog, entry.superItemPrefab, 1, inventory);
            EditorUtility.SetDirty(bridge);
        }

        private static void ConfigureLootSpawner(Transform root, string name, Vector3 position,
            InventoryLootTable table, InventoryLootDelivery delivery, InventoryWorldDropService drops,
            InventoryLootBag bag, InventoryV3Controller inventory, InventoryItemDefinition ore,
            InventoryItemDefinition potion)
        {
            Transform existing = root.Find(name);
            GameObject value = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null)
            {
                Undo.RegisterCreatedObjectUndo(value, "Create Inventory V3 loot spawner");
                value.transform.SetParent(root, false);
            }
            value.transform.position = position;
            InventoryWorldSpawner spawner = EnsureComponent<InventoryWorldSpawner>(value);
            // The table decides what drops; a fixed item list would replace it (INV3-PERIPHERAL-014).
            spawner.EditorConfigure(table, delivery, new InventoryWorldSpawnEntry[0], drops, bag, inventory, value.transform, 1.5f, false, 4200 + (int)delivery);
            EditorUtility.SetDirty(spawner);
        }

        private static void ConfigureAdditionalVendor(Transform root, string name, Vector3 position,
            InventoryVendorDefinition definition, IEnumerable<InventoryCurrencyDefinition> currencies,
            InventoryCurrencyDefinition sellCurrency, InventoryCurrencyAccount account,
            InventoryV3Controller inventory, InventoryFeatureShowcaseController showcase,
            Camera gameplayCamera, Material bodyMaterial, Material detailMaterial)
        {
            GameObject value = EnsureWorldPrimitive(root, name, PrimitiveType.Cylinder, position,
                new Vector3(0.65f, 1.05f, 0.65f));
            SetMaterial(value, bodyMaterial);
            if (EnsureSanitizedVisual(value,
                    VendorVisualPath,
                    Vector3.zero, new Vector3(1.538f, 0.952f, 1.538f)))
                RemovePlaceholders(value.transform, "Merchant Head");
            else
                EnsureDetailPrimitive(value.transform, "Merchant Head", PrimitiveType.Sphere,
                    new Vector3(0f, 1.2f, 0f), Vector3.one * 0.65f, detailMaterial);
            EnsureWorldLabel(value.transform, definition.DisplayName.ToUpperInvariant(), VendorLabelHeight,
                new Color32(255, 211, 126, 255));
            InventoryVendor vendor = EnsureComponent<InventoryVendor>(value);
            InventoryShopCameraHook hook = EnsureComponent<InventoryShopCameraHook>(value);
            Transform cameraTransform = value.transform.Find("Shop Camera");
            if (cameraTransform == null)
            {
                var cameraObject = new GameObject("Shop Camera", typeof(Camera));
                Undo.RegisterCreatedObjectUndo(cameraObject, "Create Inventory V3 shop camera");
                cameraTransform = cameraObject.transform;
                cameraTransform.SetParent(value.transform, false);
            }
            cameraTransform.localPosition = new Vector3(2.6f, 2f, -3.2f);
            cameraTransform.LookAt(value.transform.position + Vector3.up);
            Camera shopCamera = cameraTransform.GetComponent<Camera>();
            EnsureRenderPipelineCameraData(shopCamera);
            shopCamera.enabled = false;
            shopCamera.depth = gameplayCamera != null ? gameplayCamera.depth + 1f : 1f;
            Transform player = GameObject.Find("Steve Player (Inventory V3)")?.transform;
            hook.EditorConfigure(gameplayCamera, shopCamera, player, value.transform);
            vendor.EditorConfigure(definition, currencies, sellCurrency, account, inventory, showcase, hook);
            EnsureInteractable(value, InventoryInteractionKind.Shop, "Talk to " + definition.DisplayName,
                "Independent persisted stock and dynamic pricing.", vendor);
            EditorUtility.SetDirty(vendor);
            EditorUtility.SetDirty(hook);
        }

        private static void ConfigureCurrencyPickup(
            Transform root,
            string name,
            Vector3 position,
            InventoryCurrencyAccount account,
            InventoryCurrencyDefinition currency,
            long amount,
            InventoryFeatureShowcaseController showcase,
            Material material)
        {
            GameObject value = EnsureWorldPrimitive(root, name, PrimitiveType.Sphere, position, Vector3.one * 0.32f);
            value.layer = LayerMask.NameToLayer("Item");
            SetMaterial(value, material);
            Collider collider = value.GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;
            InventoryCurrencyPickup pickup = EnsureComponent<InventoryCurrencyPickup>(value);
            pickup.EditorConfigure(account, currency, amount, showcase, false);
            EnsureWorldLabel(value.transform, $"{currency.DisplayName.ToUpperInvariant()}  +{amount:N0}", 1.25f, material.color);
            EditorUtility.SetDirty(pickup);
        }

        private static void ConfigureChestObject(
            Transform root,
            string name,
            Vector3 position,
            string id,
            InventoryItemCatalog catalog,
            InventoryChestCoordinator coordinator,
            IEnumerable<InventorySeedEntry> seeds,
            Material material,
            string label)
        {
            GameObject value = EnsureWorldPrimitive(root, name, PrimitiveType.Cube, position, new Vector3(1.35f, 0.8f, 0.8f));
            InventoryChest chest = EnsureComponent<InventoryChest>(value);
            SetMaterial(value, material);
            // The chest model's pivot is its base: stand it on the floor, undoing the box's uneven scale so it keeps its shape.
            if (EnsureSanitizedVisual(
                    value, "Assets/Malbers Animations/Common/Assets/Chest/Chest No Anim.prefab",
                    new Vector3(0f, -position.y / value.transform.localScale.y, 0f),
                    new Vector3(ChestModelScale / value.transform.localScale.x, ChestModelScale / value.transform.localScale.y,
                        ChestModelScale / value.transform.localScale.z)))
                RemovePlaceholders(value.transform, "Chest Lid", "Chest Latch");
            else
            {
                Material accent = LoadOrCreateMaterial("ChestBrass", new Color32(191, 132, 54, 255), 0.7f, 0.62f);
                EnsureDetailPrimitive(value.transform, "Chest Lid", PrimitiveType.Cube,
                    new Vector3(0f, 0.62f, 0f), new Vector3(1.03f, 0.3f, 1.03f), material);
                EnsureDetailPrimitive(value.transform, "Chest Latch", PrimitiveType.Cube,
                    new Vector3(0f, 0.2f, -0.56f), new Vector3(0.18f, 0.35f, 0.08f), accent);
            }
            EnsureWorldLabel(value.transform, label, 1.25f, new Color32(118, 224, 211, 255));
            chest.EditorConfigure(id, 20, catalog, coordinator, seeds);
            EnsureInteractable(value, InventoryInteractionKind.Chest, "Open " + name.Replace("Chest - ", string.Empty) + " Chest",
                "A persistent independent storage container.", chest);
        }

        /// <summary>
        /// Shows the real model from <paramref name="sourcePath"/> as the object's Production Visual and hides its primitive.
        /// Returns false when the model is missing, so the caller builds primitive placeholder details instead.
        /// </summary>
        private static bool EnsureSanitizedVisual(
            GameObject parent,
            string sourcePath,
            Vector3 localPosition,
            Vector3 localScale)
        {
            Transform existing = parent.transform.Find("Production Visual");
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                Renderer fallback = parent.GetComponent<Renderer>();
                if (fallback != null) fallback.enabled = true;
                return false;
            }

            if (existing == null)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(source, parent.transform) as GameObject;
                if (instance == null) return false;
                instance.name = "Production Visual";
                Undo.RegisterCreatedObjectUndo(instance, "Create Inventory V3 production visual");
                existing = instance.transform;

                foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour != null) Undo.DestroyObjectImmediate(behaviour);
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                    if (collider != null) Undo.DestroyObjectImmediate(collider);
                foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
                    if (body != null) Undo.DestroyObjectImmediate(body);
                foreach (AudioSource audio in instance.GetComponentsInChildren<AudioSource>(true))
                    if (audio != null) Undo.DestroyObjectImmediate(audio);
                foreach (Camera camera in instance.GetComponentsInChildren<Camera>(true))
                    if (camera != null) Undo.DestroyObjectImmediate(camera);
                foreach (Light light in instance.GetComponentsInChildren<Light>(true))
                    if (light != null) Undo.DestroyObjectImmediate(light);
            }

            existing.gameObject.SetActive(true);
            existing.localPosition = localPosition;
            existing.localRotation = Quaternion.identity;
            existing.localScale = localScale;
            Renderer parentRenderer = parent.GetComponent<Renderer>();
            if (parentRenderer != null) parentRenderer.enabled = false;
            return true;
        }

        /// <summary>Removes primitive placeholder details that would otherwise draw over a real model.</summary>
        private static void RemovePlaceholders(Transform parent, params string[] names)
        {
            foreach (string name in names)
            {
                Transform placeholder = parent.Find(name);
                if (placeholder != null) Undo.DestroyObjectImmediate(placeholder.gameObject);
            }
        }

        private static void ConfigureDemoEnvironment(Transform worldRoot)
        {
            string environmentPath =
                Root + "/Prefabs/Demo/Environment PlayGround.prefab";
            Transform existing = worldRoot.Find("Demo Environment");
            if (existing == null)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(environmentPath);
                GameObject instance = source != null
                    ? PrefabUtility.InstantiatePrefab(source, worldRoot) as GameObject
                    : null;
                if (instance == null)
                {
                    Debug.LogWarning("[Inventory V3] The demo playground environment prefab could not be loaded.");
                    return;
                }
                instance.name = "Demo Environment";
                Undo.RegisterCreatedObjectUndo(instance, "Create Inventory V3 playground environment");
                existing = instance.transform;
            }

            existing.localPosition = new Vector3(10.6f, 0f, 0f);
            existing.localRotation = Quaternion.identity;
            existing.localScale = Vector3.one;
            existing.gameObject.SetActive(true);

            Terrain terrain = existing.GetComponentInChildren<Terrain>(true);
            if (terrain != null)
            {
                string path = MaterialRoot + "/PlaygroundTerrainURP.mat";
                Material terrainMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
                Shader terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (terrainMaterial == null && terrainShader != null)
                {
                    terrainMaterial = new Material(terrainShader) { name = "PlaygroundTerrainURP" };
                    AssetDatabase.CreateAsset(terrainMaterial, path);
                }
                else if (terrainMaterial != null && terrainShader != null)
                {
                    terrainMaterial.shader = terrainShader;
                }

                terrain.materialTemplate = terrainMaterial;
                EditorUtility.SetDirty(terrain);
                if (terrainMaterial != null) EditorUtility.SetDirty(terrainMaterial);
            }
        }

        private static void ConfigureMalbersPlayer(
            Canvas canvas,
            InventoryV3Controller inventory,
            InventoryLoadoutController loadout,
            InventoryEquipmentProfile equipmentProfile)
        {
            GameObject player = SceneManager.GetActiveScene().GetRootGameObjects()
                .FirstOrDefault(root => root.name == "Steve Player (Inventory V3)");
            if (player == null)
            {
                Debug.LogWarning("[Inventory V3] Steve Player (Inventory V3) was not found. Player pickup and equipment bridges were not configured.");
                return;
            }

            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            EditorUtility.SetDirty(player.transform);

            foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);

            MonoBehaviour legacyInventory = player.GetComponents<MonoBehaviour>()
                .FirstOrDefault(component =>
                    component != null &&
                    component.GetType().FullName == "MalbersAnimations.InventorySystem.InventoryMaster");
            // Inventory V2 is deprecated: its InventoryMaster must never sit on a V3 player, even disabled.
            if (legacyInventory != null) Undo.DestroyObjectImmediate(legacyInventory);

            MAnimal animal = player.GetComponent<MAnimal>();
            MWeaponManager weaponManager = player.GetComponent<MWeaponManager>();
            InventoryUIStateCoordinator uiState = canvas.GetComponent<InventoryUIStateCoordinator>();

            MInteractor interactor = player.GetComponentInChildren<MInteractor>(true);
            MonoBehaviour inputSource = player.GetComponents<MonoBehaviour>()
                .FirstOrDefault(component => component is IInputSource);
            if (interactor != null && inputSource != null)
            {
                InventoryInteractionPresenter presenter = canvas.GetComponent<InventoryInteractionPresenter>();
                if (presenter == null) presenter = Undo.AddComponent<InventoryInteractionPresenter>(canvas.gameObject);
                MalbersInteractionInputBridge interactionInput = EnsureComponent<MalbersInteractionInputBridge>(player);
                interactionInput.EditorConfigure(inputSource, interactor, presenter, uiState);
                EditorUtility.SetDirty(interactionInput);
            }

            MalbersInventoryPlayerBridge playerBridge = EnsureComponent<MalbersInventoryPlayerBridge>(player);
            playerBridge.EditorConfigure(inventory, loadout, uiState, animal);
            EditorUtility.SetDirty(playerBridge);

            MalbersInventoryStatReceiver statReceiver = EnsureComponent<MalbersInventoryStatReceiver>(player);
            foreach (MalbersInventoryStatReceiver duplicate in player.GetComponents<MalbersInventoryStatReceiver>().Skip(1))
                Undo.DestroyObjectImmediate(duplicate);
            statReceiver.EditorConfigure(player.GetComponentInChildren<Stats>(true));
            EditorUtility.SetDirty(statReceiver);

            MalbersEncumbranceBridge encumbrance = EnsureComponent<MalbersEncumbranceBridge>(player);
            encumbrance.EditorConfigure(inventory, animal, canvas.GetComponent<InventoryNotificationManager>());
            EditorUtility.SetDirty(encumbrance);

            MalbersEnchantmentEffects enchantmentEffects = EnsureComponent<MalbersEnchantmentEffects>(player);
            InventoryInstanceStats instanceStats = canvas.GetComponent<InventoryInstanceStats>();
            enchantmentEffects.EditorConfigure(inventory, loadout,
                instanceStats != null ? new SerializedObject(instanceStats).FindProperty("rulesProvider").objectReferenceValue as InventoryModificationCatalog : null,
                player.GetComponent<MalbersEquipmentBridge>(), player.GetComponent<MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemBridge>());
            EditorUtility.SetDirty(enchantmentEffects);

            InventoryActionRunner actionRunner = canvas.GetComponent<InventoryActionRunner>();
            if (actionRunner != null)
            {
                actionRunner.EditorConfigure(player, canvas.GetComponent<InventoryFeatureShowcaseController>());
                EditorUtility.SetDirty(actionRunner);
            }

            InventoryWindowController window = canvas.GetComponent<InventoryWindowController>();
            if (window != null)
            {
                window.EditorSetOpenOnStart(false);
                EditorUtility.SetDirty(window);
            }

            // Super Item replaces the Weapon Manager: a character with a Super Item Manager presents every weapon as a
            // Super Item, and a Weapon Manager left running would also answer the attack input (unarmed combos).
            bool usesSuperItems = player.GetComponent<SuperItemManager>() != null;
            if (weaponManager != null)
            {
                Undo.RecordObject(weaponManager, "Configure Weapon Manager");
                weaponManager.UseExternal = true;
                weaponManager.enabled = !usesSuperItems;
                EditorUtility.SetDirty(weaponManager);
            }

            MalbersSuperItemCatalog superItemCatalog = AssetDatabase.LoadAssetAtPath<MalbersSuperItemCatalog>(
                Root + "/Data/InventoryV3SuperItemCatalog.asset");
            SuperItemManager superItemManager = player.GetComponent<SuperItemManager>();
            if (superItemManager != null && superItemCatalog != null)
            {
                MalbersSuperItemBridge superItemBridge = EnsureComponent<MalbersSuperItemBridge>(player);
                superItemBridge.EditorConfigure(loadout, equipmentProfile, superItemCatalog, superItemManager);
                EditorUtility.SetDirty(superItemBridge);
            }

            // Arrows feed the Pouch from the Super Item catalog's Ammo list (see InventoryV3DemoBows).
            PouchManager pouch = player.GetComponent<PouchManager>();
            if (pouch != null)
            {
                MalbersPouchBridge pouchBridge = EnsureComponent<MalbersPouchBridge>(player);
                pouchBridge.EditorConfigure(inventory, pouch, superItemCatalog, loadout, player.GetComponent<MalbersSuperItemBridge>());
                EditorUtility.SetDirty(pouchBridge);
            }

            MalbersEquipmentBridge equipmentBridge = EnsureComponent<MalbersEquipmentBridge>(player);
            equipmentBridge.EditorConfigure(loadout, equipmentProfile, usesSuperItems ? null : weaponManager, player.transform,
                FindDescendant(player.transform, "R_Spine1"), superItemCatalog);
            EditorUtility.SetDirty(equipmentBridge);
        }

        private static void ConfigureMalbersCollectable(GameObject target, InventoryWorldItem worldItem)
        {
            int itemLayer = LayerMask.NameToLayer("Item");
            if (itemLayer >= 0)
            {
                target.layer = itemLayer;
            }

            Pickable pickable = EnsureComponent<Pickable>(target);
            pickable.Collectable = true;
            pickable.AutoPick = false;
            pickable.ByAnimation = false;
            pickable.DestroyOnPick = false;
            pickable.Amount = worldItem.Quantity;
            pickable.m_colliders = target.GetComponents<Collider>();
            EditorUtility.SetDirty(pickable);

            MalbersWorldPickupBridge pickupBridge = EnsureComponent<MalbersWorldPickupBridge>(target);
            EditorUtility.SetDirty(pickupBridge);
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(candidate => candidate.name == name);
        }

        private static GameObject EnsureDetailPrimitive(
            Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            Transform existing = parent.Find(name);
            GameObject value;
            if (existing != null) value = existing.gameObject;
            else
            {
                value = GameObject.CreatePrimitive(type);
                value.name = name;
                value.transform.SetParent(parent, false);
                Collider collider = value.GetComponent<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
            }
            value.transform.localPosition = position;
            value.transform.localScale = scale;
            SetMaterial(value, material);
            return value;
        }

        private static Material LoadOrCreateMaterial(
            string assetName, Color colour, float metallic, float smoothness, Color? emission = null)
        {
            string path = $"{MaterialRoot}/{assetName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null)
            {
                material = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (shader != null)
            {
                material.shader = shader;
            }
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            material.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetMaterial(GameObject target, Material material)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
        }

        private static void EnsureWorldLabel(Transform parent, string copy, float height, Color colour)
        {
            Transform existing = parent.Find("World Label");
            TextMesh label;
            if (existing != null) label = existing.GetComponent<TextMesh>();
            else
            {
                var value = new GameObject("World Label", typeof(TextMesh));
                value.transform.SetParent(parent, false);
                label = value.GetComponent<TextMesh>();
            }
            label.text = copy;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 64;
            label.characterSize = 0.018f;
            label.color = colour;
            label.transform.localPosition = new Vector3(0f, height / Mathf.Max(0.01f, parent.localScale.y), 0f);
            label.transform.localRotation = Quaternion.identity;
            label.transform.localScale = new Vector3(
                1f / Mathf.Max(0.01f, parent.localScale.x),
                1f / Mathf.Max(0.01f, parent.localScale.y),
                1f / Mathf.Max(0.01f, parent.localScale.z));
        }

        private static void ConfigureWorldLighting(Transform root)
        {
            Light key = EnsureWorldLight(root, "Field Key Light", new Vector3(-2f, 4.5f, -1f));
            key.type = LightType.Point;
            key.color = new Color32(136, 215, 212, 255);
            key.intensity = 2.2f;
            key.range = 18f;
            key.shadows = LightShadows.Soft;

            Light fire = EnsureWorldLight(root, "Campfire Light", new Vector3(2.7f, 1.1f, 7.4f));
            fire.type = LightType.Point;
            fire.color = new Color32(255, 113, 54, 255);
            fire.intensity = 4.5f;
            fire.range = 7f;
            fire.shadows = LightShadows.Soft;

            Light directional = Object.FindAnyObjectByType<Light>();
            if (directional != null && directional.type == LightType.Directional)
            {
                directional.color = new Color32(195, 218, 230, 255);
                directional.intensity = 2f;
            }
        }

        private static Light EnsureWorldLight(Transform parent, string name, Vector3 position)
        {
            Transform existing = parent.Find(name);
            GameObject value;
            if (existing != null) value = existing.gameObject;
            else
            {
                value = new GameObject(name, typeof(Light));
                value.transform.SetParent(parent, false);
            }
            value.transform.localPosition = position;
            return value.GetComponent<Light>();
        }

        private static GameObject EnsureWorldPrimitive(
            Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale)
        {
            Transform existing = parent.Find(name);
            GameObject value;
            if (existing != null) value = existing.gameObject;
            else
            {
                value = GameObject.CreatePrimitive(type);
                value.name = name;
                Undo.RegisterCreatedObjectUndo(value, "Create Inventory V3 world object");
                value.transform.SetParent(parent, false);
            }
            value.transform.localPosition = position;
            value.transform.localRotation = Quaternion.identity;
            value.transform.localScale = scale;
            return value;
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T value = target.GetComponent<T>();
            return value != null ? value : Undo.AddComponent<T>(target);
        }

        // Adds the first active-scene Behaviour whose runtime type has the given full name (assembly-agnostic), used
        // to reference Malbers new-input components without a compile-time assembly reference.
        private static void AddInputBehaviourByTypeName(System.Collections.Generic.List<Behaviour> list, string typeFullName)
        {
            Behaviour[] behaviours = Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include);
            foreach (Behaviour behaviour in behaviours)
            {
                if (behaviour == null || behaviour.GetType().FullName != typeFullName) continue;
                if (!list.Contains(behaviour)) list.Add(behaviour);
                return;
            }
        }

        // Like AddInputBehaviourByTypeName but adds ALL matches (e.g. multiple Cinemachine brains).
        private static void AddAllBehavioursByTypeName(System.Collections.Generic.List<Behaviour> list, string typeFullName)
        {
            Behaviour[] behaviours = Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include);
            foreach (Behaviour behaviour in behaviours)
            {
                if (behaviour == null || behaviour.GetType().FullName != typeFullName) continue;
                if (!list.Contains(behaviour)) list.Add(behaviour);
            }
        }

        private static void EnsureRenderPipelineCameraData(Camera camera)
        {
            if (camera == null || UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline == null)
            {
                return;
            }

            string pipelineType = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.GetType().FullName;
            if (pipelineType != "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset")
            {
                return;
            }

            System.Type cameraDataType = System.Type.GetType(
                "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (cameraDataType != null && camera.GetComponent(cameraDataType) == null)
            {
                Undo.AddComponent(camera.gameObject, cameraDataType);
                EditorUtility.SetDirty(camera.gameObject);
            }
        }

        private static void EnsureInteractable(
            GameObject target,
            InventoryInteractionKind kind,
            string title,
            string description,
            Component actionTarget)
        {
            InventoryWorldInteractable interactable = EnsureComponent<InventoryWorldInteractable>(target);
            interactable.EditorConfigure(kind, title, description, actionTarget);
            EditorUtility.SetDirty(interactable);

            if (kind != InventoryInteractionKind.Item)
            {
                int interactionLayer = LayerMask.NameToLayer("Item");
                if (interactionLayer >= 0) target.layer = interactionLayer;
                MalbersWorldInteractionBridge bridge = EnsureComponent<MalbersWorldInteractionBridge>(target);
                bridge.EditorConfigure(interactable, Object.FindAnyObjectByType<InventoryInteractionPresenter>());
                EditorUtility.SetDirty(bridge);
            }
        }

        private static void ConfigureInteractionPrompt(Canvas canvas, Camera camera)
        {
            Transform prompt = canvas.transform.Find("Production Interaction Prompt");
            if (prompt == null)
            {
                var root = new GameObject("Production Interaction Prompt", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(root, "Create Inventory V3 interaction prompt");
                root.layer = canvas.gameObject.layer;
                root.transform.SetParent(canvas.transform, false);
                prompt = root.transform;
            }
            RectTransform rect = (RectTransform)prompt;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 150f);
            rect.sizeDelta = new Vector2(600f, 94f);
            Image background = prompt.GetComponent<Image>();
            background.color = new Color(0.035f, 0.055f, 0.07f, 0.94f);

            TMP_FontAsset font = canvas.GetComponentInChildren<Text>(true)?.font ?? TMP_Settings.defaultFontAsset;
            Text title = EnsurePromptText(prompt, "Title", font, 19, FontStyles.Bold, new Vector2(18f, 48f), new Vector2(-18f, -8f));
            Text description = EnsurePromptText(prompt, "Description", font, 14, FontStyles.Normal, new Vector2(18f, 10f), new Vector2(-18f, -50f));
            prompt.gameObject.SetActive(false);

            InventoryInteractionPresenter presenter = canvas.GetComponent<InventoryInteractionPresenter>();
            if (presenter == null) presenter = Undo.AddComponent<InventoryInteractionPresenter>(canvas.gameObject);
            bool hasMalbersInputBridge = Object.FindAnyObjectByType<MalbersInteractionInputBridge>() != null;
            presenter.EditorConfigure(camera, prompt.gameObject, title, description, !hasMalbersInputBridge,
                canvas.GetComponent<InventoryUIStateCoordinator>());
            EditorUtility.SetDirty(presenter);
        }

        private static Text EnsurePromptText(
            Transform parent, string name, TMP_FontAsset font, int size, FontStyles style, Vector2 offsetMin, Vector2 offsetMax)
        {
            Transform existing = parent.Find(name);
            Text label;
            if (existing != null) label = existing.GetComponent<Text>();
            else
            {
                var value = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                value.layer = parent.gameObject.layer;
                value.transform.SetParent(parent, false);
                label = value.GetComponent<Text>();
            }
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Left;
            label.raycastTarget = false;
            return label;
        }

        private static InventoryItemDefinition CreateOrUpdateItem(
            string displayName,
            string stableId,
            string description,
            string iconFile,
            InventoryItemCategory category,
            InventoryItemRarity rarity,
            bool stackable,
            int stackLimit,
            float weight,
            bool usable,
            bool droppable,
            string useDescription,
            InventoryEquipmentSlot equipmentSlot = InventoryEquipmentSlot.None,
            bool discardable = true,
            bool sellable = true,
            int buyPriceGold = 0,
            int sellPriceGold = 0,
            int maxDurability = 0,
            InventoryEquipmentSlotDefinition equipmentSlotDefinition = null)
        {
            string safeName = displayName.Replace(" ", string.Empty);
            InventoryItemDefinition item = LoadOrCreate<InventoryItemDefinition>($"{ItemRoot}/{safeName}.asset");
            GameObject equipmentPrefab = null;
            if (stableId == "malbers.v3.demo.iron-sword")
            {
                equipmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Malbers Animations/Common/Prefabs/Weapons/Sword.prefab");
            }
            else if (stableId == "malbers.v3.demo.woodcutter-axe")
            {
                equipmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Malbers Animations/Common/Prefabs/Weapons/Axe.prefab");
            }
            else if (stableId == "malbers.v3.demo.hunter-armour")
            {
                equipmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EquipmentPrefabRoot}/SkinnedHunterArmour.prefab");
            }
            else if (stableId == "malbers.v3.demo.scout-pauldron")
            {
                equipmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EquipmentPrefabRoot}/UnskinnedScoutPauldron.prefab");
            }
            string subtitle = category == InventoryItemCategory.Weapon ? "FIELD-READY EQUIPMENT" :
                category == InventoryItemCategory.Armour ? "PROTECTIVE GEAR" :
                category == InventoryItemCategory.Consumable ? "TRAVEL SUPPLY" :
                category == InventoryItemCategory.Resource ? "CRAFTING MATERIAL" :
                category == InventoryItemCategory.Recipe ? "KNOWLEDGE ITEM" :
                category == InventoryItemCategory.KeyItem ? "IMPORTANT ITEM" : "GENERAL ITEM";
            item.EditorSetData(
                stableId, displayName, description, AssetDatabase.LoadAssetAtPath<Sprite>(IconRoot + iconFile),
                category, rarity, stackable, stackLimit, weight, usable, droppable, useDescription, equipmentSlot,
                discardable, sellable, buyPriceGold, sellPriceGold, maxDurability,
                category != InventoryItemCategory.KeyItem,
                null, equipmentPrefab, null, equipmentSlotDefinition, null, subtitle);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static void CreateEquipmentTestPrefabs()
        {
            string unskinnedPath = $"{EquipmentPrefabRoot}/UnskinnedScoutPauldron.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(unskinnedPath) == null)
            {
                GameObject root = new GameObject("Unskinned Scout Pauldron");
                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.name = "Pauldron Visual"; visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = new Vector3(0.22f, 0.12f, 0.28f);
                PrefabUtility.SaveAsPrefabAsset(root, unskinnedPath); Object.DestroyImmediate(root);
            }

            string skinnedPath = $"{EquipmentPrefabRoot}/SkinnedHunterArmour.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(skinnedPath) == null)
            {
                GameObject source = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Mesh mesh = Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
                Material material = source.GetComponent<MeshRenderer>().sharedMaterial;
                Object.DestroyImmediate(source);
                var weights = new BoneWeight[mesh.vertexCount];
                for (int i = 0; i < weights.Length; i++) { weights[i].boneIndex0 = 0; weights[i].weight0 = 1f; }
                mesh.boneWeights = weights;
                mesh.bindposes = new[] { Matrix4x4.identity };
                string meshPath = $"{EquipmentPrefabRoot}/SkinnedHunterArmourMesh.asset";
                AssetDatabase.CreateAsset(mesh, meshPath);

                GameObject root = new GameObject("Skinned Hunter Armour");
                Transform bone = new GameObject("R_Spine2").transform; bone.SetParent(root.transform, false);
                SkinnedMeshRenderer renderer = root.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh; renderer.sharedMaterial = material; renderer.bones = new[] { bone }; renderer.rootBone = bone;
                root.transform.localScale = new Vector3(0.48f, 0.62f, 0.25f);
                PrefabUtility.SaveAsPrefabAsset(root, skinnedPath); Object.DestroyImmediate(root);
            }
        }

        private readonly struct EquipmentSlotSeed
        {
            public EquipmentSlotSeed(string id, string label, InventoryEquipmentSlot legacy,
                InventoryEquipmentPresentationMode mode, string anchor, bool armour)
            { Id = id; Label = label; Legacy = legacy; Mode = mode; Anchor = anchor; Armour = armour; }
            public string Id { get; }
            public string Label { get; }
            public InventoryEquipmentSlot Legacy { get; }
            public InventoryEquipmentPresentationMode Mode { get; }
            public string Anchor { get; }
            public bool Armour { get; }
        }

        private static InventoryEquipmentProfile CreateEquipmentProfile()
        {
            var seeds = new[]
            {
                new EquipmentSlotSeed("head", "Head", InventoryEquipmentSlot.Head, InventoryEquipmentPresentationMode.SkinnedMesh, "Head Armor", true),
                new EquipmentSlotSeed("neck", "Neck", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.UnskinnedPrefab, "R_Neck", true),
                new EquipmentSlotSeed("chest", "Chest", InventoryEquipmentSlot.Chest, InventoryEquipmentPresentationMode.SkinnedMesh, "R_Spine2", true),
                new EquipmentSlotSeed("right-shoulder", "Right Shoulder", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.UnskinnedPrefab, "R_R UpperArm", true),
                new EquipmentSlotSeed("right-upper-arm", "Right Upper Arm", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R UpperArm", true),
                new EquipmentSlotSeed("right-lower-arm", "Right Lower Arm", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R ForeArm", true),
                new EquipmentSlotSeed("right-hand", "Right Hand", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R Hand", true),
                new EquipmentSlotSeed("left-shoulder", "Left Shoulder", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.UnskinnedPrefab, "R_L UpperArm", true),
                new EquipmentSlotSeed("left-upper-arm", "Left Upper Arm", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L UpperArm", true),
                new EquipmentSlotSeed("left-lower-arm", "Left Lower Arm", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L ForeArm", true),
                new EquipmentSlotSeed("left-hand", "Left Hand", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L Hand", true),
                new EquipmentSlotSeed("groin", "Groin", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_Pelvis", true),
                new EquipmentSlotSeed("right-upper-leg", "Right Upper Leg", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R UpLeg", true),
                new EquipmentSlotSeed("right-lower-leg", "Right Lower Leg", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R Leg", true),
                new EquipmentSlotSeed("right-foot", "Right Foot", InventoryEquipmentSlot.Feet, InventoryEquipmentPresentationMode.SkinnedMesh, "R_R Foot", true),
                new EquipmentSlotSeed("left-upper-leg", "Left Upper Leg", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L UpLeg", true),
                new EquipmentSlotSeed("left-lower-leg", "Left Lower Leg", InventoryEquipmentSlot.Legs, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L Leg", true),
                new EquipmentSlotSeed("left-foot", "Left Foot", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_L Foot", true),
                new EquipmentSlotSeed("cape", "Cape", InventoryEquipmentSlot.None, InventoryEquipmentPresentationMode.SkinnedMesh, "R_Spine2", true),
                new EquipmentSlotSeed("accessory", "Accessory", InventoryEquipmentSlot.Accessory, InventoryEquipmentPresentationMode.UnskinnedPrefab, "R_Spine1", true),
                new EquipmentSlotSeed("main-hand", "Main Hand", InventoryEquipmentSlot.MainHand, InventoryEquipmentPresentationMode.WeaponManager, "R_R Hand", false),
                new EquipmentSlotSeed("off-hand", "Off Hand", InventoryEquipmentSlot.OffHand, InventoryEquipmentPresentationMode.UnskinnedPrefab, "R_L Hand", false)
            };
            var slots = new List<InventoryEquipmentSlotDefinition>();
            foreach (EquipmentSlotSeed seed in seeds)
            {
                InventoryEquipmentSlotDefinition slot = LoadOrCreate<InventoryEquipmentSlotDefinition>(
                    $"{EquipmentRoot}/{seed.Id}.asset");
                slot.EditorSetData(seed.Id, seed.Label, seed.Legacy, seed.Mode, seed.Anchor, seed.Armour);
                EditorUtility.SetDirty(slot); slots.Add(slot);
            }
            InventoryEquipmentProfile profile = LoadOrCreate<InventoryEquipmentProfile>(
                $"{EquipmentRoot}/MalbersV2CompatibleEquipmentProfile.asset");
            profile.EditorSetSlots(slots); EditorUtility.SetDirty(profile); return profile;
        }

        private static void ConfigureDemoActions(params InventoryItemDefinition[] items)
        {
            InventoryModifyStatAction appleHealth = LoadOrCreate<InventoryModifyStatAction>($"{ActionRoot}/Restore10Health.asset");
            appleHealth.EditorSetData("Health", InventoryStatOperation.Add, 10f);
            InventoryModifyStatAction potionHealth = LoadOrCreate<InventoryModifyStatAction>($"{ActionRoot}/Restore35Health.asset");
            potionHealth.EditorSetData("Health", InventoryStatOperation.Add, 35f);
            InventoryModifyStatAction foodHealth = LoadOrCreate<InventoryModifyStatAction>($"{ActionRoot}/Restore45Health.asset");
            foodHealth.EditorSetData("Health", InventoryStatOperation.Add, 45f);
            InventoryModifyStatAction foodStamina = LoadOrCreate<InventoryModifyStatAction>($"{ActionRoot}/Restore45Stamina.asset");
            foodStamina.EditorSetData("Stamina", InventoryStatOperation.Add, 45f);
            InventoryActionSequence foodSequence = LoadOrCreate<InventoryActionSequence>($"{ActionRoot}/RestoreHealthAndStamina.asset");
            foodSequence.EditorSetActions(new InventoryItemAction[] { foodHealth, foodStamina });
            InventoryDurabilityAction durability = LoadOrCreate<InventoryDurabilityAction>($"{ActionRoot}/LoseOneDurability.asset");
            durability.EditorSetAmount(-1);
            InventoryCombatModifierAction damageUp = LoadOrCreate<InventoryCombatModifierAction>($"{ActionRoot}/EquipDamageBonus.asset");
            damageUp.EditorSetData(InventoryCombatModifier.Damage, 10f);
            InventoryCombatModifierAction damageDown = LoadOrCreate<InventoryCombatModifierAction>($"{ActionRoot}/UnequipDamageBonus.asset");
            damageDown.EditorSetData(InventoryCombatModifier.Damage, -10f);
            foreach (Object asset in new Object[] { appleHealth, potionHealth, foodHealth, foodStamina, foodSequence, durability, damageUp, damageDown }) EditorUtility.SetDirty(asset);

            if (items.Length > 0) items[0].EditorSetActions(new[] { appleHealth }, null, null, null, null);
            if (items.Length > 1) items[1].EditorSetActions(new[] { potionHealth }, null, null, null, null);
            if (items.Length > 2) items[2].EditorSetActions(new[] { foodSequence }, null, null, null, null);
            if (items.Length > 3) items[3].EditorSetActions(new[] { foodSequence }, null, null, null, null);
            for (int i = 4; i < items.Length; i++)
                items[i].EditorSetActions(null, new[] { damageUp }, new[] { damageDown }, null, null);
            foreach (InventoryItemDefinition item in items) if (item != null) EditorUtility.SetDirty(item);
        }

        private static InventoryRecipeDefinition CreateOrUpdateRecipe(
            string assetName,
            string stableId,
            string displayName,
            string description,
            InventoryItemDefinition output,
            InventoryItemDefinition perfectOutput,
            int outputQuantity,
            IEnumerable<InventoryRecipeIngredient> ingredients,
            float duration,
            bool learnedByDefault)
        {
            InventoryRecipeDefinition recipe = LoadOrCreate<InventoryRecipeDefinition>(
                $"{RecipeRoot}/{assetName}.asset");
            recipe.EditorSetData(
                stableId, displayName, description, output != null ? output.Icon : null,
                output, perfectOutput, outputQuantity, ingredients, duration, learnedByDefault);
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Image EnsureImage(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing.GetComponent<Image>();
            }

            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Inventory V3 visual state");
            gameObject.layer = parent.gameObject.layer;
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<Image>();
        }

        private static Transform EnsureChildClone(Transform parent, Transform template)
        {
            Transform existing = parent.Find(template.name);
            if (existing != null)
            {
                return existing;
            }

            GameObject clone = Object.Instantiate(template.gameObject, parent, false);
            clone.name = template.name;
            Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 slot visual");
            return clone.transform;
        }

        private static Transform EnsureNamedChildClone(Transform parent, Transform template, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing;
            }

            GameObject clone = Object.Instantiate(template.gameObject, parent, false);
            clone.name = name;
            Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 hotbar visual");
            return clone.transform;
        }

        private static bool ConfigureLoadout(
            Transform canvas,
            InventoryV3Controller inventoryController,
            InventoryCapacityProfile capacityProfile,
            InventoryItemDefinition[] initialHotbarItems)
        {
            Transform hotbar = canvas.Find("Hotbar");
            if (hotbar == null || hotbar.childCount < 8)
            {
                Debug.LogError("[Inventory V3] The primary hotbar hierarchy is incomplete.");
                return false;
            }

            Transform iconTemplate = hotbar.GetChild(0).Find("Production Hotbar Icon");
            Transform activeEdgeTemplate = hotbar.GetChild(0).Find("Production Active Edge");
            Transform labelTemplate = hotbar.GetChild(0).Find("Label");
            if (iconTemplate == null || activeEdgeTemplate == null || labelTemplate == null)
            {
                Debug.LogError("[Inventory V3] Hotbar slot 1 is missing a reusable visual template.");
                return false;
            }

            var views = new HotbarSlotView[8];
            for (int i = 0; i < views.Length; i++)
            {
                Transform slot = hotbar.GetChild(i);
                Image background = slot.GetComponent<Image>();
                Button button = slot.GetComponent<Button>();
                Text shortcut = slot.Find("Label")?.GetComponent<Text>();
                if (background == null || button == null || shortcut == null)
                {
                    Debug.LogError($"[Inventory V3] Hotbar slot {i + 1} is incomplete.");
                    return false;
                }

                button.targetGraphic = background;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.Automatic;
                button.navigation = navigation;

                Image icon = EnsureChildClone(slot, iconTemplate).GetComponent<Image>();
                icon.gameObject.SetActive(true);
                icon.enabled = i < initialHotbarItems.Length;
                icon.raycastTarget = false;

                Image activeEdge = EnsureChildClone(slot, activeEdgeTemplate).GetComponent<Image>();
                activeEdge.enabled = i == 0;
                activeEdge.raycastTarget = false;

                Text quantity = EnsureNamedChildClone(slot, labelTemplate, "Runtime Quantity").GetComponent<Text>();
                RectTransform quantityRect = quantity.rectTransform;
                quantityRect.anchorMin = new Vector2(0.45f, 0f);
                quantityRect.anchorMax = new Vector2(1f, 0.45f);
                quantityRect.pivot = new Vector2(1f, 0f);
                quantityRect.offsetMin = new Vector2(0f, 2f);
                quantityRect.offsetMax = new Vector2(-4f, 0f);
                quantity.alignment = TextAlignmentOptions.BottomRight;
                quantity.fontSize = Mathf.Max(9, shortcut.fontSize - 1);
                quantity.text = string.Empty;
                quantity.raycastTarget = false;

                HotbarSlotView view = slot.GetComponent<HotbarSlotView>();
                if (view == null)
                {
                    view = Undo.AddComponent<HotbarSlotView>(slot.gameObject);
                }

                Image durability = EnsureHotbarDurability(slot);
                Image equippedIndicator = EnsureEquippedIndicator(slot);
                view.EditorConfigure(i, button, background, icon, shortcut, quantity, activeEdge, durability, equippedIndicator);
                EditorUtility.SetDirty(view);
                views[i] = view;
            }

            Transform actions = canvas.Find("V3 Feature Mockups/01 Item Actions and States/Window/Context Actions");
            Button equip = actions?.Find("EQUIP Button")?.GetComponent<Button>();
            Button unequip = actions?.Find("UNEQUIP Button")?.GetComponent<Button>();
            Button addToHotbar = actions?.Find("ADD TO HOTBAR Button")?.GetComponent<Button>();
            Text status = canvas.Find("V3 Feature Mockups/01 Item Actions and States/Window/Status")?.GetComponent<Text>();
            if (equip == null || unequip == null || addToHotbar == null || status == null)
            {
                Debug.LogError("[Inventory V3] The item-action equipment controls are incomplete.");
                return false;
            }

            InventoryLoadoutController loadout = canvas.GetComponent<InventoryLoadoutController>();
            if (loadout == null)
            {
                loadout = Undo.AddComponent<InventoryLoadoutController>(canvas.gameObject);
            }

            loadout.EditorConfigure(
                inventoryController, views, initialHotbarItems, equip, unequip, addToHotbar, status);
            PagerControls hotbarPager = EnsurePager(hotbar, "Hotbar Pager");
            loadout.EditorConfigureCapacity(capacityProfile, hotbarPager.Previous, hotbarPager.Next, hotbarPager.Label);
            EditorUtility.SetDirty(loadout);
            return true;
        }

        private static bool ConfigureFeatureShowcase(
            Transform canvas,
            InventoryV3Controller inventoryController,
            InventoryLoadoutController loadoutController,
            InventoryRecipeCatalog recipeCatalog,
            InventoryItemDefinition[] vendorItems,
            InventoryCurrencyAccount currencyAccount,
            InventoryCurrencyDefinition[] currencies)
        {
            Transform mockupRoot = canvas.Find("V3 Feature Mockups");
            Transform prototypeLabel = canvas.Find("Prototype Label");
            if (mockupRoot == null || mockupRoot.childCount != 14 || prototypeLabel == null ||
                inventoryController == null || loadoutController == null || recipeCatalog == null)
            {
                Debug.LogError("[Inventory V3] Feature showcase hierarchy or dependencies are incomplete.");
                return false;
            }

            if (prototypeLabel.gameObject.activeSelf)
            {
                Undo.RecordObject(prototypeLabel.gameObject, "Hide Inventory V3 prototype launcher");
                prototypeLabel.gameObject.SetActive(false);
                EditorUtility.SetDirty(prototypeLabel.gameObject);
            }

            var roots = new GameObject[14];
            for (int i = 0; i < roots.Length; i++)
            {
                roots[i] = mockupRoot.GetChild(i).gameObject;
                EnsureButton(mockupRoot.GetChild(i).Find("Backdrop"));
                EnsureWindowCloseButton(mockupRoot.GetChild(i).Find("Window"));
            }
            PolishPeripheralWorkflowUI(mockupRoot);

            Button openButton = EnsureButton(prototypeLabel);
            for (int i = 1; i < roots.Length; i++)
            {
                EnsureButton(mockupRoot.GetChild(0).Find($"Window/Feature {i:00}"));
            }

            Transform playerSlots = mockupRoot.GetChild(3).Find("Window/Player Inventory");
            Transform chestSlots = mockupRoot.GetChild(3).Find("Window/Chest Inventory");
            for (int i = 1; i <= 8; i++)
            {
                Transform playerSlot = playerSlots?.Find($"Player Slot {i}");
                Transform chestSlot = chestSlots?.Find($"Chest Slot {i}");
                EnsureButton(playerSlot);
                EnsureButton(chestSlot);
                EnsureMiniSlotSelectionFrame(playerSlot);
                EnsureMiniSlotSelectionFrame(chestSlot);
            }

            string[] shopRows =
            {
                "Health Potion • 25 Gold", "Iron Sword • 180 Gold",
                "Hunter Armour • 420 Gold", "Ancient Key • 3 Tokens"
            };
            Transform shopList = mockupRoot.GetChild(4).Find("Window/Shop List");
            foreach (string row in shopRows)
            {
                EnsureButton(shopList?.Find(row));
            }

            string[] recipeRows = { "Baked Apple", "Hearty Stew", "Health Tonic", "Perfect Roast" };
            Transform recipeList = mockupRoot.GetChild(6).Find("Window/Recipe List");
            foreach (string row in recipeRows)
            {
                EnsureButton(recipeList?.Find(row));
            }

            Transform sellInventory = mockupRoot.GetChild(12).Find("Window/Sell Inventory");
            for (int i = 1; i <= 8; i++)
            {
                Transform sellSlot = sellInventory?.Find($"Sell Slot {i}");
                EnsureButton(sellSlot);
                EnsureMiniSlotSelectionFrame(sellSlot);
            }

            EnsureButton(mockupRoot.GetChild(13).Find("Window/Pickup Prompt"));
            ConfigureDedicatedStackSplit(mockupRoot.GetChild(2));
            EnsureSlider(mockupRoot.GetChild(2).Find("Window/Stack Split/Slider"), 1f, 23f);
            EnsureSlider(mockupRoot.GetChild(4).Find("Window/Purchase Details/Quantity Slider"), 1f, 10f);
            EnsureSlider(mockupRoot.GetChild(12).Find("Window/Confirm Sale/Slider"), 1f, 10f);

            InventoryPagedCollectionView playerPage = EnsurePagedCollection(
                playerSlots, Enumerable.Range(1, 8).Select(i => playerSlots?.Find($"Player Slot {i}")?.gameObject), 8, "Player Inventory Pages");
            InventoryPagedCollectionView chestPage = EnsurePagedCollection(
                chestSlots, Enumerable.Range(1, 8).Select(i => chestSlots?.Find($"Chest Slot {i}")?.gameObject), 8, "Chest Inventory Pages");
            InventoryPagedCollectionView shopPage = EnsurePagedCollection(
                shopList, shopRows.Select(name => shopList?.Find(name)?.gameObject), 4, "Shop Pages");
            InventoryPagedCollectionView recipePage = EnsurePagedCollection(
                recipeList, recipeRows.Select(name => recipeList?.Find(name)?.gameObject), 4, "Recipe Pages");
            Transform recipeDetails = mockupRoot.GetChild(6).Find("Window/Recipe Details");
            InventoryPagedCollectionView ingredientPage = EnsurePagedCollection(
                recipeDetails, new[] { recipeDetails?.Find("Apple")?.gameObject, recipeDetails?.Find("Fuel")?.gameObject }, 2, "Ingredient Pages");
            Transform lootList = mockupRoot.GetChild(7).Find("Window/Loot List");
            InventoryPagedCollectionView lootPage = EnsurePagedCollection(
                lootList, Enumerable.Range(1, 4).Select(i => lootList?.Find($"Loot Item {i}")?.gameObject), 4, "Loot Pages");
            Transform currencyPanel = mockupRoot.GetChild(8).Find("Window/Currency Panel");
            InventoryPagedCollectionView walletPage = EnsurePagedCollection(
                currencyPanel, Enumerable.Range(1, 4).Select(i => currencyPanel?.Find($"Currency {i}")?.gameObject), 4, "Wallet Pages");
            Transform featureHotbar = mockupRoot.GetChild(10).Find("Window/Hotbar");
            InventoryPagedCollectionView featureHotbarPage = EnsurePagedCollection(
                featureHotbar, Enumerable.Range(1, 8).Select(i => featureHotbar?.Find($"Hotbar Slot {i}")?.gameObject), 8, "Hotbar Management Pages");
            InventoryPagedCollectionView sellPage = EnsurePagedCollection(
                sellInventory, Enumerable.Range(1, 8).Select(i => sellInventory?.Find($"Sell Slot {i}")?.gameObject), 8, "Sell Inventory Pages");

            Transform chestWindow = mockupRoot.GetChild(3).Find("Window");
            Transform transferSliderTransform = chestWindow?.Find("Transfer Quantity Slider");
            if (transferSliderTransform == null)
            {
                Transform sourceSlider = mockupRoot.GetChild(4).Find("Window/Purchase Details/Quantity Slider");
                if (sourceSlider != null)
                {
                    GameObject clone = Object.Instantiate(sourceSlider.gameObject, chestWindow, false);
                    clone.name = "Transfer Quantity Slider";
                    Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 chest quantity slider");
                    transferSliderTransform = clone.transform;
                }
            }
            Slider transferSlider = EnsureSlider(transferSliderTransform, 0f, 50f);
            if (transferSliderTransform is RectTransform transferRect)
            {
                transferRect.anchorMin = transferRect.anchorMax = new Vector2(0.5f, 0f);
                transferRect.pivot = new Vector2(0.5f, 0f);
                transferRect.anchoredPosition = new Vector2(0f, 18f);
                transferRect.sizeDelta = new Vector2(300f, 18f);
            }

            InventoryChestCoordinator chestCoordinator = canvas.GetComponent<InventoryChestCoordinator>();
            if (chestCoordinator == null) chestCoordinator = Undo.AddComponent<InventoryChestCoordinator>(canvas.gameObject);
            chestCoordinator.EditorConfigure(inventoryController, null, transferSlider);
            for (int i = 0; i < 8; i++)
            {
                Transform playerRow = playerPage.GetRow(i);
                Transform chestRow = chestPage.GetRow(i);
                InventoryChestSlotDragHandler playerDrag = EnsureComponent<InventoryChestSlotDragHandler>(playerRow.gameObject);
                playerDrag.EditorConfigure(chestCoordinator, playerPage, InventoryChestGrid.Player, i);
                InventoryChestSlotDragHandler chestDrag = EnsureComponent<InventoryChestSlotDragHandler>(chestRow.gameObject);
                chestDrag.EditorConfigure(chestCoordinator, chestPage, InventoryChestGrid.Chest, i);
                EditorUtility.SetDirty(playerDrag);
                EditorUtility.SetDirty(chestDrag);
            }

            Transform priceRoot = mockupRoot.GetChild(4).Find("Window/Purchase Details");
            Button[] priceButtons = new[]
            {
                priceRoot?.Find("180 Gold Button")?.GetComponent<Button>(),
                priceRoot?.Find("1,800 Silver Button")?.GetComponent<Button>(),
                priceRoot?.Find("7,200 Bronze Button")?.GetComponent<Button>()
            }.Where(button => button != null).ToArray();
            InventoryVendorPriceListView priceList = EnsureComponent<InventoryVendorPriceListView>(priceRoot.gameObject);
            priceList.EditorConfigure(priceButtons.FirstOrDefault(), priceButtons);
            EditorUtility.SetDirty(priceList);

            InventoryFeatureShowcaseController features = canvas.GetComponent<InventoryFeatureShowcaseController>();
            if (features == null)
            {
                features = Undo.AddComponent<InventoryFeatureShowcaseController>(canvas.gameObject);
            }
            features.EditorConfigure(
                inventoryController, loadoutController, recipeCatalog, mockupRoot, openButton, roots, vendorItems,
                currencyAccount, currencies);
            features.EditorConfigurePagedCollections(
                playerPage, chestPage, shopPage, recipePage, ingredientPage, lootPage,
                walletPage, featureHotbarPage, sellPage);
            features.EditorConfigurePeripheralViews(priceList);
            EditorUtility.SetDirty(features);

            var windows = new RectTransform[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                windows[i] = roots[i].transform.Find("Window") as RectTransform;
            }
            InventoryResponsiveLayout responsive = canvas.GetComponent<InventoryResponsiveLayout>();
            if (responsive == null)
            {
                responsive = Undo.AddComponent<InventoryResponsiveLayout>(canvas.gameObject);
            }
            responsive.EditorConfigure(
                canvas as RectTransform, canvas.Find("Inventory Window") as RectTransform, windows);
            EditorUtility.SetDirty(responsive);

            foreach (GameObject root in roots)
            {
                root.SetActive(false);
            }
            mockupRoot.gameObject.SetActive(false);
            return true;
        }

        private static void PolishPeripheralWorkflowUI(Transform mockupRoot)
        {
            if (mockupRoot == null || mockupRoot.childCount < 14) return;

            Color ink = new Color32(2, 2, 12, 255);
            Color panel = new Color32(22, 24, 38, 250);
            Color panelAlt = new Color32(30, 33, 48, 250);
            Color surface = new Color32(38, 42, 58, 255);
            Color parchment = new Color32(232, 224, 199, 255);
            Color muted = new Color32(151, 166, 177, 255);
            Color teal = new Color32(53, 200, 179, 255);
            Color orange = new Color32(255, 77, 0, 255);

            string[] statuses =
            {
                "FEATURE INDEX", "ITEM ACTIONS", "STACK MANAGEMENT", "STORAGE • TRANSFER",
                "PURCHASE", "BUY • SELL", "RECIPES • TIMING",
                "LOOT • COLLECTION", "WALLET • CURRENCIES", "NOTIFICATIONS", "HOTBAR • LOADOUT",
                "SAVE • RESTORE", "VENDOR • SALE CONFIRMATION", "WORLD • PICKUP"
            };
            for (int i = 0; i < statuses.Length; i++)
            {
                Transform feature = mockupRoot.GetChild(i);
                SetTextStyle(feature, "Window/Status", statuses[i], teal, 15f, FontStyles.Bold);
                ConfigureTextRect(feature, "Window/Status", Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-72f, -18f), new Vector2(420f, 32f), TextAlignmentOptions.Right);
            }

            Transform storage = mockupRoot.GetChild(3);
            SetTextStyle(storage, "Window/Title", "CHEST STORAGE", parchment, 27f, FontStyles.Bold);
            StylePanel(storage, "Window/Player Inventory", panel);
            StylePanel(storage, "Window/Chest Inventory", panelAlt);
            TintAllText(storage.Find("Window/Player Inventory"), parchment, muted);
            TintAllText(storage.Find("Window/Chest Inventory"), parchment, muted);

            Transform purchase = mockupRoot.GetChild(4);
            SetTextStyle(purchase, "Window/Title", "VENDOR STOCK", parchment, 27f, FontStyles.Bold);
            SetTextStyle(purchase, "Window/Shop List/Title", "AVAILABLE STOCK", parchment, 21f, FontStyles.Bold);
            SetTextStyle(purchase, "Window/Purchase Details/Pay Label", "CHOOSE PAYMENT", teal, 15f, FontStyles.Bold);
            StylePanel(purchase, "Window/Shop List", panel);
            StylePanel(purchase, "Window/Purchase Details", panelAlt);
            TintAllText(purchase.Find("Window/Shop List"), parchment, muted);
            TintAllText(purchase.Find("Window/Purchase Details"), parchment, muted);
            SetTextStyle(purchase, "Window/Purchase Details/Name", null, parchment, 30f, FontStyles.Bold);
            SetTextStyle(purchase, "Window/Purchase Details/Rarity", null, teal, 14f, FontStyles.Bold);
            SetTextStyle(purchase, "Window/Purchase Details/Desc", null, muted, 16f, FontStyles.Normal);
            ConfigureTextRect(purchase, "Window/Purchase Details/Rarity", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(-420f, 245f), new Vector2(520f, 28f), TextAlignmentOptions.Left);
            ConfigureTextRect(purchase, "Window/Purchase Details/Name", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(-250f, 188f), new Vector2(470f, 44f), TextAlignmentOptions.Left);
            ConfigureTextRect(purchase, "Window/Purchase Details/Counts", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(-250f, 145f), new Vector2(470f, 30f), TextAlignmentOptions.Left);
            ConfigureTextRect(purchase, "Window/Purchase Details/Desc", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 1f), new Vector2(-250f, 118f), new Vector2(440f, 92f), TextAlignmentOptions.TopLeft);
            Image purchaseArt = EnsureArtworkWell(purchase.Find("Window/Purchase Details"), "Item Artwork", new Vector2(-355f, 142f), 132f, surface, orange);
            if (purchaseArt != null) purchaseArt.enabled = false;
            SetButtonVisual(purchase, "Window/Purchase Details/Buy", new Color32(7, 86, 74, 255), parchment);
            SetButtonVisual(purchase, "Window/Purchase Details/Close", ink, parchment);

            Transform dialogue = mockupRoot.GetChild(5);
            SetTextStyle(dialogue, "Window/Title", "FIELD QUARTERMASTER", parchment, 27f, FontStyles.Bold);
            StylePanel(dialogue, "Window/Merchant Portrait", panelAlt);
            StylePanel(dialogue, "Window/Dialogue Box", panel);
            TintAllText(dialogue.Find("Window/Merchant Portrait"), parchment, muted);
            TintAllText(dialogue.Find("Window/Dialogue Box"), parchment, muted);
            SetTextStyle(dialogue, "Window/Merchant Portrait/Portrait", "R", teal, 116f, FontStyles.Bold);
            SetTextStyle(dialogue, "Window/Merchant Portrait/Name", "ROWAN • FIELD QUARTERMASTER", parchment, 17f, FontStyles.Bold);
            SetTextStyle(dialogue, "Window/Dialogue Box/Speaker", "ROWAN • FIELD QUARTERMASTER", teal, 18f, FontStyles.Bold);
            SetTextStyle(dialogue, "Window/Dialogue Box/Dialogue", null, parchment, 22f, FontStyles.Normal);
            ConfigureTextRect(dialogue, "Window/Dialogue Box/Speaker", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -34f), new Vector2(780f, 32f), TextAlignmentOptions.Left);
            ConfigureTextRect(dialogue, "Window/Dialogue Box/Dialogue", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -92f), new Vector2(930f, 180f), TextAlignmentOptions.TopLeft);
            SetTextStyle(dialogue, "Window/Hint", "Choose a service, or leave to return to the field.", muted, 14f, FontStyles.Normal);
            SetButtonVisual(dialogue, "Window/Dialogue Box/Buy", new Color32(7, 86, 74, 255), parchment);
            SetButtonVisual(dialogue, "Window/Dialogue Box/Sell", new Color32(145, 55, 7, 255), parchment);
            SetButtonVisual(dialogue, "Window/Dialogue Box/Leave", ink, parchment);

            Transform cooking = mockupRoot.GetChild(6);
            SetTextStyle(cooking, "Window/Title", "CAMPFIRE COOKING", parchment, 27f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Recipe List/Title", "KNOWN RECIPES", parchment, 21f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Cooking Progress/Title", "COOKING TIMING", parchment, 20f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Cooking Progress/Perfect", "FINISH IN THE GOLD ZONE", teal, 13f, FontStyles.Bold);
            StylePanel(cooking, "Window/Recipe List", panel);
            StylePanel(cooking, "Window/Recipe Details", panelAlt);
            StylePanel(cooking, "Window/Cooking Progress", panel);
            TintAllText(cooking.Find("Window/Recipe List"), parchment, muted);
            TintAllText(cooking.Find("Window/Recipe Details"), parchment, muted);
            TintAllText(cooking.Find("Window/Cooking Progress"), parchment, muted);
            SetTextStyle(cooking, "Window/Recipe Details/Name", null, parchment, 29f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Recipe Details/Rarity", null, teal, 14f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Recipe Details/Desc", null, muted, 16f, FontStyles.Normal);
            SetTextStyle(cooking, "Window/Recipe Details/Cook/Label", "COOK NOW", parchment, 14f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Recipe Details/Cook All/Label", "COOK MAX", parchment, 14f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Cooking Progress/Start/Label", "START COOKING", parchment, 14f, FontStyles.Bold);
            SetTextStyle(cooking, "Window/Cooking Progress/Finish/Label", "FINISH COOKING", parchment, 14f, FontStyles.Bold);
            Transform pot = cooking.Find("Window/Cooking Progress/Pot");
            if (pot != null) pot.gameObject.SetActive(false);
            Image cookingArt = EnsureArtworkWell(cooking.Find("Window/Cooking Progress"), "Output Artwork", new Vector2(0f, 142f), 112f, surface, teal);
            if (cookingArt != null) cookingArt.enabled = false;
            SetButtonVisual(cooking, "Window/Recipe Details/Cook", new Color32(7, 86, 74, 255), parchment);
            SetButtonVisual(cooking, "Window/Recipe Details/Cook All", new Color32(145, 55, 7, 255), parchment);
            SetButtonVisual(cooking, "Window/Cooking Progress/Start", new Color32(7, 86, 74, 255), parchment);
            SetButtonVisual(cooking, "Window/Cooking Progress/Finish", new Color32(145, 55, 7, 255), parchment);

            Transform sell = mockupRoot.GetChild(12);
            SetTextStyle(sell, "Window/Title", "SELL TO VENDOR", parchment, 27f, FontStyles.Bold);
            SetTextStyle(sell, "Window/Sell Inventory/Title", "SELECT AN ITEM", parchment, 21f, FontStyles.Bold);
            SetTextStyle(sell, "Window/Confirm Sale/Title", "SALE SUMMARY", parchment, 21f, FontStyles.Bold);
            StylePanel(sell, "Window/Sell Inventory", panel);
            StylePanel(sell, "Window/Confirm Sale", panelAlt);
            TintAllText(sell.Find("Window/Sell Inventory"), parchment, muted);
            TintAllText(sell.Find("Window/Confirm Sale"), parchment, muted);
            SetButtonVisual(sell, "Window/Confirm Sale/Confirm", new Color32(7, 86, 74, 255), parchment);
            SetButtonVisual(sell, "Window/Confirm Sale/Cancel", ink, parchment);
        }

        private static void PolishProductionPrefabPeripheralUI()
        {
            string prefabPath = Root + "/Prefabs/InventoryV3ProductionUI_v1.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return;

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Canvas canvas = prefabRoot.GetComponentInChildren<Canvas>(true);
                Transform mockupRoot = canvas != null ? canvas.transform.Find("V3 Feature Mockups") : null;
                PolishPeripheralWorkflowUI(mockupRoot);
                if (mockupRoot != null && mockupRoot.childCount >= 13)
                {
                    Transform player = mockupRoot.GetChild(3).Find("Window/Player Inventory");
                    Transform chest = mockupRoot.GetChild(3).Find("Window/Chest Inventory");
                    Transform sell = mockupRoot.GetChild(12).Find("Window/Sell Inventory");
                    for (int i = 1; i <= 8; i++)
                    {
                        EnsureMiniSlotSelectionFrame(player?.Find($"Player Slot {i}"));
                        EnsureMiniSlotSelectionFrame(chest?.Find($"Chest Slot {i}"));
                        EnsureMiniSlotSelectionFrame(sell?.Find($"Sell Slot {i}"));
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void EnsureMiniSlotSelectionFrame(Transform slot)
        {
            if (slot == null) return;
            Transform legacy = slot.Find("Production Selection Corners");
            if (legacy != null) Undo.DestroyObjectImmediate(legacy.gameObject);

            Image frame = EnsureImage(slot, "Production Selection Frame");
            Stretch(frame.rectTransform, 2f);
            frame.sprite = null;
            frame.color = Color.clear;
            frame.raycastTarget = false;
            frame.enabled = true;
            EnsureSelectionLineFrame(frame.rectTransform, new Color32(53, 200, 179, 255));
        }

        private static Image EnsureArtworkWell(
            Transform parent, string artworkName, Vector2 position, float size, Color backgroundColor, Color accent)
        {
            if (parent == null) return null;
            Image backdrop = EnsureImage(parent, artworkName + " Backdrop");
            RectTransform backdropRect = backdrop.rectTransform;
            backdropRect.anchorMin = backdropRect.anchorMax = new Vector2(0.5f, 0.5f);
            backdropRect.pivot = new Vector2(0.5f, 0.5f);
            backdropRect.anchoredPosition = position;
            backdropRect.sizeDelta = new Vector2(size + 8f, size + 8f);
            backdrop.color = backgroundColor;
            backdrop.sprite = null;
            backdrop.raycastTarget = false;

            Image art = EnsureImage(parent, artworkName);
            RectTransform artRect = art.rectTransform;
            artRect.anchorMin = artRect.anchorMax = new Vector2(0.5f, 0.5f);
            artRect.pivot = new Vector2(0.5f, 0.5f);
            artRect.anchoredPosition = position;
            artRect.sizeDelta = new Vector2(size, size);
            art.color = Color.white;
            art.raycastTarget = false;
            art.preserveAspect = true;
            backdropRect.SetAsLastSibling();
            artRect.SetAsLastSibling();

            Image rail = EnsureImage(backdropRect, "Accent Rail");
            RectTransform railRect = rail.rectTransform;
            railRect.anchorMin = new Vector2(0f, 0f);
            railRect.anchorMax = new Vector2(1f, 0f);
            railRect.pivot = new Vector2(0.5f, 0f);
            railRect.anchoredPosition = Vector2.zero;
            railRect.sizeDelta = new Vector2(0f, 3f);
            rail.color = accent;
            rail.sprite = null;
            rail.raycastTarget = false;
            return art;
        }

        private static void StylePanel(Transform root, string path, Color color)
        {
            Image image = root?.Find(path)?.GetComponent<Image>();
            if (image != null) image.color = color;
        }

        private static void TintAllText(Transform root, Color primary, Color secondary)
        {
            if (root == null) return;
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                bool isSecondary = text.name.IndexOf("Desc", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   text.name.IndexOf("Hint", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   text.name.IndexOf("Count", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   text.name.IndexOf("Question", System.StringComparison.OrdinalIgnoreCase) >= 0;
                text.color = isSecondary ? secondary : primary;
            }
        }

        private static void SetTextStyle(
            Transform root, string path, string value, Color color, float size, FontStyles style)
        {
            Text text = root?.Find(path)?.GetComponent<Text>();
            if (text == null) return;
            if (value != null) text.text = value;
            text.color = color;
            text.fontSize = size;
            text.fontStyle = style;
        }

        private static void SetButtonVisual(Transform root, string path, Color background, Color foreground)
        {
            Transform target = root?.Find(path);
            if (target == null) return;
            Image image = target.GetComponent<Image>();
            if (image != null) image.color = background;
            Button button = target.GetComponent<Button>();
            if (button != null)
            {
                ColorBlock colors = button.colors;
                colors.normalColor = background;
                colors.highlightedColor = Color.Lerp(background, Color.white, 0.12f);
                colors.selectedColor = colors.highlightedColor;
                colors.pressedColor = Color.Lerp(background, Color.black, 0.18f);
                colors.disabledColor = new Color(background.r * 0.45f, background.g * 0.45f, background.b * 0.45f, 0.7f);
                colors.colorMultiplier = 1f;
                button.colors = colors;
            }
            Text label = target.Find("Label")?.GetComponent<Text>() ?? target.GetComponentInChildren<Text>(true);
            if (label != null) label.color = foreground;
        }

        private static void ConfigureTextRect(
            Transform root,
            string path,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 position,
            Vector2 size,
            TextAlignmentOptions alignment)
        {
            Text text = root?.Find(path)?.GetComponent<Text>();
            if (text == null) return;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            text.alignment = alignment;
        }

        private static bool ConfigureProductionShell(
            Transform canvas,
            InventoryV3Controller inventory,
            InventoryLoadoutController loadout,
            InventoryFeatureShowcaseController features)
        {
            Transform window = canvas.Find("Inventory Window");
            Transform categoryRail = window?.Find("Category Rail");
            Transform details = window?.Find("Item Details Panel");
            if (window == null || categoryRail == null || details == null || inventory == null || loadout == null)
            {
                Debug.LogError("[Inventory V3] Production shell dependencies are missing.");
                return false;
            }

            var tabButtons = new Button[5];
            string[] tabNames = { "GENERAL", "WEAPONS", "ARMOUR", "RESOURCES", "KEY ITEMS" };
            for (int i = 0; i < tabButtons.Length; i++)
            {
                Transform tab = categoryRail.Find($"Category {i + 1}");
                tabButtons[i] = EnsureButton(tab);
                SetButtonLabel(tabButtons[i], tabNames[i]);

                Image activeRail = EnsureImage(tab, "Production Active Rail");
                RectTransform activeRailRect = activeRail.rectTransform;
                activeRailRect.anchorMin = new Vector2(0f, 0f);
                activeRailRect.anchorMax = new Vector2(0f, 1f);
                activeRailRect.pivot = new Vector2(0f, 0.5f);
                activeRailRect.anchoredPosition = Vector2.zero;
                activeRailRect.sizeDelta = new Vector2(5f, 0f);
                activeRail.color = new Color(0.054f, 0.571f, 0.456f, 1f);
                activeRail.raycastTarget = false;
                activeRail.gameObject.SetActive(i == 0);
            }

            Text categoryLabel = categoryRail.Find("Category Label")?.GetComponent<Text>();
            InventoryTabController tabs = canvas.GetComponent<InventoryTabController>();
            if (tabs == null) tabs = Undo.AddComponent<InventoryTabController>(canvas.gameObject);
            tabs.EditorConfigure(inventory, tabButtons, categoryLabel);
            EditorUtility.SetDirty(tabs);

            Transform gridPanel = window.Find("Inventory Grid Panel");
            Button sortToggle = EnsureButton(gridPanel?.Find("Sort Button"));
            if (gridPanel == null || sortToggle == null)
            {
                Debug.LogError("[Inventory V3] Inventory grid or Sort control is missing.");
                return false;
            }
            ConfigureInlineSortDropdown(canvas, inventory, gridPanel, sortToggle);

            InventoryGridHoverController gridHover = gridPanel.GetComponent<InventoryGridHoverController>();
            if (gridHover == null) gridHover = Undo.AddComponent<InventoryGridHoverController>(gridPanel.gameObject);
            gridHover.EditorConfigure(inventory);
            EditorUtility.SetDirty(gridHover);

            ConfigurePrimaryDetailsLayout(details);
            ConfigureDescriptionScroller(details);

            Transform actionGrid = details.Find("Primary Action Grid");
            if (actionGrid == null)
            {
                var gridObject = new GameObject("Primary Action Grid", typeof(RectTransform), typeof(GridLayoutGroup));
                Undo.RegisterCreatedObjectUndo(gridObject, "Create Inventory V3 primary actions");
                gridObject.layer = details.gameObject.layer;
                gridObject.transform.SetParent(details, false);
                actionGrid = gridObject.transform;
            }

            RectTransform gridRect = (RectTransform)actionGrid;
            gridRect.anchorMin = new Vector2(0f, 0f);
            gridRect.anchorMax = new Vector2(1f, 0f);
            gridRect.pivot = new Vector2(0.5f, 0f);
            gridRect.anchoredPosition = new Vector2(0f, 10f);
            gridRect.sizeDelta = new Vector2(-48f, 194f);
            GridLayoutGroup layout = actionGrid.GetComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(128f, 32f);
            layout.spacing = new Vector2(8f, 8f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 2;
            layout.childAlignment = TextAnchor.LowerCenter;

            Button use = details.GetComponentsInChildren<Button>(true).FirstOrDefault(button => button.name == "Use Button");
            Button drop = details.GetComponentsInChildren<Button>(true).FirstOrDefault(button => button.name == "Drop Button");
            if (use == null || drop == null)
            {
                Debug.LogError("[Inventory V3] Primary Use/Drop buttons are missing.");
                return false;
            }

            ReparentActionButton(use, actionGrid, "USE");
            ReparentActionButton(drop, actionGrid, "DROP");
            Button equip = EnsureActionButton(actionGrid, drop, "Equip Button", "EQUIP");
            Button offHand = EnsureActionButton(actionGrid, drop, "Off Hand Button", "EQUIP OFF HAND");
            Button unequip = EnsureActionButton(actionGrid, drop, "Unequip Button", "UNEQUIP");
            Button hotbar = EnsureActionButton(actionGrid, drop, "Hotbar Button", "ADD HOTBAR");
            Button split = EnsureActionButton(actionGrid, drop, "Split Button", "SPLIT STACK");
            Button delete = EnsureActionButton(actionGrid, drop, "Delete Button", "DELETE");
            Button sell = EnsureActionButton(actionGrid, drop, "Sell Button", "SELL");

            InventoryPrimaryActionsController primary = canvas.GetComponent<InventoryPrimaryActionsController>();
            if (primary == null) primary = Undo.AddComponent<InventoryPrimaryActionsController>(canvas.gameObject);
            primary.EditorConfigure(inventory, loadout, features, equip, unequip, hotbar, split, delete, sell, offHand);
            EditorUtility.SetDirty(primary);

            InventoryActionRunner actionRunner = canvas.GetComponent<InventoryActionRunner>();
            if (actionRunner == null) actionRunner = Undo.AddComponent<InventoryActionRunner>(canvas.gameObject);
            actionRunner.EditorConfigure(canvas.gameObject, features);
            EditorUtility.SetDirty(actionRunner);

            InventoryWorldDropService dropService = canvas.GetComponent<InventoryWorldDropService>();
            if (dropService == null) dropService = Undo.AddComponent<InventoryWorldDropService>(canvas.gameObject);
            Camera mainCamera = Camera.main;
            dropService.EditorConfigure(mainCamera != null ? mainCamera.transform : canvas);
            EditorUtility.SetDirty(dropService);

            Button close = EnsureButton(window.Find("Header/Close Button"));
            InventoryInputRouter inputRouter = canvas.GetComponent<InventoryInputRouter>();
            if (inputRouter == null) inputRouter = Undo.AddComponent<InventoryInputRouter>(canvas.gameObject);
            // The inventory's default buttons live in the InventoryV3 map of V3's input asset.
            var routerSerialized = new SerializedObject(inputRouter);
            SerializedProperty routerActions = routerSerialized.FindProperty("actions");
            if (routerActions != null && routerActions.objectReferenceValue == null)
            {
                routerActions.objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(InventoryV3ControllerSetupPlanner.UiActionAssetPath);
                routerSerialized.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(inputRouter);

            InventoryWindowController windowController = canvas.GetComponent<InventoryWindowController>();
            if (windowController == null) windowController = Undo.AddComponent<InventoryWindowController>(canvas.gameObject);
            windowController.EditorConfigure(window.gameObject, close, tabs, loadout, features);
            EditorUtility.SetDirty(windowController);

            InventoryUIStateCoordinator stateCoordinator = canvas.GetComponent<InventoryUIStateCoordinator>();
            if (stateCoordinator == null) stateCoordinator = Undo.AddComponent<InventoryUIStateCoordinator>(canvas.gameObject);
            // Gameplay input is disabled while an inventory screen is open so movement AND the camera freeze. The
            // demo player uses Malbers' new input stack (MInputLink/MFastInput); older rigs use MalbersInput. Collect
            // whichever are present so the camera actually locks (see the Camera-lock bug). The new-input types live
            // in an assembly this editor asmdef does not reference, so they are matched by type name.
            var gameplayBehaviours = new System.Collections.Generic.List<Behaviour>();
            AddInputBehaviourByTypeName(gameplayBehaviours, "MalbersAnimations.InputSystem.MInputLink");
            AddInputBehaviourByTypeName(gameplayBehaviours, "MalbersAnimations.InputSystem.MFastInput");
            var legacyInput = Object.FindAnyObjectByType<global::MalbersAnimations.MalbersInput>();
            if (legacyInput != null && !gameplayBehaviours.Contains(legacyInput)) gameplayBehaviours.Add(legacyInput);
            // Disabling the input drivers freezes movement but NOT the Cinemachine camera (its look input flows
            // through a different path). Also disable every Cinemachine brain so the camera itself locks while a
            // screen is open. The shop swaps Camera.enabled, not the brain, so this does not disturb shop cameras.
            AddAllBehavioursByTypeName(gameplayBehaviours, "Unity.Cinemachine.CinemachineBrain");
            stateCoordinator.EditorConfigure(gameplayBehaviours.ToArray(), true);
            EditorUtility.SetDirty(stateCoordinator);

            InventoryUIFocusController focusController = canvas.GetComponent<InventoryUIFocusController>();
            if (focusController == null) focusController = Undo.AddComponent<InventoryUIFocusController>(canvas.gameObject);
            GameObject featureContextRoot = canvas.Find("V3 Feature Mockups")?.gameObject;
            Selectable inventoryFirstSelection = window.GetComponentsInChildren<InventorySlotView>(true)
                .FirstOrDefault()?.GetComponent<Selectable>();
            focusController.EditorConfigure(stateCoordinator, inputRouter,
                new InventoryUIFocusContext(InventoryUIScreenState.Inventory, canvas.gameObject, inventoryFirstSelection),
                new InventoryUIFocusContext(InventoryUIScreenState.Chest, featureContextRoot),
                new InventoryUIFocusContext(InventoryUIScreenState.Shop, featureContextRoot),
                new InventoryUIFocusContext(InventoryUIScreenState.Cooking, featureContextRoot),
                new InventoryUIFocusContext(InventoryUIScreenState.Loot, featureContextRoot),
                new InventoryUIFocusContext(InventoryUIScreenState.Dialogue, featureContextRoot),
                new InventoryUIFocusContext(InventoryUIScreenState.Modal, canvas.Find("First Time Item Notification")?.gameObject));
            EditorUtility.SetDirty(focusController);

            InventoryChestCoordinator chestCoordinator = canvas.GetComponent<InventoryChestCoordinator>();
            if (chestCoordinator == null) chestCoordinator = Undo.AddComponent<InventoryChestCoordinator>(canvas.gameObject);
            Slider chestQuantity = canvas.Find("V3 Feature Mockups/03 Chest Storage/Window/Transfer Quantity Slider")?.GetComponent<Slider>();
            chestCoordinator.EditorConfigure(inventory, features, chestQuantity);
            EditorUtility.SetDirty(chestCoordinator);

            InventoryDialogueController dialogue = canvas.GetComponent<InventoryDialogueController>();
            if (dialogue == null) dialogue = Undo.AddComponent<InventoryDialogueController>(canvas.gameObject);
            Transform dialogueBox = canvas.Find("V3 Feature Mockups/05 Shop Dialogue/Window/Dialogue Box");
            dialogue.EditorConfigure(
                dialogueBox?.Find("Speaker")?.GetComponent<Text>(),
                dialogueBox?.Find("Dialogue")?.GetComponent<Text>(),
                EnsureButton(dialogueBox?.Find("Dialogue")),
                "ROWAN • FIELD QUARTERMASTER",
                new[]
                {
                    "Fresh supplies, repaired steel, and fair prices. What can I do for you?",
                    "I can buy most equipment, but quest items and protected keepsakes stay with their owner."
                });
            EditorUtility.SetDirty(dialogue);

            if (!ConfigureProductionNotifications(canvas, inventory, features))
            {
                return false;
            }

            InventoryQuestForgeAdapter questAdapter = canvas.GetComponent<InventoryQuestForgeAdapter>();
            if (questAdapter == null) questAdapter = Undo.AddComponent<InventoryQuestForgeAdapter>(canvas.gameObject);
            questAdapter.EditorConfigure(inventory, null);
            EditorUtility.SetDirty(questAdapter);

            InventoryQuestRewardService questRewards = canvas.GetComponent<InventoryQuestRewardService>();
            if (questRewards == null) questRewards = Undo.AddComponent<InventoryQuestRewardService>(canvas.gameObject);
            questRewards.EditorConfigure(inventory, features.CurrencyAccount);
            EditorUtility.SetDirty(questRewards);

            InventoryNotificationPresenter notificationPresenter = canvas.GetComponent<InventoryNotificationPresenter>();
            InventoryPersistenceCoordinator persistence = canvas.GetComponent<InventoryPersistenceCoordinator>();
            if (persistence == null) persistence = Undo.AddComponent<InventoryPersistenceCoordinator>(canvas.gameObject);
            persistence.EditorConfigure(inventory, loadout, features, notificationPresenter, inputRouter, features.RecipeCatalog);
            EditorUtility.SetDirty(persistence);
            ConfigureReleaseUI(canvas);
            return true;
        }

        private static Text EnsureItemSubtitle(Transform details, Text nameTemplate)
        {
            if (details == null || nameTemplate == null) return null;
            Transform existing = details.Find("Item Subtitle");
            Text subtitle;
            if (existing != null)
            {
                subtitle = existing.GetComponent<Text>();
            }
            else
            {
                var go = new GameObject("Item Subtitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                Undo.RegisterCreatedObjectUndo(go, "Create Inventory V3 item subtitle");
                go.layer = details.gameObject.layer;
                go.transform.SetParent(details, false);
                subtitle = go.GetComponent<Text>();
            }

            subtitle.font = nameTemplate.font;
            subtitle.fontSize = Mathf.Max(10, nameTemplate.fontSize - 8);
            subtitle.fontStyle = FontStyles.Bold;
            subtitle.color = new Color(0.25f, 0.78f, 0.68f, 1f);
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.raycastTarget = false;
            subtitle.text = string.Empty;
            return subtitle;
        }

        private static Image EnsureEquippedIndicator(Transform slot)
        {
            Image root = EnsureImage(slot, "Equipped Indicator");
            RectTransform rootRect = root.rectTransform;
            Stretch(rootRect, 0f);
            rootRect.localRotation = Quaternion.identity;
            rootRect.SetAsLastSibling();
            root.sprite = null;
            root.preserveAspect = false;
            root.color = Color.clear;
            root.raycastTarget = false;

            // Equipment is communicated with Malbers orange rather than the cyan
            // reserved for hover/focus. The marker sits at bottom-center, above the
            // selection and hotbar-state edges, without obscuring item quantities.
            Color equipmentOrange = new Color32(255, 77, 0, 255);
            Color slotInk = new Color32(2, 2, 12, 255);

            Image rail = EnsureImage(rootRect, "Equipment Rail");
            RectTransform railRect = rail.rectTransform;
            railRect.anchorMin = new Vector2(0.34f, 0f);
            railRect.anchorMax = new Vector2(0.66f, 0f);
            railRect.pivot = new Vector2(0.5f, 0f);
            railRect.anchoredPosition = new Vector2(0f, 5f);
            railRect.sizeDelta = new Vector2(0f, 3f);
            railRect.localRotation = Quaternion.identity;
            rail.color = equipmentOrange;
            rail.sprite = null;
            rail.raycastTarget = false;

            Image diamond = EnsureImage(rootRect, "Equipment Diamond");
            RectTransform diamondRect = diamond.rectTransform;
            diamondRect.anchorMin = diamondRect.anchorMax = new Vector2(0.5f, 0f);
            diamondRect.pivot = new Vector2(0.5f, 0.5f);
            diamondRect.anchoredPosition = new Vector2(0f, 6.5f);
            diamondRect.sizeDelta = new Vector2(12f, 12f);
            diamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            diamond.color = equipmentOrange;
            diamond.sprite = null;
            diamond.raycastTarget = false;

            Image core = EnsureImage(diamondRect, "Core");
            Stretch(core.rectTransform, 3f);
            core.rectTransform.localRotation = Quaternion.identity;
            core.color = slotInk;
            core.sprite = null;
            core.raycastTarget = false;

            Transform legacyGlyph = rootRect.Find("Glyph");
            if (legacyGlyph != null)
            {
                Undo.DestroyObjectImmediate(legacyGlyph.gameObject);
            }

            root.gameObject.SetActive(false);
            return root;
        }

        private static void EnsureSelectionLineFrame(RectTransform root, Color color)
        {
            Image top = EnsureImage(root, "Top Line");
            ConfigureFrameLine(top, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), color);

            Image bottom = EnsureImage(root, "Bottom Line");
            ConfigureFrameLine(bottom, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f), color);

            Image left = EnsureImage(root, "Left Line");
            ConfigureFrameLine(left, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2f, 0f), color);

            Image right = EnsureImage(root, "Right Line");
            ConfigureFrameLine(right, new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(1f, 0.5f), Vector2.zero, new Vector2(2f, 0f), color);

            root.SetAsLastSibling();
            root.gameObject.SetActive(false);
        }

        private static void ConfigureFrameLine(
            Image line,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Color color)
        {
            RectTransform rect = line.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            line.sprite = null;
            line.color = color;
            line.raycastTarget = false;
            line.enabled = true;
        }

        private static Button EnsureWindowCloseButton(Transform window)
        {
            if (window == null) return null;
            Image background = EnsureImage(window, "Close Button");
            RectTransform rect = background.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-18f, -18f);
            rect.sizeDelta = new Vector2(38f, 38f);
            rect.SetAsLastSibling();
            background.color = new Color32(20, 27, 31, 245);
            background.raycastTarget = true;

            Button button = background.GetComponent<Button>();
            if (button == null) button = Undo.AddComponent<Button>(background.gameObject);
            button.targetGraphic = background;

            Transform labelTransform = rect.Find("Label");
            Text label;
            if (labelTransform != null)
            {
                label = labelTransform.GetComponent<Text>();
            }
            else
            {
                var labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                Undo.RegisterCreatedObjectUndo(labelObject, "Create window close label");
                labelObject.layer = window.gameObject.layer;
                labelObject.transform.SetParent(rect, false);
                label = labelObject.GetComponent<Text>();
            }

            Stretch(label.rectTransform, 0f);
            label.text = "×";
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = 24f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(229, 224, 208, 255);
            label.raycastTarget = false;
            return button;
        }

        private static Image EnsureHotbarDurability(Transform slot)
        {
            Transform root = slot.Find("Runtime Durability");
            if (root == null)
            {
                var go = new GameObject("Runtime Durability", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                Undo.RegisterCreatedObjectUndo(go, "Create Inventory V3 durability bar");
                go.layer = slot.gameObject.layer;
                go.transform.SetParent(slot, false);
                root = go.transform;
            }

            RectTransform rootRect = (RectTransform)root;
            rootRect.anchorMin = new Vector2(0.08f, 0f);
            rootRect.anchorMax = new Vector2(0.92f, 0f);
            rootRect.pivot = new Vector2(0.5f, 0f);
            rootRect.anchoredPosition = new Vector2(0f, 4f);
            rootRect.sizeDelta = new Vector2(0f, 5f);
            Image background = root.GetComponent<Image>();
            background.color = new Color(0.01f, 0.02f, 0.03f, 0.9f);
            background.raycastTarget = false;

            Transform fillTransform = root.Find("Fill");
            Image fill;
            if (fillTransform != null)
            {
                fill = fillTransform.GetComponent<Image>();
            }
            else
            {
                var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                Undo.RegisterCreatedObjectUndo(fillObject, "Create Inventory V3 durability fill");
                fillObject.layer = slot.gameObject.layer;
                fillObject.transform.SetParent(root, false);
                fill = fillObject.GetComponent<Image>();
            }

            Stretch(fill.rectTransform, 1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.raycastTarget = false;
            root.gameObject.SetActive(false);
            return fill;
        }

        private static void ConfigureDescriptionScroller(Transform details)
        {
            if (details == null) return;
            Transform directDescription = details.Find("Description");
            Transform viewport = details.Find("Description Viewport");
            Text description = directDescription != null
                ? directDescription.GetComponent<Text>()
                : viewport?.Find("Description")?.GetComponent<Text>();
            if (description == null) return;

            if (viewport == null)
            {
                var viewportObject = new GameObject("Description Viewport", typeof(RectTransform), typeof(RectMask2D));
                Undo.RegisterCreatedObjectUndo(viewportObject, "Create Inventory V3 description viewport");
                viewportObject.layer = details.gameObject.layer;
                viewportObject.transform.SetParent(details, false);
                viewport = viewportObject.transform;

                RectTransform source = description.rectTransform;
                RectTransform target = (RectTransform)viewport;
                target.anchorMin = source.anchorMin;
                target.anchorMax = source.anchorMax;
                target.pivot = source.pivot;
                target.anchoredPosition = source.anchoredPosition;
                target.sizeDelta = source.sizeDelta;
                source.SetParent(viewport, false);
                source.anchorMin = new Vector2(0f, 1f);
                source.anchorMax = new Vector2(1f, 1f);
                source.pivot = new Vector2(0.5f, 1f);
                source.anchoredPosition = Vector2.zero;
                source.sizeDelta = new Vector2(0f, target.rect.height);
            }

            description.overflowMode = TextOverflowModes.Overflow;
            InventoryDescriptionScroller scroller = viewport.GetComponent<InventoryDescriptionScroller>();
            if (scroller == null) scroller = Undo.AddComponent<InventoryDescriptionScroller>(viewport.gameObject);
            scroller.EditorConfigure(description, viewport as RectTransform);
            EditorUtility.SetDirty(scroller);
        }

        private static void ConfigureReleaseUI(Transform canvas)
        {
            Canvas canvasComponent = canvas.GetComponent<Canvas>();
            if (canvasComponent == null) return;
            if (canvasComponent.GetComponent<InventoryDragGhost>() == null)
                Undo.AddComponent<InventoryDragGhost>(canvasComponent.gameObject);

            Transform safeRoot = canvas.Find("Production Safe Area");
            if (safeRoot == null)
            {
                var safeObject = new GameObject("Production Safe Area", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(safeObject, "Create Inventory V3 safe area");
                safeObject.layer = canvas.gameObject.layer;
                safeObject.transform.SetParent(canvas, false);
                safeRoot = safeObject.transform;
                Stretch((RectTransform)safeRoot, 0f);
            }
            InventorySafeArea safeArea = safeRoot.GetComponent<InventorySafeArea>();
            if (safeArea == null) safeArea = Undo.AddComponent<InventorySafeArea>(safeRoot.gameObject);
            safeArea.EditorConfigure(safeRoot as RectTransform);
            EditorUtility.SetDirty(safeArea);

            InventoryResponsiveLayout responsive = canvas.GetComponent<InventoryResponsiveLayout>();
            if (responsive != null)
            {
                Transform featureRoot = canvas.Find("V3 Feature Mockups");
                RectTransform[] featureWindows = featureRoot == null
                    ? new RectTransform[0]
                    : featureRoot.Cast<Transform>().Select(root => root.Find("Window") as RectTransform).ToArray();
                responsive.EditorConfigure(
                    safeRoot as RectTransform,
                    canvas.Find("Inventory Window") as RectTransform,
                    featureWindows);
                EditorUtility.SetDirty(responsive);
            }

            foreach (Button button in canvas.GetComponentsInChildren<Button>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(button.gameObject);
                if (button.GetComponent<InventoryUIFeedback>() == null)
                    Undo.AddComponent<InventoryUIFeedback>(button.gameObject);
                InventoryAccessibilityNode node = button.GetComponent<InventoryAccessibilityNode>();
                if (node == null) node = Undo.AddComponent<InventoryAccessibilityNode>(button.gameObject);
                Text label = button.GetComponentInChildren<Text>(true);
                string stablePath = GetHierarchyPath(button.transform);
                node.EditorConfigure("inventory-v3/" + stablePath, label, button.name);
                EditorUtility.SetDirty(node);
                if (label != null)
                {
                    InventoryLocalizedText localized = label.GetComponent<InventoryLocalizedText>();
                    if (localized == null) localized = Undo.AddComponent<InventoryLocalizedText>(label.gameObject);
                    localized.EditorConfigure(label, "inventory-v3.control." + stablePath, label.text);
                    EditorUtility.SetDirty(localized);
                }
            }
        }

        private static string GetHierarchyPath(Transform value)
        {
            var names = new Stack<string>();
            for (Transform current = value; current != null; current = current.parent) names.Push(current.name);
            return string.Join("/", names.ToArray()).ToLowerInvariant().Replace(" ", "-");
        }

        private static void ConfigureDedicatedStackSplit(Transform featureRoot)
        {
            Transform window = featureRoot?.Find("Window");
            Transform sortOptions = window?.Find("Sort Options");
            RectTransform stackSplit = window?.Find("Stack Split") as RectTransform;
            Text title = window?.Find("Title")?.GetComponent<Text>();
            if (window == null || sortOptions == null || stackSplit == null)
            {
                return;
            }

            sortOptions.gameObject.SetActive(false);
            stackSplit.anchoredPosition = new Vector2(0f, 20f);
            stackSplit.sizeDelta = new Vector2(720f, 610f);
            if (title != null)
            {
                title.text = "Inventory Utilities  •  Stack Splitting";
            }
        }

        private static void ConfigureInlineSortDropdown(
            Transform canvas,
            InventoryV3Controller inventory,
            Transform gridPanel,
            Button toggle)
        {
            SetButtonLabel(toggle, "SORT");

            Image menuBackground = EnsureImage(gridPanel, "Sort Dropdown Menu");
            RectTransform menuRect = menuBackground.rectTransform;
            menuRect.anchorMin = menuRect.anchorMax = new Vector2(1f, 1f);
            menuRect.pivot = new Vector2(1f, 1f);
            menuRect.anchoredPosition = new Vector2(-18f, -58f);
            menuRect.sizeDelta = new Vector2(176f, 288f);
            menuBackground.color = new Color(0.025f, 0.045f, 0.065f, 0.99f);
            menuBackground.raycastTarget = true;
            menuRect.SetAsLastSibling();

            string[] names = { "Manual", "Name A-Z", "Name Z-A", "Item Type", "Rarity", "Quantity", "Weight", "Newest" };
            InventorySortMode[] modes =
            {
                InventorySortMode.Manual,
                InventorySortMode.NameAscending,
                InventorySortMode.NameDescending,
                InventorySortMode.ItemType,
                InventorySortMode.RarityDescending,
                InventorySortMode.QuantityDescending,
                InventorySortMode.WeightDescending,
                InventorySortMode.NewestFirst
            };
            var buttons = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string objectName = $"Sort {names[i]}";
                Transform existing = menuRect.Find(objectName);
                if (existing == null)
                {
                    GameObject clone = Object.Instantiate(toggle.gameObject, menuRect, false);
                    clone.name = objectName;
                    Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 sort dropdown option");
                    existing = clone.transform;
                }

                RectTransform optionRect = existing as RectTransform;
                optionRect.anchorMin = new Vector2(0f, 1f);
                optionRect.anchorMax = new Vector2(1f, 1f);
                optionRect.pivot = new Vector2(0.5f, 1f);
                optionRect.anchoredPosition = new Vector2(0f, -8f - i * 34f);
                optionRect.sizeDelta = new Vector2(-16f, 30f);
                buttons[i] = EnsureButton(existing);
                SetButtonLabel(buttons[i], names[i].ToUpperInvariant());
                Image optionBackground = existing.GetComponent<Image>();
                if (optionBackground != null)
                {
                    optionBackground.color = i == 4
                        ? new Color(0.055f, 0.22f, 0.22f, 1f)
                        : new Color(0.035f, 0.098f, 0.137f, 1f);
                }
            }

            InventorySortDropdownController dropdown = canvas.GetComponent<InventorySortDropdownController>();
            if (dropdown == null) dropdown = Undo.AddComponent<InventorySortDropdownController>(canvas.gameObject);
            dropdown.EditorConfigure(inventory, toggle, menuBackground.gameObject, buttons, modes);
            menuBackground.gameObject.SetActive(false);
            EditorUtility.SetDirty(dropdown);
        }

        private static void ConfigurePrimaryDetailsLayout(Transform details)
        {
            SetTopAnchoredRect(details.Find("Item Preview") as RectTransform, -62f, 120f);
            SetTopAnchoredRect(details.Find("Item Name") as RectTransform, -194f, 40f);
            SetTopAnchoredRect(details.Find("Item Subtitle") as RectTransform, -230f, 20f);
            SetTopAnchoredRect(details.Find("Item Type") as RectTransform, -252f, 26f);
            RectTransform description = (details.Find("Description Viewport") ?? details.Find("Description")) as RectTransform;
            SetTopAnchoredRect(description, -292f, 58f);
            SetTopAnchoredRect(details.Find("Stats") as RectTransform, -362f, 66f);
        }

        private static void SetTopAnchoredRect(RectTransform rect, float topOffset, float height)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, topOffset);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            EditorUtility.SetDirty(rect);
        }

        private static bool ConfigureProductionNotifications(
            Transform canvas,
            InventoryV3Controller inventory,
            InventoryFeatureShowcaseController features)
        {
            Transform template = canvas.Find(
                "V3 Feature Mockups/09 Notifications/Window/Notification Stack/Notification 1");
            if (template == null)
            {
                Debug.LogError("[Inventory V3] Notification template is missing.");
                return false;
            }

            Transform root = canvas.Find("Production Notifications");
            if (root == null)
            {
                var rootObject = new GameObject(
                    "Production Notifications", typeof(RectTransform), typeof(VerticalLayoutGroup));
                Undo.RegisterCreatedObjectUndo(rootObject, "Create Inventory V3 notification presenter");
                rootObject.layer = canvas.gameObject.layer;
                rootObject.transform.SetParent(canvas, false);
                root = rootObject.transform;
            }

            RectTransform rootRect = (RectTransform)root;
            rootRect.anchorMin = new Vector2(1f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(1f, 1f);
            rootRect.anchoredPosition = new Vector2(-24f, -24f);
            rootRect.sizeDelta = new Vector2(380f, 440f);
            VerticalLayoutGroup layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperRight;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var rows = new GameObject[4];
            for (int i = 0; i < rows.Length; i++)
            {
                Transform row = root.Find($"Notification {i + 1}");
                if (row == null)
                {
                    GameObject clone = Object.Instantiate(template.gameObject, root, false);
                    clone.name = $"Notification {i + 1}";
                    Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 notification row");
                    row = clone.transform;
                }
                RectTransform rowRect = (RectTransform)row;
                rowRect.anchorMin = rowRect.anchorMax = new Vector2(0f, 1f);
                rowRect.pivot = new Vector2(0.5f, 0.5f);
                rowRect.anchoredPosition = new Vector2(190f, -46f - (i * 100f));
                rowRect.sizeDelta = new Vector2(380f, 92f);
                ConfigureNotificationRowLayout(row);
                rows[i] = row.gameObject;
                rows[i].SetActive(false);
                EditorUtility.SetDirty(rowRect);
            }

            Transform modal = canvas.Find("First Time Item Notification");
            if (modal == null)
            {
                GameObject clone = Object.Instantiate(template.gameObject, canvas, false);
                clone.name = "First Time Item Notification";
                Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 first-time notification");
                modal = clone.transform;
            }
            RectTransform modalRect = (RectTransform)modal;
            modalRect.anchorMin = modalRect.anchorMax = modalRect.pivot = new Vector2(0.5f, 0.5f);
            modalRect.anchoredPosition = Vector2.zero;
            modalRect.sizeDelta = new Vector2(560f, 170f);
            Button close = EnsureWindowCloseButton(modal);
            Text title = modal.Find("Title")?.GetComponent<Text>();
            Text body = modal.Find("Body")?.GetComponent<Text>();
            Image itemIcon = EnsureImage(modal, "Item Icon");
            ConfigureFirstTimeNotificationLayout(modal, title, body, itemIcon);
            itemIcon.preserveAspect = true;
            itemIcon.raycastTarget = false;
            modal.gameObject.SetActive(false);

            InventoryNotificationPresenter presenter = canvas.GetComponent<InventoryNotificationPresenter>();
            if (presenter == null) presenter = Undo.AddComponent<InventoryNotificationPresenter>(canvas.gameObject);
            InventoryNotificationManager manager = canvas.GetComponent<InventoryNotificationManager>();
            if (manager == null) manager = Undo.AddComponent<InventoryNotificationManager>(canvas.gameObject);
            presenter.EditorConfigure(manager, features, inventory, rootRect, rows, modal.gameObject, title, body, close, itemIcon);
            manager.EditorConfigure(inventory, features, presenter);
            manager.EditorUseRecommendedNotices(InventoryV3NotificationStyleAssets.EnsureDefault());
            features.EditorConfigureNotifications(manager);
            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(features);
            return true;
        }

        private static void ConfigureFirstTimeNotificationLayout(
            Transform modal,
            Text title,
            Text body,
            Image itemIcon)
        {
            if (modal == null)
            {
                return;
            }

            Text status = modal.Find("Icon")?.GetComponent<Text>();
            if (status != null)
            {
                status.text = "+";
                status.alignment = TextAlignmentOptions.Center;
            }

            ConfigureNotificationRect(
                modal.Find("Accent") as RectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0f),
                new Vector2(8f, 150f));

            ConfigureNotificationRect(
                modal.Find("Icon") as RectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(34f, 0f),
                new Vector2(36f, 36f));

            ConfigureNotificationRect(
                itemIcon != null ? itemIcon.rectTransform : null,
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(88f, 0f),
                new Vector2(72f, 72f));

            ConfigureNotificationRect(
                title != null ? title.rectTransform : null,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(136f, 24f),
                new Vector2(330f, 32f));

            ConfigureNotificationRect(
                body != null ? body.rectTransform : null,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(136f, -22f),
                new Vector2(330f, 52f));

            ConfigureNotificationRect(
                modal.Find("Timer") as RectTransform,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f),
                new Vector2(54f, 28f));

            if (title != null)
            {
                title.alignment = TextAlignmentOptions.Left;
                title.textWrappingMode = TextWrappingModes.Normal;
                title.overflowMode = TextOverflowModes.Truncate;
                EditorUtility.SetDirty(title);
            }

            if (body != null)
            {
                body.alignment = TextAlignmentOptions.Left;
                body.textWrappingMode = TextWrappingModes.Normal;
                body.overflowMode = TextOverflowModes.Truncate;
                EditorUtility.SetDirty(body);
            }
        }

        private static void ConfigureNotificationRowLayout(Transform row)
        {
            if (row == null) return;
            Text status = row.Find("Icon")?.GetComponent<Text>();
            Text title = row.Find("Title")?.GetComponent<Text>();
            Text body = row.Find("Body")?.GetComponent<Text>();
            Text timer = row.Find("Timer")?.GetComponent<Text>();
            Image itemIcon = EnsureImage(row, "Item Icon");
            if (status != null) status.text = "+";

            ConfigureNotificationRect(row.Find("Accent") as RectTransform, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 76f));
            ConfigureNotificationRect(status != null ? status.rectTransform : null, new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(24f, 0f), new Vector2(24f, 24f));
            ConfigureNotificationRect(itemIcon.rectTransform, new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(44f, 44f));
            ConfigureNotificationRect(title != null ? title.rectTransform : null, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(94f, 15f), new Vector2(220f, 24f));
            ConfigureNotificationRect(body != null ? body.rectTransform : null, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(94f, -16f), new Vector2(220f, 34f));
            ConfigureNotificationRect(timer != null ? timer.rectTransform : null, new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-38f, 0f), new Vector2(50f, 24f));

            Button close = row.Find("Close")?.GetComponent<Button>();
            if (close == null)
            {
                close = EnsureWindowCloseButton(row);
                close.gameObject.name = "Close";
            }
            RectTransform closeRect = close.transform as RectTransform;
            closeRect.anchoredPosition = new Vector2(-8f, -8f);
            closeRect.sizeDelta = new Vector2(22f, 22f);
            Text closeLabel = close.GetComponentInChildren<Text>(true);
            if (closeLabel != null) closeLabel.fontSize = 16f;

            itemIcon.preserveAspect = true;
            itemIcon.raycastTarget = false;
            itemIcon.enabled = false;
            if (title != null) { title.alignment = TextAlignmentOptions.Left; title.overflowMode = TextOverflowModes.Ellipsis; }
            if (body != null) { body.alignment = TextAlignmentOptions.Left; body.textWrappingMode = TextWrappingModes.Normal; body.overflowMode = TextOverflowModes.Ellipsis; }
            if (timer != null) timer.alignment = TextAlignmentOptions.Right;
        }

        private static void ConfigureNotificationRect(
            RectTransform rect,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            EditorUtility.SetDirty(rect);
        }

        private static Button EnsureActionButton(Transform parent, Button template, string name, string label)
        {
            Transform existing = parent.Find(name);
            Button button;
            if (existing != null)
            {
                button = existing.GetComponent<Button>();
            }
            else
            {
                GameObject clone = Object.Instantiate(template.gameObject, parent, false);
                clone.name = name;
                Undo.RegisterCreatedObjectUndo(clone, "Create Inventory V3 action button");
                button = clone.GetComponent<Button>();
            }

            SetButtonLabel(button, label);
            return button;
        }

        private static InventoryPagedCollectionView EnsurePagedCollection(
            Transform root,
            IEnumerable<GameObject> candidateRows,
            int pageSize,
            string pagerName)
        {
            if (root == null) return null;
            GameObject[] rows = candidateRows?.Where(row => row != null).Take(pageSize).ToArray() ?? new GameObject[0];
            if (rows.Length == 0) return null;

            InventoryPagedCollectionView view = root.GetComponent<InventoryPagedCollectionView>();
            if (view == null) view = Undo.AddComponent<InventoryPagedCollectionView>(root.gameObject);
            PagerControls pager = EnsurePager(root, pagerName);
            view.EditorConfigure(pageSize, rows[0], rows, pager.Previous, pager.Next, pager.Label);
            EditorUtility.SetDirty(view);
            return view;
        }

        private static PagerControls EnsurePager(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            RectTransform root;
            if (existing != null)
            {
                root = existing as RectTransform;
            }
            else
            {
                var pager = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
                Undo.RegisterCreatedObjectUndo(pager, "Create Inventory V3 pager");
                pager.layer = parent.gameObject.layer;
                pager.transform.SetParent(parent, false);
                root = pager.GetComponent<RectTransform>();
            }

            LayoutElement layoutElement = root.GetComponent<LayoutElement>();
            layoutElement.ignoreLayout = true;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -6f);
            root.sizeDelta = new Vector2(160f, 24f);

            TMP_FontAsset font = parent.GetComponentInChildren<Text>(true)?.font ?? TMP_Settings.defaultFontAsset;
            Button previous = EnsurePagerButton(root, "Previous", "‹", new Vector2(-64f, 0f), font);
            Button next = EnsurePagerButton(root, "Next", "›", new Vector2(64f, 0f), font);
            Text label = EnsurePagerLabel(root, "Page", font);
            root.gameObject.SetActive(false);
            return new PagerControls(previous, next, label);
        }

        private static Button EnsurePagerButton(
            Transform parent,
            string name,
            string label,
            Vector2 position,
            TMP_FontAsset font)
        {
            Transform existing = parent.Find(name);
            GameObject target = existing != null ? existing.gameObject : null;
            if (target == null)
            {
                target = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                Undo.RegisterCreatedObjectUndo(target, "Create Inventory V3 pager button");
                target.layer = parent.gameObject.layer;
                target.transform.SetParent(parent, false);
            }
            RectTransform rect = target.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(28f, 22f);
            Image image = target.GetComponent<Image>();
            image.color = new Color32(17, 72, 72, 255);
            Button button = target.GetComponent<Button>();
            button.targetGraphic = image;
            EnsurePagerLabel(target.transform, "Label", font).text = label;
            return button;
        }

        private static Text EnsurePagerLabel(Transform parent, string name, TMP_FontAsset font)
        {
            Transform existing = parent.Find(name);
            Text text;
            if (existing != null)
            {
                text = existing.GetComponent<Text>();
            }
            else
            {
                var label = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                Undo.RegisterCreatedObjectUndo(label, "Create Inventory V3 pager label");
                label.layer = parent.gameObject.layer;
                label.transform.SetParent(parent, false);
                text = label.GetComponent<Text>();
            }
            Stretch(text.rectTransform, 0f);
            text.font = font;
            text.fontSize = 11;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color32(222, 216, 198, 255);
            text.raycastTarget = false;
            return text;
        }

        private readonly struct PagerControls
        {
            public PagerControls(Button previous, Button next, Text label)
            {
                Previous = previous;
                Next = next;
                Label = label;
            }

            public Button Previous { get; }
            public Button Next { get; }
            public Text Label { get; }
        }

        private static void ReparentActionButton(Button button, Transform parent, string label)
        {
            if (button.transform.parent != parent)
            {
                Undo.SetTransformParent(button.transform, parent, "Move Inventory V3 action button");
            }
            SetButtonLabel(button, label);
        }

        private static void SetButtonLabel(Button button, string label)
        {
            if (button == null)
            {
                return;
            }

            Text text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.text = label;
                text.fontSize = Mathf.Min(text.fontSize, 13);
            }
        }

        private static Button EnsureButton(Transform target)
        {
            if (target == null)
            {
                return null;
            }

            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic == null)
            {
                Image transparent = Undo.AddComponent<Image>(target.gameObject);
                transparent.color = Color.clear;
                transparent.raycastTarget = true;
                graphic = transparent;
            }

            Button button = target.GetComponent<Button>();
            if (button == null)
            {
                button = Undo.AddComponent<Button>(target.gameObject);
            }
            button.targetGraphic = graphic;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            button.navigation = navigation;
            return button;
        }

        private static Slider EnsureSlider(Transform target, float minimum, float maximum)
        {
            if (target == null)
            {
                return null;
            }

            Slider slider = target.GetComponent<Slider>();
            if (slider == null)
            {
                slider = Undo.AddComponent<Slider>(target.gameObject);
            }
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.wholeNumbers = true;
            slider.direction = Slider.Direction.LeftToRight;
            slider.fillRect = target.Find("Fill")?.GetComponent<RectTransform>();
            slider.targetGraphic = target.GetComponent<Graphic>();
            Navigation navigation = slider.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            slider.navigation = navigation;
            return slider;
        }

        private static void EnsureOptionalClone(Transform parent, Transform template, bool keepEnabled)
        {
            if (parent == null || template == null)
            {
                return;
            }

            Transform clone = EnsureChildClone(parent, template);
            Image image = clone.GetComponent<Image>();
            if (image != null)
            {
                image.enabled = keepEnabled;
                image.raycastTarget = false;
            }
        }

        private static void Stretch(RectTransform rectTransform, float inset)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = new Vector2(inset, inset);
            rectTransform.offsetMax = new Vector2(-inset, -inset);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = path.Substring(0, path.LastIndexOf('/'));
            string folder = path.Substring(path.LastIndexOf('/') + 1);
            AssetDatabase.CreateFolder(parent, folder);
        }
    }
}
