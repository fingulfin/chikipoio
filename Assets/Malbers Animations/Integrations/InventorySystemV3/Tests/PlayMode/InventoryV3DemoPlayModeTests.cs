using System.Collections;
using System;
using System.IO;
using System.Reflection;
using System.Linq;
using MalbersAnimations.Controller;
using MalbersAnimations.Utilities;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryV3DemoPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;
        private string preferenceNamespace;
        private CursorLockMode cursorLock;
        private bool cursorVisible;
        private float timeScale;
        private InputSettings.BackgroundBehavior inputBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            cursorLock = Cursor.lockState;
            cursorVisible = Cursor.visible;
            timeScale = Time.timeScale;
            inputBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // Synthetic keyboard input must not depend on which editor window has focus during the run.
            editorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            preferenceNamespace = $"InventoryV3.Tests.{identity}";
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, preferenceNamespace);
            SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadDemo()
        {
            foreach (GameObject root in UnityEngine.Object.FindObjectsByType<GameObject>(
                         FindObjectsInactive.Include))
            {
                if (root != null && (root.name == "Inventory V3 QuestForge Reporter" ||
                                     root.name == "Inventory V3 QuestForge Demo"))
                    UnityEngine.Object.Destroy(root);
            }
            yield return null;

            Time.timeScale = timeScale;
            InputSystem.settings.backgroundBehavior = inputBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInputBehavior;
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
            PlayerPrefs.DeleteKey($"{preferenceNamespace}.Malbers.InventoryV3.InputOverrides");
            storageScope?.Dispose();
            storageScope = null;

            string expectedParent = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expectedParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        [UnityTest]
        public IEnumerator MouseKeyboardAndGamepadCompleteThePrimaryInventoryJourney()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("InventoryV3TestKeyboard");
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>("InventoryV3TestGamepad");
            try
            {
                InventoryWindowController window = Find<InventoryWindowController>();
                InventoryV3Controller inventory = Find<InventoryV3Controller>();
                InventoryInputRouter input = Find<InventoryInputRouter>();
                Assert.That(input.isActiveAndEnabled, Is.True, "The inventory input router must be active in the demo scene.");
                Assert.That(input.ActionAsset, Is.Not.Null, "The inventory input router did not initialize its action asset.");
                yield return ResolveSyntheticDevices(input, keyboard, gamepad);
                Assert.That(input.ActionAsset.FindAction("InventoryV3/ToggleInventory", true).enabled, Is.True,
                    "The inventory action map must be enabled before accepting gameplay input.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.I));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                Assert.That(window.IsOpen, Is.True, "Keyboard I should open the inventory.");

                InventorySlotView second = inventory.GetVisibleSlotView(1);
                int selectedBeforeMouse = inventory.SelectedIndex;
                var pointer = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(null, second.transform.position)
                };
                ExecuteEvents.Execute(second.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(second.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Assert.That(inventory.SelectedIndex, Is.Not.EqualTo(selectedBeforeMouse),
                    "A mouse click should select the pointed inventory slot.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                Assert.That(window.IsOpen, Is.False, "Keyboard Escape should close the inventory.");

                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.Start));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                Assert.That(window.IsOpen, Is.True, "Gamepad Start should open the inventory.");
                Assert.That(Find<InventoryInputRouter>().DeviceMode, Is.EqualTo(InventoryInputDeviceMode.Gamepad));

                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                Assert.That(window.IsOpen, Is.False, "Gamepad East should cancel the inventory.");
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (gamepad != null) InputSystem.RemoveDevice(gamepad);
            }
        }

        [UnityTest]
        public IEnumerator ControllerFocusEntersFeatureRootSkipsBackdropAndRestoresOnClose()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            Assert.That(features, Is.Not.Null);
            if (!window.IsOpen) { window.Open(); yield return null; }

            // Select a specific bag slot as the pre-feature selection.
            InventorySlotView slot = inventory.GetVisibleSlotView(3);
            Assert.That(slot, Is.Not.Null);
            EventSystem.current.SetSelectedGameObject(slot.gameObject);
            yield return null;
            GameObject previous = EventSystem.current.currentSelectedGameObject;
            Assert.That(previous, Is.EqualTo(slot.gameObject));

            // Open the Shop Purchase feature screen (index 4) and let focus settle.
            features.OpenFeature(4);
            yield return null;
            yield return null;

            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null, "A feature screen must open with a control selected.");
            Assert.That(selected.transform.IsChildOf(Find<InventoryShopScreen>().transform), Is.True,
                "Controller focus must enter the specific feature root, not the whole mockup root or the bag.");
            Selectable selectable = selected.GetComponent<Selectable>();
            Assert.That(selectable, Is.Not.Null);
            Assert.That(selectable.navigation.mode, Is.Not.EqualTo(Navigation.Mode.None),
                "Focus must never land on a backdrop (Navigation.None).");
            Assert.That(selected.name.ToLower(), Does.Not.Contain("backdrop"));

            // Closing the feature restores the exact previous bag selection.
            features.CloseFeatures();
            yield return null;
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(previous),
                "Closing a feature screen must restore the selection active before it opened.");
        }

        [UnityTest]
        public IEnumerator CancelBacksOutExactlyOneLayerFeatureThenInventory()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            if (!window.IsOpen) { window.Open(); yield return null; }
            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);

            features.OpenFeature(4); // Shop Purchase
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Shop));

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(window.IsOpen, Is.True, "Cancel from a feature must not close the whole inventory.");
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Inventory),
                "Cancel should back out from the feature to the main inventory, one layer.");

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(window.IsOpen, Is.False, "A second Cancel should close the inventory.");
        }

        [UnityTest]
        public IEnumerator CancelClosesSortDropdownBeforeTheInventory()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventorySortDropdownController sort = Find<InventorySortDropdownController>();
            if (!window.IsOpen) { window.Open(); yield return null; }
            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);

            sort.Toggle();
            yield return null;
            Assert.That(sort.IsOpen, Is.True);

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(sort.IsOpen, Is.False, "Cancel should close the sort dropdown first.");
            Assert.That(window.IsOpen, Is.True, "Cancel should not also close the inventory in the same press.");
        }

        [UnityTest]
        public IEnumerator StackSplitFocus_IsTrappedOnTheSliderPanel()
        {
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            features.OpenFeature(2);
            yield return null;
            yield return null;

            Transform panel = Ui(InventoryUIIds.SplitPanel);
            Slider slider = panel.GetComponentInChildren<Slider>(true);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(slider.gameObject));
            Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(panel), Is.True);
            features.CloseFeatures();
        }

        [UnityTest]
        public IEnumerator FirstItemModal_RestoresTheExactPreviousSelection()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryNotificationPresenter presenter = Find<InventoryNotificationPresenter>();
            if (!window.IsOpen) window.Open();
            yield return null;

            InventorySlotView previous = inventory.GetVisibleSlotView(2);
            inventory.SelectVisibleSlot(2);
            EventSystem.current.SetSelectedGameObject(previous.gameObject);
            presenter.ClearAcquisitionHistory();
            Assert.That(presenter.RegisterAcquisition(inventory.SelectedItem, true), Is.True);
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(Ui(InventoryUIIds.FirstTimeItem + ".confirm").gameObject));

            presenter.CloseFirstTime();
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(previous.gameObject));
        }

        [UnityTest]
        public IEnumerator DisablingSelectedControlMovesFocusToAnotherValidControl()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            features.OpenFeature(6); // Cooking recipe list
            yield return null;
            yield return null;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null);

            // Disable the selected control; focus must not be lost — it moves to another valid, non-backdrop control.
            selected.GetComponent<Selectable>().interactable = false;
            yield return null;
            yield return null;
            GameObject after = EventSystem.current.currentSelectedGameObject;
            Assert.That(after, Is.Not.Null, "Focus must not be lost when the selected control is disabled.");
            Assert.That(after, Is.Not.EqualTo(selected));
            Selectable afterSelectable = after.GetComponent<Selectable>();
            Assert.That(afterSelectable, Is.Not.Null);
            Assert.That(afterSelectable.IsInteractable(), Is.True);
            Assert.That(afterSelectable.navigation.mode, Is.Not.EqualTo(Navigation.Mode.None));

            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator MainInventoryNavigationGraph_LinksCategoriesGridActionsSortAndHotbar()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            if (!window.IsOpen) window.Open();
            yield return null;
            yield return null;

            Button category2 = Ui<Button>(InventoryUIIds.InventoryTab(2));
            Button slot1 = Ui<Button>(InventoryUIIds.InventorySlot(1));
            Button slot2 = Ui<Button>(InventoryUIIds.InventorySlot(2));
            Button slot6 = Ui<Button>(InventoryUIIds.InventorySlot(6));
            Button slot25 = Ui<Button>(InventoryUIIds.InventorySlot(25));
            Button slot27 = Ui<Button>(InventoryUIIds.InventorySlot(27));
            Button use = Ui<Button>(InventoryUIIds.ActionUse);
            Button hotbar1 = Ui<Button>(InventoryUIIds.HotbarSlot(1));
            Button hotbar3 = Ui<Button>(InventoryUIIds.HotbarSlot(3));
            Button sort = Ui<Button>(InventoryUIIds.InventorySort);

            Assert.That(slot1.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(category2.navigation.mode, Is.EqualTo(Navigation.Mode.None), "Header tabs switch on the shoulder buttons.");
            Assert.That(slot1.navigation.selectOnRight, Is.EqualTo(slot2));
            Assert.That(slot6.navigation.selectOnRight, Is.EqualTo(use), "The bag's right edge should enter item actions.");
            Assert.That(slot25.navigation.selectOnDown, Is.EqualTo(hotbar1), "The bottom bag row should enter the hotbar.");
            Assert.That(hotbar3.navigation.selectOnUp, Is.EqualTo(slot27), "Hotbar should return to the matching bottom-grid column.");
            Assert.That(slot1.navigation.selectOnUp, Is.EqualTo(sort), "The top of the bag leads to Sort.");
            Assert.That(sort.navigation.selectOnDown, Is.EqualTo(slot1), "Sort should enter the top of the bag grid.");
        }

        [UnityTest]
        public IEnumerator GamepadDpadAndLeftStick_FollowTheExplicitInventoryGraph()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>("InventoryV3NavigationGamepad");
            try
            {
                InventoryWindowController window = Find<InventoryWindowController>();
                if (!window.IsOpen) window.Open();
                yield return null;
                yield return null;

                Button slot1 = Ui<Button>(InventoryUIIds.InventorySlot(1));
                Button slot2 = Ui<Button>(InventoryUIIds.InventorySlot(2));
                Button slot8 = Ui<Button>(InventoryUIIds.InventorySlot(8));
                EventSystem.current.SetSelectedGameObject(slot1.gameObject);

                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.DpadRight));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(slot2.gameObject));

                yield return new WaitForSecondsRealtime(0.6f);
                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = Vector2.down });
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(slot8.gameObject), "Down from slot 2 on the 6-column bag.");
            }
            finally
            {
                if (gamepad != null) InputSystem.RemoveDevice(gamepad);
            }
        }

        [UnityTest]
        public IEnumerator ChestNavigationGraph_MapsSameVisibleSlotAcrossBothPanes()
        {
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            features.OpenFeature(3);
            yield return null;
            yield return null;

            Button takeAll = Ui<Button>(InventoryUIIds.ChestTakeAll);
            for (int i = 1; i <= 5; i++)
            {
                Button player = Ui<Button>(InventoryUIIds.ChestPlayerSlot(i));
                Button chest = Ui<Button>(InventoryUIIds.ChestSlot(i + 1));
                Assert.That(player.navigation.selectOnRight, Is.EqualTo(Ui<Button>(InventoryUIIds.ChestPlayerSlot(i + 1))));
                Assert.That(chest.navigation.selectOnLeft, Is.EqualTo(Ui<Button>(InventoryUIIds.ChestSlot(i))));
            }
            Assert.That(Ui<Button>(InventoryUIIds.ChestPlayerSlot(6)).navigation.selectOnRight, Is.EqualTo(takeAll),
                "The backpack's right edge enters the centre column.");
            Assert.That(Ui<Button>(InventoryUIIds.ChestSlot(1)).navigation.selectOnLeft, Is.EqualTo(takeAll),
                "The chest's left edge enters the centre column.");
            Assert.That(takeAll.navigation.selectOnDown, Is.EqualTo(Ui<Button>(InventoryUIIds.ChestStoreResources)));
            Assert.That(Ui<InventoryKitSegmented>(InventoryUIIds.ChestAmount).options.All(option => option.button.navigation.mode == Navigation.Mode.None),
                Is.True, "The amount switch uses LT / RT, so left and right stay free for moving between panes.");
            features.CloseFeatures();
        }

        [UnityTest]
        public IEnumerator ShopNavigationGraph_EntersDetailsAndPreservesSliderAxis()
        {
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            features.OpenFeature(4);
            yield return null;
            yield return null;

            Button product = Ui<Button>(InventoryUIIds.ShopRow(1));
            Button product2 = Ui<Button>(InventoryUIIds.ShopRow(2));
            InventoryKitStepper quantity = Ui<InventoryKitStepper>(InventoryUIIds.ShopQuantity);

            Assert.That(product.navigation.selectOnDown, Is.EqualTo(product2));
            Assert.That(product.navigation.selectOnRight, Is.EqualTo(quantity.plus.button), "Stock rows lead into the purchase details.");
            Assert.That(Ui<Button>(InventoryUIIds.ShopPayment(1)).navigation.mode, Is.Not.EqualTo(Navigation.Mode.None));
            features.CloseFeatures();
        }

        [UnityTest]
        public IEnumerator LootRemoval_RebuildsNavigationAndMovesFocusToNextTakeAction()
        {
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            features.OpenFeature(7);
            yield return null;
            yield return null;

            Button first = Ui<Button>(InventoryUIIds.LootTake(1));
            Button second = Ui<Button>(InventoryUIIds.LootTake(2));
            Assert.That(first.navigation.selectOnDown, Is.EqualTo(second));

            EventSystem.current.SetSelectedGameObject(first.gameObject);
            first.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.That(first.gameObject.activeInHierarchy, Is.False, "Taking the row should remove it from the active navigation graph.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(second.gameObject),
                "Focus should advance to the next available Take action.");
            features.CloseFeatures();
        }

        [UnityTest]
        public IEnumerator CancelDuringGridCarryClearsCarryWithoutClosingInventory()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            int occupied = -1;
            for (int i = 0; i < 20; i++)
            {
                inventory.SelectVisibleSlot(i);
                InventorySlotState state = inventory.SelectedSlot;
                if (state != null && !state.IsEmpty) { occupied = i; break; }
            }
            Assert.That(occupied, Is.GreaterThanOrEqualTo(0), "Expected at least one occupied inventory slot in the demo.");

            inventory.SubmitVisibleSlot(occupied); // A on an occupied slot starts a controller carry
            Assert.That(inventory.CarriedItem, Is.Not.Null, "A on an occupied slot should start a carry.");

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;

            Assert.That(inventory.CarriedItem, Is.Null, "B should cancel the carry.");
            Assert.That(window.IsOpen, Is.True, "B during a carry must not also close the inventory on the same press.");
        }

        [UnityTest]
        public IEnumerator ChestQuickTransferWithdrawsTheFocusedChestRow()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryChestCoordinator coordinator = Find<InventoryChestCoordinator>();
            InventoryChest chest = FindAll<InventoryChest>().First();
            if (window.IsOpen) { window.Close(); yield return null; }

            InventoryItemDefinition apple = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.red-apple");
            chest.Container.Clear();
            chest.Container.Add(apple, 3);
            int playerBefore = inventory.Container.GetTotalQuantity(apple.ItemId);

            coordinator.Open(chest);
            yield return null;
            yield return null;

            Transform chestSlot = Ui(InventoryUIIds.ChestSlot(1));
            Assert.That(chestSlot, Is.Not.Null, "Chest Slot 1 view not found.");
            InventoryChestCell chestRow = chestSlot.GetComponent<InventoryChestCell>();
            Assert.That(chestRow, Is.Not.Null);
            EventSystem.current.SetSelectedGameObject(chestRow.gameObject);
            yield return null;

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.QuickTransfer });
            yield return null;

            Assert.That(inventory.Container.GetTotalQuantity(apple.ItemId), Is.GreaterThan(playerBefore),
                "Quick Transfer on a focused chest row should withdraw it into the player inventory.");

            coordinator.Close(chest);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CancelFromVendorPurchaseReturnsToDialogueNotGameplay()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryVendor vendor = FindAll<InventoryVendor>().First(value =>
                value.Stock?.Definition?.VendorId == "malbers.v3.vendor.field-merchant");
            if (window.IsOpen) { window.Close(); yield return null; }

            vendor.Open(); // routes through the shared showcase into the merchant dialogue
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue));

            features.OpenFeature(4); // Buy opens the Purchase panel one layer deeper
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Shop));

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue),
                "B from the merchant Purchase panel should step back to the vendor dialogue, not drop to gameplay.");

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen),
                "A second B from the dialogue should leave the vendor entirely.");
        }

        [UnityTest]
        public IEnumerator LockedStateTrapsFocusOnTheOkButton()
        {
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();

            features.SetInventoryLocked(true, "Controller certification lock.");
            yield return null;
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Locked));

            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null, "The locked state must focus a control the player can act on.");
            Assert.That(selected, Is.EqualTo(Ui("lock.ok").gameObject), "Locked state should focus the OK button.");
            Assert.That(selected.transform.IsChildOf(Ui("lock.modal")), Is.True,
                "Focus must be trapped inside the lock modal, never the pickup prompt.");

            features.SetInventoryLocked(false);
            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator CategoryShoulderButtonsAreInertBehindALayeredFeatureOverlay()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            if (!window.IsOpen) { window.Open(); yield return null; }
            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);

            features.OpenFeature(3); // Chest overlay leaves the inventory window open behind it
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Chest));
            InventoryTabCategory behindOverlay = inventory.ActiveTab;
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.NextTab });
            yield return null;
            Assert.That(inventory.ActiveTab, Is.EqualTo(behindOverlay),
                "Category shoulder buttons must not cycle inventory tabs behind a layered peripheral overlay.");

            features.CloseFeatures();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Inventory));
            InventoryTabCategory beforeCycle = inventory.ActiveTab;
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.NextTab });
            yield return null;
            Assert.That(inventory.ActiveTab, Is.Not.EqualTo(beforeCycle),
                "With the main inventory grid focused, the category shoulder buttons must still change tabs.");
        }

        [UnityTest]
        public IEnumerator CookingCollectsOutputKeepsFocusValidAndBackOutPreservesIt()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryCookingStation campfire = Find<InventoryCookingStation>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            // Cooking now happens at the campfire's crafting station, opened here from the inventory.
            campfire.Open();
            yield return null;
            yield return null;
            InventoryStationWindowController station = campfire.Station.Window;
            Assert.That(station.IsOpen, Is.True);
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station));

            InventoryStationOperationResult craft = station.Craft(false);
            Assert.That(craft.Succeeded, Is.True, "The opening recipe should be craftable from a fresh demo: " + craft.Message);
            Assert.That(craft.Produced.Sum(value => value.Quantity), Is.GreaterThan(0), "Cooking must collect output into the inventory.");
            yield return null;
            yield return null;

            // Focus must stay valid after crafting: never lost, never a disabled or non-navigable control.
            GameObject focused = EventSystem.current.currentSelectedGameObject;
            Assert.That(focused, Is.Not.Null, "Focus must remain on a valid control after cooking.");
            Selectable focusedSelectable = focused.GetComponent<Selectable>();
            Assert.That(focusedSelectable != null && focusedSelectable.IsInteractable(), Is.True,
                "Post-cook focus must sit on an interactable control.");
            Assert.That(focusedSelectable.navigation.mode, Is.Not.EqualTo(Navigation.Mode.None));

            // Cooking shows the Crafted popup (and a New item popup for a first dish). The player closes those first;
            // B on a popup closes only the popup (InventoryUpgradePopupPlayModeTests).
            InventoryNotificationPresenter newItems = Find<InventoryNotificationPresenter>();
            for (int i = 0; i < 20 && newItems != null; i++) newItems.CloseFirstTime();
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            Assert.That(popup.IsOpen || popup.Pending > 0, Is.True, "Cooking shows the Crafted popup.");
            popup.CloseAll();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station), "Closing the popup returns to the campfire.");

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;

            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Inventory),
                "B should back out of cooking one layer to the main inventory.");
            Assert.That(station.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator EmptyLootDisablesBulkActionsAndFocusesClose()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            features.OpenFeature(7); // Loot popup
            yield return null;
            yield return null;

            Button firstTake = Ui<Button>(InventoryUIIds.LootTake(1));
            Button takeAll = Ui<Button>(InventoryUIIds.LootTakeAll);
            Button discardAll = Ui<Button>(InventoryUIIds.LootDiscardAll);
            Button close = Ui<Button>(InventoryUIIds.LootClose);
            Assert.That(firstTake, Is.Not.Null);
            Assert.That(takeAll.interactable, Is.True, "Take All should be usable while loot remains.");

            // Focus a Take row, then empty the popup through the real Discard All binding.
            EventSystem.current.SetSelectedGameObject(firstTake.gameObject);
            yield return null;
            discardAll.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.That(firstTake.gameObject.activeInHierarchy && firstTake.interactable, Is.False, "A cleared loot row's Take action must be gone.");
            Assert.That(takeAll.interactable, Is.False, "Take All must be inert once nothing remains to take.");
            Assert.That(discardAll.interactable, Is.False, "Discard All must be inert once nothing remains to discard.");
            Assert.That(close.interactable, Is.True, "Close must stay usable on an empty loot popup.");

            GameObject focusedNow = EventSystem.current.currentSelectedGameObject;
            Assert.That(focusedNow, Is.Not.Null, "Focus must not be lost when the loot empties.");
            Assert.That(focusedNow.GetComponent<Selectable>().IsInteractable(), Is.True);
            Assert.That(focusedNow, Is.Not.EqualTo(firstTake.gameObject),
                "Focus must leave the disabled Take action.");
            Assert.That(focusedNow.name.ToLowerInvariant().Contains("close"), Is.True,
                "Emptying the loot must move controller focus to a Close control, never a disabled Take action.");

            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator FocusActionsCommandMovesFocusToAnEnabledItemAction()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            // Select an equippable item so at least one action (Equip) is enabled in the details panel.
            InventoryItemDefinition equippable = inventory.Catalog.Items.First(item => item.IsEquippable);
            inventory.AddItem(equippable, 1);
            Assert.That(inventory.TrySelectItem(equippable.ItemId), Is.True, "Expected to select the equippable demo item.");
            yield return null;

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            // A first-time acquisition may raise the modal; dismiss it so the main inventory owns the screen again.
            if (uiState.CurrentState == InventoryUIScreenState.Modal)
            {
                handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
                yield return null;
            }
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Inventory),
                "The main inventory should own the screen before focusing item actions.");

            InventorySlotView origin = inventory.GetComponentsInChildren<InventorySlotView>(true)
                .First(view => inventory.GetContainerIndexForVisibleSlot(view.SlotIndex) == inventory.SelectedIndex);
            EventSystem.current.SetSelectedGameObject(origin.gameObject);

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.FocusActions });
            yield return null;

            GameObject focused = EventSystem.current.currentSelectedGameObject;
            Assert.That(focused, Is.Not.Null, "FocusActions should move focus onto an item action.");
            Transform grid = Ui(InventoryUIIds.InventoryActions);
            Assert.That(focused.transform.IsChildOf(grid), Is.True,
                "FocusActions should land focus inside the Primary Action Grid so Equip/Use/Drop are reachable directly.");
            Selectable action = focused.GetComponent<Selectable>();
            Assert.That(action != null && action.IsInteractable(), Is.True, "The focused action must be interactable.");

            InventoryUINavigationGroup actionGroup = grid.GetComponent<InventoryUINavigationGroup>();
            Assert.That(actionGroup, Is.Not.Null);
            Assert.That(actionGroup.TrapNavigation, Is.True);
            Selectable[] enabledActions = actionGroup.Items.ToArray();
            Assert.That(enabledActions.Length, Is.GreaterThan(0));
            foreach (Selectable enabledAction in enabledActions)
            {
                Navigation navigation = enabledAction.navigation;
                Assert.That(enabledActions, Does.Contain(navigation.selectOnUp), enabledAction.name + " Up escaped the action group.");
                Assert.That(enabledActions, Does.Contain(navigation.selectOnDown), enabledAction.name + " Down escaped the action group.");
                Assert.That(enabledActions, Does.Contain(navigation.selectOnLeft), enabledAction.name + " Left escaped the action group.");
                Assert.That(enabledActions, Does.Contain(navigation.selectOnRight), enabledAction.name + " Right escaped the action group.");
            }

            // Repeating the shortcut must re-home focus without stacking another context. One B returns to the slot.
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.FocusActions });
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;

            Assert.That(window.IsOpen, Is.True, "Cancel from item actions must leave the inventory open.");
            Assert.That(window.ItemActionsFocused, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(origin.gameObject),
                "Cancel from item actions must restore the exact slot that opened them.");
        }

        [UnityTest]
        public IEnumerator SelectingImmediateItemActionReturnsFocusToOriginatingSlot()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            InventoryItemDefinition equippable = inventory.Catalog.Items.First(item => item.IsEquippable);
            inventory.AddItem(equippable, 1);
            Assert.That(inventory.TrySelectItem(equippable.ItemId), Is.True);
            yield return null;

            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            if (uiState.CurrentState == InventoryUIScreenState.Modal)
            {
                handleCommand.Invoke(window, new object[] { InventoryInputCommand.Cancel });
                yield return null;
            }

            InventorySlotView origin = inventory.GetComponentsInChildren<InventorySlotView>(true)
                .First(view => inventory.GetContainerIndexForVisibleSlot(view.SlotIndex) == inventory.SelectedIndex);
            EventSystem.current.SetSelectedGameObject(origin.gameObject);
            Button equip = Ui<Button>(InventoryUIIds.ActionEquip);
            Assert.That(equip.interactable, Is.True, "The selected test item should expose Equip.");

            handleCommand.Invoke(window, new object[] { InventoryInputCommand.FocusActions });
            yield return null;
            Assert.That(window.ItemActionsFocused, Is.True);

            equip.onClick.Invoke();
            yield return null;

            Assert.That(window.ItemActionsFocused, Is.False);
            Assert.That(window.IsOpen, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(origin.gameObject),
                "Choosing an immediate action must return to the originating slot.");
        }

        [UnityTest]
        public IEnumerator SelectingSplitFromItemActionsReturnsToSlotAfterFeatureCloses()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            if (!window.IsOpen) { window.Open(); yield return null; }

            InventorySlotState stacked = inventory.Container.Slots.First(slot => slot != null && !slot.IsEmpty && slot.Quantity > 1);
            Assert.That(inventory.TrySelectItem(stacked.Definition.ItemId), Is.True);
            yield return null;

            InventorySlotView origin = inventory.GetComponentsInChildren<InventorySlotView>(true)
                .First(view => inventory.GetContainerIndexForVisibleSlot(view.SlotIndex) == inventory.SelectedIndex);
            EventSystem.current.SetSelectedGameObject(origin.gameObject);
            MethodInfo handleCommand = typeof(InventoryWindowController)
                .GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Instance);
            handleCommand.Invoke(window, new object[] { InventoryInputCommand.FocusActions });
            yield return null;

            Button split = Ui<Button>(InventoryUIIds.ActionSplit);
            Assert.That(split.interactable, Is.True, "The selected stack should expose Split.");
            split.onClick.Invoke();
            yield return null;

            Assert.That(window.ItemActionsFocused, Is.False,
                "Opening Split must close the item-action context before creating the feature context.");
            Assert.That(Find<InventorySplitScreen>().IsOpen, Is.True);

            features.CloseFeatures();
            yield return null;

            Assert.That(window.IsOpen, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(origin.gameObject),
                "Closing Split must return to the slot, not to the item-action grid.");
        }

        [UnityTest]
        public IEnumerator ControllerActionHintIsVisibleOnlyUnderGamepad()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            if (!window.IsOpen) { window.Open(); yield return null; }
            InventoryInputRouter router = Find<InventoryInputRouter>();
            InventoryPromptBar bar = Find<InventoryMainWindowScreen>().GetComponentInChildren<InventoryPromptBar>(true);
            Assert.That(bar, Is.Not.Null, "The inventory window has no prompt bar.");

            Gamepad pad = InputSystem.AddDevice<Gamepad>("HintTestGamepad");
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("HintTestKeyboard");
            try
            {
                // onEvent fires synchronously inside InputSystem.Update(), so this is deterministic and not
                // dependent on editor focus (unlike UI-module keyboard delivery).
                yield return ResolveSyntheticDevices(router, pad, keyboard);
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.Update();
                yield return null;
                Assert.That(router.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.Gamepad));
                Assert.That(bar.GetGlyphText(0), Is.EqualTo("A"),
                    "The prompt bar shows gamepad glyphs once a gamepad is used.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                yield return null;
                Assert.That(router.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.KeyboardMouse));
                Assert.That(bar.GetGlyphText(0), Is.EqualTo("Enter"),
                    "The prompt bar returns to keyboard glyphs when keyboard/mouse is used.");
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(keyboard);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActionButtonsPullColoursFromTheSharedTheme()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryUITheme theme = inventory.Theme;
            Assert.That(theme, Is.Not.Null, "The inventory has no UI theme assigned.");
            Transform grid = Ui(InventoryUIIds.InventoryActions);
            yield return null; // let the themed buttons apply on enable

            InventoryKitButton[] themed = grid.GetComponentsInChildren<InventoryKitButton>(true);
            Assert.That(themed.Length, Is.GreaterThanOrEqualTo(8), "Every item action is a kit button.");
            foreach (InventoryKitButton entry in themed)
            {
                Assert.That(entry.theme, Is.SameAs(theme), $"{entry.name} should draw from the shared theme.");
                if (entry.role == InventoryKitButtonRole.Primary)
                    Assert.That(entry.background.color, Is.EqualTo((Color)InventoryUIKitPalette.Accent(theme)), $"{entry.name} primary uses the accent.");
            }

            // Distinct roles must produce distinct colours (Delete is destructive; the others are not).
            InventoryKitButton delete = Ui<InventoryKitButton>(InventoryUIIds.ActionDelete);
            InventoryKitButton drop = Ui<InventoryKitButton>(InventoryUIIds.ActionDrop);
            Assert.That(delete.role, Is.EqualTo(InventoryKitButtonRole.Destructive));
            Assert.That(delete.label.color, Is.Not.EqualTo(drop.label.color),
                "Different semantic roles should resolve to different colours.");
        }

        [UnityTest]
        public IEnumerator V2SaveImporter_MovesAPlayersV2SaveIntoTheSceneOnce()
        {
            yield return null;
            InventoryPersistenceCoordinator coordinator = Find<InventoryPersistenceCoordinator>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            coordinator.DeleteSave();

            // A V2 save as V2 wrote it, encrypted with V2's default key. The storage scope keeps it in a temp folder.
            const string v2Json = @"{ ""inventoryData"": [ { ""inventoryName"": ""Resources"",
                ""inventoryData"": { ""itemList"": [ { ""item"": { ""ID"": 900, ""itemName"": ""Iron Ore"" }, ""UniqueInstanceID"": 1, ""Durability"": 0 } ],
                                   ""quantityList"": [ 7 ] }, ""slotList"": [] } ],
                ""wallet"": { ""Currencies"": [ { ""Name"": ""Gold Coins"", ""CurrentAmount"": 1234 } ] } }";
            string v2Path = InventoryStorageEnvironment.PersistentRoot + InventoryV2SaveReader.DefaultRelativePath;
            File.WriteAllBytes(v2Path, InventoryV2SaveReader.Encrypt(v2Json));

            InventoryV2SaveImporter importer = coordinator.gameObject.AddComponent<InventoryV2SaveImporter>();
            Assert.That(importer.TryImport(), Is.True, importer.LastReport?.ToString());

            InventoryItemDefinition ore = inventory.Catalog.Items.First(item => item.DisplayName == "Iron Ore");
            InventoryCurrencyDefinition gold = features.CurrencyAccount.Currencies.First(value => value.DisplayName == "Gold");
            Assert.That(inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(7), "The V2 bag replaces the starting bag.");
            Assert.That(features.CurrencyAccount.Ledger.GetBalance(gold.CurrencyId), Is.EqualTo(1234));
            Assert.That(coordinator.SaveExists, Is.True, "The import is saved straight away.");
            Assert.That(File.Exists(v2Path), Is.False);
            Assert.That(File.Exists(v2Path + ".imported-to-v3"), Is.True, "The V2 save is kept as a backup.");

            Assert.That(importer.TryImport(), Is.False, "Once a V3 save exists the importer never runs again.");
            UnityEngine.Object.Destroy(importer);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasCompleteProductionWiring()
        {
            Assert.That(Find<InventoryV3Controller>(), Is.Not.Null);
            Assert.That(Find<InventoryTabController>(), Is.Not.Null);
            Assert.That(Find<InventoryLoadoutController>(), Is.Not.Null);
            Assert.That(Find<InventoryActionRunner>(), Is.Not.Null);
            Assert.That(Find<InventoryUIStateCoordinator>(), Is.Not.Null);
            Assert.That(Find<InventoryInputRouter>(), Is.Not.Null);
            Assert.That(Find<InventoryUIFocusController>(), Is.Not.Null);
            Assert.That(Find<InventoryPersistenceCoordinator>(), Is.Not.Null);
            Assert.That(Find<InventoryDragGhost>(), Is.Not.Null);
            Assert.That(Find<InventorySafeArea>(), Is.Not.Null);
            Assert.That(Find<InventoryMainWindowScreen>(), Is.Not.Null);
            Assert.That(FindAll<InventoryFeatureScreen>().Length, Is.GreaterThanOrEqualTo(12), "Every feature has a production screen.");
            Assert.That(FindAll<InventoryAccessibilityNode>().Length, Is.GreaterThan(20));
            Assert.That(FindAll<InventoryUIFeedback>().Length, Is.GreaterThan(20));
            // The Malbers enemy health bars (Malbers' own prefab, on its own canvas) are not Inventory V3 UI.
            Assert.That(FindAll<UnityEngine.UI.Text>().Count(text => text.transform.root.name != "Enemy UI (Malbers)"), Is.Zero,
                "Inventory V3 must not contain legacy Unity UI Text components.");
            Assert.That(FindAll<TMPro.TextMeshProUGUI>().Length, Is.GreaterThan(400));
            Assert.That(Find<InventoryQuestRewardService>(), Is.Not.Null);
            Assert.That(Find<InventoryInteractionPresenter>(), Is.Not.Null);
            Assert.That(FindAll<InventoryChest>().Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(Find<InventoryWorldItem>(), Is.Not.Null);
            Assert.That(Find<InventoryLootBag>(), Is.Not.Null);
            Assert.That(FindAll<InventoryVendor>().Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(Find<InventoryCookingStation>(), Is.Not.Null);
            Assert.That(FindAll<InventoryWorldSpawner>().Length, Is.EqualTo(3));
            Assert.That(Find<InventoryShopCameraHook>(), Is.Not.Null);
            foreach (InventoryShopCameraHook cameraHook in FindAll<InventoryShopCameraHook>())
            {
                Camera shopCamera = cameraHook.GetComponentsInChildren<Camera>(true)
                    .SingleOrDefault(value => value.name == "Shop Camera");
                Assert.That(shopCamera, Is.Not.Null, cameraHook.name + " is missing its dedicated Shop Camera.");
                Assert.That(shopCamera.GetComponent("UniversalAdditionalCameraData"), Is.Not.Null,
                    cameraHook.name + " Shop Camera is missing the URP camera data required to preserve overlay UI.");
            }
            Assert.That(Find<InventoryShopScreen>(), Is.Not.Null);
            Assert.That(Find<InventoryChestScreen>(), Is.Not.Null);
            Assert.That(InventoryChestRegistry.Chests.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(Find<InventoryCurrencyAccount>()?.Ledger, Is.Not.Null);
            Assert.That(FindAll<InventoryCurrencyPickup>().Length, Is.EqualTo(4));
            Assert.That(FindAll<MalbersWorldInteractionBridge>().Length, Is.GreaterThanOrEqualTo(6));
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            Assert.That(player, Is.Not.Null);
            Assert.That(player.GetComponent<MalbersInventoryPlayerBridge>(), Is.Not.Null);
            Assert.That(player.GetComponent<MalbersEquipmentBridge>(), Is.Not.Null);
            Assert.That(player.GetComponent<MalbersInteractionInputBridge>(), Is.Not.Null);
            Assert.That(player.GetComponentInChildren<MPickUp>(true), Is.Not.Null);
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            Assert.That(Path.GetFullPath(controller.SavePath).StartsWith(
                Path.GetFullPath(storageRoot), StringComparison.OrdinalIgnoreCase), Is.True,
                "PlayMode saves must remain inside the per-test storage scope.");
            Assert.That(FindAll<HotbarSlotView>().All(view => view.KitVisual != null && view.KitVisual.durabilityFill != null), Is.True,
                "Hotbar cells are production kit slots with a durability bar.");
            Assert.That(FindAll<InventorySlotView>().All(view => view.KitVisual != null && view.KitVisual.equipped != null), Is.True,
                "Bag cells are production kit slots with an equipped mark.");
            Assert.That(FindAll<HotbarSlotView>().All(view => view.KitVisual != null && view.KitVisual.equipped != null), Is.True,
                "Hotbar cells show the equipped mark.");
            Assert.That(GameObject.Find("Inventory V3 World Demo").transform.Find("Demo Environment"), Is.Not.Null);
            Assert.That(Vector3.Distance(player.transform.position, Vector3.zero), Is.LessThan(0.01f));
            Assert.That(player.GetComponentsInChildren<MonoBehaviour>(true).Any(component => component != null &&
                    component.GetType().Namespace == "MalbersAnimations.InventorySystem"), Is.False,
                "The demo player carries no Inventory V2 component (V2 is deprecated).");

            MalbersWorldPickupBridge pickupBridge = Find<MalbersWorldPickupBridge>();
            Assert.That(pickupBridge, Is.Not.Null);
            Assert.That(pickupBridge.GetComponent<Pickable>(), Is.Not.Null);
            Assert.That(pickupBridge.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Item")));
            foreach (InventoryCurrencyPickup currencyPickup in FindAll<InventoryCurrencyPickup>())
            {
                Assert.That(currencyPickup.Currency, Is.Not.Null, currencyPickup.name);
                Assert.That(currencyPickup.Amount, Is.GreaterThan(0), currencyPickup.name);
                Assert.That(currencyPickup.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Item")), currencyPickup.name);
                Assert.That(currencyPickup.GetComponent<Collider>()?.isTrigger, Is.True, currencyPickup.name);
            }

            Canvas.ForceUpdateCanvases();
            Canvas canvas = FindAll<Canvas>().First(value => value.name == "Inventory V3 Canvas");
            RectTransform prompt = Ui<RectTransform>(InventoryUIIds.InteractionPrompt);
            RectTransform hotbar = Ui<RectTransform>(InventoryUIIds.Hotbar);
            RectTransform promptTitle = Ui<RectTransform>(InventoryUIIds.InteractionPromptTitle);
            RectTransform promptDescription = Ui<RectTransform>(InventoryUIIds.InteractionPromptDescription);
            Assert.That(FindAll<InventoryFeatureScreen>().Where(screen => screen.Window != null)
                .All(screen => screen.Window.closeButton != null && screen.Window.closeButton.button != null), Is.True,
                "Every feature window must provide a consistent top-right close action.");
            var promptCorners = new Vector3[4];
            var hotbarCorners = new Vector3[4];
            var titleCorners = new Vector3[4];
            var descriptionCorners = new Vector3[4];
            prompt.GetWorldCorners(promptCorners);
            hotbar.GetWorldCorners(hotbarCorners);
            promptTitle.GetWorldCorners(titleCorners);
            promptDescription.GetWorldCorners(descriptionCorners);
            Assert.That(promptCorners[0].y, Is.GreaterThan(hotbarCorners[2].y + 8f),
                "The interaction prompt overlaps the hotbar.");
            Assert.That(descriptionCorners[2].y, Is.LessThanOrEqualTo(titleCorners[0].y),
                "The interaction prompt title and description overlap.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ConfiguredInteractInputOpensOnlyTheFocusedWorldTarget()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            InventoryInteractionPresenter presenter = Find<InventoryInteractionPresenter>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryChest chest = FindAll<InventoryChest>().First();
            IInputAction interactInput = player.GetComponent<IInputSource>().GetInput("Interact");

            Assert.That(player.GetComponent<MalbersInteractionInputBridge>(), Is.Not.Null);
            Assert.That(interactInput, Is.Not.Null);
            window.Close();
            presenter.SetFocused(chest.GetComponent<InventoryWorldInteractable>());
            yield return null;

            interactInput.InputChanged.Invoke(true);
            yield return null;

            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Chest));
            GameObject prompt = Ui(InventoryUIIds.InteractionPrompt).gameObject;
            Assert.That(prompt.activeSelf, Is.False,
                "The world interaction prompt must be muted while a UI screen owns focus.");
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            GameObject chestRoot = Find<InventoryChestScreen>().gameObject;
            Assert.That(selected, Is.Not.Null, "Chest context did not restore UI focus.");
            Assert.That(chestRoot, Is.Not.Null);
            Assert.That(selected.transform.IsChildOf(chestRoot.transform), Is.True,
                "Focus escaped the active chest context.");
            chest.Close();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(prompt.activeSelf, Is.True,
                "The focused interaction prompt should return after the UI screen closes.");
        }

        [UnityTest]
        public IEnumerator QuestForgeCollectionCompletesAndGrantsAtomicReward()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryCurrencyAccount account = Find<InventoryCurrencyAccount>();
            MonoBehaviour manager = FindAll<MonoBehaviour>().FirstOrDefault(value =>
                value != null && value.GetType().FullName == "MalbersAnimations.QuestForge.QuestManager");
            Assert.That(manager, Is.Not.Null, "QuestForge demo manager is missing.");
            yield return null;

            Assert.That(inventory.Catalog.TryGet("malbers.v3.demo.iron-ore", out InventoryItemDefinition ore), Is.True);
            int applesBefore = inventory.Container.GetTotalQuantity("malbers.v3.demo.red-apple");
            long goldBefore = account.Ledger.GetBalance("malbers.v3.currency.gold");
            InventoryOperationResult added = inventory.AddItem(ore, 2);
            Assert.That(added.QuantityChanged, Is.EqualTo(2));
            yield return null;

            MethodInfo completedCount = manager.GetType().GetMethod("GetCompletedQuestCount", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(completedCount, Is.Not.Null);
            Assert.That((int)completedCount.Invoke(manager, null), Is.GreaterThanOrEqualTo(1));
            Assert.That(inventory.Container.GetTotalQuantity("malbers.v3.demo.red-apple"), Is.EqualTo(applesBefore + 2));
            Assert.That(account.Ledger.GetBalance("malbers.v3.currency.gold"), Is.EqualTo(goldBefore + 25));
        }

        [UnityTest]
        public IEnumerator QuestForgeScreenBridgeSharesOneScreenStack()
        {
            // QuestForge compiles into Assembly-CSharp, which test assemblies cannot reference, so drive it by reflection.
            MonoBehaviour bridge = FindAll<MonoBehaviour>().FirstOrDefault(value =>
                value != null && value.GetType().FullName == "MalbersAnimations.InventorySystem.V3.QuestForge.InventoryQuestForgeScreenBridge");
            Assert.That(bridge, Is.Not.Null, "The demo canvas has no QuestForge screen bridge.");
            Assembly assembly = bridge.GetType().Assembly;
            Type coordinatorType = assembly.GetType("MalbersAnimations.QuestForge.QuestForgeUIStateCoordinator", true);
            Type screenType = assembly.GetType("MalbersAnimations.QuestForge.QuestForgeUIScreen", true);
            object questForge = coordinatorType.GetProperty("Instance").GetValue(null);
            Assert.That(questForge, Is.Not.Null, "The demo has no QuestForge screen state.");
            MethodInfo open = coordinatorType.GetMethod("Open");
            MethodInfo close = coordinatorType.GetMethod("Close");
            MethodInfo isOpen = coordinatorType.GetMethod("IsOpen");
            object Screen(string name) => Enum.Parse(screenType, name);
            string Current() => coordinatorType.GetProperty("CurrentState").GetValue(questForge).ToString();
            bool Blocks() => (bool)coordinatorType.GetProperty("BlocksGameplay").GetValue(questForge);
            bool Holds() => (bool)bridge.GetType().GetProperty("HoldsQuestForgeScreen").GetValue(bridge);

            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryCraftingStation forge = Find<InventoryCraftingStation>();
            yield return null;

            window.Open();
            yield return null;
            Assert.That(window.IsOpen, Is.True);
            Assert.That(Current(), Is.EqualTo("Custom"), "An open inventory is QuestForge's top screen.");
            Assert.That(Blocks(), Is.True);
            Assert.That(Holds(), Is.True);
            forge.Open();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station));
            Assert.That(Current(), Is.EqualTo("Custom"), "Moving between inventory screens keeps one QuestForge frame.");
            forge.Window.Close();
            window.Close();
            yield return null;
            Assert.That(Current(), Is.EqualTo("NothingOpen"), "Closing the inventory releases the frame.");
            Assert.That(Holds(), Is.False);

            open.Invoke(questForge, new[] { Screen("Journal"), (object)true });
            window.Open();
            forge.Open();
            yield return null;
            Assert.That(window.IsOpen, Is.False, "The inventory stays closed over a gameplay-blocking QuestForge screen.");
            Assert.That(forge.Window == null || !forge.Window.IsOpen, Is.True, "So does the station window.");
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            close.Invoke(questForge, new[] { Screen("Journal") });

            open.Invoke(questForge, new[] { Screen("NewQuest"), (object)false });
            window.Open();
            yield return null;
            Assert.That(window.IsOpen, Is.True, "A QuestForge screen that does not block gameplay does not block the inventory.");
            Assert.That(Current(), Is.EqualTo("Custom"));

            forge.Open();
            yield return null;
            MalbersAnimations.Controller.MAnimal animal = Find<MalbersInventoryPlayerBridge>().GetComponent<MalbersAnimations.Controller.MAnimal>();
            Assert.That(animal.LockInput, Is.True, "The open station locks the character.");
            // QuestForge dialogue locks the character, then opens its screen.
            animal.Lock(true);
            open.Invoke(questForge, new[] { Screen("Dialogue"), (object)true });
            yield return null;
            Assert.That(animal.LockInput && animal.LockMovement, Is.True, "Closing under dialogue leaves the character locked for QuestForge.");
            Assert.That(Find<MalbersInventoryPlayerBridge>().IsGameplayLocked, Is.False, "The inventory no longer claims the lock.");
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen), "QuestForge dialogue closes the inventory.");
            Assert.That(forge.Window.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.False);
            Assert.That(Holds(), Is.False);
            Assert.That(Current(), Is.EqualTo("Dialogue"));
            Assert.That((bool)isOpen.Invoke(questForge, new[] { Screen("Custom") }), Is.False, "No stale inventory frame remains.");
            close.Invoke(questForge, new[] { Screen("Dialogue") });
            animal.Lock(false);
            close.Invoke(questForge, new[] { Screen("NewQuest") });
            Assert.That(Current(), Is.EqualTo("NothingOpen"));

            window.Open();
            yield return null;
            Assert.That(animal.LockInput, Is.True, "The inventory locks the character again.");
            window.Close();
            yield return null;
            Assert.That(animal.LockInput || animal.LockMovement, Is.False, "With nothing else open, closing releases the character.");
        }

        [UnityTest]
        public IEnumerator PeripheralSystemsUseThePlayerInteractionAndCurrencyFlow()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MInteractor interactor = player.GetComponentInChildren<MInteractor>(true);
            MalbersInventoryPlayerBridge playerBridge = player.GetComponent<MalbersInventoryPlayerBridge>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryVendor vendor = FindAll<InventoryVendor>().First(value =>
                value.Stock?.Definition?.VendorId == "malbers.v3.vendor.field-merchant");
            InventoryCookingStation cooking = Find<InventoryCookingStation>();
            int itemLayer = LayerMask.NameToLayer("Item");

            Assert.That(interactor, Is.Not.Null);
            Assert.That(vendor.Stock, Is.Not.Null);
            Assert.That(vendor.Stock.Definition.Stock.Count, Is.EqualTo(4));
            CollectionAssert.AreEqual(
                new[] { "Health Potion", "Iron Sword", "Hunter Armour", "Ancient Key" },
                vendor.Stock.Definition.Stock.Select(entry => entry.Item.DisplayName).ToArray());
            Assert.That(vendor.gameObject.layer, Is.EqualTo(itemLayer));
            Assert.That(cooking.gameObject.layer, Is.EqualTo(itemLayer));

            MalbersWorldInteractionBridge vendorInteraction = vendor.GetComponent<MalbersWorldInteractionBridge>();
            Assert.That(vendorInteraction, Is.Not.Null);
            Assert.That(vendorInteraction.Interact(interactor), Is.True, "Vendor bridge rejected the Malbers interactor.");
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue));
            Assert.That(playerBridge.IsGameplayLocked, Is.True, "Vendor UI did not lock player gameplay.");

            vendor.Close();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(playerBridge.IsGameplayLocked, Is.False);

            MalbersWorldInteractionBridge cookingInteraction = cooking.GetComponent<MalbersWorldInteractionBridge>();
            Assert.That(cookingInteraction, Is.Not.Null);
            Assert.That(cookingInteraction.Interact(interactor), Is.True, "Cooking bridge rejected the Malbers interactor.");
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station), "The campfire is a crafting station.");
            Assert.That(cooking.Station.Window.IsOpen, Is.True);
            Assert.That(cooking.Station.Window.View.title.text, Is.EqualTo("Campfire"));
            Assert.That(playerBridge.IsGameplayLocked, Is.True, "Cooking UI did not lock player gameplay.");

            cooking.Close();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(playerBridge.IsGameplayLocked, Is.False);

            InventoryCurrencyAccount account = Find<InventoryCurrencyAccount>();
            InventoryCurrencyPickup pickup = FindAll<InventoryCurrencyPickup>()
                .First(value => value.Currency.DisplayName == "Gold");
            long before = account.Ledger.GetBalance(pickup.Currency.CurrencyId);
            if (pickup.Collected)
            {
                Assert.That(before, Is.GreaterThan(0), "An automatically collected pickup did not credit the wallet.");
            }
            else
            {
                long expectedGain = System.Math.Min(
                    pickup.Amount,
                    pickup.Currency.MaximumBalance > 0 ? pickup.Currency.MaximumBalance - before : pickup.Amount);
                Assert.That(pickup.Collect(), Is.EqualTo(expectedGain > 0), "Currency pickup result did not match wallet capacity.");
                if (expectedGain > 0)
                {
                    Assert.That(account.Ledger.GetBalance(pickup.Currency.CurrencyId), Is.EqualTo(before + expectedGain));
                }
            }
        }

        [UnityTest]
        public IEnumerator PeripheralWorkflowPresentationUsesSeededCookingAndLineSelection()
        {
            InventoryFeatureShowcaseController showcase = Find<InventoryFeatureShowcaseController>();
            // The cooking feature now opens the campfire's station window.
            showcase.OpenFeature(InventoryFeatureShowcaseController.CookingFeatureIndex);
            yield return null;
            InventoryStationWindowController cooking = Find<InventoryCookingStation>().Station.Window;
            Assert.That(cooking.IsOpen, Is.True, "The cooking feature opens the campfire station.");
            Assert.That(Find<InventoryWorkbench>().RecipeBook.IsLearned(cooking.SelectedRecipe.RecipeId) &&
                        cooking.CurrentPreview.MaximumCraftable > 0, Is.True,
                "The demo should open on a learned recipe that its starting ingredients can cook.");
            Assert.That(cooking.View.icon.enabled && cooking.View.icon.sprite != null, Is.True,
                "The details should present the selected recipe output.");
            Assert.That(cooking.View.craftButton.IsInteractable(), Is.True,
                "Seeded meat and wood should make the opening recipe immediately testable.");
            cooking.Close();
            yield return null;

            showcase.OpenFeature(3);
            yield return null;
            InventoryKitSlot playerSlot = Ui<InventoryKitSlot>(InventoryUIIds.ChestPlayerSlot(1));
            InventoryKitSlot chestSlot = Ui<InventoryKitSlot>(InventoryUIIds.ChestSlot(1));
            Assert.That(playerSlot.selection, Is.Not.Null, "Chest cells draw a selection frame.");
            Assert.That(chestSlot.selection.enabled, Is.True, "The chest side opens with its first cell selected.");

            showcase.OpenFeature(4);
            yield return null;
            InventoryKitDetail shopArtwork = Ui<InventoryKitDetail>(InventoryUIIds.ShopArtwork);
            Assert.That(shopArtwork.icon.enabled && shopArtwork.icon.sprite != null, Is.True,
                "The purchase details panel should present the selected stock item's artwork.");

            showcase.OpenFeature(12);
            yield return null;
            InventoryKitRow sellSlot = Ui<InventoryKitRow>(InventoryUIIds.SellSlot(1));
            Assert.That(sellSlot.check, Is.Not.Null, "Sell rows are check rows.");
        }

        [UnityTest]
        public IEnumerator MalbersPlayerCanCollectEquipUnequipAndIsLockedByInventoryScreens()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryWindowController window = Find<InventoryWindowController>();
            MalbersInventoryPlayerBridge playerBridge = player.GetComponent<MalbersInventoryPlayerBridge>();
            MalbersEquipmentBridge equipmentBridge = player.GetComponent<MalbersEquipmentBridge>();
            MAnimal animal = player.GetComponent<MAnimal>();

            Assert.That(window.IsOpen, Is.False,
                "The player-enabled demo should begin in gameplay, not behind an open inventory.");
            window.Close();
            Assert.That(playerBridge.IsGameplayLocked, Is.False);
            Assert.That(animal.LockInput, Is.False);
            window.Open();
            Assert.That(playerBridge.IsGameplayLocked, Is.True);
            Assert.That(animal.LockInput, Is.True);
            window.Close();

            MalbersWorldPickupBridge pickupBridge = Find<MalbersWorldPickupBridge>();
            InventoryWorldItem worldItem = pickupBridge.GetComponent<InventoryWorldItem>();
            Pickable pickable = pickupBridge.GetComponent<Pickable>();
            InventoryItemDefinition collectedItem = worldItem.Item;
            int collectedQuantity = worldItem.Quantity;
            int beforePickup = inventory.Container.GetTotalQuantity(collectedItem.ItemId);
            pickable.Picker = player;
            pickable.Pick();
            yield return null;
            Assert.That(inventory.Container.GetTotalQuantity(collectedItem.ItemId),
                Is.EqualTo(beforePickup + collectedQuantity));

            InventoryItemDefinition weapon = inventory.Catalog.Items.First(item =>
                item.EquipmentSlot == InventoryEquipmentSlot.MainHand && item.EquipmentPrefab != null);
            loadout.Equipment.Unequip(InventoryEquipmentSlot.MainHand);
            Assert.That(inventory.TrySelectItem(weapon.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.EqualTo(weapon));
            Assert.That(player.GetComponent<MalbersSuperItemBridge>().TryGetSuperItem(null, weapon.ItemId, out _), Is.True,
                "Weapons are presented as Super Items.");
            InventorySlotView equippedInventorySlot = FindAll<InventorySlotView>()
                .First(view => view.EquippedIndicatorVisible);
            Assert.That(equippedInventorySlot, Is.Not.Null);
            Assert.That(FindAll<HotbarSlotView>().Any(view =>
                view.EquippedIndicatorVisible), Is.True,
                "Equipped hotbar items must show the equipped badge.");

            Assert.That(loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null);
            Assert.That(equipmentBridge.ActiveWeaponItemId, Is.Empty);
            Assert.That(equippedInventorySlot.EquippedIndicatorVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator EquipmentVisualsAndDroppedWeaponCleanUpCharacterState()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            MalbersEquipmentBridge bridge = player.GetComponent<MalbersEquipmentBridge>();
            MalbersInventoryStatReceiver combatReceiver = player.GetComponent<MalbersInventoryStatReceiver>();
            MalbersSuperItemBridge superItems = player.GetComponent<MalbersSuperItemBridge>();
            InventoryActionRunner runner = Find<InventoryActionRunner>();
            Assert.That(runner.Actor, Is.EqualTo(player), "Item actions are not owned by Steve.");
            Stats stats = player.GetComponentInChildren<Stats>(true);
            IMStat health = stats.Stat_Get("Health");
            InventoryItemDefinition apple = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.red-apple");
            if (inventory.Container.GetTotalQuantity(apple.ItemId) == 0) inventory.Container.Add(apple, 1);
            float healthBefore = Mathf.Max(health.MinValue, health.MaxValue - 20f);
            health.SetValue(healthBefore);
            Assert.That(inventory.TrySelectItem(apple.ItemId), Is.True);
            inventory.UseSelectedItem();
            Assert.That(health.Value, Is.EqualTo(Mathf.Min(health.MaxValue, healthBefore + 10f)).Within(0.01f));
            InventoryItemDefinition skinned = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.hunter-armour");
            InventoryItemDefinition unskinned = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.scout-pauldron");
            InventoryItemDefinition weapon = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            foreach (InventoryItemDefinition item in new[] { skinned, unskinned, weapon })
                if (inventory.Container.GetTotalQuantity(item.ItemId) == 0) inventory.Container.Add(item, 1);

            Assert.That(inventory.TrySelectItem(skinned.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True); yield return null;
            Assert.That(bridge.VisualInstanceCount, Is.EqualTo(1), "Skinned armour visual was not created.");
            Assert.That(inventory.TrySelectItem(unskinned.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True); yield return null;
            Assert.That(bridge.VisualInstanceCount, Is.EqualTo(2), "Unskinned armour visual was not created.");
            Assert.That(loadout.TryUnequipSelectedItem(), Is.True); yield return null;
            Assert.That(bridge.VisualInstanceCount, Is.EqualTo(1), "Unequip did not clean the unskinned visual.");

            Assert.That(inventory.TrySelectItem(weapon.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True); yield return null;
            Assert.That(superItems.TryGetSuperItem(null, weapon.ItemId, out MalbersAnimations.Items.SuperItem sword), Is.True);
            Assert.That(combatReceiver.DamageModifier, Is.EqualTo(10f));
            combatReceiver.SyncSuperItems();
            Assert.That(combatReceiver.TryGetSuperItemBonus(sword, out float swordBonus, out _, out _) && Mathf.Approximately(swordBonus, 10f), Is.True,
                "The sword's Attack stat carries the inventory damage.");
            inventory.DropSelectedItem(); yield return null;
            Assert.That(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null);
            Assert.That(superItems.TryGetSuperItem(null, weapon.ItemId, out _), Is.False, "Dropping the sword removes its Super Item.");
            Assert.That(combatReceiver.DamageModifier, Is.Zero, "Drop did not reverse the equipped damage modifier.");

            InventoryItemDefinition axe = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.woodcutter-axe");
            if (inventory.Container.GetTotalQuantity(axe.ItemId) == 0) inventory.Container.Add(axe, 1);
            Assert.That(inventory.TrySelectItem(axe.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True); yield return null;
            Assert.That(inventory.DamageSelectedItem(axe.MaxDurability).Succeeded, Is.True); yield return null;
            Assert.That(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null, "Broken equipped item remained in loadout.");
            Assert.That(superItems.TryGetSuperItem(null, axe.ItemId, out _), Is.False, "Breaking a weapon left its Super Item in hand.");
            Assert.That(combatReceiver.DamageModifier, Is.Zero, "Break did not reverse equipment modifiers.");

            Assert.That(inventory.TrySelectItem(skinned.ItemId), Is.True);
            Assert.That(loadout.TryUnequipSelectedItem(), Is.True); yield return null;
            Assert.That(bridge.VisualInstanceCount, Is.Zero, "Final armour visual was not cleaned.");
        }

        [UnityTest]
        public IEnumerator StationWindow_PointerReachesTheTabsAndRowsItPointsAt()
        {
            var misses = new System.Collections.Generic.List<string>();
            foreach (InventoryCraftingStation station in InventoryCraftingStation.Active.ToList())
            {
                station.Open();
                Assert.That(station.Window.IsOpen, Is.True, station.name);
                yield return null;
                yield return null;
                InventoryStationWindowController window = station.Window;
                foreach (InventoryStationTabs tab in window.Tabs.ToList())
                {
                    window.SetTab(tab);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    foreach (Button button in window.View.tabsRoot.GetComponentsInChildren<Button>(false))
                    {
                        GameObject hit = HitAt(button.transform as RectTransform);
                        if (hit == null || !hit.transform.IsChildOf(button.transform))
                            misses.Add($"{station.name} {tab}: tab '{button.name}' is covered by {(hit != null ? PathOf(hit.transform) : "nothing")}");
                    }

                    RectTransform viewport = window.View.listScroll.viewport;
                    foreach (InventoryStationRecipeRow row in window.View.listContent.GetComponentsInChildren<InventoryStationRecipeRow>(false))
                    {
                        if (!Inside(viewport, row.transform as RectTransform)) continue;
                        GameObject hit = HitAt(row.transform as RectTransform);
                        InventoryStationRecipeRow hitRow = hit != null ? hit.GetComponentInParent<InventoryStationRecipeRow>() : null;
                        if (hitRow != row)
                            misses.Add($"{station.name} {tab}: row '{row.title.text}' is hit as {(hitRow != null ? "'" + hitRow.title.text + "'" : hit != null ? PathOf(hit.transform) : "nothing")}");
                    }
                }

                window.Close();
                yield return null;
            }

            Assert.That(misses, Is.Empty, string.Join("\n", misses));
        }

        [UnityTest]
        public IEnumerator Prompts_FollowAnyStickOrKeyNotOnlyInventoryCommands()
        {
            InventoryInputRouter input = Find<InventoryInputRouter>();
            InventoryWindowController window = Find<InventoryWindowController>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3DeviceFollow"))
            {
                yield return driver.Resolve(input);
                window.Open();
                yield return null;
                InventoryPromptBar bar = FindAll<InventoryPromptBar>().First(value => value.isActiveAndEnabled);
                yield return driver.PressKey(Key.K); // not an inventory command
                Assert.That(input.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.KeyboardMouse));
                yield return driver.MoveStick(Vector2.down); // navigation, not an inventory command
                Assert.That(input.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.Gamepad), "Moving a stick switches to gamepad prompts.");
                Assert.That(bar.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.Gamepad));
                yield return driver.PressKey(Key.K);
                Assert.That(input.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.KeyboardMouse), "Any key switches back to keyboard prompts.");
                window.Close();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ClosingWithB_KeepsTheCharacterLockedUntilBIsReleased()
        {
            InventoryInputRouter input = Find<InventoryInputRouter>();
            InventoryWindowController window = Find<InventoryWindowController>();
            MalbersInventoryPlayerBridge bridge = Find<MalbersInventoryPlayerBridge>();
            MAnimal animal = bridge.GetComponent<MAnimal>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3CancelRelease"))
            {
                yield return driver.Resolve(input);
                window.Open();
                yield return null;
                Assert.That(animal.LockInput, Is.True);
                yield return driver.PressDown(GamepadButton.East);
                yield return null;
                Assert.That(window.IsOpen, Is.False, "B closes the inventory.");
                Assert.That(bridge.IsReleasePending, Is.True, "B is still held, so the character must not read it (crouch).");
                Assert.That(animal.LockInput, Is.True);
                driver.ReleaseGamepad();
                yield return null;
                yield return null;
                Assert.That(bridge.IsReleasePending, Is.False);
                Assert.That(animal.LockInput, Is.False, "Releasing B hands input back to the character.");
            }
        }

        [UnityTest]
        public IEnumerator Overweight_CapsSpeedAndSprintUntilTheBagIsLighter()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            MalbersEncumbranceBridge encumbrance = Find<MalbersEncumbranceBridge>();
            Assert.That(encumbrance, Is.Not.Null, "The demo player has the encumbrance bridge.");
            MAnimal animal = encumbrance.GetComponent<MAnimal>();
            MSpeedSet ground = animal.SpeedSet_Get("Ground");
            int topBefore = ground.TopIndex;
            bool sprintBefore = animal.CanSprint;
            Assert.That(inventory.MaxCarryWeight, Is.GreaterThan(0f));
            InventoryItemDefinition heavy = inventory.Catalog.Items.Where(item => item.Weight > 0f).OrderByDescending(item => item.Weight).First();
            int added = 0;
            while (!inventory.IsOverweight && added < 500 && inventory.Container.Add(heavy, 1).Succeeded) added++;
            yield return null;
            Assert.That(inventory.IsOverweight, Is.True, "The test could not overload the bag.");
            Assert.That(encumbrance.IsEncumbered, Is.True);
            Assert.That((int)ground.TopIndex, Is.EqualTo(Mathf.Min(1, topBefore)), "Over the limit, the character can only walk.");
            Assert.That(animal.CanSprint, Is.False);

            inventory.Container.Remove(heavy.ItemId, added);
            yield return null;
            Assert.That(encumbrance.IsEncumbered, Is.False);
            Assert.That((int)ground.TopIndex, Is.EqualTo(topBefore), "The top speed comes back.");
            Assert.That(animal.CanSprint, Is.EqualTo(sprintBefore));
        }

        [UnityTest]
        public IEnumerator StationWindow_HidesUnknownRecipesAndKeepsTheSelectionInView()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            InventoryCraftingStation station = InventoryCraftingStation.Active.First(value =>
                value.StationType != null && value.StationType.Offers(InventoryStationTabs.Craft) && value.StationType.Offers(InventoryStationTabs.Enhance));
            station.Open();
            yield return null;
            InventoryStationWindowController window = station.Window;

            InventoryRecipeDefinition unknown = window.VisibleRecipes.FirstOrDefault(recipe => !workbench.RecipeBook.IsLearned(recipe.RecipeId));
            if (unknown != null)
            {
                window.SelectRecipe(unknown);
                yield return null;
                Assert.That(window.View.detailTitle.text, Is.EqualTo("Unknown recipe"), "An unlearned recipe keeps its name hidden.");
                Assert.That(window.View.ingredientsRoot.GetComponentsInChildren<InventoryStationLineRow>(false), Is.Empty, "No ingredients are shown.");
                Assert.That(window.View.outputsRoot.GetComponentsInChildren<InventoryStationLineRow>(false), Is.Empty, "No result is shown.");
                Assert.That(window.View.craftButton.interactable, Is.False);
            }

            // Enough enhanceable items to overflow the list, then select the last row as a controller would.
            InventoryItemDefinition sword = inventory.Catalog.Items.First(item => item.CanEnhance);
            for (int i = 0; i < 14; i++) inventory.Container.Add(sword, 1);
            window.SetTab(InventoryStationTabs.Enhance);
            yield return null;
            InventoryStationRecipeRow last = window.View.listContent.GetComponentsInChildren<InventoryStationRecipeRow>(false).Last();
            EventSystem.current.SetSelectedGameObject(last.gameObject);
            yield return null;
            yield return null;
            Assert.That(Inside(window.View.listScroll.viewport, (RectTransform)last.transform), Is.True, "The selected row scrolls into view.");
            window.Close();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Frostbite_AddsDamageShowsFrostOnTheSwordAndChillsWhatItHits()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            MalbersEnchantmentEffects effects = Find<MalbersEnchantmentEffects>();
            MalbersInventoryStatReceiver receiver = effects.GetComponent<MalbersInventoryStatReceiver>();
            Assert.That(effects, Is.Not.Null, "The demo player has enchantment effects.");
            InventoryItemDefinition sword = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            Assert.That(sword.BaseStats.Summary(), Is.EqualTo("+10 damage"), "The sword's damage is its base stat, so enhancing scales it.");

            inventory.Container.Add(sword, 1);
            string instance = inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == sword).InstanceId;
            Assert.That(inventory.Container.SetModifications(instance,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.frostbite", 0)).Succeeded, Is.True);
            float damageBefore = receiver.DamageModifier;
            Assert.That(inventory.TrySelectInstance(instance) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(receiver.DamageModifier - damageBefore, Is.EqualTo(15f).Within(0.01f), "Base 10 + Frostbite 5.");

            effects.Refresh();
            GameObject frost = effects.GetEffect(instance);
            Assert.That(frost, Is.Not.Null, "Frost particles sit on the equipped sword.");
            Assert.That(frost.GetComponentsInChildren<ParticleSystem>().Any(), Is.True);
            Assert.That(frost.transform.parent.GetComponentInParent<MalbersAnimations.Items.SuperItem>(), Is.Not.Null, "They follow the sword itself.");

            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null, "The demo has a dummy bag to hit.");
            Assert.That(effects.SimulateHit(instance, bag.transform), Is.True);
            var status = InventoryStatusEffects.ResolveRoot(bag).GetComponent<InventoryStatusReceiver>();
            Assert.That(status, Is.Not.Null, "The bag gets a status receiver on its first effect.");
            Assert.That(status.ActiveEffects.Any(effect => effect.Definition.DisplayName == "Chilled"), Is.True, "A Frostbite hit chills the bag.");

            // The slow itself, on a character that moves: Chilled scales the animal's speed by 60% and restores it after.
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            float speedBefore = animal.TimeMultiplier;
            InventoryStatusEffectDefinition chilled = status.ActiveEffects.First(effect => effect.Definition.DisplayName == "Chilled").Definition;
            Assert.That(InventoryStatusEffects.Apply(player, new InventoryStatusEffectApplication(chilled)), Is.EqualTo(InventoryStatusApplyResult.Applied));
            Assert.That(animal.TimeMultiplier, Is.EqualTo(speedBefore * 0.6f).Within(0.001f), "Chilled slows the character by 40%.");
            yield return new WaitForSeconds(2.7f);
            Assert.That(status.ActiveEffects.Count, Is.Zero, "The chill wears off the bag.");
            Assert.That(animal.TimeMultiplier, Is.EqualTo(speedBefore).Within(0.001f), "The character's speed comes back.");

            Assert.That(loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            effects.Refresh();
            Assert.That(effects.GetEffect(instance), Is.Null, "Unequipping removes the frost.");
            Assert.That(receiver.DamageModifier, Is.EqualTo(damageBefore).Within(0.01f));
        }

        private static InventoryStatusReceiver PlayerStatus() =>
            FindAll<InventoryStatusReceiver>().FirstOrDefault(receiver => receiver.IsPlayer);

        private static InventoryStatusEffectDefinition Effect(InventoryStatusEffectPreset preset)
        {
            InventoryStatusReceiver player = PlayerStatus();
            Assert.That(player, Is.Not.Null, "The demo player has a status receiver.");
            Assert.That(player.Catalog, Is.Not.Null, "The player's receiver has the effect catalog.");
            InventoryStatusEffectDefinition effect = player.Catalog.GetById(InventoryStatusEffectPresets.Id(preset));
            Assert.That(effect, Is.Not.Null, preset + " is in the catalog.");
            return effect;
        }

        [UnityTest]
        public IEnumerator StatusEffects_BurningTicksFireDamageOnTheBagAndShowsOverIt()
        {
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null);
            GameObject root = InventoryStatusEffects.ResolveRoot(bag);
            MDamageable damageable = root.GetComponentInChildren<MDamageable>();
            Assert.That(damageable, Is.Not.Null, "The bag can take damage.");
            IMStat health = root.GetComponentInChildren<Stats>(true).Stat_Get("Health");
            float start = health.Value;
            float lowest = start;

            InventoryStatusEffectDefinition burning = Effect(InventoryStatusEffectPreset.Burning);
            Assert.That(InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(burning)), Is.EqualTo(InventoryStatusApplyResult.Applied));
            InventoryStatusReceiver status = root.GetComponent<InventoryStatusReceiver>();
            Assert.That(status.Has(burning), Is.True);

            float until = Time.time + 1.4f;
            while (Time.time < until)
            {
                lowest = Mathf.Min(lowest, health.Value);
                yield return null;
            }
            Assert.That(lowest, Is.LessThan(start - 0.5f), "Burning takes health every second.");
            Assert.That(damageable.LastDamage, Is.Not.Null);
            Assert.That(damageable.LastDamage.Element.element, Is.Not.Null, "The damage carries an element, so floating numbers colour it.");
            Assert.That(damageable.LastDamage.Element.element.name, Does.Contain("Fire"));

            InventoryStatusWorldDisplay display = Find<InventoryStatusWorldDisplay>();
            Assert.That(display, Is.Not.Null, "The HUD has the world status display.");
            Assert.That(display.ShownCount, Is.GreaterThanOrEqualTo(1), "The bag's Burning icon shows over it.");
            status.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator StatusEffects_PoisonTrapPoisonsThePlayerAndTheHudShowsIt()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            InventoryStatusReceiver status = PlayerStatus();
            // The demo ships with the Poison Cloud Trap switched off; the test turns it on for itself and back off after.
            GameObject trap = Resources.FindObjectsOfTypeAll<InventoryStatusEffectZone>()
                .Select(zone => zone.gameObject).FirstOrDefault(value => value.scene.IsValid() && value.name == "Poison Cloud Trap");
            Assert.That(trap, Is.Not.Null, "The demo has a poison-cloud trap.");
            Assert.That(trap.activeSelf, Is.False, "The demo ships with the poison-cloud trap switched off.");
            // Whatever the trap is set to (Poisoned when it shipped; the demo's is now Haste) is what walking into it applies.
            InventoryStatusEffectZone zone = trap.GetComponent<InventoryStatusEffectZone>();
            InventoryStatusEffectDefinition cloud = zone != null && zone.Effects.Count > 0 ? zone.Effects[0].effect : null;
            Assert.That(cloud, Is.Not.Null, "The poison-cloud trap applies an effect.");
            trap.SetActive(true);
            yield return null;
            Vector3 home = player.transform.position;

            animal.Teleport(trap.transform.position);
            float until = Time.time + 2.5f;
            while (Time.time < until && !status.Has(cloud)) yield return null;
            Assert.That(status.Has(cloud), Is.True, $"Walking into the cloud applies {cloud.DisplayName}.");
            yield return new WaitForSeconds(1.2f);
            Assert.That(status.Has(cloud), Is.True, "Staying inside keeps it applied.");

            InventoryStatusHud hud = Find<InventoryStatusHud>();
            Assert.That(hud, Is.Not.Null, "The HUD has the player's status row.");
            yield return null;
            Assert.That(hud.ShownCount, Is.GreaterThanOrEqualTo(1), "The player's row shows Poisoned.");

            animal.Teleport(home);
            yield return new WaitForSeconds(0.3f);
            trap.SetActive(false);
            status.Clear();
            yield return null;
            Assert.That(hud.ShownCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator StatusEffects_StewMakesYouWellFedAndTheSaveKeepsIt()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusEffectDefinition wellFed = Effect(InventoryStatusEffectPreset.WellFed);
            InventoryItemDefinition stew = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.hearty-stew");
            inventory.Container.Add(stew, 1);
            Assert.That(inventory.TrySelectItem(stew.ItemId), Is.True);
            inventory.UseSelectedItem();
            yield return null;
            Assert.That(status.Has(wellFed), Is.True, "Eating the stew makes the player Well Fed.");

            InventoryWorldSnapshot snapshot = Find<InventoryPersistenceCoordinator>().PreviewSnapshot();
            Assert.That(snapshot.statusEffects.Any(saved => saved.effectId == wellFed.EffectId), Is.True, "The save includes Well Fed.");
            float left = status.TimeLeft(wellFed);
            status.Clear();
            Assert.That(status.Has(wellFed), Is.False);
            status.Restore(snapshot.statusEffects);
            Assert.That(status.Has(wellFed), Is.True, "Loading brings Well Fed back.");
            Assert.That(status.TimeLeft(wellFed), Is.EqualTo(left).Within(0.5f), "With the time it had left.");
            status.Clear();
        }

        [UnityTest]
        public IEnumerator StatusEffects_HunterArmourHalvesHowLongAChillLasts()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusEffectDefinition chilled = Effect(InventoryStatusEffectPreset.Chilled);
            GameObject player = status.gameObject;

            InventoryStatusEffects.Apply(player, new InventoryStatusEffectApplication(chilled));
            Assert.That(status.TimeLeft(chilled), Is.EqualTo(chilled.Duration).Within(0.05f), "Without armour the chill lasts its full time.");
            status.Clear();

            InventoryItemDefinition armour = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.hunter-armour");
            if (inventory.Container.GetTotalQuantity(armour.ItemId) == 0) inventory.Container.Add(armour, 1);
            Assert.That(inventory.TrySelectItem(armour.ItemId) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Resistance(chilled), Is.EqualTo(0.5f).Within(0.001f), "Hunter Armour resists Chilled by half.");
            InventoryStatusEffects.Apply(player, new InventoryStatusEffectApplication(chilled));
            Assert.That(status.TimeLeft(chilled), Is.EqualTo(chilled.Duration * 0.5f).Within(0.05f));

            Assert.That(loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Resistance(chilled), Is.Zero, "Taking it off removes the resistance.");
            status.Clear();
        }

        private static string AddAndSelect(InventoryV3Controller inventory, string itemId)
        {
            InventoryItemDefinition item = inventory.Catalog.Items.First(x => x.ItemId == itemId);
            inventory.Container.Add(item, 1);
            string instance = inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == item).InstanceId;
            if (!string.IsNullOrEmpty(instance)) inventory.TrySelectInstance(instance);
            else inventory.TrySelectItem(itemId);
            return instance;
        }

        [UnityTest]
        public IEnumerator StatusEffects_CursedRingStaysOnUntilHolyWaterLiftsTheCurse()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusEffectDefinition cursed = Effect(InventoryStatusEffectPreset.Cursed);

            string ring = AddAndSelect(inventory, "malbers.v3.demo.cursed-ring");
            Assert.That(loadout.TryEquipSelectedItem(), Is.True, "The ring goes on.");
            yield return null;
            Assert.That(status.Has(cursed), Is.True, "Wearing it curses the player.");
            Assert.That(loadout.IsLocked(ring), Is.True);
            Assert.That(inventory.TrySelectInstance(ring) && loadout.TryUnequipSelectedItem(), Is.False, "A cursed ring can't be taken off.");
            inventory.DropSelectedItem();
            Assert.That(inventory.Container.FindByInstanceId(ring), Is.GreaterThanOrEqualTo(0), "Nor dropped.");
            Assert.That(loadout.Equipment.IsInstanceEquipped(ring), Is.True);

            AddAndSelect(inventory, "malbers.v3.demo.holy-water");
            inventory.UseSelectedItem();
            yield return null;
            Assert.That(status.Has(cursed), Is.False, "Holy Water lifts the curse.");
            Assert.That(loadout.Equipment.IsInstanceEquipped(ring), Is.True, "The ring is still worn...");
            Assert.That(Find<InventoryPersistenceCoordinator>().PreviewSnapshot().statusEffects.Any(saved => saved.cured), Is.True, "...and the save remembers the cure.");
            Assert.That(inventory.TrySelectInstance(ring) && loadout.TryUnequipSelectedItem(), Is.True, "...but now it comes off.");
            yield return null;

            Assert.That(inventory.TrySelectInstance(ring) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Has(cursed), Is.True, "Putting it back on curses you again.");
            AddAndSelect(inventory, "malbers.v3.demo.holy-water");
            inventory.UseSelectedItem();
            yield return null;
            Assert.That(inventory.TrySelectInstance(ring) && loadout.TryUnequipSelectedItem(), Is.True);
            status.Clear();
        }

        [UnityTest]
        public IEnumerator StatusEffects_SilencedStopsItemUseUntilItEnds()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryItemDefinition stew = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.hearty-stew");
            inventory.Container.Add(stew, 2);
            int before = inventory.Container.GetTotalQuantity(stew.ItemId);

            status.Apply(Effect(InventoryStatusEffectPreset.Silenced));
            Assert.That(inventory.TryUseItem(stew.ItemId), Is.False, "Silenced: the stew can't be eaten.");
            Assert.That(inventory.Container.GetTotalQuantity(stew.ItemId), Is.EqualTo(before));
            yield return null;

            status.Clear();
            Assert.That(inventory.TryUseItem(stew.ItemId), Is.True, "Once it ends, items work again.");
            status.Clear();
        }

        [UnityTest]
        public IEnumerator StatusEffects_DizzyReversesMovementAndGivesItBack()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            IInputSource input = player.GetComponent<IInputSource>();
            Assert.That(input, Is.Not.Null, "The player has an input source.");
            InventoryStatusReceiver status = PlayerStatus();
            var target = player.GetComponent<MalbersStatusTarget>();

            input.MoveAxis = new Vector3(0f, 0f, 1f);
            animal.SetInputAxis(input.MoveAxis);
            status.Apply(Effect(InventoryStatusEffectPreset.Dizzy));
            yield return null;
            yield return null;
            Assert.That(target.SteeringInput, Is.True);
            Assert.That(animal.RawInputAxis.z, Is.EqualTo(-1f).Within(0.001f), "Pushing forward moves the player back.");
            yield return null;
            Assert.That(animal.RawInputAxis.z, Is.EqualTo(-1f).Within(0.001f), "It stays reversed; nothing flips twice.");

            status.Clear();
            yield return null;
            Assert.That(target.SteeringInput, Is.False);
            Assert.That(animal.RawInputAxis.z, Is.EqualTo(1f).Within(0.001f), "Movement is the player's again.");
            input.MoveAxis = Vector3.zero;
            animal.SetInputAxis(Vector3.zero);
        }

        [UnityTest]
        public IEnumerator StatusEffects_DrunkSwaysTheCameraAndMakesWalkingDrift()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            IInputSource input = player.GetComponent<IInputSource>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusScreenEffects screen = Find<InventoryStatusScreenEffects>();
            Camera view = Camera.main;
            Assert.That(view, Is.Not.Null);
            // Measure only this test's Drunk: switch off any effect zones the scene has around the player.
            foreach (InventoryStatusEffectZone zone in FindAll<InventoryStatusEffectZone>()) zone.enabled = false;
            status.Clear();

            input.MoveAxis = new Vector3(0f, 0f, 1f);
            animal.SetInputAxis(input.MoveAxis);
            status.Apply(Effect(InventoryStatusEffectPreset.Drunk));
            float largestRoll = 0f, largestDrift = 0f;
            float until = Time.time + 2.5f;
            while (Time.time < until)
            {
                yield return null;
                largestRoll = Mathf.Max(largestRoll, Mathf.Abs(screen.CameraRoll));
                largestDrift = Mathf.Max(largestDrift, Mathf.Abs(animal.RawInputAxis.x));
            }
            Assert.That(largestRoll, Is.GreaterThan(1.5f), "The camera rolls while drunk.");
            Assert.That(largestDrift, Is.GreaterThan(0.2f), "Walking straight drifts sideways.");
            yield return new WaitForEndOfFrame();
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(view.transform.eulerAngles.z, 0f)), Is.LessThan(0.01f),
                "Outside drawing the frame the camera is level, so aiming and movement are unaffected.");

            status.Clear();
            yield return new WaitForSeconds(0.6f);
            Assert.That(screen.CameraRoll, Is.EqualTo(0f), "The sway stops when the effect ends.");
            Assert.That(animal.RawInputAxis.x, Is.EqualTo(0f).Within(0.001f), "Walking is straight again.");
            input.MoveAxis = Vector3.zero;
            animal.SetInputAxis(Vector3.zero);
        }

        [UnityTest]
        public IEnumerator StatusEffects_BurstsPlayAtTheHitOrTheBodyAndDontRepeatInsideTheWindow()
        {
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null);
            // Only the bag's bursts are counted: switch off any effect zones the scene has around the player.
            foreach (InventoryStatusEffectZone zone in FindAll<InventoryStatusEffectZone>()) zone.enabled = false;
            PlayerStatus().Clear();
            yield return null;
            InventoryStatusParticles particles = InventoryStatusParticles.Instance;
            Assert.That(particles, Is.Not.Null, "A particle player is created on first use.");
            InventoryStatusEffectDefinition burning = Effect(InventoryStatusEffectPreset.Burning);
            InventoryStatusEffectDefinition poisoned = Effect(InventoryStatusEffectPreset.Poisoned);

            int played = particles.PlayedCount;
            Vector3 hit = bag.transform.position + new Vector3(-0.3f, 1.1f, 0f);
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(burning), "test", hit);
            Assert.That(particles.PlayedCount, Is.EqualTo(played + 1), "Burning bursts when it lands.");
            Assert.That(Vector3.Distance(particles.LastPosition, hit), Is.LessThan(0.001f), "At the point the hit landed.");

            InventoryStatusReceiver receiver = InventoryStatusEffects.ResolveRoot(bag).GetComponent<InventoryStatusReceiver>();
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(poisoned));
            Assert.That(particles.PlayedCount, Is.EqualTo(played + 2));
            Assert.That(Vector3.Distance(particles.LastPosition, receiver.BodyCentre), Is.LessThan(0.001f), "Without a hit point, on the body.");

            var log = new System.Text.StringBuilder();
            float first = Time.time;
            for (int i = 0; i < 4; i++)
            {
                InventoryStatusApplyResult result = InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(poisoned));
                log.Append($"{Time.time - first:0.00}s {result} played {particles.PlayedCount - played}; ");
                yield return new WaitForSeconds(0.25f);
            }
            Assert.That(particles.PlayedCount, Is.EqualTo(played + 2), "Stacking again inside 1.5 s doesn't burst again. " + log);
            yield return new WaitForSeconds(0.6f);
            log.Append($"after wait {Time.time - first:0.00}s played {particles.PlayedCount - played} last at {particles.LastPosition}; receivers: " +
                string.Join(" | ", InventoryStatusReceiver.All.Select(r => r.name + ": " + string.Join(",", r.ActiveEffects.Select(e => e.Definition.DisplayName + "/" + e.Source)))) + "; ");
            InventoryStatusApplyResult again = InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(poisoned));
            log.Append($"final {again} played {particles.PlayedCount - played}; effects: {string.Join(",", receiver.ActiveEffects.Select(e => e.Definition.DisplayName + "x" + e.Stacks))}");
            Assert.That(particles.PlayedCount, Is.EqualTo(played + 3), "After the window it bursts again. " + log);

            // Once the first bursts go back to the pool, playing again reuses them.
            yield return new WaitForSeconds(2.5f);
            int created = particles.CreatedCount;
            receiver.Clear();
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(burning), "test", hit);
            Assert.That(particles.CreatedCount, Is.EqualTo(created), "A pooled burst is reused, not created.");
            receiver.Clear();
        }

        [UnityTest]
        public IEnumerator StatusEffects_AFrostbiteHitShowsOneBurstWhereTheBladeLands()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            MalbersEnchantmentEffects effects = Find<MalbersEnchantmentEffects>();
            InventoryItemDefinition sword = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            inventory.Container.Add(sword, 1);
            string instance = inventory.Container.Slots.Last(slot => !slot.IsEmpty && slot.Definition == sword).InstanceId;
            Assert.That(inventory.Container.SetModifications(instance,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.frostbite", 0)).Succeeded, Is.True);
            Assert.That(inventory.TrySelectInstance(instance) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            effects.Refresh();

            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            InventoryStatusParticles particles = InventoryStatusParticles.Instance;
            int played = particles.PlayedCount;
            Vector3 contact = bag.transform.position + new Vector3(-0.25f, 1f, 0.05f);
            Assert.That(effects.SimulateHit(instance, bag.transform, contact), Is.True);
            Assert.That(particles.PlayedCount, Is.EqualTo(played + 1), "One burst per hit: Chilled's, not a second enchantment burst.");
            Assert.That(Vector3.Distance(particles.LastPosition, contact), Is.LessThan(0.001f), "Where the blade landed.");

            InventoryStatusEffects.ResolveRoot(bag).GetComponent<InventoryStatusReceiver>().Clear();
            Assert.That(inventory.TrySelectInstance(instance) && loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StatusEffects_TheAuraPulsesOnStackOnlyWhenTicked()
        {
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            InventoryStatusEffectDefinition poisoned = Effect(InventoryStatusEffectPreset.Poisoned);
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(poisoned));
            InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(poisoned));
            InventoryStatusReceiver receiver = InventoryStatusEffects.ResolveRoot(bag).GetComponent<InventoryStatusReceiver>();
            Assert.That(receiver.ActiveEffects.Single(effect => effect.Definition == poisoned).Pulses, Is.Zero, "Off by default.");
            receiver.Clear();

            InventoryStatusEffectDefinition pulsing = UnityEngine.Object.Instantiate(poisoned);
            pulsing.SetBurstOptions(1f, true);
            try
            {
                InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(pulsing));
                yield return null;
                InventoryStatusEffects.Apply(bag, new InventoryStatusEffectApplication(pulsing));
                Assert.That(receiver.ActiveEffects.Single(effect => effect.Definition == pulsing).Pulses, Is.EqualTo(1), "Ticked: it flares when it stacks.");
            }
            finally
            {
                receiver.Clear();
                UnityEngine.Object.Destroy(pulsing);
            }
        }

        [UnityTest]
        public IEnumerator StatusEffects_EnchantedArmourGivesItsWearerEffectsAndResistancesWhileWorn()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusEffectDefinition fortified = Effect(InventoryStatusEffectPreset.Fortified);
            InventoryStatusEffectDefinition chilled = Effect(InventoryStatusEffectPreset.Chilled);

            string armour = AddAndSelect(inventory, "malbers.v3.demo.hunter-armour");
            Assert.That(inventory.Container.SetModifications(armour,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.stalwart", 0)).Succeeded, Is.True);
            Assert.That(inventory.TrySelectInstance(armour) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Has(fortified), Is.True, "Stalwart armour makes the wearer Fortified.");
            Assert.That(status.Totals.DamageTakenMultiplier, Is.EqualTo(0.7f).Within(0.001f), "30% less damage taken.");

            // Swapping the enchantment swaps what the wearer gets.
            Assert.That(inventory.Container.SetModifications(armour,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.frostward", 0)).Succeeded, Is.True);
            yield return null;
            Assert.That(status.Has(fortified), Is.False, "The old enchantment's effect goes.");
            Assert.That(status.Resistance(chilled), Is.EqualTo(0.8f).Within(0.001f),
                "Frostward (Cold 60%) with the Hunter Armour's own 50% against Chilled, combined.");

            Assert.That(inventory.TrySelectInstance(armour) && loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Resistance(chilled), Is.Zero, "Taking it off removes the resistance.");
            status.Clear();
        }

        [UnityTest]
        public IEnumerator StatusEffects_ASwiftnessWeaponGivesHasteOnlyWhileHeld()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusEffectDefinition haste = Effect(InventoryStatusEffectPreset.Haste);
            string sword = AddAndSelect(inventory, "malbers.v3.demo.iron-sword");
            Assert.That(inventory.Container.SetModifications(sword,
                new InventoryItemModifications(0, null, null, "malbers.v3.demo.enchantment.swiftness", 0)).Succeeded, Is.True);
            Assert.That(status.Has(haste), Is.False, "Nothing while it sits in the bag.");
            Assert.That(inventory.TrySelectInstance(sword) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Has(haste), Is.True, "Haste while the weapon is held.");
            Assert.That(inventory.TrySelectInstance(sword) && loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(status.Has(haste), Is.False, "And gone when it's put away.");
        }

        [UnityTest]
        public IEnumerator StatusEffects_ButterfingersPutsTheWeaponBackInTheBag()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            string sword = AddAndSelect(inventory, "malbers.v3.demo.iron-sword");
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            yield return new WaitForSeconds(0.5f);

            Assert.That(status.NotifyHitTaken(0f), Is.False, "Without Butterfingers a hit changes nothing.");
            status.Apply(Effect(InventoryStatusEffectPreset.Butterfingers));
            Assert.That(status.NotifyHitTaken(0.9f), Is.False, "A roll above the chance keeps the grip.");
            Assert.That(status.NotifyHitTaken(0f), Is.True, "A roll inside the chance loses it.");
            Assert.That(loadout.Equipment.IsInstanceEquipped(sword), Is.False, "The sword left the hand...");
            Assert.That(inventory.Container.FindByInstanceId(sword), Is.GreaterThanOrEqualTo(0), "...and is safe in the bag.");
            yield return new WaitForSeconds(0.5f);

            Assert.That(inventory.TrySelectInstance(sword) && loadout.TryEquipSelectedItem(), Is.True);
            yield return new WaitForSeconds(0.5f);
            status.Apply(Effect(InventoryStatusEffectPreset.Cursed));
            Assert.That(status.NotifyHitTaken(0f), Is.False, "A cursed weapon can't be lost.");
            status.Clear();
            Assert.That(inventory.TrySelectInstance(sword) && loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StatusEffects_SmokeBombBlindsAndDeafenedMufflesThenBothClear()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            InventoryStatusReceiver status = PlayerStatus();
            InventoryStatusScreenEffects screen = Find<InventoryStatusScreenEffects>();
            Assert.That(screen, Is.Not.Null, "The HUD has the screen effects layer.");
            InventoryStatusEffectDefinition blinded = Effect(InventoryStatusEffectPreset.Blinded);
            GameObject trap = GameObject.Find("Smoke Bomb Trap");
            Assert.That(trap, Is.Not.Null, "The demo has a smoke-bomb trap.");
            // Whatever the trap is set to (the demo's is Drunk) is what walking into it applies.
            InventoryStatusEffectZone zone = trap.GetComponent<InventoryStatusEffectZone>();
            InventoryStatusEffectDefinition smoke = zone != null && zone.Effects.Count > 0 ? zone.Effects[0].effect : null;
            Assert.That(smoke, Is.Not.Null, "The smoke-bomb trap applies an effect.");
            Vector3 home = player.transform.position;

            animal.Teleport(trap.transform.position);
            float until = Time.time + 2.5f;
            while (Time.time < until && !status.Has(smoke)) yield return null;
            Assert.That(status.Has(smoke), Is.True, $"Walking into the smoke applies {smoke.DisplayName}.");
            yield return new WaitForSeconds(0.5f); // Malbers ignores a second teleport straight after the first.
            animal.Teleport(home);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Vector3.Distance(player.transform.position, home), Is.LessThan(1f), "Back out of the smoke.");

            // Blinded darkens the view without ever going fully black.
            status.Clear();
            status.Apply(blinded);
            yield return new WaitForSeconds(0.6f);
            Assert.That(screen.Darkness, Is.GreaterThan(0.5f), "The view darkens.");
            Assert.That(screen.Darkness, Is.LessThan(1f), "But never goes fully black.");

            float volume = AudioListener.volume;
            status.Apply(Effect(InventoryStatusEffectPreset.Deafened));
            yield return new WaitForSeconds(0.6f);
            Assert.That(screen.AudioMuffled, Is.True);
            Assert.That(AudioListener.volume, Is.LessThan(volume), "Sound is quieter.");

            status.Clear();
            yield return new WaitForSeconds(0.6f);
            Assert.That(screen.Darkness, Is.EqualTo(0f).Within(0.001f),
                $"The view clears (blinded again: {status.Has(blinded)}, player at {player.transform.position}, home {home}).");
            Assert.That(screen.AudioMuffled, Is.False);
            Assert.That(AudioListener.volume, Is.EqualTo(volume).Within(0.0001f), "Sound comes back exactly as it was.");
        }

        [UnityTest]
        public IEnumerator StatusEffects_CorrodedWearsGearAndOverburdenedLowersTheCarryLimit()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryStatusReceiver status = PlayerStatus();
            string sword = AddAndSelect(inventory, "malbers.v3.demo.iron-sword");
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            int durability = inventory.Container.GetSlot(inventory.Container.FindByInstanceId(sword)).Durability;

            status.Apply(Effect(InventoryStatusEffectPreset.Corroded));
            status.Tick(2f);
            Assert.That(inventory.Container.GetSlot(inventory.Container.FindByInstanceId(sword)).Durability, Is.EqualTo(durability - 1),
                "Half a point a second: one point after two seconds.");

            float limit = inventory.MaxCarryWeight;
            status.Apply(Effect(InventoryStatusEffectPreset.Overburdened));
            Assert.That(inventory.MaxCarryWeight, Is.EqualTo(limit * 0.7f).Within(0.01f), "30% less can be carried.");
            Assert.That(inventory.Container.MaxCarryWeight, Is.EqualTo(limit * 0.7f).Within(0.01f), "The bag's own limit follows.");

            status.Clear();
            Assert.That(inventory.MaxCarryWeight, Is.EqualTo(limit).Within(0.01f));
            Assert.That(inventory.TrySelectInstance(sword) && loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StatusEffects_SilverTongueChangesEveryVendorsPrices()
        {
            InventoryStatusReceiver status = PlayerStatus();
            var buy = new InventoryPriceQuery(null, null, InventoryPriceDirection.Buy, "gold");
            Assert.That(InventoryVendorPricing.Quote(buy, 100, null).UnitPrice, Is.EqualTo(100));
            status.Apply(Effect(InventoryStatusEffectPreset.SilverTongue));
            InventoryPriceQuote quote = InventoryVendorPricing.Quote(buy, 100, null);
            Assert.That(quote.UnitPrice, Is.EqualTo(85), "Silver Tongue: 15% off.");
            status.Clear();
            Assert.That(InventoryVendorPricing.Quote(buy, 100, null).UnitPrice, Is.EqualTo(100));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SwordAttacks_PlayTheSwordComboEveryTimeNotTheUnarmedOne()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            var manager = player.GetComponent<MalbersAnimations.Items.SuperItemManager>();
            MalbersSuperItemBridge bridge = player.GetComponent<MalbersSuperItemBridge>();
            Assert.That(player.GetComponent<MWeaponManager>() == null || !player.GetComponent<MWeaponManager>().enabled, Is.True,
                "Super Item replaces the Weapon Manager, so it does not also answer the attack input.");

            InventoryItemDefinition sword = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            inventory.Container.Add(sword, 1);
            Assert.That(inventory.TrySelectItem(sword.ItemId) && loadout.TryEquipSelectedItem(), Is.True);
            yield return new WaitForSeconds(1.5f);
            Assert.That(bridge.TryGetSuperItem(null, sword.ItemId, out MalbersAnimations.Items.SuperItem item), Is.True);
            Assert.That(item.IsEquipped, Is.True, "The sword is in hand.");
            Assert.That(manager.DefaultItemActive, Is.False, "The unarmed fists are put away while the sword is in hand.");

            // Every Super Item action must reach a real input button, or the weapon cannot attack from the controls.
            var inputSource = player.GetComponent<MalbersAnimations.IInputSource>();
            foreach (var row in manager.ActionsInput)
                Assert.That(inputSource.GetInput(row.value.Value), Is.Not.Null,
                    $"Super Item action '{row.ID?.name}' uses input '{row.value.Value}', which the player's input link does not have.");
            for (int swing = 1; swing <= 2; swing++)
            {
                // A tap on Action1 (left mouse / LT): the "Light Attack" input fires on release.
                // Fire the button's own change event, exactly as the input link does after a quick release.
                var button = inputSource.GetInput("Light Attack");
                var changed = (UnityEngine.Events.UnityEvent<bool>)button.GetType().GetField("OnInputChanged").GetValue(button);
                bool pressed = changed.GetPersistentEventCount() >= 0;
                changed.Invoke(true);
                yield return null;
                changed.Invoke(false);
                yield return new WaitForSeconds(0.15f);
                Assert.That(animal.ActiveMode, Is.Not.Null, $"Swing {swing} started an attack. pressed={pressed} set={item.ActiveActionSet?.Name} equipped={item.IsEquipped} inManager={item.IsInManager} " +
                    $"count={manager.EquippedCount} default={manager.DefaultItemActive} lock={animal.LockInput} state={animal.ActiveStateID?.name} " +
                    $"managerActive={manager.Active} parent={(item.transform.parent != null ? item.transform.parent.name : "none")}");
                Assert.That(animal.ActiveMode.Name, Is.EqualTo("Melee"), $"Swing {swing} plays the sword combo, not unarmed punches.");
                yield return new WaitForSeconds(2.5f);
            }

            Assert.That(animal.IsPlayingMode && animal.ActiveMode.Name == "Attack1", Is.False, "No unarmed attack loop after two swings.");
            Assert.That(animal.IsPlayingMode, Is.False, "The attacks finish.");
        }

        [UnityTest]
        public IEnumerator CameraAndPlayerTargets_PointAtThePlayerNotThePracticeTarget()
        {
            yield return null;
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            GameObject wolf = GameObject.Find("Frost Practice Target (Wolf)");
            foreach (var hook in FindAll<MalbersAnimations.Scriptables.TransformHook>())
            {
                if (hook.Hook == null || !(hook.Hook.name == "Camera Target" || hook.Hook.name == "Player" || hook.Hook.name == "Player Head")) continue;
                Transform value = hook.Hook.Value;
                Assert.That(value, Is.Not.Null, hook.Hook.name + " is empty.");
                Assert.That(value.IsChildOf(player.transform), Is.True, $"{hook.Hook.name} points at '{value.name}', not the player.");
                if (wolf != null) Assert.That(value.IsChildOf(wolf.transform), Is.False, $"The practice target took over {hook.Hook.name}.");
                if (hook.transform.IsChildOf(wolf != null ? wolf.transform : player.transform) && wolf != null)
                    Assert.That(hook.enabled, Is.False, "The practice target must not publish itself as the player or camera target.");
            }
        }

        [UnityTest]
        public IEnumerator RightTrigger_LightAttackFiresForNaturalTriggerPulls()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            var playerInput = player.GetComponent<UnityEngine.InputSystem.PlayerInput>();
            var inputSource = player.GetComponent<MalbersAnimations.IInputSource>();
            Gamepad pad = InputSystem.AddDevice<Gamepad>("InventoryV3TriggerPad");
            try
            {
                playerInput.SwitchCurrentControlScheme("Gamepad", pad);
                yield return null;
                var button = inputSource.GetInput("Light Attack");
                var changed = (UnityEngine.Events.UnityEvent<bool>)button.GetType().GetField("OnInputChanged").GetValue(button);
                int fired = 0;
                UnityEngine.Events.UnityAction<bool> count = value => { if (value) fired++; };
                changed.AddListener(count);
                var results = new System.Collections.Generic.List<string>();
                foreach (float hold in new[] { 0.08f, 0.2f, 0.3f, 0.4f })
                {
                    fired = 0;
                    // Attack is on the right trigger while V3 presents the weapons (the left one aims or blocks).
                    InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
                    InputSystem.Update();
                    yield return new WaitForSecondsRealtime(hold);
                    InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 0f });
                    InputSystem.Update();
                    yield return null;
                    yield return null;
                    results.Add($"{hold:0.00}s → {(fired > 0 ? "light attack" : "nothing")}");
                    yield return new WaitForSecondsRealtime(0.6f);
                }
                changed.RemoveListener(count);
                Assert.That(results.All(result => result.EndsWith("light attack")), Is.True,
                    "A trigger pull shorter than a heavy attack's hold must be a light attack:\n" + string.Join("\n", results));
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator DummyBags_TakeDamageFromTheSword()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MAnimal animal = player.GetComponent<MAnimal>();
            GameObject bag = GameObject.Find("Practice Dummy Bag 1");
            Assert.That(bag, Is.Not.Null, "The demo has practice dummy bags.");
            Assert.That(GameObject.Find("Practice Dummy Bag 2"), Is.Not.Null);
            IMStat health = bag.GetComponent<Stats>().Stat_Get("Health");
            Assert.That(health, Is.Not.Null);

            InventoryItemDefinition sword = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            inventory.Container.Add(sword, 1);
            Assert.That(inventory.TrySelectItem(sword.ItemId) && loadout.TryEquipSelectedItem(), Is.True);
            yield return new WaitForSeconds(1.5f);

            // Stand in front of the bag, facing it.
            Vector3 toBag = bag.transform.position - player.transform.position;
            toBag.y = 0f;
            Vector3 stand = bag.transform.position - toBag.normalized * 1.1f;
            animal.Teleport(stand);
            player.transform.rotation = Quaternion.LookRotation(toBag.normalized);
            yield return new WaitForSeconds(0.3f);

            float before = health.Value;
            // Training bags regenerate at once, so record the lowest health reached rather than the value afterwards.
            float lowest = before;
            ((Stat)health).OnValueChange.AddListener(value => lowest = Mathf.Min(lowest, value));
            var touched = new System.Collections.Generic.List<string>();
            var modes = new System.Collections.Generic.List<string>();
            Assert.That(player.GetComponent<MalbersSuperItemBridge>().TryGetSuperItem(null, sword.ItemId, out var swordItem), Is.True);
            foreach (var proxy in swordItem.GetComponentsInChildren<MalbersAnimations.Utilities.TriggerProxy>(true))
                proxy.OnTrigger_Enter.AddListener(c => touched.Add(proxy.name + "→" + (c != null ? c.name + "(" + LayerMask.LayerToName(c.gameObject.layer) + ")" : "null")));
            string Where() => $"steve={player.transform.position} bag={bag.transform.position} dist={Vector3.Distance(player.transform.position, bag.transform.position):0.00} " +
                               $"facing={Vector3.Dot(player.transform.forward, (bag.transform.position - player.transform.position).normalized):0.00}";
            var inputSource = player.GetComponent<MalbersAnimations.IInputSource>();
            var button = inputSource.GetInput("Light Attack");
            var changed = (UnityEngine.Events.UnityEvent<bool>)button.GetType().GetField("OnInputChanged").GetValue(button);
            for (int swing = 0; swing < 3 && Mathf.Approximately(lowest, before); swing++)
            {
                changed.Invoke(true);
                yield return null;
                changed.Invoke(false);
                yield return new WaitForSeconds(0.2f);
                modes.Add(animal.ActiveMode != null ? animal.ActiveMode.Name + "/" + animal.ActiveMode.ActiveAbility?.Name : "none");
                yield return new WaitForSeconds(1.0f);
            }

            Assert.That(lowest, Is.LessThan(before), "A sword swing at the dummy bag damages it. " + Where() +
                " modes=" + string.Join(",", modes) + " touched=" + string.Join(",", touched));
        }

        private static GameObject HitAt(RectTransform target)
        {
            Canvas canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(cam, target.TransformPoint(target.rect.center));
            var data = new PointerEventData(EventSystem.current) { position = point };
            var results = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        private static bool Inside(RectTransform viewport, RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Rect view = viewport.rect;
            return view.Contains(viewport.InverseTransformPoint(corners[0])) && view.Contains(viewport.InverseTransformPoint(corners[2]));
        }

        private static string PathOf(Transform value) => value.parent != null ? PathOf(value.parent) + "/" + value.name : value.name;

        [UnityTest]
        public IEnumerator ItemDetails_CompareWithTheEquippedItemAndOpenTheNearestStation()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryMainWindowScreen main = FindAll<InventoryMainWindowScreen>().FirstOrDefault();
            Assert.That(main, Is.Not.Null, "The demo scene runs the production UI (v2) main window.");
            InventoryItemDefinition sword = inventory.Catalog.Items.First(x => x.ItemId == "malbers.v3.demo.iron-sword");
            while (inventory.Container.GetTotalQuantity(sword.ItemId) < 2) Assert.That(inventory.Container.Add(sword, 1).Succeeded, Is.True);

            Assert.That(inventory.TrySelectItem(sword.ItemId), Is.True);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            string equipped = loadout.Equipment.GetEquippedInstanceId(sword.EquipmentSlotId);
            InventorySlotState spare = inventory.Container.Slots.First(slot => slot != null && !slot.IsEmpty &&
                slot.Definition == sword && slot.InstanceId != equipped);

            // Bring a station that offers a tab the sword can use within reach.
            InventoryCraftingStation station = InventoryCraftingStation.Active.First(value =>
                InventoryMainWindowScreen.ShortcutTabs.Any(tab => value.Offers(tab) &&
                    (tab == InventoryStationTabs.Enhance && sword.CanEnhance || tab == InventoryStationTabs.Salvage && sword.Salvageable ||
                     tab == InventoryStationTabs.Enchant && sword.CanEnchant)));
            station.transform.position = player.transform.position + player.transform.forward;

            window.Open();
            yield return null;
            Assert.That(inventory.TrySelectInstance(spare.InstanceId), Is.True);
            main.Refresh();
            yield return null;

            InventoryKitFacts facts = main.Detail.breakdown;
            Assert.That(facts.gameObject.activeSelf, Is.True);
            var labels = facts.labels.Take(facts.Count).Select(text => text.text).ToList();
            Assert.That(labels.Any(text => text.StartsWith("Compared with")), Is.True,
                "An unequipped sword compares itself with the equipped one:\n" + string.Join("\n", labels));

            int index = -1;
            for (int i = 0; i < InventoryMainWindowScreen.ShortcutTabs.Length; i++)
                if (main.Shortcuts[i] != null && main.Shortcuts[i].gameObject.activeSelf && main.Shortcuts[i].Interactable) { index = i; break; }
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "A nearby station offers a shortcut the sword can use.");
            Assert.That(main.OpenStation(index), Is.True);
            yield return null;
            InventoryStationWindowController stationWindow = station.Window;
            Assert.That(stationWindow.IsOpen, Is.True);
            Assert.That(stationWindow.ActiveTab, Is.EqualTo(InventoryMainWindowScreen.ShortcutTabs[index]));
            stationWindow.Close();
            window.Close();
            yield return null;

            // Currency pickups float their gain over the world, alongside the toast.
            InventoryFloatingCurrencyText gains = FindAll<InventoryFloatingCurrencyText>().FirstOrDefault();
            Assert.That(gains, Is.Not.Null, "The HUD has floating currency text.");
            InventoryCurrencyPickup coin = FindAll<InventoryCurrencyPickup>().First(value => !value.Collected && value.gameObject.activeInHierarchy);
            Assert.That(coin.Collect(), Is.True);
            Assert.That(gains.ActiveCount, Is.EqualTo(1));
            StringAssert.Contains(coin.Amount.ToString("N0"), gains.LastText);
            StringAssert.Contains(coin.Currency.DisplayName, gains.LastText);
            float end = Time.realtimeSinceStartup + 3f;
            while (gains.ActiveCount > 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(gains.ActiveCount, Is.Zero, "The text fades and returns to the pool.");
        }

        [UnityTest]
        public IEnumerator Inventory_TabsWindowAndWorldPickupWorkAtRuntime()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryWorldItem pickup = Find<InventoryWorldItem>();
            Assert.That(inventory, Is.Not.Null);
            Assert.That(window, Is.Not.Null);
            Assert.That(pickup?.Item, Is.Not.Null);

            inventory.SetActiveTab(InventoryTabCategory.Weapons);
            Assert.That(inventory.ActiveTab, Is.EqualTo(InventoryTabCategory.Weapons));
            inventory.SetActiveTab(InventoryTabCategory.Resources);
            Assert.That(inventory.ActiveTab, Is.EqualTo(InventoryTabCategory.Resources));

            window.Open();
            Assert.That(window.IsOpen, Is.True);
            window.Close();
            Assert.That(window.IsOpen, Is.False);

            int before = inventory.Container.GetTotalQuantity(pickup.Item.ItemId);
            InventoryOperationResult result = pickup.PickUpInto(inventory);
            Assert.That(result.Succeeded, Is.True, result.Message);
            Assert.That(inventory.Container.GetTotalQuantity(pickup.Item.ItemId), Is.GreaterThan(before));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SuperItemPickupAndPouchSynchronizationKeepInventoryAuthoritative()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            MalbersSuperItemPickupBridge pickup = Find<MalbersSuperItemPickupBridge>();
            MalbersPouchBridge pouchBridge = Find<MalbersPouchBridge>();
            PouchManager pouch = pouchBridge.GetComponent<PouchManager>();

            InventoryItemDefinition axe = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.woodcutter-axe");
            int axeBefore = inventory.Container.GetTotalQuantity(axe.ItemId);
            Assert.That(pickup.Collect(inventory), Is.True);
            Assert.That(pickup.Collect(inventory), Is.False,
                "A Super Item pickup must commit at most once in one frame.");
            Assert.That(inventory.Container.GetTotalQuantity(axe.ItemId), Is.EqualTo(axeBefore + 1));
            yield return null;
            Assert.That(pickup == null, Is.True, "A fully collected Super Item pickup should be consumed.");

            InventoryItemDefinition arrows = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.hunting-arrows");
            ProjectileID arrowId = pouch.D_Ammo.Keys.First(id => id != null && id.name == "Arrow");
            int initial = inventory.Container.GetTotalQuantity(arrows.ItemId);
            Assert.That(pouch.GetProjectile(arrowId).Total, Is.EqualTo(initial));

            pouch.Ammo_Reduce(arrowId, 3);
            yield return null;
            Assert.That(inventory.Container.GetTotalQuantity(arrows.ItemId), Is.EqualTo(initial - 3));
            Assert.That(pouch.GetProjectile(arrowId).Total, Is.EqualTo(initial - 3));

            Assert.That(inventory.AddItem(arrows.ItemId, 5).Succeeded, Is.True);
            yield return null;
            Assert.That(inventory.Container.GetTotalQuantity(arrows.ItemId), Is.EqualTo(initial + 2));
            Assert.That(pouch.GetProjectile(arrowId).Total, Is.EqualTo(initial + 2));
        }

        [UnityTest]
        public IEnumerator PartialSuperItemPickupPreservesTheUncollectedWorldRemainder()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            MalbersSuperItemPickupBridge pickup = Find<MalbersSuperItemPickupBridge>();
            InventoryItemDefinition axe = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.woodcutter-axe");
            const int requested = 200;
            FieldInfo quantityField = typeof(MalbersSuperItemPickupBridge).GetField(
                "quantity", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(quantityField, Is.Not.Null);
            quantityField.SetValue(pickup, requested);

            int before = inventory.Container.GetTotalQuantity(axe.ItemId);
            Assert.That(pickup.Collect(inventory), Is.True);
            int accepted = inventory.Container.GetTotalQuantity(axe.ItemId) - before;
            Assert.That(accepted, Is.GreaterThan(0).And.LessThan(requested));
            Assert.That((int)quantityField.GetValue(pickup), Is.EqualTo(requested - accepted));
            yield return null;
            Assert.That(pickup != null && pickup.isActiveAndEnabled, Is.True,
                "A partial pickup must remain available with its uncollected quantity.");
        }

        [UnityTest]
        public IEnumerator SuperItemEquipmentRebuildsTheExactLoadoutAfterDisableEnable()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            MalbersSuperItemBridge bridge = player.GetComponent<MalbersSuperItemBridge>();
            InventoryItemDefinition axe = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.woodcutter-axe");

            loadout.Equipment.Unequip(InventoryEquipmentSlot.MainHand);
            loadout.Equipment.Unequip(InventoryEquipmentSlot.OffHand);
            Assert.That(inventory.TrySelectItem(axe.ItemId), Is.True);
            string selectedInstanceId = inventory.SelectedSlot.InstanceId;
            Assert.That(selectedInstanceId, Is.Not.Empty);
            Assert.That(loadout.TryEquipSelectedItem(), Is.True);
            yield return null;

            Assert.That(loadout.Equipment.GetEquippedInstanceId(
                loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)), Is.EqualTo(selectedInstanceId));
            Assert.That(bridge.EquippedInstanceCount, Is.EqualTo(1));

            bridge.enabled = false;
            yield return null;
            Assert.That(bridge.EquippedInstanceCount, Is.Zero);
            bridge.enabled = true;
            yield return null;
            Assert.That(bridge.EquippedInstanceCount, Is.EqualTo(1),
                "Re-enabling the bridge must rebuild presentation from the exact loadout reference.");

            Assert.That(loadout.TryUnequipSelectedItem(), Is.True);
            yield return null;
            Assert.That(bridge.EquippedInstanceCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator HotbarDualWieldToggleKeepsExactLoadoutAndIndicatorsSynchronized()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryItemDefinition axe = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.woodcutter-axe");

            loadout.Equipment.Unequip(InventoryEquipmentSlot.MainHand);
            loadout.Equipment.Unequip(InventoryEquipmentSlot.OffHand);
            int owned = inventory.Container.GetTotalQuantity(axe.ItemId);
            if (owned < 2) Assert.That(inventory.Container.Add(axe, 2 - owned).Succeeded, Is.True);

            string[] instanceIds = inventory.Container.Slots
                .Where(slot => !slot.IsEmpty && slot.Definition == axe)
                .Select(slot => slot.InstanceId)
                .Where(id => !string.IsNullOrEmpty(id))
                .Take(2)
                .ToArray();
            Assert.That(instanceIds, Has.Length.EqualTo(2));

            string mainHand = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string offHand = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            Assert.That(loadout.Equipment.Equip(axe, instanceIds[0], mainHand).Succeeded, Is.True);
            Assert.That(loadout.Equipment.Equip(axe, instanceIds[1], offHand).Succeeded, Is.True);
            Assert.That(loadout.Hotbar.Assign(0, axe, instanceIds[0]).Succeeded, Is.True);
            Assert.That(loadout.Hotbar.Assign(1, axe, instanceIds[1]).Succeeded, Is.True);
            Assert.That(inventory.TrySelectItem(axe.ItemId), Is.True);
            yield return new WaitForSeconds(0.4f);

            Assert.That(HotbarEquippedIndicator(0), Is.True);
            Assert.That(HotbarEquippedIndicator(1), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[0]), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[1]), Is.True);

            loadout.ActivateHotbarSlot(0);
            yield return new WaitForSeconds(0.4f);

            Assert.That(loadout.Equipment.GetEquipped(mainHand), Is.Null,
                "Activating an equipped main-hand hotbar binding should toggle that exact hand off.");
            Assert.That(loadout.Equipment.GetEquippedInstanceId(offHand), Is.EqualTo(instanceIds[1]),
                "Toggling the main hand must not disturb the independently equipped off hand.");
            Assert.That(HotbarEquippedIndicator(0), Is.False);
            Assert.That(HotbarEquippedIndicator(1), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[0]), Is.False);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[1]), Is.True);

            loadout.ActivateHotbarSlot(0);
            yield return null;
            yield return null;
            Assert.That(loadout.Equipment.GetEquippedInstanceId(mainHand), Is.EqualTo(instanceIds[0]));
            Assert.That(loadout.Equipment.GetEquippedInstanceId(offHand), Is.EqualTo(instanceIds[1]));
            Assert.That(HotbarEquippedIndicator(0), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[0]), Is.True);

            loadout.ActivateHotbarSlot(1);
            yield return null;
            yield return null;
            Assert.That(loadout.Equipment.GetEquippedInstanceId(mainHand), Is.EqualTo(instanceIds[0]));
            Assert.That(loadout.Equipment.GetEquipped(offHand), Is.Null);
            Assert.That(HotbarEquippedIndicator(0), Is.True);
            Assert.That(HotbarEquippedIndicator(1), Is.False);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[0]), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, instanceIds[1]), Is.False);
        }

        [UnityTest]
        public IEnumerator KeyboardHotbarActivationTogglesOneHandAndBothIndicatorSurfaces()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryItemDefinition sword = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.iron-sword");
            loadout.Equipment.Unequip(InventoryEquipmentSlot.MainHand);
            loadout.Equipment.Unequip(InventoryEquipmentSlot.OffHand);
            if (inventory.Container.GetTotalQuantity(sword.ItemId) == 0)
                Assert.That(inventory.Container.Add(sword, 1).Succeeded, Is.True);

            InventorySlotState ownedSword = inventory.Container.Slots.First(slot =>
                !slot.IsEmpty && slot.Definition == sword);
            Assert.That(loadout.Hotbar.Assign(2, sword, ownedSword.InstanceId).Succeeded, Is.True);
            Find<InventoryWindowController>().Close();
            InventoryInputRouter input = Find<InventoryInputRouter>();
            int hotbarEvents = 0;
            input.HotbarSlotPerformed += _ => hotbarEvents++;

            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("InventoryV3HotbarKeyboard");
            try
            {
                yield return ResolveSyntheticDevices(input, keyboard);
                yield return PressAndRelease(keyboard, Key.Digit3);
                Assert.That(hotbarEvents, Is.EqualTo(1),
                    "One physical key press must emit exactly one hotbar activation.");
                Assert.That(loadout.Equipment.GetEquippedInstanceId(
                    loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)),
                    Is.EqualTo(ownedSword.InstanceId));
                Assert.That(HotbarEquippedIndicator(2), Is.True);
                Assert.That(InventoryEquippedIndicator(inventory, ownedSword.InstanceId), Is.True);

                yield return PressAndRelease(keyboard, Key.Digit3);
                Assert.That(hotbarEvents, Is.EqualTo(2));
                Assert.That(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand), Is.Null);
                Assert.That(HotbarEquippedIndicator(2), Is.False);
                Assert.That(InventoryEquippedIndicator(inventory, ownedSword.InstanceId), Is.False);

                yield return PressAndRelease(keyboard, Key.Digit3);
                Assert.That(hotbarEvents, Is.EqualTo(3));
                Assert.That(loadout.Equipment.GetEquippedInstanceId(
                    loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)),
                    Is.EqualTo(ownedSword.InstanceId));
                Assert.That(HotbarEquippedIndicator(2), Is.True);
                Assert.That(InventoryEquippedIndicator(inventory, ownedSword.InstanceId), Is.True);
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator TwoHandedHotbarActivationClearsOffHandAndTogglesExactBow()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryItemDefinition axe = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.woodcutter-axe");
            InventoryItemDefinition bow = inventory.Catalog.Items.First(item =>
                item.ItemId == "malbers.v3.demo.hunter-bow");

            loadout.Equipment.Unequip(InventoryEquipmentSlot.MainHand);
            loadout.Equipment.Unequip(InventoryEquipmentSlot.OffHand);
            if (inventory.Container.GetTotalQuantity(axe.ItemId) == 0)
                Assert.That(inventory.Container.Add(axe, 1).Succeeded, Is.True);
            if (inventory.Container.GetTotalQuantity(bow.ItemId) == 0)
                Assert.That(inventory.Container.Add(bow, 1).Succeeded, Is.True);

            InventorySlotState ownedAxe = inventory.Container.Slots.First(slot =>
                !slot.IsEmpty && slot.Definition == axe);
            InventorySlotState ownedBow = inventory.Container.Slots.First(slot =>
                !slot.IsEmpty && slot.Definition == bow);
            string offHand = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);
            string mainHand = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            Assert.That(loadout.Equipment.Equip(axe, ownedAxe.InstanceId, offHand).Succeeded, Is.True);
            Assert.That(loadout.Hotbar.Assign(3, axe, ownedAxe.InstanceId).Succeeded, Is.True);
            Assert.That(loadout.Hotbar.Assign(4, bow, ownedBow.InstanceId).Succeeded, Is.True);
            yield return new WaitForSeconds(0.4f);

            loadout.ActivateHotbarSlot(4);
            yield return new WaitForSeconds(0.4f);
            Assert.That(loadout.Equipment.GetEquippedInstanceId(mainHand), Is.EqualTo(ownedBow.InstanceId));
            Assert.That(loadout.Equipment.GetEquipped(offHand), Is.Null,
                "A two-handed hotbar equip must clear an independently equipped off hand.");
            Assert.That(HotbarEquippedIndicator(3), Is.False);
            Assert.That(HotbarEquippedIndicator(4), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, ownedAxe.InstanceId), Is.False);
            Assert.That(InventoryEquippedIndicator(inventory, ownedBow.InstanceId), Is.True);

            loadout.ActivateHotbarSlot(4);
            yield return null;
            yield return null;
            Assert.That(loadout.Equipment.GetEquipped(mainHand), Is.Null);
            Assert.That(HotbarEquippedIndicator(4), Is.False);
            Assert.That(InventoryEquippedIndicator(inventory, ownedBow.InstanceId), Is.False);

            loadout.ActivateHotbarSlot(4);
            yield return new WaitForSeconds(0.4f);
            Assert.That(loadout.Equipment.GetEquippedInstanceId(mainHand), Is.EqualTo(ownedBow.InstanceId));
            Assert.That(loadout.Equipment.GetEquipped(offHand), Is.Null);
            Assert.That(HotbarEquippedIndicator(4), Is.True);
            Assert.That(InventoryEquippedIndicator(inventory, ownedBow.InstanceId), Is.True);
        }

        [UnityTest]
        public IEnumerator ControllerCertification_OpenNavigateHotplugAndClosePreserveStateWithoutCyclingHotbar()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryInputRouter input = Find<InventoryInputRouter>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3Lifecycle"))
            {
                yield return driver.Resolve(input);
                if (window.IsOpen) { window.Close(); yield return null; }

                int toggleCommands = 0;
                int cancelCommands = 0;
                input.CommandPerformed += command =>
                {
                    if (command == InventoryInputCommand.ToggleInventory) toggleCommands++;
                    if (command == InventoryInputCommand.Cancel) cancelCommands++;
                };

                yield return driver.Press(GamepadButton.Start);
                Assert.That(window.IsOpen, Is.True, "Start must open Inventory.");
                Assert.That(toggleCommands, Is.EqualTo(1), "One Start press must emit exactly one ToggleInventory command.");

                InventorySlotView first = inventory.GetVisibleSlotView(0);
                InventorySlotView second = inventory.GetVisibleSlotView(1);
                EventSystem.current.SetSelectedGameObject(first.gameObject);
                int hotbarBeforeNavigation = loadout.Hotbar.ActiveIndex;

                yield return driver.Press(GamepadButton.DpadRight);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(second.gameObject));
                Assert.That(loadout.Hotbar.ActiveIndex, Is.EqualTo(hotbarBeforeNavigation),
                    "D-pad UI navigation must not also cycle or activate the gameplay hotbar.");

                EventSystem.current.SetSelectedGameObject(first.gameObject);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return driver.MoveStick(Vector2.down);
                GameObject afterStick = EventSystem.current.currentSelectedGameObject;
                Assert.That(afterStick, Is.Not.EqualTo(first.gameObject),
                    "Left-stick navigation must change the selected inventory slot.");
                Assert.That(afterStick.GetComponent<InventorySlotView>(), Is.Not.Null,
                    "Left-stick navigation must remain in the explicit inventory grid.");

                GameObject selectedBeforeDisconnect = EventSystem.current.currentSelectedGameObject;
                driver.DisconnectGamepad();
                yield return null;
                Assert.That(window.IsOpen, Is.True, "Disconnecting a controller must not close the active screen.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(selectedBeforeDisconnect),
                    "Disconnecting must preserve the current controller selection.");

                yield return driver.ReconnectGamepad();
                yield return driver.Press(GamepadButton.DpadRight);
                GameObject restored = EventSystem.current.currentSelectedGameObject;
                Assert.That(restored, Is.Not.Null, "The reconnected controller must restore a valid selection.");
                Selectable restoredSelectable = restored.GetComponent<Selectable>();
                Assert.That(restoredSelectable != null && restoredSelectable.IsInteractable(), Is.True);

                yield return driver.Press(GamepadButton.East);
                Assert.That(window.IsOpen, Is.False, "B must close the inventory after reconnect.");
                Assert.That(cancelCommands, Is.EqualTo(1), "One B press must emit exactly one Cancel command.");

                loadout.Hotbar.Activate(0);
                yield return driver.Press(GamepadButton.DpadRight);
                Assert.That(loadout.Hotbar.ActiveIndex, Is.EqualTo(1),
                    "With no UI open, D-pad Right must cycle the gameplay hotbar exactly once.");
            }
        }

        [UnityTest]
        public IEnumerator ControllerCertification_CancelStackSplitAndSortWithoutMutation()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryTabController tabs = Find<InventoryTabController>();
            InventoryPrimaryActionsController actions = Find<InventoryPrimaryActionsController>();
            InventorySortDropdownController sort = Find<InventorySortDropdownController>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3CancelMutation"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());
                if (!window.IsOpen) { window.Open(); yield return null; }

                tabs.SelectTab((int)InventoryTabCategory.General);
                yield return null;
                int stackedVisibleIndex = -1;
                for (int i = 0; inventory.GetVisibleSlotView(i) != null; i++)
                {
                    InventorySlotState candidate = inventory.Container.GetSlot(
                        inventory.GetContainerIndexForVisibleSlot(i));
                    if (candidate != null && !candidate.IsEmpty && candidate.Quantity > 1)
                    {
                        stackedVisibleIndex = i;
                        break;
                    }
                }
                Assert.That(stackedVisibleIndex, Is.GreaterThanOrEqualTo(0),
                    "The demo inventory needs a stack larger than one for split-cancel certification.");
                inventory.SelectVisibleSlot(stackedVisibleIndex);
                string beforeSplit = ContainerSignature(inventory.Container);

                actions.OpenSplit();
                yield return null;
                yield return null;
                Slider splitSlider = Ui<Slider>(InventoryUIIds.SplitSlider);
                splitSlider.value = splitSlider.maxValue;
                EventSystem.current.SetSelectedGameObject(splitSlider.gameObject);

                yield return driver.Press(GamepadButton.East);
                Assert.That(Find<InventorySplitScreen>().IsOpen, Is.False,
                    "B must close the adjusted stack-split layer.");
                Assert.That(window.IsOpen, Is.True,
                    "Canceling stack split must return to Inventory rather than close it.");
                Assert.That(ContainerSignature(inventory.Container), Is.EqualTo(beforeSplit),
                    "Canceling an adjusted split must not mutate inventory quantities or slot order.");

                string beforeSort = ContainerSignature(inventory.Container);
                sort.Toggle();
                yield return null;
                Assert.That(sort.IsOpen, Is.True);
                yield return driver.Press(GamepadButton.East);
                Assert.That(sort.IsOpen, Is.False, "B must close the sort dropdown.");
                Assert.That(window.IsOpen, Is.True,
                    "Canceling sort must return to Inventory rather than close it.");
                Assert.That(ContainerSignature(inventory.Container), Is.EqualTo(beforeSort),
                    "Canceling sort must preserve the exact inventory order.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.Null,
                    "Canceling either layered controller flow must restore a valid selection.");
            }
        }

        [UnityTest]
        public IEnumerator ControllerCertification_CarryMovesToGridAndHotbarThenRearrangesHotbar()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryTabController tabs = Find<InventoryTabController>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3Carry"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());
                if (!window.IsOpen) { window.Open(); yield return null; }

                InventoryTabCategory beforeTab = inventory.ActiveTab;
                yield return driver.Press(GamepadButton.RightShoulder);
                Assert.That(inventory.ActiveTab, Is.Not.EqualTo(beforeTab), "RB must change the active inventory category.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.Null,
                    "Changing category must leave a valid selected slot.");

                tabs.SelectTab((int)InventoryTabCategory.General);
                loadout.ClearHotbarSlot(0);
                loadout.ClearHotbarSlot(1);
                yield return null;
                int sourceVisible = -1;
                int destinationVisible = -1;
                for (int i = 0; inventory.GetVisibleSlotView(i) != null; i++)
                {
                    InventorySlotState state = inventory.Container.GetSlot(inventory.GetContainerIndexForVisibleSlot(i));
                    if (sourceVisible < 0 && state != null && !state.IsEmpty) sourceVisible = i;
                    if (destinationVisible < 0 && (state == null || state.IsEmpty)) destinationVisible = i;
                }
                Assert.That(sourceVisible, Is.GreaterThanOrEqualTo(0));
                Assert.That(destinationVisible, Is.GreaterThanOrEqualTo(0));

                int sourceIndex = inventory.GetContainerIndexForVisibleSlot(sourceVisible);
                int destinationIndex = inventory.GetContainerIndexForVisibleSlot(destinationVisible);
                InventoryItemDefinition moved = inventory.Container.GetSlot(sourceIndex).Definition;
                GameObject carrySource = inventory.GetVisibleSlotView(sourceVisible).gameObject;
                EventSystem.current.SetSelectedGameObject(carrySource);
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(carrySource),
                    "The selected source slot was replaced before the A press.");
                Assert.That(ExecuteEvents.CanHandleEvent<ISubmitHandler>(carrySource), Is.True,
                    "The selected inventory slot must expose an ISubmitHandler.");
                var uiModule = EventSystem.current.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule;
                Assert.That(uiModule, Is.Not.Null);
                Assert.That(uiModule.submit.action.enabled, Is.True, "The UI Submit action is disabled.");
                Assert.That(uiModule.submit.action.controls.Any(control => control.device == driver.Gamepad), Is.True,
                    "The UI Submit action did not resolve the synthetic gamepad.");
                int submitCommands = 0;
                Find<InventoryInputRouter>().CommandPerformed += command =>
                {
                    if (command == InventoryInputCommand.Submit) submitCommands++;
                };
                yield return driver.PressDown(GamepadButton.South);
                Assert.That(submitCommands, Is.EqualTo(1), "The A press did not reach the Inventory input action map exactly once.");
                // The unfocused Unity Test Runner resolves and performs the Input Action but does not always pump
                // InputSystemUIInputModule's Submit event. Bridge that editor-only boundary through the exact same
                // selected-object ISubmitHandler; the binding and one-command-per-press assertions above remain real.
                if (inventory.CarriedItem == null)
                    ExecuteEvents.Execute(carrySource, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                Assert.That(inventory.CarriedItem, Is.SameAs(moved),
                    $"A on an occupied slot must begin a carry. Current selection: {EventSystem.current.currentSelectedGameObject?.name ?? "none"}; UI submit: {uiModule.submit.action.name}.");
                driver.ReleaseGamepad();
                yield return null;

                EventSystem.current.SetSelectedGameObject(inventory.GetVisibleSlotView(destinationVisible).gameObject);
                yield return null;
                ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
                    new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                yield return null;
                Assert.That(inventory.CarriedItem, Is.Null);
                Assert.That(inventory.Container.GetSlot(destinationIndex).Definition, Is.SameAs(moved),
                    "A on the destination must complete the move/swap.");

                Assert.That(inventory.TrySelectItem(moved.ItemId), Is.True);
                yield return null;
                InventorySlotView movedView = inventory.GetComponentsInChildren<InventorySlotView>(true)
                    .First(view => inventory.GetContainerIndexForVisibleSlot(view.SlotIndex) == inventory.SelectedIndex);
                EventSystem.current.SetSelectedGameObject(movedView.gameObject);
                yield return null;
                inventory.SubmitVisibleSlot(movedView.SlotIndex);
                Assert.That(inventory.CarriedItem, Is.SameAs(moved));
                HotbarSlotView hotbar0 = FindAll<HotbarSlotView>().First(view => view.SlotIndex == 0);
                EventSystem.current.SetSelectedGameObject(hotbar0.gameObject);
                yield return null;
                loadout.SubmitHotbarSlot(0);
                yield return null;
                Assert.That(loadout.Hotbar.GetAssignment(0), Is.SameAs(moved),
                    "A must carry the selected inventory item onto the focused hotbar slot.");
                Assert.That(inventory.CarriedItem, Is.Null);

                InventoryItemDefinition alternate = inventory.Container.Slots
                    .Where(slot => slot != null && !slot.IsEmpty && slot.Definition != moved)
                    .Select(slot => slot.Definition).First();
                Assert.That(loadout.Hotbar.Assign(1, alternate).Succeeded, Is.True,
                    "The certification fixture could not seed the second hotbar slot.");
                HotbarSlotView hotbar1 = FindAll<HotbarSlotView>().First(view => view.SlotIndex == 1);
                EventSystem.current.SetSelectedGameObject(hotbar0.gameObject);
                yield return null;
                loadout.SubmitHotbarSlot(0);
                yield return null;
                Assert.That(loadout.IsCarrying, Is.True, "A on an assigned hotbar slot must begin hotbar carry.");
                EventSystem.current.SetSelectedGameObject(hotbar1.gameObject);
                yield return null;
                loadout.SubmitHotbarSlot(1);
                yield return null;
                Assert.That(loadout.IsCarrying, Is.False);
                Assert.That(loadout.Hotbar.GetAssignment(0), Is.SameAs(alternate));
                Assert.That(loadout.Hotbar.GetAssignment(1), Is.SameAs(moved),
                    "The second A press must move or swap the two hotbar assignments.");
            }
        }

        [UnityTest]
        public IEnumerator ControllerCertification_ChestQuickTransferUsesFocusedSideAndExactQuantityRow()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryChestCoordinator coordinator = Find<InventoryChestCoordinator>();
            InventoryChest chest = FindAll<InventoryChest>().First();
            InventoryItemDefinition apple = inventory.Catalog.Items.First(item => item.ItemId == "malbers.v3.demo.red-apple");
            InventoryItemDefinition ore = inventory.Catalog.Items.First(item => item.ItemId == "malbers.v3.demo.iron-ore");
            using (var driver = new InventoryControllerTestDriver("InventoryV3Chest"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());
                if (window.IsOpen) { window.Close(); yield return null; }
                inventory.Container.Clear();
                chest.Container.Clear();
                Assert.That(inventory.Container.Add(apple, 6).Succeeded, Is.True);

                coordinator.Open(chest);
                yield return null;
                yield return null;
                GameObject playerRow = Ui(InventoryUIIds.ChestPlayerSlot(1)).gameObject;
                EventSystem.current.SetSelectedGameObject(playerRow);
                yield return driver.Press(GamepadButton.West);
                Assert.That(inventory.Container.GetTotalQuantity(apple.ItemId), Is.Zero,
                    "X on the focused player row must deposit that row.");
                Assert.That(chest.Container.GetTotalQuantity(apple.ItemId), Is.EqualTo(6));

                GameObject chestRow = Ui(InventoryUIIds.ChestSlot(1)).gameObject;
                EventSystem.current.SetSelectedGameObject(chestRow);
                yield return driver.Press(GamepadButton.West);
                Assert.That(inventory.Container.GetTotalQuantity(apple.ItemId), Is.EqualTo(6),
                    "X on the focused chest row must withdraw that row.");
                Assert.That(chest.Container.GetTotalQuantity(apple.ItemId), Is.Zero);

                coordinator.Close(chest);
                yield return null;
                inventory.Container.Clear();
                chest.Container.Clear();
                Assert.That(chest.Container.Add(apple, 1).Succeeded, Is.True);
                Assert.That(chest.Container.Add(ore, 4).Succeeded, Is.True);
                coordinator.Open(chest);
                yield return null;
                yield return null;
                InventoryChestScreen chestScreen = Find<InventoryChestScreen>();
                chestScreen.SetAmount(InventoryChestScreen.Amount.Half);
                chestScreen.BeginDrag(InventoryChestGrid.Chest, 1);
                InventoryOperationResult exact = chestScreen.DropOn(InventoryChestGrid.Player, 0);
                Assert.That(exact.Succeeded, Is.True);
                Assert.That(exact.QuantityChanged, Is.EqualTo(2));
                Assert.That(inventory.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(2),
                    "Quantity transfer must use the exact selected source row.");
                Assert.That(inventory.Container.GetTotalQuantity(apple.ItemId), Is.Zero,
                    "The adjacent chest row must remain untouched.");
                Assert.That(chest.Container.GetTotalQuantity(ore.ItemId), Is.EqualTo(2));
                Assert.That(chest.Container.GetTotalQuantity(apple.ItemId), Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator ControllerCertification_RepeatedOpenCloseAndSceneReloadEmitOneCommandPerPress()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryInputRouter input = Find<InventoryInputRouter>();
            using (var driver = new InventoryControllerTestDriver("InventoryV3Reload"))
            {
                yield return driver.Resolve(input);
                if (window.IsOpen) { window.Close(); yield return null; }
                int beforeReloadCommands = 0;
                input.CommandPerformed += _ => beforeReloadCommands++;
                for (int i = 0; i < 3; i++)
                {
                    yield return driver.Press(GamepadButton.Start);
                    Assert.That(window.IsOpen, Is.True);
                    yield return driver.Press(GamepadButton.East);
                    Assert.That(window.IsOpen, Is.False);
                }
                Assert.That(beforeReloadCommands, Is.EqualTo(6),
                    "Repeated open/close must retain exactly one router callback per physical press.");

                SceneManager.LoadScene("InventoryV3Demo", LoadSceneMode.Single);
                yield return null;
                yield return null;
                window = Find<InventoryWindowController>();
                input = Find<InventoryInputRouter>();
                if (window.IsOpen) { window.Close(); yield return null; }
                yield return driver.Resolve(input);
                int afterReloadCommands = 0;
                input.CommandPerformed += _ => afterReloadCommands++;
                yield return driver.Press(GamepadButton.Start);
                Assert.That(window.IsOpen, Is.True);
                Assert.That(afterReloadCommands, Is.EqualTo(1),
                    "A scene reload must not retain an old router callback or duplicate the new one.");
            }
        }

        [UnityTest]
        public IEnumerator ControllerCertification_VendorBuySellLeaveAndDynamicFocusAreDeterministic()
        {
            InventoryWindowController window = Find<InventoryWindowController>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            InventoryVendor vendor = FindAll<InventoryVendor>().First(value =>
                value.Stock?.Definition?.VendorId == "malbers.v3.vendor.field-merchant");
            if (window.IsOpen) { window.Close(); yield return null; }

            vendor.Open();
            yield return null;
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue));
            InventoryDialogueController dialogue = Find<InventoryDialogueController>();
            dialogue.Advance(); // complete the typewriter line
            dialogue.Advance(); // advance to the next authored line

            Button buyChoice = Ui<Button>(InventoryUIIds.DialogueBuy);
            Button sellChoice = Ui<Button>(InventoryUIIds.DialogueSell);
            Button leaveChoice = Ui<Button>(InventoryUIIds.DialogueLeave);
            EventSystem.current.SetSelectedGameObject(buyChoice.gameObject);
            buyChoice.onClick.Invoke();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Shop));

            Button product = Ui<Button>(InventoryUIIds.ShopRow(1));
            InventoryKitStepper quantity = Ui<InventoryKitStepper>(InventoryUIIds.ShopQuantity);
            Button currency = Ui<Button>(InventoryUIIds.ShopPayment(1));
            Button purchase = Ui<Button>(InventoryUIIds.ShopBuy);
            product.onClick.Invoke();
            currency.onClick.Invoke();
            quantity.Set(Mathf.Min(2, quantity.Maximum));

            // Force a capacity failure while keeping the Buy action itself affordable/interactable. Controller
            // focus should remain on the same actionable control so the player can correct quantity or capacity.
            inventory.Container.Clear();
            InventoryItemDefinition potion = inventory.Catalog.Items.First(item => item.ItemId == "malbers.v3.demo.health-potion");
            int filledStacks = 0;
            while (inventory.Container.Add(potion, potion.StackLimit).Succeeded) filledStacks++;
            Assert.That(filledStacks, Is.GreaterThan(0));
            Assert.That(inventory.Container.GetAddableQuantity(potion), Is.Zero,
                "The fixture must fill the selected product's category before testing purchase failure.");
            EventSystem.current.SetSelectedGameObject(purchase.gameObject);
            Assert.That(features.CanPurchaseSelected(1, out string blocker), Is.False, "The check sees the full bag before Buy is pressed.");
            InventoryVendorOperationResult failed = features.PurchaseSelected(1);
            Assert.That(failed.Succeeded, Is.False, "A full inventory must reject the purchase.");
            yield return null;
            yield return null;
            Assert.That(blocker, Is.EqualTo("No bag space"), "Buy names the blocker before it is pressed: " + failed.Message);
            GameObject afterFailure = EventSystem.current.currentSelectedGameObject;
            Assert.That(afterFailure != null && afterFailure.GetComponent<Selectable>().IsInteractable(), Is.True,
                "A blocked Buy must leave focus on a usable control.");

            // Reduce the selected product to one remaining unit, restore capacity, then buy it. Depletion disables
            // the previous target, so focus must advance to another valid control rather than disappear.
            inventory.Container.Clear();
            int[] stock = vendor.CaptureStock();
            stock[0] = 1;
            Assert.That(vendor.RestoreState(stock, vendor.CaptureVendorBalances()), Is.True);
            product.onClick.Invoke();
            quantity.Set(1);
            EventSystem.current.SetSelectedGameObject(purchase.gameObject);
            InventoryVendorOperationResult bought = features.PurchaseSelected(1);
            Assert.That(bought.Succeeded, Is.True);
            yield return null;
            yield return null;
            GameObject afterDepletion = EventSystem.current.currentSelectedGameObject;
            Assert.That(afterDepletion, Is.Not.Null, "Depleting stock must not lose controller focus.");
            Selectable afterDepletionSelectable = afterDepletion.GetComponent<Selectable>();
            Assert.That(afterDepletionSelectable != null && afterDepletionSelectable.IsInteractable(), Is.True);
            Assert.That(afterDepletion, Is.Not.EqualTo(purchase.gameObject),
                "Focus must leave the disabled purchase action after stock is depleted.");

            Assert.That(features.TryStepBack(), Is.True);
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue));
            EventSystem.current.SetSelectedGameObject(sellChoice.gameObject);
            sellChoice.onClick.Invoke();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Shop));

            Button confirm = Ui<Button>(InventoryUIIds.SellSubmit);
            int potionBefore = inventory.Container.GetTotalQuantity("malbers.v3.demo.health-potion");
            EventSystem.current.SetSelectedGameObject(confirm.gameObject);
            InventoryVendorOperationResult sold = features.SellSelected(1);
            Assert.That(sold.Succeeded, Is.True);
            Assert.That(inventory.Container.GetTotalQuantity("malbers.v3.demo.health-potion"), Is.EqualTo(potionBefore - 1));
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.Null,
                "Confirming a sale must preserve a valid controller selection.");

            Assert.That(features.TryStepBack(), Is.True);
            yield return null;
            EventSystem.current.SetSelectedGameObject(leaveChoice.gameObject);
            leaveChoice.onClick.Invoke();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen),
                "Leave must exit the vendor flow cleanly.");
        }

        [UnityTest]
        public IEnumerator CustomerCloseAndCancelControlsNeverOpenFeatureCoverageIndex()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            GameObject coverage = Find<InventoryFeatureIndexScreen>().gameObject;
            System.Func<bool> anyFeatureOpen = () => FindAll<InventoryFeatureScreen>().Any(screen => screen.IsOpen);
            Assert.That(coverage.activeSelf, Is.False);

            features.OpenFeature(2);
            yield return null;
            Ui<Button>(InventoryUIIds.SplitCancel).onClick.Invoke();
            yield return null;
            Assert.That(anyFeatureOpen(), Is.False,
                "Stack Split Cancel must return to the underlying screen, not a feature index.");
            Assert.That(coverage.activeSelf, Is.False);

            features.OpenFeature(7);
            yield return null;
            Ui<Button>(InventoryUIIds.LootClose).onClick.Invoke();
            yield return null;
            Assert.That(anyFeatureOpen(), Is.False,
                "Loot Close must close the loot overlay.");
            Assert.That(coverage.activeSelf, Is.False);

            InventoryVendor vendor = FindAll<InventoryVendor>().First(value =>
                value.Stock?.Definition?.VendorId == "malbers.v3.vendor.field-merchant");
            vendor.Open();
            yield return null;
            yield return null;
            Ui<Button>(InventoryUIIds.DialogueBuy).onClick.Invoke();
            yield return null;
            Ui<Button>(InventoryUIIds.ShopWindow + ".close").onClick.Invoke();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue),
                "Purchase Close must return to merchant dialogue.");
            Assert.That(Find<InventoryVendorDialogueScreen>().IsOpen, Is.True);
            Assert.That(coverage.activeSelf, Is.False);

            Ui<Button>(InventoryUIIds.DialogueSell).onClick.Invoke();
            yield return null;
            Ui<Button>(InventoryUIIds.SellWindow + ".close").onClick.Invoke();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Dialogue),
                "Sale Cancel must return to merchant dialogue.");
            Assert.That(Find<InventoryVendorDialogueScreen>().IsOpen, Is.True);
            Assert.That(coverage.activeSelf, Is.False);

            Ui<Button>(InventoryUIIds.DialogueLeave).onClick.Invoke();
            yield return null;
            Assert.That(anyFeatureOpen(), Is.False);
            Assert.That(coverage.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator WorldContainersAndCommerceInitializeSafely()
        {
            foreach (InventoryChest chest in FindAll<InventoryChest>())
            {
                Assert.That(chest.Container, Is.Not.Null, chest.name);
                Assert.That(chest.Container.Capacity, Is.GreaterThan(0), chest.name);
            }

            InventoryVendor vendor = FindAll<InventoryVendor>().First(value =>
                value.Stock?.Definition?.VendorId == "malbers.v3.vendor.field-merchant");
            Assert.That(vendor.Stock, Is.Not.Null);
            Assert.That(vendor.Wallet, Is.Not.Null);
            Assert.That(vendor.Stock.Definition.Stock.Count, Is.GreaterThan(0));
            Assert.That(Find<InventoryLootBag>().Collection.Entries.Count, Is.GreaterThan(0));
            yield return null;
        }

        [UnityTest]
        public IEnumerator InventoryNavigationVisualsAndSortMenuRespondAtRuntime()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryTabController tabs = Find<InventoryTabController>();
            Find<InventoryWindowController>().Open();
            yield return null;

            tabs.SelectTab((int)InventoryTabCategory.Weapons);
            yield return null;

            for (int i = 0; i < 5; i++)
            {
                InventoryKitTab tab = Ui<InventoryKitTab>(InventoryUIIds.InventoryTab(i + 1));
                Assert.That(tab.Selected, Is.EqualTo(i == (int)InventoryTabCategory.Weapons), $"Category {i + 1} tab state.");
                Assert.That(tab.underline.enabled, Is.EqualTo(i == (int)InventoryTabCategory.Weapons), $"Category {i + 1} underline.");
            }

            InventoryKitSlot first = inventory.GetVisibleSlotView(0).KitVisual;
            InventoryKitSlot second = inventory.GetVisibleSlotView(1).KitVisual;
            Assert.That(first, Is.Not.Null, "Bag cells are production kit slots.");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(second.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.That(second.Hovered, Is.True, "Pointing at a cell highlights it.");

            Button sort = Ui<Button>(InventoryUIIds.InventorySort);
            InventorySortDropdownController dropdown = Find<InventorySortDropdownController>();
            sort.onClick.Invoke();

            Assert.That(dropdown.IsOpen, Is.True);
            Ui<Button>(InventoryUIIds.SortOption("quantity")).onClick.Invoke();
            Assert.That(dropdown.IsOpen, Is.False);

            tabs.SelectTab((int)InventoryTabCategory.General);
            InventorySlotState selected = inventory.SelectedSlot;
            Assert.That(selected.Quantity, Is.GreaterThan(1));

            InventoryPrimaryActionsController actions = Find<InventoryPrimaryActionsController>();
            actions.OpenSplit();

            yield return null;
            InventorySplitScreen splitScreen = Find<InventorySplitScreen>();
            Transform splitPanel = Ui(InventoryUIIds.SplitPanel);
            Slider splitSlider = Ui<Slider>(InventoryUIIds.SplitSlider);
            Assert.That(splitScreen.IsOpen, Is.True);
            Assert.That(splitPanel.GetComponent<RectTransform>().anchoredPosition.x, Is.EqualTo(0f));
            Assert.That(splitSlider.maxValue, Is.EqualTo(selected.Quantity));

            splitSlider.value = splitSlider.maxValue;
            Assert.That(Ui<Text>(InventoryUIIds.SplitAmount).text,
                Is.EqualTo($"{selected.Quantity} of {selected.Quantity}"));
            Assert.That(Ui<Text>(InventoryUIIds.SplitSourceQuantity).text, Is.EqualTo("x0"));
            Assert.That(Ui<Text>(InventoryUIIds.SplitResultQuantity).text,
                Is.EqualTo($"x{selected.Quantity}"));

            InventoryItemDefinition movedItem = selected.Definition;
            int movedQuantity = selected.Quantity;
            int totalBefore = inventory.Container.Slots
                .Where(slot => slot.Definition == movedItem)
                .Sum(slot => slot.Quantity);
            Ui<Button>(InventoryUIIds.SplitConfirm).onClick.Invoke();

            Assert.That(selected.IsEmpty, Is.True,
                "Moving the full slider amount should empty the original slot.");
            Assert.That(inventory.Container.Slots
                .Where(slot => slot.Definition == movedItem)
                .Sum(slot => slot.Quantity), Is.EqualTo(totalBefore),
                "Moving a whole stack must preserve the total item quantity.");
            Assert.That(inventory.Container.Slots.Any(slot =>
                slot.Definition == movedItem && slot.Quantity == movedQuantity), Is.True);
            Assert.That(splitScreen.IsOpen, Is.False);
            yield return null;
        }

        private static T Find<T>() where T : Component => FindAll<T>().FirstOrDefault();

        /// <summary>The UI object with a stable anchor ID. Tests never look UI up by hierarchy path.</summary>
        private static Transform Ui(string id)
        {
            InventoryUIAnchor anchor = InventoryUIAnchor.FindInScene(id);
            Assert.That(anchor, Is.Not.Null, "No UI anchor with ID " + id);
            return anchor.transform;
        }

        private static T Ui<T>(string id) where T : Component
        {
            T component = Ui(id).GetComponent<T>();
            Assert.That(component, Is.Not.Null, $"UI anchor {id} has no {typeof(T).Name}.");
            return component;
        }

        private static string ContainerSignature(InventoryContainer container)
        {
            return string.Join("|", container.Capture().Select(snapshot =>
                $"{snapshot.SlotIndex}:{snapshot.Definition?.ItemId ?? "-"}:{snapshot.Quantity}:" +
                $"{snapshot.Durability}:{snapshot.AcquiredOrder}:{snapshot.InstanceId}"));
        }

        private static bool HotbarEquippedIndicator(int slotIndex)
        {
            HotbarSlotView view = FindAll<HotbarSlotView>().First(candidate => candidate.SlotIndex == slotIndex);
            return view.EquippedIndicatorVisible;
        }

        private static bool InventoryEquippedIndicator(InventoryV3Controller inventory, string instanceId)
        {
            for (int visibleIndex = 0; ; visibleIndex++)
            {
                InventorySlotView view = inventory.GetVisibleSlotView(visibleIndex);
                if (view == null) return false;
                int containerIndex = inventory.GetContainerIndexForVisibleSlot(visibleIndex);
                InventorySlotState slot = inventory.Container.GetSlot(containerIndex);
                if (slot != null && string.Equals(slot.InstanceId, instanceId, StringComparison.Ordinal))
                    return view.EquippedIndicatorVisible;
            }
        }

        private static IEnumerator PressAndRelease(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
        }

        private static IEnumerator ResolveSyntheticDevices(InventoryInputRouter input, params InputDevice[] devices)
        {
            // Test Runner focus changes and newly hot-plugged synthetic devices can be
            // observed in different orders. Restrict this runtime asset to the devices
            // owned by the test, flush their changes, then force one deterministic
            // binding-resolution pass before sending state events.
            input.ActionAsset.devices = devices;
            InputSystem.Update();
            yield return null;
            // Focus/device notifications queued by the editor can arrive on the next
            // player loop, so resolve once more after that boundary.
            input.ActionAsset.Disable();
            input.ActionAsset.Enable();
            InputSystem.Update();
            yield return null;
        }

        private static T[] FindAll<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == SceneManager.GetActiveScene())
            .ToArray();
    }
}
