using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Runs the production UI (v2) prefab on its own in an empty scene, before the demo scene switches to it. Each test
    /// gets a private save location.
    /// </summary>
    public sealed class InventoryProductionUIv2PlayModeTests
    {
        private const string PrefabPath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v2.prefab";

        private IDisposable storageScope;
        private string storageRoot;
        private GameObject instance;
        private Scene scene;
        private InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;

        [UnitySetUp]
        public IEnumerator CreateUi()
        {
            editorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, $"InventoryV3.Tests.{identity}");

            scene = SceneManager.CreateScene("Inventory V3 Production UI v2 " + identity);
            SceneManager.SetActiveScene(scene);
            new GameObject("Camera", typeof(Camera)).tag = "MainCamera";
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.That(prefab, Is.Not.Null, "Build the production UI v2 prefab first.");
            instance = Object.Instantiate(prefab);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator DestroyUi()
        {
            if (instance != null) Object.Destroy(instance);
            if (testWeapon != null) Object.Destroy(testWeapon);
            yield return null;
            if (scene.IsValid()) yield return SceneManager.UnloadSceneAsync(scene);
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInputBehavior;
            storageScope?.Dispose();
            storageScope = null;
            if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, true);
        }

        [UnityTest]
        public IEnumerator MainWindow_ShowsTheInventoryWithLiveCountsDetailsAndActions()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var screen = instance.GetComponentInChildren<InventoryMainWindowScreen>(true);
            Assert.That(window, Is.Not.Null);
            Assert.That(screen, Is.Not.Null);
            window.Open();
            yield return null;
            Assert.That(window.IsOpen, Is.True, "Window opens.");
            Assert.That(screen.gameObject.activeInHierarchy, Is.True, "Screen active.");

            // Grid cells are bound by the inventory controller through the kit visuals.
            InventoryKitSlot first = Ui<InventoryKitSlot>(InventoryUIIds.InventorySlot(1));
            int occupiedCells = instance.GetComponentsInChildren<InventoryKitSlot>(true).Count(slot => slot.Data.occupied);
            Assert.That(occupiedCells, Is.GreaterThan(0), "The seeded items appear in the grid.");
            Assert.That(first, Is.Not.Null);

            // Live counts on every tab.
            for (int i = 0; i < 5; i++)
            {
                int expected = inventory.CountStacksInTab((InventoryTabCategory)i);
                Assert.That(screen.View.tabs[i].count.text, Is.EqualTo(expected.ToString()), "Tab " + i);
            }
            Assert.That(screen.View.tabs[0].underline.enabled, Is.True, "First tab underlined.");

            // Details follow the selection.
            InventorySlotState selected = inventory.SelectedSlot;
            Assert.That(selected, Is.Not.Null);
            Assert.That(screen.Detail.title.text, Is.EqualTo(InventoryItemPresentation.DisplayName(selected)));

            // A protected item keeps its blocked actions visible and says why.
            InventoryItemDefinition key = inventory.Catalog.Items.FirstOrDefault(item => !item.Droppable && !item.Discardable && !item.Sellable);
            Assert.That(key, Is.Not.Null, "The demo catalog has a protected key item.");
            inventory.AddItem(key, 1);
            Assert.That(inventory.TrySelectItem(key.ItemId), Is.True, "Key selectable.");
            yield return null;
            InventoryKitButton drop = screen.Actions[(int)InventoryItemActionKind.Drop];
            Assert.That(drop.gameObject.activeSelf, Is.True, "Unavailable actions stay visible.");
            Assert.That(drop.button.interactable, Is.False);
            Assert.That(screen.GetReason(InventoryItemActionKind.Drop), Is.Not.Empty);
            Assert.That(screen.ReasonText, Does.Contain("Drop"));
            Assert.That(screen.Detail.lockBox.activeSelf, Is.True, "Lock box shows.");

            // Equip toggles to Unequip on the same button.
            InventoryItemDefinition weapon = inventory.Catalog.Items.First(item =>
                item.IsEquippable && item.GetActions(InventoryItemActionPhase.Equip).Count == 0);
            InventoryOperationResult added = inventory.AddItem(weapon, 1);
            Assert.That(added.Succeeded, Is.True, weapon.DisplayName + " was added: " + added.Message);
            Assert.That(inventory.TrySelectItem(weapon.ItemId), Is.True, weapon.DisplayName + " can be selected.");
            yield return null;
            Assert.That(screen.GetReason(InventoryItemActionKind.Equip), Is.Empty, "Equip is available for " + weapon.DisplayName);
            screen.Run(InventoryItemActionKind.Equip);
            yield return null;
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);
            Assert.That(loadout.Equipment.IsEquipped(weapon.ItemId), Is.True, "The weapon is equipped.");
            Assert.That(screen.Actions[(int)InventoryItemActionKind.Equip].label.text, Is.EqualTo("Unequip"));
            Assert.That(screen.Detail.mark.text, Does.StartWith("Equipped"));

            // Sort menu opens, applies a mode, and names it.
            var sort = instance.GetComponentInChildren<InventorySortDropdownController>(true);
            Ui<Button>(InventoryUIIds.InventorySort).onClick.Invoke();
            Assert.That(sort.IsOpen, Is.True, "Sort opens.");
            Ui<Button>(InventoryUIIds.SortOption("quantity")).onClick.Invoke();
            Assert.That(sort.IsOpen, Is.False, "Sort closes after a choice.");
            Assert.That(sort.LastMode, Is.EqualTo(InventorySortMode.QuantityDescending));

            // Header tabs switch categories.
            int next = ((int)inventory.ActiveTab + 1) % 5;
            instance.GetComponentInChildren<InventoryTabController>(true).SelectNextTab();
            yield return null;
            Assert.That(screen.View.SelectedTab, Is.EqualTo(next));
            Assert.That(screen.View.tabs[next].underline.enabled, Is.True, "The next tab is underlined.");
            Assert.That(screen.View.tabs.Count(tab => tab.underline.enabled), Is.EqualTo(1), "Only one tab is underlined.");
        }

        [UnityTest]
        public IEnumerator SplitModal_PresetsAndConfirmSplitTheSelectedStack()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            window.Open();
            yield return null;
            InventorySlotState stack = inventory.Container.Slots.First(slot => !slot.IsEmpty && slot.Quantity > 3);
            Assert.That(inventory.TrySelectItem(stack.Definition.ItemId), Is.True);
            int quantity = inventory.SelectedSlot.Quantity;
            string itemId = stack.Definition.ItemId;
            int total = inventory.Container.GetTotalQuantity(itemId);
            int stacksBefore = inventory.Container.Slots.Count(slot => !slot.IsEmpty && slot.Definition.ItemId == itemId);

            var screen = instance.GetComponentInChildren<InventorySplitScreen>(true);
            instance.GetComponentInChildren<InventoryMainWindowScreen>(true).Run(InventoryItemActionKind.Split);
            yield return null;
            Assert.That(screen.IsOpen, Is.True, "Split opens as a modal.");
            Assert.That(features.ActiveFeatureIndex, Is.EqualTo(InventorySplitScreen.SplitFeatureIndex));
            Assert.That(screen.Amount, Is.EqualTo((quantity + 1) / 2), "Split opens on half.");
            Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject, Is.EqualTo(screen.AmountSlider.gameObject),
                "Focus starts on the amount slider.");

            screen.ApplyPreset(2);
            Assert.That(screen.Amount, Is.EqualTo(quantity - 1), "All but one.");
            Assert.That(Ui<TMPro.TMP_Text>(InventoryUIIds.SplitAmount).text, Is.EqualTo($"{quantity - 1} of {quantity}"));
            Assert.That(Ui<TMPro.TMP_Text>(InventoryUIIds.SplitSourceQuantity).text, Is.EqualTo("x1"));
            screen.ApplyPreset(0);
            Assert.That(screen.Amount, Is.EqualTo(1));

            Ui<Button>(InventoryUIIds.SplitConfirm).onClick.Invoke();
            yield return null;
            Assert.That(screen.IsOpen, Is.False, "A successful split closes the modal.");
            Assert.That(inventory.Container.GetTotalQuantity(itemId), Is.EqualTo(total), "Splitting keeps the total.");
            Assert.That(inventory.Container.Slots.Count(slot => !slot.IsEmpty && slot.Definition.ItemId == itemId),
                Is.EqualTo(stacksBefore + 1), "One new stack.");

            // B closes the modal without changing anything.
            instance.GetComponentInChildren<InventoryMainWindowScreen>(true).Run(InventoryItemActionKind.Split);
            yield return null;
            Assert.That(features.TryStepBack(), Is.True);
            Assert.That(screen.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True, "Backing out of split leaves the inventory open.");
        }

        [UnityTest]
        public IEnumerator Loadout_ShowsSlotsSwapsHandsAndBacksOutToTheInventory()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);
            var screen = instance.GetComponentInChildren<InventoryLoadoutScreen>(true);
            window.Open();
            yield return null;

            // Two copies of a plain one-handed test weapon (no character actions): one per hand.
            InventoryItemDefinition weapon = TestWeapon(loadout);
            inventory.AddItem(weapon, 1);
            inventory.AddItem(weapon, 1);
            string[] copies = inventory.Container.Slots.Where(slot => !slot.IsEmpty && slot.Definition == weapon)
                .Select(slot => slot.InstanceId).Take(2).ToArray();
            Assert.That(copies.Length, Is.EqualTo(2));
            Assert.That(inventory.TrySelectInstance(copies[0]) && loadout.TryEquipSelectedItem(), Is.True, "Main hand equipped.");
            Assert.That(inventory.TrySelectInstance(copies[1]) && loadout.TryEquipSelectedToOffHand(), Is.True, "Off hand equipped.");
            string main = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
            string off = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand);

            Ui<Button>("inventory.open-loadout").onClick.Invoke();
            yield return null;
            Assert.That(screen.IsOpen, Is.True, "The Loadout button opens the loadout.");
            Assert.That(screen.Cards.Count, Is.EqualTo(loadout.EquipmentProfile.Slots.Count), "One card per profile slot.");
            Assert.That(screen.Cards.Count(card => card.gameObject.activeSelf), Is.EqualTo(14), "Fourteen primary slots around the figure (both hands joined for paired armour).");
            Assert.That(screen.SelectedSlot.SlotId, Is.EqualTo(main), "Opens on the main hand.");
            Assert.That(screen.Detail.title.text, Is.EqualTo(weapon.DisplayName));

            screen.ToggleShowAll();
            Assert.That(screen.Cards.All(card => card.gameObject.activeSelf), Is.True, "Show all lists every slot.");
            screen.ToggleShowAll();

            Assert.That(screen.SwapHands().Succeeded, Is.True);
            Assert.That(loadout.Equipment.GetEquippedInstanceId(main), Is.EqualTo(copies[1]), "Swap is exact per instance.");
            Assert.That(loadout.Equipment.GetEquippedInstanceId(off), Is.EqualTo(copies[0]));

            // B backs out of the loadout without closing the inventory.
            var command = typeof(InventoryWindowController).GetMethod("HandleCommand",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            command.Invoke(window, new object[] { InventoryInputCommand.Cancel });
            yield return null;
            Assert.That(screen.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True, "Backing out of the loadout returns to the inventory.");
        }

        private sealed class FixedCooldown : IInventoryItemCooldownSource
        {
            public float GetCooldown(string itemId) => 0.5f;
            public float GetRemainingSeconds(string itemId) => 1.5f;
        }

        [UnityTest]
        public IEnumerator Hud_FadesForScreensShowsToastsFirstItemWalletAndHotbarStates()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var hud = instance.GetComponentInChildren<InventoryHudLayout>(true);
            var manager = instance.GetComponentInChildren<InventoryNotificationManager>(true);
            var presenter = instance.GetComponentInChildren<InventoryNotificationPresenter>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);
            var account = instance.GetComponentInChildren<InventoryCurrencyAccount>(true);
            var chip = instance.GetComponentInChildren<InventoryHudWalletChip>(true);
            window.Close();
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That(hud.WorldAlpha, Is.EqualTo(1f).Within(0.01f), "The HUD shows during play.");

            // A screen fades the world HUD; the inventory keeps the hotbar as a drag target.
            window.Open();
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That(hud.WorldAlpha, Is.EqualTo(0f).Within(0.01f), "Trackers and prompts fade while a screen is open.");
            Assert.That(hud.HotbarAlpha, Is.EqualTo(1f).Within(0.01f), "The hotbar stays while the inventory is open.");
            window.Close();
            yield return null;

            // Toasts use the kit rows with a kind accent.
            manager.Notify(InventoryNotificationKind.Error, "Purchase failed", "Not enough gold");
            yield return null;
            InventoryKitToast toast = instance.GetComponentsInChildren<InventoryKitToast>(true).First(value => value.gameObject.activeSelf);
            Assert.That(toast.title.text, Is.EqualTo("Purchase failed"));
            Assert.That(toast.accent.color, Is.EqualTo(inventory.Theme.LossColor));

            // First-time item modal opens once, then closes with its button.
            InventoryItemDefinition item = inventory.Catalog.Items.First();
            presenter.ClearAcquisitionHistory();
            Assert.That(presenter.RegisterAcquisition(item, true), Is.True);
            yield return null;
            Assert.That(presenter.FirstTimeOpen, Is.True);
            Ui<Button>(InventoryUIIds.FirstTimeItem + ".confirm").onClick.Invoke();
            yield return null;
            Assert.That(presenter.FirstTimeOpen, Is.False);
            Assert.That(presenter.RegisterAcquisition(item, true), Is.False, "Only the first pickup shows it.");

            // The wallet chip appears on a balance change with the delta.
            InventoryCurrencyDefinition currency = account.Currencies.First(value => value != null);
            account.Ledger.Add(currency.CurrencyId, 36, "Test");
            yield return null;
            Assert.That(chip.Showing, Is.True);
            Assert.That(chip.Chip.delta.text, Is.EqualTo("+36"));

            // Hotbar: a cooldown source draws the sweep; the interaction lock disables assigned slots.
            InventorySlotState usable = inventory.Container.Slots.First(slot => !slot.IsEmpty && slot.Definition.CanUseOnHotbar);
            Assert.That(inventory.TrySelectItem(usable.Definition.ItemId), Is.True);
            loadout.TryAssignSelectedToHotbar();
            loadout.CooldownSource = new FixedCooldown();
            yield return null;
            HotbarSlotView assigned = instance.GetComponentsInChildren<HotbarSlotView>(true).FirstOrDefault(view => view.KitVisual.Data.occupied);
            Assert.That(assigned, Is.Not.Null, "The demo hotbar has an assigned slot.");
            Assert.That(assigned.KitVisual.cooldown.enabled, Is.True);
            Assert.That(assigned.KitVisual.cooldownText.text, Is.EqualTo("1.5"));
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            features.InteractionLock.Lock("Test lock");
            yield return null;
            Assert.That(assigned.KitVisual.Disabled, Is.True);
            features.InteractionLock.Unlock();
            loadout.CooldownSource = null;
            yield return null;
            Assert.That(assigned.KitVisual.Disabled, Is.False);
        }

        [UnityTest]
        public IEnumerator LockModal_TrapsFocusUntilOkClearsTheLock()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var uiState = instance.GetComponentInChildren<InventoryUIStateCoordinator>(true);
            var screen = instance.GetComponentInChildren<InventoryLockScreen>(true);
            features.SetInventoryLocked(true, "Talking to Rowan.");
            yield return null;
            Assert.That(screen.IsOpen, Is.True);
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Locked));
            Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject, Is.EqualTo(screen.FirstSelectable.gameObject),
                "Focus is trapped on OK.");
            Assert.That(features.TryStepBack(), Is.False, "B cannot back out of the lock.");
            screen.FirstSelectable.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(features.InteractionLock.IsLocked, Is.False);
            Assert.That(screen.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Chest_AmountSwitchQuickTransferCarryTakeAllAndStoreResources()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var screen = instance.GetComponentInChildren<InventoryChestScreen>(true);
            features.OpenFeature(InventoryChestScreen.ChestFeatureIndex);
            yield return null;
            Assert.That(screen.IsOpen, Is.True);
            InventoryContainer chest = features.Chest;
            InventoryContainer player = inventory.Container;
            Assert.That(screen.PlayerCells.Count, Is.EqualTo(player.Capacity), "One cell per backpack slot.");
            Assert.That(screen.ChestCells.Count, Is.EqualTo(chest.Capacity), "One cell per chest slot.");
            Assert.That(Ui<InventoryKitButton>(InventoryUIIds.ChestTakeAll), Is.Not.Null);

            // 1 / Half / All on a stack of six.
            InventoryItemDefinition stackable = inventory.Catalog.Items.First(item => item.Stackable && item.StackLimit >= 6 &&
                item.Category != InventoryItemCategory.Resource);
            chest.Clear();
            player.Remove(stackable.ItemId, player.GetTotalQuantity(stackable.ItemId));
            Assert.That(chest.Add(stackable, 6).Succeeded, Is.True);
            int slot = chest.FindFirst(stackable.ItemId);
            screen.SetAmount(InventoryChestScreen.Amount.One);
            Assert.That(screen.QuickTransfer(InventoryChestGrid.Chest, slot).QuantityChanged, Is.EqualTo(1));
            screen.SetAmount(InventoryChestScreen.Amount.Half);
            Assert.That(screen.QuickTransfer(InventoryChestGrid.Chest, slot).QuantityChanged, Is.EqualTo(3), "Half of five, rounded up.");
            screen.SetAmount(InventoryChestScreen.Amount.All);
            Assert.That(screen.QuickTransfer(InventoryChestGrid.Chest, slot).QuantityChanged, Is.EqualTo(2));
            Assert.That(player.GetTotalQuantity(stackable.ItemId), Is.EqualTo(6));
            Assert.That(chest.GetTotalQuantity(stackable.ItemId), Is.EqualTo(0));
            StringAssert.Contains(stackable.DisplayName, screen.LastMove);

            // Unstackable items move whole whatever the amount.
            InventoryItemDefinition tool = inventory.Catalog.Items.First(item => !item.Stackable);
            int toolsBefore = player.GetTotalQuantity(tool.ItemId);
            Assert.That(chest.Add(tool, 1).Succeeded, Is.True);
            screen.SetAmount(InventoryChestScreen.Amount.Half);
            Assert.That(screen.QuickTransfer(InventoryChestGrid.Chest, chest.FindFirst(tool.ItemId)).Succeeded, Is.True);
            Assert.That(player.GetTotalQuantity(tool.ItemId), Is.EqualTo(toolsBefore + 1));

            // Store resources moves only resources.
            InventoryItemDefinition resource = inventory.Catalog.Items.First(item => item.Category == InventoryItemCategory.Resource);
            Assert.That(player.Add(resource, 2).Succeeded, Is.True);
            int resources = player.GetTotalQuantity(resource.ItemId);
            Assert.That(screen.StoreResources().Succeeded, Is.True);
            Assert.That(player.GetTotalQuantity(resource.ItemId), Is.EqualTo(0));
            Assert.That(chest.GetTotalQuantity(resource.ItemId), Is.EqualTo(resources));
            Assert.That(player.GetTotalQuantity(stackable.ItemId), Is.EqualTo(6), "Other stacks stay in the backpack.");

            // Controller: LT / RT change the amount, LB / RB switch sides, and A carries a stack to a chosen cell.
            screen.SetAmount(InventoryChestScreen.Amount.All);
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.PreviousPage), Is.True);
            Assert.That(screen.MoveAmount, Is.EqualTo(InventoryChestScreen.Amount.Half));
            screen.SetAmount(InventoryChestScreen.Amount.All);
            screen.Focus(InventoryChestGrid.Chest, 0);
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.NextTab), Is.True);
            Assert.That(screen.FocusedSide, Is.EqualTo(InventoryChestGrid.Player));
            int from = player.FindFirst(stackable.ItemId);
            screen.Submit(InventoryChestGrid.Player, from);
            Assert.That(screen.Carrying, Is.True);
            int empty = Enumerable.Range(0, chest.Capacity).First(index => chest.GetSlot(index).IsEmpty);
            Assert.That(screen.Submit(InventoryChestGrid.Chest, empty).Succeeded, Is.True);
            Assert.That(chest.GetSlot(empty).Definition, Is.EqualTo(stackable), "The carried stack landed on the chosen cell.");

            // B drops a carry without closing the screen.
            screen.Submit(InventoryChestGrid.Chest, empty);
            Assert.That(screen.Carrying, Is.True);
            Assert.That(features.TryStepBack(), Is.True);
            Assert.That(screen.Carrying, Is.False);
            Assert.That(screen.IsOpen, Is.True);

            // Y takes everything back.
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.FocusActions), Is.True);
            Assert.That(chest.GetTotalQuantity(stackable.ItemId), Is.EqualTo(0));
            Assert.That(chest.GetTotalQuantity(resource.ItemId), Is.EqualTo(0));
            yield return null;
            features.CloseFeatures();
            yield return null;
            Assert.That(screen.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Vendor_ShowsWhatItCharges_AndRaisesOneEventPerTrade()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            InventoryVendor vendor = CreateVendor(features, out InventoryItemDefinition limited, out InventoryCurrencyDefinition gold, out _);
#if UNITY_EDITOR
            vendorDefinition.EditorSetRates(20f, -50f);
#endif
            var local = new System.Collections.Generic.List<InventoryVendorTransaction>();
            var any = new System.Collections.Generic.List<InventoryVendorTransaction>();
            System.Action<InventoryVendorTransaction> onAny = any.Add;
            vendor.Transaction += local.Add;
            vendor.Transaction += _ => throw new System.InvalidOperationException("listener boom");
            InventoryVendor.AnyTransaction += onAny;
            try
            {
                features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
                yield return null;
                features.SelectShopItem(0);
                features.SelectPaymentCurrency(gold.CurrencyId);

                // What the shop shows is the quoted price, and the listed price is kept for a strike-through.
                InventoryShopPrice shown = features.ShopPrices(0).First(price => price.CurrencyId == gold.CurrencyId);
                Assert.That(shown.Amount, Is.EqualTo(12), "10 Gold + 20% markup.");
                Assert.That(shown.BaseAmount, Is.EqualTo(10));

                // A failed purchase raises nothing.
                SetBalance(vendor.Wallet, gold, 11);
                Assert.That(features.CanPurchaseSelected(1, out string reason), Is.False, "11 Gold covers the listed price, not the charged one.");
                StringAssert.Contains(gold.DisplayName, reason);
                Assert.That(features.PurchaseSelected(1).Succeeded, Is.False);
                Assert.That(local.Count + any.Count, Is.EqualTo(0));

                // A purchase charges exactly what was shown, and raises one event on the vendor and one globally.
                SetBalance(vendor.Wallet, gold, 100);
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("listener boom"));
                Assert.That(features.PurchaseSelected(1).Succeeded, Is.True, "A listener that throws doesn't break the trade.");
                Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(100 - shown.Amount));
                Assert.That(local.Count, Is.EqualTo(1));
                Assert.That(any.Count, Is.EqualTo(1));
                Assert.That(local[0].Kind, Is.EqualTo(InventoryVendorTransactionKind.Purchase));
                Assert.That(local[0].Item, Is.EqualTo(limited));
                Assert.That(local[0].Quantity, Is.EqualTo(1));
                Assert.That(local[0].AmountIn(gold.CurrencyId), Is.EqualTo(shown.Amount));

                // A sale pays exactly what the sell screen shows (half price at this vendor), with one event.
                features.ChooseVendorOption(vendor, InventoryVendorChoice.Sell);
                yield return null;
                foreach (int selected in features.SellSelection.ToList()) features.ToggleSellSlot(selected);
                int slot = inventory.Container.FindFirst(limited.ItemId);
                InventorySlotState stack = inventory.Container.GetSlot(slot);
                long quoted = features.SellValue(stack, stack.Quantity);
                Assert.That(quoted, Is.EqualTo(vendorDefinition.ResolveSellPriceGold(limited) * stack.Quantity / 2).Within(stack.Quantity),
                    "−50% sell rate.");
                features.ToggleSellSlot(slot);
                Assert.That(features.SellSelectionTotal(), Is.EqualTo(quoted));
                long before = vendor.Wallet.GetBalance(gold.CurrencyId);
                int count = stack.Quantity;
                if (quoted > 0)
                {
                    LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("listener boom"));
                    Assert.That(features.SellSelected(count).Succeeded, Is.True);
                    Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(before + quoted));
                    Assert.That(local.Count, Is.EqualTo(2));
                    Assert.That(local[1].Kind, Is.EqualTo(InventoryVendorTransactionKind.Sale));
                    Assert.That(local[1].AmountIn(gold.CurrencyId), Is.EqualTo(quoted));
                    Assert.That(local[1].Quantity, Is.EqualTo(count));
                }
            }
            finally
            {
                InventoryVendor.AnyTransaction -= onAny;
                features.CloseFeatures();
            }
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Buyback_ReturnsTheExactItemForWhatWasPaid_AndNeverChargesForAFullBag()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            var sell = instance.GetComponentInChildren<InventorySellScreen>(true);
            var buyback = instance.GetComponentInChildren<InventoryBuybackScreen>(true);
            Assert.That(buyback, Is.Not.Null, "The production UI has a Buyback screen.");
            InventoryVendor vendor = CreateVendor(features, out _, out InventoryCurrencyDefinition gold, out _);
            InventoryItemDefinition blade = inventory.Catalog.Items.First(item =>
                !item.Stackable && item.UsesDurability && item.Sellable && item.SellPriceGold > 0);
            Assert.That(inventory.Container.Add(blade, 1).Succeeded, Is.True);
            int slot = -1;
            for (int i = 0; i < inventory.Container.Capacity; i++)
            {
                InventorySlotState candidate = inventory.Container.GetSlot(i);
                if (!candidate.IsEmpty && candidate.Definition == blade && features.SellBlocker(i) == null) slot = i;
            }
            Assert.That(slot, Is.GreaterThanOrEqualTo(0));
            string id = inventory.Container.GetSlot(slot).InstanceId;
            var mods = new InventoryItemModifications(2, null, null, null, 0);
            Assert.That(inventory.Container.SetDurability(id, Mathf.Max(1, blade.MaxDurability / 3)).Succeeded, Is.True);
            Assert.That(inventory.Container.SetModifications(id, mods).Succeeded, Is.True);
            int durability = inventory.Container.GetSlot(slot).Durability;

            // The three vendor tabs cycle with the shoulder buttons.
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            yield return null;
            Assert.That(shop.HandleCommand(InventoryInputCommand.NextTab), Is.True);
            Assert.That(features.ActiveFeatureIndex, Is.EqualTo(InventoryShopScreen.SellFeatureIndex));
            Assert.That(sell.HandleCommand(InventoryInputCommand.NextTab), Is.True);
            Assert.That(features.ActiveFeatureIndex, Is.EqualTo(InventoryBuybackScreen.BuybackFeatureIndex));
            yield return null;
            Assert.That(buyback.IsOpen, Is.True);
            Assert.That(buyback.ShowsEmptyState, Is.True, "Nothing sold yet.");
            Assert.That(buyback.HandleCommand(InventoryInputCommand.NextTab), Is.True);
            Assert.That(features.ActiveFeatureIndex, Is.EqualTo(InventoryShopScreen.ShopFeatureIndex), "Buyback wraps round to Buy.");
            Assert.That(shop.HandleCommand(InventoryInputCommand.PreviousTab), Is.True);
            Assert.That(features.ActiveFeatureIndex, Is.EqualTo(InventoryBuybackScreen.BuybackFeatureIndex));

            // Sell the worn, enhanced blade.
            features.OpenFeature(InventoryShopScreen.SellFeatureIndex);
            yield return null;
            foreach (int selected in features.SellSelection.ToList()) features.ToggleSellSlot(selected);
            features.ToggleSellSlot(slot);
            long paid = features.SellValue(inventory.Container.GetSlot(slot), 1);
            long before = vendor.Wallet.GetBalance(gold.CurrencyId);
            Assert.That(features.SellSelected(1).Succeeded, Is.True);
            Assert.That(inventory.Container.ContainsInstance(id), Is.False);
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(before + paid));

            // It's listed on the Buyback tab at what was paid.
            features.OpenFeature(InventoryBuybackScreen.BuybackFeatureIndex);
            yield return null;
            Assert.That(buyback.ShowsEmptyState, Is.False);
            Assert.That(features.BuybackCount, Is.EqualTo(1));
            Assert.That(features.BuybackAt(0).TotalPaid, Is.EqualTo(paid));
            Assert.That(buyback.Rows[0].gameObject.activeSelf, Is.True);

            // A full bag: the button says why, and pressing it charges nothing.
            InventoryItemDefinition filler = inventory.Catalog.Items.First(item => !item.Stackable);
            int guard = 0;
            while (inventory.Container.GetAddableQuantity(filler) > 0 && guard++ < 500) inventory.Container.Add(filler, 1);
            buyback.Refresh();
            Assert.That(buyback.Blocker, Is.EqualTo("No bag space"));
            Assert.That(features.BuyBack(0).Succeeded, Is.False);
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(before + paid));
            Assert.That(features.BuybackCount, Is.EqualTo(1));

            // Make room and buy it back: the same instance, same condition and upgrades, for what was paid, with one event.
            int fillerSlot = inventory.Container.FindFirst(filler.ItemId);
            inventory.Container.RemoveAt(fillerSlot, 1);
            var events = new System.Collections.Generic.List<InventoryVendorTransaction>();
            vendor.Transaction += events.Add;
            buyback.Refresh();
            Assert.That(buyback.Blocker, Is.Null);
            buyback.BuyBackButton.button.onClick.Invoke();
            yield return null;
            Assert.That(inventory.Container.TryGetByInstanceId(id, out _, out InventorySlotState back), Is.True, "The same instance came back.");
            Assert.That(back.Durability, Is.EqualTo(durability));
            Assert.That(back.Modifications, Is.EqualTo(mods));
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(before));
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Kind, Is.EqualTo(InventoryVendorTransactionKind.Buyback));
            Assert.That(events[0].AmountIn(gold.CurrencyId), Is.EqualTo(paid));
            Assert.That(features.BuybackCount, Is.EqualTo(0));
            Assert.That(buyback.ShowsEmptyState, Is.True);

            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Restock_ShowsTheCountdownOnASoldOutRow_AndRefillsOnTime()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out _, out InventoryCurrencyDefinition gold, out _);
