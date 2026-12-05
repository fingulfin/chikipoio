using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Integrations;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The crafting station window in the demo scene, driven by mouse, keyboard, and a synthetic gamepad.</summary>
    public sealed class InventoryStationWindowPlayModeTests
    {
        private IDisposable storageScope;
        private string storageRoot;
        private string preferenceNamespace;
        private InputSettings.BackgroundBehavior inputBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;
        private float timeScale;

        [UnitySetUp]
        public IEnumerator LoadDemo()
        {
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
            InventoryStationWindowController window = Find<InventoryStationWindowController>();
            if (window != null && window.IsOpen) window.Close();
            yield return null;
            Time.timeScale = timeScale;
            InputSystem.settings.backgroundBehavior = inputBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInputBehavior;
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
        public IEnumerator ForgeInteraction_OpensTheStationWindowAndLocksGameplay()
        {
            InventoryCraftingStation forge = Forge();
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            MalbersInventoryPlayerBridge player = Find<MalbersInventoryPlayerBridge>();
            InventoryWorldInteractable interactable = forge.GetComponent<InventoryWorldInteractable>();
            Assert.That(interactable, Is.Not.Null);
            Assert.That(interactable.Kind, Is.EqualTo(InventoryInteractionKind.Station));
            Assert.That(Find<InventoryCookingStation>().Station, Is.Not.Null, "The campfire is a crafting station now.");

            interactable.Interact();
            yield return null;

            InventoryStationWindowController window = forge.Window;
            Assert.That(window.IsOpen, Is.True);
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.Station));
            Assert.That(player.IsGameplayLocked, Is.True);
            Assert.That(window.View.title.text, Is.EqualTo("Forge"));
            Assert.That(window.VisibleRecipes.All(recipe => recipe.StationTypes.Contains(forge.StationType)), Is.True,
                "Campfire recipes do not appear at the Forge.");
            Assert.That(window.SelectedRecipe, Is.Not.Null);
            Assert.That(Find<InventoryWorkbench>().RecipeBook, Is.SameAs(Find<InventoryFeatureShowcaseController>().RecipeBook),
                "One recipe book is shared by the workbench and the legacy screens.");
            Assert.That(window.View.GetComponentsInChildren<UnityEngine.UI.Text>(true), Is.Empty, "No legacy Text components.");

            window.Close();
            yield return null;
            Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            Assert.That(player.IsGameplayLocked, Is.False);
        }

        [UnityTest]
        public IEnumerator HoldToCraft_OnlyConfirmsAFullHoldWithGamepadAndMouse()
        {
            InventoryStationWindowController window = OpenForge();
            yield return null;
            InventoryContainer inventory = Find<InventoryV3Controller>().Container;
            Select(window, "malbers.v3.demo.recipe.forge-iron-sword");
            InventoryHoldButton craft = window.View.craftButton;
            Assert.That(craft.IsInteractable(), Is.True, window.CurrentPreview?.ReasonText);
            Assert.That(craft.Duration, Is.GreaterThan(0.5f), "Hold recipes need a sustained press.");
            int swords = inventory.GetTotalQuantity("malbers.v3.demo.iron-sword");
            int crafted = 0;
            window.Crafted += result => { if (result.Succeeded) crafted++; };

            using (var driver = new InventoryControllerTestDriver("InventoryV3StationHold"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());
                // The first gamepad press switches to gamepad mode, which restores the window's first focus. Switch
                // to the next tab and back with the shoulders, then put focus on the craft button.
                yield return driver.Press(GamepadButton.RightShoulder);
                Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Enhance), "RB moves to the next tab.");
                yield return driver.Press(GamepadButton.LeftShoulder);
                Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Craft), "LB moves back.");
                Assert.That(window.SelectedRecipe.RecipeId, Is.EqualTo("malbers.v3.demo.recipe.forge-iron-sword"), "The recipe stays selected.");
                EventSystem.current.SetSelectedGameObject(craft.gameObject);

                yield return driver.PressDown(GamepadButton.South);
                Assert.That(craft.IsHolding, Is.True, "Pressing A on the craft button starts the hold.");
                driver.ReleaseGamepad();
                yield return null;
                Assert.That(craft.IsHolding, Is.False, "Releasing early cancels the hold.");
                Assert.That(crafted, Is.Zero);

                EventSystem.current.SetSelectedGameObject(craft.gameObject);
                yield return driver.PressDown(GamepadButton.South);
                float until = Time.unscaledTime + craft.Duration + 1f;
                while (crafted == 0 && Time.unscaledTime < until) yield return null;
                driver.ReleaseGamepad();
                yield return null;
            }

            Assert.That(crafted, Is.EqualTo(1), "A full hold crafts exactly once.");
            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.iron-sword"), Is.EqualTo(swords + 1));

            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(craft.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(craft.IsHolding, Is.True, "Pressing the mouse starts the hold.");
            ExecuteEvents.Execute(craft.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            Assert.That(craft.IsHolding, Is.False);
            yield return new WaitForSecondsRealtime(craft.Duration + 0.2f);
            Assert.That(crafted, Is.EqualTo(1), "Releasing the mouse early never crafts.");
        }

        [UnityTest]
        public IEnumerator Presentations_InstantCraftsAndTheMinigameScoresPerfectResults()
        {
            InventoryStationWindowController window = OpenForge();
            yield return null;
            InventoryContainer inventory = Find<InventoryV3Controller>().Container;
            InventoryWorkbench workbench = Find<InventoryWorkbench>();

            Select(window, "malbers.v3.demo.recipe.forge-hunting-arrows");
            Assert.That(window.View.craftButton.Duration, Is.Zero, "Instant recipes confirm on press.");
            int arrows = inventory.GetTotalQuantity("malbers.v3.demo.hunting-arrows");
            window.Activate();
            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.hunting-arrows"), Is.EqualTo(arrows + 10));

            workbench.RecipeCatalog.TryGet("malbers.v3.demo.recipe.forge-woodcutter-axe", out InventoryRecipeDefinition axe);
            workbench.RecipeBook.Learn(axe);
            Select(window, axe.RecipeId);
            int axes = inventory.GetTotalQuantity("malbers.v3.demo.woodcutter-axe");
            window.Activate();
            Assert.That(window.Minigame.IsRunning, Is.True, "The minigame starts instead of crafting.");
            Assert.That(window.View.minigameRoot.activeSelf, Is.True);

            window.StepBack();
            Assert.That(window.Minigame.IsRunning, Is.False, "Back cancels the minigame first.");
            Assert.That(window.IsOpen, Is.True, "…and leaves the window open.");
            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.woodcutter-axe"), Is.EqualTo(axes), "Cancelling consumes nothing.");

            window.Activate();
            float until = Time.unscaledTime + axe.CookDuration + 1f;
            while (!window.Minigame.IsInsideWindow && Time.unscaledTime < until) yield return null;
            bool perfect = false;
            window.Crafted += result => perfect = result.Succeeded;
            window.Activate();
            Assert.That(perfect, Is.True);
            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.woodcutter-axe"), Is.EqualTo(axes + 1));
        }

        [UnityTest]
        public IEnumerator TierLockedRecipes_ExplainWhyAndCannotBeCrafted()
        {
            InventoryStationWindowController window = OpenForge();
            yield return null;
            Select(window, "malbers.v3.demo.recipe.forge-hunter-armour");
            Assert.That(window.CurrentPreview.BlockReason, Is.EqualTo(InventoryStationBlockReason.StationTier));
            Assert.That(window.View.craftButton.IsInteractable(), Is.False);
            Assert.That(window.View.craftLabel.text, Is.EqualTo("Station tier too low"));
            Assert.That(window.View.reasonBox.activeSelf, Is.True);
            Assert.That(window.Craft(false).Succeeded, Is.False);
        }

        [UnityTest]
        public IEnumerator ControllerCommands_PinFilterNavigateAndBackOutOneLayerAtATime()
        {
            InventoryStationWindowController window = OpenForge();
            yield return null;
            InventoryRecipeBook book = Find<InventoryWorkbench>().RecipeBook;
            InventoryUIStateCoordinator uiState = Find<InventoryUIStateCoordinator>();
            Select(window, "malbers.v3.demo.recipe.forge-iron-sword");

            using (var driver = new InventoryControllerTestDriver("InventoryV3StationCommands"))
            {
                yield return driver.Resolve(Find<InventoryInputRouter>());

                yield return driver.Press(GamepadButton.North);
                Assert.That(book.IsPinned("malbers.v3.demo.recipe.forge-iron-sword"), Is.True, "Y pins the selected recipe.");
                InventoryPromptBar prompts = window.View.promptBar;
                Assert.That(prompts.GetGlyphText(0), Is.EqualTo("A"), "Prompts show gamepad glyphs after a gamepad press.");
                Assert.That(prompts.ShowsIcons(0), Is.True, "Bound prompts use the shared control prompt icons.");
                Assert.That(window.View.focusFrame.IsVisible, Is.True, "The focus frame shows for gamepad play.");
                Assert.That(prompts.GetIcons(0).Select(icon => icon.name), Is.EqualTo(new[] { "buttonSouth" }));
                Assert.That(prompts.GetIcons(3).Select(icon => icon.name), Is.EqualTo(new[] { "leftTrigger", "rightTrigger" }),
                    "The quantity prompt shows both of its controls.");
                yield return driver.PressKey(Key.T);
                Assert.That(book.IsPinned("malbers.v3.demo.recipe.forge-iron-sword"), Is.False, "T unpins it.");
                Assert.That(prompts.GetIcons(0).Select(icon => icon.name), Is.EqualTo(new[] { "enter" }), "Keyboard input switches the icons.");
                Assert.That(prompts.GetIcons(1).Select(icon => icon.name), Is.EqualTo(new[] { "keyboard_t" }));
                Assert.That(window.View.focusFrame.IsVisible, Is.False, "Keyboard play hides the focus frame.");

                yield return driver.Press(GamepadButton.West);
                Assert.That(window.Filter, Is.EqualTo(InventoryStationRecipeFilter.Craftable), "X cycles the filter.");
                yield return driver.Press(GamepadButton.West);
                Assert.That(window.Filter, Is.EqualTo(InventoryStationRecipeFilter.Pinned));
                Assert.That(window.VisibleRecipes, Is.Empty);
                Assert.That(window.View.listEmpty.gameObject.activeSelf, Is.True);
                yield return driver.Press(GamepadButton.West);
                Assert.That(window.Filter, Is.EqualTo(InventoryStationRecipeFilter.All));

                Select(window, "malbers.v3.demo.recipe.forge-hunting-arrows");
                int before = window.Quantity;
                yield return PullTrigger(driver, right: true);
                Assert.That(window.Quantity, Is.EqualTo(before + 1), "RT raises the quantity.");
                yield return PullTrigger(driver, right: false);
                Assert.That(window.Quantity, Is.EqualTo(before));

                InventoryStationRecipeRow row = window.View.listContent.GetComponentsInChildren<InventoryStationRecipeRow>()
                    .First(value => value.recipe != null && value.recipe.RecipeId == "malbers.v3.demo.recipe.forge-hunting-arrows");
                Selectable right = row.button.navigation.selectOnRight;
                Assert.That(right, Is.Not.Null, "Moving right from a recipe enters the footer.");
                Assert.That(right.transform.IsChildOf(window.View.footerGroup.transform), Is.True);

                window.Activate();
                window.Activate();
                window.Activate();
                Assert.That(window.Minigame.IsRunning, Is.False, "Instant recipes never start the minigame.");
                // Each craft queued a Crafted popup; B on a popup closes only the popup (InventoryUpgradePopupPlayModeTests).
                Find<InventoryUpgradePopupPresenter>().CloseAll();
                yield return null;

                yield return driver.Press(GamepadButton.East);
                Assert.That(window.IsOpen, Is.False, "B closes the window.");
                Assert.That(uiState.CurrentState, Is.EqualTo(InventoryUIScreenState.NothingOpen));
            }
        }

        [UnityTest]
        public IEnumerator StationAddons_RaiseTheTierAndFirstPickupTeachesRecipes()
        {
            InventoryCraftingStation forge = Forge();
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            Assert.That(forge.CurrentTier, Is.EqualTo(1));

            var trough = new GameObject("Test Quenching Trough");
            try
            {
                trough.transform.position = forge.transform.position + Vector3.right;
                trough.AddComponent<InventoryStationAddon>().Configure(forge.StationType);
                Assert.That(forge.CurrentTier, Is.EqualTo(2), "An add-on in range raises the tier.");
                InventoryStationWindowController window = OpenForge();
                yield return null;
                Select(window, "malbers.v3.demo.recipe.forge-hunter-armour");
                Assert.That(window.CurrentPreview.BlockReason, Is.Not.EqualTo(InventoryStationBlockReason.StationTier));
                Assert.That(window.View.subtitle.text, Does.StartWith("Tier II"));
                window.Close();

                trough.transform.position = forge.transform.position + Vector3.right * (forge.AddonRadius + 5f);
                Assert.That(forge.CurrentTier, Is.EqualTo(1), "Add-ons out of range do not count.");
            }
            finally
            {
                UnityEngine.Object.Destroy(trough);
            }

            Assert.That(workbench.RecipeBook.IsLearned("malbers.v3.demo.recipe.forge-woodcutter-axe"), Is.False);
            Assert.That(Find<InventoryV3Controller>().AddItem("malbers.v3.demo.iron-ore", 1).Succeeded, Is.True);
            Assert.That(workbench.RecipeBook.IsLearned("malbers.v3.demo.recipe.forge-woodcutter-axe"), Is.True,
                "Acquiring iron ore teaches the axe through the scene's workbench.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PinnedTracker_CountsGatheringTicksWhenReadyAndNeverTakesFocus()
        {
            const string Sword = "malbers.v3.demo.recipe.forge-iron-sword";
            const string Ore = "malbers.v3.demo.iron-ore";
            InventoryPinnedRecipeTracker tracker = Find<InventoryPinnedRecipeTracker>();
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            Assert.That(tracker, Is.Not.Null, "The demo canvas has no pinned recipe tracker.");
            tracker.CompletedHoldSeconds = 0.05f;
            yield return null;

            // Three of the four ore the sword needs.
            int ore = inventory.Container.GetTotalQuantity(Ore);
            Assert.That(inventory.Container.Remove(Ore, ore - 3, null).Succeeded, Is.True);
            Assert.That(tracker.IsVisible, Is.False, "Nothing pinned, nothing shown.");
            workbench.RecipeCatalog.TryGet(Sword, out InventoryRecipeDefinition sword);
            workbench.RecipeBook.SetPinned(sword, true);
            Assert.That(tracker.ShownRecipeIds, Is.EqualTo(new[] { Sword }));
            Assert.That(tracker.IsVisible, Is.True);
            Assert.That(tracker.GetShownText(Sword), Does.Contain("Iron Ore").And.Contain("3 / 4"));
            Assert.That(tracker.IsShownReady(Sword), Is.False);
            Assert.That(tracker.QueuedBeats, Is.Zero, "A new pin shows its state without a moment.");

            var played = new List<InventoryTrackerBeat>();
            tracker.BeatPlayed += played.Add;
            Assert.That(inventory.AddItem(Ore, 1).Succeeded, Is.True);
            float until = Time.unscaledTime + 3f;
            while (played.Count == 0 && Time.unscaledTime < until) yield return null;
            Assert.That(played.Select(beat => beat.Type), Is.EqualTo(new[] { InventoryTrackerBeatType.Complete }),
                "Gathering the last ore ticks the recipe.");
            Assert.That(tracker.IsShownReady(Sword), Is.True);
            Assert.That(tracker.GetShownText(Sword), Does.Contain("4 / 4"));

            // Crafting at the forge uses the ore. The moment waits until the window closes.
            var titles = new List<string>();
            Find<InventoryNotificationManager>().NotificationPublished += entry => titles.Add(entry.Title);
            InventoryStationWindowController window = OpenForge();
            yield return null;
            Assert.That(tracker.IsVisible, Is.False, "The tracker hides while a screen is open.");
            Select(window, Sword);
            Assert.That(window.Craft(false).Succeeded, Is.True);
            // The Crafted popup tells the player now (it replaces the "Item crafted" toast).
            InventoryUpgradePopupPresenter popup = Find<InventoryUpgradePopupPresenter>();
            Assert.That(popup.IsOpen || popup.Pending > 0, Is.True, "Crafting shows the Crafted popup.");
            Assert.That(titles, Does.Not.Contain("Item crafted"));
            yield return null;
            Assert.That(tracker.QueuedBeats, Is.EqualTo(1));
            Assert.That(tracker.IsShownReady(Sword), Is.True, "Moments wait while the screen is open.");

            popup.CloseAll();
            window.Close();
            until = Time.unscaledTime + 3f;
            while (played.Count < 2 && Time.unscaledTime < until) yield return null;
            Assert.That(played.Last().Type, Is.EqualTo(InventoryTrackerBeatType.Progress));
            Assert.That(tracker.IsShownReady(Sword), Is.False);
            Assert.That(tracker.GetShownText(Sword), Does.Contain("0 / 4"));

            Assert.That(tracker.GetComponentsInChildren<Selectable>(true), Is.Empty, "The tracker has nothing to select.");
            Assert.That(tracker.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget), Is.True,
                "The tracker never blocks the pointer.");
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Assert.That(selected == null || !selected.transform.IsChildOf(tracker.transform), Is.True);

            workbench.RecipeBook.SetPinned(sword, false);
            Assert.That(tracker.ShownRecipeIds, Is.Empty);
            Assert.That(tracker.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator TimedRecipes_QueueFinishIntoTheTrayAndCatchUpAfterLoading()
        {
            const string Pauldron = "malbers.v3.demo.recipe.forge-scout-pauldron";
            const string Ore = "malbers.v3.demo.iron-ore";
            const string Wood = "malbers.v3.demo.wood-log";
            const string Output = "malbers.v3.demo.scout-pauldron";
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            InventoryContainer inventory = Find<InventoryV3Controller>().Container;
            InventoryCurrencyLedger gold = workbench.Ledger;
            var clock = new FakeClock { Now = 5000.0 };
            workbench.SetClock(clock);
            var titles = new List<string>();
            Find<InventoryNotificationManager>().NotificationPublished += entry => titles.Add(entry.Title);

            InventoryStationWindowController window = OpenForge();
            yield return null;
            Assert.That(window.StationHasQueue, Is.True);
            Assert.That(window.View.queueRoot.gameObject.activeSelf, Is.True, "Queue stations show the queue panel.");
            Select(window, Pauldron);
            Assert.That(window.SelectedQueues, Is.True);
            Assert.That(window.View.craftLabel.text, Is.EqualTo("Hold to queue"));
            Assert.That(window.View.promptBar.Entries[0].label, Is.EqualTo("Hold to queue"));
            int ore = inventory.GetTotalQuantity(Ore), wood = inventory.GetTotalQuantity(Wood);
            long balance = gold.GetBalance("malbers.v3.currency.gold");

            window.ChangeQuantity(1);
            Assert.That(window.Enqueue().Succeeded, Is.True);
            InventoryCraftQueue queue = window.Queue;
            Assert.That(queue.Jobs.Single().UnitsTotal, Is.EqualTo(2));
            Assert.That(inventory.GetTotalQuantity(Ore), Is.EqualTo(ore - 4), "Queuing moves the ingredients into the station.");
            Assert.That(inventory.GetTotalQuantity(Wood), Is.EqualTo(wood - 2));
            Assert.That(queue.Held.GetTotalQuantity(Ore), Is.EqualTo(4));
            Assert.That(gold.GetBalance("malbers.v3.currency.gold"), Is.EqualTo(balance - 10));
            Assert.That(titles, Does.Contain("Order queued"));
            yield return null;
            InventoryStationQueueRow row = window.View.queueRowsRoot.GetComponentsInChildren<InventoryStationQueueRow>().Single();
            Assert.That(row.title.text, Does.Contain("Scout Pauldron").And.Contain("0 / 2"));

            clock.Now += 9.0;
            yield return null;
            Assert.That(queue.Jobs.Single().UnitsDone, Is.EqualTo(1), "The workbench ticks its queues every frame.");
            Assert.That(queue.Tray.GetTotalQuantity(Output), Is.EqualTo(1));
            window.Close();
            InventoryStationQueueWidget widget = Find<InventoryStationQueueWidget>();
            widget.Refresh();
            Assert.That(widget.IsVisible, Is.True, "The HUD shows queued work once the window closes.");
            Assert.That(widget.GetLineText(0), Does.Contain("Forge").And.Contain("Scout Pauldron 2/2"));
            Assert.That(widget.GetComponentsInChildren<Selectable>(true), Is.Empty);

            InventoryPersistenceCoordinator persistence = Find<InventoryPersistenceCoordinator>();
            Assert.That(persistence.Save().Succeeded, Is.True);
            // Change live state after saving: collect the tray. Loading must bring the tray item back.
            Assert.That(workbench.CollectAll(ForgeStationId()), Is.EqualTo(1));
            int carried = inventory.GetTotalQuantity(Output);

            // Twenty seconds pass while "closed", enough for the second unit. Loading applies them after it commits.
            workbench.SetClock(new FakeClock { Now = clock.Now + 20.0 });
            InventoryPersistenceResult loaded = persistence.Load();
            Assert.That(loaded.Succeeded, Is.True, loaded.Message);
            queue = workbench.GetQueue(ForgeStationId());
            Assert.That(queue.Jobs, Is.Empty, "Offline progress finished the order.");
            Assert.That(queue.Tray.GetTotalQuantity(Output), Is.EqualTo(2));
            Assert.That(inventory.GetTotalQuantity(Output), Is.EqualTo(carried - 1), "The collected item returns to the tray it was saved in.");
            Assert.That(titles, Does.Contain("Crafting finished"));

            window = OpenForge();
            yield return null;
            Select(window, Pauldron);
            ore = inventory.GetTotalQuantity(Ore);
            Assert.That(window.Enqueue().Succeeded, Is.True);
            Assert.That(window.CancelOrder(window.Queue.Jobs.Single().JobId).Succeeded, Is.True);
            Assert.That(inventory.GetTotalQuantity(Ore), Is.EqualTo(ore), "Cancelling returns the ingredients.");
            Assert.That(window.CollectAll(), Is.EqualTo(2));
            Assert.That(window.Queue.HasWork, Is.False);
        }

        [UnityTest]
        public IEnumerator InstanceStats_FollowEquipModifyBreakAndUnequipAndSurviveDropping()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>();
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryInstanceStats stats = Find<InventoryInstanceStats>();
            Assert.That(stats, Is.Not.Null, "The canvas applies instance stats.");
            var probeObject = new GameObject("Stat Probe");
            var probe = probeObject.AddComponent<StatProbe>();
            var blade = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            try
            {
                blade.EditorSetData("test.runeblade", "Runeblade", string.Empty, null, InventoryItemCategory.Weapon, InventoryItemRarity.Rare,
                    false, 1, 1f, false, true, string.Empty, InventoryEquipmentSlot.MainHand, true, true, 0, 0, 100);
                blade.EditorSetWorkbenchRules(sockets: 1, enhance: true, maxLevel: 5, stats: InventoryStatBlock.Of("Strength", 10f));
                stats.Configure(inventory, loadout, probeObject);
                stats.SetRules(new ProbeRules());
                yield return null;

                InventoryOperationResult added = inventory.Container.Add(blade, 1);
                Assert.That(added.Succeeded, Is.True, "Add: " + added.Message);
                string id = inventory.Container.GetSlot(inventory.Container.FindFirst("test.runeblade")).InstanceId;
                InventoryLoadoutOperationResult equipped = loadout.Equipment.Equip(blade, id, loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand));
                Assert.That(equipped.Succeeded, Is.True, "Equip: " + equipped.Message);
                Assert.That(probe.Get("Strength"), Is.EqualTo(10f).Within(0.001f), "Equipping applies base stats.");

                inventory.Container.SetModifications(id, InventoryItemModifications.None.WithEnhancementLevel(2).WithGem(0, "ruby"));
                Assert.That(probe.Get("Strength"), Is.EqualTo(12f).Within(0.001f), "Enhancing an equipped item reapplies its stats.");
                Assert.That(probe.Get("Fire"), Is.EqualTo(3f).Within(0.001f));
                inventory.Container.SetDurability(id, 0);
                Assert.That(probe.Get("Strength"), Is.EqualTo(0f).Within(0.001f), "A broken item contributes nothing.");
                inventory.Container.SetDurability(id, 60);
                Assert.That(probe.Get("Strength"), Is.EqualTo(12f).Within(0.001f));

                string slot = loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand);
                InventoryLoadoutOperationResult unequipped = loadout.Equipment.Unequip(slot);
                Assert.That(unequipped.Succeeded, Is.True, "Unequip: " + unequipped.Message);
                Assert.That(probe.Get("Strength"), Is.EqualTo(0f).Within(0.0001f), "Unequipping returns exactly to baseline.");
                Assert.That(probe.Get("Fire"), Is.EqualTo(0f).Within(0.0001f));

                InventoryItemModifications mods = inventory.Container.GetSlot(inventory.Container.FindByInstanceId(id)).Modifications;
                inventory.SelectSlot(inventory.Container.FindByInstanceId(id));
                inventory.DropSelectedItem();
                Assert.That(inventory.Container.ContainsInstance(id), Is.False);
                InventoryWorldItem dropped = FindAll<InventoryWorldItem>().Single(value => value.InstanceId == id);
                Assert.That(dropped.Modifications, Is.EqualTo(mods), "The dropped item keeps its modifications.");
                InventoryOperationResult picked = dropped.PickUpInto(inventory);
                Assert.That(picked.Succeeded, Is.True, "Pick up: " + picked.Message);
                Assert.That(inventory.Container.GetSlot(inventory.Container.FindByInstanceId(id)).Modifications, Is.EqualTo(mods),
                    "Picking it up again restores them.");
            }
            finally
            {
                UnityEngine.Object.Destroy(probeObject);
            }
        }

        [UnityTest]
        public IEnumerator SalvageAndRepairTabs_RunFromTheForgeWindow()
        {
            const string Sword = "malbers.v3.demo.iron-sword";
            const string Ore = "malbers.v3.demo.iron-ore";
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            InventoryLoadoutController loadout = Find<InventoryLoadoutController>();
            InventoryCurrencyLedger gold = Find<InventoryWorkbench>().Ledger;
            InventoryStationWindowController window = OpenForge();
            yield return null;
            Assert.That(window.Tabs, Is.EqualTo(new[] { InventoryStationTabs.Craft, InventoryStationTabs.Enhance, InventoryStationTabs.Socket,
                InventoryStationTabs.Salvage, InventoryStationTabs.Repair }));

            // Repair one damaged sword.
            Assert.That(controller.AddItem(Sword, 2).Succeeded, Is.True);
            string[] swords = inventory.Slots.Where(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).Select(slot => slot.InstanceId).ToArray();
            inventory.SetDurability(swords[0], 30);
            window.SetTab(InventoryStationTabs.Repair);
            Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Repair));
            Assert.That(window.View.queueRoot.gameObject.activeSelf, Is.False, "The queue belongs to the Craft tab.");
            window.SelectItem(inventory.FindByInstanceId(swords[0]));
            InventoryItemOperationPreview repair = window.CurrentItemPreview;
            Assert.That(repair.CanExecute, Is.True, repair.ReasonText);
            long cost = repair.Costs.Single().Amount;
            long balance = gold.GetBalance("malbers.v3.currency.gold");
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(swords[0])).Durability, Is.EqualTo(repair.Item.MaxDurability));
            Assert.That(gold.GetBalance("malbers.v3.currency.gold"), Is.EqualTo(balance - cost));

            inventory.SetDurability(swords[0], 50);
            inventory.SetDurability(swords[1], 60);
            Assert.That(window.ActivateBulk().Succeeded, Is.True, "Repair all needs no confirmation.");
            Assert.That(swords.All(id => inventory.GetSlot(inventory.FindByInstanceId(id)).Durability == repair.Item.MaxDurability), Is.True);

            // Salvage: equipped items are refused; a runed item asks for confirmation first.
            window.CycleTab(-1);
            Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Salvage));
            Assert.That(loadout.Equipment.Equip(repair.Item, swords[0], loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.MainHand)).Succeeded, Is.True);
            window.SelectItem(inventory.FindByInstanceId(swords[0]));
            Assert.That(window.CurrentItemPreview.BlockReason, Is.EqualTo(InventoryStationBlockReason.Equipped));
            Assert.That(window.View.craftButton.IsInteractable(), Is.False);

            inventory.SetModifications(swords[1], InventoryItemModifications.None.WithRuneAdded("rune.el"));
            window.SelectItem(inventory.FindByInstanceId(swords[1]));
            int ore = inventory.GetTotalQuantity(Ore);
            Assert.That(window.ActivateItem().Reason, Is.EqualTo(InventoryStationBlockReason.NeedsConfirmation));
            Assert.That(window.AwaitingConfirmation, Is.True);
            Assert.That(window.View.reasonText.text, Does.Contain("Runes destroyed"));
            window.StepBack();
            Assert.That(window.AwaitingConfirmation, Is.False, "Back cancels the confirmation first.");
            Assert.That(window.IsOpen, Is.True);
            window.ActivateItem();
            InventoryStationOperationResult salvaged = window.ActivateItem();
            Assert.That(salvaged.Succeeded, Is.True, salvaged.Message);
            Assert.That(inventory.ContainsInstance(swords[1]), Is.False);
            Assert.That(inventory.GetTotalQuantity(Ore), Is.GreaterThan(ore));
            Assert.That(inventory.ContainsInstance(swords[0]), Is.True, "The equipped sword is untouched.");
        }

        [UnityTest]
        public IEnumerator EnhanceTab_RaisesTheLevelAndOffersTheWardingCharm()
        {
            const string Sword = "malbers.v3.demo.iron-sword";
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.warding-charm", 2).Succeeded, Is.True, "The Warding Charm is a demo item.");
            Assert.That(controller.AddItem("malbers.v3.demo.iron-ore", 10).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryStationWindowController window = OpenForge();
            yield return null;

            window.SetTab(InventoryStationTabs.Enhance);
            Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Enhance));
            window.SelectItem(inventory.FindByInstanceId(id));
            Assert.That(window.CurrentItemPreview.CanExecute, Is.True, window.CurrentItemPreview.ReasonText);
            Assert.That(window.CurrentItemPreview.SuccessChance, Is.EqualTo(1f), "The default profile's first level always succeeds.");
            Assert.That(window.View.quantityValue.gameObject.activeSelf, Is.True, "The protection choice sits on the quantity buttons.");
            Assert.That(window.View.quantityValue.text, Is.EqualTo("No protection"));
            window.ChangeQuantity(1);
            Assert.That(window.View.quantityValue.text, Does.StartWith("Warding Charm"));
            window.ChangeQuantity(1);

            InventoryStationOperationResult result = window.ActivateItem();
            Assert.That(result.EnhancementOutcome, Is.EqualTo(InventoryEnhancementOutcome.Upgraded), result.Message);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.EnhancementLevel, Is.EqualTo(1));
            Assert.That(window.View.detailTitle.text, Is.EqualTo("Iron Sword +1"));
            Assert.That(inventory.GetTotalQuantity("malbers.v3.demo.warding-charm"), Is.EqualTo(2), "An unused charm stays in the bag.");
        }

        [UnityTest]
        public IEnumerator SocketTab_SetsGemsAndConfirmsPermanentRunes()
        {
            const string Sword = "malbers.v3.demo.iron-sword";
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.chipped-ruby", 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.rune-el", 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.rune-ith", 1).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            InventoryStationWindowController window = OpenForge();
            yield return null;

            window.SetTab(InventoryStationTabs.Socket);
            window.SelectItem(inventory.FindByInstanceId(id));
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Socket Chipped Ruby"), "Choices sit on the quantity buttons.");
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.GemIds[0], Is.EqualTo("malbers.v3.demo.socketable.chipped-ruby"));

            for (int i = 0; i < 4 && !window.View.quantityValue.text.Contains("El Rune"); i++) window.ChangeQuantity(1);
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Place rune El Rune"));
            Assert.That(window.ActivateItem().Reason, Is.EqualTo(InventoryStationBlockReason.NeedsConfirmation), "Runes are permanent.");
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            for (int i = 0; i < 4 && !window.View.quantityValue.text.Contains("Ith Rune"); i++) window.ChangeQuantity(1);
            Assert.That(window.CurrentItemPreview.Facts, Has.Some.Contains("Spells Steel"));
            window.ActivateItem();
            Assert.That(window.ActivateItem().Message, Does.Contain("Steel"));
            Assert.That(window.View.detailTitle.text, Is.EqualTo("Iron Sword · Steel"));
        }

        [UnityTest]
        public IEnumerator EnchantingTable_AppliesReplacesAndExpiresEnchantments()
        {
            const string Sword = "malbers.v3.demo.iron-sword";
            InventoryV3Controller controller = Find<InventoryV3Controller>();
            InventoryContainer inventory = controller.Container;
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            Assert.That(controller.AddItem(Sword, 1).Succeeded, Is.True);
            Assert.That(controller.AddItem("malbers.v3.demo.wood-log", 2).Succeeded, Is.True);
            string id = inventory.Slots.Last(slot => !slot.IsEmpty && slot.Definition.ItemId == Sword).InstanceId;
            var titles = new List<string>();
            Find<InventoryNotificationManager>().NotificationPublished += entry => titles.Add(entry.Title);

            InventoryCraftingStation table = FindAll<InventoryCraftingStation>().Single(value => value.name == "Crafting Station - Enchanting Table");
            table.Open();
            yield return null;
            InventoryStationWindowController window = table.Window;
            Assert.That(window.IsOpen, Is.True);
            Assert.That(window.Tabs, Is.EqualTo(new[] { InventoryStationTabs.Enchant }), "The table only enchants.");
            Assert.That(window.ActiveTab, Is.EqualTo(InventoryStationTabs.Enchant));
            Assert.That(window.View.queueRoot.gameObject.activeSelf, Is.False);

            window.SelectItem(inventory.FindByInstanceId(id));
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Frostbite"));
            Assert.That(window.ActivateItem().Succeeded, Is.True, window.CurrentItemPreview?.ReasonText);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.EnchantmentId, Is.EqualTo("malbers.v3.demo.enchantment.frostbite"));

            window.ChangeQuantity(1);
            Assert.That(window.View.quantityValue.text, Is.EqualTo("Keen Edge"));
            Assert.That(window.ActivateItem().Reason, Is.EqualTo(InventoryStationBlockReason.NeedsConfirmation), "Replacing loses Frostbite.");
            Assert.That(window.View.reasonText.text, Does.Contain("Replaces Frostbite"));
            Assert.That(window.ActivateItem().Succeeded, Is.True);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.EnchantmentUsesRemaining, Is.EqualTo(25));

            Assert.That(workbench.TickEnchantmentUse(id, 25), Is.Zero);
            Assert.That(inventory.GetSlot(inventory.FindByInstanceId(id)).Modifications.HasEnchantment, Is.False);
            Assert.That(titles, Does.Contain("Enchantment faded"));
        }

        [UnityTest]
        public IEnumerator MalbersProgressionSample_LevelsFromAMalbersStat()
        {
            GameObject player = GameObject.Find("Steve Player (Inventory V3)");
            MalbersAnimations.Stats stats = player.GetComponentInChildren<MalbersAnimations.Stats>(true);
            Assert.That(stats, Is.Not.Null);
            yield return null;
            var progression = player.AddComponent<MalbersCraftingProgression>();
            // The demo has no XP stat, so this borrows Attack (maximum 10) to exercise real Malbers stats.
            progression.Configure(stats, new[]
            {
                new MalbersCraftingProgression.Discipline { disciplineId = "smithing", statName = "Attack", xpPerLevel = 4f, maxLevel = 50, qualityPerLevel = 0.1f }
            });
            stats.Stat_Get("Attack").Value = 2f;
            Assert.That(progression.GetLevel("smithing"), Is.Zero);
            progression.AwardXp("smithing", 4);
            Assert.That(stats.Stat_Get("Attack").Value, Is.EqualTo(6f).Within(0.001f), "XP goes into the stat.");
            Assert.That(progression.GetLevel("smithing"), Is.EqualTo(1));
            Assert.That(progression.GetQualityBonus("smithing"), Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(progression.GetLevel("alchemy"), Is.Zero, "Unknown disciplines have no level.");
            UnityEngine.Object.Destroy(progression);
        }

        [UnityTest]
        public IEnumerator DemoStations_SmelterQueuesIngotsAndBellowsRaiseTheForge()
        {
            InventoryCraftingStation smelter = FindAll<InventoryCraftingStation>().Single(value => value.name == "Crafting Station - Smelter");
            InventoryWorkbench workbench = Find<InventoryWorkbench>();
            var clock = new FakeClock { Now = 100.0 };
            workbench.SetClock(clock);
            smelter.Open();
            yield return null;
            InventoryStationWindowController window = smelter.Window;
            Assert.That(window.Tabs, Is.EqualTo(new[] { InventoryStationTabs.Craft }));
            Assert.That(window.StationHasQueue, Is.True);
            Assert.That(window.SelectedRecipe.RecipeId, Is.EqualTo("malbers.v3.demo.recipe.smelt-iron-ingot"));
            Assert.That(window.SelectedQueues, Is.True, "Smelting is timed.");
            Assert.That(window.Enqueue().Succeeded, Is.True);
            clock.Now += 6.0;
            yield return null;
            Assert.That(window.Queue.Tray.GetTotalQuantity("malbers.v3.demo.iron-ingot"), Is.EqualTo(1));
            window.Close();

            InventoryStationAddon bellows = FindAll<InventoryStationAddon>().Single(value => value.name == "Forge Bellows (add-on)");
            Assert.That(bellows.gameObject.activeSelf, Is.False, "The demo ships with the bellows off.");
            Assert.That(Forge().CurrentTier, Is.EqualTo(1));
            bellows.gameObject.SetActive(true);
            Assert.That(Forge().CurrentTier, Is.EqualTo(2), "Switching the bellows on raises the Forge to tier II.");
            bellows.gameObject.SetActive(false);
        }

        private sealed class ProbeRules : IInventoryModificationRules
        {
            public float EnhancementMultiplierPerLevel => 0.1f;
            public InventoryStatBlock GetEnhancementBonus(InventoryItemDefinition item, int level) => null;
            public InventoryStatBlock GetGemStats(string gemId) => InventoryStatBlock.Of("Fire", 3f);
            public InventoryStatBlock GetRuneStats(string runeId) => null;
            public InventoryStatBlock GetRuneWordBonus(InventoryItemDefinition item, IReadOnlyList<string> runeIds) => null;
            public InventoryStatBlock GetEnchantmentStats(string enchantmentId) => null;
            public InventoryItemDefinition GetSocketableItem(string socketableId) => null;
            public string GetDisplayName(string id) => id;
        }

        private sealed class StatProbe : MonoBehaviour, IInventoryStatReceiver
        {
            private readonly Dictionary<string, float> values = new Dictionary<string, float>();
            public float Get(string statId) => values.TryGetValue(statId, out float value) ? value : 0f;
            public bool CanModifyStat(string statId, InventoryStatOperation operation, float value, out string reason) { reason = null; return true; }
            public void ModifyStat(string statId, InventoryStatOperation operation, float value) => values[statId] = Get(statId) + value;
        }

        private static string ForgeStationId() => Forge().StationId;

        private sealed class FakeClock : IInventoryGameClock
        {
            public double Now { get; set; }
        }

        private static IEnumerator PullTrigger(InventoryControllerTestDriver driver, bool right)
        {
            InputSystem.QueueStateEvent(driver.Gamepad, right ? new GamepadState { rightTrigger = 1f } : new GamepadState { leftTrigger = 1f });
            InputSystem.Update();
            yield return null;
            driver.ReleaseGamepad();
            yield return null;
        }

        private static InventoryCraftingStation Forge() =>
            FindAll<InventoryCraftingStation>().Single(value => value.name == "Crafting Station - Forge");

        private static InventoryStationWindowController OpenForge()
        {
            InventoryCraftingStation forge = Forge();
            forge.Open();
            Assert.That(forge.Window.IsOpen, Is.True);
            return forge.Window;
        }

        private static void Select(InventoryStationWindowController window, string recipeId)
        {
            InventoryRecipeDefinition recipe = window.VisibleRecipes.FirstOrDefault(value => value.RecipeId == recipeId);
            Assert.That(recipe, Is.Not.Null, $"Recipe '{recipeId}' is not listed.");
            window.SelectRecipe(recipe);
            Assert.That(window.SelectedRecipe, Is.SameAs(recipe));
        }

        private static T Find<T>() where T : Component => FindAll<T>().FirstOrDefault();

        private static T[] FindAll<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(value => value != null && value.gameObject.scene == SceneManager.GetActiveScene())
            .ToArray();
    }
}
