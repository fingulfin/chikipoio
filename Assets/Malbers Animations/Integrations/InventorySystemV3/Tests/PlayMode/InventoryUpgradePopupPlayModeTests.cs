using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Upgrade popups in the demo scene: the Forge and the Enchanting Table open one over the station, Cancel closes only
    /// the popup, a held button can't skip it, results queue, the New item modal waits its turn, and the scroll's reward
    /// toast gives way to the popup.
    /// </summary>
    public sealed class InventoryUpgradePopupPlayModeTests
    {
        private const string Sword = "malbers.v3.demo.iron-sword";
        private IDisposable storageScope;
        private string storageRoot;
        private string preferenceNamespace;
        private InputSettings.BackgroundBehavior inputBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
            inputBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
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
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            if (popup != null) popup.CloseAll();
            InventoryStationWindowController window = Find<InventoryStationWindowController>();
            if (window != null && window.IsOpen) window.Close();
            yield return null;
            InputSystem.settings.backgroundBehavior = inputBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInputBehavior;
            PlayerPrefs.DeleteKey($"{preferenceNamespace}.Malbers.InventoryV3.InputOverrides");
            storageScope?.Dispose();
            storageScope = null;
            string expectedParent = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, "InventoryV3Tests"));
            string resolved = Path.GetFullPath(storageRoot);
            if (resolved.StartsWith(expectedParent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                Directory.Delete(resolved, true);
        }

        [UnityTest]
        public IEnumerator ForgeEnhance_ShowsThePopup_AndCancelClosesOnlyThePopup()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.iron-ore", 10).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            Assert.That(popup, Is.Not.Null, "The demo canvas has the upgrade popup.");
            var toasts = new List<InventoryNotificationEntry>();
            Find<InventoryNotificationManager>().NotificationPublished += toasts.Add;

            CloseNewItemPopups(); // items new to the save open the New item popup first
            InventoryStationWindowController window = OpenStation("Crafting Station - Forge");
            yield return null;
            window.SetTab(InventoryStationTabs.Enhance);
            window.SelectItem(inventory.FindByInstanceId(id));
            PressFocus(window);
            InventoryStationOperationResult result = window.ActivateItem();
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Upgraded), result.Message);
            yield return null;

            Assert.That(popup.IsOpen, Is.True);
            Assert.That(window.SelectedSlot, Is.EqualTo(inventory.FindByInstanceId(id)), "Still the same item while the popup shows.");
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Upgraded));
            Assert.That(popup.Current.Source, Is.EqualTo(InventoryUpgradeSource.Station));
            Assert.That(popup.View.IsOpen, Is.True);
            Assert.That(popup.View.eyebrow.text, Is.EqualTo("ENHANCED"));
            Assert.That(popup.View.title.text, Does.Contain("+1"));
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Modal));
            Assert.That(window.IsOpen, Is.True, "The station stays open underneath.");
            Assert.That(toasts.Any(entry => entry.Title == result.Message), Is.False, "The popup replaces the toast.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(popup.View.dismiss.button.gameObject), "Dismiss has focus.");

            Assert.That(popup.InputLocked, Is.True, "Just opened: a held button can't skip it.");
            Assert.That(popup.Dismiss(), Is.False);
            Assert.That(popup.IsOpen, Is.True);
            yield return new WaitForSecondsRealtime(0.4f);

            using (var driver = new InventoryControllerTestDriver("InventoryV3UpgradePopupCancel"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());
                yield return driver.PressKey(Key.Escape, 2);
            }

            Assert.That(popup.IsOpen, Is.False, "Esc closes the popup.");
            Assert.That(popup.View.IsOpen, Is.False);
            Assert.That(window.IsOpen, Is.True, "…and only the popup.");
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station));
            Assert.That(window.SelectedSlot, Is.EqualTo(inventory.FindByInstanceId(id)), "The same item is still selected.");
        }

        [UnityTest]
        public IEnumerator Crafting_ShowsTheCraftedPopup_InsteadOfTheToast()
        {
            InventoryContainer inventory = Find<InventoryV3Controller>().Container;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            var toasts = new List<InventoryNotificationEntry>();
            Find<InventoryNotificationManager>().NotificationPublished += toasts.Add;
            CloseNewItemPopups();
            InventoryStationWindowController window = OpenStation("Crafting Station - Forge");
            yield return null;
            InventoryRecipeDefinition arrows = window.VisibleRecipes.First(value => value.RecipeId == "malbers.v3.demo.recipe.forge-hunting-arrows");
            window.SelectRecipe(arrows);
            PressFocus(window);
            int before = inventory.GetTotalQuantity("malbers.v3.demo.hunting-arrows");
            Assert.That(window.Craft(false).Succeeded, Is.True);
            CloseNewItemPopups(); // arrows new to this save open the New item popup first
            yield return null;

            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.hunting-arrows"), Is.EqualTo(before + 10));
            Assert.That(popup.IsOpen, Is.True);
            Assert.That(popup.Current.Kind, Is.EqualTo(InventoryUpgradeKind.Craft));
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Crafted));
            Assert.That(popup.Current.Quantity, Is.EqualTo(10));
            Assert.That(popup.Current.Consumed, Is.Not.Empty, "The ingredients are listed.");
            Assert.That(popup.View.eyebrow.text, Is.EqualTo("CRAFTED"));
            Assert.That(popup.View.badgeText.text, Is.EqualTo("×10"));
            Assert.That(popup.View.prompts.GetGlyphText(0), Is.Not.Empty, "Dismiss shows its button or key.");
            Assert.That(toasts.Any(entry => entry.Title == "Item crafted"), Is.False, "The popup replaces the toast.");
            popup.Dismiss(true);
            yield return null;
            Assert.That(window.IsOpen, Is.True);
            Assert.That(window.SelectedRecipe, Is.SameAs(arrows), "Still on the same recipe.");
        }

        [UnityTest]
        public IEnumerator SocketTab_RuneThenRuneWord_QueueAndCount()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.rune-el", 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.rune-ith", 1).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            CloseNewItemPopups(); // items new to the save open the New item popup first
            InventoryStationWindowController window = OpenStation("Crafting Station - Forge");
            yield return null;

            window.SetTab(InventoryStationTabs.Socket);
            window.SelectItem(inventory.FindByInstanceId(id));
            Place(window, "El Rune");
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.RuneSocketed));
            Assert.That(popup.Current.Socketable.Glyph, Is.EqualTo("El"));
            Place(window, "Ith Rune");
            Assert.That(popup.Pending, Is.EqualTo(1), "The second result waits behind the first.");
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.RuneSocketed));

            Assert.That(popup.Dismiss(true), Is.True);
            yield return null;
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.RuneWordCompleted), "One popup for the word.");
            Assert.That(popup.Current.RuneWord.DisplayName, Is.EqualTo("Steel"));
            Assert.That(popup.View.counter.text, Is.EqualTo("2 / 2"));
            Assert.That(popup.View.wordBlock.gameObject.activeSelf, Is.True);
            Assert.That(popup.Dismiss(true), Is.True);
            yield return null;
            Assert.That(popup.IsOpen, Is.False);
            Assert.That(Find<InventoryUIStateCoordinator>().CurrentState, Is.EqualTo(InventoryUIScreenState.Station));
        }

        [UnityTest]
        public IEnumerator EnchantingTable_ReplacingShowsWhatWasLost()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.wood-log", 4).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            CloseNewItemPopups(); // items new to the save open the New item popup first
            InventoryStationWindowController window = OpenStation("Crafting Station - Enchanting Table");
            yield return null;

            window.SelectItem(inventory.FindByInstanceId(id));
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Frostbite"));
            PressFocus(window);
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.Enchanted));
            Assert.That(popup.View.enchantName.text, Is.EqualTo("Frostbite"));
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.EnchantmentId, Is.EqualTo("malbers.v3.demo.enchantment.frostbite"));
            popup.Dismiss(true);
            yield return null;
            Assert.That(window.SelectedSlot, Is.EqualTo(inventory.FindByInstanceId(id)), "Closing the popup keeps the same item selected.");

            for (int i = 0; i < 20 && window.View.quantityValue.text != "Ember"; i++) window.ChangeQuantity(1);
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Ember"));
            Assert.That(window.ActivateItem().Reason, Is.EqualTo(InventoryStationBlockReason.NeedsConfirmation));
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            yield return null;
            Assert.That(popup.Current.Outcome, Is.EqualTo(InventoryUpgradeOutcome.ReplacedEnchantment));
            Assert.That(popup.Current.ReplacedEnchantmentName, Is.EqualTo("Frostbite"));
            Assert.That(popup.View.replacedText.gameObject.activeSelf, Is.True);
            Assert.That(popup.View.replacedText.text, Does.Contain("Frostbite"));
        }

        [UnityTest]
        public IEnumerator PopupOff_FallsBackToAToastInTheUpgradesCategory()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.iron-ore", 10).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            popup.enabled = false;
            var toasts = new List<InventoryNotificationEntry>();
            Find<InventoryNotificationManager>().NotificationPublished += toasts.Add;
            try
            {
                CloseNewItemPopups(); // items new to the save open the New item popup first
                InventoryStationWindowController window = OpenStation("Crafting Station - Forge");
                yield return null;
                window.SetTab(InventoryStationTabs.Enhance);
                window.SelectItem(inventory.FindByInstanceId(id));
                InventoryStationOperationResult result = window.ActivateItem();
                yield return null;
                Assert.That(popup.IsOpen, Is.False);
                InventoryNotificationEntry toast = toasts.Single(entry => entry.Title == result.Message);
                Assert.That(toast.Category, Is.EqualTo(InventoryNotificationCategory.Upgrades));
                Assert.That(toast.Kind, Is.EqualTo(InventoryNotificationKind.Success));
            }
            finally
            {
                popup.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator NewItemModal_WaitsForThePopup_AndOneModalShowsAtATime()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.iron-ore", 10).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            InventoryNotificationPresenter notices = Find<InventoryNotificationPresenter>();
            InventoryKitModal firstTime = notices.GetComponentsInChildren<InventoryKitModal>(true)
                .FirstOrDefault(modal => modal.GetComponent<InventoryUIAnchor>() != null && modal.GetComponent<InventoryUIAnchor>().Id == InventoryUIIds.FirstTimeItem);
            InventoryItemDefinition fresh = controller.Catalog.Items.First(item => item != null && item.ItemId == "malbers.v3.demo.sapphire");

            CloseNewItemPopups(); // items new to the save open the New item popup first
            InventoryStationWindowController window = OpenStation("Crafting Station - Forge");
            yield return null;
            window.SetTab(InventoryStationTabs.Enhance);
            window.SelectItem(inventory.FindByInstanceId(id));
            window.ActivateItem();
            Assert.That(popup.IsOpen, Is.True);

            Assert.That(notices.RegisterAcquisition(fresh, true), Is.True, "Queued.");
            if (firstTime != null) Assert.That(firstTime.IsOpen, Is.False, "The New item modal waits while the popup shows.");
            Assert.That(popup.Dismiss(true), Is.True);
            yield return null;
            if (firstTime != null) Assert.That(firstTime.IsOpen, Is.True, "…and opens when it closes.");
            Assert.That(Find<InventoryUIStateCoordinator>().CurrentState, Is.EqualTo(InventoryUIScreenState.Modal));
            notices.CloseFirstTime();
            yield return null;
            Assert.That(Find<InventoryUIStateCoordinator>().CurrentState, Is.EqualTo(InventoryUIScreenState.Station));
            Assert.That(window.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator Scroll_ShowsThePopupInsteadOfTheRewardToast()
        {
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryItemDefinition scroll = controller.Catalog.Items.First(item => item != null && item.ItemId.Contains("frostbite-scroll"));
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem(scroll, 1).Succeeded, Is.True);
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            InventoryWindowController bag = controller.GetComponent<InventoryWindowController>();
            CloseNewItemPopups();
            bag.Open();
            yield return null;
            Assert.That(controller.UseItem(scroll.ItemId, InventoryUseSource.Bag).Status, Is.EqualTo(InventoryItemUseStatus.ChoosingTarget));
            int target = controller.Container.FindFirst(Sword);
            controller.SelectSlot(target);
            InventoryNotificationManager.Instance.ClearAll();
            var toasts = new List<InventoryNotificationEntry>();
            InventoryNotificationManager.Instance.NotificationPublished += toasts.Add;
            if (!string.IsNullOrEmpty(controller.TargetConfirmation(controller.ActivePick, target))) controller.ConfirmPick();
            Assert.That(controller.ConfirmPick().Used, Is.True);
            yield return null;

            Assert.That(popup.IsOpen, Is.True);
            Assert.That(popup.Current.Source, Is.EqualTo(InventoryUpgradeSource.ItemAction));
            Assert.That(popup.Current.Kind, Is.EqualTo(InventoryUpgradeKind.Enchant));
            Assert.That(popup.Current.Consumed.Any(cost => cost.Item == scroll), Is.True, "The scroll is listed as used.");
            Assert.That(toasts.Any(entry => entry.Body != null && entry.Body.Contains("Enchanted")), Is.False, "No reward toast for the same thing.");
            Assert.That(Find<InventoryUIStateCoordinator>().CurrentState, Is.EqualTo(InventoryUIScreenState.Modal));
            popup.Dismiss(true);
            yield return null;
            Assert.That(Find<InventoryUIStateCoordinator>().CurrentState, Is.EqualTo(InventoryUIScreenState.Inventory), "Back to the bag.");
            Assert.That(bag.IsOpen, Is.True);
        }

        /// <summary>Closes the New item popups that items new to the save opened (they hold the screen, so the upgrade popup waits).</summary>
        private static void CloseNewItemPopups()
        {
            InventoryNotificationPresenter notices = Find<InventoryNotificationPresenter>();
            for (int i = 0; i < 20 && notices != null; i++) notices.CloseFirstTime();
        }

        /// <summary>Puts focus on the station's action button, as pressing it does (the popup gives it back when it closes).</summary>
        private static void PressFocus(InventoryStationWindowController window) =>
            EventSystem.current.SetSelectedGameObject(window.View.craftButton.gameObject);

        private static void Place(InventoryStationWindowController window, string rune)
        {
            for (int i = 0; i < 6 && !window.View.quantityValue.text.Contains(rune); i++) window.ChangeQuantity(1);
            Assert.That(window.View.quantityValue.text, Does.Contain(rune));
            Assert.That(window.ActivateItem().Reason, Is.EqualTo(InventoryStationBlockReason.NeedsConfirmation), "Runes are permanent.");
            Assert.That(window.ActivateItem().Succeeded, Is.True);
        }

        private static InventoryStationWindowController OpenStation(string name)
        {
            InventoryCraftingStation station = FindAll<InventoryCraftingStation>().Single(value => value.name == name);
            station.Open();
            Assert.That(station.Window.IsOpen, Is.True);
            return station.Window;
        }

        private static T Find<T>() where T : Component => FindAll<T>().FirstOrDefault();

        private static T[] FindAll<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == SceneManager.GetActiveScene())
            .ToArray();
    }
}
