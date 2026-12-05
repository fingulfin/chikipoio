using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Generates the QuestForge-style production UI prefab (v2) beside the frozen v1 prefab. The v2 prefab starts from a
    /// copy of v1 so every service keeps its catalogues, profiles, currencies, and vendors; the v1 presentation is removed
    /// and replaced by layered sub-canvases and kit-built screens. Running it again regenerates v2 from v1.
    /// </summary>
    public static class InventoryV3ProductionUIv2Setup
    {
        public static readonly string V2Path = InventoryV3PackagePaths.Combine("Prefabs/InventoryV3ProductionUI_v2.prefab");
        public const string SafeAreaName = "Safe Area";
        public const string HudLayerName = "HUD Layer";
        public const string ScreenLayerName = "Screen Layer";
        public const string ModalLayerName = "Modal Layer";
        public const string ToastLayerName = "Toast Layer";

        public const string SafeAreaId = "v2.safe-area";
        public const string HudLayerId = "v2.layer.hud";
        public const string ScreenLayerId = "v2.layer.screen";
        public const string ModalLayerId = "v2.layer.modal";
        public const string ToastLayerId = "v2.layer.toast";

        /// <summary>Sorting order of each layer within the canvas: HUD, screens, modals, then toasts on top.</summary>
        public static readonly int[] LayerOrder = { 10, 20, 30, 40 };

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Build Production UI v2")]
        private static void RunFromMenu() => Debug.Log("[Inventory V3] " + Build());

        /// <summary>Regenerates the v2 prefab. Returns a one-line summary.</summary>
        public static string Build()
        {
            InventoryV3QuestForgeThemeAssets.EnsureAll();
            InventoryV3SampleThemes.EnsureAll();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(InventoryV3StationWindowSetup.PrefabPath) == null) return "the v1 prefab is missing.";

            // Start from the original prefab's contents and save over the v2 asset, so the v2 prefab keeps its GUID and
            // scene instances stay linked. (Deleting and copying would give it a new GUID each time.)
            // The chosen theme survives the rebuild: read it from the current v2 prefab before it is replaced.
            InventoryUITheme theme = InventoryV3ThemeAssets.PrefabTheme(V2Path);
            GameObject root = PrefabUtility.LoadPrefabContents(InventoryV3StationWindowSetup.PrefabPath);
            try
            {
                root.name = "InventoryV3ProductionUI_v2";
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "the v1 prefab has no canvas.";
                string result = BuildInto(canvas.gameObject, theme);
                // The original presentation's window scaler has nothing to scale in the production UI.
                var responsive = canvas.GetComponent<InventoryResponsiveLayout>();
                if (responsive != null) Object.DestroyImmediate(responsive, true);
                ConfigureUiModule(root);
                PrefabUtility.SaveAsPrefabAsset(root, V2Path);
                return result;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// Points the EventSystem's UI input module at the UI map of its actions asset (point, click, navigate, submit,
        /// cancel, scroll), so controller and keyboard navigation work in any scene the prefab is dropped into.
        /// </summary>
        private static void ConfigureUiModule(GameObject root)
        {
            var module = root.GetComponentInChildren<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(true);
            if (module == null || module.actionsAsset == null) return;
            string path = AssetDatabase.GetAssetPath(module.actionsAsset);
            var references = AssetDatabase.LoadAllAssetsAtPath(path).OfType<UnityEngine.InputSystem.InputActionReference>()
                .Where(value => value.action != null && value.action.actionMap != null && value.action.actionMap.name == "UI")
                .GroupBy(value => value.action.name).ToDictionary(group => group.Key, group => group.First());
            UnityEngine.InputSystem.InputActionReference Find(string name) => references.TryGetValue(name, out var value) ? value : null;
            module.point = Find("Point");
            module.leftClick = Find("Click");
            module.middleClick = Find("MiddleClick");
            module.rightClick = Find("RightClick");
            module.scrollWheel = Find("ScrollWheel");
            module.move = Find("Navigate");
            module.submit = Find("Submit");
            module.cancel = Find("Cancel");
            EditorUtility.SetDirty(module);
        }

        /// <summary>Replaces a v1 canvas's presentation with the v2 layers and screens. Services on the canvas are kept.</summary>
        public static string BuildInto(GameObject canvas, InventoryUITheme theme = null)
        {
            if (theme == null) theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            // The scope goes on first so every tool that runs on this canvas (the station window setup too) builds with its theme.
            var scope = canvas.GetComponent<InventoryThemeScope>();
            if (scope == null) scope = canvas.AddComponent<InventoryThemeScope>();
            scope.MarkApplied(theme);
            for (int i = canvas.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(canvas.transform.GetChild(i).gameObject);

            RectTransform safe = InventoryUIKit.Rect(SafeAreaName, canvas.transform);
            InventoryUIKit.Stretch(safe);
            var safeArea = safe.gameObject.AddComponent<InventorySafeArea>();
            SetReference(safeArea, "target", safe);
            InventoryUIKit.Id(safe, SafeAreaId);

            RectTransform hud = Layer(safe, HudLayerName, HudLayerId, LayerOrder[0], false);
            RectTransform screens = Layer(safe, ScreenLayerName, ScreenLayerId, LayerOrder[1], true);
            RectTransform modals = Layer(safe, ModalLayerName, ModalLayerId, LayerOrder[2], true);
            RectTransform toasts = Layer(safe, ToastLayerName, ToastLayerId, LayerOrder[3], false);

            var showcase = canvas.GetComponent<InventoryFeatureShowcaseController>();
            if (showcase != null)
            {
                showcase.EditorConfigurePresentation(false, Enumerable.Empty<InventoryFeatureScreen>());
                EditorUtility.SetDirty(showcase);
            }

            InventoryMainWindowScreen main = BuildMainWindow(canvas, screens, theme, showcase);
            BuildLoadout(canvas, screens, theme, main);
            RectTransform world = BuildHud(canvas, hud, theme);
            BuildHotbar(canvas, hud, theme);
            LinkGridNavigation(main, hud);
            BuildNotifications(canvas, toasts, modals, theme);
            AddTooltips(canvas, theme);
            AddUpgradePopups(canvas, theme);

            // Feature screens, registered with the showcase that owns their state.
            var input = canvas.GetComponent<InventoryInputRouter>();
            var featureScreens = new List<InventoryFeatureScreen>();
            InventorySplitScreen split = InventorySplitScreen.Build(modals, theme);
            split.Configure(showcase, theme, input, null);
            featureScreens.Add(split);
            InventoryChestScreen chestScreen = InventoryChestScreen.Build(screens, theme);
            chestScreen.Configure(showcase, theme, input, chestScreen.Window);
            featureScreens.Add(chestScreen);
            InventoryVendorDialogueScreen dialogueScreen = InventoryVendorDialogueScreen.Build(screens, theme);
            dialogueScreen.Configure(showcase, theme, input, null);
            featureScreens.Add(dialogueScreen);
            var dialogue = canvas.GetComponent<InventoryDialogueController>();
            if (dialogue != null)
            {
                // The v1 dialogue box is gone; the controller now types into the production panel.
                var dialogueSerialized = new SerializedObject(dialogue);
                dialogueSerialized.FindProperty("speakerText").objectReferenceValue = dialogueScreen.Speaker;
                dialogueSerialized.FindProperty("dialogueText").objectReferenceValue = dialogueScreen.Body;
                dialogueSerialized.FindProperty("advanceButton").objectReferenceValue = dialogueScreen.AdvanceButton;
                dialogueSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dialogue);
            }
            InventoryShopScreen shopScreen = InventoryShopScreen.Build(screens, theme);
            shopScreen.Configure(showcase, theme, input, shopScreen.Window);
            shopScreen.EditorSetModificationCatalog(
                AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath));
            featureScreens.Add(shopScreen);
            InventorySellScreen sellScreen = InventorySellScreen.Build(screens, theme);
            sellScreen.Configure(showcase, theme, input, sellScreen.Window);
            featureScreens.Add(sellScreen);
            InventoryBuybackScreen buybackScreen = InventoryBuybackScreen.Build(screens, theme);
            buybackScreen.Configure(showcase, theme, input, buybackScreen.Window);
            buybackScreen.EditorSetModificationCatalog(
                AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath));
            featureScreens.Add(buybackScreen);
            InventoryLootScreen lootScreen = InventoryLootScreen.Build(screens, theme);
            lootScreen.Configure(showcase, theme, input, null);
            featureScreens.Add(lootScreen);
            InventoryWalletScreen walletScreen = InventoryWalletScreen.Build(screens, theme);
            walletScreen.Configure(showcase, theme, input, walletScreen.Window);
            featureScreens.Add(walletScreen);
            InventoryFeatureIndexScreen indexScreen = InventoryFeatureIndexScreen.Build(screens, theme);
            indexScreen.Configure(showcase, theme, input, indexScreen.Window);
            featureScreens.Add(indexScreen);
            InventoryNotificationsScreen notificationsScreen = InventoryNotificationsScreen.Build(screens, theme);
            notificationsScreen.Configure(showcase, theme, input, notificationsScreen.Window);
            featureScreens.Add(notificationsScreen);
            InventoryHotbarScreen hotbarScreen = InventoryHotbarScreen.Build(screens, theme);
            hotbarScreen.Configure(showcase, theme, input, hotbarScreen.Window);
            featureScreens.Add(hotbarScreen);
            InventoryDeveloperScreen developerScreen = InventoryDeveloperScreen.Build(screens, theme);
            developerScreen.Configure(showcase, theme, input, null);
            // The demo's Theme button cycles the shipped themes, starting with the one the UI is built with.
            var demoThemes = new List<InventoryUITheme> { theme, InventoryV3ThemeAssets.QuestForgeTheme };
            demoThemes.AddRange(InventoryV3SampleThemes.Names.Select(InventoryV3SampleThemes.Load));
            developerScreen.EditorSetDemoThemes(demoThemes);
            featureScreens.Add(developerScreen);
            InventoryEffectsCodexScreen codexScreen = InventoryEffectsCodexScreen.Build(screens, theme);
            codexScreen.Configure(showcase, theme, input, codexScreen.Window);
            codexScreen.DeveloperTools = false;
            featureScreens.Add(codexScreen);
            InventoryLockScreen lockScreen = InventoryLockScreen.Build(modals, theme);
            lockScreen.Configure(showcase, theme, input, null);
            featureScreens.Add(lockScreen);
            if (showcase != null)
            {
                showcase.EditorConfigurePresentation(false, featureScreens);
                EditorUtility.SetDirty(showcase);
            }

            // Focus contexts: the original ones pointed at original windows. The inventory state restores to bag slot 1
            // (never the HUD hotbar, which comes first in the hierarchy); feature screens push their own contexts.
            var focus = canvas.GetComponent<InventoryUIFocusController>();
            if (focus != null && main != null)
            {
                InventoryUIAnchor firstSlot = InventoryUIAnchor.Find(main.transform, InventoryUIIds.InventorySlot(1));
                focus.EditorConfigure(canvas.GetComponent<InventoryUIStateCoordinator>(), input,
                    new InventoryUIFocusContext(InventoryUIScreenState.Inventory, main.gameObject,
                        firstSlot != null ? firstSlot.GetComponent<UnityEngine.UI.Selectable>() : null),
                    new InventoryUIFocusContext(InventoryUIScreenState.Chest, screens.gameObject),
                    new InventoryUIFocusContext(InventoryUIScreenState.Shop, screens.gameObject),
                    new InventoryUIFocusContext(InventoryUIScreenState.Loot, screens.gameObject),
                    new InventoryUIFocusContext(InventoryUIScreenState.Dialogue, screens.gameObject),
                    new InventoryUIFocusContext(InventoryUIScreenState.Modal, modals.gameObject),
                    new InventoryUIFocusContext(InventoryUIScreenState.Locked, modals.gameObject));
                EditorUtility.SetDirty(focus);
            }

            // The crafting station window, tracker, and queue widget are built by their own tool; move them onto their layers.
            var catalog = AssetDatabase.LoadAssetAtPath<InventoryRecipeCatalog>(InventoryV3StationWindowSetup.WorkbenchCatalogPath);
            InventoryV3StationWindowSetup.ConfigureCanvas(canvas, catalog, null);
            Move(canvas.transform, InventoryV3StationWindowSetup.WindowName, screens);
            Move(canvas.transform, InventoryV3StationWindowSetup.TrackerName, world);
            Move(canvas.transform, InventoryV3StationWindowSetup.QueueWidgetName, world);
            var hudLayout = hud.GetComponent<InventoryHudLayout>();
            Transform hotbarRoot = hud.Find("Hotbar");
            CanvasGroup hotbarGroup = null;
            if (hotbarRoot != null)
            {
                hotbarGroup = hotbarRoot.GetComponent<CanvasGroup>();
                if (hotbarGroup == null) hotbarGroup = hotbarRoot.gameObject.AddComponent<CanvasGroup>();
            }
            if (hudLayout != null)
                hudLayout.Configure(canvas.GetComponent<InventoryUIStateCoordinator>(), world.GetComponent<CanvasGroup>(), hotbarGroup, theme);
            scope.MarkApplied(theme);
            EditorUtility.SetDirty(scope);
            return $"production UI v2 built with the {(theme != null ? theme.name : "default")} theme: safe area, four layers, station window.";
        }

        public const string MainWindowName = "Inventory Window";
        public const float DemoCarryLimit = 75f;

        /// <summary>Builds the main inventory window and hands its grid, tabs, sort menu, and actions to the existing controllers.</summary>
        private static InventoryMainWindowScreen BuildMainWindow(GameObject canvas, Transform screens, InventoryUITheme theme,
            InventoryFeatureShowcaseController showcase)
        {
            var inventory = canvas.GetComponent<InventoryV3Controller>();
            var loadout = canvas.GetComponent<InventoryLoadoutController>();
            var window = canvas.GetComponent<InventoryWindowController>();
            var tabs = canvas.GetComponent<InventoryTabController>();
            var account = canvas.GetComponent<InventoryCurrencyAccount>();
            var input = canvas.GetComponent<InventoryInputRouter>();
            var focus = canvas.GetComponent<InventoryUIFocusController>();
            var modifications = AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath);

            // v1's sort menu component lives on the canvas; the window controller must find the v2 one.
            foreach (InventorySortDropdownController legacySort in canvas.GetComponents<InventorySortDropdownController>())
                Object.DestroyImmediate(legacySort);

            RectTransform root = InventoryUIKit.Rect(MainWindowName, screens);
            InventoryMainWindowScreen screen = InventoryMainWindowBuilder.Build(root, theme, out InventorySlotView[] slots,
                out InventorySortDropdownController sort, out InventoryUINavigationGroup actions);
            foreach (InventorySlotView slot in slots)
                if (slot.KitVisual != null) slot.KitVisual.modifications = modifications;

            // The grid stays driven by the inventory controller; it no longer fills the original details panel.
            var serialized = new SerializedObject(inventory);
            SerializedProperty views = serialized.FindProperty("slotViews");
            views.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++) views.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            serialized.FindProperty("legacyDetails").boolValue = false;
            serialized.FindProperty("theme").objectReferenceValue = theme;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InventoryCapacityProfile capacity = inventory.CapacityProfile;
            if (capacity != null && capacity.MaxCarryWeight <= 0f)
            {
                capacity.EditorSetMaxCarryWeight(DemoCarryLimit);
                EditorUtility.SetDirty(capacity);
            }

            sort.SetInventory(inventory);
            Button[] tabButtons = screen.View.tabs.Select(tab => tab.button).ToArray();
            if (tabs != null) tabs.Configure(inventory, tabButtons, null, false);
            if (window != null)
            {
                window.EditorConfigure(root.gameObject, screen.View.closeButton.button, tabs, loadout, showcase);
                window.EditorConfigureActionFocus(focus, actions);
            }
            screen.ConfigureServices(inventory, loadout, showcase, window, account, modifications, input, sort,
                capacity != null ? capacity.MaxCarryWeight : 0f);
            foreach (Object changed in new Object[] { inventory, tabs, window, sort, screen })
                if (changed != null) EditorUtility.SetDirty(changed);
            root.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>Builds the loadout screen over the inventory window and registers it as a window layer.</summary>
        private static void BuildLoadout(GameObject canvas, Transform screens, InventoryUITheme theme, InventoryMainWindowScreen main)
        {
            RectTransform layerRoot = (RectTransform)screens;
            InventoryLoadoutScreen loadout = InventoryLoadoutScreen.Build(layerRoot, theme);
            loadout.ConfigureServices(canvas.GetComponent<InventoryLoadoutController>(), canvas.GetComponent<InventoryV3Controller>(),
                canvas.GetComponent<InventoryUIFocusController>(), canvas.GetComponent<InventoryInputRouter>(),
                AssetDatabase.LoadAssetAtPath<InventoryModificationCatalog>(InventoryV3StationWindowSetup.ModificationCatalogPath));
            InventoryControlsScreen controls = InventoryControlsScreen.Build(layerRoot, theme);
            controls.Configure(theme, canvas.GetComponent<InventoryInputRouter>(), canvas.GetComponent<InventoryUIFocusController>(), false);
            var serialized = new SerializedObject(main);
            serialized.FindProperty("loadoutScreen").objectReferenceValue = loadout;
            serialized.FindProperty("controlsScreen").objectReferenceValue = controls;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var window = canvas.GetComponent<InventoryWindowController>();
            if (window != null) window.EditorSetLayers(new MonoBehaviour[] { loadout, controls });
            EditorUtility.SetDirty(controls);
            EditorUtility.SetDirty(loadout);
            EditorUtility.SetDirty(main);
        }

        public const string WorldHudName = "World HUD";

        /// <summary>
        /// Builds the fading world HUD group: the interaction prompt card, pickup labels, and the optional wallet chip. The
        /// tracker and queue widget move into it once the station tool has built them.
        /// </summary>
        private static RectTransform BuildHud(GameObject canvas, RectTransform hud, InventoryUITheme theme)
        {
            RectTransform world = InventoryUIKit.Rect(WorldHudName, hud);
            InventoryUIKit.Stretch(world);
            var group = world.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            hud.gameObject.AddComponent<InventoryHudLayout>();

            // Pickup labels.
            RectTransform labels = InventoryUIKit.Rect("World Labels", world);
            InventoryUIKit.Stretch(labels);
            InventoryWorldPromptLabel template = BuildPickupLabel(labels, theme);
            var prompts = canvas.GetComponent<InventoryWorldPromptController>();
            if (prompts != null)
            {
                prompts.ConfigureLabels(labels, template, theme);
                EditorUtility.SetDirty(prompts);
            }

            // Interaction card for peripherals.
            InventoryWorldPromptCard card = InventoryWorldPromptCard.Build(world, theme);
            var cardSerialized = new SerializedObject(card);
            cardSerialized.FindProperty("input").objectReferenceValue = canvas.GetComponent<InventoryInputRouter>();
            cardSerialized.FindProperty("workbench").objectReferenceValue = canvas.GetComponent<InventoryWorkbench>();
            cardSerialized.FindProperty("inventory").objectReferenceValue = canvas.GetComponent<InventoryV3Controller>();
            cardSerialized.ApplyModifiedPropertiesWithoutUndo();
            var presenter = canvas.GetComponent<InventoryInteractionPresenter>();
            if (presenter != null)
            {
                presenter.ConfigureCard(card, canvas.GetComponent<InventoryUIStateCoordinator>());
                EditorUtility.SetDirty(presenter);
            }

            InventoryHudCapacityBanner.Build(world, theme, canvas.GetComponent<InventoryV3Controller>());

            // Optional wallet chip, bottom right.
            RectTransform chipRoot = InventoryUIKit.Rect("Wallet Chip", world);
            InventoryUIKit.Place(chipRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-44f, 56f), new Vector2(220f, 46f));
            Image chipBack = InventoryUIKit.Img(chipRoot.gameObject, InventoryUIKitPalette.WithAlpha(InventoryUIKitPalette.Ink(theme), 0.8f));
            chipBack.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.Pill);
            chipBack.type = Image.Type.Sliced;
            InventoryKitCurrencyChip chip = InventoryUIKit.CurrencyChip(chipRoot, theme, 22f);
            InventoryUIKit.Place((RectTransform)chip.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 34f));
            var chipGroup = chipRoot.gameObject.AddComponent<CanvasGroup>();
            var walletChip = chipRoot.gameObject.AddComponent<InventoryHudWalletChip>();
            walletChip.Configure(canvas.GetComponent<InventoryCurrencyAccount>(), chip, chipGroup);
            InventoryUIKit.Id(chipRoot, "hud.wallet-chip");

            // Optional floating "+25 Gold" over currency pickups.
            RectTransform gains = InventoryUIKit.Rect("Currency Gains", world);
            InventoryUIKit.Anchor(gains, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            gains.gameObject.AddComponent<InventoryFloatingCurrencyText>().Configure(theme);
            InventoryUIKit.Id(gains, "hud.currency-gains");

            AddStatusDisplays(canvas, world, theme);
            return world;
        }

        /// <summary>
        /// Status effects: icons over affected targets, and the player's own effects above the hotbar. Adds only what is
        /// missing, so it also upgrades a canvas built before status effects existed. Returns how many parts it added.
        /// </summary>
        public static int AddStatusDisplays(GameObject canvas, RectTransform world, InventoryUITheme theme)
        {
            if (canvas == null || world == null) return 0;
            int added = 0;
            if (world.GetComponentInChildren<InventoryStatusWorldDisplay>(true) == null)
            {
                RectTransform statusTargets = InventoryUIKit.Rect("Status Effects", world);
                InventoryUIKit.Stretch(statusTargets);
                statusTargets.gameObject.AddComponent<InventoryStatusWorldDisplay>().Configure(theme);
                InventoryUIKit.Id(statusTargets, "hud.status-targets");
                added++;
            }
            if (world.GetComponentInChildren<InventoryStatusHud>(true) == null)
            {
                float hotbarWidth = InventoryHotbarHudBuilder.MaxCells * InventoryHotbarHudBuilder.CellSize +
                                    (InventoryHotbarHudBuilder.MaxCells - 1) * InventoryHotbarHudBuilder.CellGap + InventoryHotbarHudBuilder.BarPadding * 2f;
                float hotbarTop = 40f + InventoryHotbarHudBuilder.CellSize + InventoryHotbarHudBuilder.BarPadding * 2f;
                InventoryStatusHud playerStatus = InventoryStatusHud.Build(world, theme, hotbarWidth, hotbarTop);
                playerStatus.Configure(theme, (RectTransform)playerStatus.transform, canvas.GetComponent<InventoryNotificationManager>());
                added++;
            }
            if (world.GetComponentInChildren<InventoryStatusScreenEffects>(true) == null)
            {
                InventoryStatusScreenEffects.Build(world, theme);
                added++;
            }
            // The ammo counter beside the hotbar, for bows and guns.
            if (world.GetComponentInChildren<InventoryAmmoCounter>(true) == null)
            {
                InventoryAmmoCounter.Build(world, theme, canvas.GetComponent<InventoryV3Controller>(), canvas.GetComponent<InventoryLoadoutController>());
                added++;
            }
            return added;
        }

        /// <summary>
        /// Tooltips: the non-interactive Tooltip Layer (sorting 50, above toasts) and the presenter on the canvas. Adds only
        /// what is missing, so it also upgrades a canvas built before tooltips existed. Returns how many parts it added.
        /// </summary>
        public static int AddTooltips(GameObject canvas, InventoryUITheme theme)
        {
            if (canvas == null) return 0;
            int added = 0;
            Transform safe = canvas.transform.Find(SafeAreaName);
            Transform parent = safe != null ? safe : canvas.transform;
            Transform layer = parent.Find(InventoryTooltipPresenter.LayerName);
            if (layer == null)
            {
                layer = InventoryTooltipPresenter.CreateLayer(parent);
                layer.SetAsLastSibling();
                added++;
            }
            var presenter = canvas.GetComponent<InventoryTooltipPresenter>();
            if (presenter == null)
            {
                presenter = canvas.AddComponent<InventoryTooltipPresenter>();
                added++;
            }
            if (theme == null) theme = canvas.GetComponent<InventoryThemeScope>()?.Theme;
            presenter.Configure((RectTransform)layer, theme, canvas.GetComponent<InventoryInputRouter>());
            EditorUtility.SetDirty(presenter);
            return added;
        }

        /// <summary>Adds the tooltip layer and presenter to the v2 prefab asset when missing, without rebuilding it.</summary>
        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Add Tooltips To Production UI v2")]
        private static void AddTooltipsToPrefabFromMenu() => Debug.Log("[Inventory V3] " + AddTooltipsToPrefab());

        public static string AddTooltipsToPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(V2Path) == null) return "the v2 prefab is missing.";
            GameObject root = PrefabUtility.LoadPrefabContents(V2Path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "the v2 prefab has no canvas.";
                int added = AddTooltips(canvas.gameObject, InventoryV3ThemeAssets.PrefabTheme(V2Path));
                if (added > 0) PrefabUtility.SaveAsPrefabAsset(root, V2Path);
                return added > 0 ? $"added {added} tooltip part(s) to the v2 prefab." : "the v2 prefab already has tooltips.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Adds tooltips to the scene's Inventory V3 canvas when they are missing. Undo-aware.</summary>
        public static int AddTooltipsToScene(out string message)
        {
            InventoryV3Controller controller = UnityEngine.Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include);
            if (controller == null || controller.GetComponent<Canvas>() == null)
            {
                message = "No Inventory V3 canvas was found. Run Project setup first.";
                return 0;
            }
            int group = Undo.GetCurrentGroup();
            Undo.RegisterFullObjectHierarchyUndo(controller.gameObject, "Add tooltips");
            int added = AddTooltips(controller.gameObject, controller.Theme);
            Undo.CollapseUndoOperations(group);
            if (added > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            message = added > 0 ? $"Added {added} tooltip part(s) to {controller.gameObject.name}." : "Tooltips are already set up.";
            return added;
        }

        /// <summary>
        /// Upgrade popups: the presenter on the canvas, drawing on the Modal Layer. Adds only what is missing, so it also
        /// upgrades a canvas built before upgrade popups existed. Returns how many parts it added.
        /// </summary>
        public static int AddUpgradePopups(GameObject canvas, InventoryUITheme theme)
        {
            if (canvas == null) return 0;
            int added = 0;
            Transform safe = canvas.transform.Find(SafeAreaName);
            Transform parent = safe != null ? safe : canvas.transform;
            Transform layer = parent.Find(ModalLayerName);
            var presenter = canvas.GetComponent<InventoryUpgradePopupPresenter>();
            if (presenter == null)
            {
                presenter = canvas.AddComponent<InventoryUpgradePopupPresenter>();
                added++;
            }
            if (theme == null) theme = canvas.GetComponent<InventoryThemeScope>()?.Theme;
            presenter.Configure(layer as RectTransform, theme, canvas.GetComponent<InventoryInputRouter>(),
                canvas.GetComponent<InventoryNotificationManager>());
            EditorUtility.SetDirty(presenter);
            return added;
        }

        /// <summary>Adds the upgrade popup presenter to the v2 prefab asset when missing, without rebuilding it.</summary>
        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Add Upgrade Popups To Production UI v2")]
        private static void AddUpgradePopupsToPrefabFromMenu() => Debug.Log("[Inventory V3] " + AddUpgradePopupsToPrefab());

        public static string AddUpgradePopupsToPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(V2Path) == null) return "the v2 prefab is missing.";
            GameObject root = PrefabUtility.LoadPrefabContents(V2Path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "the v2 prefab has no canvas.";
                int added = AddUpgradePopups(canvas.gameObject, InventoryV3ThemeAssets.PrefabTheme(V2Path));
                if (added > 0) PrefabUtility.SaveAsPrefabAsset(root, V2Path);
                return added > 0 ? $"added {added} upgrade popup part(s) to the v2 prefab." : "the v2 prefab already has upgrade popups.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Adds upgrade popups to the scene's Inventory V3 canvas when they are missing. Undo-aware.</summary>
        public static int AddUpgradePopupsToScene(out string message)
        {
            InventoryV3Controller controller = UnityEngine.Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include);
            if (controller == null || controller.GetComponent<Canvas>() == null)
            {
                message = "No Inventory V3 canvas was found. Run Project setup first.";
                return 0;
            }
            int group = Undo.GetCurrentGroup();
            Undo.RegisterFullObjectHierarchyUndo(controller.gameObject, "Add upgrade popups");
            int added = AddUpgradePopups(controller.gameObject, controller.Theme);
            Undo.CollapseUndoOperations(group);
            if (added > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            message = added > 0 ? $"Added upgrade popups to {controller.gameObject.name}." : "Upgrade popups are already set up.";
            return added;
        }

        /// <summary>Adds the status displays to the scene's Inventory V3 canvas when they are missing. Undo-aware.</summary>
        public static int AddStatusDisplaysToScene(out string message)
        {
            InventoryFloatingCurrencyText anchor = UnityEngine.Object.FindAnyObjectByType<InventoryFloatingCurrencyText>(FindObjectsInactive.Include);
            InventoryV3Controller controller = UnityEngine.Object.FindAnyObjectByType<InventoryV3Controller>(FindObjectsInactive.Include);
            if (anchor == null || anchor.transform.parent == null || controller == null)
            {
                message = "No Inventory V3 canvas with a world HUD was found. Run Project setup first.";
                return 0;
            }
            var world = (RectTransform)anchor.transform.parent;
            InventoryUITheme theme = controller.Theme != null ? controller.Theme
                : AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            int group = Undo.GetCurrentGroup();
            int added = AddStatusDisplays(controller.gameObject, world, theme);
            if (added > 0)
            {
                foreach (Transform child in world)
                    if (child.GetComponent<InventoryStatusWorldDisplay>() != null || child.GetComponent<InventoryStatusHud>() != null ||
                        child.GetComponent<InventoryStatusScreenEffects>() != null || child.GetComponent<InventoryAmmoCounter>() != null)
                        Undo.RegisterCreatedObjectUndo(child.gameObject, "Add status displays");
                Undo.CollapseUndoOperations(group);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            }
            message = added > 0 ? $"Added {added} status display part(s) to {controller.gameObject.name}." : "The status displays are already there.";
            return added;
        }

        private static InventoryWorldPromptLabel BuildPickupLabel(RectTransform parent, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Pickup Label", parent);
            root.sizeDelta = new Vector2(360f, 74f);
            root.pivot = new Vector2(0.5f, 0f);
            InventoryUIKit.Panel(root.gameObject, InventoryUIKitPalette.WithAlpha(InventoryUIKitPalette.Ink(theme), 0.92f), theme);
            RectTransform stripeRect = InventoryUIKit.Rect("Stripe", root);
            InventoryUIKit.Anchor(stripeRect, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 10f), new Vector2(5f, -10f));
            Image stripe = InventoryUIKit.Img(stripeRect.gameObject, InventoryUIKitPalette.Muted(theme));
            RectTransform box = InventoryUIKit.Rect("Icon Box", root);
            InventoryUIKit.Place(box, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 52f));
            InventoryUIKit.Panel(box.gameObject, InventoryUIKitPalette.Lift(theme), theme);
            RectTransform iconRect = InventoryUIKit.Rect("Icon", box);
            InventoryUIKit.Inset(iconRect, 7f, 7f, 7f, 7f);
            Image icon = InventoryUIKit.Img(iconRect.gameObject, Color.white);
            icon.preserveAspect = true;
            TMPro.TMP_Text name = InventoryUIKit.Truncate(InventoryUIKit.Text(root, "Name", 21f, InventoryUIKitPalette.Text(theme), theme,
                TMPro.TextAlignmentOptions.BottomLeft, true));
            InventoryUIKit.Anchor(name.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(80f, 0f), new Vector2(-60f, -4f));
            TMPro.TMP_Text facts = InventoryUIKit.Truncate(InventoryUIKit.Text(root, "Facts", 15f, InventoryUIKitPalette.Muted(theme), theme,
                TMPro.TextAlignmentOptions.TopLeft));
            InventoryUIKit.Anchor(facts.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(80f, 2f), new Vector2(-60f, 0f));
            TMPro.TMP_Text quantity = InventoryUIKit.Text(root, "Quantity", 16f, InventoryUIKitPalette.Text(theme), theme, TMPro.TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Anchor(quantity.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(-58f, 0f), new Vector2(-12f, 0f));
            RectTransform badge = InventoryUIKit.Rect("Prompt", root);
            InventoryUIKit.Place(badge, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(34f, 30f));
            InventoryUIKit.Panel(badge.gameObject, InventoryUIKitPalette.Text(theme), theme);
            TMPro.TMP_Text glyph = InventoryUIKit.Text(badge, "Glyph", 16f, InventoryUIKitPalette.Ink(theme), theme, TMPro.TextAlignmentOptions.Center, true);
            InventoryUIKit.Stretch(glyph.rectTransform);
            var label = root.gameObject.AddComponent<InventoryWorldPromptLabel>();
            label.Configure(root, icon, name, quantity, badge.gameObject, glyph, stripe, facts);
            root.gameObject.SetActive(false);
            return label;
        }

        /// <summary>Builds kit toasts on the toast layer and the first-time item modal, and hands them to the presenter.</summary>
        private static void BuildNotifications(GameObject canvas, RectTransform toastLayer, RectTransform modalLayer, InventoryUITheme theme)
        {
            var presenter = canvas.GetComponent<InventoryNotificationPresenter>();
            var manager = canvas.GetComponent<InventoryNotificationManager>();
            RectTransform stack = InventoryUIKit.Rect("Toasts", toastLayer);
            stack.anchorMin = stack.anchorMax = stack.pivot = Vector2.one;
            stack.sizeDelta = new Vector2(560f, 4 * 92f + 3 * 8f);
            VerticalLayoutGroup layout = InventoryUIKit.Column(stack.gameObject, 8f, false);
            layout.childControlWidth = layout.childControlHeight = false;
            InventoryUIKit.Id(stack, InventoryUIIds.Notifications);
            var rows = new GameObject[4];
            for (int i = 0; i < rows.Length; i++)
            {
                InventoryKitToast toast = InventoryUIKit.Toast(stack, theme);
                toast.name = "Notification " + (i + 1);
                toast.gameObject.SetActive(false);
                rows[i] = toast.gameObject;
            }

            InventoryKitModal modal = InventoryUIKit.Modal(modalLayer, "First Time Item", theme, 680f, 560f,
                "inventory-v3.first-time.eyebrow-default", "New item", "inventory-v3.first-time.confirm", "Got it",
                null, "Close", InventoryUIIds.FirstTimeItem);
            modal.cancel.gameObject.SetActive(false);
            RectTransform iconBox = InventoryUIKit.Rect("Icon Box", modal.body);
            InventoryUIKit.Place(iconBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(120f, 120f));
            InventoryUIKit.Panel(iconBox.gameObject, InventoryUIKitPalette.Lift(theme), theme);
            RectTransform iconRect = InventoryUIKit.Rect("Icon", iconBox);
            InventoryUIKit.Inset(iconRect, 18f, 18f, 18f, 18f);
            Image icon = InventoryUIKit.Img(iconRect.gameObject, Color.white);
            icon.preserveAspect = true;
            TMPro.TMP_Text timer = InventoryUIKit.Text(modal.panel, "Timer", 16f, InventoryUIKitPalette.Muted(theme), theme, TMPro.TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(timer.rectTransform, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(40f, 26f), new Vector2(0f, 86f));
            if (presenter != null)
            {
                presenter.ConfigureKit(stack, rows, modal, icon, timer);
                EditorUtility.SetDirty(presenter);
            }
            if (manager != null)
            {
                var serialized = new SerializedObject(manager);
                serialized.FindProperty("screenMargin").vector2Value = new Vector2(44f, 300f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(manager);
            }
        }

        /// <summary>Builds the HUD hotbar and hands its cells to the loadout controller.</summary>
        /// <summary>
        /// Bag grid edges: up to Sort, right to the item actions (already set by the window builder), and down into the
        /// HUD hotbar (a drag and carry target while the inventory is open), which leads back up to the same column.
        /// </summary>
        private static void LinkGridNavigation(InventoryMainWindowScreen main, RectTransform hud)
        {
            if (main == null) return;
            InventoryUINavigationGroup[] groups = main.GetComponentsInChildren<InventoryUINavigationGroup>(true);
            InventoryUINavigationGroup grid = groups.FirstOrDefault(group => group.name == "Slot Grid");
            InventoryUINavigationGroup actions = groups.FirstOrDefault(group => group.name == "Action Grid");
            InventoryUINavigationGroup hotbar = hud.GetComponentsInChildren<InventoryUINavigationGroup>(true).FirstOrDefault(group => group.name == "Hotbar");
            InventoryUIAnchor sortAnchor = InventoryUIAnchor.Find(main.transform, InventoryUIIds.InventorySort);
            UnityEngine.UI.Selectable sort = sortAnchor != null ? sortAnchor.GetComponent<UnityEngine.UI.Selectable>() : null;
            InventoryUIAnchor firstAnchor = InventoryUIAnchor.Find(main.transform, InventoryUIIds.InventorySlot(1));
            UnityEngine.UI.Selectable first = firstAnchor != null ? firstAnchor.GetComponent<UnityEngine.UI.Selectable>() : null;
            if (grid == null) return;
            grid.SetExternalNeighbours(sort, null, null, null);
            grid.SetExternalGroups(null, hotbar, null, actions);
            if (hotbar != null) hotbar.SetExternalGroups(grid, null, null, null);
            if (sort != null)
                sort.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnDown = first };
            EditorUtility.SetDirty(grid);
            if (hotbar != null) EditorUtility.SetDirty(hotbar);
        }

        private static void BuildHotbar(GameObject canvas, RectTransform hud, InventoryUITheme theme)
        {
            var loadout = canvas.GetComponent<InventoryLoadoutController>();
            HotbarSlotView[] views = InventoryHotbarHudBuilder.Build(hud, theme, out TMPro.TMP_Text pageLabel, out _);
            if (loadout == null) return;
            var serialized = new SerializedObject(loadout);
            SerializedProperty list = serialized.FindProperty("hotbarViews");
            list.arraySize = views.Length;
            for (int i = 0; i < views.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = views[i];
            serialized.FindProperty("hotbarPageLabel").objectReferenceValue = pageLabel;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loadout);
        }

        private static RectTransform Layer(Transform parent, string name, string id, int order, bool interactive)
        {
            RectTransform layer = InventoryUIKit.Rect(name, parent);
            InventoryUIKit.Stretch(layer);
            var canvas = layer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            if (interactive) layer.gameObject.AddComponent<GraphicRaycaster>();
            InventoryUIKit.Id(layer, id);
            return layer;
        }

        private static void Move(Transform canvas, string childName, Transform layer)
        {
            Transform child = canvas.Find(childName);
            if (child != null) child.SetParent(layer, false);
        }

        private static void SetReference(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty field = serialized.FindProperty(property);
            if (field == null) return;
            field.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
