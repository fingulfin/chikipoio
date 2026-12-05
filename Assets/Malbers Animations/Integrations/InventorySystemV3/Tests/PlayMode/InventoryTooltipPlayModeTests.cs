using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Tooltips in the production UI v2 prefab, driven by pointer events (plan TOOLTIPS_PLAN.md, rows TT01–TT15).</summary>
    public sealed class InventoryTooltipPlayModeTests
    {
        private const string PrefabPath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/InventoryV3ProductionUI_v2.prefab";

        private IDisposable storageScope;
        private string storageRoot;
        private GameObject instance;
        private Scene scene;
        private CursorLockMode cursorLock;
        private bool cursorVisible;
        private InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;

        [UnitySetUp]
        public IEnumerator CreateUi()
        {
            cursorLock = Cursor.lockState;
            cursorVisible = Cursor.visible;
            // Synthetic devices reach the game whether or not the editor has focus (as in the other UI fixtures).
            editorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            string identity = Guid.NewGuid().ToString("N");
            storageRoot = Path.Combine(Application.temporaryCachePath, "InventoryV3Tests", identity);
            Directory.CreateDirectory(storageRoot);
            storageScope = InventoryStorageEnvironment.PushScope(storageRoot, $"InventoryV3.Tests.{identity}");
            scene = SceneManager.CreateScene("Inventory V3 Tooltips " + identity);
            SceneManager.SetActiveScene(scene);
            new GameObject("Camera", typeof(Camera)).tag = "MainCamera";
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.That(prefab, Is.Not.Null);
            instance = Object.Instantiate(prefab);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator DestroyUi()
        {
            if (instance != null) Object.Destroy(instance);
            yield return null;
            if (scene.IsValid()) yield return SceneManager.UnloadSceneAsync(scene);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInputBehavior;
            storageScope?.Dispose();
            storageScope = null;
            if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, true);
        }

        private static PointerEventData Pointer(Component over)
        {
            var rect = (RectTransform)over.transform;
            Canvas canvas = over.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(camera, rect.position) };
        }

        private static IEnumerator Hover(InventoryTooltipTrigger trigger, InventoryTooltipPresenter presenter)
        {
            ExecuteEvents.Execute(trigger.gameObject, Pointer(trigger), ExecuteEvents.pointerEnterHandler);
            float until = Time.unscaledTime + (presenter.Theme != null ? presenter.Theme.TooltipDelay : 0.35f) + 0.5f;
            while (!presenter.IsShowing && Time.unscaledTime < until) yield return null;
        }

        private InventoryTooltipTrigger OccupiedBagSlot(out InventorySlotState state)
        {
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            foreach (InventorySlotView view in instance.GetComponentsInChildren<InventorySlotView>(true))
            {
                int index = inventory.GetContainerIndexForVisibleSlot(view.SlotIndex);
                InventorySlotState slot = index >= 0 ? inventory.Container.GetSlot(index) : null;
                if (slot == null || slot.IsEmpty || !view.gameObject.activeInHierarchy) continue;
                state = slot;
                return view.GetComponent<InventoryTooltipTrigger>();
            }
            state = null;
            return null;
        }

        [UnityTest]
        public IEnumerator HoveringABagSlot_ShowsItsItemAfterTheDelay_BesideIt_AndHidesOnExit()
        {
            Cursor.lockState = CursorLockMode.None;
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var presenter = instance.GetComponentInChildren<InventoryTooltipPresenter>(true);
            window.Open();
            yield return null;
            InventoryTooltipTrigger trigger = OccupiedBagSlot(out InventorySlotState state);
            Assert.That(trigger, Is.Not.Null, "Bag slots have tooltips.");
            Assert.That(trigger.Kind, Is.EqualTo(InventoryTooltipKind.Item));

            ExecuteEvents.Execute(trigger.gameObject, Pointer(trigger), ExecuteEvents.pointerEnterHandler);
            yield return null;
            Assert.That(presenter.IsShowing, Is.False, "Nothing shows before the delay.");
            yield return Hover(trigger, presenter);
            Assert.That(presenter.IsShowing, Is.True, "It shows after the delay.");
            Assert.That(presenter.Content.Title, Is.EqualTo(InventoryItemPresentation.DisplayName(state, null)).Or.Contains(state.Definition.DisplayName));
            Assert.That(presenter.View.group.blocksRaycasts, Is.False, "The tooltip never takes clicks.");

            // Beside the slot, never over it.
            var corners = new Vector3[4];
            trigger.Rect.GetWorldCorners(corners);
            Rect slotRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            presenter.View.root.GetWorldCorners(corners);
            Rect tipRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            Assert.That(tipRect.Overlaps(slotRect), Is.False, "The tooltip does not cover the slot.");

            ExecuteEvents.Execute(trigger.gameObject, Pointer(trigger), ExecuteEvents.pointerExitHandler);
            yield return null;
            Assert.That(presenter.IsShowing, Is.False, "It hides when the mouse leaves.");
        }

        [UnityTest]
        public IEnumerator Gamepad_HidesTheTooltip_AndMoreDetailExpandsIt()
        {
            Cursor.lockState = CursorLockMode.None;
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var presenter = instance.GetComponentInChildren<InventoryTooltipPresenter>(true);
            var router = instance.GetComponentInChildren<InventoryInputRouter>(true);
            using (var driver = new InventoryControllerTestDriver("InventoryV3Tooltips"))
            {
                yield return driver.Resolve(router);
                window.Open();
                yield return null;
                InventoryTooltipTrigger trigger = OccupiedBagSlot(out _);
                yield return Hover(trigger, presenter);
                Assert.That(presenter.IsShowing, Is.True);
                Assert.That(presenter.Extended, Is.False);

                // Holding More detail (Left Alt) expands it; letting go collapses it.
                InputSystem.QueueStateEvent(driver.Keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.LeftAlt));
                InputSystem.Update();
                yield return null;
                yield return null;
                Assert.That(presenter.Extended, Is.True, "More detail is held.");
                Assert.That(presenter.IsShowing, Is.True);
                InputSystem.QueueStateEvent(driver.Keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                InputSystem.Update();
                yield return null;
                yield return null;
                Assert.That(presenter.Extended, Is.False);

                // A gamepad press hides it, and nothing shows again until the mouse comes back onto something.
                yield return driver.Press(GamepadButton.DpadDown);
                Assert.That(router.DeviceMode, Is.EqualTo(InventoryInputDeviceMode.Gamepad));
                Assert.That(presenter.IsShowing, Is.False, "Gamepad players get no tooltips.");
                Assert.That(presenter.Hovered, Is.Null);
            }
        }

        [UnityTest]
        public IEnumerator ThemeSwitchOff_ShowsNothing()
        {
            Cursor.lockState = CursorLockMode.None;
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var presenter = instance.GetComponentInChildren<InventoryTooltipPresenter>(true);
            InventoryUITheme copy = Object.Instantiate(presenter.Theme);
            copy.SetTooltipSwitch(InventoryTooltipSwitch.Items, false);
            presenter.ApplyTheme(copy);
            window.Open();
            yield return null;
            yield return Hover(OccupiedBagSlot(out _), presenter);
            Assert.That(presenter.IsShowing, Is.False, "Item tooltips are switched off in the theme.");
            Object.Destroy(copy);
        }

        [UnityTest]
        public IEnumerator HotbarSlot_ShowsItsKey_AndGreyedOutActionsSayWhy()
        {
            Cursor.lockState = CursorLockMode.None;
            var window = instance.GetComponentInChildren<InventoryWindowController>(true);
            var presenter = instance.GetComponentInChildren<InventoryTooltipPresenter>(true);
            var loadout = instance.GetComponentInChildren<InventoryLoadoutController>(true);
            var screen = instance.GetComponentInChildren<InventoryMainWindowScreen>(true);
            window.Open();
            yield return null;

            // Put the first bag item on hotbar slot 1 and hover it.
            var inventory = instance.GetComponentInChildren<InventoryV3Controller>(true);
            OccupiedBagSlot(out InventorySlotState state);
            Assert.That(inventory.TrySelectItem(state.Definition.ItemId), Is.True);
            Assert.That(loadout.AssignSelectedToHotbarSlot(0), Is.True);
            yield return null;
            HotbarSlotView cell = instance.GetComponentsInChildren<HotbarSlotView>(true).First(view => view.SlotIndex == 0);
            InventoryTooltipTrigger hotbar = cell.GetComponent<InventoryTooltipTrigger>();
            Assert.That(hotbar, Is.Not.Null);
            yield return Hover(hotbar, presenter);
            Assert.That(presenter.IsShowing, Is.True);
            Assert.That(presenter.Content.Prompts.Any(prompt => prompt.Key == "1"), Is.True, "It shows the slot's key.");
            ExecuteEvents.Execute(hotbar.gameObject, Pointer(hotbar), ExecuteEvents.pointerExitHandler);
            yield return null;

            // Any action button the selected item can't use explains itself; an available one shows nothing.
            InventoryKitButton blocked = null, open = null;
            for (int i = 0; i < screen.Actions.Count; i++)
            {
                InventoryKitButton button = screen.Actions[i];
                if (button == null || !button.gameObject.activeInHierarchy) continue;
                if (!string.IsNullOrEmpty(screen.GetReason((InventoryItemActionKind)i))) blocked ??= button;
                else open ??= button;
            }
            if (blocked != null)
            {
                yield return Hover(blocked.GetComponent<InventoryTooltipTrigger>(), presenter);
                Assert.That(presenter.IsShowing, Is.True, "A greyed-out button says why.");
                Assert.That(presenter.Content.Title, Does.StartWith("Can't"));
                ExecuteEvents.Execute(blocked.gameObject, Pointer(blocked), ExecuteEvents.pointerExitHandler);
                yield return null;
            }
            if (open != null)
            {
                yield return Hover(open.GetComponent<InventoryTooltipTrigger>(), presenter);
                Assert.That(presenter.IsShowing, Is.False, "An available button needs no tooltip.");
            }
            Assert.That(blocked != null || open != null, Is.True, "The window has action buttons.");
        }

        [UnityTest]
        public IEnumerator HudStatusRow_TakesTheMouseOnlyWhileTheCursorIsFree()
        {
            InventoryStatusHud hud = instance.GetComponentInChildren<InventoryStatusHud>(true);
            Assert.That(hud, Is.Not.Null);
            InventoryHudPointerSurface surface = hud.GetComponent<InventoryHudPointerSurface>();
            Assert.That(surface, Is.Not.Null, "The player's status row gets a pointer surface by itself.");

            Cursor.lockState = CursorLockMode.Locked;
            yield return null;
            yield return null;
            Assert.That(surface.Receiving, Is.False, "With the cursor locked, gameplay clicks are never blocked.");

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            yield return null;
            yield return null;
            Assert.That(surface.Receiving, Is.True, "With the cursor free and the HUD showing, effects can be hovered.");
        }

        [UnityTest]
        public IEnumerator DragGhost_DrawsOverEveryScreen()
        {
            var ghost = instance.GetComponentInChildren<InventoryDragGhost>(true);
            Assert.That(ghost, Is.Not.Null);
            ghost.ShowAt(null, (RectTransform)instance.GetComponentInChildren<InventorySlotView>(true).transform);
            yield return null;
            Canvas canvas = ghost.GetComponentsInChildren<Canvas>(true).First(value => value.gameObject.name == "Inventory Drag Ghost");
            Assert.That(canvas.overrideSorting, Is.True);
            Assert.That(canvas.sortingOrder, Is.EqualTo(InventoryDragGhost.SortingOrder));
            ghost.Hide();
        }
    }
}
