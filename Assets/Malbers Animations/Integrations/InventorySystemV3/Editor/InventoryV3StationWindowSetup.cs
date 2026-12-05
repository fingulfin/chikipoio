using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Adds the crafting station window to the production UI prefab and the demo scene, wires it into the existing
    /// screen, focus, input, notification, persistence, and inventory components, and creates the demo Forge content
    /// (station type, recipes, workbench catalog, and a world station). Idempotent: running it again updates in place.
    /// </summary>
    public static class InventoryV3StationWindowSetup
    {
        public static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        public static readonly string PrefabPath = Root + "/Prefabs/InventoryV3ProductionUI_v1.prefab";
        public static readonly string StationFolder = Root + "/Data/Stations";
        public static readonly string ForgePath = StationFolder + "/InventoryV3ForgeStation.asset";
        public static readonly string CampfirePath = StationFolder + "/InventoryV3CampfireStation.asset";
        public static readonly string EnchantingTablePath = StationFolder + "/InventoryV3EnchantingTableStation.asset";
        public static readonly string SmelterPath = StationFolder + "/InventoryV3SmelterStation.asset";
        public const string SmelterObjectName = "Crafting Station - Smelter";
        public const string SmelterStationId = "malbers.v3.demo.world.smelter";
        public const string CampfireStationId = "malbers.v3.demo.world.campfire";
        public const string BellowsObjectName = "Forge Bellows (add-on)";
        public const string EnchantingTableObjectName = "Crafting Station - Enchanting Table";
        public const string EnchantingTableStationId = "malbers.v3.demo.world.enchanting-table";
        public static readonly string EnchantmentFolder = Root + "/Data/Enchantments";
        public static readonly string LegacyCatalogPath = Root + "/Data/InventoryV3DemoRecipeCatalog.asset";
        public static readonly string WorkbenchCatalogPath = Root + "/Data/InventoryV3WorkbenchRecipeCatalog.asset";
        public static readonly string RecipeFolder = Root + "/Data/Recipes";
        public const string WindowName = "Station Window";
        public const string TrackerName = "Pinned Recipe Tracker";
        public const string QueueWidgetName = "Crafting Queue Widget";
        public static readonly string ProfileFolder = Root + "/Data/Profiles";
        public static readonly string SalvageProfilePath = ProfileFolder + "/InventoryV3SalvageProfile.asset";
        public static readonly string RepairProfilePath = ProfileFolder + "/InventoryV3RepairProfile.asset";
        public static readonly string EnhancementProfilePath = ProfileFolder + "/InventoryV3EnhancementProfile.asset";
        public static readonly string ModificationCatalogPath = Root + "/Data/InventoryV3ModificationCatalog.asset";
        public static readonly string ItemFolder = Root + "/Data/Items";
        public static readonly string SocketableFolder = Root + "/Data/Socketables";
        public static readonly string RuneWordFolder = Root + "/Data/RuneWords";
        public static readonly string DemoItemCatalogPath = Root + "/Data/InventoryV3DemoCatalog.asset";
        public const string ForgeStationId = "malbers.v3.demo.world.forge";
        public const string ForgeObjectName = "Crafting Station - Forge";

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Set Up Crafting Station Window")]
        private static void RunFromMenu()
        {
            Debug.Log("[Inventory V3] " + SetUpAll());
        }

        /// <summary>Builds content, configures the production prefab, and configures the open demo scene.</summary>
        public static string SetUpAll()
        {
            InventoryV3QuestForgeThemeAssets.EnsureAll();
            EnsureDemoContent(out InventoryStationType forge, out InventoryRecipeCatalog catalog);
            string prefab = ConfigurePrefab(catalog);
            string scene = ConfigureOpenScene(forge, catalog);
            AssetDatabase.SaveAssets();
            return $"Crafting station window ready. Prefab: {prefab} Scene: {scene}";
        }

        public static string ConfigurePrefab(InventoryRecipeCatalog catalog)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                // The prefab root holds the canvas and event system as children; the window must live under the canvas.
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "no canvas in the production prefab.";
                RemoveMisplacedRootContent(root, canvas.gameObject);
                string result = ConfigureCanvas(canvas.gameObject, catalog, null);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return result;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Removes station content that earlier versions of this tool added to the prefab root instead of the canvas.</summary>
        private static void RemoveMisplacedRootContent(GameObject root, GameObject canvas)
        {
            if (root == canvas) return;
            foreach (string name in new[] { WindowName, TrackerName, QueueWidgetName })
            {
                Transform stray = root.transform.Find(name);
                if (stray != null) Object.DestroyImmediate(stray.gameObject);
            }
            InventoryInstanceStats stats = root.GetComponent<InventoryInstanceStats>();
            if (stats != null) Object.DestroyImmediate(stats);
            InventoryWorkbench workbench = root.GetComponent<InventoryWorkbench>();
            if (workbench != null) Object.DestroyImmediate(workbench);
        }

        public static string ConfigureOpenScene(InventoryStationType forge, InventoryRecipeCatalog catalog)
        {
            GameObject canvas = GameObject.Find("Inventory V3 Canvas");
            if (canvas == null) return "no 'Inventory V3 Canvas' in the open scene.";
            MalbersInventoryPlayerBridge player = Object.FindAnyObjectByType<MalbersInventoryPlayerBridge>(FindObjectsInactive.Include);
            string result = ConfigureCanvas(canvas, catalog, player != null ? player.gameObject : null);
            InventoryStationWindowController stationWindow = canvas.GetComponentInChildren<InventoryStationWindowController>(true);
            result += " " + EnsureWorldForge(stationWindow, forge);
            result += " " + EnsureWorldStation(stationWindow, AssetDatabase.LoadAssetAtPath<InventoryStationType>(EnchantingTablePath),
                EnchantingTableObjectName, new Vector3(-6.4f, 0f, 0f), "Enchanting Table", "Field camp", EnchantingTableStationId,
                "Enchant weapons and armour.");
            result += " " + EnsureWorldStation(stationWindow, AssetDatabase.LoadAssetAtPath<InventoryStationType>(SmelterPath),
                SmelterObjectName, new Vector3(-9.6f, 0f, 0f), "Smelter", "Field camp", SmelterStationId,
                "Smelt ore into ingots over time.");
            result += " " + MigrateCampfire(stationWindow, canvas.GetComponent<InventoryFeatureShowcaseController>());
            result += " " + EnsureForgeBellows(forge);
            EditorSceneManager.MarkSceneDirty(canvas.scene);
            EditorSceneManager.SaveScene(canvas.scene);
            return result;
        }

        /// <summary>Adds and wires the workbench and station window on a production canvas root.</summary>
        public static string ConfigureCanvas(GameObject canvas, InventoryRecipeCatalog catalog, GameObject actor)
        {
            InventoryUITheme theme = InventoryV3ThemeAssets.ThemeOf(canvas);
            var inventory = canvas.GetComponent<InventoryV3Controller>();
            var loadout = canvas.GetComponent<InventoryLoadoutController>();
            var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
            var uiState = canvas.GetComponent<InventoryUIStateCoordinator>();
            var focus = canvas.GetComponent<InventoryUIFocusController>();
            var input = canvas.GetComponent<InventoryInputRouter>();
            var notifications = canvas.GetComponent<InventoryNotificationManager>();
            var account = canvas.GetComponent<InventoryCurrencyAccount>();
            var persistence = canvas.GetComponent<InventoryPersistenceCoordinator>();
            var windowController = canvas.GetComponent<InventoryWindowController>();

            InventoryWorkbench workbench = canvas.GetComponent<InventoryWorkbench>();
            if (workbench == null) workbench = canvas.AddComponent<InventoryWorkbench>();
            workbench.Configure(inventory, catalog, account);
            EditorUtility.SetDirty(workbench);

            Transform existing = canvas.transform.Find(WindowName);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var windowObject = new GameObject(WindowName, typeof(RectTransform));
            windowObject.layer = canvas.layer;
            var rect = (RectTransform)windowObject.transform;
            rect.SetParent(canvas.transform, false);
            rect.SetAsLastSibling();
            InventoryStationWindowView view = InventoryStationWindowBuilder.Build(rect, theme);
            var controller = windowObject.AddComponent<InventoryStationWindowController>();
            controller.Configure(view, theme, workbench, loadout, uiState, focus, input, notifications, actor);
            windowObject.SetActive(false);

            SetReference(showcase, "workbench", workbench);
            SetReference(persistence, "recipeCatalog", catalog);
            SetReference(windowController, "stationWindow", controller);
            EnsureFocusContext(focus, view);
            EnsureTracker(canvas, workbench, loadout, uiState, theme, rect);
            EnsureQueueWidget(canvas, workbench, uiState, theme, rect);
            workbench.SetNotifications(notifications);
            var modificationCatalog = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(ModificationCatalogPath);
            workbench.SetModificationRules(modificationCatalog);
            workbench.SetItemProfiles(AssetDatabase.LoadAssetAtPath<InventorySalvageProfile>(SalvageProfilePath),
                AssetDatabase.LoadAssetAtPath<InventoryRepairProfile>(RepairProfilePath));
            InventoryInstanceStats stats = canvas.GetComponent<InventoryInstanceStats>();
            if (stats == null) stats = canvas.AddComponent<InventoryInstanceStats>();
            stats.Configure(inventory, loadout, actor, modificationCatalog);
            EditorUtility.SetDirty(stats);
            EditorUtility.SetDirty(workbench);
            SetReference(persistence, "workbench", workbench);
            return "window and pinned recipe tracker built and wired.";
        }

        /// <summary>Adds the HUD tracker as a full-screen, non-interactive layer drawn under the station window.</summary>
        private static void EnsureTracker(GameObject canvas, InventoryWorkbench workbench, InventoryLoadoutController loadout,
            InventoryUIStateCoordinator uiState, InventoryUITheme theme, RectTransform window)
        {
            Transform existing = canvas.transform.Find(TrackerName);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var trackerObject = new GameObject(TrackerName, typeof(RectTransform));
            trackerObject.layer = canvas.layer;
            var rect = (RectTransform)trackerObject.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetSiblingIndex(window.GetSiblingIndex());
            trackerObject.AddComponent<InventoryPinnedRecipeTracker>().Configure(workbench, loadout, uiState, theme);
        }

        /// <summary>Adds the HUD queue widget as a full-screen, non-interactive layer drawn under the station window.</summary>
        private static void EnsureQueueWidget(GameObject canvas, InventoryWorkbench workbench, InventoryUIStateCoordinator uiState,
            InventoryUITheme theme, RectTransform window)
        {
            Transform existing = canvas.transform.Find(QueueWidgetName);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var widgetObject = new GameObject(QueueWidgetName, typeof(RectTransform));
            widgetObject.layer = canvas.layer;
            var rect = (RectTransform)widgetObject.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetSiblingIndex(window.GetSiblingIndex());
            widgetObject.AddComponent<InventoryStationQueueWidget>().Configure(workbench, uiState, theme);
        }

        private static void EnsureFocusContext(InventoryUIFocusController focus, InventoryStationWindowView view)
        {
            if (focus == null) return;
            var so = new SerializedObject(focus);
            SerializedProperty contexts = so.FindProperty("contexts");
            int index = -1;
            for (int i = 0; i < contexts.arraySize; i++)
                if (contexts.GetArrayElementAtIndex(i).FindPropertyRelative("state").enumValueIndex == (int)InventoryUIScreenState.Station)
                    index = i;
            if (index < 0)
            {
                index = contexts.arraySize;
                contexts.InsertArrayElementAtIndex(index);
            }

            SerializedProperty entry = contexts.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("state").enumValueIndex = (int)InventoryUIScreenState.Station;
            entry.FindPropertyRelative("root").objectReferenceValue = view.window.gameObject;
            entry.FindPropertyRelative("firstSelection").objectReferenceValue = view.craftButton;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string EnsureWorldForge(InventoryStationWindowController window, InventoryStationType forge)
        {
            InventoryCraftingStation station = Object.FindObjectsByType<InventoryCraftingStation>(FindObjectsInactive.Include)
                .FirstOrDefault(value => value.name == ForgeObjectName);
            if (station == null)
            {
                InventoryCookingStation campfire = Object.FindAnyObjectByType<InventoryCookingStation>(FindObjectsInactive.Include);
                if (campfire == null) return "no campfire to copy for the world Forge.";
                GameObject copy = Object.Instantiate(campfire.gameObject, campfire.transform.parent);
                copy.name = ForgeObjectName;
                copy.transform.position = campfire.transform.position + new Vector3(-3.2f, 0f, 0f);
                Object.DestroyImmediate(copy.GetComponent<InventoryCookingStation>());
                station = copy.GetComponent<InventoryCraftingStation>();
                if (station == null) station = copy.AddComponent<InventoryCraftingStation>();
            }

            station.Configure(forge, window, 1, "Forge", "Field camp", ForgeStationId);
            NameWorldLabel(station, "Forge");
            InventoryWorldInteractable interactable = station.GetComponent<InventoryWorldInteractable>();
            if (interactable != null)
            {
                interactable.EditorConfigure(InventoryInteractionKind.Station, "Forge", "Craft weapons, arrows, and armour.", station);
                EditorUtility.SetDirty(interactable);
            }

            EditorUtility.SetDirty(station);
            return "world Forge ready.";
        }

        /// <summary>Creates or updates the Forge station type, its recipes, and the workbench recipe catalog.</summary>
        public static void EnsureDemoContent(out InventoryStationType forge, out InventoryRecipeCatalog catalog)
        {
            if (!AssetDatabase.IsValidFolder(StationFolder)) AssetDatabase.CreateFolder(Root + "/Data", "Stations");
            forge = LoadOrCreate<InventoryStationType>(ForgePath);
            forge.EditorSetData("malbers.v3.demo.station.forge", "Forge",
                InventoryStationTabs.Craft | InventoryStationTabs.Enhance | InventoryStationTabs.Socket | InventoryStationTabs.Salvage |
                InventoryStationTabs.Repair,
                queue: true, slots: 3);
            EditorUtility.SetDirty(forge);

            InventoryItemDefinition ore = Item("malbers.v3.demo.iron-ore");
            InventoryItemDefinition wood = Item("malbers.v3.demo.wood-log");
            InventoryItemDefinition meat = Item("malbers.v3.demo.raw-meat");
            InventoryCurrencyDefinition gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(Root + "/Data/Currencies/Gold.asset");

            var forgeRecipes = new List<InventoryRecipeDefinition>
            {
                Recipe("ForgeIronSwordRecipe", "malbers.v3.demo.recipe.forge-iron-sword", "Iron Sword",
                    "Fold four ore into a dependable blade. Hold to hammer it into shape.",
                    Item("malbers.v3.demo.iron-sword"), 1, InventoryItemRarity.Rare, true,
                    new[] { new InventoryRecipeIngredient(ore, 4), new InventoryRecipeIngredient(wood, 1) },
                    forge, 1, InventoryCraftPresentation.Hold, gold != null ? new[] { new InventoryCurrencyPrice(gold, 20) } : null, null),
                Recipe("ForgeHuntingArrowsRecipe", "malbers.v3.demo.recipe.forge-hunting-arrows", "Hunting Arrows",
                    "Iron tips on straight shafts. Makes a bundle of ten.",
                    Item("malbers.v3.demo.hunting-arrows"), 10, InventoryItemRarity.Common, true,
                    new[] { new InventoryRecipeIngredient(wood, 1), new InventoryRecipeIngredient(ore, 1) },
                    forge, 1, InventoryCraftPresentation.Instant, null, null),
                Recipe("ForgeWoodcutterAxeRecipe", "malbers.v3.demo.recipe.forge-woodcutter-axe", "Woodcutter Axe",
                    "Time the quench: stop the marker in the gold zone for a perfect edge. Learned the first time you pick up iron ore.",
                    Item("malbers.v3.demo.woodcutter-axe"), 1, InventoryItemRarity.Uncommon, false,
                    new[] { new InventoryRecipeIngredient(ore, 2), new InventoryRecipeIngredient(wood, 2) },
                    forge, 1, InventoryCraftPresentation.Minigame, null, ore),
                Recipe("ForgeHunterArmourRecipe", "malbers.v3.demo.recipe.forge-hunter-armour", "Hunter Armour",
                    "Riveted plates over cured hide. A tier II forge is needed to work plate this thick.",
                    Item("malbers.v3.demo.hunter-armour"), 1, InventoryItemRarity.Rare, true,
                    new[] { new InventoryRecipeIngredient(ore, 6), new InventoryRecipeIngredient(meat, 3) },
                    forge, 2, InventoryCraftPresentation.Hold, null, null),
                Recipe("ForgeScoutPauldronRecipe", "malbers.v3.demo.recipe.forge-scout-pauldron", "Scout Pauldron",
                    "A shoulder guard left to cool on the anvil. Queue it and keep exploring; it takes eight seconds each.",
                    Item("malbers.v3.demo.scout-pauldron"), 1, InventoryItemRarity.Uncommon, true,
                    new[] { new InventoryRecipeIngredient(ore, 2), new InventoryRecipeIngredient(wood, 1) },
                    forge, 1, InventoryCraftPresentation.Timed, gold != null ? new[] { new InventoryCurrencyPrice(gold, 5) } : null, null, 8f)
            };

            EnsureItemProfiles(ore, wood, gold);
            forgeRecipes.AddRange(EnsureModificationContent(ore, gold, forge));
            forgeRecipes.Add(EnsureSmelterContent(ore, gold));

            var legacy = AssetDatabase.LoadAssetAtPath<InventoryRecipeCatalog>(LegacyCatalogPath);
            // Cooking recipes belong to the campfire so they do not appear at the Forge. The legacy cooking screen
            // lists its own catalog without station filtering, so it is unaffected.
            InventoryStationType campfire = LoadOrCreate<InventoryStationType>(CampfirePath);
            campfire.EditorSetData("malbers.v3.demo.station.campfire", "Campfire", InventoryStationTabs.Craft);
            EditorUtility.SetDirty(campfire);
            if (legacy != null)
                foreach (InventoryRecipeDefinition cooking in legacy.Recipes.Where(recipe => recipe != null && recipe.StationTypes.Count == 0))
                {
                    cooking.EditorSetWorkbench(new[] { campfire });
                    EditorUtility.SetDirty(cooking);
                }
            catalog = LoadOrCreate<InventoryRecipeCatalog>(WorkbenchCatalogPath);
            var all = new List<InventoryRecipeDefinition>();
            if (legacy != null) all.AddRange(legacy.Recipes.Where(recipe => recipe != null));
            all.AddRange(forgeRecipes.Where(recipe => recipe != null && !all.Contains(recipe)));
            catalog.EditorSetRecipes(all);
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>
        /// The Warding Charm, the default enhancement profile, the modification catalog, and workbench rules on the demo
        /// gear (sockets, rune slots, enhancement, enchanting).
        /// </summary>
        private static List<InventoryRecipeDefinition> EnsureModificationContent(InventoryItemDefinition ore, InventoryCurrencyDefinition gold,
            InventoryStationType forge)
        {
            var items = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(DemoItemCatalogPath);
            Sprite Shape(InventoryThemeShape shape) => AssetDatabase.LoadAssetAtPath<Sprite>(InventoryV3QuestForgeThemeAssets.SpritePath(shape));
            InventoryItemDefinition charm = DemoItem(items, "WardingCharm", "malbers.v3.demo.warding-charm", "Warding Charm",
                "Keeps an enhancement from dropping a level when a roll fails. It is used only when it saves the item.",
                Shape(InventoryThemeShape.DiamondCheck), InventoryItemRarity.Rare, 60);

            var enhancement = LoadOrCreate<InventoryEnhancementProfile>(EnhancementProfilePath);
            enhancement.EditorSetData(gold, InventoryEnhancementProfile.DefaultSteps(ore), charm, 0.1f, new[] { 3, 6, 9 }, 0.05f,
                new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, 0.02f) }));
            EditorUtility.SetDirty(enhancement);
            var catalog = LoadOrCreate<InventoryModificationCatalog>(ModificationCatalogPath);
            catalog.EditorSetEnhancement(enhancement);
            EditorUtility.SetDirty(catalog);

            SetRules("malbers.v3.demo.iron-sword", sockets: 2, runes: 3, maxLevel: 10, enchant: true);
            SetRules("malbers.v3.demo.hunter-bow", sockets: 1, runes: 2, maxLevel: 10, enchant: true);
            SetRules("malbers.v3.demo.hunter-armour", sockets: 1, runes: 2, maxLevel: 10, enchant: true);
            SetRules("malbers.v3.demo.woodcutter-axe", sockets: 0, runes: 0, maxLevel: 5, enchant: false);
            SetRules("malbers.v3.demo.scout-pauldron", sockets: 0, runes: 1, maxLevel: 5, enchant: true);

            // Gems (a ruby chain and a sapphire) and runes, with two rune words.
            Sprite gemIcon = Shape(InventoryThemeShape.DiamondFilled), runeIcon = Shape(InventoryThemeShape.DiamondDashed);
            InventorySocketableDefinition Socket(string key, string title, InventorySocketableKind kind, InventoryItemRarity rarity,
                InventoryStatBlock stats, InventoryGemTier tier, InventorySocketableDefinition upgrade, string glyph, Color tint, string description)
            {
                string asset = new string(title.Where(char.IsLetterOrDigit).ToArray());
                InventoryItemDefinition item = DemoItem(items, asset, "malbers.v3.demo." + key, title, description,
                    kind == InventorySocketableKind.Gem ? gemIcon : runeIcon, rarity, kind == InventorySocketableKind.Gem ? 20 + 30 * (int)tier : 40);
                if (!AssetDatabase.IsValidFolder(SocketableFolder)) AssetDatabase.CreateFolder(Root + "/Data", "Socketables");
                var socketable = LoadOrCreate<InventorySocketableDefinition>($"{SocketableFolder}/{asset}Socketable.asset");
                socketable.EditorSetData("malbers.v3.demo.socketable." + key, kind, item, stats, glyph, tier, upgrade, tint);
                EditorUtility.SetDirty(socketable);
                return socketable;
            }

            InventoryStatBlock Damage(float value) => new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.Damage, value) });
            InventoryStatBlock Critical(float value) => new InventoryStatBlock(null, new[] { new InventoryCombatBonus(InventoryCombatModifier.CriticalChance, value) });
            Color red = new Color(0.86f, 0.3f, 0.3f), blue = new Color(0.35f, 0.55f, 0.95f), stone = new Color(0.8f, 0.78f, 0.7f);
            InventorySocketableDefinition perfectRuby = Socket("perfect-ruby", "Perfect Ruby", InventorySocketableKind.Gem, InventoryItemRarity.Epic,
                Damage(0.12f), InventoryGemTier.Perfect, null, "R", red, "A flawless ruby. Socket it for more damage.");
            InventorySocketableDefinition ruby = Socket("ruby", "Ruby", InventorySocketableKind.Gem, InventoryItemRarity.Rare,
                Damage(0.06f), InventoryGemTier.Normal, perfectRuby, "R", red, "Socket it for more damage. Three combine into a Perfect Ruby.");
            InventorySocketableDefinition chippedRuby = Socket("chipped-ruby", "Chipped Ruby", InventorySocketableKind.Gem, InventoryItemRarity.Uncommon,
                Damage(0.03f), InventoryGemTier.Chipped, ruby, "r", red, "Socket it for a little more damage. Three combine into a Ruby.");
            InventorySocketableDefinition sapphire = Socket("sapphire", "Sapphire", InventorySocketableKind.Gem, InventoryItemRarity.Rare,
                Critical(0.04f), InventoryGemTier.Normal, null, "S", blue, "Socket it for a better chance of critical hits.");
            InventorySocketableDefinition el = Socket("rune-el", "El Rune", InventorySocketableKind.Rune, InventoryItemRarity.Uncommon,
                Damage(0.02f), InventoryGemTier.Normal, null, "El", stone, "A permanent rune. El then Ith spells Steel on a weapon.");
            InventorySocketableDefinition ith = Socket("rune-ith", "Ith Rune", InventorySocketableKind.Rune, InventoryItemRarity.Uncommon,
                Critical(0.02f), InventoryGemTier.Normal, null, "Ith", stone, "A permanent rune. El then Ith spells Steel on a weapon.");
            InventorySocketableDefinition tir = Socket("rune-tir", "Tir Rune", InventorySocketableKind.Rune, InventoryItemRarity.Uncommon,
                Damage(0.02f), InventoryGemTier.Normal, null, "Tir", stone, "A permanent rune. Tir then El spells Warden on chest armour.");

            if (!AssetDatabase.IsValidFolder(RuneWordFolder)) AssetDatabase.CreateFolder(Root + "/Data", "RuneWords");
            var steel = LoadOrCreate<InventoryRuneWordDefinition>(RuneWordFolder + "/SteelRuneWord.asset");
            steel.EditorSetData("malbers.v3.demo.runeword.steel", "Steel", new[] { el, ith }, Damage(0.1f), new[] { "main-hand" });
            EditorUtility.SetDirty(steel);
            var warden = LoadOrCreate<InventoryRuneWordDefinition>(RuneWordFolder + "/WardenRuneWord.asset");
            warden.EditorSetData("malbers.v3.demo.runeword.warden", "Warden", new[] { tir, el }, Critical(0.05f), new[] { "chest" });
            EditorUtility.SetDirty(warden);
            catalog.EditorSetSockets(new[] { chippedRuby, ruby, perfectRuby, sapphire, el, ith, tir }, new[] { steel, warden }, gold, 25);
            EnsureEnchantingContent(catalog, gold, Item("malbers.v3.demo.wood-log"));
            EditorUtility.SetDirty(catalog);
            return InventoryV3GemRecipes.GenerateAssets(catalog, forge, RecipeFolder);
        }

        private static void SetRules(string itemId, int sockets, int runes, int maxLevel, bool enchant)
        {
            InventoryItemDefinition item = Item(itemId);
            if (item == null) return;
            item.EditorSetWorkbenchRules(sockets, runes, true, maxLevel, enchant, item.Salvageable, item.BaseStats);
            EditorUtility.SetDirty(item);
        }

        /// <summary>Creates or updates a stackable demo resource and adds it to the demo item catalog.</summary>
        public static InventoryItemDefinition DemoItem(InventoryItemCatalog catalog, string assetName, string id, string title,
            string description, Sprite icon, InventoryItemRarity rarity, int sellPrice)
        {
            InventoryItemDefinition item = LoadOrCreate<InventoryItemDefinition>($"{ItemFolder}/{assetName}.asset");
            item.EditorSetData(id, title, description, icon, InventoryItemCategory.Resource, rarity, true, 20, 0.1f, false, true,
                string.Empty, InventoryEquipmentSlot.None, true, true, sellPrice * 2, sellPrice);
            EditorUtility.SetDirty(item);
            if (catalog != null && !catalog.Items.Contains(item))
            {
                catalog.EditorSetItems(catalog.Items.Concat(new[] { item }).ToList());
                EditorUtility.SetDirty(catalog);
            }

            return item;
        }

        /// <summary>Adds (once) and configures a world station copied from the demo campfire.</summary>
        private static string EnsureWorldStation(InventoryStationWindowController window, InventoryStationType type, string objectName,
            Vector3 offsetFromCampfire, string title, string subtitle, string stationId, string interactText)
        {
            if (type == null) return $"no station type for {title}.";
            InventoryCraftingStation station = Object.FindObjectsByType<InventoryCraftingStation>(FindObjectsInactive.Include)
                .FirstOrDefault(value => value.name == objectName);
            if (station == null)
            {
                InventoryCookingStation campfire = Object.FindAnyObjectByType<InventoryCookingStation>(FindObjectsInactive.Include);
                if (campfire == null) return $"no campfire to copy for {title}.";
                GameObject copy = Object.Instantiate(campfire.gameObject, campfire.transform.parent);
                copy.name = objectName;
                copy.transform.position = campfire.transform.position + offsetFromCampfire;
                Object.DestroyImmediate(copy.GetComponent<InventoryCookingStation>());
                station = copy.GetComponent<InventoryCraftingStation>();
                if (station == null) station = copy.AddComponent<InventoryCraftingStation>();
            }

            station.Configure(type, window, 1, title, subtitle, stationId);
            NameWorldLabel(station, title);
            InventoryWorldInteractable interactable = station.GetComponent<InventoryWorldInteractable>();
            if (interactable != null)
            {
                interactable.EditorConfigure(InventoryInteractionKind.Station, title, interactText, station);
                EditorUtility.SetDirty(interactable);
            }

            EditorUtility.SetDirty(station);
            return $"world {title} ready.";
        }

        /// <summary>Stations are copied from the campfire, so their floating label would still read "CAMPFIRE".</summary>
        private static void NameWorldLabel(Component station, string title)
        {
            TextMesh label = station.transform.Find("World Label")?.GetComponent<TextMesh>();
            if (label == null || label.text == title.ToUpperInvariant()) return;
            Undo.RecordObject(label, "Name " + title + " label");
            label.text = title.ToUpperInvariant();
            EditorUtility.SetDirty(label);
        }

        /// <summary>
        /// Moves the demo campfire onto a Campfire crafting station: its interaction opens the station window, the legacy
        /// cooking component becomes a wrapper around the station, and the showcase's cooking feature opens it too.
        /// </summary>
        private static string MigrateCampfire(InventoryStationWindowController window, InventoryFeatureShowcaseController showcase)
        {
            InventoryCookingStation cooking = Object.FindAnyObjectByType<InventoryCookingStation>(FindObjectsInactive.Include);
            var campfireType = AssetDatabase.LoadAssetAtPath<InventoryStationType>(CampfirePath);
            if (cooking == null || campfireType == null) return "no campfire to migrate.";
            InventoryCraftingStation station = cooking.GetComponent<InventoryCraftingStation>();
            if (station == null) station = cooking.gameObject.AddComponent<InventoryCraftingStation>();
            station.Configure(campfireType, window, 1, "Campfire", "Field camp", CampfireStationId);
            EditorUtility.SetDirty(station);
            cooking.EditorConfigureStation(station);
            EditorUtility.SetDirty(cooking);
            InventoryWorldInteractable interactable = cooking.GetComponent<InventoryWorldInteractable>();
            if (interactable != null)
            {
                interactable.EditorConfigure(InventoryInteractionKind.Station, "Campfire", "Cook meals and remedies.", station);
                EditorUtility.SetDirty(interactable);
            }

            SetReference(showcase, "cookingStation", station);
            return "campfire migrated to a station.";
        }

        /// <summary>An add-on beside the Forge, switched off: enabling it raises the Forge to tier II.</summary>
        private static string EnsureForgeBellows(InventoryStationType forge)
        {
            InventoryCraftingStation forgeStation = Object.FindObjectsByType<InventoryCraftingStation>(FindObjectsInactive.Include)
                .FirstOrDefault(value => value.name == ForgeObjectName);
            if (forgeStation == null) return "no Forge for the bellows.";
            InventoryStationAddon addon = Object.FindObjectsByType<InventoryStationAddon>(FindObjectsInactive.Include)
                .FirstOrDefault(value => value.name == BellowsObjectName);
            if (addon == null)
            {
                var bellows = new GameObject(BellowsObjectName);
                bellows.transform.SetParent(forgeStation.transform.parent, false);
                addon = bellows.AddComponent<InventoryStationAddon>();
            }

            addon.transform.position = forgeStation.transform.position + new Vector3(0f, 0f, 1.5f);
            addon.Configure(forge);
            addon.gameObject.SetActive(false);
            EditorUtility.SetDirty(addon);
            return "Forge bellows add-on placed (off).";
        }

        /// <summary>The Smelter station type (queued), an Iron Ingot item, and its timed recipe.</summary>
        private static InventoryRecipeDefinition EnsureSmelterContent(InventoryItemDefinition ore, InventoryCurrencyDefinition gold)
        {
            var smelter = LoadOrCreate<InventoryStationType>(SmelterPath);
            smelter.EditorSetData("malbers.v3.demo.station.smelter", "Smelter", InventoryStationTabs.Craft, queue: true, slots: 4);
            EditorUtility.SetDirty(smelter);
            var items = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(DemoItemCatalogPath);
            InventoryItemDefinition ingot = DemoItem(items, "IronIngot", "malbers.v3.demo.iron-ingot", "Iron Ingot",
                "Smelted from iron ore. A cleaner metal for smithing.", ore != null ? ore.Icon : null, InventoryItemRarity.Uncommon, 8);
            return Recipe("SmeltIronIngotRecipe", "malbers.v3.demo.recipe.smelt-iron-ingot", "Iron Ingot",
                "Two ore become one ingot. Queue a batch and come back; each takes five seconds.", ingot, 1, InventoryItemRarity.Uncommon, true,
                new[] { new InventoryRecipeIngredient(ore, 2) }, smelter, 1, InventoryCraftPresentation.Timed, null, null, 5f);
        }

        /// <summary>The Enchanting Table station type and three demo enchantments.</summary>
        private static void EnsureEnchantingContent(InventoryModificationCatalog catalog, InventoryCurrencyDefinition gold,
            InventoryItemDefinition wood)
        {
            var table = LoadOrCreate<InventoryStationType>(EnchantingTablePath);
            table.EditorSetData("malbers.v3.demo.station.enchanting-table", "Enchanting Table", InventoryStationTabs.Enchant);
            EditorUtility.SetDirty(table);
            if (!AssetDatabase.IsValidFolder(EnchantmentFolder)) AssetDatabase.CreateFolder(Root + "/Data", "Enchantments");
            Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(InventoryV3QuestForgeThemeAssets.SpritePath(InventoryThemeShape.Chevron));
            InventoryEnchantmentDefinition Enchant(string asset, string id, string title, string text, InventoryCombatModifier modifier, float value,
                bool permanent, int uses, InventoryItemCategory category, InventoryRecipeIngredient[] materials, long cost)
            {
                var enchantment = LoadOrCreate<InventoryEnchantmentDefinition>($"{EnchantmentFolder}/{asset}.asset");
                enchantment.EditorSetData("malbers.v3.demo.enchantment." + id, title, text,
                    new InventoryStatBlock(null, new[] { new InventoryCombatBonus(modifier, value) }), permanent, uses, new[] { category }, materials,
                    gold != null && cost > 0 ? new[] { new InventoryCurrencyPrice(gold, cost) } : null, table, icon);
                EditorUtility.SetDirty(enchantment);
                return enchantment;
            }

            catalog.EditorSetEnchantments(new[]
            {
                Enchant("FrostbiteEnchantment", "frostbite", "Frostbite", "A permanent chill along the blade: more damage.",
                    InventoryCombatModifier.Damage, 0.08f, true, 1, InventoryItemCategory.Weapon,
                    wood != null ? new[] { new InventoryRecipeIngredient(wood, 2) } : null, 40),
                Enchant("KeenEdgeEnchantment", "keen-edge", "Keen Edge", "A razor edge for 25 hits: better critical chance.",
                    InventoryCombatModifier.CriticalChance, 0.05f, false, 25, InventoryItemCategory.Weapon, null, 15),
                Enchant("GuardianEnchantment", "guardian", "Guardian", "A permanent ward woven into armour.",
                    InventoryCombatModifier.CriticalMultiplier, 0.2f, true, 1, InventoryItemCategory.Armour, null, 50)
            });
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Demo salvage yields by rarity and repair costs in gold.</summary>
        private static void EnsureItemProfiles(InventoryItemDefinition ore, InventoryItemDefinition wood, InventoryCurrencyDefinition gold)
        {
            if (!AssetDatabase.IsValidFolder(ProfileFolder)) AssetDatabase.CreateFolder(Root + "/Data", "Profiles");
            var salvage = LoadOrCreate<InventorySalvageProfile>(SalvageProfilePath);
            InventorySalvageProfile.RarityYields Row(InventoryItemRarity rarity, params InventorySalvageYield[] yields) =>
                new InventorySalvageProfile.RarityYields { rarity = rarity, yields = yields.ToList() };
            salvage.EditorSetData(new[]
            {
                Row(InventoryItemRarity.Common, new InventorySalvageYield(ore, 1, 2), new InventorySalvageYield(wood, 1, 1, 0.5f)),
                Row(InventoryItemRarity.Uncommon, new InventorySalvageYield(ore, 2, 3), new InventorySalvageYield(wood, 1, 2, 0.5f)),
                Row(InventoryItemRarity.Rare, new InventorySalvageYield(ore, 3, 5), new InventorySalvageYield(wood, 1, 2)),
                Row(InventoryItemRarity.Epic, new InventorySalvageYield(ore, 5, 8), new InventorySalvageYield(wood, 2, 3)),
                Row(InventoryItemRarity.Legendary, new InventorySalvageYield(ore, 8, 12), new InventorySalvageYield(wood, 3, 4))
            }, 0.1f, true, InventoryItemRarity.Uncommon);
            EditorUtility.SetDirty(salvage);

            var repair = LoadOrCreate<InventoryRepairProfile>(RepairProfilePath);
            InventoryRepairProfile.RarityRate Rate(InventoryItemRarity rarity, float cost) =>
                new InventoryRepairProfile.RarityRate { rarity = rarity, costPerPoint = cost };
            repair.EditorSetData(gold, new[]
            {
                Rate(InventoryItemRarity.Common, 0.2f), Rate(InventoryItemRarity.Uncommon, 0.3f), Rate(InventoryItemRarity.Rare, 0.5f),
                Rate(InventoryItemRarity.Epic, 1f), Rate(InventoryItemRarity.Legendary, 2f)
            }, 0.5f);
            EditorUtility.SetDirty(repair);
        }

        private static InventoryRecipeDefinition Recipe(string assetName, string id, string title, string description,
            InventoryItemDefinition output, int quantity, InventoryItemRarity rarity, bool learned,
            InventoryRecipeIngredient[] ingredients, InventoryStationType station, int tier, InventoryCraftPresentation presentation,
            InventoryCurrencyPrice[] costs, InventoryItemDefinition learnOnPickup, float secondsPerUnit = 0f)
        {
            if (output == null || ingredients.Any(value => value.Item == null)) return null;
            InventoryRecipeDefinition recipe = LoadOrCreate<InventoryRecipeDefinition>($"{RecipeFolder}/{assetName}.asset");
            recipe.EditorSetData(id, title, description, output.Icon, output, output, quantity, ingredients, 3f, learned);
            recipe.EditorSetPresentation(rarity, InventoryRecipeDifficulty.Normal, InventoryCookingPolicy.OneWayTiming);
            recipe.EditorSetWorkbench(new[] { station }, tier, presentation, costs, null, false, learnOnPickup, secondsPerUnit: secondsPerUnit);
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        private static InventoryItemDefinition Item(string id)
        {
            var items = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(Root + "/Data/InventoryV3DemoCatalog.asset");
            return items != null && items.TryGet(id, out InventoryItemDefinition item) ? item : null;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetReference(Object target, string property, Object value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            SerializedProperty field = so.FindProperty(property);
            if (field == null) return;
            field.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