#if UNITY_EDITOR
            vendorDefinition.Stock[0].EditorSetRestock(InventoryRestockRule.Every, 300f);
#endif
            var clock = new InventoryPlayTimeClock { Now = 1000 };
            vendor.SetRestockClock(clock);
            vendor.RestoreRestock(null, 0);
            int restocked = 0;
            vendor.OnRestocked.AddListener(() => restocked++);
            SetBalance(vendor.Wallet, gold, 1000);

            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            yield return null;
            features.SelectShopItem(0);
            features.SelectPaymentCurrency(gold.CurrencyId);
            Assert.That(features.PurchaseSelected(2).Succeeded, Is.True);
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(0));
            clock.Now = 1000 + 60;
            shop.Refresh();
            Assert.That(shop.Rows[0].HintText, Is.EqualTo("Restocks in 4 min"));
            Assert.That(shop.Rows[1].HintText ?? string.Empty, Does.Not.StartWith("Restocks"), "Unlimited stock shows no timer.");

            clock.Now = 1000 + 299;
            Assert.That(vendor.CheckRestock(), Is.False);
            clock.Now = 1000 + 300;
            Assert.That(vendor.CheckRestock(), Is.True);
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(2));
            Assert.That(restocked, Is.EqualTo(1));
            shop.Refresh();
            Assert.That(shop.Rows[0].HintText ?? string.Empty, Does.Not.StartWith("Restocks"));

            // Restock() (for a UnityEvent such as sleeping) refills now.
            Assert.That(features.PurchaseSelected(1).Succeeded, Is.True);
            vendor.Restock();
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(2));
            Assert.That(restocked, Is.EqualTo(2));

            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Standing_ShowsInTheShopAndDialogue_LocksStock_AndRefusalReplacesBuyAndSell()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            var dialogue = instance.GetComponentInChildren<InventoryVendorDialogueScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out _, out InventoryCurrencyDefinition gold, out _);
            var standing = vendorObject.AddComponent<FakeVendorStanding>();
            standing.lockedEntry = 1;
            SetBalance(vendor.Wallet, gold, 1000);

            // The dialogue shows the standing line.
            features.OpenFeature(InventoryVendorDialogueScreen.DialogueFeatureIndex);
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            features.OpenFeature(InventoryVendorDialogueScreen.DialogueFeatureIndex);
            yield return null;
            dialogue.Refresh();
            Assert.That(dialogue.Refused, Is.False);
            StringAssert.Contains("Friendly", dialogue.StandingText);
            StringAssert.Contains("10% off", dialogue.StandingText);
            Assert.That(dialogue.SellChoice.gameObject.activeSelf, Is.True);

            // The shop shows the standing chip and the locked entry, and won't sell it.
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            yield return null;
            shop.Refresh();
            Transform chip = shop.Window.headerRight.Find("Standing");
            Assert.That(chip != null && chip.gameObject.activeSelf, Is.True, "The standing chip shows.");
            string chipText = chip.Find("Label").GetComponent<TMPro.TMP_Text>().text;
            StringAssert.StartsWith("Friendly", chipText);
            StringAssert.Contains("Merchants", chipText);
            Assert.That(shop.Rows[1].HintText, Is.EqualTo("Requires Allied"));
            Assert.That(shop.Rows[1].Dimmed, Is.True);
            features.SelectShopItem(1);
            Assert.That(features.CanPurchaseSelected(1, out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Requires Allied"));
            Assert.That(features.PurchaseSelected(1).Succeeded, Is.False);

            // Refusal: Buy and Sell are replaced by the reason, Leave stays, and trades fail.
            standing.refusal = "Merchants won't trade with you.";
            vendor.NotifyPricesChanged();
            features.OpenFeature(InventoryVendorDialogueScreen.DialogueFeatureIndex);
            yield return null;
            dialogue.Refresh();
            Assert.That(dialogue.Refused, Is.True);
            Assert.That(dialogue.BuyChoice.subtitle.text, Is.EqualTo("Merchants won't trade with you."));
            Assert.That(dialogue.BuyChoice.button.interactable, Is.False);
            Assert.That(dialogue.SellChoice.gameObject.activeSelf, Is.False);
            Assert.That(dialogue.FirstSelectable, Is.EqualTo(dialogue.LeaveChoice.button));
            features.SelectShopItem(0);
            Assert.That(features.CanPurchaseSelected(1, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("Merchants won't trade with you."));

            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Browse_FiltersSortsHintsAndShowsTheBreakdown()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            var sell = instance.GetComponentInChildren<InventorySellScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out InventoryItemDefinition limited, out InventoryCurrencyDefinition gold, out _);
#if UNITY_EDITOR
            vendorDefinition.EditorSetRates(20f, 0f);
#endif
            InventoryShopScreen.ListState.Choose(InventoryShopListState.All);
            while (InventoryShopScreen.ListState.Sort != InventoryShopSort.Default) InventoryShopScreen.ListState.NextSort();
            SetBalance(vendor.Wallet, gold, 11);
            SetBalance(vendor.Wallet, features.FindCurrency("malbers.v3.currency.silver"), 0);
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            yield return null;
            shop.Refresh();

            // Rows follow the vendor's order, with the filter bar and hints.
            CollectionAssert.AreEqual(new[] { 0, 1 }, shop.VisibleEntries.ToArray());
            Assert.That(shop.FilterBar.Shown[0].Label, Is.EqualTo("All"));
            Assert.That(shop.Rows[0].HintText, Is.EqualTo("Can't afford"), "12 Gold after the markup; the player has 11.");
            StringAssert.Contains("<s>10</s>", shop.Rows[0].subtitle.text, "The listed price is struck through.");

            // The price breakdown shows for an adjusted price.
            features.SelectShopItem(0);
            features.SelectPaymentCurrency(gold.CurrencyId);
            shop.Refresh();
            Assert.That(shop.ShowsBreakdown, Is.True);
            Assert.That(shop.BreakdownFacts.Count, Is.EqualTo(3), "Base price, the markup, and You pay.");

            // Sort: right-stick click (the Sort command) cycles, and Price puts the cheaper entry first.
            Assert.That(shop.HandleCommand(InventoryInputCommand.Sort), Is.True);
            Assert.That(InventoryShopScreen.ListState.Sort, Is.EqualTo(InventoryShopSort.Price));
            StringAssert.Contains("Price", shop.FilterBar.SortText);
            long first = features.ShopPrices(shop.VisibleEntries[0])[0].Amount;
            long second = features.ShopPrices(shop.VisibleEntries[1])[0].Amount;
            Assert.That(first, Is.LessThanOrEqualTo(second));
            while (InventoryShopScreen.ListState.Sort != InventoryShopSort.Default) shop.CycleSort();

            // Owned count once the player has one and can afford it.
            SetBalance(vendor.Wallet, gold, 1000);
            inventory.Container.Add(limited, 1);
            shop.Refresh();
            Assert.That(shop.Rows[0].HintText, Does.StartWith("Owned").Or.StartWith("Needed for"), "Owned shows unless a more useful hint applies.");

            // Sell: filter by a category and the list shows only it.
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Sell);
            yield return null;
            InventorySellScreen.ListState.Choose(InventoryShopListState.KeyOf(limited.Category));
            sell.Refresh();
            foreach (int slot in sell.RowSlots)
                Assert.That(inventory.Container.GetSlot(slot).Definition.Category, Is.EqualTo(limited.Category));
            InventorySellScreen.ListState.Choose(InventoryShopListState.All);

            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Cart_TapAddsHoldBuys_AndCheckoutIsAllOrNothing()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out InventoryItemDefinition limited, out InventoryCurrencyDefinition gold,
                out InventoryCurrencyDefinition silver);
            SetBalance(vendor.Wallet, gold, 1000);
            SetBalance(vendor.Wallet, silver, 1000);
            var events = new System.Collections.Generic.List<InventoryVendorTransaction>();
            vendor.Transaction += events.Add;
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Buy);
            yield return null;

            // A press of the Buy button shorter than the hold buys nothing.
            features.SelectShopItem(0);
            features.SelectPaymentCurrency(gold.CurrencyId);
            shop.Refresh();
            var relay = shop.BuyButton.GetComponent<InventoryPointerHoldRelay>();
            var click = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            relay.OnPointerDown(click);
            yield return null;
            relay.OnPointerUp(click);
            Assert.That(events.Count, Is.EqualTo(0), "A tap on Buy doesn't buy.");
            StringAssert.StartsWith("Hold to buy", shop.BuyButton.label.text);

            // Holding it buys.
            relay.OnPointerDown(click);
            yield return new WaitForSecondsRealtime(InventoryShopScreen.BuyHoldSeconds + 0.2f);
            relay.OnPointerUp(click);
            Assert.That(events.Count, Is.EqualTo(1), "Holding Buy buys.");
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(1));

            // Add to cart: the last one of entry 0 and one of entry 1 (which costs Gold and Silver).
            shop.AddToCartButton.button.onClick.Invoke();
            features.SelectShopItem(1);
            shop.AddSelectedToCart();
            Assert.That(features.CartCount, Is.EqualTo(2));
            Assert.That(events.Count, Is.EqualTo(1), "Nothing is charged until checkout.");
            shop.Refresh();
            Assert.That(shop.CartButton.gameObject.activeSelf, Is.True);
            shop.CartButton.button.onClick.Invoke();
            Assert.That(shop.CartOpen, Is.True);
            Assert.That(shop.CartRowCount, Is.EqualTo(2));
            StringAssert.Contains("15 " + gold.DisplayName, shop.CartTotals.Count > 0 ? string.Join("|", CollectFacts(shop.CartTotals)) : string.Empty,
                "10 + 5 Gold.");

            // Short of Silver: nothing is bought, the line at fault is named, and the cart stays.
            SetBalance(vendor.Wallet, silver, 10);
            Assert.That(features.CanCheckout(out string reason, out int badLine), Is.False);
            Assert.That(reason, Is.EqualTo("Not enough " + silver.DisplayName));
            Assert.That(badLine, Is.EqualTo(1));
            long goldBefore = vendor.Wallet.GetBalance(gold.CurrencyId);
            Assert.That(features.Checkout().Succeeded, Is.False);
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(goldBefore), "All or nothing.");
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(1));
            Assert.That(features.CartCount, Is.EqualTo(2));

            // More than the stock: blocked on that line.
            SetBalance(vendor.Wallet, silver, 1000);
            features.SetCartQuantity(0, 3);
            Assert.That(features.CanCheckout(out reason, out badLine), Is.False);
            Assert.That(reason, Is.EqualTo("Out of stock"));
            Assert.That(badLine, Is.EqualTo(0));
            features.SetCartQuantity(0, 1);

            // Checkout: every line at once, one event each, and the cart empties.
            Assert.That(shop.Commit().Succeeded, Is.True);
            Assert.That(features.CartCount, Is.EqualTo(0));
            Assert.That(shop.CartOpen, Is.False);
            Assert.That(events.Count, Is.EqualTo(3));
            Assert.That(vendor.Stock.GetRemainingStock(0), Is.EqualTo(0));
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(goldBefore - 15));

            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator SelectJunk_PicksOnlySellableJunk_AndTheConfirmationListsEachItem()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var sell = instance.GetComponentInChildren<InventorySellScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out _, out _, out _);
            InventoryItemDefinition[] goods = inventory.Catalog.Items.Where(item => item.Stackable && item.Sellable && item.SellPriceGold > 0 && !item.Junk)
                .Take(2).ToArray();
            Assert.That(goods.Length, Is.EqualTo(2));
            try
            {
#if UNITY_EDITOR
                goods[0].EditorSetJunk(true);
#endif
                inventory.Container.Add(goods[0], 3);
                inventory.Container.Add(goods[1], 2);
                InventorySellScreen.ListState.Choose(InventoryShopListState.All);
                features.ChooseVendorOption(vendor, InventoryVendorChoice.Sell);
                yield return null;
                foreach (int selected in features.SellSelection.ToList()) features.ToggleSellSlot(selected);
                sell.Refresh();
                StringAssert.Contains("Select junk", sell.SelectJunkButton.label.text);
                Assert.That(sell.SelectJunkButton.Interactable, Is.True);
                int junkSlot = inventory.Container.FindFirst(goods[0].ItemId);
                Assert.That(sell.Rows[sell.RowSlots.ToList().IndexOf(junkSlot)].HintText, Is.EqualTo("Junk"));

                Assert.That(features.SelectJunk(), Is.GreaterThanOrEqualTo(1));
                foreach (int slot in features.SellSelection)
                {
                    Assert.That(inventory.Container.GetSlot(slot).Definition.Junk, Is.True, "Only junk is picked.");
                    Assert.That(features.SellBlocker(slot), Is.Null);
                }
                features.ToggleSellSlot(inventory.Container.FindFirst(goods[1].ItemId));

                // Several items: the confirmation lists each one and mentions buying back.
                sell.OpenConfirm();
                yield return null;
                Assert.That(sell.ConfirmOpen, Is.True);
                Assert.That(sell.ConfirmList.gameObject.activeSelf, Is.True);
                Assert.That(sell.ConfirmList.Count, Is.EqualTo(features.SellSelection.Count));
                StringAssert.Contains("Sell " + features.SellSelection.Count + " items", sell.Confirm.confirm.label.text);
                sell.CloseConfirm();
            }
            finally
            {
#if UNITY_EDITOR
                goods[0].EditorSetJunk(false);
#endif
            }
            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        private static System.Collections.Generic.IEnumerable<string> CollectFacts(InventoryKitFacts facts)
        {
            foreach (TMPro.TMP_Text text in facts.GetComponentsInChildren<TMPro.TMP_Text>()) yield return text.text;
        }

        private GameObject vendorObject;
        private InventoryVendorDefinition vendorDefinition;

        // A world vendor with two entries: two of the first item, paid in Gold OR Silver, and the second item, costing
        // Gold AND Silver.
        private InventoryVendor CreateVendor(InventoryFeatureShowcaseController features, out InventoryItemDefinition limited,
            out InventoryCurrencyDefinition gold, out InventoryCurrencyDefinition silver, bool withConversation = false)
        {
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var account = instance.GetComponentInChildren<InventoryCurrencyAccount>(true);
            gold = features.FindCurrency("malbers.v3.currency.gold");
            silver = features.FindCurrency("malbers.v3.currency.silver");
            Assert.That(gold, Is.Not.Null);
            Assert.That(silver, Is.Not.Null);
            InventoryItemDefinition[] stackables = inventory.Catalog.Items.Where(item => item.Stackable).Take(2).ToArray();
            limited = stackables[0];
            vendorDefinition = ScriptableObject.CreateInstance<InventoryVendorDefinition>();
#if UNITY_EDITOR
            vendorDefinition.EditorSetData("tests.v2.vendor", "Test Trader", new[]
            {
                new InventoryVendorEntryDefinition(stackables[0], 2, InventoryCurrencyRequirementMode.Any,
                    new[] { new InventoryCurrencyPrice(gold, 10), new InventoryCurrencyPrice(silver, 100) }),
                new InventoryVendorEntryDefinition(stackables[1], -1, InventoryCurrencyRequirementMode.All,
                    new[] { new InventoryCurrencyPrice(gold, 5), new InventoryCurrencyPrice(silver, 50) })
            });
#endif
            vendorObject = new GameObject("Test Vendor");
            vendorObject.SetActive(false);
            var vendor = vendorObject.AddComponent<InventoryVendor>();
            if (withConversation) vendorObject.AddComponent<FakeVendorConversation>();
#if UNITY_EDITOR
            vendor.EditorConfigure(vendorDefinition, new[] { gold, silver }, gold, account, inventory, features);
#endif
            vendorObject.SetActive(true);
            return vendor;
        }

        private static void SetBalance(InventoryCurrencyLedger ledger, InventoryCurrencyDefinition currency, long amount)
        {
            long current = ledger.GetBalance(currency.CurrencyId);
            if (current > 0) ledger.Spend(currency.CurrencyId, current, "Test");
            if (amount > 0) ledger.Add(currency.CurrencyId, amount, "Test");
        }

        [UnityTest]
        public IEnumerator Vendor_DialogueCountsBuyBlockersPaymentAndStock()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var dialogue = instance.GetComponentInChildren<InventoryVendorDialogueScreen>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out InventoryItemDefinition limited, out var gold, out var silver);
            yield return null;
            vendor.Open();
            yield return null;

            // Dialogue: speaker, counts, and the typewriter completing then advancing.
            Assert.That(dialogue.IsOpen, Is.True);
            StringAssert.AreEqualIgnoringCase("Test Trader", dialogue.Speaker.text);
            StringAssert.Contains("2 items in stock", dialogue.BuyChoice.subtitle.text);
            StringAssert.Contains(features.SellableCount + " sellable", dialogue.SellChoice.subtitle.text);
            InventoryDialogueController lines = features.Dialogue;
            if (lines.LineCount > 0)
            {
                dialogue.AdvanceButton.onClick.Invoke();
                Assert.That(lines.LineComplete, Is.True, "The first press completes the line.");
                Assert.That(dialogue.Body.text, Is.Not.Empty);
                if (lines.LineCount > 1)
                {
                    features.HandleScreenCommand(InventoryInputCommand.QuickTransfer);
                    Assert.That(lines.LineIndex, Is.EqualTo(1), "The next press moves on.");
                }
            }

            // Buy: blockers are named before pressing and match the purchase's own checks.
            dialogue.BuyChoice.button.onClick.Invoke();
            yield return null;
            Assert.That(shop.IsOpen, Is.True);
            InventoryCurrencyLedger ledger = vendor.Wallet;
            SetBalance(ledger, gold, 15);
            SetBalance(ledger, silver, 0);
            features.SelectShopItem(0);
            features.SelectPaymentCurrency(gold.CurrencyId);
            shop.Quantity.Set(1);
            Assert.That(shop.Blocker, Is.Null, "15 Gold buys one.");
            shop.Quantity.Set(2);
            Assert.That(shop.Blocker, Is.EqualTo("Not enough " + gold.DisplayName));
            Assert.That(vendor.CanPurchase(0, 2, gold.CurrencyId, out InventoryOperationResult blocker, out string shortCurrency), Is.False);
            InventoryVendorOperationResult failed = features.PurchaseSelected(2);
            Assert.That(failed.Succeeded, Is.False);
            Assert.That(failed.Message, Is.EqualTo(blocker.Message), "The blocker is the reason the purchase fails.");
            Assert.That(shortCurrency, Is.EqualTo(gold.CurrencyId));

            // Any mode: switch payment to Silver.
            shop.SelectPayment(1);
            Assert.That(features.SelectedPaymentCurrencyId, Is.EqualTo(silver.CurrencyId));
            Assert.That(shop.Blocker, Is.EqualTo("Not enough " + silver.DisplayName));
            SetBalance(ledger, silver, 1000);
            shop.Quantity.Set(2);
            Assert.That(shop.Blocker, Is.Null);
            int owned = inventory.Container.GetTotalQuantity(limited.ItemId);
            Assert.That(shop.Buy().Succeeded, Is.True);
            Assert.That(inventory.Container.GetTotalQuantity(limited.ItemId), Is.EqualTo(owned + 2));
            Assert.That(ledger.GetBalance(silver.CurrencyId), Is.EqualTo(800));
            Assert.That(vendor.CaptureStock()[0], Is.EqualTo(0), "Stock went down and is saved with the vendor.");
            Assert.That(shop.Blocker, Is.EqualTo("Out of stock"));
            StringAssert.Contains("Sold out", shop.Rows[0].trailing.text);

            // All mode: every currency is charged, so the payment rows are fixed.
            features.SelectShopItem(1);
            Assert.That(shop.Payments.Take(2).All(option => !option.Interactable), Is.True);
            string chosen = features.SelectedPaymentCurrencyId;
            shop.SelectPayment(0);
            Assert.That(features.SelectedPaymentCurrencyId, Is.EqualTo(chosen), "All-mode rows cannot be picked.");

            // B returns to the conversation, and Leave closes the vendor.
            Assert.That(features.TryStepBack(), Is.True);
            yield return null;
            Assert.That(dialogue.IsOpen, Is.True, "Back from Buy returns to the dialogue.");
            dialogue.LeaveChoice.button.onClick.Invoke();
            yield return null;
            Assert.That(dialogue.IsOpen, Is.False);
            Assert.That(features.ActiveVendor, Is.Null);
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Vendor_SellShowsReasonsTotalsAndConfirmsInAModal()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);
            var sell = instance.GetComponentInChildren<InventorySellScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out _, out var gold, out _);

            // An equipped weapon and (when the catalog has one) a protected item cannot be sold, and say why.
            InventoryItemDefinition weapon = TestWeapon(loadout);
            inventory.AddItem(weapon, 1);
            string weaponInstance = inventory.Container.Slots.First(slot => !slot.IsEmpty && slot.Definition == weapon).InstanceId;
            Assert.That(inventory.TrySelectInstance(weaponInstance) && loadout.TryEquipSelectedItem(), Is.True);
            yield return null;
            vendor.Open();
            yield return null;
            features.ChooseVendorOption(vendor, InventoryVendorChoice.Sell);
            yield return null;
            Assert.That(sell.IsOpen, Is.True);
            int weaponSlot = inventory.Container.FindByInstanceId(weaponInstance);
            StringAssert.StartsWith("Equipped · ", features.SellBlocker(weaponSlot));
            int weaponRow = sell.RowSlots.ToList().IndexOf(weaponSlot);
            Assert.That(sell.Rows[weaponRow].Dimmed, Is.True);
            StringAssert.StartsWith("Equipped · ", sell.Rows[weaponRow].subtitle.text);
            // Controller navigation steps over rows that cannot be sold, so it can always move back up past them.
            for (int i = 0; i < sell.Rows.Count; i++)
            {
                Navigation nav = sell.Rows[i].button.navigation;
                Assert.That(nav.selectOnUp == null || nav.selectOnUp.interactable, Is.True, $"Row {i} moves up onto a blocked row.");
                Assert.That(nav.selectOnDown == null || nav.selectOnDown.interactable, Is.True, $"Row {i} moves down onto a blocked row.");
            }
            if (weaponRow > 0 && weaponRow + 1 < sell.Rows.Count && sell.Rows[weaponRow - 1].button.interactable &&
                sell.Rows[weaponRow + 1].button.interactable)
                Assert.That(sell.Rows[weaponRow + 1].button.navigation.selectOnUp, Is.EqualTo(sell.Rows[weaponRow - 1].button));
            InventoryItemDefinition keyItem = inventory.Catalog.Items.FirstOrDefault(item => item.Category == InventoryItemCategory.KeyItem && !item.Sellable);
            if (keyItem != null)
            {
                inventory.Container.Add(keyItem, 1);
                Assert.That(features.SellBlocker(inventory.Container.FindFirst(keyItem.ItemId)), Is.EqualTo("Protected key item"));
            }

            // Two sellable stacks: the total is their sum.
            InventoryItemDefinition[] goods = inventory.Catalog.Items.Where(item => item.Stackable && item.Sellable && features.SellUnitValue(item) > 0)
                .Take(2).ToArray();
            Assert.That(goods.Length, Is.EqualTo(2), "The demo catalog has two sellable stackables.");
            foreach (InventoryItemDefinition item in goods) inventory.Container.Add(item, 3);
            foreach (int selected in features.SellSelection.ToList()) features.ToggleSellSlot(selected);
            int first = inventory.Container.FindFirst(goods[0].ItemId);
            int second = inventory.Container.FindFirst(goods[1].ItemId);
            features.ToggleSellSlot(first);
            features.ToggleSellSlot(second);
            long expected = features.SellUnitValue(goods[0]) * inventory.Container.GetTotalQuantity(goods[0].ItemId) +
                            features.SellUnitValue(goods[1]) * inventory.Container.GetTotalQuantity(goods[1].ItemId);
            long expectedSelected = features.SellUnitValue(goods[0]) * inventory.Container.GetSlot(first).Quantity +
                                    features.SellUnitValue(goods[1]) * inventory.Container.GetSlot(second).Quantity;
            Assert.That(features.SellSelectionTotal(), Is.EqualTo(expectedSelected));
            features.ToggleSellSlot(weaponSlot);
            Assert.That(features.SellSelection.Count, Is.EqualTo(2), "An equipped item cannot join the sale.");

            // The confirm modal traps focus, B closes only the modal, and Confirm sells both stacks.
            sell.SellButton.button.onClick.Invoke();
            yield return null;
            Assert.That(sell.ConfirmOpen, Is.True);
            GameObject focused = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            Assert.That(focused != null && focused.transform.IsChildOf(sell.Confirm.panel), Is.True, "Focus moves into the confirmation.");
            Assert.That(features.TryStepBack(), Is.True);
            Assert.That(sell.ConfirmOpen, Is.False);
            Assert.That(sell.IsOpen, Is.True, "B closes the confirmation, not the screen.");
            long before = vendor.Wallet.GetBalance(gold.CurrencyId);
            int remaining = inventory.Container.GetTotalQuantity(goods[0].ItemId) + inventory.Container.GetTotalQuantity(goods[1].ItemId)
                            - inventory.Container.GetSlot(first).Quantity - inventory.Container.GetSlot(second).Quantity;
            sell.OpenConfirm();
            Assert.That(sell.ConfirmSale().Succeeded, Is.True);
            Assert.That(vendor.Wallet.GetBalance(gold.CurrencyId), Is.EqualTo(before + expectedSelected));
            Assert.That(inventory.Container.GetTotalQuantity(goods[0].ItemId) + inventory.Container.GetTotalQuantity(goods[1].ItemId), Is.EqualTo(remaining));
            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Vendor_AnotherDialogueSystemCanRunTheConversation()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var dialogue = instance.GetComponentInChildren<InventoryVendorDialogueScreen>(true);
            var shop = instance.GetComponentInChildren<InventoryShopScreen>(true);
            InventoryVendor vendor = CreateVendor(features, out _, out _, out _, true);
            var conversation = vendorObject.GetComponent<FakeVendorConversation>();
            yield return null;

            vendor.Open();
            yield return null;
            Assert.That(conversation.Begun, Is.EqualTo(1));
            Assert.That(dialogue.IsOpen, Is.False, "The V3 dialogue panel stays closed.");
            Assert.That(features.ActiveVendor, Is.EqualTo(vendor));
            conversation.Choose(InventoryVendorChoice.Buy);
            yield return null;
            Assert.That(shop.IsOpen, Is.True, "Buy opens the shop.");
            Assert.That(features.TryStepBack(), Is.True);
            yield return null;
            Assert.That(shop.IsOpen, Is.False);
            Assert.That(conversation.Begun, Is.EqualTo(2), "Back from Buy starts the conversation again.");
            conversation.Choose(InventoryVendorChoice.Leave);
            yield return null;
            Assert.That(features.ActiveVendor, Is.Null, "Leave closes the vendor.");

            // A provider that declines falls back to the V3 panel.
            conversation.Accept = false;
            vendor.Open();
            yield return null;
            Assert.That(dialogue.IsOpen, Is.True);
            features.CloseFeatures();
            yield return null;
            Object.Destroy(vendorObject);
            Object.Destroy(vendorDefinition);
        }

        [UnityTest]
        public IEnumerator Loot_FocusMovesToTheNextTakeThenCloseAndCurrencyAddsNoWeight()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var screen = instance.GetComponentInChildren<InventoryLootScreen>(true);
            InventoryItemDefinition[] items = inventory.Catalog.Items.Where(item => item.Stackable).Take(2).ToArray();
            features.CurrentLoot.SetEntries(new[]
            {
                new InventoryLootEntry(items[0], 2),
                new InventoryLootEntry(InventoryCurrency.Gold, 30),
                new InventoryLootEntry(items[1], 1)
            });
            features.OpenFeature(InventoryLootScreen.LootFeatureIndex);
            yield return null;
            Assert.That(screen.IsOpen, Is.True);
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(screen.Rows[0].action.gameObject), "Focus starts on the first Take.");
            StringAssert.Contains("no weight", screen.Rows[1].subtitle.text);

            // After a take, focus moves to the next Take; at the end, to the one before; when empty, to Close.
            Assert.That(screen.Take(0).Succeeded, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(screen.Rows[1].action.gameObject));
            Assert.That(screen.Take(2).Succeeded, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(screen.Rows[1].action.gameObject));
            Assert.That(screen.Take(1).Succeeded, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(screen.CloseButton.gameObject), "Empty loot focuses Close.");
            Assert.That(screen.TakeAllButton.Interactable, Is.False);

            // Discard all (X) empties the bag.
            features.CurrentLoot.SetEntries(new[] { new InventoryLootEntry(items[0], 1) });
            screen.Refresh();
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.QuickTransfer), Is.True);
            Assert.That(features.CurrentLoot.IsEmpty, Is.True);
            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Wallet_ExchangePreviewMatchesTheResultAndHistoryListsIt()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var screen = instance.GetComponentInChildren<InventoryWalletScreen>(true);
            InventoryCurrencyLedger ledger = features.CurrencyAccount.Ledger;
            InventoryCurrencyDefinition gold = features.FindCurrency("malbers.v3.currency.gold");
            InventoryCurrencyDefinition silver = features.FindCurrency("malbers.v3.currency.silver");
            SetBalance(ledger, gold, 50);
            SetBalance(ledger, silver, 5);
            features.OpenFeature(InventoryWalletScreen.WalletFeatureIndex);
            yield return null;
            Assert.That(screen.IsOpen, Is.True);
            Assert.That(screen.CardCaps[0].text, Does.Contain("Cap").Or.Contain("No cap"));

            screen.SetPair(gold.CurrencyId, silver.CurrencyId);
            screen.Amount.Set(10);
            Assert.That(screen.Blocker, Is.Null);
            Assert.That(ledger.PreviewExchange(gold.CurrencyId, silver.CurrencyId, 10, out long expected, out _), Is.True);
            Assert.That(screen.Preview, Is.EqualTo(expected));
            long before = ledger.GetBalance(silver.CurrencyId);
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.FocusActions), Is.True, "Y exchanges.");
            Assert.That(ledger.GetBalance(silver.CurrencyId), Is.EqualTo(before + expected), "The preview is what arrived.");
            Assert.That(ledger.GetBalance(gold.CurrencyId), Is.EqualTo(40));

            // X swaps the direction; a too-small exchange is blocked with the reason.
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.QuickTransfer), Is.True);
            Assert.That(screen.PayCurrencyId, Is.EqualTo(silver.CurrencyId));
            screen.Amount.Set(1);
            if (silver.GoldExchangeRate < gold.GoldExchangeRate)
            {
                Assert.That(screen.Blocker, Is.EqualTo("Too little to get any " + gold.DisplayName));
                Assert.That(screen.ExchangeButton.Interactable, Is.False);
            }

            // History: newest first, with the reason.
            Assert.That(features.HandleScreenCommand(InventoryInputCommand.NextTab), Is.True);
            yield return null;
            Assert.That(screen.ShowingHistory, Is.True);
            Assert.That(screen.HistoryRowCount, Is.EqualTo(ledger.History.Count));
            Assert.That(screen.HistoryRows[0][1].text, Is.EqualTo("Currency exchange"));
            StringAssert.Contains(silver.DisplayName, screen.HistoryRows[0][2].text);
            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Controls_RebindPersistsRefreshesAndResolvesConflictsByContext()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var router = instance.GetComponentInChildren<InventoryInputRouter>(true);
            var screen = instance.GetComponentInChildren<InventoryControlsScreen>(true);
            const InventoryInputDeviceMode keys = InventoryInputDeviceMode.KeyboardMouse;
            window.Open();
            yield return null;
            Ui<Button>("inventory.open-controls").onClick.Invoke();
            yield return null;
            Assert.That(screen.IsOpen, Is.True, "The Controls button opens the controls screen.");
            // The shared Controls screen lists every inventory command (no character here, so Interact is the inventory's).
            var listed = screen.Screen.VisibleRows.Select(row => row.Action).ToList();
            foreach (InventoryInputBindingEntry entry in InventoryInputBindingCatalog.Entries)
                Assert.That(listed, Does.Contain(entry.ActionName), entry.ActionName);
            screen.SetMode(keys);
            int changes = 0;
            router.BindingsChanged += () => changes++;

            // A free control applies, marks the row, and raises BindingsChanged for every prompt bar.
            Assert.That(screen.Select("Interact"), Is.True);
            screen.CompleteRebind("<Keyboard>/j");
            Assert.That(router.GetEffectivePath("Interact", keys), Is.EqualTo("<Keyboard>/j"));
            Assert.That(changes, Is.GreaterThan(0));
            StringAssert.Contains("●", screen.Screen.TrailingText(InventoryInputRouter.StoreProvider, "Interact"));

            // It persists through the saved overrides (the world snapshot and PlayerPrefs use the same JSON).
            string saved = router.CaptureBindingOverrides();
            router.RemoveAllBindingOverrides();
            Assert.That(router.GetEffectivePath("Interact", keys), Is.EqualTo("<Keyboard>/e"));
            Assert.That(router.RestoreBindingOverrides(saved), Is.True);
            Assert.That(router.GetEffectivePath("Interact", keys), Is.EqualTo("<Keyboard>/j"));

            // Sharing across contexts is allowed: Interact (world) may use Q, which is Previous tab in menus.
            screen.CompleteRebind("<Keyboard>/q");
            Assert.That(screen.ConflictOpen, Is.False);
            Assert.That(router.GetEffectivePath("Interact", keys), Is.EqualTo("<Keyboard>/q"));

            // The same context is not: Quick transfer on Q offers a swap with Previous tab, and nothing changes until then.
            screen.Select("QuickTransfer");
            screen.CompleteRebind("<Keyboard>/q");
            Assert.That(screen.ConflictOpen, Is.True);
            Assert.That(screen.PendingConflict.Row.Action, Is.EqualTo("PreviousTab"));
            Assert.That(router.GetEffectivePath("QuickTransfer", keys), Is.EqualTo("<Keyboard>/leftShift"));
            screen.ConfirmModal();
            Assert.That(router.GetEffectivePath("QuickTransfer", keys), Is.EqualTo("<Keyboard>/q"));
            Assert.That(router.GetEffectivePath("PreviousTab", keys), Is.EqualTo("<Keyboard>/leftShift"), "Swapped.");

            // Reset one, then reset all.
            screen.ResetSelected();
            Assert.That(router.GetEffectivePath("QuickTransfer", keys), Is.EqualTo("<Keyboard>/leftShift"));
            screen.AskResetAll();
            screen.ConfirmModal();
            Assert.That(router.GetEffectivePath("PreviousTab", keys), Is.EqualTo("<Keyboard>/q"));
            Assert.That(router.GetEffectivePath("Interact", keys), Is.EqualTo("<Keyboard>/e"));

            // B closes the layer and leaves the inventory open.
            Assert.That(screen.HandleCommand(InventoryInputCommand.Cancel), Is.True);
            Assert.That(screen.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True);
            window.Close();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Controller_EveryScreenGivesThePadSomewhereToStart()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var failures = new List<string>();
            int checkedScreens = 0;
            foreach (InventoryFeatureScreen screen in instance.GetComponentsInChildren<InventoryFeatureScreen>(true))
            {
                features.OpenFeature(screen.FeatureIndex);
                yield return null;
                yield return null;
                // Some screens need something to open them (a chest, a shop); without it they stay shut, which is fine.
                if (screen.gameObject.activeInHierarchy)
                {
                    checkedScreens++;
                    Selectable first = screen.FirstSelectable;
                    bool reachable = first != null && first.isActiveAndEnabled && first.IsInteractable() && first.navigation.mode != Navigation.Mode.None
                        || screen.GetComponentsInChildren<Selectable>(false).Any(value => value.IsInteractable() && value.navigation.mode != Navigation.Mode.None);
                    if (!reachable) failures.Add(screen.name);
                }
                features.CloseFeatures();
                yield return null;
            }
            Assert.That(checkedScreens, Is.GreaterThan(5), "Most screens open without extra context.");
            Assert.That(failures, Is.Empty, "Screens where a pad has nothing to select: " + string.Join(", ", failures));
        }

        [UnityTest]
        public IEnumerator Controls_InteractiveRebindTakesTheNextGamepadButton()
        {
            var router = instance.GetComponentInChildren<InventoryInputRouter>(true);
            var screen = instance.GetComponentInChildren<InventoryControlsScreen>(true);
            using (var driver = new InventoryControllerTestDriver("InventoryV3Rebind"))
            {
                yield return driver.Resolve(router);
                screen.Open();
                yield return null;
                screen.SetMode(InventoryInputDeviceMode.Gamepad);
                screen.Select("QuickTransfer");
                Assert.That(screen.StartRebind(), Is.True);
                Assert.That(router.IsRebinding, Is.True);
                // Right Stick Press is Sort in the same menus, so a free button is used.
                yield return driver.PressDown(GamepadButton.LeftStick);
                for (int i = 0; i < 5 && screen.Listening; i++) yield return null;
                driver.ReleaseGamepad();
                Assert.That(screen.Listening, Is.False, "The press completed the rebind.");
                Assert.That(router.IsRebinding, Is.False);
                Assert.That(router.GetEffectivePath("QuickTransfer", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/leftStickPress"));

                // Start cancels without changing anything.
                Assert.That(screen.StartRebind(), Is.True);
                yield return driver.PressDown(GamepadButton.Start);
                for (int i = 0; i < 5 && screen.Listening; i++) yield return null;
                driver.ReleaseGamepad();
                Assert.That(screen.Listening, Is.False);
                Assert.That(router.GetEffectivePath("QuickTransfer", InventoryInputDeviceMode.Gamepad), Is.EqualTo("<Gamepad>/leftStickPress"));
                router.RemoveAllBindingOverrides();
                screen.Close();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Developer_SectionCountsMatchTheSnapshotAndSaveLoadRoundTrips()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var coordinator = instance.GetComponentInChildren<InventoryPersistenceCoordinator>(true);
            var screen = instance.GetComponentInChildren<InventoryDeveloperScreen>(true);
            features.OpenFeature(InventoryDeveloperScreen.DeveloperFeatureIndex);
            yield return null;
            Assert.That(screen.IsOpen, Is.True);

            Assert.That(screen.Save(), Is.True, screen.Status);
            InventoryWorldSnapshot snapshot = coordinator.LastSnapshot;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(screen.Counts[0].Value, Is.EqualTo($"{snapshot.player.slots.Count} stacks"));
            StringAssert.StartsWith($"{snapshot.chests.Count} chests", screen.Counts[2].Value);
            Assert.That(screen.Sections.Count, Is.EqualTo(screen.Counts.Count));

            // Round trip: a change after the save is undone by Load.
            InventoryItemDefinition item = inventory.Catalog.Items.First(value => value.Stackable);
            int before = inventory.Container.GetTotalQuantity(item.ItemId);
            inventory.Container.Add(item, 1);
            Assert.That(screen.Load(), Is.True, screen.Status);
            Assert.That(inventory.Container.GetTotalQuantity(item.ItemId), Is.EqualTo(before));
            features.CloseFeatures();
            yield return null;
        }

        [UnityTest]
        public IEnumerator DemoScreens_FeatureIndexNotificationsAndHotbarOpenAndAct()
        {
            var features = instance.GetComponentInChildren<InventoryFeatureShowcaseController>(true);
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var index = instance.GetComponentInChildren<InventoryFeatureIndexScreen>(true);
            var wallet = instance.GetComponentInChildren<InventoryWalletScreen>(true);
            var notifications = instance.GetComponentInChildren<InventoryNotificationsScreen>(true);
            var hotbarScreen = instance.GetComponentInChildren<InventoryHotbarScreen>(true);
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);

            // The index lists every feature and opens them.
            window.Open();
            yield return null;
            Ui<Button>("inventory.open-features").onClick.Invoke();
            yield return null;
            Assert.That(index.IsOpen, Is.True, "The Features button opens the index.");
            Assert.That(index.Rows.Count, Is.EqualTo(InventoryFeatureIndexScreen.Features.Length));
            int walletRow = System.Array.FindIndex(InventoryFeatureIndexScreen.Features, feature => feature.index == 8);
            index.Rows[walletRow].button.onClick.Invoke();
            yield return null;
            Assert.That(wallet.IsOpen, Is.True);
            features.OpenFeature(1);
            yield return null;
            Assert.That(wallet.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True, "Item actions (feature 1) live in the inventory window.");
            window.Close();
            yield return null;

            // Notifications: a sample toast appears in the feed view with its kind's accent.
            features.OpenFeature(InventoryNotificationsScreen.NotificationsFeatureIndex);
            yield return null;
            instance.GetComponentInChildren<InventoryNotificationManager>(true).ClearAll();
            notifications.SendSample(InventoryNotificationKind.Error);
            yield return null;
            Assert.That(notifications.VisibleCount, Is.GreaterThan(0));
            Assert.That(notifications.Rows.Any(row => row.gameObject.activeSelf && row.title.text == "Error"), Is.True);

            // Hotbar: twelve slots, and Remove clears an assigned one.
            features.OpenFeature(InventoryHotbarScreen.HotbarFeatureIndex);
            yield return null;
            Assert.That(hotbarScreen.IsOpen, Is.True);
            Assert.That(hotbarScreen.Rows.Count, Is.EqualTo(loadout.Hotbar.Capacity));
            int assigned = Enumerable.Range(0, loadout.Hotbar.Capacity).FirstOrDefault(slot => loadout.Hotbar.GetAssignment(slot) != null);
            if (loadout.Hotbar.GetAssignment(assigned) != null)
            {
                hotbarScreen.Rows[assigned].action.button.onClick.Invoke();
                Assert.That(loadout.Hotbar.GetAssignment(assigned), Is.Null);
            }
            features.CloseFeatures();
            yield return null;
        }

        private sealed class FakeObstruction : IInventoryHudObstruction
        {
            public Rect Rect;
            public bool TryGetScreenRect(out Rect screenRect)
            {
                screenRect = Rect;
                return true;
            }
        }

        [UnityTest]
        public IEnumerator Hud_MovesPinnedRecipesAndToastsBelowATopRightObstruction()
        {
            var hud = instance.GetComponentInChildren<InventoryHudLayout>(true);
            var presenter = instance.GetComponentInChildren<InventoryNotificationPresenter>(true);
            var tracker = instance.GetComponentInChildren<InventoryPinnedRecipeTracker>(true);
            yield return null;
            hud.UpdateTopInset();
            Assert.That(hud.TopInset, Is.EqualTo(0f), "Nothing is in the corner yet.");

            // A quest tracker 300 px tall in the top-right corner pushes both below it.
            var fake = new FakeObstruction { Rect = new Rect(Screen.width - 420f, Screen.height - 300f, 400f, 300f) };
            InventoryHudObstructions.Register(fake);
            try
            {
                hud.UpdateTopInset();
                Assert.That(hud.TopInset, Is.GreaterThan(0f));
                Assert.That(tracker.TopInset, Is.EqualTo(hud.TopInset), "The pinned recipes move down.");
                Assert.That(presenter.TopInset, Is.EqualTo(hud.TopInset), "The toasts move down.");

                // Something in another corner does not.
                fake.Rect = new Rect(0f, 0f, 300f, 300f);
                hud.UpdateTopInset();
                Assert.That(hud.TopInset, Is.EqualTo(0f));

                // A fixed inset covers games without a provider.
                hud.FixedTopInset = 120f;
                hud.UpdateTopInset();
                Assert.That(hud.TopInset, Is.EqualTo(120f));
            }
            finally
            {
                InventoryHudObstructions.Unregister(fake);
                hud.FixedTopInset = 0f;
            }
        }

        // Every Update and LateUpdate of the production UI's components, as allocation-free delegates.
        private System.Collections.Generic.List<Action> FrameMethods()
        {
            var calls = new System.Collections.Generic.List<Action>();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                                                         System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(false))
            {
                if (behaviour == null || !behaviour.isActiveAndEnabled) continue;
                string ns = behaviour.GetType().Namespace ?? string.Empty;
                if (!ns.StartsWith("MalbersAnimations.InventorySystem.V3")) continue;
                foreach (string name in new[] { "Update", "LateUpdate" })
                {
                    System.Reflection.MethodInfo method = behaviour.GetType().GetMethod(name, flags, null, Type.EmptyTypes, null);
                    if (method != null && method.ReturnType == typeof(void))
                        calls.Add((Action)Delegate.CreateDelegate(typeof(Action), behaviour, method));
                }
            }
            return calls;
        }

        // Which Update/LateUpdate allocates, so a failure names the component.
        private string Culprits(int frames)
        {
            var found = new System.Collections.Generic.List<string>();
            foreach (Action call in FrameMethods())
            {
                call();
                long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                for (int frame = 0; frame < frames; frame++) call();
                long used = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before;
                if (used != 0) found.Add($"{call.Target.GetType().Name}.{call.Method.Name} ({used} bytes)");
            }
            return found.Count == 0 ? "none when measured one at a time" : string.Join(", ", found);
        }

        private long AllocatedByFrames(int frames)
        {
            System.Collections.Generic.List<Action> calls = FrameMethods();
            foreach (Action call in calls) call(); // warm up caches and first-time layout
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            for (int frame = 0; frame < frames; frame++)
                for (int i = 0; i < calls.Count; i++) calls[i]();
            return UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before;
        }

        [UnityTest]
        public IEnumerator Performance_NoGarbagePerFrameWhileIdleDrainingOrBrowsing()
        {
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var manager = instance.GetComponentInChildren<InventoryNotificationManager>(true);
            window.Close();
            for (int i = 0; i < 20; i++) yield return null;

            // The counter must see allocations on this runtime, or zero would prove nothing.
            long probe = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            // Small objects, like a per-frame string would be.
            var junk = new object[256];
            for (int i = 0; i < junk.Length; i++) junk[i] = new byte[16];
            Assert.That(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - probe, Is.GreaterThan(0), "Allocation counter sees small objects: " + junk.Length);

            long idle = AllocatedByFrames(60);

            manager.Notify(InventoryNotificationKind.Success, "Budget", "Draining toast");
            for (int i = 0; i < 10; i++) yield return null;
            long draining = AllocatedByFrames(60);

            window.Open();
            for (int i = 0; i < 20; i++) yield return null;
            long browsing = AllocatedByFrames(60);
            System.Collections.Generic.List<Action> calls = FrameMethods();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 0; frame < 120; frame++)
                for (int i = 0; i < calls.Count; i++) calls[i]();
            double perFrame = watch.Elapsed.TotalMilliseconds / 120.0;
            window.Close();
            Assert.That(perFrame, Is.LessThan(0.5), $"The open inventory's per-frame UI code took {perFrame:0.000} ms a frame.");

            string culprits = idle != 0 || draining != 0 || browsing != 0 ? "\nAllocating now: " + Culprits(60) : string.Empty;
            Assert.That(idle, Is.Zero, $"The HUD's per-frame code allocated {idle} bytes over 60 frames (draining {draining}, window open {browsing}).{culprits}");
            Assert.That(draining, Is.Zero, $"A draining toast allocated {draining} bytes over 60 frames.");
            Assert.That(browsing, Is.Zero, $"The idle inventory window allocated {browsing} bytes over 60 frames.");
        }

        [UnityTest]
        public IEnumerator Chests_ThatNeedAKeyStayClosedUntilThePlayerCarriesIt()
        {
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            var coordinator = instance.GetComponentInChildren<InventoryChestCoordinator>(true);
            InventoryItemDefinition key = inventory.Catalog.Items.First(item => !item.Droppable && !item.Discardable && !item.Sellable);
            var chestObject = new GameObject("Locked Test Chest");
            try
            {
                var chest = chestObject.AddComponent<InventoryChest>();
                chest.SetRequiredKey(key);
                inventory.RemoveItem(key, inventory.Container.GetTotalQuantity(key.ItemId));
                Assert.That(chest.IsLocked(inventory.Container), Is.True);
                inventory.AddItem(key, 1);
                Assert.That(chest.IsLocked(inventory.Container), Is.False, "Carrying the key unlocks it.");
                chest.SetRequiredKey(null);
                Assert.That(chest.IsLocked(null), Is.False, "Chests without a key are never locked.");
                Assert.That(coordinator, Is.Not.Null);
            }
            finally
            {
                Object.Destroy(chestObject);
            }
            yield return null;
        }

        private InventoryItemDefinition testWeapon;

        private InventoryItemDefinition TestWeapon(InventoryLoadoutController loadout)
        {
            testWeapon = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            testWeapon.name = "Test Blade";
#if UNITY_EDITOR
            var serialized = new UnityEditor.SerializedObject(testWeapon);
            serialized.FindProperty("itemId").stringValue = "tests.v2.blade";
            serialized.FindProperty("displayName").stringValue = "Test Blade";
            serialized.FindProperty("stackable").boolValue = false;
            serialized.FindProperty("equipmentSlot").enumValueIndex = (int)InventoryEquipmentSlot.MainHand;
            serialized.FindProperty("equipmentSlotDefinition").objectReferenceValue = loadout.EquipmentProfile.Find(InventoryEquipmentSlot.MainHand);
            serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
            return testWeapon;
        }

        private T Ui<T>(string id) where T : Component
        {
            InventoryUIAnchor anchor = InventoryUIAnchor.Find(instance.transform, id);
            Assert.That(anchor, Is.Not.Null, "No UI anchor with ID " + id);
            return anchor.GetComponent<T>();
        }
    }
}
